using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static SysBot.Base.SwitchOffsetTypeUtil;

namespace SysBot.Base;

/// <summary>
/// Connection to a Nintendo Switch hosting the sys-module via a socket (Wi-Fi).
/// </summary>
/// <remarks>
/// Interactions are performed asynchronously.
/// </remarks>
public sealed class SwitchSocketAsync : SwitchSocket, ISwitchConnectionAsync
{
    // A cancelled read can leave an old response on a still-live socket.
    // Preserve write-only shutdown commands, but never read that stream again.
    private Socket? _abandonedResponseSocket;

    private SwitchSocketAsync(IWirelessConnectionConfig cfg) : base(cfg)
    {
    }

    public static SwitchSocketAsync CreateInstance(IWirelessConnectionConfig cfg)
    {
        return new SwitchSocketAsync(cfg);
    }

    public override void Connect()
    {
        var oldSocket = Connection;
        if (ReferenceEquals(Volatile.Read(ref _abandonedResponseSocket), oldSocket))
            InvalidateSocket(oldSocket);
        if (IsConnectionAlive())
        {
            Log("Already connected prior, skipping initial connection.");
            return;
        }

        // Connected can stay true after the peer has dropped the link. A socket that
        // has already connected cannot be reused, so reconnect with a fresh instance.
        InitializeSocket();

        Log("Connecting to device...");
        IAsyncResult result = Connection.BeginConnect(Info.IP, Info.Port, null, null);
        bool success = result.AsyncWaitHandle.WaitOne(5000, true);
        if (!success || !Connection.Connected)
        {
            InitializeSocket();
            throw new Exception("Failed to connect to device.");
        }
        Connection.EndConnect(result);
        Log("Connected!");
        Label = Name;
    }

    public override void Disconnect()
    {
        // A failed framed read has already invalidated its socket. Shutdown
        // must not obscure the original failure with a second disconnect error.
        if (!Connection.Connected)
            return;
        Log("Disconnecting from device...");
        IAsyncResult result = Connection.BeginDisconnect(false, null, null);
        bool success = result.AsyncWaitHandle.WaitOne(5000, true);
        if (!success || Connection.Connected)
        {
            InitializeSocket();
            throw new Exception("Failed to disconnect from device.");
        }
        Connection.EndDisconnect(result);
        Log("Disconnected! Resetting Socket.");
        InitializeSocket();
    }

    public async Task<string> GetBotbaseVersion(CancellationToken token)
    {
        // Allows up to 9 characters for version, and trims extra '\0' if unused.
        var bytes = await ReadRaw(SwitchCommand.GetBotbaseVersion(), 10, token).ConfigureAwait(false);
        return Encoding.ASCII.GetString(bytes).Trim('\0');
    }

    public async Task<string> GetGameInfo(string info, CancellationToken token)
    {
        var bytes = await ReadRaw(SwitchCommand.GetGameInfo(info), 17, token).ConfigureAwait(false);
        return Encoding.ASCII.GetString(bytes).Trim(['\0', '\n']);
    }

    public async Task<ulong> GetHeapBaseAsync(CancellationToken token)
    {
        var baseBytes = await ReadBytesFromCmdAsync(SwitchCommand.GetHeapBase(), sizeof(ulong), token).ConfigureAwait(false);
        Array.Reverse(baseBytes, 0, 8);
        return BitConverter.ToUInt64(baseBytes, 0);
    }

    public async Task<ulong> GetMainNsoBaseAsync(CancellationToken token)
    {
        byte[] baseBytes = await ReadBytesFromCmdAsync(SwitchCommand.GetMainNsoBase(), sizeof(ulong), token).ConfigureAwait(false);
        Array.Reverse(baseBytes, 0, 8);
        return BitConverter.ToUInt64(baseBytes, 0);
    }

