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

    /// <summary>Move off the default nearby-player choice before confirming Internet trade.</summary>
    public static async Task SelectFarawayPlayersAsync(
        Func<SwitchStick, short, short, int, CancellationToken, Task> stick,
        Func<SwitchButton, int, CancellationToken, Task> click,
        CancellationToken token)
    {
        // A zero-duration pulse may be missed between game input frames.
        // Hold briefly, release, and allow selection to settle before A.
        await stick(SwitchStick.RIGHT, 0, -30000, 150, token).ConfigureAwait(false);
        await stick(SwitchStick.RIGHT, 0, 0, 250, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        await click(A, 10_000, token).ConfigureAwait(false);
    }

    // A trade confirmation can briefly report the box/menu screen while the
    // warning and trade animation are starting. Do not treat that single RAM
    // sample as proof that the partner left, or send B during the animation.
    // Once navigation/overworld is observed, stop confirming with A and wait
    // passively for a slot change. The caller validates the received Pokémon.
    public static async Task<PokeTradeResult> ConfirmTradeAsync(
        Func<CancellationToken, Task<bool>> slotChanged,
        Func<CancellationToken, Task<LgpeScreenState>> readState,
        Func<SwitchButton, int, CancellationToken, Task> click,
        Func<int, CancellationToken, Task> delay,
        Action<string> log,
        Action<int> progress,
        int animationWaitSeconds,
        CancellationToken token)
    {
        async Task<PokeTradeResult> Received()
        {
            log("Cambio detectado en la Ranura 1");
            progress(92);
            await delay(15_000, token).ConfigureAwait(false);
            return PokeTradeResult.Success;
        }

        static bool MayHaveLeft(LgpeScreenState state) =>
            state.IsOverworld || state.Screen == Boxscreen || state.Screen == menuscreen;

        token.ThrowIfCancellationRequested();
        log("Confirmando e iniciando el intercambio...");
        progress(76);
        await click(A, 3_000, token).ConfigureAwait(false);
        for (int attempt = 0; attempt < 10; attempt++)
        {
            token.ThrowIfCancellationRequested();
            if (await slotChanged(token).ConfigureAwait(false))
                return await Received().ConfigureAwait(false);

            if (MayHaveLeft(await readState(token).ConfigureAwait(false)))
            {
                log("LGPE mostró una pantalla de navegación durante la confirmación. Esperando el resultado del intercambio sin pulsar botones.");
                break;
            }
            await click(A, 1_500, token).ConfigureAwait(false);
        }

        log("Revisando si se recibió un Pokémon en la Ranura 1");
        progress(85);
        // The recorded warning, animation and saving lasted over twenty
        // seconds. Always allow enough time even with a short custom setting.
        var waitSeconds = Math.Max(30, animationWaitSeconds);
        for (int elapsed = 0; ; elapsed++)
        {
            token.ThrowIfCancellationRequested();
            if (await slotChanged(token).ConfigureAwait(false))
                return await Received().ConfigureAwait(false);
            if (elapsed >= waitSeconds)
                break;
            await delay(1_000, token).ConfigureAwait(false);
        }

        var finalState = await readState(token).ConfigureAwait(false);
        // Recheck after the final screen read to catch a change during it.
        if (await slotChanged(token).ConfigureAwait(false))
            return await Received().ConfigureAwait(false);
        log("No se detectó un cambio en la Ranura 1.");
        progress(0);
        return MayHaveLeft(finalState) ? PokeTradeResult.TrainerLeft : PokeTradeResult.TrainerTooSlow;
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
        ushort? previousScreen = null;
        bool reachedMenuThisAttempt = false;

        async Task<LgpeScreenState> State()
        {
            token.ThrowIfCancellationRequested();
            var observed = await readState(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!observed.IsOverworld && observed.Screen == menuscreen &&
                previousScreen.HasValue && previousScreen.Value != menuscreen)
                reachedMenuThisAttempt = true;
            previousScreen = observed.Screen;
            return observed;
        }

        var state = await State().ConfigureAwait(false);
        if (state.IsOverworld)
            return true;

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            reachedMenuThisAttempt = false;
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
                        var beforeA = state.Screen;
                        await click(A, 6_000, token).ConfigureAwait(false);
                        state = await State().ConfigureAwait(false);
                        if (state.IsOverworld)
                            return true;
                        log($"Transición LGPE con A: 0x{beforeA:X4} -> 0x{state.Screen:X4}");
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

        // The tester's canceled trade reached 0xD080 (the ordinary menu)
        // near the end of attempt 3, but the exhausted trade exit budget
        // immediately forced a restart. Finish backing out of that menu
        // once, without resetting the exit budget or pressing A again.
        if (reachedMenuThisAttempt && state.Screen == menuscreen)
        {
            log("LGPE llegó al menú en el último intento. Intentando regresar al overworld sin reiniciar.");
            for (int step = 0; step < 5; step++)
            {
                state = await State().ConfigureAwait(false);
                if (state.IsOverworld)
                    return true;
                if (state.Screen != menuscreen)
                {
                    // A transitional screen may precede overworld readiness.
                    // Wait once, then stop rather than sending an unverified input.
                    await delay(2_000, token).ConfigureAwait(false);
                    state = await State().ConfigureAwait(false);
                    if (state.IsOverworld)
                        return true;
                    if (state.Screen != menuscreen)
                        return false;
                }
                await click(B, 2_000, token).ConfigureAwait(false);
                state = await State().ConfigureAwait(false);
                if (state.IsOverworld)
                    return true;
                log($"Transición LGPE con B: 0x{menuscreen:X4} -> 0x{state.Screen:X4}");
            }

            // A last B can start a slow transition back to gameplay.
            await delay(2_000, token).ConfigureAwait(false);
            if ((await State().ConfigureAwait(false)).IsOverworld)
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
