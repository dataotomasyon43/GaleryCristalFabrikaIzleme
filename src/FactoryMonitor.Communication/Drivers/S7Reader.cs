using System.Buffers.Binary;
using FactoryMonitor.Core.Plc;

namespace FactoryMonitor.Communication.Drivers;

/// <summary>
/// Siemens S7 haberleşmesi (ISO-on-TCP, port 102). Yalnızca "Read Var" isteği gönderir.
/// S7-1200/1500'de CPU ayarlarından PUT/GET erişimi açık, okunan DB'nin "Optimized block access" seçeneği kapalı olmalıdır.
/// </summary>
public sealed class S7Reader : TcpReader, IPlcReader
{
    /// <summary>S7-1200'ün 240 baytlık PDU'suna sığan veri.</summary>
    public const int MaxBytes = 222;
    private const int HeaderLength = 12;
    private ushort _reference;

    private S7Reader(PlcEndpoint endpoint) : base(endpoint) { }

    /// <remarks>UnitId alanı slot numarasıdır: S7-1200/1500 için 1, S7-300 için 2.</remarks>
    public static Task<S7Reader> ConnectAsync(PlcEndpoint endpoint, CancellationToken ct)
    {
        var reader = new S7Reader(endpoint);
        return OpenAsync(reader, reader.HandshakeAsync, ct);
    }

    private async Task HandshakeAsync(CancellationToken ct)
    {
        // Hedef TSAP 03.xx: "S7 basic" bağlantı. TIA Portal ve HMI için ayrılmış bağlantıları kullanmaz.
        await Stream.WriteAsync(new byte[]
        {
            3, 0, 0, 22, 17, 0xE0, 0, 0, 0, 1, 0, 0xC1, 2, 1, 0, 0xC2, 2, 3, Endpoint.UnitId, 0xC0, 1, 0x0A,
        }, ct);
        var confirm = await ReceiveAsync(ct);
        if (confirm.Length < 2 || confirm[1] != 0xD0) throw new PlcConnectionException("PLC bağlantıyı kabul etmedi. Slot numarasını kontrol edin.");

        var reply = await ExchangeAsync([0xF0, 0, 0, 1, 0, 1, 0x01, 0xE0], ct);
        if (reply.Length < HeaderLength + 8 || BinaryPrimitives.ReadUInt16BigEndian(reply.AsSpan(HeaderLength + 6)) < MaxBytes + 18)
            throw new PlcConnectionException("PLC, S7 haberleşmesini başlatmadı.");
    }

    /// <summary>Her eleman bir bayttır.</summary>
    public Task<ushort[]> ReadAsync(PlcRange range, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(range.Area.IsS7(), true);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(range.Count, MaxBytes);
        return GuardAsync(async t =>
        {
            var request = new byte[14] { 4, 1, 0x12, 0x0A, 0x10, 2, 0, 0, 0, 0, (byte)range.Area, 0, 0, 0 };
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(6), (ushort)range.Count);
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(8), (ushort)range.Db);
            var bit = range.Offset * 8;
            (request[11], request[12], request[13]) = ((byte)(bit >> 16), (byte)(bit >> 8), (byte)bit);

            var reply = await ExchangeAsync(request, t);
            var data = reply.AsSpan(HeaderLength + 2);
            if (data.Length < 1) throw Unexpected();
            if (data[0] != 0xFF) throw new PlcRequestRejectedException(Describe(data[0], range));
            if (data.Length < 4 + range.Count || BinaryPrimitives.ReadUInt16BigEndian(data[2..]) != range.Count * 8) throw Unexpected();
            var result = new ushort[range.Count];
            for (var i = 0; i < result.Length; i++) result[i] = data[4 + i];
            return result;
        }, "PLC yanıt vermedi", ct);
    }

    /// <summary>S7 isteğini gönderir, yanıtı S7 başlığından itibaren döndürür.</summary>
    private async Task<byte[]> ExchangeAsync(byte[] parameters, CancellationToken ct)
    {
        var id = ++_reference;
        var request = new byte[17 + parameters.Length];
        new byte[] { 3, 0, 0, 0, 2, 0xF0, 0x80, 0x32, 1 }.CopyTo(request, 0);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(2), (ushort)request.Length);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(11), id);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(13), (ushort)parameters.Length);
        parameters.CopyTo(request, 17);
        await Stream.WriteAsync(request, ct);

        var body = await ReceiveAsync(ct);
        if (body.Length < 3 + HeaderLength || body[1] != 0xF0 || body[3] != 0x32 || body[4] is not (2 or 3)
            || BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(7)) != id) throw Unexpected();
        if (BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(13)) is not 0 and var error)
            throw new PlcRequestRejectedException($"PLC okuma isteğini reddetti (hata {error:X4}). TIA Portal'da CPU özelliklerinden PUT/GET erişimine izin verin.");
        return body[3..];
    }

    /// <summary>TPKT başlığını okur, kalanını döndürür.</summary>
    private async Task<byte[]> ReceiveAsync(CancellationToken ct)
    {
        var header = new byte[4];
        await Stream.ReadExactlyAsync(header, ct);
        var length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2));
        if (header[0] != 3 || length is < 7 or > 2048) throw Unexpected();
        var body = new byte[length - 4];
        await Stream.ReadExactlyAsync(body, ct);
        return body;
    }

    private static PlcConnectionException Unexpected() => new("PLC'den beklenmeyen S7 yanıtı geldi.");

    private static string Describe(byte code, PlcRange range)
    {
        var place = range.Area == PlcArea.S7DataBlock ? $"DB{range.Db}" : "Adres";
        return code switch
        {
            0x03 => $"{place} okunamadı: PLC erişime izin vermiyor (hata 03). TIA Portal'da PUT/GET erişimini ve blok korumasını kontrol edin.",
            0x05 => $"{place} okunamadı: adres aralık dışında (hata 05).",
            0x0A => $"{place} okunamadı: PLC'de yok veya \"Optimized block access\" açık (hata 0A).",
            _ => $"{place} okunamadı (hata {code:X2}).",
        };
    }
}
