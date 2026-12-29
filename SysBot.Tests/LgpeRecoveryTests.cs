using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SysBot.Base;
using SysBot.Pokemon;
using SysBot.Pokemon.Localization;
using Xunit;

namespace SysBot.Tests;

[Collection("Application language")]
public sealed class LgpeRecoveryTests
{
    private const ushort Box = 0xF080;
    private const ushort Menu = 0xD080;
    private const ushort Dialog = 0x7777; // Simulated changed/unclassified state, not a real LGPE offset.

    [Fact]
    public async Task InternetTradeSelectionHoldsAndSettlesBeforeConfirming()
    {
        var commands = new List<string>();
        await LgpeGameRecovery.SelectFarawayPlayersAsync(
            (stick, x, y, ms, _) => { commands.Add($"{stick}:{x}:{y}:{ms}"); return Task.CompletedTask; },
            (button, ms, _) => { commands.Add($"{button}:{ms}"); return Task.CompletedTask; },
            CancellationToken.None);
        Assert.Equal(new[] { "RIGHT:0:-30000:150", "RIGHT:0:0:250", "A:10000" }, commands);
    }

    [Fact]
    public async Task InternetTradeDoesNotConfirmIfDirectionCommandFails()
    {
        var confirms = 0;
        await Assert.ThrowsAsync<System.Net.Sockets.SocketException>(() => LgpeGameRecovery.SelectFarawayPlayersAsync(
            (_, _, _, _, _) => throw new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.TimedOut),
            (_, _, _) => { confirms++; return Task.CompletedTask; }, CancellationToken.None));
        Assert.Equal(0, confirms);
    }

    [Fact]
    public async Task FailedMemoryReadDuringConfirmationNeverAdvancesOrReportsSuccess()
    {
        var buttons = new List<SwitchButton>();
        var progress = new List<int>();
        var ex = await Assert.ThrowsAsync<System.Net.Sockets.SocketException>(() => LgpeGameRecovery.ConfirmTradeAsync(
            _ => throw new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.TimedOut),
            _ => throw new InvalidOperationException("No screen reads after a socket failure."),
            (button, _, _) => { buttons.Add(button); return Task.CompletedTask; },
            (_, _) => Task.CompletedTask, _ => { }, progress.Add, 25, CancellationToken.None));
        Assert.Equal(System.Net.Sockets.SocketError.TimedOut, ex.SocketErrorCode);
        Assert.Equal(new[] { SwitchButton.A }, buttons);
        Assert.DoesNotContain(92, progress);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task FullLaunchAttachesRightJoyConBeforeAnyInputAndNeverDetachesItDuringStartup(bool profile, bool crlf)
    {
        var events = new List<string>();
        var aPresses = 0;
        var attached = false;
        var launched = false;
        var readyAfter = profile ? 8 : 4;
        var timing = new TimingSettings
        {
            AvoidSystemUpdate = profile,
            ProfileSelectionRequired = profile,
            CheckGameDelay = profile,
        };

        await LgpeGameRecovery.StartGameAsync(
            timing,
            (bytes, _) =>
            {
                var command = Encoding.ASCII.GetString(bytes);
                if (crlf)
                    Assert.EndsWith("\r\n", command);
                else
                    Assert.DoesNotContain("\r\n", command);
                var trimmed = command.Trim();
                events.Add(trimmed);
                // Model the real sys-botbase configure controllerType side effect.
                if (trimmed.StartsWith("configure controllerType") || trimmed.Contains("detachController"))
                {
                    Assert.False(launched, "Neither command can be issued once LGPE has launched.");
                    attached = false;
                }
                else if (trimmed == "setStick RIGHT 0 0")
                    attached = true;
                return Task.CompletedTask;
            },
            (button, _, _) =>
            {
                Assert.True(attached, "Controller must be actively attached before button input.");
                launched = true;
                events.Add(button.ToString());
                if (button == SwitchButton.A)
                    aPresses++;
                return Task.CompletedTask;
            },
            (ms, _) => { events.Add($"wait:{ms}"); return Task.CompletedTask; },
            _ => Task.FromResult(aPresses >= readyAfter),
            _ => { }, crlf, TimeSpan.FromSeconds(5), CancellationToken.None);

        Assert.Equal("configure controllerType 1", events[0]);
        Assert.Equal("setStick RIGHT 0 0", events[1]);
        Assert.Equal("wait:1500", events[2]);
        Assert.Equal("A", events[3]);
        Assert.Single(events.Where(e => e.StartsWith("configure controllerType")));
        Assert.DoesNotContain(events, e => e.Contains("detachController"));
        Assert.Equal(readyAfter, aPresses);
    }

    [Theory]
    [InlineData(Box)]
    [InlineData(Menu)]
    public async Task TradeAnimationAfterNavigationSampleIsNotReportedAsTrainerLeft(ushort screen)
    {
        // The recording shows the box briefly, followed by the warning,
        // actual trade animation and saving. Slot changes slowly afterward.
        var presses = new List<SwitchButton>();
        var logs = new List<string>();
        var elapsed = 0;
        var progress = new List<int>();
        var result = await LgpeGameRecovery.ConfirmTradeAsync(
            _ => Task.FromResult(elapsed >= 25_000),
            _ => Task.FromResult(new LgpeScreenState(false, screen)),
            (button, ms, _) => { presses.Add(button); elapsed += ms; return Task.CompletedTask; },
            (ms, _) => { elapsed += ms; return Task.CompletedTask; },
            logs.Add, progress.Add, 5, CancellationToken.None);
        Assert.Equal(PokeTradeResult.Success, result);
        Assert.Equal(new[] { SwitchButton.A }, presses);
        Assert.Contains(92, progress);
        Assert.True(elapsed >= 40_000);
        Assert.Contains(logs, l => l.Contains("sin pulsar botones"));
    }

    [Theory]
    [InlineData(Box, false, PokeTradeResult.TrainerLeft)]
    [InlineData(Menu, false, PokeTradeResult.TrainerLeft)]
    [InlineData(0, true, PokeTradeResult.TrainerLeft)]
    [InlineData(Dialog, false, PokeTradeResult.TrainerTooSlow)]
    public async Task NoSlotChangeEventuallyReturnsFailureWithoutBlindCancellation(ushort screen, bool world, PokeTradeResult expected)
    {
        var buttons = new List<SwitchButton>();
        var polls = 0;
        var result = await LgpeGameRecovery.ConfirmTradeAsync(
            _ => Task.FromResult(false),
            _ => Task.FromResult(new LgpeScreenState(world, screen)),
            (button, _, _) => { buttons.Add(button); return Task.CompletedTask; },
            (ms, _) => { if (ms == 1000) polls++; return Task.CompletedTask; },
            _ => { }, _ => { }, 4, CancellationToken.None);
        Assert.Equal(expected, result);
        Assert.Equal(30, polls);
        Assert.All(buttons, b => Assert.Equal(SwitchButton.A, b));
        Assert.Equal(expected == PokeTradeResult.TrainerLeft ? 1 : 11, buttons.Count);
    }

    [Fact]
    public async Task SlotChangeBeforeNavigationTakesPriority()
    {
        var presses = new List<SwitchButton>();
        var result = await LgpeGameRecovery.ConfirmTradeAsync(
            _ => Task.FromResult(true),
            _ => throw new InvalidOperationException("Do not read navigation when slot already changed."),
            (button, _, _) => { presses.Add(button); return Task.CompletedTask; },
            (_, _) => Task.CompletedTask, _ => { }, _ => { }, 25, CancellationToken.None);
        Assert.Equal(PokeTradeResult.Success, result);
        Assert.Equal(new[] { SwitchButton.A }, presses);
    }

    [Fact]
    public async Task OperatorCanCancelPassiveTradeWait()
    {
        using var cts = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => LgpeGameRecovery.ConfirmTradeAsync(
            _ => Task.FromResult(false),
            _ => Task.FromResult(new LgpeScreenState(false, Box)),
            (_, _, _) => Task.CompletedTask,
            (_, ct) => { cts.Cancel(); return Task.FromCanceled(ct); },
            _ => { }, _ => { }, 25, cts.Token));
    }

    [Fact]
    public async Task ControllerScreenCannotHangForever()
    {
        AppLocalization.SetLanguage(AppLanguage.English);
        var advanceStarted = false;
        var exception = await Assert.ThrowsAsync<LgpeRecoveryException>(() =>
            LgpeGameRecovery.WaitForStartupAsync(
                _ => Task.FromResult(false),
                async ct => { advanceStarted = true; await Task.Delay(Timeout.Infinite, ct); },
                TimeSpan.FromMilliseconds(250),
                CancellationToken.None));

        Assert.True(advanceStarted);
        Assert.Contains("timeout", exception.Message);
    }

    [Fact]
    public async Task StartupTimeoutAlsoBoundsAnUnresponsiveRead()
    {
        await Assert.ThrowsAsync<LgpeRecoveryException>(() =>
            LgpeGameRecovery.WaitForStartupAsync(
                async ct => { await Task.Delay(Timeout.Infinite, ct); return false; },
                _ => throw new InvalidOperationException("No input should occur."),
                TimeSpan.FromMilliseconds(250),
                CancellationToken.None));
    }

    [Fact]
    public async Task StartupHonorsOperatorStopWithoutReportingTimeout()
    {
        using var cts = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            LgpeGameRecovery.WaitForStartupAsync(
                _ => Task.FromResult(false),
                ct => { cts.Cancel(); return Task.FromCanceled(ct); },
                TimeSpan.FromSeconds(5),
                cts.Token));
    }

    [Fact]
    public async Task ExistingOverworldDoesNotReceiveExtraInput()
    {
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(new LgpeScreenState(true, 0)),
            (_, _, _) => throw new InvalidOperationException(),
            (_, _) => throw new InvalidOperationException(),
            _ => throw new InvalidOperationException(),
            CancellationToken.None);
        Assert.True(ok);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public async Task ExitStopsAsSoonAsOverworldIsDetected(int readyAfter)
    {
        var presses = new List<SwitchButton>();
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(new LgpeScreenState(presses.Count == readyAfter, Box)),
            (button, _, _) => { presses.Add(button); return Task.CompletedTask; },
            (_, _) => Task.CompletedTask,
            _ => { },
            CancellationToken.None);
        Assert.True(ok);
        Assert.Equal(readyAfter, presses.Count);
        Assert.All(presses, b => Assert.Equal(SwitchButton.B, b));
    }

    [Theory]
    [InlineData(Box)]
    [InlineData(Menu)]
    [InlineData(Dialog)]
    public async Task UnchangedScreenNeverReceivesBlindAAndTriggersBoundedRestart(ushort screen)
    {
        var presses = new List<SwitchButton>();
        var logs = new List<string>();
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(new LgpeScreenState(false, screen)),
            (button, _, _) => { presses.Add(button); return Task.CompletedTask; },
            (_, _) => Task.CompletedTask,
            logs.Add,
            CancellationToken.None);
        Assert.False(ok);
        Assert.Equal(15, presses.Count);
        Assert.All(presses, b => Assert.Equal(SwitchButton.B, b));
        Assert.Equal(3, logs.Count(l => l.StartsWith("Intento de salida #")));
        Assert.Contains(logs, l => l.Contains($"0x{screen:X4} -> 0x{screen:X4}"));
    }

    [Fact]
    public async Task BoxToMenuTransitionIsBackedOutRatherThanSelected()
    {
        var presses = new List<SwitchButton>();
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(new LgpeScreenState(presses.Count == 2, presses.Count == 0 ? Box : Menu)),
            (button, _, _) => { presses.Add(button); return Task.CompletedTask; },
            (_, _) => Task.CompletedTask,
            _ => { },
            CancellationToken.None);
        Assert.True(ok);
        Assert.Equal(new[] { SwitchButton.B, SwitchButton.B }, presses);
    }

    [Fact]
    public async Task OnlyChangedUnclassifiedDialogReceivesOneConfirmation()
    {
        var presses = new List<SwitchButton>();
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(new LgpeScreenState(presses.Count == 3, presses.Count switch { 0 => Box, 1 => Dialog, _ => Menu })),
            (button, _, _) => { presses.Add(button); return Task.CompletedTask; },
            (_, _) => Task.CompletedTask,
            _ => { },
            CancellationToken.None);
        Assert.True(ok);
        Assert.Equal(new[] { SwitchButton.B, SwitchButton.A, SwitchButton.B }, presses);
    }

    [Fact]
    public async Task RepeatedMenuToDialogTransitionsCannotGenerateMoreThanOneAEachAttempt()
    {
        ushort screen = Box;
        int confirmations = 0;
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(new LgpeScreenState(false, screen)),
            (button, _, _) =>
            {
                if (button == SwitchButton.A)
                {
                    confirmations++;
                    screen = Box;
                }
                else
                {
                    screen = screen == Box ? Dialog : Box;
                }
                return Task.CompletedTask;
            },
            (_, _) => Task.CompletedTask,
            _ => { },
            CancellationToken.None);
        Assert.False(ok);
        Assert.InRange(confirmations, 1, 3);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LateMenuProgressGetsOneBoundedBackoutPhase(bool returnsToOverworld)
    {
        // Reproduce the second Test 4 report: failed trade, unclassified
        // screens, box on attempt 3, confirmation, then ordinary menu.
        const ushort reportedInitial = 0xC080;
        const ushort reportedExitDialog = 0xDF48;
        var screen = reportedInitial;
        var world = false;
        var bPresses = 0;
        var aPresses = 0;
        var logs = new List<string>();

        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(new LgpeScreenState(world, screen)),
            (button, _, _) =>
            {
                if (button == SwitchButton.A)
                {
                    Assert.Equal(reportedExitDialog, screen);
                    aPresses++;
                    screen = Menu;
                }
                else
                {
                    Assert.Equal(SwitchButton.B, button);
                    bPresses++;
                    if (bPresses == 10)
                        screen = Box;
                    else if (bPresses == 14)
                        screen = reportedExitDialog;
                    else if (returnsToOverworld && bPresses == 17)
                        world = true;
                }
                return Task.CompletedTask;
            },
            (_, _) => Task.CompletedTask,
            logs.Add,
            CancellationToken.None);

        Assert.Equal(returnsToOverworld, ok);
        Assert.Equal(1, aPresses);
        Assert.Equal(returnsToOverworld ? 17 : 20, bPresses);
        Assert.Single(logs.Where(l => l.Contains("en el último intento")));
        Assert.Contains(logs, l => l == "Transición LGPE con A: 0xDF48 -> 0xD080");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LateMenuTransitionWaitsForOverworldWithoutAdditionalConfirmation(bool settles)
    {
        ushort screen = Box;
        var bPresses = 0;
        var delayed = false;
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(new LgpeScreenState(settles && delayed, screen)),
            (button, _, _) =>
            {
                Assert.Equal(SwitchButton.B, button);
                bPresses++;
                if (bPresses == 15)
                    screen = Menu;
                if (bPresses == 16)
                    screen = Dialog;
                return Task.CompletedTask;
            },
            (ms, _) =>
            {
                if (bPresses == 16)
                {
                    Assert.Equal(2_000, ms);
                    delayed = true;
                }
                return Task.CompletedTask;
            },
            _ => { },
            CancellationToken.None);
        Assert.Equal(settles, ok);
        Assert.Equal(16, bPresses);
    }

    [Fact]
    public async Task UserStopDuringLateMenuGraceEndsRecoveryWithoutFurtherInput()
    {
        using var cts = new CancellationTokenSource();
        ushort screen = Box;
        var bPresses = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            LgpeGameRecovery.TryExitTradeAsync(
                _ => Task.FromResult(new LgpeScreenState(false, screen)),
                (button, _, _) =>
                {
                    Assert.Equal(SwitchButton.B, button);
                    bPresses++;
                    if (bPresses == 15)
                        screen = Menu;
                    if (bPresses == 16)
                        cts.Cancel();
                    return Task.CompletedTask;
                },
                (_, _) => Task.CompletedTask,
                _ => { },
                cts.Token));
        Assert.Equal(16, bPresses);
    }

    [Fact]
    public async Task ExitHonorsStopBeforeSendingAnyMoreInput()
    {
        using var cts = new CancellationTokenSource();
        int presses = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            LgpeGameRecovery.TryExitTradeAsync(
                _ => Task.FromResult(new LgpeScreenState(false, Box)),
                (_, _, _) => { presses++; cts.Cancel(); return Task.CompletedTask; },
                (_, _) => Task.CompletedTask,
                _ => { },
                cts.Token));
        Assert.Equal(1, presses);
    }

    [Fact]
    public async Task ExitRecognizesOverworldAfterTransitionAndSkipsConfirmation()
    {
        bool ready = false;
        var presses = new List<SwitchButton>();
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(new LgpeScreenState(ready, Box)),
            (button, _, _) => { presses.Add(button); return Task.CompletedTask; },
            (_, _) => { ready = true; return Task.CompletedTask; },
            _ => { },
            CancellationToken.None);
        Assert.True(ok);
        Assert.Equal(Enumerable.Repeat(SwitchButton.B, 5), presses);
    }

    [Theory]
    [InlineData("Seleccionando el Joy-Con derecho para iniciar LGPE.", "Selecting the right Joy-Con to start LGPE.")]
    [InlineData("Esperando la selección de mando y el overworld de LGPE.", "Waiting for LGPE controller selection and overworld.")]
    [InlineData("LGPE no regresó al overworld dentro del tiempo límite. Revisa la pantalla de selección de mando.", "LGPE did not return to the overworld before the timeout. Check the controller selection screen.")]
    [InlineData("No se pudo recuperar el juego LGPE. Revisa la consola antes de continuar.", "Could not recover the LGPE game. Check the console before continuing.")]
    [InlineData("Estado de pantalla LGPE antes de reiniciar: 0xF080", "LGPE screen state before restart: 0xF080")]
    [InlineData("Estado de pantalla LGPE al salir: 0xF080", "LGPE screen state on exit: 0xF080")]
    [InlineData("Transición LGPE con B: 0xF080 -> 0xD080", "LGPE screen transition with B: 0xF080 -> 0xD080")]
    [InlineData("Transición LGPE con A: 0xDF48 -> 0xD080", "LGPE screen transition with A: 0xDF48 -> 0xD080")]
    [InlineData("LGPE llegó al menú en el último intento. Intentando regresar al overworld sin reiniciar.", "LGPE reached the menu on the final attempt. Trying to return to the overworld without restarting.")]
    public void RecoveryLogsAndExceptionMessagesRespectSelectedLanguage(string spanish, string english)
    {
        try
        {
            AppLocalization.SetLanguage(AppLanguage.English);
            Assert.Equal(english, AppLocalization.LocalizeLogMessage(spanish));
            Assert.Equal(english, new LgpeRecoveryException(spanish).Message);
            AppLocalization.SetLanguage(AppLanguage.Spanish);
            Assert.Equal(spanish, AppLocalization.LocalizeLogMessage(english));
            Assert.Equal(spanish, new LgpeRecoveryException(spanish).Message);
        }
        finally
        {
            AppLocalization.SetLanguage(AppLanguage.English);
        }
    }
}
