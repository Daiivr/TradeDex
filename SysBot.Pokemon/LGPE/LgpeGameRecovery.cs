using System;
using System.Threading;
using System.Threading.Tasks;
using SysBot.Base;
using static SysBot.Base.SwitchButton;

namespace SysBot.Pokemon;

/// <summary>Recovery flow shared by the real LGPE executor and regression tests.</summary>
public static class LgpeGameRecovery
{
    public static async Task WaitForStartupAsync(
        Func<CancellationToken, Task> selectController,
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
            ct.ThrowIfCancellationRequested();
            await selectController(ct).ConfigureAwait(false);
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

    public static async Task<bool> TryExitTradeAsync(
        Func<CancellationToken, Task<bool>> isOverworld,
        Func<SwitchButton, int, CancellationToken, Task> click,
        Func<int, CancellationToken, Task> delay,
        Action<string> log,
        CancellationToken token)
    {
        async Task<bool> IsReady()
        {
            token.ThrowIfCancellationRequested();
            return await isOverworld(token).ConfigureAwait(false);
        }

        async Task<bool> Step(SwitchButton button, int wait, string? message = null)
        {
            if (await IsReady().ConfigureAwait(false))
                return true;
            if (message is not null)
                log(message);
            await click(button, wait, token).ConfigureAwait(false);
            return await IsReady().ConfigureAwait(false);
        }

        // Stop as soon as the overworld is detected. In particular do not
        // press A again after B has already returned us to the overworld.
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            if (await IsReady().ConfigureAwait(false))
                return true;

            log($"Intento de salida #{attempt}");
            if (await Step(B, 1_000).ConfigureAwait(false) || await Step(B, 1_000).ConfigureAwait(false))
                return true;

            await delay(6_000, token).ConfigureAwait(false);
            if (await Step(B, 1_000, "Saliendo del intercambio...").ConfigureAwait(false))
                return true;

            if (await Step(A, 1_000, "Presionando A para salir...").ConfigureAwait(false))
                return true;

            await delay(10_000, token).ConfigureAwait(false);
            for (int i = 0; i < 3; i++)
                if (await Step(B, 1_000, i == 0 ? "Presionando B para retroceder completamente." : null).ConfigureAwait(false))
                    return true;

            await delay(2_000, token).ConfigureAwait(false);
        }

        return await IsReady().ConfigureAwait(false);
    }
}

public sealed class LgpeRecoveryException : Exception
{
    public LgpeRecoveryException(string message, Exception? inner = null) : base(message, inner) { }
}
