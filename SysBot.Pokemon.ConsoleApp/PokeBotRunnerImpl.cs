using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Discord;
using SysBot.Pokemon.Twitch;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SysBot.Pokemon.ConsoleApp;

/// <summary>
/// Bot Environment implementation with Integrations added.
/// </summary>
public class PokeBotRunnerImpl<T> : PokeBotRunner<T>, IDisposable where T : PKM, new()
{
    private TwitchBot<T>? twitch;
    private readonly ProgramConfig _config;

    public PokeBotRunnerImpl(PokeTradeHub<T> hub, BotFactory<T> fac, ProgramConfig config) : base(hub, fac)
    {
        _config = config;
    }

    protected override void AddIntegrations()
    {
        AddDiscordBot(Hub.Config.Discord);
        twitch ??= TwitchBot<T>.StartConfigured(Hub);
    }

    private void AddDiscordBot(DiscordSettings config)
    {
        var token = config.Token;
        if (string.IsNullOrWhiteSpace(token))
            return;

        // Supervise the Discord client so a terminal failure rebuilds it instead of leaving
        // the bot permanently offline until the process restarts. See WinForms PokeBotRunnerImpl.
        _ = Task.Run(() => RunDiscordBotSupervisedAsync(token));
    }

    private async Task RunDiscordBotSupervisedAsync(string apiToken)
    {
        int consecutiveFailures = 0;
        while (true)
        {
            try
            {
                var bot = new SysCord<T>(this, _config);
                await bot.MainAsync(apiToken, CancellationToken.None).ConfigureAwait(false);
                consecutiveFailures = 0;
            }
            catch (Exception ex)
            {
                consecutiveFailures++;
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientTerminatedUnexpectedly_FF1F1A00ED, new object?[] { ex.Message }), "SysCord");
            }

            int delaySeconds = System.Math.Min(60, 5 * (int)System.Math.Pow(2, System.Math.Min(consecutiveFailures, 4)));
            LogUtil.LogTextLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RecreatingDiscordClientIn_C3DA833D7E, new object?[] { delaySeconds }));
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds)).ConfigureAwait(false);
        }
    }

    public void Dispose() => twitch?.Dispose();
}
