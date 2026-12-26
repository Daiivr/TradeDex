using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Net;
using System.Net.Http;
using SysBot.Pokemon;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SysBot.Pokemon.Twitch;
using Xunit;

namespace SysBot.Tests;

public class TwitchSharedConnectionTests
{
    private static TwitchPeer Peer(string game, string channel = "30", char prefix = '$') => new(Guid.NewGuid(), channel, game, prefix);

    private static TwitchMessage Message(string text, bool whisper = false, string channel = "30", ulong userId = 20) =>
        new(userId, "viewer", "Viewer", text, whisper, false, true, whisper ? "" : channel);

    [Fact]
    public async Task RoutesGameSelectorsWithoutBroadcastingOrEscalatingPermissions()
    {
        var sv = Peer("sv", "30");
        var lgpe = Peer("lgpe", "30");
        var bdsp = Peer("bdsp", "31");
        var peers = new[] { sv, lgpe, bdsp };
        static Task<TwitchOwnedTrade?> NoOwner(TwitchPeer _, ulong __) => Task.FromResult<TwitchOwnedTrade?>(new(false, false));
        var unqualified = await TwitchSharedRouting.RouteAsync(Message("$trade Pikachu"), peers, NoOwner);
        Assert.NotNull(unqualified?.Hint);
        Assert.Equal("$lgpe, $sv", unqualified.Hint);
        Assert.Equal("$", unqualified.Message.Text); // hint carries no request text or code
        var targeted = await TwitchSharedRouting.RouteAsync(Message("$sv trade Pikachu", userId: 30), peers, NoOwner);
        Assert.Equal(sv, targeted?.Peer);
        Assert.Equal("$trade Pikachu", targeted!.Message.Text);
        Assert.True(targeted.Message.Broadcaster);
        var otherChannel = await TwitchSharedRouting.RouteAsync(Message("$trade Pikachu", channel: "31", userId: 30), peers, NoOwner);
        Assert.Equal(bdsp, otherChannel?.Peer);
        Assert.False(otherChannel!.Message.Broadcaster);
        Assert.Null(await TwitchSharedRouting.RouteAsync(Message("12345678"), peers, NoOwner));
        var crossChannel = await TwitchSharedRouting.RouteAsync(Message("$bdsp trade Pikachu"), peers, NoOwner);
        Assert.NotNull(crossChannel?.Hint);
    }

    [Fact]
    public async Task PrivateCodeGoesOnlyToUnambiguousPendingGameOrExplicitSelector()
    {
        var sv = Peer("sv");
        var lgpe = Peer("lgpe");
        var peers = new[] { sv, lgpe };
        var code = Message("Pikachu Eevee Bulbasaur", whisper: true);
        var single = await TwitchSharedRouting.RouteAsync(code, peers, (peer, _) => Task.FromResult<TwitchOwnedTrade?>(new(peer == lgpe, false)));
        Assert.Equal(lgpe, single?.Peer);
        Assert.Equal(code.Text, single!.Message.Text);
        var ambiguous = await TwitchSharedRouting.RouteAsync(code, peers, (_, _) => Task.FromResult<TwitchOwnedTrade?>(new(true, false)));
        Assert.NotNull(ambiguous?.Hint);
        Assert.Empty(ambiguous.Message.Text);
        var unknown = await TwitchSharedRouting.RouteAsync(code, peers, (peer, _) => Task.FromResult<TwitchOwnedTrade?>(peer == lgpe ? new(true, false) : null));
        Assert.NotNull(unknown?.Hint);
        Assert.Empty(unknown.Message.Text);
        var explicitRoute = await TwitchSharedRouting.RouteAsync(code with { Text = "$lgpe Pikachu Eevee Bulbasaur" }, peers, (_, _) => throw new InvalidOperationException());
        Assert.Equal(lgpe, explicitRoute?.Peer);
        Assert.Equal(code.Text, explicitRoute!.Message.Text);
    }

    [Fact]
    public async Task SubscriptionLimitLogsStatusAndOperationWithoutResponseBodyOrToken()
    {
        using var transport = new TwitchTransport(new TwitchSettings { Token = "secret-token", Username = "bot" }, new LimitHandler());
        await transport.ValidateAsync(CancellationToken.None);
        var error = await Assert.ThrowsAsync<TwitchApiException>(() => transport.SubscribeAsync("channel.chat.message",
            new { broadcaster_user_id = "30", user_id = "10" }, "session", CancellationToken.None));
        Assert.Equal(429, error.Status);
        Assert.Equal("channel.chat.message", error.Operation);
        Assert.Contains("429", error.Message);
        Assert.DoesNotContain("secret-token", error.Message);
        Assert.DoesNotContain("private-response", error.Message);
    }

