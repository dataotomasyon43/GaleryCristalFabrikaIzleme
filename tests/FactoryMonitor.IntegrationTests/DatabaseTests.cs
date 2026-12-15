using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.IntegrationTests;

/// <summary>
/// Gerçek PostgreSQL ister. FACTORYMONITOR_TEST_PG = "sunucu;port;kullanıcı;parola" tanımlı değilse atlanır.
/// Her test kendi geçici veritabanını oluşturur ve siler.
/// </summary>
public sealed class DatabaseTests : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private MonitorDbContextFactory _factory = null!;
    private DatabaseManager _manager = null!;
    private DatabaseSettings? _settings;

    public ValueTask InitializeAsync()
    {
        var env = Environment.GetEnvironmentVariable("FACTORYMONITOR_TEST_PG");
        Assert.SkipWhen(string.IsNullOrEmpty(env), "FACTORYMONITOR_TEST_PG tanımlı değil.");
        var p = env!.Split(';');
        _settings = new(p[0], int.Parse(p[1]), "fm_test_" + Guid.NewGuid().ToString("N")[..12], p[2], p[3]);
        _factory = new MonitorDbContextFactory(new FixedSettings(_settings));
        _manager = new DatabaseManager(_factory, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance),
            NullLogger<DatabaseManager>.Instance);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_settings is null) return;
        await using var db = _factory.CreateDbContext();
        await db.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task Initialize_creates_schema_and_seeds_once()
    {
        Assert.True((await _manager.InitializeAsync(Ct)).Success);
        await using (var db = _factory.CreateDbContext())
        {
            Assert.Equal(7, await db.Machines.CountAsync(Ct));
            Assert.Equal(181, await db.PlcTags.CountAsync(Ct));
            await db.Machines.Where(m => m.Code == "KIRICI").ExecuteUpdateAsync(s => s.SetProperty(m => m.Name, "Kırıcı A"), Ct);
        }

        // İkinci açılış kullanıcının değişikliğini ezmemeli.
        Assert.True((await _manager.InitializeAsync(Ct)).Success);
        await using var after = _factory.CreateDbContext();
        Assert.Equal(7, await after.Machines.CountAsync(Ct));
        Assert.True(await after.Machines.AnyAsync(m => m.Name == "Kırıcı A", Ct));
    }

    [Fact]
    public async Task App_and_service_can_initialize_at_the_same_time()
    {
        var results = await Task.WhenAll(_manager.InitializeAsync(Ct), _manager.InitializeAsync(Ct));
        // Veritabanını aynı anda OLUŞTURMA yarışında biri kaybedebilir; yeniden deneme her zaman başarılı olmalı.
        Assert.Contains(results, r => r.Success);
        Assert.True((await _manager.InitializeAsync(Ct)).Success);
        await using var db = _factory.CreateDbContext();
        Assert.Equal(7, await db.Machines.CountAsync(Ct));
    }

    [Fact]
    public async Task Passive_machine_leaves_navigation_but_keeps_history()
    {
        await _manager.InitializeAsync(Ct);
        await using var db = _factory.CreateDbContext();
        var m = await db.Machines.FirstAsync(x => x.Code == "LOESCHE", Ct);
        db.EnergySamples.Add(new EnergySample { MachineId = m.Id, TimestampUtc = DateTime.UtcNow, TotalKwh = 1, Quality = DataQuality.Good });
        m.IsActive = false;
        await db.SaveChangesAsync(Ct);

        Assert.DoesNotContain(await new MonitorStore(_factory).GetActiveMachinesAsync(Ct), x => x.Code == "LOESCHE");
        Assert.Equal(1, await db.EnergySamples.CountAsync(Ct));

        // Geçmişi olan makinenin silinmesini veritabanı da engeller.
        await Assert.ThrowsAnyAsync<Exception>(() => db.Machines.Where(x => x.Id == m.Id).ExecuteDeleteAsync(Ct));
    }

    [Fact]
    public async Task Connection_without_ip_cannot_be_enabled_in_database()
    {
        await _manager.InitializeAsync(Ct);
        await using var db = _factory.CreateDbContext();
        await Assert.ThrowsAnyAsync<Exception>(() =>
            db.PlcConnections.ExecuteUpdateAsync(s => s.SetProperty(c => c.IsEnabled, true), Ct));
    }

    [Fact]
    public async Task Live_values_and_heartbeat_round_trip()
    {
        await _manager.InitializeAsync(Ct);
        var store = new MonitorStore(_factory);
        Assert.Equal(181, (await store.GetLiveValuesAsync(Ct)).Count);
        Assert.Equal(181, (await store.GetTagsAsync(Ct)).Count);
        Assert.Null(await store.GetCollectorHeartbeatAsync(Ct));

        await using (var db = _factory.CreateDbContext())
        {
            var tag = await db.PlcTags.FirstAsync(t => t.Address == "D21300", Ct);
            db.LiveValues.Add(new LiveValue { TagId = tag.Id, Value = 42.5, Quality = DataQuality.Good, ReadAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync(Ct);
        }
        var live = Assert.Single(await store.GetLiveValuesAsync(Ct), v => v.Live is not null);
        Assert.Equal(EnergyMetric.Today, live.Energy);
        Assert.Equal(42.5, live.Live!.Value);

        for (var i = 0; i < 2; i++)
            await store.BeatAsync(new CollectorStatus
            {
                ServiceName = MonitorStore.CollectorName, HostName = "t", Version = "1",
                StartedAtUtc = DateTime.UtcNow, HeartbeatAtUtc = DateTime.UtcNow,
            }, Ct);
        Assert.NotNull(await store.GetCollectorHeartbeatAsync(Ct));
    }

    [Fact]
    public async Task Collector_writes_disconnect_and_simulation_cleanup()
    {
        await _manager.InitializeAsync(Ct);
        var store = new CollectorStore(_factory);
        var config = await store.GetConfigurationAsync(Ct);
        Assert.False(config.SimulationEnabled);
        Assert.Equal(181, config.Bindings.Count);
        Assert.Equal(config.Signature, (await store.GetConfigurationAsync(Ct)).Signature);

        var (a, b) = (config.Bindings[0].Tag.Id, config.Bindings[1].Tag.Id);
        var t = new DateTime(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);
        await store.WriteLiveAsync([
            new LiveValue { TagId = a, Value = 7, Quality = DataQuality.Good, ReadAtUtc = t },
            new LiveValue { TagId = b, Value = 8, Quality = DataQuality.Good, ReadAtUtc = t, IsSimulated = true },
            new LiveValue { TagId = 999999, Value = 1, Quality = DataQuality.Good, ReadAtUtc = t }], Ct);
        await store.WriteLiveAsync([new LiveValue { TagId = a, Quality = DataQuality.Bad }], Ct);
        await using (var db = _factory.CreateDbContext())
        {
            var row = await db.LiveValues.SingleAsync(v => v.TagId == a, Ct);
            Assert.Equal((DataQuality.Bad, t), (row.Quality, row.ReadAtUtc!.Value));
            Assert.Equal(2, await db.LiveValues.CountAsync(Ct));
        }

        await store.ClearSimulatedAsync(Ct);
        var connection = (await store.GetEnergyConnectionAsync(Ct))!;
        await store.MarkDisconnectedAsync(connection.Id, Ct);
        await store.AddEventAsync(connection.Id, CommunicationEventType.Disconnected, "test", Ct);
        await using (var db = _factory.CreateDbContext())
        {
            Assert.Equal(181, await db.LiveValues.CountAsync(v => v.Quality == DataQuality.Disconnected, Ct));
            Assert.Equal(t, (await db.LiveValues.SingleAsync(v => v.TagId == a, Ct)).ReadAtUtc);
        }

        connection.IpAddress = "10.0.0.5";
        connection.IsEnabled = true;
        await store.SaveConnectionAsync(connection, Ct);
        await store.SetSimulationAsync(true, Ct);
        var changed = await store.GetConfigurationAsync(Ct);
        Assert.True(changed.SimulationEnabled);
        Assert.NotEqual(config.Signature, changed.Signature);
        Assert.Equal("10.0.0.5", changed.Connections[0].IpAddress);
    }

    [Fact]
    public async Task Raw_read_goes_through_the_service()
    {
        await _manager.InitializeAsync(Ct);
        var store = new CollectorStore(_factory);
        var request = new RawReadRequest("10.0.0.5", 502, 1, PlcFamily.DeltaAs, 500, "D21000");
        var answer = store.ReadRawAsync(request, TimeSpan.FromSeconds(10), Ct);
        IReadOnlyList<(long Id, RawReadRequest Request)> pending = [];
        while (pending.Count == 0) pending = await store.GetPendingReadsAsync(Ct);
        Assert.Equal(request, pending[0].Request);
        await store.CompleteReadAsync(pending[0].Id, new RawReadResult(true, null, false, [1, 2]), Ct);
        Assert.Equal([1, 2], (await answer)!.Registers.Select(x => (int)x));
        Assert.Empty(await store.GetPendingReadsAsync(Ct));
        Assert.Null(await store.ReadRawAsync(request, TimeSpan.FromMilliseconds(400), Ct));
    }

    [Fact]
    public async Task Branding_round_trips_and_is_cached()
    {
        await _manager.InitializeAsync(Ct);
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "branding.json");
        BrandingStore Store() => new(_factory, path, NullLogger<BrandingStore>.Instance);
        Assert.Equal(Branding.Default, Store().LoadCached());
        Assert.Equal(Branding.Default, await Store().LoadAsync(Ct));

        await Store().SaveAsync(new Branding("Fabrika İzleme", "Data Otomasyon", [1, 2, 3], null), Ct);
        foreach (var b in new[] { await Store().LoadAsync(Ct), Store().LoadCached() })
        {
            Assert.Equal(("Fabrika İzleme", "Data Otomasyon"), (b.ProgramName, b.CompanyText));
            Assert.Equal([1, 2, 3], b.CustomerLogo!);
            Assert.Null(b.CompanyLogo);
        }
        await Store().SaveAsync(Branding.Default, Ct);
        Assert.Null((await Store().LoadAsync(Ct)).CustomerLogo);
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }

    [Fact]
    public async Task Only_one_service_collects_at_a_time()
    {
        await _manager.InitializeAsync(Ct);
        var settings = new FixedSettings(_settings!);
        await using var first = new CollectorLease(settings);
        await using var second = new CollectorLease(settings);
        Assert.True(await first.HoldAsync(Ct));
        Assert.True(await first.HoldAsync(Ct));
        Assert.False(await second.HoldAsync(Ct));
        await first.DisposeAsync();
        for (var i = 0; i < 20 && !await second.HoldAsync(Ct); i++) await Task.Delay(100, Ct);
        Assert.True(await second.HoldAsync(Ct));
    }

    [Fact]
    public async Task Wrong_password_is_reported_without_throwing()
    {
        var r = await _manager.TestAsync(_settings! with { Password = "yanlis" }, Ct);
        Assert.False(r.Success);
        Assert.Contains("parola", r.Message);
    }

    private sealed class FixedSettings(DatabaseSettings s) : IDatabaseSettingsStore
    {
        public DatabaseSettings Load() => s;
        public void Save(DatabaseSettings settings) => throw new NotSupportedException();
    }
}
