using FactoryMonitor.Core.Enums;
using FactoryMonitor.Infrastructure.Configuration;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.IntegrationTests;

public sealed class BackupServiceTests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _dir = Directory.CreateTempSubdirectory("fm-backup").FullName;
    private readonly MonitorDbContextFactory _factory;
    private readonly BackupService _backup;

    public BackupServiceTests()
    {
        _factory = new MonitorDbContextFactory(Path.Combine(_dir, "factory-monitor.db"));
        _backup = new BackupService(_factory, _factory, NullLogger<BackupService>.Instance);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
    }

    private Task InitAsync() =>
        new DatabaseManager(_factory, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance), NullLogger<DatabaseManager>.Instance).InitializeAsync(Ct);

    [Fact]
    public async Task Backup_opens_and_has_the_machines()
    {
        await InitAsync();
        var r = await _backup.RunAsync(Ct);
        Assert.Equal(BackupOutcome.Succeeded, r.Outcome);
        Assert.True(r.SizeBytes > 0);
        Assert.StartsWith(_backup.BackupFolder, r.FilePath);

        await using var db = new MonitorDbContextFactory(r.FilePath!).CreateDbContext();
        Assert.Equal(7, await db.Machines.CountAsync(Ct));
        Assert.Empty(Directory.GetFiles(_backup.BackupFolder, "*.tmp"));
        Assert.Equal(r.Id, (await _backup.GetRecentAsync(5, Ct)).Single().Id);
        Assert.NotNull(await _backup.LastSucceededAsync(Ct));
    }

    [Fact]
    public async Task Failed_backup_keeps_old_files()
    {
        await InitAsync();
        // Kaynak veritabanı bozuk: VACUUM başarısız olur. Sonuç ayrı bir veritabanına yazılır.
        var statusDb = new MonitorDbContextFactory(Path.Combine(_dir, "status.db"));
        await new DatabaseManager(statusDb, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance), NullLogger<DatabaseManager>.Instance).InitializeAsync(Ct);
        var service = new BackupService(_factory, statusDb, NullLogger<BackupService>.Instance);

        Directory.CreateDirectory(service.BackupFolder);
        var old = Enumerable.Range(0, 3).Select(i => Path.Combine(service.BackupFolder, $"factory-monitor-2020010{i}-0300.db")).ToList();
        foreach (var f in old) await File.WriteAllTextAsync(f, "x", Ct);

        SqliteConnection.ClearAllPools();
        await File.WriteAllBytesAsync(_factory.FilePath, [.. Enumerable.Repeat((byte)7, 8192)], Ct);
        var r = await service.RunAsync(Ct);
        Assert.Equal(BackupOutcome.Failed, r.Outcome);
        Assert.All(old, f => Assert.True(File.Exists(f)));
        Assert.Empty(Directory.GetFiles(service.BackupFolder, "*.tmp"));
        Assert.Equal(BackupOutcome.Failed, (await service.GetRecentAsync(1, Ct)).Single().Outcome);
    }

    [Fact]
    public async Task Only_newest_14_are_kept()
    {
        await InitAsync();
        Directory.CreateDirectory(_backup.BackupFolder);
        for (var i = 1; i <= 16; i++)
            await File.WriteAllTextAsync(Path.Combine(_backup.BackupFolder, $"factory-monitor-202001{i:00}-0300.db"), "x", Ct);

        var r = await _backup.RunAsync(Ct);
        Assert.Equal(BackupOutcome.Succeeded, r.Outcome);
        var files = Directory.GetFiles(_backup.BackupFolder, "factory-monitor-*.db").Select(Path.GetFileName).Order().ToList();
        Assert.Equal(14, files.Count);
        Assert.Contains(Path.GetFileName(r.FilePath), files);
        Assert.DoesNotContain("factory-monitor-20200101-0300.db", files);
    }
}
