using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using SysBot.Base;
using static SysBot.Pokemon.Twitch.TwitchText;
using static SysBot.Pokemon.Localization.TwitchLocalizationKeys;

namespace SysBot.Pokemon.Twitch;

// All instances independently validate their own OAuth token before joining the same-user broker.
// A held per-identity file lease elects exactly one local process to own the EventSub socket;
// OS closure releases both lease and pipe after an ungraceful exit.
internal sealed class TwitchSharedConnection(ITwitchSharedTransport transport, string game, char prefix, string? leaseDirectory = null, ITwitchLocalPipe? pipe = null)
{
    private readonly Guid id = Guid.NewGuid();
    private readonly ITwitchLocalPipe ipc = pipe ?? new TwitchLocalPipe();
    private string? key;
    private string? brokerPipe;

    internal static string IdentityKey(string clientId, string userId, string userProfile) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{clientId}\n{userId}\n{userProfile}")))[..24].ToLowerInvariant();

    internal static string BrokerPipe(string key) => $"td-tw-{key}";
    internal static string PeerPipe(string key, Guid id) => $"td-tw-{key}-{id:N}";

    public async Task RunAsync(Func<TwitchMessage, bool> receive, Func<ulong, CancellationToken, Task<TwitchOwnedTrade>> ownership, Action<TwitchMessage, string> hint,
        Action<bool> connected, CancellationToken ct)
    {
        await transport.ValidateAsync(ct).ConfigureAwait(false);
        await transport.ResolveChannelAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(transport.ClientId) || !ulong.TryParse(transport.UserId, out var botUser) || botUser == 0)
            throw new TwitchSetupException(L(TokenWrongUser));
        var peer = new TwitchPeer(id, transport.ChannelId, game, prefix);
        if (!TwitchSharedRouting.ValidPeer(peer)) throw new TwitchSetupException(L(MissingSettings));
        key = IdentityKey(transport.ClientId, transport.UserId, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        brokerPipe = BrokerPipe(key);
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(appData))
            appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        var directory = leaseDirectory ?? Path.Combine(appData, "TradeDex", "Twitch");
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(directory);
        else Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var leasePath = Path.Combine(directory, $"{key}.lock");
        using var scope = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var server = ipc.ServeAsync(PeerPipe(key, id), async (request, token) =>
        {
            token.ThrowIfCancellationRequested();
            switch (request.Type)
            {
                case "query":
                    return new TwitchIpc("result", Owned: await ownership(request.UserId, token).ConfigureAwait(false), Accepted: true);
                case "event" when request.Message != null:
                    return new TwitchIpc("result", Accepted: receive(request.Message));
                case "hint" when request.Message != null && request.Text != null:
                    hint(request.Message, request.Text);
                    return new TwitchIpc("result", Accepted: true);
                default:
                    return new TwitchIpc("result");
            }
        }, scope.Token);

