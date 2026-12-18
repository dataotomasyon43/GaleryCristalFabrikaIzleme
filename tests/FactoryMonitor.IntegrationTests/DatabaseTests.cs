using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Configuration;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using FactoryMonitor.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.IntegrationTests;

/// <summary>Her test geçici klasörde gerçek bir SQLite dosyası kullanır.</summary>
public sealed class DatabaseTests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _dir = Directory.CreateTempSubdirectory("fm-db").FullName;
    private readonly MonitorDbContextFactory _factory;
    private readonly DatabaseManager _manager;

    public DatabaseTests()
    {
        _factory = new MonitorDbContextFactory(Path.Combine(_dir, "test.db"));
        _manager = Manager(_factory);
    }

    private static DatabaseManager Manager(MonitorDbContextFactory f) =>
        new(f, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance), NullLogger<DatabaseManager>.Instance);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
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
        Assert.All(results, r => Assert.True(r.Success));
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
            db.PlcConnections.ExecuteUpdateAsync(s => s.SetProperty(c => c.IsEnabled, true).SetProperty(c => c.IpAddress, (string?)null), Ct));
    }

    [Fact]
    public async Task Live_values_and_heartbeat_round_trip()
    {
        await _manager.InitializeAsync(Ct);
        var store = new MonitorStore(_factory);
        Assert.Equal(181, (await store.GetLiveValuesAsync(Ct)).Count);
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
        var connection = (await new ConfigurationStore(_factory).GetConnectionsAsync(Ct)).Single(c => c.Role == ConnectionRole.Energy);
        await store.MarkDisconnectedAsync(connection.Id, Ct);
        await store.AddEventAsync(connection.Id, CommunicationEventType.Disconnected, "test", Ct);
        await using (var db = _factory.CreateDbContext())
        {
            Assert.Equal(181, await db.LiveValues.CountAsync(v => v.Quality == DataQuality.Disconnected, Ct));
            Assert.Equal(t, (await db.LiveValues.SingleAsync(v => v.TagId == a, Ct)).ReadAtUtc);
        }

        connection.IpAddress = "10.0.0.5";
        connection.IsEnabled = true;
        await new ConfigurationStore(_factory).SaveAsync(connection, Ct);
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
    public async Task Interrupted_migration_does_not_block_the_next_start()
    {
        await _manager.InitializeAsync(Ct);
        await using (var db = _factory.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("""
                create table if not exists "__EFMigrationsLock" ("Id" integer primary key, "Timestamp" text not null);
                insert into "__EFMigrationsLock" values (1, '2026-01-01');
                """, Ct);
        Assert.True((await _manager.InitializeAsync(Ct).WaitAsync(TimeSpan.FromSeconds(10), Ct)).Success);
    }

    [Fact]
    public async Task Damaged_file_is_reported_without_throwing()
    {
        await File.WriteAllBytesAsync(_factory.FilePath, [.. Enumerable.Repeat((byte)7, 8192)], Ct);
        var r = await _manager.InitializeAsync(Ct);
        Assert.False(r.Success);
        Assert.Contains("bozuk", r.Message);
    }

    [Fact]
    public async Task Backup_taken_while_collecting_is_complete()
    {
        await _manager.InitializeAsync(Ct);
        var store = new CollectorStore(_factory);
        var tags = (await store.GetConfigurationAsync(Ct)).Bindings.Select(b => b.Tag.Id).ToList();
        var writing = true;
        var writer = Task.Run(async () =>
        {
            for (var i = 0; writing; i++)
                await store.WriteLiveAsync([.. tags.Select(t => new LiveValue { TagId = t, Value = i, Quality = DataQuality.Good, ReadAtUtc = DateTime.UtcNow })], Ct);
        }, Ct);
        await Task.Delay(300, Ct);
        var copy = Path.Combine(_dir, "yedek.db");
        await _manager.BackupAsync(copy, Ct);
        writing = false;
        await writer;

        await using var db = new MonitorDbContextFactory(copy).CreateDbContext();
        Assert.Equal(181, await db.LiveValues.CountAsync(Ct));
        Assert.Single(await db.LiveValues.Select(v => v.Value).Distinct().ToListAsync(Ct)); // yarım yazım yok
        Assert.Equal(["test.db", "yedek.db"], Directory.GetFiles(_dir, "*.db").Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task Reading_works_while_the_collector_writes()
    {
        await _manager.InitializeAsync(Ct);
        var (writer, reader) = (new CollectorStore(_factory), new MonitorStore(_factory));
        var ids = (await writer.GetConfigurationAsync(Ct)).Bindings.Select(b => b.Tag.Id).ToList();
        await Task.WhenAll(
            Task.Run(async () => { for (var i = 0; i < 40; i++) await writer.WriteLiveAsync([.. ids.Select(t => new LiveValue { TagId = t, Value = i, Quality = DataQuality.Good, ReadAtUtc = DateTime.UtcNow })], Ct); }, Ct),
            Task.Run(async () => { for (var i = 0; i < 40; i++) Assert.Equal(181, (await reader.GetLiveValuesAsync(Ct)).Count); }, Ct));
    }

    [Fact]
    public async Task Settings_password_can_be_changed_and_service_password_always_works()
    {
        await _manager.InitializeAsync(Ct);
        var p = new SettingsPassword(_factory, PasswordHash.Create("servis"));
        Assert.True(await p.VerifyAsync("1234", Ct));
        Assert.True(await p.VerifyAsync("servis", Ct));
        Assert.False(await p.VerifyAsync("0000", Ct));
        Assert.False(await p.VerifyAsync("", Ct));

        await p.ChangeAsync("yeni şifre", Ct);
        Assert.True(await p.VerifyAsync("yeni şifre", Ct));
        Assert.True(await p.VerifyAsync("servis", Ct));
        Assert.False(await p.VerifyAsync("1234", Ct));
        await using var db = _factory.CreateDbContext();
        Assert.DoesNotContain("yeni", (await db.SystemSettings.SingleAsync(s => s.Key == "security.settingsPassword", Ct)).Value);
    }

    [Fact]
    public async Task Legacy_settings_password_becomes_the_yonetici_user()
    {
        await _manager.InitializeAsync(Ct);
        var users = new UserStore(_factory, PasswordHash.Create("servis"));
        // Eski şifre yok: kullanıcı oluşmaz, ayarlar açık kalır.
        Assert.False(await users.HasUsersAsync(Ct));

        await new SettingsPassword(_factory).ChangeAsync("eski sifre", Ct);
        Assert.True(await users.HasUsersAsync(Ct));
        var list = await users.ListAsync(Ct);
        var u = Assert.Single(list);
        Assert.Equal("yonetici", u.UserName);
        Assert.Equal(UserRoles.Admin, u.Role);
        Assert.NotNull(await users.AuthenticateAsync("Yonetici", "eski sifre", Ct));
        Assert.Null(await users.AuthenticateAsync("yonetici", "yanlis", Ct));
        Assert.Null(await users.AuthenticateAsync("baska", "eski sifre", Ct));
        Assert.Equal(UserRoles.Admin, (await users.AuthenticateAsync("servis", "servis", Ct))?.Role);

        // İkinci çağrı yinelenen kullanıcı oluşturmaz.
        Assert.Single(await users.ListAsync(Ct));
    }

    [Fact]
    public async Task Last_active_admin_cannot_be_deactivated_or_demoted()
    {
        await _manager.InitializeAsync(Ct);
        var users = new UserStore(_factory);
        Assert.Null(await users.AddAsync("admin1", UserRoles.Admin, "parola1", Ct));
        Assert.Null(await users.AddAsync("op1", UserRoles.Operator, "parola2", Ct));
        Assert.NotNull(await users.AddAsync("ADMIN1", UserRoles.Operator, "parola3", Ct));
        var admin = (await users.ListAsync(Ct)).Single(x => x.UserName == "admin1");

        Assert.NotNull(await users.SetActiveAsync(admin.Id, false, Ct));
        Assert.NotNull(await users.SetRoleAsync(admin.Id, UserRoles.Operator, Ct));

        Assert.Null(await users.AddAsync("admin2", UserRoles.Admin, "parola4", Ct));
        Assert.Null(await users.SetActiveAsync(admin.Id, false, Ct));
        Assert.Null(await users.AuthenticateAsync("admin1", "parola1", Ct));
        var admin2 = (await users.ListAsync(Ct)).Single(x => x.UserName == "admin2");
        Assert.NotNull(await users.SetActiveAsync(admin2.Id, false, Ct));
        Assert.NotNull(await users.SetRoleAsync(admin2.Id, UserRoles.Operator, Ct));

        Assert.Null(await users.ChangePasswordAsync(admin2.Id, "yeniparola", Ct));
        Assert.NotNull(await users.AuthenticateAsync("admin2", "yeniparola", Ct));
        Assert.NotNull(await users.ChangePasswordAsync(admin2.Id, "ab", Ct));
    }

    [Theory]
    [InlineData(UserRoles.Admin, true)]
    [InlineData(null, true)]
    [InlineData(UserRoles.Operator, false)]
    public void Branding_and_users_pages_are_admin_only(string? role, bool allowed)
    {
        Assert.Equal(allowed, SettingsAccess.CanOpenBranding(role));
        Assert.Equal(allowed, SettingsAccess.CanOpenUsers(role));
    }

    [Fact]
    public async Task Only_service_password_works_when_database_is_unreadable()
    {
        await File.WriteAllBytesAsync(_factory.FilePath, [.. Enumerable.Repeat((byte)7, 8192)], Ct);
        var p = new SettingsPassword(_factory, PasswordHash.Create("servis"));
        Assert.True(await p.VerifyAsync("servis", Ct));
        Assert.False(await p.VerifyAsync("1234", Ct));
    }

    [Fact]
    public void Lock_allows_a_single_holder()
    {
        var path = Path.Combine(_dir, "x.lock");
        var first = FileLock.TryAcquire(path);
        Assert.NotNull(first);
        Assert.Null(FileLock.TryAcquire(path));
        first.Dispose();
        using var second = FileLock.TryAcquire(path);
        Assert.NotNull(second);
    }

    [Theory]
    [InlineData("service", InstallMode.Service)]
    [InlineData("User\r\n", InstallMode.User)]
    [InlineData("portable", InstallMode.Portable)]
    [InlineData("baska", InstallMode.Development)]
    public void Install_mode_is_read_from_the_marker(string text, InstallMode expected)
    {
        File.WriteAllText(Path.Combine(_dir, Installation.ModeFile), text);
        Assert.Equal(expected, Installation.ReadMode(_dir));
        if (expected == InstallMode.Portable) Assert.StartsWith(_dir, Installation.GetDataDirectory(expected, _dir));
    }
}
