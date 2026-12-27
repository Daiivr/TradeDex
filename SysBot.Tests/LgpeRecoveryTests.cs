using System;
using System.Collections.Generic;
using System.Linq;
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
    [Fact]
    public async Task StartupSelectsControllerBeforeAdvancingAndStopsAtOverworld()
    {
        var events = new List<string>();
        var presses = 0;
        await LgpeGameRecovery.WaitForStartupAsync(
            _ => { events.Add("right Joy-Con"); return Task.CompletedTask; },
            _ => Task.FromResult(presses == 3),
            _ => { events.Add("A"); presses++; return Task.CompletedTask; },
            TimeSpan.FromSeconds(5),
            CancellationToken.None);

        Assert.Equal(new[] { "right Joy-Con", "A", "A", "A" }, events);
    }

    [Fact]
    public async Task ControllerScreenCannotHangForever()
    {
        var advanceStarted = false;
        var exception = await Assert.ThrowsAsync<LgpeRecoveryException>(() =>
            LgpeGameRecovery.WaitForStartupAsync(
                _ => Task.CompletedTask,
                _ => Task.FromResult(false),
                async ct => { advanceStarted = true; await Task.Delay(Timeout.Infinite, ct); },
                TimeSpan.FromMilliseconds(250),
                CancellationToken.None));

        Assert.True(advanceStarted);
        Assert.Contains("tiempo límite", exception.Message);
    }

    [Fact]
    public async Task StartupTimeoutAlsoBoundsAnUnresponsiveRead()
    {
        await Assert.ThrowsAsync<LgpeRecoveryException>(() =>
            LgpeGameRecovery.WaitForStartupAsync(
                _ => Task.CompletedTask,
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
                _ => Task.CompletedTask,
                _ => Task.FromResult(false),
                ct => { cts.Cancel(); return Task.FromCanceled(ct); },
                TimeSpan.FromSeconds(5),
                cts.Token));
    }

    [Fact]
    public async Task ExistingOverworldDoesNotReceiveExtraInput()
    {
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(true),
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
            _ => Task.FromResult(presses.Count == readyAfter),
            (button, _, _) => { presses.Add(button); return Task.CompletedTask; },
            (_, _) => Task.CompletedTask,
            _ => { },
            CancellationToken.None);
        Assert.True(ok);
        Assert.Equal(readyAfter, presses.Count);
        if (readyAfter <= 3)
            Assert.DoesNotContain(SwitchButton.A, presses);
    }

    [Fact]
    public async Task ExitStopsAfterExactlyThreeFailedAttempts()
    {
        var presses = new List<SwitchButton>();
        var logs = new List<string>();
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(false),
            (button, _, _) => { presses.Add(button); return Task.CompletedTask; },
            (_, _) => Task.CompletedTask,
            logs.Add,
            CancellationToken.None);
        Assert.False(ok);
        Assert.Equal(21, presses.Count);
        Assert.Equal(3, presses.Count(b => b == SwitchButton.A));
        Assert.Equal(3, logs.Count(l => l.StartsWith("Intento de salida #")));
    }

    [Fact]
    public async Task ExitRecognizesOverworldAfterTransitionAndSkipsConfirmation()
    {
        bool ready = false;
        var presses = new List<SwitchButton>();
        var ok = await LgpeGameRecovery.TryExitTradeAsync(
            _ => Task.FromResult(ready),
            (button, _, _) => { presses.Add(button); return Task.CompletedTask; },
            (_, _) => { ready = true; return Task.CompletedTask; },
            _ => { },
            CancellationToken.None);
        Assert.True(ok);
        Assert.Equal(new[] { SwitchButton.B, SwitchButton.B }, presses);
    }

    [Theory]
    [InlineData("Seleccionando el Joy-Con derecho para iniciar LGPE.", "Selecting the right Joy-Con to start LGPE.")]
    [InlineData("LGPE no regresó al overworld dentro del tiempo límite. Revisa la pantalla de selección de mando.", "LGPE did not return to the overworld before the timeout. Check the controller selection screen.")]
    [InlineData("No se pudo recuperar el juego LGPE. Revisa la consola antes de continuar.", "Could not recover the LGPE game. Check the console before continuing.")]
    [InlineData("Estado de pantalla LGPE antes de reiniciar: 0xF080", "LGPE screen state before restart: 0xF080")]
    public void RecoveryLogsRespectSelectedLanguage(string spanish, string english)
    {
        try
        {
            AppLocalization.SetLanguage(AppLanguage.English);
            Assert.Equal(english, AppLocalization.LocalizeLogMessage(spanish));
            AppLocalization.SetLanguage(AppLanguage.Spanish);
            Assert.Equal(spanish, AppLocalization.LocalizeLogMessage(english));
        }
        finally
        {
            AppLocalization.SetLanguage(AppLanguage.English);
        }
    }
}
