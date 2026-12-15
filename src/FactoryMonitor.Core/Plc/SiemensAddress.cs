using System.Globalization;
using System.Text.RegularExpressions;

namespace FactoryMonitor.Core.Plc;

/// <summary>TIA Portal yazımındaki adresler: DB10.DBD4, %DB10.DBX0.3, MW20, I0.1. Offset bayt cinsindendir.</summary>
internal static partial class SiemensAddress
{
    [GeneratedRegex(@"^%?(?:DB(?<db>\d{1,5})\.DB|(?<area>[MIEQA]))(?:(?<width>[BWD])(?<byte>\d{1,5})|(?<x>X?)(?<byte>\d{1,5})\.(?<bit>[0-7]))$")]
    private static partial Regex Pattern();

    public static PlcAddress? Parse(string text)
    {
        if (Pattern().Match(text) is not { Success: true } m) return null;
        var isDb = m.Groups["db"].Success;
        var isBit = m.Groups["bit"].Success;
        // Bit yazımı DB'de DBX0.0, diğer alanlarda M0.0 biçimindedir.
        if (isBit && m.Groups["x"].Length > 0 != isDb) return null;
        var db = isDb ? Number("db") : 0;
        var offset = Number("byte");
        if (offset > ushort.MaxValue || isDb && db is 0 or > ushort.MaxValue) return null;
        var area = isDb ? PlcArea.S7DataBlock : m.Groups["area"].Value switch
        {
            "M" => PlcArea.S7Memory, "I" or "E" => PlcArea.S7Input, _ => PlcArea.S7Output,
        };
        var width = isBit ? AddressWidth.Bit : m.Groups["width"].Value switch
        {
            "B" => AddressWidth.Byte, "W" => AddressWidth.Word, _ => AddressWidth.DoubleWord,
        };
        return new PlcAddress(area, offset, db, width, isBit ? Number("bit") : 0);

        int Number(string group) => int.Parse(m.Groups[group].ValueSpan, CultureInfo.InvariantCulture);
    }
}
