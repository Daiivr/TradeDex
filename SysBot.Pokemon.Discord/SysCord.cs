using Discord;
using Discord.Commands;
using Discord.Interactions;
using Discord.Net;
using Discord.Rest;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Discord.Commands.Bots.SlashCommands;
using SysBot.Pokemon.Discord.Helpers;
using SysBot.Pokemon.Discord.Models;
using SysBot.Pokemon.Helpers;
using SysBot.Pokemon.Localization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static Discord.GatewayIntents;
using static SysBot.Pokemon.DiscordSettings;

namespace SysBot.Pokemon.Discord;

public static class SysCordSettings
{
    public static PokeTradeHubConfig HubConfig { get; internal set; } = default!;

    public static DiscordManager Manager { get; internal set; } = default!;

    public static DiscordSettings Settings => Manager.Config;

    private static DiscordSocketClient? _portalClient;
    internal static void RegisterPortalClient(DiscordSocketClient client) => Volatile.Write(ref _portalClient, client);
    internal static void UnregisterPortalClient(DiscordSocketClient client) => Interlocked.CompareExchange(ref _portalClient, null, client);

    /// <summary>Resolve trade-role membership using the bot's own guilds, not browser-supplied roles.</summary>
    public static async Task<bool> HasPortalTradeRoleAsync(ulong userId, DiscordSettings config, PortalTradePermission permission = PortalTradePermission.Trade)
    {
        if (config.UserBlacklist.Contains(userId)) return false;
        if (config.AllowGlobalSudo && config.GlobalSudoList.Contains(userId)) return true;
        var requiredRole = PortalTradeOptions.RoleList(config, permission);
        var unrestrictedRole = requiredRole.List.Count == 0 && requiredRole.AllowIfEmpty;
        if (unrestrictedRole && config.ChannelWhitelist.List.Count == 0 && config.ChannelWhitelist.AllowIfEmpty) return true;

        var client = Volatile.Read(ref _portalClient);
        if (client is null || client.ConnectionState != ConnectionState.Connected) return false;
        // When roles are configured, membership must be verified against the configured bot.
        foreach (var guild in client.Guilds)
        {
            if (config.ServerBlacklist.Contains(guild.Id)) continue;
            if (config.ChannelWhitelist.List.Count > 0 && !guild.TextChannels.Any(channel => config.ChannelWhitelist.Contains(channel.Id)))
                continue;
            if (config.ChannelWhitelist.List.Count == 0 && !config.ChannelWhitelist.AllowIfEmpty)
                continue;
            try
            {
                var user = await client.Rest.GetGuildUserAsync(guild.Id, userId).ConfigureAwait(false);
                if (user is null) continue;
                var roles = user.RoleIds.Select(id => guild.GetRole(id)).Where(role => role is not null);
                if (unrestrictedRole || roles.Any(role => config.RoleSudo.Contains(role!.Name) || requiredRole.Contains(role.Name)))
                    return true;
            }
            catch (HttpException ex) when (ex.HttpCode == System.Net.HttpStatusCode.NotFound || ex.HttpCode == System.Net.HttpStatusCode.Forbidden) { }
            catch (Exception) { return false; }
        }
        return false;
    }
}

public sealed partial class SysCord<T> : IDisposable where T : PKM, new()
{
    private const string StatsFilePath = "user_stats.json";
    private static readonly Random SharedRandom = new();

    public readonly PokeTradeHub<T> Hub;
    private readonly ProgramConfig _config;
    private readonly Dictionary<ulong, ulong> _announcementMessageIds = [];
    private readonly DiscordSocketClient _client;
    private readonly CommandService _commands;
    private readonly InteractionService _interactions;
    private readonly HashSet<ITradeBot> _connectedBots = [];
    private readonly object _botConnectionLock = new object();

    private readonly ServiceProvider _services;
    private readonly List<Action> _tradeBotUnsubscribers = [];
    private DMRelayService? _dmRelayService;
    private bool _disposed;
    private const int DisallowedIntentsCloseCode = 4014;
    private const GatewayIntents PrivilegedIntents = GuildMembers | MessageContent;
    private const GatewayIntents BaseIntents = Guilds | GuildMessages | DirectMessages;
    private static GatewayIntents _allowedPrivilegedIntents = PrivilegedIntents;
    private readonly GatewayIntents _requestedPrivilegedIntents;
    private volatile bool _fatalGatewayClose;

    private static readonly Dictionary<Type, Type> GameSpecificInteractionModules = new()
    {
        [typeof(CreatePokemonLGPEModule<>)] = typeof(PB7),
        [typeof(CreatePokemonSWSHModule<>)] = typeof(PK8),
        [typeof(CreatePokemonBDSPModule<>)] = typeof(PB8),
        [typeof(CreatePokemonPLAModule<>)] = typeof(PA8),
        [typeof(CreatePokemonSVModule<>)] = typeof(PK9),
        [typeof(CreatePokemonPLZAModule<>)] = typeof(PA9),
    };

