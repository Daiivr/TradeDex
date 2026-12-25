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

internal sealed record TwitchMessage(ulong UserId, string Login, string DisplayName, string Text, bool Whisper, bool Broadcaster, bool Subscriber);

// Twitch's supported chat/whisper transport: EventSub WebSocket + Helix. No client secret is needed.
internal sealed class TwitchTransport : IDisposable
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

    internal async Task ValidateAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://id.twitch.tv/oauth2/validate");
        request.Headers.Authorization = new AuthenticationHeaderValue("OAuth", token);
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(L(TokenInvalid, (int)response.StatusCode));
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;
        if (!string.Equals(root.GetProperty("login").GetString(), settings.Username.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(L(TokenWrongUser));
        var scopes = root.GetProperty("scopes").EnumerateArray().Select(s => s.GetString()).ToHashSet();
        if (!scopes.Contains("user:read:chat") || !scopes.Contains("user:write:chat") || !scopes.Contains("user:manage:whispers"))
            throw new InvalidOperationException(L(TokenScopes));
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

    internal async Task ResolveChannelAsync(CancellationToken ct)
    {
        using var request = Request(HttpMethod.Get, "users?login=" + Uri.EscapeDataString(settings.Channel.Trim().TrimStart('#')));
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var channels = doc.RootElement.GetProperty("data");
        if (channels.GetArrayLength() != 1)
            throw new InvalidOperationException(L(ChannelMissing));
        broadcasterId = channels[0].GetProperty("id").GetString()!;
    }

    internal async Task SubscribeAsync(string type, object condition, string sessionId, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Post, "eventsub/subscriptions", new
        {
            type, version = "1", condition, transport = new { method = "websocket", session_id = sessionId },
        });
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    public async Task ListenAsync(Action<TwitchMessage> receive, Action<bool> connected, CancellationToken ct)
    {
        await ValidateAsync(ct).ConfigureAwait(false);
        await ResolveChannelAsync(ct).ConfigureAwait(false);
        ClientWebSocket? socket = null;
        try
        {
            socket = await OpenAsync(EventSub, ct).ConfigureAwait(false);
            using var welcome = await ReadAsync(socket, TimeSpan.FromSeconds(15), ct).ConfigureAwait(false);
            var session = WelcomeSession(welcome.RootElement);
            var sessionId = session.GetProperty("id").GetString()!;
            var timeout = TimeSpan.FromSeconds(session.GetProperty("keepalive_timeout_seconds").GetInt32() + 5);
            await SubscribeAsync("channel.chat.message", new { broadcaster_user_id = broadcasterId, user_id = userId }, sessionId, ct).ConfigureAwait(false);
            await SubscribeAsync("user.whisper.message", new { user_id = userId }, sessionId, ct).ConfigureAwait(false);
            connected(true);
            var validated = DateTime.UtcNow;
            while (!ct.IsCancellationRequested)
            {
                using var doc = await ReadAsync(socket, timeout, ct).ConfigureAwait(false);
                var root = doc.RootElement;
                var metadata = root.GetProperty("metadata");
                var kind = metadata.GetProperty("message_type").GetString();
                if (kind == "session_reconnect")
                {
                    var url = root.GetProperty("payload").GetProperty("session").GetProperty("reconnect_url").GetString()!;
                    var uri = new Uri(url);
                    if (uri.Scheme != "wss" || !uri.Host.Equals(EventSub.Host, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(L(ReconnectHost));
                    using var reconnectTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    reconnectTimeout.CancelAfter(TimeSpan.FromSeconds(25));
                    var replacement = await OpenAsync(uri, reconnectTimeout.Token).ConfigureAwait(false);
                    try
                    {
                        using var resumed = await ReadAsync(replacement, TimeSpan.FromSeconds(15), reconnectTimeout.Token).ConfigureAwait(false);
                        var resumedSession = WelcomeSession(resumed.RootElement);
                        timeout = TimeSpan.FromSeconds(resumedSession.GetProperty("keepalive_timeout_seconds").GetInt32() + 5);
                    }
                    catch { replacement.Dispose(); throw; }
                    socket.Dispose();
                    socket = replacement; // subscriptions migrate with the session; do not subscribe again
                }
                else if (kind == "revocation")
                    throw new InvalidOperationException(L(SubscriptionRevoked));
                else if (kind == "notification")
                {
                    var id = metadata.GetProperty("message_id").GetString()!;
                    if (!seen.Add(id))
                        continue;
                    seenOrder.Enqueue(id);
                    if (seenOrder.Count > 2048)
                        seen.Remove(seenOrder.Dequeue());
                    var message = ParseMessage(root, userId, broadcasterId);
                    if (message != null)
                        receive(message);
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
            connected(false);
            socket?.Dispose();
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
        return new TwitchMessage(chatter, data.GetProperty("chatter_user_login").GetString()!, data.GetProperty("chatter_user_name").GetString()!, data.GetProperty("message").GetProperty("text").GetString()!, false, chatter.ToString() == channelId, subscriber);
    }

    private static JsonElement WelcomeSession(JsonElement root)
    {
        if (root.GetProperty("metadata").GetProperty("message_type").GetString() != "session_welcome")
            throw new InvalidOperationException(L(WelcomeMissing));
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

    public async Task SendAsync(string message, ulong? recipient, CancellationToken ct)
    {
        // Twitch limits new whispers and chat messages to 500 characters.
        if (string.IsNullOrWhiteSpace(message)) return;
        if (message.Length > 500) message = message[..(char.IsHighSurrogate(message[499]) ? 499 : 500)];
        using var request = recipient.HasValue
            ? Request(HttpMethod.Post, $"whispers?from_user_id={userId}&to_user_id={recipient.Value}", new { message })
            : Request(HttpMethod.Post, "chat/messages", new { broadcaster_id = broadcasterId, sender_id = userId, message });
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (!recipient.HasValue)
        {
            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.GetProperty("data")[0].GetProperty("is_sent").GetBoolean())
                throw new InvalidOperationException(L(ChatRejected));
        }
    }

    public void Dispose() => http.Dispose();
}
