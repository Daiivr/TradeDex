using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SysBot.Base;
using Xunit;

namespace SysBot.Tests;

public sealed class SwitchSocketReadTests
{
    [Fact]
    public async Task FragmentedMemoryResponseReturnsExactlyRequestedBytes()
    {
        await WithServer(async (connection, peer, token) =>
        {
            var read = connection.ReadBytesMainAsync(0x1234, 2, token);
            await ReadCommand(peer, token);
            await peer.GetStream().WriteAsync("12"u8.ToArray(), token);
            await Task.Delay(20, token);
            await peer.GetStream().WriteAsync("AB\n"u8.ToArray(), token);
            Assert.Equal(new byte[] { 0x12, 0xAB }, await read);
            Assert.True(connection.Connected);
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("12")]
    public async Task ClosedPeerNeverReturnsAnEmptyOrPartialMemoryRead(string partial)
    {
        await WithServer(async (connection, peer, token) =>
        {
            var read = connection.ReadBytesMainAsync(0x1234, 2, token);
            await ReadCommand(peer, token);
            if (partial.Length > 0)
                await peer.GetStream().WriteAsync(Encoding.ASCII.GetBytes(partial), token);
            peer.Client.Shutdown(SocketShutdown.Send);
            var e = await Assert.ThrowsAsync<SocketException>(() => read);
            Assert.Equal(SocketError.ConnectionReset, e.SocketErrorCode);
            Assert.False(connection.Connected);
            connection.Disconnect(); // already disconnected: no secondary error.
        });
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("12\n")]
    [InlineData("1234X")]
    [InlineData("XX12\n")]
    public async Task MalformedFrameFailsAsConnectionErrorRatherThanInvalidPokemonData(string payload)
    {
        await WithServer(async (connection, peer, token) =>
        {
            var read = connection.ReadBytesMainAsync(0x1234, 2, token);
            await ReadCommand(peer, token);
            await peer.GetStream().WriteAsync(Encoding.ASCII.GetBytes(payload), token);
            var e = await Assert.ThrowsAsync<SocketException>(() => read);
            Assert.Equal(SocketError.ConnectionAborted, e.SocketErrorCode);
            Assert.False(connection.Connected);
        });
    }

    [Fact]
    public async Task ChunkedReadCannotSubstituteZeroBytesForAFailedSecondChunk()
    {
        await WithServer(async (connection, peer, token) =>
        {
            connection.MaximumTransferSize = 2;
            var read = connection.ReadBytesAsync(0x1234, 4, token);
            await ReadCommand(peer, token);
            await peer.GetStream().WriteAsync("1234\n"u8.ToArray(), token);
            await ReadCommand(peer, token);
            peer.Client.Shutdown(SocketShutdown.Send);
            await Assert.ThrowsAsync<SocketException>(() => read);
            Assert.False(connection.Connected);
        });
    }

    [Fact]
    public async Task MemoryReadHonorsOperatorCancellation()
    {
        await WithServer(async (connection, peer, token) =>
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            var read = connection.ReadBytesMainAsync(0x1234, 2, stop.Token);
            await ReadCommand(peer, token);
            stop.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        });
    }

    [Fact]
    public async Task CancelledReadCannotConsumeLateReplyOnNextRead()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = deadline.Token;
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var connection = SwitchSocketAsync.CreateInstance(new SwitchConnectionConfig { IP = "127.0.0.1", Port = port });
        try
        {
            connection.Connect();
            using var peer = await listener.AcceptTcpClientAsync(token);
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            var read = connection.ReadBytesMainAsync(0x1234, 2, stop.Token);
            await ReadCommand(peer, token);
            stop.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);

            // Preserve the live socket for write-only routine cleanup.
            Assert.True(connection.Connected);
            await peer.GetStream().WriteAsync("1111\n"u8.ToArray(), token);
            await connection.SendRaw("detachController\n"u8.ToArray(), token);
            await ReadCommand(peer, token, "detachController");
            var e = await Assert.ThrowsAsync<SocketException>(() =>
                connection.ReadBytesMainAsync(0x5678, 2, token));
            Assert.Equal(SocketError.ConnectionAborted, e.SocketErrorCode);
            Assert.False(connection.Connected);

            connection.Connect();
            using var freshPeer = await listener.AcceptTcpClientAsync(token);
            var next = connection.ReadBytesMainAsync(0x5678, 2, token);
            await ReadCommand(freshPeer, token);
            await freshPeer.GetStream().WriteAsync("2222\n"u8.ToArray(), token);
            Assert.Equal(new byte[] { 0x22, 0x22 }, await next);
        }
        finally
        {
            try { connection.Disconnect(); }
            catch (SocketException) { }
            listener.Stop();
        }
    }

    [Fact]
    public async Task AlreadyCancelledReadDoesNotTaintHealthyConnection()
    {
        await WithServer(async (connection, peer, token) =>
        {
            var cancelled = new CancellationToken(canceled: true);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                connection.ReadBytesMainAsync(0x1234, 2, cancelled));
            Assert.True(connection.Connected);
            var read = connection.ReadBytesMainAsync(0x5678, 2, token);
            await ReadCommand(peer, token);
            await peer.GetStream().WriteAsync("3344\n"u8.ToArray(), token);
            Assert.Equal(new byte[] { 0x33, 0x44 }, await read);
        });
    }

    private static async Task WithServer(Func<SwitchSocketAsync, TcpClient, CancellationToken, Task> scenario)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var connection = SwitchSocketAsync.CreateInstance(new SwitchConnectionConfig { IP = "127.0.0.1", Port = port });
        try
        {
            connection.Connect();
            using var peer = await listener.AcceptTcpClientAsync(deadline.Token);
            await scenario(connection, peer, deadline.Token);
        }
        finally
        {
            try { connection.Disconnect(); }
            catch (SocketException) { }
            listener.Stop();
        }
    }

    private static async Task ReadCommand(TcpClient peer, CancellationToken token, string expectedPrefix = "peek")
    {
        using var reader = new MemoryStream();
        var next = new byte[1];
        while (await peer.GetStream().ReadAsync(next, token) != 0)
        {
            if (next[0] == '\n')
            {
                Assert.StartsWith(expectedPrefix, Encoding.ASCII.GetString(reader.ToArray()));
                return;
            }
            reader.WriteByte(next[0]);
        }
        throw new IOException("Client closed before sending command.");
    }
}