    public async Task<string> GetTitleID(CancellationToken token)
    {
        var bytes = await ReadRaw(SwitchCommand.GetTitleID(), 17, token).ConfigureAwait(false);
        return Encoding.ASCII.GetString(bytes).Trim();
    }

    public async Task<bool> IsProgramRunning(ulong pid, CancellationToken token)
    {
        var bytes = await ReadRaw(SwitchCommand.IsProgramRunning(pid), 17, token).ConfigureAwait(false);
        return ulong.TryParse(Encoding.ASCII.GetString(bytes).Trim(), out var value) && value == 1;
    }

    public async Task<byte[]> PixelPeek(CancellationToken token)
    {
        EnsureResponseStream(Connection);
        await SendAsync(SwitchCommand.PixelPeek(), token).ConfigureAwait(false);
        await Task.Delay((Connection.ReceiveBufferSize / DelayFactor) + BaseDelay, token).ConfigureAwait(false);
        var data = await FlexRead(token).ConfigureAwait(false);

        try
        {
            return Decoder.ConvertHexByteStringToBytes(data);
        }
        catch (Exception e)
        {
            LogError($"Malformed screenshot data received: {e.Message}");
            throw; // Rethrow the exception to the caller
        }
    }

    public async Task<ulong> PointerAll(IEnumerable<long> jumps, CancellationToken token)
    {
        var offsetBytes = await ReadBytesFromCmdAsync(SwitchCommand.PointerAll(jumps), sizeof(ulong), token).ConfigureAwait(false);
        Array.Reverse(offsetBytes, 0, 8);
        return BitConverter.ToUInt64(offsetBytes, 0);
    }

    public Task<byte[]> PointerPeek(int size, IEnumerable<long> jumps, CancellationToken token)
    {
        return ReadBytesFromCmdAsync(SwitchCommand.PointerPeek(jumps, size), size, token);
    }

    public async Task PointerPoke(byte[] data, IEnumerable<long> jumps, CancellationToken token)
    {
        await SendAsync(SwitchCommand.PointerPoke(jumps, data), token).ConfigureAwait(false);
    }

    public async Task<ulong> PointerRelative(IEnumerable<long> jumps, CancellationToken token)
    {
        var offsetBytes = await ReadBytesFromCmdAsync(SwitchCommand.PointerRelative(jumps), sizeof(ulong), token).ConfigureAwait(false);
        Array.Reverse(offsetBytes, 0, 8);
        return BitConverter.ToUInt64(offsetBytes, 0);
    }

    public Task<byte[]> ReadBytesAbsoluteAsync(ulong offset, int length, CancellationToken token) => Read(Absolute, offset, length, token);

    public Task<byte[]> ReadBytesAbsoluteMultiAsync(IReadOnlyDictionary<ulong, int> offsetSizes, CancellationToken token) => ReadMulti(Absolute, offsetSizes, token);

    public Task<byte[]> ReadBytesAsync(uint offset, int length, CancellationToken token) => Read(Heap, offset, length, token);

    public Task<byte[]> ReadBytesMainAsync(ulong offset, int length, CancellationToken token) => Read(Main, offset, length, token);

    public Task<byte[]> ReadBytesMainMultiAsync(IReadOnlyDictionary<ulong, int> offsetSizes, CancellationToken token) => ReadMulti(Main, offsetSizes, token);

    public Task<byte[]> ReadBytesMultiAsync(IReadOnlyDictionary<ulong, int> offsetSizes, CancellationToken token) => ReadMulti(Heap, offsetSizes, token);

    public async Task<byte[]> ReadRaw(byte[] command, int length, CancellationToken token)
    {
        EnsureResponseStream(Connection);
        await SendAsync(command, token).ConfigureAwait(false);
        var buffer = new byte[length];
        await Connection.ReceiveAsync(buffer, token);
        return buffer;
    }

