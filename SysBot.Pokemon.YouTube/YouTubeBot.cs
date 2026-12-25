using Google.Apis.YouTube.v3.Data;
using PKHeX.Core;
using StreamingClient.Base.Util;
using SysBot.Base;
using SysBot.Pokemon.Localization;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YouTube.Base;
using YouTube.Base.Clients;

namespace SysBot.Pokemon.YouTube;

public class YouTubeBot<T> : IDisposable where T : PKM, new()
{
    private readonly PokeTradeHub<T> Hub;

    private readonly YouTubeSettings Settings;

    private ChatClient? client;
    private Action<string>? _echoForwarder;
    private bool _disposed;

    public YouTubeBot(YouTubeSettings settings, PokeTradeHub<T> hub)
    {
        Hub = hub;
        Settings = settings;
        Logger.LogOccurred += Logger_LogOccurred;

        Task.Run(async () =>
        {
            try
            {
                var connection = await YouTubeConnection.ConnectViaLocalhostOAuthBrowser(Settings.ClientID, Settings.ClientSecret, Scopes.scopes, true).ConfigureAwait(false);
                if (connection == null)
                    return;

                var channel = await connection.Channels.GetChannelByID(Settings.ChannelID).ConfigureAwait(false);
                if (channel == null)
                    return;

                client = new ChatClient(connection);
                client.OnMessagesReceived += Client_OnMessagesReceived;

                _echoForwarder = msg => client.SendMessage(Localize(msg));
                EchoUtil.Forwarders.Add(_echoForwarder);

                if (await client.Connect().ConfigureAwait(false))
                    await Task.Delay(-1).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogUtil.LogError(ex.Message, nameof(YouTubeBot<T>));
            }
        });
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        Logger.LogOccurred -= Logger_LogOccurred;

        if (client != null)
            client.OnMessagesReceived -= Client_OnMessagesReceived;

        if (_echoForwarder != null)
        {
            EchoUtil.Forwarders.Remove(_echoForwarder);
            _echoForwarder = null;
        }
    }

    private TradeQueueInfo<T> Info => Hub.Queues.Info;

    public void StartingDistribution(string message)
    {
        Task.Run(async () =>
        {
            if (client == null) return;
            await client.SendMessage("5...").ConfigureAwait(false);
            await Task.Delay(1_000).ConfigureAwait(false);
            await client.SendMessage("4...").ConfigureAwait(false);
            await Task.Delay(1_000).ConfigureAwait(false);
            await client.SendMessage("3...").ConfigureAwait(false);
            await Task.Delay(1_000).ConfigureAwait(false);
            await client.SendMessage("2...").ConfigureAwait(false);
            await Task.Delay(1_000).ConfigureAwait(false);
            await client.SendMessage("1...").ConfigureAwait(false);
            await Task.Delay(1_000).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(message))
                await client.SendMessage(Localize(message)).ConfigureAwait(false);
        });
    }

    private static void Logger_LogOccurred(object? sender, Log e)
    {
        LogUtil.LogError(e.Message, nameof(YouTubeBot<T>));
    }

    private void Client_OnMessagesReceived(object? sender, IEnumerable<LiveChatMessage> messages)
    {
        foreach (var message in messages)
        {
            var msg = message.Snippet.TextMessageDetails.MessageText;
            try
            {
                var space = msg.IndexOf(' ');
                if (space < 0)
                    return;

                var cmd = msg[..(space + 1)];
                var args = msg[(space + 1)..];

                var response = HandleCommand(message, cmd, args);
                if (response.Length == 0)
                    return;
                client?.SendMessage(Localize(response));
            }
            catch
            {
                // ignored
            }
        }
    }

    private string HandleCommand(LiveChatMessage m, string cmd, string args)
    {
        if (!m.AuthorDetails.IsChatOwner.Equals(true) && Settings.IsSudo(m.AuthorDetails.DisplayName))
            return string.Empty; // sudo only commands

        if (args.Length > 0)
            return global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.CommandsDonUseArgumentsTry_8DA12C4744);

        return cmd switch
        {
            "pr" => (Info.Hub.Ledy.Pool.Reload(Hub.Config.Folder.DistributeFolder)
                ? global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ReloadedFromFolderPoolCount_A4FC86324B, new object?[] { Info.Hub.Ledy.Pool.Count })
                : global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToReloadFromFolder_DE6DF0EC4E)),

            "pc" => global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ThePoolCountIs_B9E6EF882F, new object?[] { Info.Hub.Ledy.Pool.Count }),

            _ => string.Empty,
        };
    }

    private static string Localize(string message) => AppLocalization.LocalizeRuntimeMessage(message);
}
