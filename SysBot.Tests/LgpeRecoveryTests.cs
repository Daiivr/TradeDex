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
