using FactoryMonitor.Application.History;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

public sealed class HistoryStore(IDbContextFactory<MonitorDbContext> factory) : IHistoryStore
{
    /// <summary>Arayüzün güncel saydığı sınırla aynıdır (DashboardService.MaxValueAge).</summary>
    private static readonly TimeSpan MaxValueAge = TimeSpan.FromSeconds(15);

    private readonly record struct Reading(double? Value, DataQuality Quality, bool IsSimulated);

    public async Task WriteSamplesAsync(DateTime minuteUtc, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var live = await db.LiveValues.AsNoTracking().ToDictionaryAsync(l => l.TagId, ct);

        Reading Read(int tagId)
        {
            if (!live.TryGetValue(tagId, out var l) || l.ReadAtUtc is not { } at) return new(null, DataQuality.NoData, l?.IsSimulated ?? false);
            if (l.Quality != DataQuality.Good) return new(null, l.Quality, l.IsSimulated);
            if (minuteUtc - at > MaxValueAge || l.Value is null) return new(null, DataQuality.Stale, l.IsSimulated);
            return new(l.Value, DataQuality.Good, l.IsSimulated);
        }

        // Makineye bağlı satırlar; makinesiz (fabrika toplamı) satırlar makine örneği üretmez.
        var energyMaps = await db.EnergyTagMappings.AsNoTracking().Where(m => m.MachineId != null).ToListAsync(ct);
        var gasMaps = await db.GasTagMappings.AsNoTracking().Where(m => m.MachineId != null && m.Metric == GasMetric.Total).ToListAsync(ct);

        var existingEnergy = (await db.EnergySamples.Where(s => s.TimestampUtc == minuteUtc).Select(s => s.MachineId).ToListAsync(ct)).ToHashSet();
        var existingGas = (await db.GasSamples.Where(s => s.TimestampUtc == minuteUtc).Select(s => s.MachineId).ToListAsync(ct)).ToHashSet();
        var existingTags = (await db.TagSamples.Where(s => s.TimestampUtc == minuteUtc).Select(s => s.TagId).ToListAsync(ct)).ToHashSet();

        foreach (var g in energyMaps.GroupBy(m => m.MachineId!.Value).Where(g => !existingEnergy.Contains(g.Key)))
        {
            var used = g.Where(m => m.Metric is EnergyMetric.Total or EnergyMetric.ActivePower or EnergyMetric.CurrentAverage).ToList();
            if (used.Count == 0) continue;
            Reading? R(EnergyMetric metric) => used.FirstOrDefault(m => m.Metric == metric) is { } m ? Read(m.TagId) : null;
            var (total, power, current) = (R(EnergyMetric.Total), R(EnergyMetric.ActivePower), R(EnergyMetric.CurrentAverage));
            var all = new[] { total, power, current }.OfType<Reading>().ToList();
            db.EnergySamples.Add(new EnergySample
            {
                MachineId = g.Key, TimestampUtc = minuteUtc, TotalKwh = total?.Value, PowerKw = power?.Value, CurrentAverage = current?.Value,
                Quality = Worst(all), IsSimulated = all.Any(r => r.IsSimulated),
            });
        }

        foreach (var m in gasMaps.GroupBy(m => m.MachineId!.Value).Where(g => !existingGas.Contains(g.Key)).Select(g => g.First()))
        {
            var r = Read(m.TagId);
            db.GasSamples.Add(new GasSample { MachineId = m.MachineId!.Value, TimestampUtc = minuteUtc, TotalM3 = r.Value, Quality = r.Quality, IsSimulated = r.IsSimulated });
        }

        var trendTags = db.ScreenWidgets.Where(w => w.WidgetType == WidgetCatalog.Trend && w.TagId != null && w.Layout!.Status == LayoutStatus.Published).Select(w => w.TagId!.Value);
        var tagIds = await db.PlcTags.AsNoTracking()
            .Where(t => t.IsActive && t.DataType != TagDataType.Bool && (t.Connection!.Role == ConnectionRole.Machine || trendTags.Contains(t.Id)))
            .Select(t => t.Id).ToListAsync(ct);
        foreach (var id in tagIds.Where(id => !existingTags.Contains(id)))
        {
            var r = Read(id);
            db.TagSamples.Add(new TagSample { TagId = id, TimestampUtc = minuteUtc, Value = r.Value, Quality = r.Quality, IsSimulated = r.IsSimulated });
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Birleşik örneğin kalitesi: tamamı iyiyse iyi, değilse en kötü olanı.</summary>
    private static DataQuality Worst(IReadOnlyList<Reading> readings)
    {
        if (readings.Count == 0) return DataQuality.NotConfigured;
        static int Rank(DataQuality q) => q switch
        {
            DataQuality.Good => 0, DataQuality.NotConfigured => 1, DataQuality.NoData => 2, DataQuality.Stale => 3, DataQuality.Bad => 4, _ => 5,
        };
        return readings.Select(r => r.Quality).MaxBy(Rank);
    }

    public async Task DeleteOldAsync(DateTime tagSamplesBeforeUtc, DateTime energyGasSamplesBeforeUtc, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.TagSamples.Where(s => s.TimestampUtc < tagSamplesBeforeUtc).ExecuteDeleteAsync(ct);
        await db.EnergySamples.Where(s => s.TimestampUtc < energyGasSamplesBeforeUtc).ExecuteDeleteAsync(ct);
        await db.GasSamples.Where(s => s.TimestampUtc < energyGasSamplesBeforeUtc).ExecuteDeleteAsync(ct);
    }

    public async Task RebuildHourAsync(Period hour, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();

        var energyMachines = await db.EnergyTagMappings.AsNoTracking().Where(m => m.MachineId != null && m.Metric == EnergyMetric.Total)
            .Select(m => m.MachineId!.Value).Distinct().ToListAsync(ct);
        var gasMachines = await db.GasTagMappings.AsNoTracking().Where(m => m.MachineId != null && m.Metric == GasMetric.Total)
            .Select(m => m.MachineId!.Value).Distinct().ToListAsync(ct);

        foreach (var id in energyMachines)
        {
            // Yalnızca gerçek ve iyi kaliteli örnekler; simüle örnek özete girmez.
            var q = db.EnergySamples.AsNoTracking()
                .Where(s => s.MachineId == id && s.Quality == DataQuality.Good && s.TotalKwh != null && !s.IsSimulated && s.TimestampUtc < hour.EndUtc);
            var samples = await LoadAsync(q.Select(s => new Row { At = s.TimestampUtc, Value = s.TotalKwh }), hour, ct);
            await UpsertAsync(db.HourlyAggregates, id, AggregateMetric.ElectricityKwh, hour, CounterMath.Compute(hour, samples), ct);
        }
        foreach (var id in gasMachines)
        {
            var q = db.GasSamples.AsNoTracking()
                .Where(s => s.MachineId == id && s.Quality == DataQuality.Good && s.TotalM3 != null && !s.IsSimulated && s.TimestampUtc < hour.EndUtc);
            var samples = await LoadAsync(q.Select(s => new Row { At = s.TimestampUtc, Value = s.TotalM3 }), hour, ct);
            await UpsertAsync(db.HourlyAggregates, id, AggregateMetric.GasM3, hour, CounterMath.Compute(hour, samples), ct);
        }

        // Üretim sayacı (ton): makineye Ayarlar'dan atanan tag'in dakikalık örneklerinden, kWh ile aynı kurallarla.
        var productionTags = await db.MachineTagMappings.AsNoTracking().Where(m => m.Role == MachineTagRole.ProductionCounter)
            .Select(m => new { m.MachineId, m.TagId }).ToListAsync(ct);
        foreach (var pt in productionTags)
        {
            var q = db.TagSamples.AsNoTracking()
                .Where(s => s.TagId == pt.TagId && s.Quality == DataQuality.Good && s.Value != null && !s.IsSimulated && s.TimestampUtc < hour.EndUtc);
            var samples = await LoadAsync(q.Select(s => new Row { At = s.TimestampUtc, Value = s.Value }), hour, ct);
            await UpsertAsync(db.HourlyAggregates, pt.MachineId, AggregateMetric.ProductionTon, hour, CounterMath.Compute(hour, samples), ct);
        }

        // Çalışma süresi: gerçek (simüle olmayan) olaylardan; henüz bitmemiş saatte yalnızca geçen kısım sayılır.
        var machinesWithEvents = await db.MachineEvents.AsNoTracking()
            .Where(e => !e.IsSimulated && e.TimestampUtc < hour.EndUtc).Select(e => e.MachineId).Distinct().ToListAsync(ct);
        var until = DateTime.UtcNow < hour.EndUtc ? DateTime.UtcNow : hour.EndUtc;
        foreach (var id in machinesWithEvents)
        {
            if (until <= hour.StartUtc) break;
            var before = await db.MachineEvents.AsNoTracking()
                .Where(e => e.MachineId == id && !e.IsSimulated && e.TimestampUtc < hour.StartUtc)
                .OrderByDescending(e => e.TimestampUtc).ThenByDescending(e => e.Id).Select(e => (MachineEventType?)e.Type).FirstOrDefaultAsync(ct);
            var inside = await db.MachineEvents.AsNoTracking()
                .Where(e => e.MachineId == id && !e.IsSimulated && e.TimestampUtc >= hour.StartUtc && e.TimestampUtc < hour.EndUtc)
                .OrderBy(e => e.TimestampUtc).ThenBy(e => e.Id).Select(e => new RunEvent(e.TimestampUtc, e.Type)).ToListAsync(ct);
            var r = RunTimeMath.Compute(new Period(hour.StartUtc, until), inside,
                before is { } b ? RunTimeMath.StateOf(b) : MachineRunState.Unknown);
            var full = (hour.EndUtc - hour.StartUtc).TotalSeconds;
            await UpsertAsync(db.HourlyAggregates, id, AggregateMetric.RunSeconds, hour, new CounterResult(r.RunningSeconds, r.KnownSeconds / full), ct);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<MachineEvent>> GetMachineEventsAsync(int? machineId, DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.MachineEvents.AsNoTracking()
            .Where(e => (machineId == null || e.MachineId == machineId) && e.TimestampUtc >= fromUtc && e.TimestampUtc < toUtc)
            .OrderBy(e => e.TimestampUtc).ThenBy(e => e.Id).ToListAsync(ct);
    }

    public async Task<MachineEvent?> GetLastEventAsync(int machineId, DateTime? beforeUtc = null, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.MachineEvents.AsNoTracking()
            .Where(e => e.MachineId == machineId && (beforeUtc == null || e.TimestampUtc < beforeUtc))
            .OrderByDescending(e => e.TimestampUtc).ThenByDescending(e => e.Id).FirstOrDefaultAsync(ct);
    }

    public async Task AddMachineEventAsync(MachineEvent machineEvent, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        db.MachineEvents.Add(machineEvent);
        await db.SaveChangesAsync(ct);
    }

    private const int TimelineLimit = 1000;

    public async Task<IReadOnlyList<TimelineEntry>> GetTimelineAsync(DateTime fromUtc, DateTime toUtc, int? machineId = null, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        // İki tablo ayrı ayrı sınırlanır; birleştirilip yeniden sınırlandığında en yeni 1000 satır kalır.
        var machineRows = await db.MachineEvents.AsNoTracking()
            .Where(e => (machineId == null || e.MachineId == machineId) && e.TimestampUtc >= fromUtc && e.TimestampUtc < toUtc)
            .OrderByDescending(e => e.TimestampUtc).ThenByDescending(e => e.Id).Take(TimelineLimit)
            .Select(e => new { e.TimestampUtc, Machine = e.Machine!.Name, e.Type, e.IsSimulated })
            .ToListAsync(ct);
        var commRows = await db.CommunicationEvents.AsNoTracking()
            .Where(e => (machineId == null || e.Connection!.MachineId == machineId) && e.TimestampUtc >= fromUtc && e.TimestampUtc < toUtc)
            .OrderByDescending(e => e.TimestampUtc).ThenByDescending(e => e.Id).Take(TimelineLimit)
            .Select(e => new { e.TimestampUtc, Machine = e.Connection!.Machine != null ? e.Connection.Machine.Name : e.Connection.Name, e.Type })
            .ToListAsync(ct);

        static string MachineText(MachineEventType t) => t switch
        {
            MachineEventType.Started => "Başladı",
            MachineEventType.Stopped => "Durdu",
            _ => "Veri alınamadı",
        };
        static string CommText(CommunicationEventType t) => t switch
        {
            CommunicationEventType.Connected => "Bağlandı",
            CommunicationEventType.Disconnected => "Bağlantı kesildi",
            _ => "Okuma hatası",
        };

        var rows = machineRows.Select(e => new TimelineEntry(e.TimestampUtc, e.Machine, "Çalışma",
                MachineText(e.Type) + (e.IsSimulated ? " (simülasyon)" : "")))
            .Concat(commRows.Select(e => new TimelineEntry(e.TimestampUtc, e.Machine, "Haberleşme", CommText(e.Type))));
        return rows.OrderByDescending(r => r.TimeUtc).Take(TimelineLimit).ToList();
    }

    /// <summary>Saatin örnekleri ile saatten önceki son örneği (başlangıç noktası) getirir.</summary>
    private sealed class Row { public DateTime At { get; init; } public double? Value { get; init; } }

    private static async Task<List<CounterSample>> LoadAsync(IQueryable<Row> rows, Period hour, CancellationToken ct)
    {
        var list = await rows.Where(r => r.At >= hour.StartUtc).ToListAsync(ct);
        var prior = await rows.Where(r => r.At < hour.StartUtc).OrderByDescending(r => r.At).Take(1).ToListAsync(ct);
        return list.Concat(prior).Select(r => new CounterSample(r.At, r.Value)).ToList();
    }

    /// <summary>Satır varsa günceller, yoksa ekler. Hiç geçerli veri yoksa ve satır da yoksa satır oluşturmaz.</summary>
    private static async Task UpsertAsync<T>(DbSet<T> set, int machineId, AggregateMetric metric, Period period, CounterResult r, CancellationToken ct)
        where T : AggregateBase, new()
    {
        var row = await set.FirstOrDefaultAsync(a => a.MachineId == machineId && a.Metric == metric
            && a.Source == AggregateSource.PcComputed && a.PeriodStartUtc == period.StartUtc, ct);
        if (row is null)
        {
            if (r.Coverage <= 0) return;
            row = new T { MachineId = machineId, Metric = metric, Source = AggregateSource.PcComputed, PeriodStartUtc = period.StartUtc };
            set.Add(row);
        }
        row.PeriodEndUtc = period.EndUtc;
        row.Value = r.Value;
        row.CoveragePercent = Math.Round(r.Coverage * 100, 2);
        row.IsSimulated = false;
    }

    public async Task<IReadOnlyList<TagSample>> GetTagHistoryAsync(int tagId, DateTime sinceUtc, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.TagSamples.AsNoTracking()
            .Where(s => s.TagId == tagId && s.TimestampUtc >= sinceUtc && s.Quality == DataQuality.Good && s.Value != null)
            .OrderBy(s => s.TimestampUtc)
            .ToListAsync(ct);
    }

    public async Task RebuildDayAsync(Period day, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var hours = await db.HourlyAggregates.AsNoTracking()
            .Where(h => h.Source == AggregateSource.PcComputed && h.PeriodStartUtc >= day.StartUtc && h.PeriodStartUtc < day.EndUtc)
            .Select(h => new { h.MachineId, h.Metric, h.Value, h.CoveragePercent, h.PeriodStartUtc, h.PeriodEndUtc }).ToListAsync(ct);
        var dayMinutes = (day.EndUtc - day.StartUtc).TotalMinutes;

        foreach (var g in hours.GroupBy(h => (h.MachineId, h.Metric)))
        {
            var covered = g.Sum(h => h.CoveragePercent / 100 * (h.PeriodEndUtc - h.PeriodStartUtc).TotalMinutes);
            await UpsertAsync(db.DailyAggregates, g.Key.MachineId, g.Key.Metric, day,
                new CounterResult(g.Sum(h => h.Value), Math.Min(1, covered / dayMinutes)), ct);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AggregateRow>> GetAggregatesAsync(AggregateLevel level, AggregateMetric metric, DateTime fromUtc, DateTime toUtc,
        IReadOnlyCollection<int> machineIds, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return level == AggregateLevel.Hour
            ? await QueryAsync(db.HourlyAggregates, metric, fromUtc, toUtc, machineIds, ct)
            : await QueryAsync(db.DailyAggregates, metric, fromUtc, toUtc, machineIds, ct);
    }

    private static async Task<IReadOnlyList<AggregateRow>> QueryAsync<T>(DbSet<T> set, AggregateMetric metric, DateTime fromUtc, DateTime toUtc,
        IReadOnlyCollection<int> machineIds, CancellationToken ct) where T : AggregateBase
    {
        var rows = set.AsNoTracking().Where(a => a.Metric == metric && a.Source == AggregateSource.PcComputed
            && a.PeriodStartUtc >= fromUtc && a.PeriodStartUtc < toUtc);
        if (machineIds.Count > 0)
        {
            var ids = machineIds.ToList();
            rows = rows.Where(a => ids.Contains(a.MachineId));
        }
        return await rows.OrderBy(a => a.PeriodStartUtc)
            .Select(a => new AggregateRow(a.MachineId, a.PeriodStartUtc, a.PeriodEndUtc, a.Value, a.CoveragePercent)).ToListAsync(ct);
    }
}
