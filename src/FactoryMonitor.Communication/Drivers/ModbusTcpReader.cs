using System.Buffers.Binary;
using System.Net.Sockets;
using FactoryMonitor.Communication.Addressing;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Communication.Drivers;

/// <summary>Salt okunur Modbus TCP istemcisi (FC 01-04). Aynı anda tek istek gönderir.</summary>
public sealed class ModbusTcpReader : IPlcReader
{
    private readonly TcpClient _client = new() { NoDelay = true };
    private readonly PlcEndpoint _endpoint;
    private ushort _transaction;

    private ModbusTcpReader(PlcEndpoint endpoint) => _endpoint = endpoint;

    public static async Task<ModbusTcpReader> ConnectAsync(PlcEndpoint endpoint, CancellationToken ct)
    {
        var reader = new ModbusTcpReader(endpoint);
        try
        {
            await reader.GuardAsync(async t =>
            {
                await reader._client.ConnectAsync(endpoint.IpAddress, endpoint.Port, t);
                return true;
            }, "Bağlantı kurulamadı", ct);
            return reader;
        }
        catch
        {
            await reader.DisposeAsync();
            throw;
        }
    }

    public async Task<ushort[]> ReadRegistersAsync(ModbusArea area, int offset, int count, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(area is ModbusArea.HoldingRegister or ModbusArea.InputRegister, true);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 125);
        var data = await RequestAsync((byte)area, offset, count, count * 2, ct);
        var result = new ushort[count];
        for (var i = 0; i < count; i++) result[i] = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i * 2));
        return result;
    }

    public async Task<bool[]> ReadBitsAsync(ModbusArea area, int offset, int count, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(area is ModbusArea.Coil or ModbusArea.DiscreteInput, true);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 2000);
        var data = await RequestAsync((byte)area, offset, count, (count + 7) / 8, ct);
        var result = new bool[count];
        for (var i = 0; i < count; i++) result[i] = (data[i / 8] >> (i % 8) & 1) == 1;
        return result;
    }

    private Task<byte[]> RequestAsync(byte function, int offset, int count, int expectedBytes, CancellationToken ct) =>
        GuardAsync(async t =>
        {
            var id = ++_transaction;
            var request = new byte[12];
            BinaryPrimitives.WriteUInt16BigEndian(request, id);
            request[5] = 6;
            request[6] = _endpoint.UnitId;
            request[7] = function;
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(8), (ushort)offset);
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(10), (ushort)count);

            var stream = _client.GetStream();
            await stream.WriteAsync(request, t);

            var header = new byte[7];
            await stream.ReadExactlyAsync(header, t);
            int length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
            if (BinaryPrimitives.ReadUInt16BigEndian(header) != id || header[2] != 0 || header[3] != 0 || length is < 3 or > 254)
                throw new PlcConnectionException("PLC'den beklenmeyen Modbus yanıtı geldi.");

            var body = new byte[length - 1];
            await stream.ReadExactlyAsync(body, t);
            if (body[0] == (function | 0x80)) throw new PlcRequestRejectedException(Describe(body[1]));
            if (body[0] != function || body[1] != expectedBytes || body.Length != expectedBytes + 2)
                throw new PlcConnectionException("PLC yanıtının uzunluğu istekle uyuşmuyor.");
            return body[2..];
        }, "PLC yanıt vermedi", ct);

    private async Task<T> GuardAsync<T>(Func<CancellationToken, Task<T>> action, string message, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_endpoint.TimeoutMs);
        try { return await action(timeout.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new PlcConnectionException($"{message}: {_endpoint.TimeoutMs} ms içinde cevap gelmedi ({_endpoint.IpAddress}:{_endpoint.Port}).");
        }
        catch (Exception ex) when (ex is SocketException or IOException or InvalidOperationException)
        {
            throw new PlcConnectionException($"{message}: {ex.Message}", ex);
        }
    }

    private static string Describe(byte code) => code switch
    {
        1 => "PLC bu Modbus fonksiyonunu desteklemiyor (hata 01).",
        2 => "Adres PLC'de yok (hata 02).",
        3 => "İstenen adet geçersiz (hata 03).",
        4 => "PLC iç hatası (hata 04).",
        6 => "PLC meşgul (hata 06).",
        _ => $"PLC isteği reddetti (hata {code:00}).",
    };

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}

public sealed class PlcReaderFactory : IPlcReaderFactory
{
    public async Task<IPlcReader> ConnectAsync(PlcProtocol protocol, PlcEndpoint endpoint, CancellationToken ct) => protocol switch
    {
        PlcProtocol.ModbusTcp => await ModbusTcpReader.ConnectAsync(endpoint, ct),
        _ => throw new NotSupportedException($"{protocol} desteklenmiyor."),
    };
}
