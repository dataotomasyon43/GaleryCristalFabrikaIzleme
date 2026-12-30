using FactoryMonitor.Application.History;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.App.Services;

/// <summary>Ana sayfa grafikleri: son 24 saat ve makinelere göre bugün elektrik tüketimi. Ana sayfa ve tasarımcı aynı hesabı kullanır.</summary>
public static class HomeCharts
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);
    private static readonly FactoryCalendar Calendar = FactoryCalendar.Istanbul;

    public static async Task<IReadOnlyDictionary<string, HomeChartData>> LoadAsync(ConsumptionService consumption, IReadOnlyList<MachineInfo> machines, DateTime nowUtc)
    {
        if (machines.Count == 0) return new Dictionary<string, HomeChartData>();
        var ids = machines.Select(m => m.Id).ToList();
        var hour = Calendar.Hour(nowUtc);
        var day = Calendar.Day(nowUtc);
        var hourQuery = new ConsumptionQuery(hour.StartUtc.AddHours(-23), hour.EndUtc, ConsumptionStep.Hour, AggregateMetric.ElectricityKwh, ids);
        var dayQuery = new ConsumptionQuery(day.StartUtc, day.EndUtc, ConsumptionStep.Day, AggregateMetric.ElectricityKwh, ids);
        var hourRows = await Task.Run(() => consumption.GetAsync(hourQuery));
        var dayRows = await Task.Run(() => consumption.GetAsync(dayQuery));

        var buckets = hourRows.Select(r => r.StartUtc).Distinct().Order().ToList();
        return new Dictionary<string, HomeChartData>
        {
            [HomeScreen.Last24hChart] = new([.. buckets.Select(b => Calendar.ToLocal(b).ToString("HH:00"))], [.. buckets.Select(b => SumCovered(hourRows, b))], "kWh"),
            [HomeScreen.TodayByMachineChart] = new([.. machines.Select(m => m.Name)],
                [.. machines.Select(m => ValueOrNull(dayRows.FirstOrDefault(r => r.MachineId == m.Id)))], "kWh"),
        };
    }

    /// <summary>Verisi olan makinelerin toplamı; hiçbirinde veri yoksa boşluk.</summary>
    private static double? SumCovered(IReadOnlyList<ConsumptionRow> rows, DateTime bucket)
    {
        var covered = rows.Where(r => r.StartUtc == bucket && r.Coverage > 0).ToList();
        return covered.Count == 0 ? null : covered.Sum(r => r.Value);
    }

    private static double? ValueOrNull(ConsumptionRow? row) => row is { Coverage: > 0 } ? row.Value : null;

    public static HomeData CreateData(FactorySnapshot s, IReadOnlyDictionary<string, HomeChartData> charts) =>
        new(HomeScreen.Kpis(s), HomeScreen.RunningText(s), s.Machines, charts);
}
