using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace FactoryMonitor.UnitTests;

/// <summary>Testler için gerçek TCP üzerinden konuşan küçük Modbus sunucusu.</summary>
internal sealed class FakeModbusServer : IDisposable
{
    private readonly TcpListener _listener;
    private readonly List<TcpClient> _clients = [];

    public ushort[] Registers { get; } = new ushort[65536];
    public bool[] Coils { get; } = new bool[65536];
    public Func<int, int, bool> Rejects { get; set; } = (_, _) => false;
    public bool Silent { get; set; }
    public bool WrongTransaction { get; set; }
    public List<byte> Functions { get; } = [];
    public int Port { get; }

    public FakeModbusServer(int port = 0)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = AcceptAsync();
    }

    public void SetInt32(int address, int value) =>
        (Registers[address], Registers[address + 1]) = ((ushort)value, (ushort)(value >> 16));

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                var client = await _listener.AcceptTcpClientAsync();
                lock (_clients) _clients.Add(client);
                _ = ServeAsync(client.GetStream());
            }
        }
        catch (Exception) { /* sunucu kapandı */ }
    }

    private async Task ServeAsync(NetworkStream stream)
    {
        try
        {
            var q = new byte[12];
            while (true)
            {
                await stream.ReadExactlyAsync(q);
                if (Silent) continue;
                lock (Functions) Functions.Add(q[7]);
                int offset = BinaryPrimitives.ReadUInt16BigEndian(q.AsSpan(8)), count = BinaryPrimitives.ReadUInt16BigEndian(q.AsSpan(10));
                byte[] pdu;
                if (Rejects(offset, count)) pdu = [(byte)(q[7] | 0x80), 2];
                else if (q[7] <= 2)
                {
                    pdu = new byte[2 + (count + 7) / 8];
                    for (var i = 0; i < count; i++) if (Coils[offset + i]) pdu[2 + i / 8] |= (byte)(1 << i % 8);
                    (pdu[0], pdu[1]) = (q[7], (byte)(pdu.Length - 2));
                }
                else
                {
                    pdu = new byte[2 + count * 2];
                    for (var i = 0; i < count; i++) BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(2 + i * 2), Registers[offset + i]);
                    (pdu[0], pdu[1]) = (q[7], (byte)(count * 2));
                }
                var head = new byte[7];
                q.AsSpan(0, 2).CopyTo(head);
                if (WrongTransaction) head[1]++;
                BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(4), (ushort)(pdu.Length + 1));
                head[6] = q[6];
                await stream.WriteAsync((byte[])[.. head, .. pdu]);
            }
        }
        catch (Exception) { /* istemci ayrıldı */ }
    }

    public void Dispose()
    {
        _listener.Stop();
        lock (_clients) foreach (var c in _clients) c.Dispose();
    }
}
