using System.Globalization;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Plc;

/// <summary>İlk dördü Modbus fonksiyon kodu, kalanı S7 alan kodudur.</summary>
public enum PlcArea
{
    Coil = 1, DiscreteInput = 2, HoldingRegister = 3, InputRegister = 4,
    S7Input = 0x81, S7Output = 0x82, S7Memory = 0x83, S7DataBlock = 0x84,
}

public enum AddressWidth { Register, Bit, Byte, Word, DoubleWord }

public static class PlcAreaExtensions
{
    public static bool IsS7(this PlcArea area) => area >= PlcArea.S7Input;
}

/// <summary>PLC cihaz adresinin (D21000, M16, DB10.DBD4) haberleşmedeki karşılığı.</summary>
/// <param name="Offset">Modbus'ta sıfır tabanlı register veya bit, S7'de bayt numarası.</param>
/// <param name="Bit">Yalnızca S7 bit adreslerinde bayt içindeki bit.</param>
public readonly record struct PlcAddress(PlcArea Area, int Offset, int Db = 0, AddressWidth Width = AddressWidth.Register, int Bit = 0)
{
    public bool IsBit => Width == AddressWidth.Bit || Area is PlcArea.Coil or PlcArea.DiscreteInput;

    /// <summary>Adres bu veri tipiyle okunamıyorsa nedenini döndürür.</summary>
    public string? TypeError(TagDataType type)
    {
        if (IsBit) return type == TagDataType.Bool ? null : "Bit adresinin veri tipi Bool olmalıdır.";
        if (!Area.IsS7()) return type == TagDataType.UInt8 ? "8 bit tip yalnızca Siemens bayt adreslerinde (MB10 gibi) kullanılır." : null;
        return (Width, type) switch
        {
            (_, TagDataType.Bool) => "Bool için DB10.DBX0.0 veya M0.0 gibi bir bit adresi yazın.",
            (AddressWidth.Byte, TagDataType.UInt8) => null,
            (AddressWidth.Byte, _) => "DBB ve MB adresleri 8 bittir.",
            (AddressWidth.Word, TagDataType.Int16 or TagDataType.UInt16) => null,
            (AddressWidth.Word, _) => "DBW ve MW adresleri 16 bittir. 32 bit için DBD veya MD yazın.",
            (_, TagDataType.UInt8 or TagDataType.Int16 or TagDataType.UInt16) => "DBD ve MD adresleri 32 bittir. 16 bit için DBW veya MW yazın.",
            _ => null,
        };
    }

    /// <param name="registers">Register sayısı; bit adresinde ve tek genişlikli S7 adreslerinde dikkate alınmaz.</param>
    public PlcRange Range(int registers) => new(Area, Offset, Width switch
    {
        AddressWidth.Bit or AddressWidth.Byte => 1,
        AddressWidth.Word => 2,
        AddressWidth.DoubleWord => registers > 2 ? 8 : 4,
        _ => IsBit ? 1 : registers,
    }, Db);

    /// <summary>Okunan bloktan bu adrese ait word'leri (bit ve baytta tek eleman) çıkarır.</summary>
    public ushort[] Extract(ReadOnlySpan<ushort> data)
    {
        if (!Area.IsS7()) return data.ToArray();
        if (Width == AddressWidth.Bit) return [(ushort)(data[0] >> Bit & 1)];
        if (Width == AddressWidth.Byte) return [data[0]];
        var words = new ushort[data.Length / 2];
        for (var i = 0; i < words.Length; i++) words[i] = (ushort)(data[2 * i] << 8 | data[2 * i + 1]);
        return words;
    }

    public static PlcAddress Parse(PlcFamily family, string address) =>
        TryParse(family, address, out var result) ? result
            : throw new FormatException($"\"{address}\" adresi {family} için geçerli değil.");

    public static bool TryParse(PlcFamily family, string? address, out PlcAddress result)
    {
        result = default;
        var text = (address ?? "").Trim().ToUpperInvariant();
        if (family == PlcFamily.SiemensS7)
        {
            var siemens = SiemensAddress.Parse(text);
            result = siemens.GetValueOrDefault();
            return siemens is not null;
        }
        var split = text.TakeWhile(char.IsAsciiLetter).Count();
        if (split == 0 || split == text.Length) return false;
        var mapped = family switch
        {
            PlcFamily.DeltaAs => DeltaAs(text[..split], text[split..]),
            PlcFamily.DeltaDvp => DeltaDvp(text[..split], text[split..]),
            _ => Generic(text[..split], text[split..]),
        };
        result = mapped.GetValueOrDefault();
        return mapped is not null;
    }

    // Sahada doğrulanacak: AS serisi adres tablosu (docs/REGISTER_HARITASI.md).
    private static PlcAddress? DeltaAs(string device, string number) => device switch
    {
        "D" => Linear(number, 30000, PlcArea.HoldingRegister, 0x0000),
        "SR" => Linear(number, 2048, PlcArea.HoldingRegister, 0xC000),
        "M" => Linear(number, 8192, PlcArea.Coil, 0x0000),
        "SM" => Linear(number, 2048, PlcArea.Coil, 0x4000),
        "X" => WordBit(number, PlcArea.DiscreteInput, 0x6000),
        "Y" => WordBit(number, PlcArea.Coil, 0xA000),
        _ => null,
    };

    private static PlcAddress? DeltaDvp(string device, string number) => device switch
    {
        "D" => Number(number) switch
        {
            >= 0 and < 4096 and var n => new(PlcArea.HoldingRegister, 0x1000 + n),
            >= 4096 and < 12000 and var n => new(PlcArea.HoldingRegister, 0x9000 + n - 4096),
            _ => null,
        },
        "M" => Number(number) switch
        {
            >= 0 and < 1536 and var n => new(PlcArea.Coil, 0x0800 + n),
            >= 1536 and < 4096 and var n => new(PlcArea.Coil, 0xB000 + n - 1536),
            _ => null,
        },
        "X" => Octal(number, PlcArea.DiscreteInput, 0x0400),
        "Y" => Octal(number, PlcArea.Coil, 0x0500),
        _ => null,
    };

    private static PlcAddress? Generic(string device, string number) => device switch
    {
        "HR" => Linear(number, 65536, PlcArea.HoldingRegister, 0),
        "IR" => Linear(number, 65536, PlcArea.InputRegister, 0),
        "C" => Linear(number, 65536, PlcArea.Coil, 0),
        "DI" => Linear(number, 65536, PlcArea.DiscreteInput, 0),
        _ => null,
    };

    private static int Number(string s) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;

    private static PlcAddress? Linear(string s, int limit, PlcArea area, int start) =>
        Number(s) is >= 0 and var n && n < limit ? new(area, start + n) : null;

    private static PlcAddress? WordBit(string s, PlcArea area, int start)
    {
        var parts = s.Split('.');
        return parts.Length == 2 && Number(parts[0]) is >= 0 and < 64 and var word && Number(parts[1]) is >= 0 and < 16 and var bit
            ? new(area, start + word * 16 + bit) : null;
    }

    private static PlcAddress? Octal(string s, PlcArea area, int start) =>
        s.Length <= 3 && s.All(c => c is >= '0' and <= '7') && Convert.ToInt32(s, 8) is < 256 and var n ? new(area, start + n) : null;
}

/// <summary>Tek istekte okunacak ardışık alan. S7'de birim bayttır.</summary>
public readonly record struct PlcRange(PlcArea Area, int Offset, int Count, int Db = 0);
