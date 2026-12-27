using System;
using System.Threading;
using System.Threading.Tasks;
using SysBot.Base;
using SysBot.Pokemon.Localization;
using static SysBot.Base.SwitchButton;
using static SysBot.Pokemon.PokeDataOffsetsLGPE;

namespace SysBot.Pokemon;

/// <summary>Observed LGPE screen state, not a guess about an overlay or selection.</summary>
public readonly record struct LgpeScreenState(bool IsOverworld, ushort Screen);

/// <summary>Recovery flow shared by the real LGPE executor and regression tests.</summary>
public static class LgpeGameRecovery
{
    public static async Task PrepareRightJoyConAsync(
        Func<byte[], CancellationToken, Task> send,
        Func<int, CancellationToken, Task> delay,
        bool useCrLf,
        CancellationToken token)
    {
        // sys-botbase configure controllerType ALWAYS detaches the current virtual
        // controller, including when the requested type is unchanged.
        // https://github.com/olliz0r/sys-botbase/blob/ae13548c587b75abf54f32032ad8d52f51eda05e/sys-botbase/source/main.c#L489-L493
        // Configure once on HOME, then send neutral input to attach it before A.
        await send(SwitchCommand.Configure(SwitchConfigureParameter.controllerType, (int)ControllerType.JoyRight1, useCrLf), token).ConfigureAwait(false);
        await send(SwitchCommand.SetStick(SwitchStick.RIGHT, 0, 0, useCrLf), token).ConfigureAwait(false);
        await delay(1_500, token).ConfigureAwait(false);
    }

    public static async Task StartGameAsync(
        TimingSettings timing,
        Func<byte[], CancellationToken, Task> send,
        Func<SwitchButton, int, CancellationToken, Task> click,
        Func<int, CancellationToken, Task> delay,
        Func<CancellationToken, Task<bool>> isOverworld,
        Action<string> log,
        bool useCrLf,
        TimeSpan timeout,
        CancellationToken token)
    {
        log("Seleccionando el Joy-Con derecho para iniciar LGPE.");
        await PrepareRightJoyConAsync(send, delay, useCrLf, token).ConfigureAwait(false);

        var loadProfile = timing.ProfileSelectionRequired ? timing.ExtraTimeLoadProfile : 0;
        await click(A, 1_000 + loadProfile, token).ConfigureAwait(false);
        if (timing.AvoidSystemUpdate)
        {
            await click(DUP, 600, token).ConfigureAwait(false);
            await click(A, 1_000 + timing.ExtraTimeLoadProfile, token).ConfigureAwait(false);
        }
        if (timing.ProfileSelectionRequired)
        {
            await click(A, 1_000, token).ConfigureAwait(false);
            await click(A, 1_000, token).ConfigureAwait(false);
        }
        if (timing.CheckGameDelay)
            await delay(2_000 + timing.ExtraTimeCheckGame, token).ConfigureAwait(false);

        await click(A, 600, token).ConfigureAwait(false);
        log("¡Reiniciando el juego!");
        await delay(4_000 + timing.ExtraTimeLoadGame, token).ConfigureAwait(false);

        // Do not send configure controllerType or detachController here. Either
        // destroys the controller that we attached before launching LGPE.
        log("Esperando la selección de mando y el overworld de LGPE.");
        await WaitForStartupAsync(isOverworld, ct => click(A, 1_000, ct), timeout, token).ConfigureAwait(false);
        log("¡De vuelta en el overworld!");
    }

    public static async Task WaitForStartupAsync(
        Func<CancellationToken, Task<bool>> isOverworld,
        Func<CancellationToken, Task> advance,
        TimeSpan timeout,
        CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        var ct = deadline.Token;
        try
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                if (await isOverworld(ct).ConfigureAwait(false))
                {
                    ct.ThrowIfCancellationRequested();
                    return;
                }
                await advance(ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new LgpeRecoveryException("LGPE no regresó al overworld dentro del tiempo límite. Revisa la pantalla de selección de mando.");
        }
    }

    // The screen offset does not identify all confirmation overlays. Treat
    // known navigation screens as cancellation-only instead of selecting a
    // Pokémon or another menu entry with A.
    private static bool IsNavigationScreen(ushort screen) =>
        screen == Boxscreen || screen == menuscreen || screen == MysteryGiftscreen ||
        screen == scrollscreen || screen == SelectFarawayscreen ||
        screen == waitingtotradescreen || screen == waitingtotradescreen2 ||
        screen == savescreen || screen == savescreen2;

    public static async Task<bool> TryExitTradeAsync(
        Func<CancellationToken, Task<LgpeScreenState>> readState,
        Func<SwitchButton, int, CancellationToken, Task> click,
        Func<int, CancellationToken, Task> delay,
        Action<string> log,
        CancellationToken token)
    {
        async Task<LgpeScreenState> State()
        {
            token.ThrowIfCancellationRequested();
            return await readState(token).ConfigureAwait(false);
        }

        var state = await State().ConfigureAwait(false);
        if (state.IsOverworld)
            return true;

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            log($"Intento de salida #{attempt}");
            log($"Estado de pantalla LGPE al salir: 0x{state.Screen:X4}");

            var confirmed = false;
            for (int step = 0; step < 5; step++)
            {
                // Recheck after transitions/delays; do not send extra buttons
                // after reaching the overworld.
                state = await State().ConfigureAwait(false);
                if (state.IsOverworld)
                    return true;

                var before = state.Screen;
                await click(B, 2_000, token).ConfigureAwait(false);
                state = await State().ConfigureAwait(false);
                if (state.IsOverworld)
                    return true;

                log($"Transición LGPE con B: 0x{before:X4} -> 0x{state.Screen:X4}");
                if (!confirmed && IsNavigationScreen(before) && state.Screen != before && !IsNavigationScreen(state.Screen))
                {
                    // A single confirmation is allowed only after B visibly
                    // changes the RAM screen to an unclassified dialog.
                    // Never press A while still on 0xF080 (box).
                    state = await State().ConfigureAwait(false);
                    if (state.IsOverworld)
                        return true;
                    if (state.Screen != before && !IsNavigationScreen(state.Screen))
                    {
                        confirmed = true;
                        log("Presionando A para salir...");
                        await click(A, 6_000, token).ConfigureAwait(false);
                        state = await State().ConfigureAwait(false);
                        if (state.IsOverworld)
                            return true;
                    }
                }
            }

            // Give post-trade animations, saving, or a slow connection time
            // to settle before another bounded exit attempt.
            await delay(8_000, token).ConfigureAwait(false);
            state = await State().ConfigureAwait(false);
            if (state.IsOverworld)
                return true;
        }

        return false;
    }
}

public sealed class LgpeRecoveryException : Exception
{
    public LgpeRecoveryException(string message, Exception? inner = null)
        : base(AppLocalization.LocalizeLogMessage(message), inner) { }
}