    private readonly HashSet<string> _validCommands =
    [
     "BatchTrade", "Batchtrade", "batchTrade", "batchtradezip", "battlereadylist", "battlereadyrequest", "brl", "brr",
        "BT", "bt", "BTZ", "btz", "C", "c", "CLONE", "Clone", "clone", "CONVERT", "Convert", "convert", "D", "d", "deleteTradeCode",
        "Ditto", "ditto", "dittoTrade", "dittotrade", "dt", "DTC", "dtc", "DUMP", "Dump", "dump", "Egg", "egg", "er", "eventrequest",
        "f", "fix", "FixOT", "fixOT", "fixot", "Hello", "hello", "Help", "help", "Hi", "hi", "Hidetrade", "hideTrade", "hidetrade",
        "HT", "ht", "INFO", "info", "it", "Item", "item", "itemTrade", "joke", "Lc", "LC", "LCV", "lcv", "le", "LE", "Legalize", "legalize",
        "listevents", "Me", "me", "MysteryEgg", "mysteryegg", "PokePaste", "pokepaste", "PP", "pp", "QC", "Qc", "qc", "QS", "Qs", "qs",
        "queueClear", "queueclear", "queueStatus", "Random", "random", "RandomTeam", "randomteam", "rt", "SEED", "Seed", "seed",
        "specialrequestpokemon", "srp", "st", "status", "SURPRISE", "Surprise", "surprise", "surprisetrade", "T", "t", "tc", "TRADE",
        "Trade", "trade", "ts", "mm", "mysterymon", "Mysterymon", "MysteryMon", "homeready", "hrr", "hr", "MM", "HRR", "TV", "tv", "TT", "tt",
        "texttrade", "TextTrade", "Texttrade", "remotestart", "RemoteStart", "Remotestart", "startremote", "StartRemote", "Startremote",
        "stream", "streamlink", "donate", "donation", "donar", "donación"
    ];

    private readonly DiscordManager Manager;

