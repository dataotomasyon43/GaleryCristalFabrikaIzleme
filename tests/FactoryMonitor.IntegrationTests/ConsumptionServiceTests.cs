using FactoryMonitor.Application.History;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.IntegrationTests;

public sealed class ConsumptionServiceTests : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly FactoryCalendar Cal = FactoryCalendar.Istanbul;

    private sealed class FixedTime(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private readonly string _dir = Directory.CreateTempSubdirectory("fm-consumption").FullName;
    private MonitorDbContextFactory _factory = null!;
    private int _machine;

    public async ValueTask InitializeAsync()
    {
        _factory = new MonitorDbContextFactory(Path.Combine(_dir, "t.db"));
        await new DatabaseManager(_factory, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance), NullLogger<DatabaseManager>.Instance).InitializeAsync(Ct);
        await using var db = _factory.CreateDbContext();
        var machine = new Machine { Name = "Test", Code = "CONS-TEST" };
        db.Add(machine);
        await db.SaveChangesAsync(Ct);
        _machine = machine.Id;
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
        return ValueTask.CompletedTask;
    }

    /// <summary>Kasım 2026'ın her gününe (skip hariç) 10 + gün numarası kWh yazar.</summary>
    private async Task<double> SeedNovemberAsync(int? skip = null)
    {
        double sum = 0;
        await using var db = _factory.CreateDbContext();
        for (var d = 1; d <= 30; d++)
        {
            if (d == skip) continue;
            var p = Cal.LocalDay(new DateTime(2026, 11, d));
            db.DailyAggregates.Add(new DailyAggregate
            {
                MachineId = _machine, Metric = AggregateMetric.ElectricityKwh, Source = AggregateSource.PcComputed,
                PeriodStartUtc = p.StartUtc, PeriodEndUtc = p.EndUtc, Value = 10 + d, CoveragePercent = 100,
            });
            sum += 10 + d;
        }
        await db.SaveChangesAsync(Ct);
        return sum;
    }

    private ConsumptionService Service() => new(new HistoryStore(_factory), new FixedTime(new DateTime(2026, 12, 15, 9, 0, 0, DateTimeKind.Utc)));

    private ConsumptionQuery Query(int fromMonth, int toMonth, int toDay, ConsumptionStep step) =>
        new(Cal.LocalDay(new DateTime(2026, fromMonth, 1)).StartUtc, Cal.LocalDay(new DateTime(2026, toMonth, toDay)).EndUtc,
            step, AggregateMetric.ElectricityKwh, [_machine]);

    [Fact]
    public async Task Month_equals_sum_of_its_days()
    {
        var expected = await SeedNovemberAsync();
        var days = await Service().GetAsync(Query(11, 11, 30, ConsumptionStep.Day), Ct);
        var month = await Service().GetAsync(Query(11, 11, 30, ConsumptionStep.Month), Ct);

        Assert.Equal(30, days.Count);
        Assert.Equal(expected, days.Sum(r => r.Value));
        var row = Assert.Single(month);
        Assert.Equal(expected, row.Value);
        Assert.Equal(1.0, row.Coverage, 6);
    }

    [Fact]
    public async Task Weeks_and_year_sum_to_the_same_total()
    {
        var expected = await SeedNovemberAsync();
        var weeks = await Service().GetAsync(Query(11, 11, 30, ConsumptionStep.Week), Ct);
        var year = await Service().GetAsync(Query(11, 11, 30, ConsumptionStep.Year), Ct);

        Assert.Equal(expected, weeks.Sum(r => r.Value));
        Assert.Equal(expected, Assert.Single(year).Value);
    }

    [Fact]
    public async Task Missing_day_lowers_coverage()
    {
        var expected = await SeedNovemberAsync(skip: 10);
        var month = Assert.Single(await Service().GetAsync(Query(11, 11, 30, ConsumptionStep.Month), Ct));

        Assert.Equal(expected, month.Value);
        Assert.Equal(29.0 / 30, month.Coverage, 6);
    }

    [Fact]
    public async Task Future_days_are_not_listed()
    {
        // "Şimdi" 15 Aralık 12:00 yerel: Aralık için 1-15. günler listelenir, veri yoksa kapsam 0.
        var rows = await Service().GetAsync(Query(12, 12, 31, ConsumptionStep.Day), Ct);

        Assert.Equal(15, rows.Count);
        Assert.All(rows, r => Assert.Equal(0, r.Coverage));
    }
}
