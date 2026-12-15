using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Application.Services;

/// <summary>Eşleştirme ekranındaki ölçümler ve yeni tag için varsayılanlar (merkezi Delta PLC programındaki biçimler).</summary>
public sealed record MetricInfo(string Label, EnergyMetric? Energy, GasMetric? Gas, string? Unit, double Scale, int Decimals,
    TagDataType DataType, PollingGroup Group)
{
    public PlcTag CreateTag(int connectionId, string owner, string address) => new()
    {
        ConnectionId = connectionId, Name = $"{owner}.{(Gas is null ? "Energy" : "Gas")}.{Energy?.ToString() ?? Gas.ToString()}",
        Address = address, DataType = DataType, Scale = Scale, Unit = Unit, Decimals = Decimals, PollingGroup = Group,
        Verification = TagVerification.Unverified,
    };
}

public static class MetricCatalog
{
    private static MetricInfo E(string label, EnergyMetric m, string? unit, double scale, int decimals,
        TagDataType type = TagDataType.Int32, PollingGroup group = PollingGroup.Energy) => new(label, m, null, unit, scale, decimals, type, group);
    private static MetricInfo Kwh(string label, EnergyMetric m) => E(label, m, "kWh", 0.001, 3);
    private static MetricInfo G(string label, GasMetric m) => new(label, null, m, "m³", 0.1, 1, TagDataType.Int32, PollingGroup.Gas);

    public static IReadOnlyList<MetricInfo> Energy { get; } =
    [
        Kwh("Sayaç toplamı", EnergyMetric.Total), Kwh("Bu saat", EnergyMetric.CurrentHour), Kwh("Önceki saat", EnergyMetric.PreviousHour),
        Kwh("Bugün", EnergyMetric.Today), Kwh("Önceki gün", EnergyMetric.PreviousDay),
        Kwh("Bu ay", EnergyMetric.CurrentMonth), Kwh("Önceki ay", EnergyMetric.PreviousMonth),
        Kwh("Son başlatmadan beri", EnergyMetric.SinceLastStart), Kwh("Önceki çalışma", EnergyMetric.PreviousRun),
        E("Anlık güç", EnergyMetric.ActivePower, "kW", 0.1, 1),
        E("Akım L1", EnergyMetric.CurrentL1, "A", 0.1, 1), E("Akım L2", EnergyMetric.CurrentL2, "A", 0.1, 1), E("Akım L3", EnergyMetric.CurrentL3, "A", 0.1, 1),
        E("Ortalama akım", EnergyMetric.CurrentAverage, "A", 0.1, 1),
        E("Gerilim L1", EnergyMetric.VoltageL1, "V", 0.1, 1), E("Gerilim L2", EnergyMetric.VoltageL2, "V", 0.1, 1), E("Gerilim L3", EnergyMetric.VoltageL3, "V", 0.1, 1),
        E("Çalışma eşiği", EnergyMetric.RunThresholdCurrent, "A", 0.1, 1, group: PollingGroup.Slow),
        E("Çalışıyor biti", EnergyMetric.RunningByCurrent, null, 1, 0, TagDataType.Bool, PollingGroup.FastDigital),
    ];

    /// <summary>Fabrika toplamında yalnızca toplanabilir ölçümler anlamlıdır.</summary>
    public static IReadOnlyList<MetricInfo> EnergyTotals { get; } =
        [.. Energy.Where(m => m.Unit == "kWh" && m.Energy is not (EnergyMetric.SinceLastStart or EnergyMetric.PreviousRun) || m.Energy == EnergyMetric.ActivePower)];

    public static IReadOnlyList<MetricInfo> Gas { get; } =
    [
        G("Sayaç toplamı", GasMetric.Total), G("Bu saat", GasMetric.CurrentHour), G("Önceki saat", GasMetric.PreviousHour),
        G("Bugün", GasMetric.Today), G("Önceki gün", GasMetric.PreviousDay), G("Bu ay", GasMetric.CurrentMonth), G("Önceki ay", GasMetric.PreviousMonth),
        G("Son başlatmadan beri", GasMetric.SinceLastStart), G("Önceki çalışma", GasMetric.PreviousRun),
    ];

    public static IReadOnlyList<MetricInfo> GasTotals { get; } =
        [.. Gas.Where(m => m.Gas is not (GasMetric.SinceLastStart or GasMetric.PreviousRun))];
}
