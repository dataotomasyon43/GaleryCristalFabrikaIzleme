using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.Communication.Simulation;

/// <summary>PLC olmadan arayüzü denemek için tutarlı değer üretir. Üretilen her değer simülasyon olarak işaretlidir.</summary>
public static class PlantSimulator
{
    private static readonly DateTime Origin = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static IReadOnlyList<LiveValue> Generate(IReadOnlyList<TagBinding> bindings, DateTime nowUtc)
    {
        var machines = bindings.Where(b => b.MachineId is not null).Select(b => b.MachineId!.Value).Distinct().ToList();
        var withGas = bindings.Where(b => b is { Gas: not null, MachineId: not null }).Select(b => b.MachineId!.Value).ToHashSet();
        var values = new List<LiveValue>();
        foreach (var b in bindings)
        {
            double? value = b switch
            {
                { Energy: { } e, MachineId: { } id } => Energy(e, id, nowUtc),
                { Energy: { } e } => machines.Sum(id => Energy(e, id, nowUtc)),
                { Gas: { } g, MachineId: { } id } => Hours(g.ToString(), nowUtc) * GasRate(id),
                { Gas: { } g } => withGas.Sum(id => Hours(g.ToString(), nowUtc) * GasRate(id)),
                // Makine PLC'sinin proses değerleri
                { Tag.DataType: TagDataType.Bool } => 1,
                _ => 50 + 10 * Math.Sin(nowUtc.TimeOfDay.TotalSeconds / 11 + b.Tag.Id),
            };
            if (value is { } v)
                values.Add(new LiveValue { TagId = b.Tag.Id, Value = v, Quality = DataQuality.Good, ReadAtUtc = nowUtc, IsSimulated = true });
        }
        return values;
    }

    private static bool Runs(int id) => id % 4 != 3;
    private static double Power(int id) => Runs(id) ? 60 + id * 37 % 160 : 0;
    private static double GasRate(int id) => Runs(id) ? 12 + id * 7 % 30 : 0;

    private static double Energy(EnergyMetric metric, int id, DateTime now)
    {
        var wave = Math.Sin(now.TimeOfDay.TotalSeconds / 9 + id);
        var current = Power(id) / (Math.Sqrt(3) * 0.4 * 0.86);
        return metric switch
        {
            EnergyMetric.RunningByCurrent => Runs(id) ? 1 : 0,
            EnergyMetric.ActivePower => Power(id),
            EnergyMetric.CurrentL1 or EnergyMetric.CurrentL2 or EnergyMetric.CurrentL3 or EnergyMetric.CurrentAverage =>
                current * (1 + 0.02 * wave),
            EnergyMetric.VoltageL1 or EnergyMetric.VoltageL2 or EnergyMetric.VoltageL3 => 400 + 3 * wave,
            EnergyMetric.RunThresholdCurrent => 20,
            _ => Hours(metric.ToString(), now) * Power(id),
        };
    }

    /// <summary>Ölçümün kapsadığı süre; "bugün" ve "bu ay" gibi değerler böylece birbiriyle tutarlı olur.</summary>
    private static double Hours(string metric, DateTime now)
    {
        var c = FactoryCalendar.Istanbul;
        double Since(DateTime start) => (now - start).TotalHours;
        double Length(Period p) => (p.EndUtc - p.StartUtc).TotalHours;
        return metric switch
        {
            "CurrentHour" => Since(c.Hour(now).StartUtc),
            "PreviousHour" => 1,
            "Today" => Since(c.Day(now).StartUtc),
            "PreviousDay" => 24,
            "CurrentWeek" => Since(c.Week(now).StartUtc),
            "PreviousWeek" => 168,
            "CurrentMonth" => Since(c.Month(now).StartUtc),
            "PreviousMonth" => Length(c.Month(c.Month(now).StartUtc.AddSeconds(-1))),
            "SinceLastStart" => 3 + Since(c.Hour(now).StartUtc),
            "PreviousRun" => 7.5,
            _ => Since(Origin),
        };
    }
}
