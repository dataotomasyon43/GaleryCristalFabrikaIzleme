using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace FactoryMonitor.UnitTests;

/// <summary>Testler için en küçük S7 sunucusu: tek DB, yalnızca bayt okuma.</summary>
internal sealed class FakeS7Server : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public int Db { get; init; } = 10;
    public byte[] Data { get; } = new byte[100];
    /// <summary>PUT/GET kapalı CPU gibi her okumayı reddeder.</summary>
    public bool AccessDenied { get; init; }
    public int Reads;

    public FakeS7Server()
    {
        _listener.Start();
        _ = AcceptAsync();
    }

    private async Task AcceptAsync()
    {
        try { while (true) _ = ServeAsync(await _listener.AcceptTcpClientAsync()); }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var _ = client;
        var s = client.GetStream();
        try
        {
            while (true)
            {
                var head = new byte[4];
                await s.ReadExactlyAsync(head);
                var q = new byte[BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(2)) - 4];
                await s.ReadExactlyAsync(q);
                if (q[1] == 0xE0) { await SendAsync(s, [17, 0xD0, 0, 1, 0, 1, 0, 0xC0, 1, 10, 0xC1, 2, 1, 0, 0xC2, 2, 3, 1]); continue; }
                byte[] parameters, data = [];
                byte error = 0;
                if (q[13] == 0xF0) parameters = [0xF0, 0, 0, 1, 0, 1, 0, 240];
                else
                {
                    Interlocked.Increment(ref Reads);
                    int count = q[19] << 8 | q[20], db = q[21] << 8 | q[22], offset = (q[24] << 16 | q[25] << 8 | q[26]) / 8;
                    parameters = [4, 1];
                    if (AccessDenied) (parameters, error) = ([], 0x81);
                    else if (db != Db) data = [0x0A, 0, 0, 0];
                    else if (offset + count > Data.Length) data = [0x05, 0, 0, 0];
                    else data = [0xFF, 4, (byte)(count * 8 >> 8), (byte)(count * 8), .. Data.AsSpan(offset, count)];
                }
                await SendAsync(s, [2, 0xF0, 0x80, 0x32, 3, 0, 0, q[7], q[8], 0, (byte)parameters.Length, (byte)(data.Length >> 8), (byte)data.Length,
                    error, error == 0 ? (byte)0 : (byte)4, .. parameters, .. data]);
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException) { }
    }

    private static async Task SendAsync(NetworkStream s, byte[] body)
    {
        var length = body.Length + 4;
        await s.WriteAsync((byte[])[3, 0, (byte)(length >> 8), (byte)length, .. body]);
    }

    public void Dispose() => _listener.Dispose();
}