    public override void Reset()
    {
        if (IsConnectionAlive())
        {
            try
            {
                Disconnect();
            }
            catch
            {
                // A graceful disconnect can fail when the peer already dropped us.
                InitializeSocket();
            }
        }
        else
        {
            InitializeSocket();
        }
        Connect();
    }

    /// <summary> Only call this if you are sending small commands. </summary>
    public ValueTask<int> SendAsync(byte[] buffer, CancellationToken token) => Connection.SendAsync(buffer, token);

    public async Task SendRaw(byte[] command, CancellationToken token)
    {
        await SendAsync(command, token).ConfigureAwait(false);
    }

    public Task WriteBytesAbsoluteAsync(byte[] data, ulong offset, CancellationToken token) => Write(Absolute, data, offset, token);

    public Task WriteBytesAsync(byte[] data, uint offset, CancellationToken token) => Write(Heap, data, offset, token);

    public Task WriteBytesMainAsync(byte[] data, ulong offset, CancellationToken token) => Write(Main, data, offset, token);

    private static byte[] DecodeResult(ReadOnlyMemory<byte> buffer, int length)
    {
        var result = new byte[length];
        var span = buffer.Span[..^1]; // Last byte is always a terminator
        Decoder.LoadHexBytesTo(span, result, 2);
        return result;
    }

    private static byte[] GetPoke(ICommandBuilder b, byte[] data, ulong offset, int i, int length)
    {
        var slice = data.AsSpan(i, length);
        return b.Poke(offset + (uint)i, slice);
    }

    private async Task<byte[]> FlexRead(CancellationToken token)
    {
        List<byte> flexBuffer = [];
        int available = Connection.Available;
        Connection.ReceiveTimeout = 1_000;

        do
        {
            byte[] buffer = new byte[available];
            try
            {
                Connection.Receive(buffer, available, SocketFlags.None);
                flexBuffer.AddRange(buffer);
            }
            catch (Exception ex)
            {
                LogError($"Socket exception thrown while receiving data:\n{ex.Message}");
                return Array.Empty<byte>();
            }

            await Task.Delay((MaximumTransferSize / DelayFactor) + BaseDelay, token).ConfigureAwait(false);
            available = Connection.Available;
        } while (flexBuffer.Count == 0 || flexBuffer.Last() != (byte)'\n');

        Connection.ReceiveTimeout = 0;
        return [.. flexBuffer];
    }

    private async Task<byte[]> Read(ICommandBuilder b, ulong offset, int length, CancellationToken token)
    {
        if (length <= MaximumTransferSize)
        {
            var cmd = b.Peek(offset, length);
            return await ReadBytesFromCmdAsync(cmd, length, token).ConfigureAwait(false);
        }

        byte[] result = new byte[length];
        for (int i = 0; i < length; i += MaximumTransferSize)
        {
            int len = MaximumTransferSize;
            int delta = length - i;
            if (delta < MaximumTransferSize)
                len = delta;

            var cmd = b.Peek(offset + (uint)i, len);
            var bytes = await ReadBytesFromCmdAsync(cmd, len, token).ConfigureAwait(false);
            bytes.CopyTo(result, i);
            await Task.Delay((MaximumTransferSize / DelayFactor) + BaseDelay, token).ConfigureAwait(false);
        }
        return result;
    }