    public SysCord(PokeBotRunner<T> runner, ProgramConfig config)
    {
        Runner = runner;
        Hub = runner.Hub;
        Manager = new DiscordManager(Hub.Config.Discord);
        _config = config;

        foreach (var bot in runner.Hub.Bots.ToArray())
        {
            if (bot is ITradeBot tradeBot)
            {
                EventHandler successHandler = async (sender, e) =>
                {
                    bool shouldHandleStart = false;

                    lock (_botConnectionLock)
                    {
                        _connectedBots.Add(tradeBot);
                        if (_connectedBots.Count == 1)
                        {
                            // First bot connected, handle start outside lock
                            shouldHandleStart = true;
                        }
                    }

                    if (shouldHandleStart)
                    {
                        await HandleBotStart();
                    }
                };

                EventHandler<Exception> errorHandler = async (sender, ex) =>
                {
                    bool shouldHandleStop = false;

                    lock (_botConnectionLock)
                    {
                        _connectedBots.Remove(tradeBot);
                        if (_connectedBots.Count == 0)
                        {
                            // All bots disconnected, handle stop outside lock
                            shouldHandleStop = true;
                        }
                    }
                    if (shouldHandleStop)
                    {
                        await HandleBotStop();
                    }
                };

                tradeBot.ConnectionSuccess += successHandler;
                tradeBot.ConnectionError += errorHandler;

                var capturedBot = tradeBot;
                _tradeBotUnsubscribers.Add(() =>
                {
                    capturedBot.ConnectionSuccess -= successHandler;
                    capturedBot.ConnectionError -= errorHandler;
                });
            }
        }

        SysCordSettings.Manager = Manager;
        SysCordSettings.HubConfig = Hub.Config;
        AppLocalization.SetDiscordSettings(Hub.Config.Discord);

        _requestedPrivilegedIntents = _allowedPrivilegedIntents;

        _client = new DiscordSocketClient(new DiscordSocketConfig
        {
            LogLevel = LogSeverity.Info,
            GatewayIntents = BaseIntents | _requestedPrivilegedIntents,
            UseInteractionSnowflakeDate = false,
            //MessageCacheSize = 50,
        });

        SysCordSettings.RegisterPortalClient(_client);

        // ===== DM Relay Setup =====
        ulong forwardTargetId = 0;
        if (!string.IsNullOrWhiteSpace(Hub.Config.Discord.UserDMsToBotForwarder))
        {
            if (!ulong.TryParse(Hub.Config.Discord.UserDMsToBotForwarder, out forwardTargetId))
            {
                LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.InvalidUserdmstobotforwarderId_9CE5FEB6F3, new object?[] { Hub.Config.Discord.UserDMsToBotForwarder }));
            }
        }

        if (forwardTargetId != 0)
        {
            _dmRelayService = new DMRelayService(_client, forwardTargetId);
            LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DmRelayActiveForwardingBot_A485E3C0BC, new object?[] { forwardTargetId }));
        }


        _commands = new CommandService(new CommandServiceConfig
        {
            // Again, log level:
            LogLevel = LogSeverity.Info,

            DefaultRunMode = global::Discord.Commands.RunMode.Async,

            // There's a few more properties you can set,
            // for example, case-insensitive commands.
            CaseSensitiveCommands = false,
        });

        _interactions = new InteractionService(_client, new InteractionServiceConfig
        {
            LogLevel = LogSeverity.Info,
            DefaultRunMode = global::Discord.Interactions.RunMode.Async,
            LocalizationManager = new JsonLocalizationManager(Path.Combine(AppContext.BaseDirectory, "Localization"), "slashcommands"),
        });

        // Subscribe the logging handler to both the client and the CommandService.
        _client.Log += Log;
        _commands.Log += Log;
        _interactions.Log += Log;

        // Setup your DI container.
        _services = ConfigureServices();

        _client.PresenceUpdated += Client_PresenceUpdated;

        _client.Disconnected += Client_Disconnected;
    }

    private Task Client_Disconnected(Exception exception)
    {
        for (var ex = exception; ex != null; ex = ex.InnerException)
        {
            if (ex is WebSocketClosedException { CloseCode: DisallowedIntentsCloseCode })
            {
                _fatalGatewayClose = true;
                _allowedPrivilegedIntents &= ~_requestedPrivilegedIntents;
                LogUtil.LogErrorLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordRechazLosIntentsPrivilegiados_C67E685490));
                return Task.CompletedTask;
            }
        }
        // Log only. DiscordSocketClient reconnects automatically for transient drops;
        // manually calling StartAsync/StopAsync here fights that built-in logic and can
        // wedge the client into a "connected-but-deaf" or disposed state. Persistent
        // failures are detected by MonitorStatusAsync (which returns from MainAsync) and
        // handled by the supervisor loop in PokeBotRunnerImpl, which builds a fresh client.
        LogUtil.LogTextLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordConnectionLostReasonAwaiting_F2843FFCAA, new object?[] { exception?.Message ?? "Unknown" }));
        return Task.CompletedTask;
    }

    public static PokeBotRunner<T> Runner { get; private set; } = default!;

    // Track loading of Echo/Logging channels, so they aren't loaded multiple times.
    private bool MessageChannelsLoaded { get; set; }

    public async Task AnnounceBotStatus(string status, EmbedColorOption color)
    {
        if (!SysCordSettings.Settings.BotEmbedStatus)
            return;

        // Check if client is connected before attempting to announce
        if (_client.ConnectionState != ConnectionState.Connected)
        {
            LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.CannotAnnounceBotStatusDiscord_4268914874));
            return;
        }

        var botName = string.IsNullOrEmpty(SysCordSettings.HubConfig.BotName) ? "SysBot" : SysCordSettings.HubConfig.BotName;
        var localizedStatus = status == "Online"
            ? AppLocalization.Get(LocalizationKeys.DiscordStatusOnline)
            : AppLocalization.Get(LocalizationKeys.DiscordStatusOffline);
        var fullStatusMessage = AppLocalization.Format(LocalizationKeys.DiscordBotStatusDescription, botName, localizedStatus);
        var thumbnailUrl = status == "Online"
            ? "https://raw.githubusercontent.com/Secludedly/ZE-FusionBot-Sprite-Images/main/botgo.png"
            : "https://raw.githubusercontent.com/Secludedly/ZE-FusionBot-Sprite-Images/main/botstop.png";

        var embed = new EmbedBuilder()
            .WithTitle(AppLocalization.Get(LocalizationKeys.DiscordBotStatusReportTitle))
            .WithDescription(fullStatusMessage)
            .WithColor(EmbedColorConverter.ToDiscordColor(color))
            .WithThumbnailUrl(thumbnailUrl)
            .WithTimestamp(DateTimeOffset.Now)
            .Build();

        foreach (var channelId in SysCordSettings.Manager.WhitelistedChannels.List.Select(channel => channel.ID))
        {
            try
            {
                // Check connection state before each channel operation
                if (_client.ConnectionState != ConnectionState.Connected)
                {
                    LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientDisconnectedDuringStatus_C582A6E3CE));
                    return;
                }

                ITextChannel? textChannel = _client.GetChannel(channelId) as ITextChannel;
                if (textChannel == null)
                {
                    var restChannel = await _client.Rest.GetChannelAsync(channelId);
                    textChannel = restChannel as ITextChannel;
                }

                if (textChannel != null)
                {
                    if (_announcementMessageIds.TryGetValue(channelId, out ulong messageId))
                    {
                        try
                        {
                            await textChannel.DeleteMessageAsync(messageId);
                        }
                        catch { }
                    }
                    var message = await textChannel.SendMessageAsync(embed: embed);
                    _announcementMessageIds[channelId] = message.Id;

                    if (SysCordSettings.Settings.ChannelStatus)
                    {
                        try
                        {
                            var emoji = status == "Online"
                                ? SysCordSettings.Settings.OnlineEmoji
                                : SysCordSettings.Settings.OfflineEmoji;
                            var currentName = textChannel.Name;
                            var updatedChannelName = $"{emoji}{TrimStatusEmoji(currentName)}";

                            if (currentName != updatedChannelName)
                            {
                                await textChannel.ModifyAsync(x => x.Name = updatedChannelName);
                            }
                        }
                        catch (HttpException ex) when (ex.DiscordCode == DiscordErrorCode.InsufficientPermissions)
                        {
                            LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CannotUpdateChannelNameFor_C8366E31BE, new object?[] { channelId }));
                        }
                        catch (HttpException ex) when (ex.DiscordCode == DiscordErrorCode.RequestEntityTooLarge)
                        {
                            LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CannotUpdateChannelNameFor_DBA6065E06, new object?[] { channelId }));
                        }
                        catch (Exception ex)
                        {
                            LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToUpdateChannelName_866B7D0206, new object?[] { channelId, ex.Message }));
                        }
                    }
                }
                else
                {
                    LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ChannelIsNotTextChannel_7A8AB13661, new object?[] { channelId }));
                }
            }
            catch (ObjectDisposedException)
            {
                LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientWasDisposedDuring_36161F50C3));
                return;
            }
            catch (Exception ex)
            {
                LogUtil.LogInfoLocalized("SysCord", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.AnnouncebotstatusExceptionInChannel_DC8E3BCA79, new object?[] { channelId, ex.Message }));
            }
        }
    }

    public async Task HandleBotStart()
    {
        try
        {
            // Small delay to let Discord stabilize before announcing
            await Task.Delay(1000).ConfigureAwait(false);
            await AnnounceBotStatus("Online", EmbedColorOption.Green).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogUtil.LogTextLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.HandlebotstartExceptionWhenAnnouncingBot_CD9C9F6CF5, new object?[] { ex.Message }));
        }
    }

    public async Task HandleBotStop()
    {
        try
        {
            await AnnounceBotStatus("Offline", EmbedColorOption.Red).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogUtil.LogTextLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.HandlebotstopExceptionWhenAnnouncingBot_C2B5CFAAE8, new object?[] { ex.Message }));
        }
    }

    private void InitializeRecoveryNotifications()
    {
        if (!Hub.Config.Recovery.EnableRecovery)
            return;

        // Get the recovery service from the runner
        var recoveryService = Runner.GetRecoveryService();
        if (recoveryService == null)
            return;

        // Determine the notification channel
        ulong? notificationChannelId = null;
        if (Manager.WhitelistedChannels.List.Count > 0)
        {
            // Use the first whitelisted channel for notifications
            notificationChannelId = Manager.WhitelistedChannels.List[0].ID;
        }

        // Initialize the recovery notification helper
        var hubName = string.IsNullOrEmpty(Hub.Config.BotName) ? "SysBot" : Hub.Config.BotName;
        RecoveryNotificationHelper.Initialize(_client, notificationChannelId, hubName);
        
        // Hook up the recovery events
        RecoveryNotificationHelper.HookRecoveryEvents(recoveryService);
        
        LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RecoveryNotificationsInitializedForDiscord_F7C0C2E6D4), "Recovery");
    }

    public async Task InitCommands()
    {
        var assembly = Assembly.GetExecutingAssembly();

        await _commands.AddModulesAsync(assembly, _services).ConfigureAwait(false);
        foreach (var t in assembly.DefinedTypes.Where(z => z.IsSubclassOf(typeof(ModuleBase<SocketCommandContext>)) && z.IsGenericType))
        {
            var genModule = t.MakeGenericType(typeof(T));
            await _commands.AddModuleAsync(genModule, _services).ConfigureAwait(false);
        }
        var modules = _commands.Modules.ToList();

        var blacklist = Hub.Config.Discord.ModuleBlacklist
            .Replace("Module", "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(z => z.Trim()).ToList();

        foreach (var module in modules)
        {
            var name = module.Name;
            name = name.Replace("Module", "");
            var gen = name.IndexOf('`');
            if (gen != -1)
                name = name[..gen];
            if (blacklist.Any(z => z.Equals(name, StringComparison.OrdinalIgnoreCase)))
                await _commands.RemoveModuleAsync(module).ConfigureAwait(false);
        }

        // Initialize Slash Commands (Interaction Modules)
        await _interactions.AddModulesAsync(assembly, _services).ConfigureAwait(false);
        foreach (var t in assembly.DefinedTypes.Where(z => z.IsSubclassOf(typeof(InteractionModuleBase<SocketInteractionContext>)) && z.IsGenericType))
        {
            if (GameSpecificInteractionModules.TryGetValue(t.AsType(), out var requiredPKM) && requiredPKM != typeof(T))
                continue;
            var genModule = t.MakeGenericType(typeof(T));
            await _interactions.AddModuleAsync(genModule, _services).ConfigureAwait(false);
        }

        // Subscribe a handler to see if a message invokes a command.
        _client.Ready += LoadLoggingAndEcho;
        _client.Ready += RegisterSlashCommandsAsync;
        _client.MessageReceived += HandleMessageAsync;
        _client.InteractionCreated += HandleInteractionAsync;
        _interactions.InteractionExecuted += OnInteractionExecutedAsync;
    }

    private async Task RegisterSlashCommandsAsync()
    {
        try
        {
            var guildIdRaw = SysCordSettings.Settings.SlashCommandGuildId;
            if (ulong.TryParse(guildIdRaw, out var guildId) && guildId != 0)
            {
                await _interactions.RegisterCommandsToGuildAsync(guildId, deleteMissing: true).ConfigureAwait(false);
                await Log(new LogMessage(LogSeverity.Info, "Interactions", $"Slash commands registered to server {guildId}.")).ConfigureAwait(false);
                return;
            }
            // Register slash commands globally (available in all servers)
            await _interactions.RegisterCommandsGloballyAsync().ConfigureAwait(false);
            await Log(new LogMessage(LogSeverity.Info, "Interactions", AppLocalization.Get(LocalizationKeys.LogSlashCommandsRegistered))).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await Log(new LogMessage(LogSeverity.Error, "Interactions", AppLocalization.Format(LocalizationKeys.LogSlashCommandsRegisterFailed, ex.Message), ex)).ConfigureAwait(false);
        }
    }

    private async Task HandleInteractionAsync(SocketInteraction interaction)
    {
        try
        {
            var context = new SocketInteractionContext(_client, interaction);
            var result = await _interactions.ExecuteCommandAsync(context, _services).ConfigureAwait(false);
            if (!result.IsSuccess && result.Error == InteractionCommandError.UnknownCommand && !interaction.HasResponded)
                await interaction.RespondAsync(AppLocalization.Get(LocalizationKeys.DiscordInteractionCommandError), ephemeral: true).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await Log(new LogMessage(LogSeverity.Error, "Interactions", AppLocalization.Format(LocalizationKeys.LogInteractionHandleError, ex.Message), ex)).ConfigureAwait(false);

            if (interaction.Type == InteractionType.ApplicationCommand)
            {
                if (interaction.HasResponded)
                    await interaction.FollowupAsync(AppLocalization.Get(LocalizationKeys.DiscordInteractionCommandError), ephemeral: true).ConfigureAwait(false);
                else
                    await interaction.RespondAsync(AppLocalization.Get(LocalizationKeys.DiscordInteractionCommandError), ephemeral: true).ConfigureAwait(false);
            }
        }
    }

    private async Task OnInteractionExecutedAsync(ICommandInfo command, IInteractionContext context, global::Discord.Interactions.IResult result)
    {
        if (result.IsSuccess || result.Error == InteractionCommandError.UnknownCommand || context.Interaction is IAutocompleteInteraction)
            return;
        var message = result.Error == InteractionCommandError.UnmetPrecondition
            ? result.ErrorReason
            : AppLocalization.Get(LocalizationKeys.DiscordInteractionCommandError);
        try
        {
            if (context.Interaction.HasResponded)
                await context.Interaction.FollowupAsync(message, ephemeral: true).ConfigureAwait(false);
            else
                await context.Interaction.RespondAsync(message, ephemeral: true).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await Log(new LogMessage(LogSeverity.Warning, "Interactions", ex.Message, ex)).ConfigureAwait(false);
        }
    }

    public async Task MainAsync(string apiToken, CancellationToken token)
    {
        // Centralize the logic for commands into a separate method.
        await InitCommands().ConfigureAwait(false);

        // Query granted intents before opening the gateway.
        await _client.LoginAsync(TokenType.Bot, apiToken).ConfigureAwait(false);

        var app = await _client.GetApplicationInfoAsync().ConfigureAwait(false);
        Manager.Owner = app.Owner.Id;

        if (app.Flags is { } flags)
        {
            var granted = GatewayIntents.None;
            if ((flags & (ApplicationFlags.GatewayMessageContent | ApplicationFlags.GatewayMessageContentLimited)) != 0)
                granted |= MessageContent;
            if ((flags & (ApplicationFlags.GatewayGuildMembers | ApplicationFlags.GatewayGuildMembersLimited)) != 0)
                granted |= GuildMembers;
            if ((_requestedPrivilegedIntents & ~granted) != 0)
            {
                _allowedPrivilegedIntents &= granted;
                await _client.LogoutAsync().ConfigureAwait(false);
                Dispose();
                return;
            }
        }
        await _client.StartAsync().ConfigureAwait(false);

        // Initialize recovery notifications if recovery is enabled
        InitializeRecoveryNotifications();
        try
        {
            // Wait infinitely so your bot actually stays connected.
            await MonitorStatusAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Handle the cancellation and perform cleanup tasks
            LogUtil.LogTextLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.MainasyncBotIsDisconnectingDue_04B763DF6B));
            await AnnounceBotStatus("Offline", EmbedColorOption.Red);
            LogUtil.LogTextLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.MainasyncCleanupTasksCompleted_28FD98E74E));
        }
        finally
        {
            // Disconnect the bot
            try { await _client.StopAsync(); } catch { }

            Dispose();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        // Unsubscribe Discord client events to break references back to this SysCord
        if (_client != null)
        {
            SysCordSettings.UnregisterPortalClient(_client);
            _client.Log -= Log;
            _client.PresenceUpdated -= Client_PresenceUpdated;
            _client.Disconnected -= Client_Disconnected;
            _client.Ready -= LoadLoggingAndEcho;
            _client.Ready -= RegisterSlashCommandsAsync;
            _client.MessageReceived -= HandleMessageAsync;
            _client.InteractionCreated -= HandleInteractionAsync;
        }
        _commands.Log -= Log;
        _interactions.Log -= Log;
        _interactions.InteractionExecuted -= OnInteractionExecutedAsync;

        // Unsubscribe per-bot connection events
        foreach (var unsubscribe in _tradeBotUnsubscribers)
        {
            try { unsubscribe(); } catch { }
        }
        _tradeBotUnsubscribers.Clear();

        // Dispose owned resources
        _dmRelayService?.Dispose();
        _dmRelayService = null;

        _services?.Dispose();
        _client?.Dispose();
    }

    // If any services require the client, or the CommandService, or something else you keep on hand,
    // pass them as parameters into this method as needed.
    // If this method is getting pretty long, you can separate it out into another file using partials.
    private static ServiceProvider ConfigureServices()
    {
        var map = new ServiceCollection();//.AddSingleton(new SomeServiceClass());

        // When all your required services are in the collection, build the container.
        // Tip: There's an overload taking in a 'validateScopes' bool to make sure
        // you haven't made any mistakes in your dependency graph.
        return map.BuildServiceProvider();
    }

    // Example of a logging handler. This can be reused by add-ons
    // that ask for a Func<LogMessage, Task>.

    private static ConsoleColor GetTextColor(LogSeverity sv) => sv switch
    {
        LogSeverity.Critical => ConsoleColor.Red,
        LogSeverity.Error => ConsoleColor.Red,

        LogSeverity.Warning => ConsoleColor.Yellow,
        LogSeverity.Info => ConsoleColor.White,

        LogSeverity.Verbose => ConsoleColor.DarkGray,
        LogSeverity.Debug => ConsoleColor.DarkGray,
        _ => Console.ForegroundColor,
    };

    private static Task Log(LogMessage msg)
    {
        var text = $"[{msg.Severity,8}] {msg.Source}: {msg.Message} {msg.Exception}";
        Console.ForegroundColor = GetTextColor(msg.Severity);
        Console.WriteLine($"{DateTime.Now,-19} {text}");
        Console.ResetColor();

        LogUtil.LogTextLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.Syscord_50AFE78E3C, new object?[] { text }));

        return Task.CompletedTask;
    }

    private static async Task RespondToThanksMessage(SocketUserMessage msg)
    {
        var channel = msg.Channel;
        await channel.TriggerTypingAsync();
        await Task.Delay(500).ConfigureAwait(false);

        var responses = new List<string>
        {
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse1),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse2),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse3),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse4),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse5),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse6),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse7),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse8),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse9),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse10),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse11),
        AppLocalization.Get(LocalizationKeys.DiscordThanksResponse12)
    };

        var randomResponse = responses[new Random().Next(responses.Count)];
        var finalResponse = $"{randomResponse}";

        await msg.Channel.SendMessageAsync(finalResponse).ConfigureAwait(false);
    }

    private static string TrimStatusEmoji(string channelName)
    {
        var onlineEmoji = SysCordSettings.Settings.OnlineEmoji;
        var offlineEmoji = SysCordSettings.Settings.OfflineEmoji;

        if (channelName.StartsWith(onlineEmoji))
        {
            return channelName[onlineEmoji.Length..].Trim();
        }

        if (channelName.StartsWith(offlineEmoji))
        {
            return channelName[offlineEmoji.Length..].Trim();
        }

        return channelName.Trim();
    }

    private Task Client_PresenceUpdated(SocketUser user, SocketPresence before, SocketPresence after)
    {
        return Task.CompletedTask;
    }

    private static void GrantXP(string userId)
    {
        var stats = LoadOrCreateStats();
        if (!stats.TryGetValue(userId, out var userStats))
        {
            userStats = new UserStats { Level = 1, XP = 0, LastXPGain = DateTime.MinValue };
            stats[userId] = userStats;
        }

        if (DateTime.UtcNow - userStats.LastXPGain < TimeSpan.FromMinutes(2))
            return;

        lock (SharedRandom)
        {
            userStats.XP += SharedRandom.Next(5, 11);
        }

        userStats.LastXPGain = DateTime.UtcNow;
        userStats.Level = Math.Max(1, userStats.Level);

        var requiredXP = GetRequiredXPForNextLevel(userStats.Level);
        while (userStats.XP >= requiredXP)
        {
            userStats.XP -= requiredXP;
            userStats.Level++;
            requiredXP = GetRequiredXPForNextLevel(userStats.Level);
        }

        SaveStats(stats);
    }

    private static int GetRequiredXPForNextLevel(int currentLevel) =>
        XpProgression.GetRequiredXPForNextLevel(currentLevel);

    private static Dictionary<string, UserStats> LoadOrCreateStats()
    {
        if (!File.Exists(StatsFilePath))
        {
            var emptyStats = new Dictionary<string, UserStats>();
            SaveStats(emptyStats);
            return emptyStats;
        }

        try
        {
            var json = File.ReadAllText(StatsFilePath);
            return JsonSerializer.Deserialize<Dictionary<string, UserStats>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static void SaveStats(Dictionary<string, UserStats> stats)
    {
        var json = JsonSerializer.Serialize(stats, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(StatsFilePath, json);
    }

    private async Task HandleMessageAsync(SocketMessage arg)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (arg is not SocketUserMessage msg)
                return;

            if (msg.Channel is SocketGuildChannel guildChannel)
            {
                if (Manager.BlacklistedServers.Contains(guildChannel.Guild.Id))
                {
                    await guildChannel.Guild.LeaveAsync();
                    return;
                }
            }

            if (msg.Author.Id == _client.CurrentUser.Id || msg.Author.IsBot)
                return;

            string thanksText = msg.Content.ToLower();
            if (SysCordSettings.Settings.ReplyToThanks &&
                (thanksText.Contains("thank") ||
                (thanksText.Contains("arigato") ||
                (thanksText.Contains("amazing") ||
                (thanksText.Contains("incredible") ||
                (thanksText.Contains("i love you") ||
                (thanksText.Contains("awesome") ||
                (thanksText.Contains("thanx")
                ))))))))
            {
                await SysCord<T>.RespondToThanksMessage(msg).ConfigureAwait(false);
                return;
            }

            if (SysCordSettings.Settings.AllowMentionPrefix)
            {
                int mentionPos = 0;
                if (msg.HasMentionPrefix(_client.CurrentUser, ref mentionPos))
                {
                    var mentionContext = new SocketCommandContext(_client, msg);
                    if (await TryHandleCommandAsync(msg, mentionContext, mentionPos).ConfigureAwait(false))
                        return;
                }
            }

            char[] allowedPrefixes = new[]
            {
    '$', '!', '.', '=', '%', '~', '-', '+', ',', '/', '?', '*', '^',
    '<', '>', '"', '`', '4', ';', ':'
};

            var correctPrefix = SysCordSettings.Settings.CommandPrefix;
            bool allowAnyPrefix = SysCordSettings.HubConfig.Discord.AllowAnyPrefix;
            string content = msg.Content;
            int argPos = 0;

            // --- STRICT MODE (AllowAnyPrefix = false) ---

            if (!allowAnyPrefix)
            {
                // If message doesn't start with ANY allowed prefix → it's just normal chat
                if (content.Length == 0 || !allowedPrefixes.Contains(content[0]))
                {
                    if (msg.Attachments.Count > 0)
                        await TryHandleAttachmentAsync(msg).ConfigureAwait(false);
                    return;
                }

                // Now we know it STARTS with a prefix-like symbol.
                // If it's NOT the correct prefix → show the error.
                if (!content.StartsWith(correctPrefix))
                {
                    await SafeSendMessageAsync(msg.Channel,
                        AppLocalization.Format(LocalizationKeys.DiscordIncorrectPrefix, msg.Author.Mention, correctPrefix));
                    return;
                }

                // Valid strict prefix
                argPos = correctPrefix.Length;
            }
            else
            {
                // AllowAnyPrefix = true → accept ANY allowed prefix OR the correct one.

                if (content.Length > 0 && allowedPrefixes.Contains(content[0]))
                {
                    argPos = 1;
                }
                else if (content.StartsWith(correctPrefix))
                {
                    argPos = correctPrefix.Length;
                }
                else
                {
                    // normal chatting → show Showdown info for attachments, then ignore
                    if (msg.Attachments.Count > 0)
                        await TryHandleAttachmentAsync(msg).ConfigureAwait(false);
                    return;
                }
            }

            // --- HANDLE COMMAND ---
            var context = new SocketCommandContext(_client, msg);
            if (SysCordSettings.Settings.EnableXPSystem)
                GrantXP(msg.Author.Id.ToString());

            var handled = await TryHandleCommandAsync(msg, context, argPos);
            if (handled)
                return;
        }
        catch (HttpException ex) when (ex.DiscordCode == DiscordErrorCode.InsufficientPermissions) // Missing Permissions
        {
            await Log(new LogMessage(LogSeverity.Warning, "Command", AppLocalization.Format(LocalizationKeys.LogMissingMessagePermission, arg.Channel.Name))).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await Log(new LogMessage(LogSeverity.Error, "Command", AppLocalization.Format(LocalizationKeys.LogUnhandledHandleMessage, ex.Message), ex)).ConfigureAwait(false);
        }
        finally
        {
            stopwatch.Stop();
            if (stopwatch.ElapsedMilliseconds > 1000) // Log if processing takes more than 1 second
            {
                await Log(new LogMessage(LogSeverity.Warning, "Gateway",
                    AppLocalization.Format(LocalizationKeys.LogGatewayHandlerBlocking, stopwatch.ElapsedMilliseconds, arg.Content[..Math.Min(arg.Content.Length, 100)]))).ConfigureAwait(false);
            }
        }
    }

    private async Task LoadLoggingAndEcho()
    {
        if (MessageChannelsLoaded)
        {
            await ApplyDiscordCustomStatusAsync().ConfigureAwait(false);
            return;
        }

        // Restore Echoes
        EchoModule.RestoreChannels(_client, Hub.Config.Discord);

        // Subscribe to queue status changes
        QueueMonitor<T>.OnQueueStatusChanged = async (isFull, currentCount, maxCount) =>
        {
            await EchoModule.SendQueueStatusEmbedAsync(isFull, currentCount, maxCount).ConfigureAwait(false);
        };

        // Restore Logging
        LogModule.RestoreLogging(_client, Hub.Config.Discord);
        TradeStartModule<T>.RestoreTradeStarting(_client);

        // Don't let it load more than once in case of Discord hiccups.
        await Log(new LogMessage(LogSeverity.Info, "LoadLoggingAndEcho()", AppLocalization.Get(LocalizationKeys.LogLoggingEchoLoaded))).ConfigureAwait(false);
        MessageChannelsLoaded = true;

        await ApplyDiscordCustomStatusAsync().ConfigureAwait(false);
    }

    private async Task ApplyDiscordCustomStatusAsync()
    {
        var status = GetLocalizedBotStatus(Hub.Config.Discord.BotGameStatus);
        await _client.SetCustomStatusAsync(status).ConfigureAwait(false);
    }

    private static string GetLocalizedBotStatus(string? configuredStatus)
    {
        const string EnglishDefault = "Trading Pokémon";
        const string SpanishDefault = "Tradeando Pokémon";

        var status = configuredStatus?.Trim();
        if (string.IsNullOrWhiteSpace(status) ||
            status.Equals(EnglishDefault, StringComparison.OrdinalIgnoreCase) ||
            status.Equals(SpanishDefault, StringComparison.OrdinalIgnoreCase))
        {
            return AppLocalization.Language == AppLanguage.Spanish
                ? SpanishDefault
                : EnglishDefault;
        }

        return status;
    }

    private async Task ApplyDiscordStatusAsync(UserStatus status)
    {
        await _client.SetStatusAsync(status).ConfigureAwait(false);
        await ApplyDiscordCustomStatusAsync().ConfigureAwait(false);
    }

    // If the gateway stays unhealthy longer than this, MonitorStatusAsync returns so the
    // supervisor loop in PokeBotRunnerImpl can build a fresh client. Generous enough to let
    // Discord.NET's own auto-reconnect recover from transient drops first.
    private static readonly TimeSpan DisconnectRestartThreshold = TimeSpan.FromSeconds(120);

    private async Task MonitorStatusAsync(CancellationToken token)
    {
        const int Interval = 20; // seconds

        // Check datetime for update
        UserStatus state = UserStatus.Idle;
        var lastConnected = DateTime.Now;
        while (!token.IsCancellationRequested)
        {
            if (_fatalGatewayClose)
                return;
            // --- Connection health watchdog ---
            // While connected, keep resetting the timer. If the gateway stays unhealthy for
            // too long, exit so the bot can be rebuilt from scratch rather than silently
            // sitting on a dead/disposed client (which previously required a full app restart).
            if (_client.ConnectionState == ConnectionState.Connected)
            {
                lastConnected = DateTime.Now;
            }
            else if (DateTime.Now - lastConnected > DisconnectRestartThreshold)
            {
                LogUtil.LogTextLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordGatewayHasBeenUnhealthy_DCD3019A33, new object?[] { DisconnectRestartThreshold.TotalSeconds }));
                return;
            }

            var time = DateTime.Now;
            var lastLogged = LogUtil.LastLogged;
            if (Hub.Config.Discord.BotColorStatusTradeOnly)
            {
                var recent = Hub.Bots.ToArray()
                    .Where(z => z.Config.InitialRoutine.IsTradeBot())
                    .MaxBy(z => z.LastTime);
                lastLogged = recent?.LastTime ?? time;
            }
            var delta = time - lastLogged;
            var gap = TimeSpan.FromSeconds(Interval) - delta;

            bool noQueue = !Hub.Queues.Info.GetCanQueue();
            if (gap <= TimeSpan.Zero)
            {
                var idle = noQueue ? UserStatus.DoNotDisturb : UserStatus.Idle;
                if (idle != state && await TrySetStatusAsync(idle).ConfigureAwait(false))
                    state = idle;
                await Task.Delay(2_000, token).ConfigureAwait(false);
                continue;
            }

            var active = noQueue ? UserStatus.DoNotDisturb : UserStatus.Online;
            if (active != state && await TrySetStatusAsync(active).ConfigureAwait(false))
                state = active;
            await Task.Delay(gap, token).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Updates the bot's presence without letting a transient gateway error tear down the
    /// status loop. Previously an exception here propagated out of MainAsync and permanently
    /// disposed the client. Returns true only if the status was actually applied.
    /// </summary>
    private async Task<bool> TrySetStatusAsync(UserStatus status)
    {
        if (_client.ConnectionState != ConnectionState.Connected)
            return false;
        try
        {
            await _client.SetStatusAsync(status).ConfigureAwait(false);
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
        catch (Exception ex)
        {
            LogUtil.LogTextLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.MonitorstatusasyncFailedToSetStatus_59C94F9720, new object?[] { ex.Message }));
            return false;
        }
    }


    private async Task TryHandleAttachmentAsync(SocketMessage msg)
    {
        var mgr = Manager;
        var cfg = mgr.Config;
        if (cfg.ConvertPKMToShowdownSet && (cfg.ConvertPKMReplyAnyChannel || mgr.CanUseCommandChannel(msg.Channel.Id)))
        {
            if (msg is SocketUserMessage userMessage)
            {
                foreach (var att in msg.Attachments)
                    await msg.Channel.RepostPKMAsShowdownAsync(att, userMessage).ConfigureAwait(false);
            }
        }
    }

    private async Task<bool> TryHandleCommandAsync(SocketUserMessage msg, SocketCommandContext context, int pos)
    {
        try
        {
            var AbuseSettings = Hub.Config.TradeAbuse;
            // Check if the user is in the bannedIDs list
            if (msg.Author is SocketGuildUser user && AbuseSettings.BannedIDs.List.Any(z => z.ID == user.Id))
            {
                await SysCord<T>.SafeSendMessageAsync(msg.Channel, AppLocalization.Format(LocalizationKeys.DiscordUserBannedFromBot, msg.Author.Mention)).ConfigureAwait(false);
                return true;
            }

            var mgr = Manager;
            if (!mgr.CanUseCommandUser(msg.Author.Id))
            {
                await SysCord<T>.SafeSendMessageAsync(msg.Channel, AppLocalization.Format(LocalizationKeys.DiscordUserNotPermitted, msg.Author.Mention)).ConfigureAwait(false);
                return true;
            }

            if (!mgr.CanUseCommandChannel(msg.Channel.Id) && msg.Author.Id != mgr.Owner && !IsAllowedDirectMessageCommand(msg, pos))
            {
                if (Hub.Config.Discord.ReplyCannotUseCommandInChannel)
                    await SysCord<T>.SafeSendMessageAsync(msg.Channel, AppLocalization.Format(LocalizationKeys.DiscordCannotUseCommandHere, msg.Author.Mention)).ConfigureAwait(false);
                return true;
            }

            var guild = msg.Channel is SocketGuildChannel g ? g.Guild.Name : AppLocalization.Get(LocalizationKeys.DiscordUnknownGuild);
            await Log(new LogMessage(LogSeverity.Info, "Command", AppLocalization.Format(LocalizationKeys.LogExecutingCommand, guild, msg.Channel.Name, msg.Author.Username, msg))).ConfigureAwait(false);

            var result = await _commands.ExecuteAsync(context, pos, _services).ConfigureAwait(false);

            if (result.Error == CommandError.UnknownCommand)
                return false;

            if (!result.IsSuccess)
                await SafeSendMessageAsync(msg.Channel, FormatCommandErrorMessage(msg, result)).ConfigureAwait(false);

            return true;
        }
        catch (Exception ex)
        {
            await Log(new LogMessage(LogSeverity.Error, "Command", AppLocalization.Format(LocalizationKeys.LogErrorExecutingCommand, ex.Message), ex)).ConfigureAwait(false);
            return false;
        }
    }

    private static bool IsAllowedDirectMessageCommand(SocketUserMessage msg, int pos)
    {
        if (msg.Channel is not IDMChannel)
            return false;

        var content = msg.Content;
        if ((uint)pos >= (uint)content.Length)
            return false;

        var command = content[pos..].TrimStart().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return command is not null &&
               (command.Equals("profile", StringComparison.OrdinalIgnoreCase) ||
                command.Equals("tp", StringComparison.OrdinalIgnoreCase));
    }

    private static string FormatCommandErrorMessage(SocketUserMessage msg, global::Discord.Commands.IResult result)
    {
        if (IsTooFewParametersError(result))
            return AppLocalization.Format(LocalizationKeys.DiscordCommandTooFewParameters, msg.Author.Mention);

        if (IsTooManyParametersError(result))
            return AppLocalization.Format(LocalizationKeys.DiscordCommandTooManyParameters, msg.Author.Mention);

        return result.ErrorReason;
    }

    private static bool IsTooFewParametersError(global::Discord.Commands.IResult result)
    {
        return result.Error == CommandError.BadArgCount &&
               result.ErrorReason.Contains("too few parameters", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTooManyParametersError(global::Discord.Commands.IResult result)
    {
        return result.Error == CommandError.BadArgCount &&
               result.ErrorReason.Contains("too many parameters", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task SafeSendMessageAsync(IMessageChannel channel, string message)
    {
        try
        {
            await channel.SendMessageAsync(message).ConfigureAwait(false);
        }
        catch (HttpException ex) when (ex.DiscordCode == DiscordErrorCode.InsufficientPermissions) // Missing Permissions
        {
            await Log(new LogMessage(LogSeverity.Warning, "Command", AppLocalization.Format(LocalizationKeys.LogMissingSendPermission, channel.Name))).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await Log(new LogMessage(LogSeverity.Error, "Command", AppLocalization.Format(LocalizationKeys.LogErrorSendingMessage, ex.Message), ex)).ConfigureAwait(false);
        }
    }
}
