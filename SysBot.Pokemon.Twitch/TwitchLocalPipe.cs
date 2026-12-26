using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Twitch;

// A small, bounded same-user IPC protocol. The only authentication material is the OS account;
// OAuth access tokens are validated independently by each instance and never serialized.
internal sealed record TwitchIpc(string Type, TwitchPeer? Peer = null, Guid PeerId = default, TwitchMessage? Message = null,
    string? Text = null, ulong? Recipient = null, ulong UserId = 0, TwitchOwnedTrade? Owned = null, bool Accepted = false, bool Connected = false, string? Error = null);

internal interface ITwitchLocalPipe
{
    Task<TwitchIpc?> CallAsync(string name, TwitchIpc request, CancellationToken ct);
    Task ServeAsync(string name, Func<TwitchIpc, CancellationToken, Task<TwitchIpc>> handle, CancellationToken ct);
}

internal sealed class TwitchLocalPipe : ITwitchLocalPipe
{
    private const int MaximumFrame = 64 * 1024;
    private static readonly TimeSpan ControlTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(25);

    public async Task<TwitchIpc?> CallAsync(string name, TwitchIpc request, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(request.Type == "send" ? SendTimeout : ControlTimeout);
            using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(1500, timeout.Token).ConfigureAwait(false);
            await WriteAsync(pipe, request, timeout.Token).ConfigureAwait(false);
            return await ReadAsync(pipe, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException or JsonException or SocketException)
        {
            ct.ThrowIfCancellationRequested();
            return null;
        }
    }

    public async Task ServeAsync(string name, Func<TwitchIpc, CancellationToken, Task<TwitchIpc>> handle, CancellationToken ct)
    {
        var active = new ConcurrentDictionary<long, Task>();
        long next = 0;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                try { await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false); }
                catch { pipe.Dispose(); throw; }
                var id = Interlocked.Increment(ref next);
                var job = HandleAsync(pipe, handle, ct);
                active.TryAdd(id, job);
                _ = job.ContinueWith(_ => active.TryRemove(id, out var _), CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        finally { await Task.WhenAll(active.Values).ConfigureAwait(false); }
    }

    private static async Task HandleAsync(NamedPipeServerStream pipe, Func<TwitchIpc, CancellationToken, Task<TwitchIpc>> handle, CancellationToken ct)
    {
        using (pipe)
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(ControlTimeout);
            try
            {
                var request = await ReadAsync(pipe, timeout.Token).ConfigureAwait(false);
                if (request.Type == "send") timeout.CancelAfter(SendTimeout);
                var response = await handle(request, timeout.Token).ConfigureAwait(false);
                await WriteAsync(pipe, response, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception) { /* never log a raw IPC message or exception containing private trade data */ }
        }
    }

    private static async Task WriteAsync(Stream stream, TwitchIpc value, CancellationToken ct)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value);
        if (bytes.Length > MaximumFrame) throw new IOException();
        var header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, bytes.Length);
        await stream.WriteAsync(header, ct).ConfigureAwait(false);
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private static async Task<TwitchIpc> ReadAsync(Stream stream, CancellationToken ct)
    {
        var header = new byte[4];
        await stream.ReadExactlyAsync(header, ct).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length is <= 0 or > MaximumFrame) throw new IOException();
        var bytes = new byte[length];
        await stream.ReadExactlyAsync(bytes, ct).ConfigureAwait(false);
        return JsonSerializer.Deserialize<TwitchIpc>(bytes) ?? throw new IOException();
    }
}
