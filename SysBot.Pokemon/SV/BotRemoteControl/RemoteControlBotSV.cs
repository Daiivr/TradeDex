using SysBot.Base;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SysBot.Pokemon;

public class RemoteControlBotSV(PokeBotState Config) : PokeRoutineExecutor9SV(Config)
{
    public override async Task HardStop()
    {
        await SetStick(SwitchStick.LEFT, 0, 0, 0_500, CancellationToken.None).ConfigureAwait(false); // reset
        await CleanExit(CancellationToken.None).ConfigureAwait(false);
    }

    public override async Task MainLoop(CancellationToken token)
    {
        try
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IdentificandoLosDatosDelEntrenador_43F70AC76B));
            await IdentifyTrainer(token).ConfigureAwait(false);

            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IniciandoElBuclePrincipalLuego_BA75DA0126));
            Config.IterateNextRoutine();
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(1_000, token).ConfigureAwait(false);
                ReportStatus();
            }
        }
        catch (Exception e)
        {
            Log(e.Message);
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FinalizandoElBucleDe_95B33411F8, new object?[] { nameof(RemoteControlBotSV) }));
        await HardStop().ConfigureAwait(false);
    }

    public override async Task RebootAndStop(CancellationToken t)
    {
        await ReOpenGame(new PokeTradeHubConfig(), t).ConfigureAwait(false);
        await HardStop().ConfigureAwait(false);

        await Task.Delay(2_000, t).ConfigureAwait(false);
        if (!t.IsCancellationRequested)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ReiniciandoElBuclePrincipal_3DE4AC3787));
            await MainLoop(t).ConfigureAwait(false);
        }
    }

    private class DummyReset : IBotStateSettings
    {
        public bool ScreenOff => true;
    }
}