        FileStream? lease = null;
        Task? leader = null;
        var nextValidation = DateTime.UtcNow.AddHours(1);
        bool wasConnected = false, duplicate = false;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (server.IsCompleted)
                {
                    await server.ConfigureAwait(false);
                    throw new TwitchSetupException(L(SharedUnavailable));
                }
                if (leader is { IsCompleted: true })
                {
                    await leader.ConfigureAwait(false);
                    throw new TwitchSetupException(L(SharedUnavailable));
                }
                if (lease == null)
                {
                    lease = TryAcquire(leasePath);
                    if (lease != null)
                    {
                        var broker = new TwitchSharedBroker(key, transport, ipc);
                        leader = broker.RunAsync(scope.Token);
                    }
                }
                var result = await ipc.CallAsync(brokerPipe, new TwitchIpc("register", Peer: peer), ct).ConfigureAwait(false);
                var nowConnected = result is { Accepted: true, Connected: true };
                if (nowConnected != wasConnected)
                {
                    wasConnected = nowConnected;
                    connected(nowConnected);
                }
                if (result?.Error == "duplicate" && !duplicate)
                    LogUtil.LogError(L(SharedDuplicate), "TwitchBot");
                duplicate = result?.Error == "duplicate";
                if (DateTime.UtcNow >= nextValidation)
                {
                    await transport.ValidateAsync(ct).ConfigureAwait(false);
                    nextValidation = DateTime.UtcNow.AddHours(1);
                }
                await Task.Delay(1000, ct).ConfigureAwait(false);
            }
        }
        finally
        {
            connected(false);
            try
            {
                using var leaveTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                _ = await ipc.CallAsync(brokerPipe, new TwitchIpc("unregister", PeerId: id), leaveTimeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            // Stop socket and local server before releasing lease, avoiding overlapping leaders.
            scope.Cancel();
            try { await Task.WhenAll(server, leader ?? Task.CompletedTask).ConfigureAwait(false); }
            catch (OperationCanceledException) when (scope.IsCancellationRequested) { }
            finally { lease?.Dispose(); }
        }
    }

    internal static FileStream? TryAcquire(string path)
    {
        try
        {
            var options = new FileStreamOptions { Access = FileAccess.ReadWrite, Mode = FileMode.OpenOrCreate, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            return new FileStream(path, options);
        }
        catch (IOException) { return null; }
    }

    public async Task SendAsync(string text, ulong? recipient, CancellationToken ct)
    {
        if (brokerPipe == null) throw new TwitchSetupException(L(SharedUnavailable));
        var result = await ipc.CallAsync(brokerPipe, new TwitchIpc("send", PeerId: id, Text: text, Recipient: recipient), ct).ConfigureAwait(false);
        if (result?.Accepted == true) return;
        throw new TwitchSetupException(L(result?.Error == "throttle" ? Throttled : SharedUnavailable));
    }
}

internal sealed class TwitchSharedBroker(string key, ITwitchSharedTransport transport, ITwitchLocalPipe ipc)
{
    private sealed record Registration(TwitchPeer Peer, DateTime Seen);
    private static readonly TimeSpan PeerExpiry = TimeSpan.FromSeconds(10);
    private readonly object sync = new();
    private readonly Dictionary<Guid, Registration> peers = new();
    private readonly HashSet<string> connectedChannels = new(StringComparer.Ordinal);
    private DateTime routingReadyAt = DateTime.UtcNow.AddSeconds(2);
    private readonly Channel<TwitchMessage> events = Channel.CreateBounded<TwitchMessage>(128);
    private readonly SemaphoreSlim sendLock = new(1, 1);
    private readonly Queue<DateTime> sentChat = new(), sentWhispers = new();

    public async Task RunAsync(CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = linked.Token;
        var pipe = ipc.ServeAsync(TwitchSharedConnection.BrokerPipe(key), HandleRequestAsync, token);
        var listener = RunTransportAsync(token);
        var dispatcher = DispatchAsync(token);
        try { await await Task.WhenAny(pipe, listener, dispatcher).ConfigureAwait(false); }
        finally
        {
            linked.Cancel();
            try { await Task.WhenAll(pipe, listener, dispatcher).ConfigureAwait(false); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }
    }

    private async Task RunTransportAsync(CancellationToken ct)
    {
        var delay = 5;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await transport.ListenSharedAsync(Channels, message =>
                {
                    if (!events.Writer.TryWrite(message)) LogUtil.LogError(L(OutgoingFull), "TwitchBot");
                }, channels =>
                {
                    lock (sync)
                    {
                        connectedChannels.Clear();
                        connectedChannels.UnionWith(channels);
                    }
                    if (channels.Length != 0) delay = 5;
                }, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (TwitchAuthenticationException) { throw; } // a different validated peer may take the lease
            catch (Exception ex)
            {
                LogUtil.LogError(ex is TwitchApiException or TwitchSetupException ? ex.Message : L(ConnectionFailed, ex.GetType().Name), "TwitchBot");
            }
            lock (sync) connectedChannels.Clear();
            await Task.Delay(TimeSpan.FromSeconds(delay), ct).ConfigureAwait(false);
            delay = Math.Min(delay * 2, 60);
        }
    }

    private void ExpireLocked()
    {
        var now = DateTime.UtcNow;
        foreach (var peer in peers.Where(x => now - x.Value.Seen >= PeerExpiry).Select(x => x.Key).ToArray())
            peers.Remove(peer);
    }

    private string[] Channels()
    {
        lock (sync)
        {
            ExpireLocked();
            return peers.Values.Select(p => p.Peer.Channel).Distinct(StringComparer.Ordinal).ToArray();
        }
    }

    private TwitchPeer[] RegisteredPeers()
    {
        lock (sync)
        {
            ExpireLocked();
            return peers.Values.Select(p => p.Peer).ToArray();
        }
    }

    private async Task<TwitchIpc> HandleRequestAsync(TwitchIpc request, CancellationToken ct)
    {
        if (request.Type == "register" && request.Peer is { } peer && TwitchSharedRouting.ValidPeer(peer))
        {
            lock (sync)
            {
                ExpireLocked();
                if (peers.Values.Any(p => p.Peer.Id != peer.Id && p.Peer.Channel == peer.Channel &&
                    p.Peer.Game.Equals(peer.Game, StringComparison.OrdinalIgnoreCase) && p.Peer.Prefix == peer.Prefix))
                    return new TwitchIpc("result", Error: "duplicate");
                if (!peers.ContainsKey(peer.Id)) routingReadyAt = DateTime.UtcNow.AddSeconds(2);
                peers[peer.Id] = new Registration(peer, DateTime.UtcNow);
                return new TwitchIpc("result", Accepted: true, Connected: connectedChannels.Contains(peer.Channel));
            }
        }
        if (request.Type == "unregister")
        {
            lock (sync) peers.Remove(request.PeerId);
            return new TwitchIpc("result", Accepted: true);
        }
        if (request.Type != "send" || string.IsNullOrWhiteSpace(request.Text))
            return new TwitchIpc("result");
        TwitchPeer owner;
        lock (sync)
        {
            ExpireLocked();
            if (!peers.TryGetValue(request.PeerId, out var registered) || !connectedChannels.Contains(registered.Peer.Channel))
                return new TwitchIpc("result", Error: "disconnected");
            owner = registered.Peer;
        }
        await sendLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var history = request.Recipient.HasValue ? sentWhispers : sentChat;
            var now = DateTime.UtcNow;
            var window = request.Recipient.HasValue ? TimeSpan.FromMinutes(1) : TimeSpan.FromSeconds(30);
            while (history.TryPeek(out var first) && now - first >= window) history.Dequeue();
            if (history.Count >= (request.Recipient.HasValue ? 100 : 20) ||
                (request.Recipient.HasValue && history.Count(t => now - t < TimeSpan.FromSeconds(1)) >= 3))
                return new TwitchIpc("result", Error: "throttle");
            history.Enqueue(now); // count attempted sends, even when Twitch rejects them
            await transport.SendForChannelAsync(owner.Channel, request.Text, request.Recipient, ct).ConfigureAwait(false);
            return new TwitchIpc("result", Accepted: true);
        }
        catch (Exception ex)
        {
            if (ct.IsCancellationRequested) throw;
            LogUtil.LogError(ex is TwitchApiException or TwitchSetupException ? ex.Message : L(MessageFailed, ex.GetType().Name), "TwitchBot");
            return new TwitchIpc("result", Error: "disconnected");
        }
        finally { sendLock.Release(); }
    }

    private async Task DispatchAsync(CancellationToken ct)
    {
        await foreach (var message in events.Reader.ReadAllAsync(ct).ConfigureAwait(false))
        {
            try
            {
                // Allow surviving peers to re-register after a leader replacement before
                // interpreting an unqualified whisper. No private code is guessed meanwhile.
                while (true)
                {
                    TimeSpan wait;
                    lock (sync) wait = routingReadyAt - DateTime.UtcNow;
                    if (wait <= TimeSpan.Zero) break;
                    await Task.Delay(wait, ct).ConfigureAwait(false);
                }
                var candidates = RegisteredPeers();
                var route = await TwitchSharedRouting.RouteAsync(message, candidates, async (peer, id) =>
                {
                    var response = await ipc.CallAsync(TwitchSharedConnection.PeerPipe(key, peer.Id), new TwitchIpc("query", UserId: id), ct).ConfigureAwait(false);
                    return response is { Accepted: true } ? response.Owned : null;
                }).ConfigureAwait(false);
                if (route == null) continue;
                lock (sync)
                {
                    if (!connectedChannels.Contains(route.Peer.Channel))
                    {
                        // A disconnected game's pending ownership still prevents guessing, but
                        // that game cannot receive the code. Send only a sanitized hint by an
                        // available peer, if any, rather than forwarding the original whisper.
                        if (!message.Whisper) continue;
                        var available = candidates.Where(p => connectedChannels.Contains(p.Channel)).ToArray();
                        if (available.Length == 0) continue;
                        var choices = string.Join(", ", available.Select(p => $"{p.Prefix}{p.Game}").Distinct().OrderBy(s => s, StringComparer.Ordinal));
                        route = new TwitchRoute(available[0], message with { Text = string.Empty, Broadcaster = false }, choices);
                    }
                }
                // The worker owns game-specific validation, permissions, queue, and language.
                // Never deliver a hint to multiple workers or include the caller's private code.
                var request = new TwitchIpc(route.Hint == null ? "event" : "hint", Message: route.Message, Text: route.Hint);
                _ = await ipc.CallAsync(TwitchSharedConnection.PeerPipe(key, route.Peer.Id), request, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex) { LogUtil.LogError(L(CommandFailed, ex.GetType().Name), "TwitchBot"); }
        }
    }
}
