using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.IntegrationTests;

public sealed class HistoryStoreTests : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateTime Minute = new(2026, 6, 1, 10, 30, 0, DateTimeKind.Utc);

    private readonly string _dir = Directory.CreateTempSubdirectory("fm-history").FullName;
    private MonitorDbContextFactory _factory = null!;
    private HistoryStore _store = null!;
    private int _machine, _totalTag, _powerTag, _gasTag;

    public async ValueTask InitializeAsync()
    {
        _factory = new MonitorDbContextFactory(Path.Combine(_dir, "t.db"));
        await new DatabaseManager(_factory, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance), NullLogger<DatabaseManager>.Instance).InitializeAsync(Ct);
        _store = new HistoryStore(_factory);

        await using var db = _factory.CreateDbContext();
        var machine = new Machine { Name = "Test", Code = "HIST-TEST" };
        var conn = new PlcConnection { Name = "Test PLC", Role = ConnectionRole.Machine, Machine = machine };
        PlcTag Tag(string name) => new() { Name = name, Address = "D0", DataType = TagDataType.Float32, Connection = conn };
        var (total, power, gas) = (Tag("kwh"), Tag("kw"), Tag("m3"));
        db.AddRange(machine, conn, total, power, gas);
        db.AddRange(
            new EnergyTagMapping { Machine = machine, Metric = EnergyMetric.Total, Tag = total },
            new EnergyTagMapping { Machine = machine, Metric = EnergyMetric.ActivePower, Tag = power },
            new GasTagMapping { Machine = machine, Metric = GasMetric.Total, Tag = gas });
        await db.SaveChangesAsync(Ct);
        (_machine, _totalTag, _powerTag, _gasTag) = (machine.Id, total.Id, power.Id, gas.Id);
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
        return ValueTask.CompletedTask;
    }

    private async Task SetLiveAsync(int tagId, double value, DateTime readAt, DataQuality quality = DataQuality.Good, bool simulated = false)
    {
        await using var db = _factory.CreateDbContext();
        await db.LiveValues.Where(l => l.TagId == tagId).ExecuteDeleteAsync(Ct);
        db.LiveValues.Add(new LiveValue { TagId = tagId, Value = value, Quality = quality, ReadAtUtc = readAt, IsSimulated = simulated });
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Good_value_is_stored()
    {
        await SetLiveAsync(_totalTag, 1234.5, Minute.AddSeconds(-3), simulated: true);
        await SetLiveAsync(_powerTag, 42, Minute.AddSeconds(-3));
        await SetLiveAsync(_gasTag, 77, Minute.AddSeconds(-3));

        await _store.WriteSamplesAsync(Minute, Ct);

        await using var db = _factory.CreateDbContext();
        var energy = await db.EnergySamples.SingleAsync(s => s.MachineId == _machine, Ct);
        Assert.Equal(1234.5, energy.TotalKwh);
        Assert.Equal(42, energy.PowerKw);
        Assert.Equal(DataQuality.Good, energy.Quality);
        Assert.True(energy.IsSimulated);
        var gas = await db.GasSamples.SingleAsync(s => s.MachineId == _machine, Ct);
        Assert.Equal(77, gas.TotalM3);
        Assert.Equal(DataQuality.Good, gas.Quality);
        var tag = await db.TagSamples.SingleAsync(s => s.TagId == _gasTag, Ct);
        Assert.Equal(77, tag.Value);
    }

    [Fact]
    public async Task Stale_value_is_stored_as_null()
    {
        await SetLiveAsync(_totalTag, 1234.5, Minute.AddSeconds(-60));
        await SetLiveAsync(_powerTag, 42, Minute.AddSeconds(-1), DataQuality.Bad);
        await SetLiveAsync(_gasTag, 77, Minute.AddSeconds(-60));

        await _store.WriteSamplesAsync(Minute, Ct);

        await using var db = _factory.CreateDbContext();
        var energy = await db.EnergySamples.SingleAsync(s => s.MachineId == _machine, Ct);
        Assert.Null(energy.TotalKwh);
        Assert.Null(energy.PowerKw);
        Assert.Equal(DataQuality.Bad, energy.Quality);
        var gas = await db.GasSamples.SingleAsync(s => s.MachineId == _machine, Ct);
        Assert.Null(gas.TotalM3);
        Assert.Equal(DataQuality.Stale, gas.Quality);
        var tag = await db.TagSamples.SingleAsync(s => s.TagId == _totalTag, Ct);
        Assert.Null(tag.Value);
        Assert.Equal(DataQuality.Stale, tag.Quality);
    }

    [Fact]
    public async Task Second_call_for_same_minute_does_not_fail_or_duplicate()
    {
        await SetLiveAsync(_totalTag, 1, Minute.AddSeconds(-1));
        await _store.WriteSamplesAsync(Minute, Ct);
        await SetLiveAsync(_totalTag, 2, Minute.AddSeconds(-1));
        await _store.WriteSamplesAsync(Minute, Ct);

        await using var db = _factory.CreateDbContext();
        Assert.Equal(1, await db.EnergySamples.CountAsync(s => s.MachineId == _machine, Ct));
        Assert.Equal(1, await db.TagSamples.CountAsync(s => s.TagId == _totalTag, Ct));
    }

    [Fact]
    public async Task Rebuild_hour_and_day_is_idempotent_and_ignores_simulated()
    {
        var hour = new Period(Minute.Date.AddHours(10), Minute.Date.AddHours(11));
        await using (var db = _factory.CreateDbContext())
        {
            // 09:59 başlangıç noktası, saat içinde 100 -> 160 kWh; 10:30'daki simüle örnek aykırı değer ve özete girmemeli.
            for (var m = -1; m < 60; m++)
                db.EnergySamples.Add(new EnergySample { MachineId = _machine, TimestampUtc = hour.StartUtc.AddMinutes(m), TotalKwh = m == 30 ? 99999 : 101 + m, Quality = DataQuality.Good, IsSimulated = m == 30 });
            for (var m = -1; m < 60; m++)
                db.GasSamples.Add(new GasSample { MachineId = _machine, TimestampUtc = hour.StartUtc.AddMinutes(m), TotalM3 = 10 + 2 * (m + 1), Quality = DataQuality.Good });
            await db.SaveChangesAsync(Ct);
        }

        for (var i = 0; i < 2; i++)
        {
            await _store.RebuildHourAsync(hour, Ct);
            await _store.RebuildDayAsync(FactoryCalendar.Istanbul.Day(hour.StartUtc), Ct);
        }

        await using var check = _factory.CreateDbContext();
        var rows = await check.HourlyAggregates.Where(a => a.MachineId == _machine).ToListAsync(Ct);
        Assert.Equal(2, rows.Count);
        var kwh = rows.Single(r => r.Metric == AggregateMetric.ElectricityKwh);
        Assert.Equal(AggregateSource.PcComputed, kwh.Source);
        Assert.Equal(60, kwh.Value, 6);
        Assert.False(kwh.IsSimulated);
        Assert.Equal(120, rows.Single(r => r.Metric == AggregateMetric.GasM3).Value, 6);
        var days = await check.DailyAggregates.Where(a => a.MachineId == _machine).ToListAsync(Ct);
        Assert.Equal(2, days.Count);
        Assert.Equal(60, days.Single(d => d.Metric == AggregateMetric.ElectricityKwh).Value, 6);
    }

    [Fact]
    public async Task Rebuild_uses_mapped_production_counter_and_skips_simulated_and_unmapped()
    {
        var hour = new Period(Minute.Date.AddHours(10), Minute.Date.AddHours(11));
        int counter, unmappedTag;
        await using (var db = _factory.CreateDbContext())
        {
            var conn = await db.PlcConnections.SingleAsync(c => c.MachineId == _machine, Ct);
            var (c1, c2) = (new PlcTag { Name = "ton", Address = "D10", DataType = TagDataType.Float32, Connection = conn }, new PlcTag { Name = "other", Address = "D11", DataType = TagDataType.Float32, Connection = conn });
            db.AddRange(c1, c2, new MachineTagMapping { MachineId = _machine, Role = MachineTagRole.ProductionCounter, Tag = c1 });
            await db.SaveChangesAsync(Ct);
            (counter, unmappedTag) = (c1.Id, c2.Id);

            // 09:59 başlangıç noktası; sayaç dakikada 0,1 ton artar (60 dk = 6 ton). 10:30'daki simüle örnek aykırı değer ve özete girmemeli.
            for (var m = -1; m < 60; m++)
            {
                db.TagSamples.Add(new TagSample { TagId = counter, TimestampUtc = hour.StartUtc.AddMinutes(m), Value = m == 30 ? 99999 : 50 + 0.1 * (m + 1), Quality = DataQuality.Good, IsSimulated = m == 30 });
                db.TagSamples.Add(new TagSample { TagId = unmappedTag, TimestampUtc = hour.StartUtc.AddMinutes(m), Value = 1000 + m, Quality = DataQuality.Good });
            }
            await db.SaveChangesAsync(Ct);
        }

        for (var i = 0; i < 2; i++)
        {
            await _store.RebuildHourAsync(hour, Ct);
            await _store.RebuildDayAsync(FactoryCalendar.Istanbul.Day(hour.StartUtc), Ct);
        }

        await using var check = _factory.CreateDbContext();
        var rows = await check.HourlyAggregates.Where(a => a.MachineId == _machine && a.Metric == AggregateMetric.ProductionTon).ToListAsync(Ct);
        var row = Assert.Single(rows);
        Assert.Equal(AggregateSource.PcComputed, row.Source);
        Assert.Equal(6, row.Value, 6);
        Assert.False(row.IsSimulated);
        var day = await check.DailyAggregates.SingleAsync(a => a.MachineId == _machine && a.Metric == AggregateMetric.ProductionTon, Ct);
        Assert.Equal(6, day.Value, 6);
    }

    [Fact]
    public async Task Rebuild_without_production_mapping_makes_no_production_row()
    {
        var hour = new Period(Minute.Date.AddHours(10), Minute.Date.AddHours(11));
        await _store.RebuildHourAsync(hour, Ct);

        await using var check = _factory.CreateDbContext();
        Assert.False(await check.HourlyAggregates.AnyAsync(a => a.Metric == AggregateMetric.ProductionTon, Ct));
    }

    [Fact]
    public async Task Old_rows_are_deleted()
    {
        var cutoff = Minute;
        await using (var db = _factory.CreateDbContext())
        {
            db.TagSamples.AddRange(
                new TagSample { TagId = _totalTag, TimestampUtc = cutoff.AddMinutes(-1), Value = 1, Quality = DataQuality.Good },
                new TagSample { TagId = _totalTag, TimestampUtc = cutoff.AddMinutes(1), Value = 1, Quality = DataQuality.Good });
            db.EnergySamples.AddRange(
                new EnergySample { MachineId = _machine, TimestampUtc = cutoff.AddMinutes(-1), Quality = DataQuality.Good },
                new EnergySample { MachineId = _machine, TimestampUtc = cutoff.AddMinutes(1), Quality = DataQuality.Good });
            db.GasSamples.AddRange(
                new GasSample { MachineId = _machine, TimestampUtc = cutoff.AddMinutes(-1), Quality = DataQuality.Good },
                new GasSample { MachineId = _machine, TimestampUtc = cutoff.AddMinutes(1), Quality = DataQuality.Good });
            await db.SaveChangesAsync(Ct);
        }

        await _store.DeleteOldAsync(cutoff, cutoff, Ct);

        await using var check = _factory.CreateDbContext();
        Assert.Equal(cutoff.AddMinutes(1), (await check.TagSamples.SingleAsync(Ct)).TimestampUtc);
        Assert.Equal(cutoff.AddMinutes(1), (await check.EnergySamples.SingleAsync(Ct)).TimestampUtc);
        Assert.Equal(cutoff.AddMinutes(1), (await check.GasSamples.SingleAsync(Ct)).TimestampUtc);
    }
}