    private async Task<byte[]> ReadBytesFromCmdAsync(byte[] cmd, int length, CancellationToken token)
    {
        // Validate input parameters
        if (length < 0)
        {
            LogError($"Invalid length parameter: {length}. Must be non-negative.");
            throw new ArgumentOutOfRangeException(nameof(length), length, "Length must be non-negative.");
        }

        if (length == 0)
            return Array.Empty<byte>();

        // Each byte is returned as two ASCII hex chars + newline. Never
        // hand an incomplete response to a memory parser or multi-read caller.
        token.ThrowIfCancellationRequested();
        var size = checked(length * 2 + 1);
        var socket = Connection;
        EnsureResponseStream(socket);
        var buffer = ArrayPool<byte>.Shared.Rent(size);
        int sent = 0;
        try
        {
            // Use one captured socket throughout this command/response.
            // A short send is not a complete sys-botbase command.
            while (sent < cmd.Length)
            {
                int count = await socket.SendAsync(cmd.AsMemory(sent), SocketFlags.None, token).ConfigureAwait(false);
                if (count == 0)
                    throw new SocketException((int)SocketError.ConnectionReset);
                sent += count;
            }

            var mem = buffer.AsMemory(0, size);
            int totalRead = 0;
            while (totalRead < size)
            {
                int read = await socket.ReceiveAsync(mem[totalRead..], SocketFlags.None, token).ConfigureAwait(false);
                if (read == 0)
                    throw new SocketException((int)SocketError.ConnectionReset);

                // A premature newline is a short/error response, not data.
                var newline = mem.Span.Slice(totalRead, read).IndexOf((byte)'\n');
                if (newline >= 0 && totalRead + newline != size - 1)
                    throw new SocketException((int)SocketError.ConnectionAborted);
                totalRead += read;
            }

            if (mem.Span[^1] != (byte)'\n')
                throw new SocketException((int)SocketError.ConnectionAborted);
            try
            {
                return DecodeResult(mem, length);
            }
            catch (ArgumentOutOfRangeException)
            {
                // Invalid ASCII hex also means the stream is unreliable.
                throw new SocketException((int)SocketError.ConnectionAborted);
            }
        }
        catch (OperationCanceledException)
        {
            // After a complete send, permit no-response shutdown commands
            // (screen on / detach controller) while prohibiting further reads.
            // A cancelled send might leave a partial command: close immediately.
            if (sent == cmd.Length)
                Volatile.Write(ref _abandonedResponseSocket, socket);
            else
                InvalidateSocket(socket);
            throw;
        }
        catch (SocketException ex)
        {
            // Preserve the actual socket error. Returning an empty array caused
            // BitConverter to throw a misleading index error and another trade
            // to start on the disconnected socket.
            InvalidateSocket(socket);
            LogError($"Error de conexión al leer memoria de la consola: {ex.SocketErrorCode}. ({length} bytes)");
            throw;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private void EnsureResponseStream(Socket socket)
    {
        if (!ReferenceEquals(Volatile.Read(ref _abandonedResponseSocket), socket))
            return;
        InvalidateSocket(socket);
        throw new SocketException((int)SocketError.ConnectionAborted);
    }

    private void InvalidateSocket(Socket socket)
    {
        if (ReferenceEquals(Connection, socket))
            InitializeSocket();
        Interlocked.CompareExchange(ref _abandonedResponseSocket, null, socket);
        socket.Dispose();
    }

    private Task<byte[]> ReadMulti(
        ICommandBuilder b,
        IReadOnlyDictionary<ulong, int> offsetSizes,
        CancellationToken token)
    {
        var totalSize = offsetSizes.Values.Sum();
        var cmd = b.PeekMulti(offsetSizes);
        return ReadBytesFromCmdAsync(cmd, totalSize, token);
    }


    private async Task Write(ICommandBuilder b, byte[] data, ulong offset, CancellationToken token)
    {
        if (data.Length <= MaximumTransferSize)
        {
            var cmd = b.Poke(offset, data);
            await SendAsync(cmd, token).ConfigureAwait(false);
            return;
        }
        int byteCount = data.Length;
        for (int i = 0; i < byteCount; i += MaximumTransferSize)
        {
            var length = byteCount - i;
            if (length > MaximumTransferSize)
                length = MaximumTransferSize;
            var cmd = GetPoke(b, data, offset, i, length);
            await SendAsync(cmd, token).ConfigureAwait(false);
            await Task.Delay((MaximumTransferSize / DelayFactor) + BaseDelay, token).ConfigureAwait(false);
        }
    }
}