    private sealed class LimitHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(request.RequestUri!.Host == "id.twitch.tv"
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"login":"bot","client_id":"client","user_id":"10","scopes":["user:read:chat","user:write:chat","user:manage:whispers"]}""") }
                : new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("private-response") });
    }

    [NamedPipeFact]
    public Task RealSameUserPipesShareOneConnectionAcrossSixWorkersAndFailOver() => ExerciseSharedBroker(null);

    [Fact]
    public Task SixWorkersShareOneConnectionAcrossMockIpcAndFailOver() => ExerciseSharedBroker(new InMemoryPipe());

    private static async Task ExerciseSharedBroker(ITwitchLocalPipe? ipc)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"td-twitch-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var network = new FakeNetwork();
        var games = new[] { "sv", "swsh", "bdsp", "la", "lgpe", "plza" };
        var workers = games.Select((game, index) => new Worker(network, game, index == 2 ? "31" : "30", directory, ipc)).ToArray();
        var duplicate = new Worker(network, "sv", "30", directory, ipc);
        try
        {
            // Start first deliberately so we know which independent lease owner to stop.
            workers[0].Start();
            await WaitUntil(() => workers[0].Connected);
            foreach (var worker in workers.Skip(1)) worker.Start();
            await WaitUntil(() => workers.All(w => w.Connected));
            Assert.Equal(1, Volatile.Read(ref network.TotalConnections));
            Assert.Equal(1, Volatile.Read(ref network.PeakConnections));
            Assert.Equal(new[] { "30", "31" }, network.Channels.Order().ToArray());
            duplicate.Start();
            await Task.Delay(1500);
            Assert.False(duplicate.Connected);
            // Different-channel legacy command targets only BDSP.
            network.Emit(Message("$trade Pikachu", channel: "31"));
            await WaitUntil(() => workers[2].Messages.Count == 1);
            Assert.All(workers.Where(w => w != workers[2]), w => Assert.Empty(w.Messages));
            // Same-channel legacy command returns one hint, no duplicate commands.
            network.Emit(Message("$trade Eevee"));
            await WaitUntil(() => workers.Sum(w => w.Hints.Count) == 1);
            Assert.Single(workers.SelectMany(w => w.Messages));
            // Explicit route reaches only LGPE.
            network.Emit(Message("$lgpe trade Pikachu"));
            await WaitUntil(() => workers[4].Messages.Count == 1);
            workers[4].Pending = true;
            network.Emit(Message("Pikachu Eevee Bulbasaur", whisper: true));
            await WaitUntil(() => workers[4].Messages.Count == 2);
            Assert.Equal("Pikachu Eevee Bulbasaur", workers[4].Messages.Last().Text);
            // With two pending games, the code is not forwarded to either; exactly one sanitized hint.
            workers[1].Pending = true;
            network.Emit(Message("12345678", whisper: true));
            await WaitUntil(() => workers.Sum(w => w.Hints.Count) == 2);
            Assert.DoesNotContain(workers.SelectMany(w => w.Messages), m => m.Text == "12345678");
            Assert.All(workers.SelectMany(w => w.Hints), h => Assert.DoesNotContain("12345678", h.Text));
            network.Emit(Message("$swsh 12345678", whisper: true));
            await WaitUntil(() => workers[1].Messages.Count == 1);
            Assert.Equal("12345678", workers[1].Messages.Single().Text);
            await workers[2].Connection.SendAsync("BDSP", null, CancellationToken.None);
            await workers[4].Connection.SendAsync("Pikachu Eevee Bulbasaur", 20, CancellationToken.None);
            Assert.Contains(network.Sent, s => s == ("31", "BDSP", (ulong?)null));
            Assert.Contains(network.Sent, s => s == ("30", "Pikachu Eevee Bulbasaur", (ulong?)20));
            // Account-wide chat limit spans senders.
            for (var i = 0; i < 19; i++)
                await workers[1 + i % 5].Connection.SendAsync($"chat-{i}", null, CancellationToken.None);
            await Assert.ThrowsAsync<TwitchSetupException>(() => workers[4].Connection.SendAsync("over limit", null, CancellationToken.None));
            Assert.Equal(20, network.Sent.Count(s => s.Recipient == null));

            // Stop the lease owner, not the entire account; surviving workers re-elect one.
            await duplicate.StopAsync();
            await workers[0].StopAsync();
            await WaitUntil(() => Volatile.Read(ref network.TotalConnections) >= 2 && workers.Skip(1).All(w => w.Connected));
            Assert.Equal(2, Volatile.Read(ref network.TotalConnections));
            Assert.Equal(1, Volatile.Read(ref network.PeakConnections));
            Assert.Equal(1, Volatile.Read(ref network.ActiveConnections));
            network.Emit(Message("$plza trade Eevee"));
            await WaitUntil(() => workers[5].Messages.Count == 1);
        }
        finally
        {
            await Task.WhenAll(workers.Select(w => w.StopAsync()).Append(duplicate.StopAsync()));
            Directory.Delete(directory, true);
        }
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!condition()) await Task.Delay(50, limit.Token);
    }

    private sealed class Worker
    {
        public readonly TwitchSharedConnection Connection;
        private readonly CancellationTokenSource stop = new();
        private Task? run;
        public volatile bool Connected;
        public volatile bool Pending;
        public ConcurrentQueue<TwitchMessage> Messages { get; } = new();
        public ConcurrentQueue<TwitchMessage> Hints { get; } = new();
        public Worker(FakeNetwork network, string game, string channel, string directory, ITwitchLocalPipe? ipc) => Connection = new(new FakeTransport(network, channel), game, '$', directory, ipc);
        public void Start() => run = Connection.RunAsync(m => { Messages.Enqueue(m); return true; }, (_, _) => Task.FromResult(new TwitchOwnedTrade(Pending, false)),
            (m, _) => Hints.Enqueue(m), state => Connected = state, stop.Token);
        public async Task StopAsync()
        {
            stop.Cancel();
            if (run == null) return;
            try { await run; }
            catch (OperationCanceledException) { }
        }
    }

    private sealed class InMemoryPipe : ITwitchLocalPipe
    {
        private readonly ConcurrentDictionary<string, Func<TwitchIpc, CancellationToken, Task<TwitchIpc>>> handlers = new();
        public async Task ServeAsync(string name, Func<TwitchIpc, CancellationToken, Task<TwitchIpc>> handle, CancellationToken ct)
        {
            if (!handlers.TryAdd(name, handle)) throw new IOException("Duplicate local pipe server");
            try { await Task.Delay(Timeout.InfiniteTimeSpan, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            finally { handlers.TryRemove(name, out _); }
        }

        public async Task<TwitchIpc?> CallAsync(string name, TwitchIpc request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return handlers.TryGetValue(name, out var handle) ? await handle(request, ct) : null;
        }
    }

    private sealed class FakeNetwork
    {
        public readonly string ClientId = Guid.NewGuid().ToString("N");
        public int TotalConnections, ActiveConnections, PeakConnections;
        public volatile string[] Channels = [];
        public volatile Action<TwitchMessage>? Receive;
        public ConcurrentQueue<(string Channel, string Text, ulong? Recipient)> Sent { get; } = new();
        public void Emit(TwitchMessage message) => Receive!(message);
    }

    private sealed class FakeTransport(FakeNetwork network, string channel) : ITwitchSharedTransport
    {
        public string ClientId => network.ClientId;
        public string UserId => "10";
        public string ChannelId => channel;
        public Task ValidateAsync(CancellationToken ct) => Task.CompletedTask;
        public Task ResolveChannelAsync(CancellationToken ct) => Task.CompletedTask;
        public async Task ListenSharedAsync(Func<string[]> channels, Action<TwitchMessage> receive, Action<string[]> connected, CancellationToken ct)
        {
            Interlocked.Increment(ref network.TotalConnections);
            var active = Interlocked.Increment(ref network.ActiveConnections);
            // Any overlapping lease owners would appear here; assignment only when true peak increases.
            int previous;
            do { previous = network.PeakConnections; } while (active > previous && Interlocked.CompareExchange(ref network.PeakConnections, active, previous) != previous);
            network.Receive = receive;
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var current = channels();
                    network.Channels = current;
                    connected(current);
                    await Task.Delay(40, ct);
                }
            }
            finally
            {
                network.Receive = null;
                connected([]);
                Interlocked.Decrement(ref network.ActiveConnections);
            }
        }
        public Task SendForChannelAsync(string channelId, string message, ulong? recipient, CancellationToken ct)
        {
            network.Sent.Enqueue((channelId, message, recipient));
            return Task.CompletedTask;
        }
        public void Dispose() { }
    }
}

// Windows uses native named pipes; Linux uses AF_UNIX. Managed CI sandboxes may
// explicitly forbid socket creation, in which case only this OS integration test is skipped.
public sealed class NamedPipeFactAttribute : FactAttribute
{
    public NamedPipeFactAttribute()
    {
        try
        {
            using var pipe = new NamedPipeServerStream($"td-probe-{Guid.NewGuid():N}", PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AccessDenied)
        {
            Skip = "Same-user named pipe socket creation is denied by the test environment.";
        }
        catch (UnauthorizedAccessException)
        {
            Skip = "Same-user named pipe creation is denied by the test environment.";
        }
    }
}
