using System.Globalization;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Communication.Addressing;

public enum ModbusArea { Coil = 1, DiscreteInput = 2, HoldingRegister = 3, InputRegister = 4 }

/// <summary>PLC cihaz adresinin (D21000, M16, X0.1) sıfır tabanlı Modbus karşılığı.</summary>
public readonly record struct ModbusAddress(ModbusArea Area, int Offset)
{
    public bool IsBit => Area is ModbusArea.Coil or ModbusArea.DiscreteInput;

    public static ModbusAddress Parse(PlcFamily family, string address) =>
        TryParse(family, address, out var result) ? result
            : throw new FormatException($"\"{address}\" adresi {family} için geçerli değil.");

    public static bool TryParse(PlcFamily family, string? address, out ModbusAddress result)
    {
        result = default;
        var text = (address ?? "").Trim().ToUpperInvariant();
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
    private static ModbusAddress? DeltaAs(string device, string number) => device switch
    {
        "D" => Linear(number, 30000, ModbusArea.HoldingRegister, 0x0000),
        "SR" => Linear(number, 2048, ModbusArea.HoldingRegister, 0xC000),
        "M" => Linear(number, 8192, ModbusArea.Coil, 0x0000),
        "SM" => Linear(number, 2048, ModbusArea.Coil, 0x4000),
        "X" => WordBit(number, ModbusArea.DiscreteInput, 0x6000),
        "Y" => WordBit(number, ModbusArea.Coil, 0xA000),
        _ => null,
    };

    private static ModbusAddress? DeltaDvp(string device, string number) => device switch
    {
        "D" => Number(number) switch
        {
            >= 0 and < 4096 and var n => new(ModbusArea.HoldingRegister, 0x1000 + n),
            >= 4096 and < 12000 and var n => new(ModbusArea.HoldingRegister, 0x9000 + n - 4096),
            _ => null,
        },
        "M" => Number(number) switch
        {
            >= 0 and < 1536 and var n => new(ModbusArea.Coil, 0x0800 + n),
            >= 1536 and < 4096 and var n => new(ModbusArea.Coil, 0xB000 + n - 1536),
            _ => null,
        },
        "X" => Octal(number, ModbusArea.DiscreteInput, 0x0400),
        "Y" => Octal(number, ModbusArea.Coil, 0x0500),
        _ => null,
    };

    private static ModbusAddress? Generic(string device, string number) => device switch
    {
        "HR" => Linear(number, 65536, ModbusArea.HoldingRegister, 0),
        "IR" => Linear(number, 65536, ModbusArea.InputRegister, 0),
        "C" => Linear(number, 65536, ModbusArea.Coil, 0),
        "DI" => Linear(number, 65536, ModbusArea.DiscreteInput, 0),
        _ => null,
    };

    private static int Number(string s) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;

    private static ModbusAddress? Linear(string s, int limit, ModbusArea area, int start) =>
        Number(s) is >= 0 and var n && n < limit ? new(area, start + n) : null;

    private static ModbusAddress? WordBit(string s, ModbusArea area, int start)
    {
        var parts = s.Split('.');
        return parts.Length == 2 && Number(parts[0]) is >= 0 and < 64 and var word && Number(parts[1]) is >= 0 and < 16 and var bit
            ? new(area, start + word * 16 + bit) : null;
    }

    private static ModbusAddress? Octal(string s, ModbusArea area, int start) =>
        s.Length <= 3 && s.All(c => c is >= '0' and <= '7') && Convert.ToInt32(s, 8) is < 256 and var n ? new(area, start + n) : null;
}
