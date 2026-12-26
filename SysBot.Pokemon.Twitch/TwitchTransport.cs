using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static SysBot.Pokemon.Twitch.TwitchText;
using static SysBot.Pokemon.Localization.TwitchLocalizationKeys;

namespace SysBot.Pokemon.Twitch;

internal sealed record TwitchMessage(ulong UserId, string Login, string DisplayName, string Text, bool Whisper, bool Broadcaster, bool Subscriber, string ChannelId = "");

internal interface ITwitchSharedTransport : IDisposable
{
    string ClientId { get; }
    string UserId { get; }
    string ChannelId { get; }
    Task ValidateAsync(CancellationToken ct);
    Task ResolveChannelAsync(CancellationToken ct);
    Task ListenSharedAsync(Func<string[]> channels, Action<TwitchMessage> receive, Action<string[]> connected, CancellationToken ct);
    Task SendForChannelAsync(string channelId, string message, ulong? recipient, CancellationToken ct);
}

// Public-facing messages are formed only from a known operation and numeric status.
internal sealed class TwitchApiException(string operation, int status) : Exception
{
    public string Operation { get; } = operation;
    public int Status { get; } = status;
    public override string Message => L(HttpFailure, Operation, Status);
}

internal sealed class TwitchSetupException(string message) : Exception(message);
internal sealed class TwitchAuthenticationException(string message) : Exception(message);


// Twitch's supported chat/whisper transport: EventSub WebSocket + Helix. No client secret is needed.
internal sealed class TwitchTransport : ITwitchSharedTransport
{
    private static readonly Uri EventSub = new("wss://eventsub.wss.twitch.tv/ws");
    private readonly HttpClient http;
    private readonly TwitchSettings settings;
    private readonly string token;
    private string clientId = string.Empty;
    private string userId = string.Empty;
    private string broadcasterId = string.Empty;
    private readonly HashSet<string> seen = new(StringComparer.Ordinal);
    private readonly Queue<string> seenOrder = new();

