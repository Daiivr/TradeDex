using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Twitch;

public sealed class TwitchBot<T> : IChatBot where T : PKM, new()
{
    private readonly PokeTradeHub<T> hub;
    private readonly TwitchSettings settings;
    private readonly TwitchTransport transport;
    private readonly CancellationTokenSource shutdown = new();
    private readonly object lifecycleLock = new();
    private Task? lifetime;
    private volatile bool connected;
    private bool disposed;
    private readonly Dictionary<ulong, TwitchQueue<T>> pending = new();
    private readonly Channel<TwitchMessage> commands = Channel.CreateBounded<TwitchMessage>(64);
    private readonly Channel<(string Text, ulong? Recipient)> outgoing = Channel.CreateBounded<(string, ulong?)>(128);
    private static readonly TimeSpan PendingLifetime = TimeSpan.FromMinutes(2);

    public TwitchBot(PokeTradeHub<T> hub)
    {
        this.hub = hub;
        settings = hub.Config.Twitch;
        transport = new TwitchTransport(settings);
    }

    public static TwitchBot<T>? StartConfigured(PokeTradeHub<T> hub)
    {
        var config = hub.Config.Twitch;
        if (string.IsNullOrWhiteSpace(config.Token)) return null;
        if (string.IsNullOrWhiteSpace(config.Username) || string.IsNullOrWhiteSpace(config.Channel))
        {
            LogUtil.LogError("Twitch is configured but requires a username and channel.", "TwitchBot");
            return null;
        }
        var bot = new TwitchBot<T>(hub);
        if (config.DistributionCountDown)
            hub.BotSync.BarrierReleasingActions.Add(() => bot.StartingDistribution(config.MessageStart));
        _ = bot.StartAsync(CancellationToken.None);
        return bot;
    }

    public bool IsConnected => connected;

