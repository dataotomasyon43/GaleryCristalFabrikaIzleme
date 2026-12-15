using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.Application.History;

public enum ConsumptionStep { Hour, Day, Week, Month, Year }

/// <param name="FromUtc">Dahil.</param>
/// <param name="ToUtc">Hariç.</param>
public sealed record ConsumptionQuery(DateTime FromUtc, DateTime ToUtc, ConsumptionStep Step, AggregateMetric Metric, IReadOnlyCollection<int> MachineIds);

/// <param name="Coverage">0-1: geçerli veriyle kaplanan süre / bugüne kadar geçen süre.</param>
public sealed record ConsumptionRow(int MachineId, DateTime StartUtc, DateTime EndUtc, double Value, double Coverage);

/// <summary>Dönemsel tüketim. Hafta, ay ve yıl günlük satırların toplamıdır; böylece toplamlar günlerle tutarlı kalır.</summary>
public sealed class ConsumptionService(IHistoryStore history, TimeProvider time)
{
    private static readonly FactoryCalendar Calendar = FactoryCalendar.Istanbul;

    /// <summary>Seçilen her makine ve her (başlamış) adım için bir satır; verisi olmayan adım 0 değer ve 0 kapsamla gelir.</summary>
    public async Task<IReadOnlyList<ConsumptionRow>> GetAsync(ConsumptionQuery q, CancellationToken ct = default)
    {
        var hourly = q.Step == ConsumptionStep.Hour;
        var data = await history.GetAggregatesAsync(hourly ? AggregateLevel.Hour : AggregateLevel.Day, q.Metric, q.FromUtc, q.ToUtc, q.MachineIds, ct);
        var byMachine = data.ToLookup(r => r.MachineId);
        var now = time.GetUtcNow().UtcDateTime;

        var units = new List<(Period Unit, DateTime Bucket)>();
        for (var unit = hourly ? Calendar.Hour(q.FromUtc) : Calendar.Day(q.FromUtc); unit.StartUtc < q.ToUtc && unit.StartUtc < now;
            unit = hourly ? Calendar.Hour(unit.EndUtc) : Calendar.Day(unit.EndUtc))
            units.Add((unit, BucketStart(q.Step, unit.StartUtc)));

        var result = new List<ConsumptionRow>();
        foreach (var machine in q.MachineIds)
        {
            var values = byMachine[machine].ToDictionary(r => r.PeriodStartUtc);
            foreach (var bucket in units.GroupBy(u => u.Bucket))
            {
                double value = 0, covered = 0, expected = 0;
                foreach (var (unit, _) in bucket)
                {
                    var expectedMinutes = (Math.Min(unit.EndUtc.Ticks, now.Ticks) - unit.StartUtc.Ticks) / (double)TimeSpan.TicksPerMinute;
                    expected += expectedMinutes;
                    if (!values.TryGetValue(unit.StartUtc, out var row)) continue;
                    value += row.Value;
                    covered += Math.Min(expectedMinutes, row.CoveragePercent / 100 * (unit.EndUtc - unit.StartUtc).TotalMinutes);
                }
                result.Add(new(machine, bucket.Key, bucket.Max(u => u.Unit.EndUtc), value, expected > 0 ? covered / expected : 1));
            }
        }
        return result;
    }

    private static DateTime BucketStart(ConsumptionStep step, DateTime unitStartUtc) => step switch
    {
        ConsumptionStep.Week => Calendar.Week(unitStartUtc).StartUtc,
        ConsumptionStep.Month => Calendar.Month(unitStartUtc).StartUtc,
        ConsumptionStep.Year => Calendar.Year(unitStartUtc).StartUtc,
        _ => unitStartUtc,
    };
}