    public TwitchTransport(TwitchSettings settings, HttpMessageHandler? handler = null)
    {
        http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) };
        this.settings = settings;
        token = settings.Token.Trim();
        if (token.StartsWith("oauth:", StringComparison.OrdinalIgnoreCase))
            token = token[6..];
    }

    public string ClientId => clientId;
    public string UserId => userId;
    public string ChannelId => broadcasterId;

    public async Task ValidateAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://id.twitch.tv/oauth2/validate");
        request.Headers.Authorization = new AuthenticationHeaderValue("OAuth", token);
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new TwitchAuthenticationException(L(TokenInvalid, (int)response.StatusCode));
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;
        if (!string.Equals(root.GetProperty("login").GetString(), settings.Username.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new TwitchAuthenticationException(L(TokenWrongUser));
        var scopes = root.GetProperty("scopes").EnumerateArray().Select(s => s.GetString()).ToHashSet();
        if (!scopes.Contains("user:read:chat") || !scopes.Contains("user:write:chat") || !scopes.Contains("user:manage:whispers"))
            throw new TwitchAuthenticationException(L(TokenScopes));
        clientId = root.GetProperty("client_id").GetString()!;
        userId = root.GetProperty("user_id").GetString()!;
    }

    private HttpRequestMessage Request(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, "https://api.twitch.tv/helix/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("Client-Id", clientId);
        if (body != null)
            request.Content = JsonContent.Create(body);
        return request;
    }

    public async Task ResolveChannelAsync(CancellationToken ct)
    {
        using var request = Request(HttpMethod.Get, "users?login=" + Uri.EscapeDataString(settings.Channel.Trim().TrimStart('#')));
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        EnsureSuccess(response, "Helix users");
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var channels = doc.RootElement.GetProperty("data");
        if (channels.GetArrayLength() != 1)
            throw new TwitchSetupException(L(ChannelMissing));
        broadcasterId = channels[0].GetProperty("id").GetString()!;
    }

    private static void EnsureSuccess(HttpResponseMessage response, string operation)
    {
        if (!response.IsSuccessStatusCode)
            throw new TwitchApiException(operation, (int)response.StatusCode);
    }

    internal async Task<string> SubscribeAsync(string type, object condition, string sessionId, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Post, "eventsub/subscriptions", new
        {
            type, version = "1", condition, transport = new { method = "websocket", session_id = sessionId },
        });
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        EnsureSuccess(response, type);
        // The subscription ID is needed to release channels when workers exit.
        // Older mock/empty responses can omit it; reconnect rather than attempting a blind delete.
        var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json)) return string.Empty;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("data")[0].GetProperty("id").GetString()!;
    }

    private async Task DeleteSubscriptionAsync(string id, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Delete, "eventsub/subscriptions?id=" + Uri.EscapeDataString(id));
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        if ((int)response.StatusCode != 404) EnsureSuccess(response, "EventSub delete");
    }

    public async Task ListenSharedAsync(Func<string[]> channels, Action<TwitchMessage> receive, Action<string[]> connected, CancellationToken ct)
    {
        await ValidateAsync(ct).ConfigureAwait(false);
        ClientWebSocket? socket = null;
        Task<JsonDocument>? reading = null;
        try
        {
            socket = await OpenAsync(EventSub, ct).ConfigureAwait(false);
            using var welcome = await ReadAsync(socket, TimeSpan.FromSeconds(15), ct).ConfigureAwait(false);
            var session = WelcomeSession(welcome.RootElement);
            var sessionId = session.GetProperty("id").GetString()!;
            var timeout = TimeSpan.FromSeconds(session.GetProperty("keepalive_timeout_seconds").GetInt32() + 5);
            // One whisper subscription per account, regardless of number of game instances.
            await SubscribeAsync("user.whisper.message", new { user_id = userId }, sessionId, ct).ConfigureAwait(false);
            var subscribed = new Dictionary<string, string>(StringComparer.Ordinal);
            var nextRetry = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            var validated = DateTime.UtcNow;
            while (!ct.IsCancellationRequested)
            {
                // Reconcile subscriptions on the same socket; no new sessions as workers join.
                var desired = channels().ToHashSet(StringComparer.Ordinal);
                foreach (var removed in subscribed.Keys.Where(ch => !desired.Contains(ch)).ToArray())
                {
                    if (subscribed[removed].Length == 0)
                        throw new TwitchSetupException(L(InvalidEvent)); // reconnect to safely remove unknown subscription
                    await DeleteSubscriptionAsync(subscribed[removed], ct).ConfigureAwait(false);
                    subscribed.Remove(removed);
                    connected(subscribed.Keys.ToArray());
                }
                foreach (var channel in desired.Where(ch => !subscribed.ContainsKey(ch)))
                {
                    if (nextRetry.TryGetValue(channel, out var next) && next > DateTime.UtcNow)
                        continue;
                    try
                    {
                        subscribed[channel] = await SubscribeAsync("channel.chat.message", new { broadcaster_user_id = channel, user_id = userId }, sessionId, ct).ConfigureAwait(false);
                        nextRetry.Remove(channel);
                        connected(subscribed.Keys.ToArray());
                    }
                    catch (TwitchApiException ex)
                    {
                        SysBot.Base.LogUtil.LogError(ex.Message, "TwitchBot");
                        nextRetry[channel] = DateTime.UtcNow.AddSeconds(30);
                    }
                }
                foreach (var obsolete in nextRetry.Keys.Where(ch => !desired.Contains(ch)).ToArray())
                    nextRetry.Remove(obsolete);
                reading ??= ReadAsync(socket, timeout, ct);
                if (await Task.WhenAny(reading, Task.Delay(500, ct)).ConfigureAwait(false) != reading)
                    continue;
                using var doc = await reading.ConfigureAwait(false);
                reading = null;
                var root = doc.RootElement;
                var metadata = root.GetProperty("metadata");
                var kind = metadata.GetProperty("message_type").GetString();
                if (kind == "session_reconnect")
                {
                    var url = root.GetProperty("payload").GetProperty("session").GetProperty("reconnect_url").GetString()!;
                    var uri = new Uri(url);
                    if (uri.Scheme != "wss" || !uri.Host.Equals(EventSub.Host, StringComparison.OrdinalIgnoreCase))
                        throw new TwitchSetupException(L(ReconnectHost));
                    using var reconnectTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    reconnectTimeout.CancelAfter(TimeSpan.FromSeconds(25));
                    var replacement = await OpenAsync(uri, reconnectTimeout.Token).ConfigureAwait(false);
                    try
                    {
                        using var resumed = await ReadAsync(replacement, TimeSpan.FromSeconds(15), reconnectTimeout.Token).ConfigureAwait(false);
                        var resumedSession = WelcomeSession(resumed.RootElement);
                        timeout = TimeSpan.FromSeconds(resumedSession.GetProperty("keepalive_timeout_seconds").GetInt32() + 5);
                        sessionId = resumedSession.GetProperty("id").GetString()!;
                    }
                    catch { replacement.Dispose(); throw; }
                    socket.Dispose();
                    socket = replacement; // existing subscription IDs migrate with the session
                }
                else if (kind == "revocation")
                {
                    // A revoked channel must not disconnect every other game.
                    var revoked = root.GetProperty("payload").GetProperty("subscription");
                    var revokedType = revoked.GetProperty("type").GetString();
                    if (revokedType == "user.whisper.message")
                        throw new TwitchSetupException(L(SubscriptionRevoked));
                    var condition = revoked.GetProperty("condition");
                    if (condition.TryGetProperty("broadcaster_user_id", out var broadcaster))
                    {
                        var channel = broadcaster.GetString()!;
                        subscribed.Remove(channel);
                        connected(subscribed.Keys.ToArray());
                        nextRetry[channel] = DateTime.UtcNow.AddSeconds(30);
                        SysBot.Base.LogUtil.LogError(L(SubscriptionRevoked), "TwitchBot");
                    }
                }
                else if (kind == "notification")
                {
                    var id = metadata.GetProperty("message_id").GetString()!;
                    if (!seen.Add(id)) continue;
                    seenOrder.Enqueue(id);
                    if (seenOrder.Count > 2048) seen.Remove(seenOrder.Dequeue());
                    var payload = root.GetProperty("payload");
                    var eventData = payload.GetProperty("event");
                    var channel = eventData.TryGetProperty("broadcaster_user_id", out var eventChannel) ? eventChannel.GetString()! : string.Empty;
                    if (channel.Length == 0 || subscribed.ContainsKey(channel))
                    {
                        var message = ParseMessage(root, userId, channel);
                        if (message != null) receive(message);
                    }
                }
                if (DateTime.UtcNow - validated >= TimeSpan.FromHours(1))
                {
                    await ValidateAsync(ct).ConfigureAwait(false);
                    validated = DateTime.UtcNow;
                }
            }
        }
        finally
        {
            connected([]);
            // Graceful close releases Twitch's subscriptions promptly, especially on leader
            // handover. A short independent deadline still guarantees termination on network loss.
            if (socket?.State == WebSocketState.Open)
            {
                try
                {
                    using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty, closeTimeout.Token).ConfigureAwait(false);
                }
                catch (Exception) { /* no raw network diagnostics */ }
            }
            socket?.Dispose();
            if (reading != null)
            {
                try { (await reading.ConfigureAwait(false)).Dispose(); }
                catch (Exception) { /* No raw network response is logged. */ }
            }
        }
    }

    internal static TwitchMessage? ParseMessage(JsonElement root, string botId, string channelId)
    {
        var payload = root.GetProperty("payload");
        var type = payload.GetProperty("subscription").GetProperty("type").GetString();
        var data = payload.GetProperty("event");
        if (type == "user.whisper.message")
        {
            if (data.GetProperty("to_user_id").GetString() != botId || !ulong.TryParse(data.GetProperty("from_user_id").GetString(), out var id) || id.ToString() == botId)
                return null;
            return new TwitchMessage(id, data.GetProperty("from_user_login").GetString()!, data.GetProperty("from_user_name").GetString()!, data.GetProperty("whisper").GetProperty("text").GetString()!, true, id.ToString() == channelId, false);
        }
        if (type != "channel.chat.message" || data.GetProperty("broadcaster_user_id").GetString() != channelId ||
            !ulong.TryParse(data.GetProperty("chatter_user_id").GetString(), out var chatter) || chatter.ToString() == botId)
            return null;
        // Ignore shared-chat copies from other channels rather than accepting their moderator roles.
        if (data.TryGetProperty("source_broadcaster_user_id", out var source) && source.ValueKind == JsonValueKind.String && source.GetString() != channelId)
            return null;
        var subscriber = data.GetProperty("badges").EnumerateArray().Any(b => b.GetProperty("set_id").GetString() is "subscriber" or "founder");
        return new TwitchMessage(chatter, data.GetProperty("chatter_user_login").GetString()!, data.GetProperty("chatter_user_name").GetString()!, data.GetProperty("message").GetProperty("text").GetString()!, false, chatter.ToString() == channelId, subscriber, channelId);
    }

    private static JsonElement WelcomeSession(JsonElement root)
    {
        if (root.GetProperty("metadata").GetProperty("message_type").GetString() != "session_welcome")
            throw new TwitchSetupException(L(WelcomeMissing));
        return root.GetProperty("payload").GetProperty("session");
    }

    private static async Task<ClientWebSocket> OpenAsync(Uri uri, CancellationToken ct)
    {
        var socket = new ClientWebSocket();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            await socket.ConnectAsync(uri, timeout.Token).ConfigureAwait(false);
            return socket;
        }
        catch { socket.Dispose(); throw; }
    }

    private static async Task<JsonDocument> ReadAsync(ClientWebSocket socket, TimeSpan timeout, CancellationToken ct)
    {
        using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        readTimeout.CancelAfter(timeout);
        using var stream = new MemoryStream();
        var buffer = new byte[8192];
        WebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), readTimeout.Token).ConfigureAwait(false);
            if (result.MessageType != WebSocketMessageType.Text || stream.Length + result.Count > 256 * 1024)
                throw new IOException(L(InvalidEvent));
            stream.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);
        return JsonDocument.Parse(stream.ToArray());
    }

    public Task SendAsync(string message, ulong? recipient, CancellationToken ct) => SendForChannelAsync(broadcasterId, message, recipient, ct);

    public async Task SendForChannelAsync(string channelId, string message, ulong? recipient, CancellationToken ct)
    {
        // Twitch limits new whispers and chat messages to 500 characters.
        if (string.IsNullOrWhiteSpace(message)) return;
        if (message.Length > 500) message = message[..(char.IsHighSurrogate(message[499]) ? 499 : 500)];
        using var request = recipient.HasValue
            ? Request(HttpMethod.Post, $"whispers?from_user_id={userId}&to_user_id={recipient.Value}", new { message })
            : Request(HttpMethod.Post, "chat/messages", new { broadcaster_id = channelId, sender_id = userId, message });
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        EnsureSuccess(response, recipient.HasValue ? "Helix whispers" : "Helix chat");
        if (!recipient.HasValue)
        {
            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.GetProperty("data")[0].GetProperty("is_sent").GetBoolean())
                throw new TwitchSetupException(L(ChatRejected));
        }
    }

    public void Dispose() => http.Dispose();
}