    public Task StartAsync(CancellationToken token)
    {
        lock (lifecycleLock)
        {
            if (disposed) return Task.CompletedTask;
            return lifetime ??= Task.Run(() => RunAsync(token));
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, shutdown.Token);
        var ct = linked.Token;
        var read = ProcessCommandsAsync(ct);
        var write = ProcessOutgoingAsync(ct);
        try
        {
            var delay = 5;
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await transport.ListenAsync(Receive, state =>
                    {
                        connected = state;
                        if (state)
                        {
                            delay = 5;
                            LogUtil.LogInfo("Twitch", "Twitch chat and whispers connected.");
                        }
                    }, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    // Avoid logging raw messages, HTTP bodies or credential-containing exceptions.
                    LogUtil.LogError(ex is InvalidOperationException ? ex.Message : $"Twitch connection failed ({ex.GetType().Name}).", "TwitchBot");
                }
                connected = false;
                await Task.Delay(TimeSpan.FromSeconds(delay), ct).ConfigureAwait(false);
                delay = Math.Min(delay * 2, 60);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        finally
        {
            connected = false;
            linked.Cancel();
            try { await Task.WhenAll(read, write).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            transport.Dispose();
        }
    }

    private void Receive(TwitchMessage message)
    {
        // Never log whispers or accept link codes posted in public chat.
        if (message.Whisper || message.Text.StartsWith(settings.CommandPrefix))
            commands.Writer.TryWrite(message);
    }

    private async Task ProcessCommandsAsync(CancellationToken ct)
    {
        await foreach (var message in commands.Reader.ReadAllAsync(ct).ConfigureAwait(false))
        {
            if (!connected || IsBlacklisted(message.Login)) continue;
            try
            {
                foreach (var id in pending.Where(p => DateTime.UtcNow - p.Value.CreatedAt >= PendingLifetime).Select(p => p.Key).ToArray())
                    pending.Remove(id);
                var response = HandleMessage(message);
                if (!string.IsNullOrWhiteSpace(response))
                    QueueMessage(response, message.Whisper ? message.UserId : null);
            }
            catch (Exception ex)
            {
                LogUtil.LogError($"Twitch command failed ({ex.GetType().Name}).", "TwitchBot");
                QueueMessage("Unable to process your request. Please try again.", message.Whisper ? message.UserId : null);
            }
        }
    }

    private bool IsBlacklisted(string name) => settings.UserBlacklist.Split([',', ' ', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(name, StringComparer.OrdinalIgnoreCase);

    internal string HandleMessage(TwitchMessage m)
    {
        // The private code handshake is required for trades even when optional whisper commands are disabled.
        if (IsBlacklisted(m.Login)) return string.Empty;
        if (m.Whisper && TryParseCode(m.Text, out var code)) return CompleteTrade(m, code);
        if (m.Whisper && m.Text.Trim().Equals($"{settings.CommandPrefix}code", StringComparison.OrdinalIgnoreCase))
            return TwitchCommandsHelper<T>.GetCode(hub.Queues.Info, m.UserId);
        if (m.Whisper ? !settings.AllowCommandsViaWhisper : !settings.AllowCommandsViaChannel) return string.Empty;
        if (!m.Text.StartsWith(settings.CommandPrefix))
            return m.Whisper && pending.ContainsKey(m.UserId) ? "Whisper exactly eight digits (for example, 1234 5678)." : string.Empty;
        var parts = m.Text[1..].Trim().Split(' ', 2, StringSplitOptions.TrimEntries);
        var command = parts[0].ToLowerInvariant();
        var args = parts.Length == 2 ? parts[1] : string.Empty;
        var info = hub.Queues.Info;
        var sudo = !m.Whisper && (m.Broadcaster || settings.IsSudo(m.Login));
        switch (command)
        {
            case "donate": return settings.DonationLink;
            case "discord": return settings.DiscordLink;
            case "tutorial":
            case "help": return $"{settings.TutorialText} {settings.TutorialLink}".Trim();
            case "trade":
            case "t":
                if (typeof(T) == typeof(PB7)) return "Twitch numeric-code trades are not supported in Let's Go; use Discord or the Trade Portal for pictocode trades.";
                if (info.GetDetail(m.UserId) != null) return "You are already in the queue.";
                if (pending.ContainsKey(m.UserId)) return "You already have a pending request. Whisper your code or cancel first.";
                if (pending.Count >= Math.Max(1, hub.Config.Queues.MaxQueueCount)) return "The Twitch waiting list is full. Try again later.";
                if (TwitchCommandsHelper<T>.TryCreatePending(info, args, m.DisplayName, m.Login, m.UserId, m.Subscriber, out var request, out var msg) && request != null)
                    StorePending(request);
                return msg;
            case "ts":
            case "queue":
            case "position":
                if (pending.ContainsKey(m.UserId)) return "Whisper your eight-digit trade code to complete your pending request.";
                var entry = info.GetDetail(m.UserId);
                return entry == null ? "You are not currently in the queue." : info.GetPositionString(m.UserId, entry.UniqueTradeID);
            case "tc":
            case "cancel":
            case "remove":
                if (pending.Remove(m.UserId)) return "Your pending request was canceled.";
                return TwitchCommandsHelper<T>.ClearTrade(info, m.UserId);
            case "code" when m.Whisper: return TwitchCommandsHelper<T>.GetCode(info, m.UserId);
            case "code": return "For your privacy, your code is only available in whispers.";
            case "tca" or "pr" or "pc" or "tt" or "tcu" when !sudo: return "This command is locked for sudo users only!";
            case "tca": pending.Clear(); info.ClearAllQueues(); return "Cleared all queues!";
            case "pr": return hub.Ledy.Pool.Reload(hub.Config.Folder.DistributeFolder) ? $"Reloaded from folder. Pool count: {hub.Ledy.Pool.Count}" : "Failed to reload from folder.";
            case "pc": return $"The pool count is: {hub.Ledy.Pool.Count}";
            case "tt": return info.ToggleQueue() ? "Users are now able to join the trade queue." : "Users cannot join the trade queue until it is turned back on.";
            case "tcu":
                foreach (var id in pending.Where(p => p.Value.UserName.Equals(args.TrimStart('@'), StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).ToArray()) pending.Remove(id);
                return TwitchCommandsHelper<T>.ClearTrade(info, args.TrimStart('@'));
            default: return string.Empty;
        }
    }

    internal void StorePending(TwitchQueue<T> request) => pending[request.Trainer.ID] = request;

    internal static bool TryParseCode(string text, out int code)
    {
        var raw = text.Trim();
        if (raw.Length == 9 && raw[4] == ' ') raw = raw.Remove(4, 1);
        code = 0;
        return raw.Length == 8 && raw.All(c => c is >= '0' and <= '9') && int.TryParse(raw, out code);
    }

    private string CompleteTrade(TwitchMessage m, int code)
    {
        if (!pending.TryGetValue(m.UserId, out var request)) return "No pending request. Start with the trade command first.";
        var info = hub.Queues.Info;
        if (!info.GetCanQueue()) return "The queue is currently closed or full. Please try again.";
        var uniqueId = Random.Shared.Next(1, int.MaxValue);
        var notifier = new TwitchTradeNotifier<T>(request.Pokemon, request.Trainer, settings,
            (text, destination) => { if (destination == TwitchMessageDestination.Channel) QueueMessage(text, null); else if (destination == TwitchMessageDestination.Whisper) QueueMessage(text, m.UserId); });
        var detail = new PokeTradeDetail<T>(request.Pokemon, request.Trainer, notifier, PokeTradeType.Specific, code, request.IsSubscriber,
            batchTradeNumber: 1, totalBatchTrades: 1, uniqueTradeID: uniqueId);
        var entry = new TradeEntry<T>(detail, m.UserId, PokeRoutineType.LinkTrade, m.Login, uniqueId);
        var added = info.AddToTradeQueue(entry, m.UserId);
        switch (added)
        {
            case QueueResultAdd.Added:
                pending.Remove(m.UserId);
                return $"Added to the trade queue. {info.GetPositionString(m.UserId, uniqueId)}";
            case QueueResultAdd.AlreadyInQueue: pending.Remove(m.UserId); return "You are already in the queue.";
            case QueueResultAdd.NotAllowedItem: pending.Remove(m.UserId); return "Trade blocked: the held item cannot be traded.";
            default: return "The queue is full. Please try again.";
        }
    }

    private void QueueMessage(string message, ulong? recipient)
    {
        if (connected && !string.IsNullOrWhiteSpace(message) && !outgoing.Writer.TryWrite((AppLocalization.LocalizeRuntimeMessage(message), recipient)))
            LogUtil.LogError("Twitch outgoing message queue is full.", "TwitchBot");
    }

    private async Task ProcessOutgoingAsync(CancellationToken ct)
    {
        var chat = new Queue<DateTime>();
        var whispers = new Queue<DateTime>();
        await foreach (var outgoingMessage in outgoing.Reader.ReadAllAsync(ct).ConfigureAwait(false))
        {
            if (!connected) continue;
            var whisper = outgoingMessage.Recipient.HasValue;
            var history = whisper ? whispers : chat;
            // Conservatively honor the configured rate limits and Twitch's standard chat/whisper limits.
            var seconds = Math.Max(whisper ? settings.ThrottleWhispersSeconds : settings.ThrottleSeconds, whisper ? 60 : 30);
            var limit = Math.Clamp(whisper ? settings.ThrottleWhispers : settings.ThrottleMessages, 1, 20);
            while (history.TryPeek(out var first) && DateTime.UtcNow - first >= TimeSpan.FromSeconds(seconds)) history.Dequeue();
            if (history.Count >= limit)
            {
                LogUtil.LogError("Twitch message throttled.", "TwitchBot");
                continue;
            }
            history.Enqueue(DateTime.UtcNow);
            try { await transport.SendAsync(outgoingMessage.Text, outgoingMessage.Recipient, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex) { LogUtil.LogError($"Twitch message failed ({ex.GetType().Name}); not posted elsewhere.", "TwitchBot"); }
        }
    }

    public void SendMessage(string message) => QueueMessage(message, null);

    public void StartingDistribution(string message) => _ = Task.Run(async () =>
    {
        for (var i = 5; i > 0 && connected; i--)
        {
            SendMessage($"{i}...");
            await Task.Delay(1000).ConfigureAwait(false);
        }
        if (connected && !string.IsNullOrWhiteSpace(message)) SendMessage(message);
    });

    public async Task StopAsync()
    {
        Dispose();
        Task? task;
        lock (lifecycleLock) task = lifetime;
        if (task != null) await task.ConfigureAwait(false);
    }

    public void Dispose()
    {
        lock (lifecycleLock)
        {
            if (disposed) return;
            disposed = true;
            connected = false;
            shutdown.Cancel();
            if (lifetime == null) transport.Dispose();
        }
    }
}
