using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Localization;
using static SysBot.Pokemon.Twitch.TwitchText;
using static SysBot.Pokemon.Localization.TwitchLocalizationKeys;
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
    private readonly TwitchSharedConnection shared;
    private readonly CancellationTokenSource shutdown = new();
    private readonly object lifecycleLock = new();
    private Task? lifetime;
    private volatile bool connected;
    private bool announced;
    private bool disposed;
    private readonly Dictionary<ulong, TwitchQueue<T>> pending = new();
    private sealed record CommandWork(TwitchMessage? Message, ulong UserId = 0, TaskCompletionSource<TwitchOwnedTrade>? Ownership = null);
    private readonly Channel<CommandWork> commands = Channel.CreateBounded<CommandWork>(64);
    private readonly Channel<(string Text, ulong? Recipient)> outgoing = Channel.CreateBounded<(string, ulong?)>(128);
    private static readonly TimeSpan PendingLifetime = TimeSpan.FromMinutes(2);

    public TwitchBot(PokeTradeHub<T> hub)
    {
        this.hub = hub;
        settings = hub.Config.Twitch;
        transport = new TwitchTransport(settings);
        var game = typeof(T) == typeof(PK9) ? "sv" : typeof(T) == typeof(PK8) ? "swsh" :
            typeof(T) == typeof(PB8) ? "bdsp" : typeof(T) == typeof(PA8) ? "la" :
            typeof(T) == typeof(PB7) ? "lgpe" : typeof(T) == typeof(PA9) ? "plza" : "unknown";
        shared = new TwitchSharedConnection(transport, game, settings.CommandPrefix);
    }

    public static TwitchBot<T>? StartConfigured(PokeTradeHub<T> hub)
    {
        var config = hub.Config.Twitch;
        if (string.IsNullOrWhiteSpace(config.Token)) return null;
        if (string.IsNullOrWhiteSpace(config.Username) || string.IsNullOrWhiteSpace(config.Channel))
        {
            LogUtil.LogError(L(MissingSettings), "TwitchBot");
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
                    await shared.RunAsync(Receive, GetOwnership, ReceiveHint, state =>
                    {
                        connected = state;
                        if (state)
                        {
                            delay = 5;
                            LogUtil.LogInfo("Twitch", L(Connected));
                            if (!announced)
                            {
                                announced = true;
                                QueueMessage(L(ConnectedChat), null);
                            }
                        }
                    }, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    // Avoid logging raw messages, HTTP bodies or credential-containing exceptions.
                    LogUtil.LogError(ex is TwitchSetupException or TwitchAuthenticationException or TwitchApiException ? ex.Message : L(ConnectionFailed, ex.GetType().Name), "TwitchBot");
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

    private bool Receive(TwitchMessage message)
    {
        // The broker can deliver commands to different games concurrently. Queries are
        // queued behind previously delivered commands so a following code never races
        // creation of its pending request.
        if (!connected || IsBlacklisted(message.Login)) return true;
        if (commands.Writer.TryWrite(new CommandWork(message))) return true;
        LogUtil.LogError(L(OutgoingFull), "TwitchBot");
        return false;
    }

    private async Task ProcessCommandsAsync(CancellationToken ct)
    {
        await foreach (var command in commands.Reader.ReadAllAsync(ct).ConfigureAwait(false))
        {
            if (command.Ownership != null)
            {
                var userId = command.UserId;
                command.Ownership.TrySetResult(new TwitchOwnedTrade(pending.TryGetValue(userId, out var request) &&
                    DateTime.UtcNow - request.CreatedAt < PendingLifetime, hub.Queues.Info.IsUserInQueue(userId)));
                continue;
            }
            var message = command.Message!;
            if (!connected || IsBlacklisted(message.Login)) continue;
            try
            {
                var response = HandleMessage(message);
                if (!string.IsNullOrWhiteSpace(response))
                    QueueMessage(response, message.Whisper ? message.UserId : null);
            }
            catch (Exception ex)
            {
                LogUtil.LogError(L(CommandFailed, ex.GetType().Name), "TwitchBot");
                QueueMessage(L(RequestFailed), message.Whisper ? message.UserId : null);
            }
        }
    }

    private async Task<TwitchOwnedTrade> GetOwnership(ulong userId, CancellationToken ct)
    {
        var completion = new TaskCompletionSource<TwitchOwnedTrade>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!commands.Writer.TryWrite(new CommandWork(null, userId, completion)))
            throw new TwitchSetupException(L(SharedUnavailable)); // unknown ownership; broker will not guess
        return await completion.Task.WaitAsync(ct).ConfigureAwait(false);
    }

    private void ReceiveHint(TwitchMessage message, string choices)
    {
        if (!connected || IsBlacklisted(message.Login)) return;
        if (!message.Whisper && !settings.AllowCommandsViaChannel) return;
        // A whisper with an ambiguous pending trade code must get a private hint even when
        // optional whisper commands are disabled; an ordinary command obeys its setting.
        if (message.Whisper && message.Text.Length != 0 && !settings.AllowCommandsViaWhisper) return;
        QueueMessage(L(SharedChooseGame, choices, choices.Split(", ", StringSplitOptions.TrimEntries)[0]), message.Whisper ? message.UserId : null);
    }

    private bool IsBlacklisted(string name) => settings.UserBlacklist.Split([',', ' ', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(name, StringComparer.OrdinalIgnoreCase);

    internal string HandleMessage(TwitchMessage m)
    {
        // The private code handshake is required for trades even when optional whisper commands are disabled.
        if (IsBlacklisted(m.Login)) return string.Empty;
        foreach (var id in pending.Where(p => DateTime.UtcNow - p.Value.CreatedAt >= PendingLifetime).Select(p => p.Key).ToArray())
            pending.Remove(id);
        if (m.Whisper)
        {
            if (typeof(T) == typeof(PB7))
            {
                if (TwitchPictocode.TryParse(m.Text, out var lgcode))
                    return CompleteTrade(m, 0, lgcode);
            }
            else if (TryParseCode(m.Text, out var code))
                return CompleteTrade(m, code);
        }
        if (m.Whisper && IsCodeCommand(m.Text))
            return TwitchCommandsHelper<T>.GetCode(hub.Queues.Info, m.UserId);
        if (m.Whisper && pending.ContainsKey(m.UserId) && !m.Text.StartsWith(settings.CommandPrefix)) return L(typeof(T) == typeof(PB7) ? LgpeInvalidCode : InvalidCode);
        if (m.Whisper ? !settings.AllowCommandsViaWhisper : !settings.AllowCommandsViaChannel) return string.Empty;
        if (!m.Text.StartsWith(settings.CommandPrefix)) return string.Empty;
        var parts = m.Text[1..].Trim().Split(' ', 2, StringSplitOptions.TrimEntries);
        var command = parts[0].ToLowerInvariant();
        var args = parts.Length == 2 ? parts[1] : string.Empty;
        var info = hub.Queues.Info;
        var sudo = !m.Whisper && (m.Broadcaster || settings.IsSudo(m.Login));
        switch (command)
        {
            case "donate": return string.IsNullOrWhiteSpace(settings.DonationLink) ? string.Empty : L(Donate, settings.DonationLink);
            case "discord": return string.IsNullOrWhiteSpace(settings.DiscordLink) ? string.Empty : L(TwitchLocalizationKeys.Discord, settings.DiscordLink);
            case "tutorial":
            case "help":
                var tutorial = string.IsNullOrWhiteSpace(settings.TutorialText) ? L(typeof(T) == typeof(PB7) ? LgpeHelp : Help, settings.CommandPrefix) : settings.TutorialText;
                return $"{tutorial} {settings.TutorialLink}".Trim();
            case "trade":
            case "t":
            case "intercambio":
                if (info.GetDetail(m.UserId) != null) return L(AlreadyQueued);
                if (!pending.ContainsKey(m.UserId) && pending.Count >= Math.Max(1, hub.Config.Queues.MaxQueueCount)) return L(WaitingListFull);
                if (TwitchCommandsHelper<T>.TryCreatePending(info, args, m.DisplayName, m.Login, m.UserId, m.Subscriber, out var request, out var msg, m.Broadcaster, m.Whisper) && request != null)
                    StorePending(request);
                return msg;
            case "ts":
            case "queue":
            case "position":
            case "cola":
            case "posición":
            case "posicion":
                if (pending.ContainsKey(m.UserId)) return L(typeof(T) == typeof(PB7) ? LgpeWhisperCode : WhisperCode);
                var entry = info.GetDetail(m.UserId);
                return entry == null ? L(NotQueued) : Position(info, m.UserId, entry.UniqueTradeID, includeEstimate: true);
            case "tc":
            case "cancel":
            case "remove":
            case "cancelar":
                if (pending.Remove(m.UserId)) return L(PendingCanceled);
                return TwitchCommandsHelper<T>.ClearTrade(info, m.UserId);
            case "code" or "codigo" or "código" when m.Whisper: return TwitchCommandsHelper<T>.GetCode(info, m.UserId);
            case "code" or "codigo" or "código": return L(PrivacyCode);
            case "tca" or "pr" or "pc" or "tt" or "tcu" when !sudo: return L(SudoOnly);
            case "tca": pending.Clear(); info.ClearAllQueues(); return L(Cleared);
            case "pr": return hub.Ledy.Pool.Reload(hub.Config.Folder.DistributeFolder) ? L(PoolReloaded, hub.Ledy.Pool.Count) : L(PoolReloadFailed);
            case "pc": return L(PoolCount, hub.Ledy.Pool.Count);
            case "tt": return info.ToggleQueue() ? L(QueueEnabled) : L(QueueDisabled);
            case "tcu":
                var login = args.TrimStart('@');
                var pendingIds = pending.Where(p => p.Value.UserName.Equals(login, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).ToArray();
                foreach (var id in pendingIds) pending.Remove(id);
                var cleared = TwitchCommandsHelper<T>.ClearTrade(info, login);
                return pendingIds.Length > 0 && cleared == L(NotQueued) ? L(PendingCanceled) : cleared;
            default: return string.Empty;
        }
    }

    private bool IsCodeCommand(string text)
    {
        var cmd = text.Trim();
        return cmd.StartsWith(settings.CommandPrefix) && cmd[1..].ToLowerInvariant() is "code" or "codigo" or "código";
    }

    internal void StorePending(TwitchQueue<T> request) => pending[request.Trainer.ID] = request;

    internal static bool TryParseCode(string text, out int code)
    {
        var raw = text.Trim();
        if (raw.Length == 9 && raw[4] == ' ') raw = raw.Remove(4, 1);
        code = 0;
        return raw.Length == 8 && raw.All(c => c is >= '0' and <= '9') && int.TryParse(raw, out code);
    }

    private string CompleteTrade(TwitchMessage m, int code, List<Pictocodes>? lgcode = null)
    {
        if (!pending.TryGetValue(m.UserId, out var request)) return L(NoPending);
        if (typeof(T) == typeof(PB7) && !TwitchPictocode.IsValid(lgcode)) return L(LgpeInvalidCode);
        var info = hub.Queues.Info;
        if (!info.GetCanQueue()) return L(QueueUnavailable);
        var uniqueId = Random.Shared.Next(1, int.MaxValue);
        var notifier = new TwitchTradeNotifier<T>(request.Pokemon, request.Trainer, settings,
            (text, destination) => { if (destination == TwitchMessageDestination.Channel) QueueMessage(text, null); else if (destination == TwitchMessageDestination.Whisper) QueueMessage(text, m.UserId); });
        // Upstream gives priority to the broadcaster and favors subscribers/sudo users.
        // Use favored priority for all three without bypassing TradeDex's duplicate and capacity guards.
        var favored = request.IsSubscriber || request.IsBroadcaster || m.Broadcaster || settings.IsSudo(request.UserName);
        var detail = new PokeTradeDetail<T>(request.Pokemon, request.Trainer, notifier, PokeTradeType.Specific, code, favored,
            lgcode: lgcode, batchTradeNumber: 1, totalBatchTrades: 1, uniqueTradeID: uniqueId);
        var entry = new TradeEntry<T>(detail, m.UserId, PokeRoutineType.LinkTrade, m.Login, uniqueId);
        var added = info.AddToTradeQueue(entry, m.UserId);
        switch (added)
        {
            case QueueResultAdd.Added:
                pending.Remove(m.UserId);
                var confirmation = L(QueueAdded, Position(info, m.UserId, uniqueId, includeEstimate: true));
                // Upstream announces public requests in chat. Never reveal a private request or code.
                if (!request.RequestedViaWhisper) QueueMessage($"@{request.UserName}: {confirmation}", null);
                return confirmation;
            case QueueResultAdd.AlreadyInQueue: pending.Remove(m.UserId); return L(AlreadyQueued);
            case QueueResultAdd.NotAllowedItem: pending.Remove(m.UserId); return L(BlockedItem);
            default: return L(QueueFull);
        }
    }

    private void QueueMessage(string message, ulong? recipient)
    {
        if (connected && !string.IsNullOrWhiteSpace(message) && !outgoing.Writer.TryWrite((message, recipient)))
            LogUtil.LogError(L(OutgoingFull), "TwitchBot");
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
                LogUtil.LogError(L(Throttled), "TwitchBot");
                continue;
            }
            history.Enqueue(DateTime.UtcNow);
            try { await shared.SendAsync(outgoingMessage.Text, outgoingMessage.Recipient, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex) { LogUtil.LogError(ex is TwitchSetupException or TwitchApiException ? ex.Message : L(MessageFailed, ex.GetType().Name), "TwitchBot"); }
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
