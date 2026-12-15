using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Plc;

namespace FactoryMonitor.App.ViewModels;

/// <summary>PLC ailesine göre değişen seçenek ve ipuçları.</summary>
internal static class TagOptions
{
    public static readonly Option<PlcFamily>[] Families =
    [
        new("Siemens S7 (1200, 1500, 300)", PlcFamily.SiemensS7), new("Delta AS serisi", PlcFamily.DeltaAs),
        new("Delta DVP serisi", PlcFamily.DeltaDvp), new("Modbus TCP cihazı (analizör vb.)", PlcFamily.GenericModbus),
    ];

    private static readonly Option<TagDataType>[] Common =
    [
        new("Bool (bit)", TagDataType.Bool), new("16 bit işaretli", TagDataType.Int16), new("16 bit işaretsiz", TagDataType.UInt16),
        new("32 bit işaretli", TagDataType.Int32), new("32 bit işaretsiz", TagDataType.UInt32), new("32 bit float", TagDataType.Float32),
        new("64 bit işaretli", TagDataType.Int64), new("64 bit float", TagDataType.Float64),
    ];
    private static readonly Option<TagDataType>[] Siemens =
    [
        new("Bool", TagDataType.Bool), new("Byte, USInt", TagDataType.UInt8), new("Int", TagDataType.Int16), new("Word, UInt", TagDataType.UInt16),
        new("DInt", TagDataType.Int32), new("DWord, UDInt", TagDataType.UInt32), new("Real", TagDataType.Float32),
        new("LInt", TagDataType.Int64), new("LReal", TagDataType.Float64),
    ];

    public static IReadOnlyList<Option<TagDataType>> Types(PlcFamily family) => family == PlcFamily.SiemensS7 ? Siemens : Common;

    public static string Hint(PlcFamily family) => family switch
    {
        PlcFamily.SiemensS7 => "Örnek adresler: DB10.DBD4, DB10.DBW2, DB10.DBX0.0, MD20, M0.1, I0.0",
        PlcFamily.DeltaAs => "Örnek adresler: D21000, M0, X0.4",
        PlcFamily.DeltaDvp => "Örnek adresler: D500, M100, X10",
        _ => "Örnek adresler: HR100 (holding), IR100 (input), C10 (coil), DI10. Sıfırdan başlar.",
    };

    public static string Example(PlcFamily family) => family switch
    {
        PlcFamily.SiemensS7 => "MW0", PlcFamily.GenericModbus => "HR0", _ => "D0",
    };

    /// <summary>Yazılan adres seçili tiple okunamıyorsa uygun tipi önerir.</summary>
    public static TagDataType Suggest(PlcFamily family, string address, TagDataType current) =>
        !PlcAddress.TryParse(family, address, out var a) || a.TypeError(current) is null ? current
            : a.IsBit ? TagDataType.Bool
            : a.Width switch
            {
                AddressWidth.Byte => TagDataType.UInt8, AddressWidth.Word => TagDataType.Int16, AddressWidth.DoubleWord => TagDataType.Float32, _ => current,
            };
}
