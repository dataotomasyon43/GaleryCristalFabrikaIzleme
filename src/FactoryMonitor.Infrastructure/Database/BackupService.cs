using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.Infrastructure.Database;

/// <summary>
/// VACUUM INTO ile tutarlı kopya alır, bütünlüğünü denetler, yalnızca başarılı yedekten sonra eski yedekleri siler.
/// Veri toplama sürerken çalışır.
/// </summary>
public sealed class BackupService(MonitorDbContextFactory source, IDbContextFactory<MonitorDbContext> factory, ILogger<BackupService> logger) : IBackupService
{
    public const int KeepCount = 14;
    private const string Prefix = "factory-monitor-";
    private const string Suffix = ".db";

    public string BackupFolder => Path.Combine(Path.GetDirectoryName(source.FilePath)!, "backup");

    public async Task<BackupHistory> RunAsync(CancellationToken ct = default)
    {
        var history = new BackupHistory { StartedAtUtc = DateTime.UtcNow };
        var target = Path.Combine(BackupFolder, Prefix + DateTime.Now.ToString("yyyyMMdd-HHmm") + Suffix);
        FileLock? gate = null;
        try
        {
            gate = await FileLock.AcquireAsync(Path.Combine(BackupFolder, "backup.lock"), TimeSpan.FromSeconds(60), ct);
            await CreateVerifiedAsync(target, ct);
            history.Outcome = BackupOutcome.Succeeded;
            history.FilePath = target;
            history.SizeBytes = new FileInfo(target).Length;
            Prune();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Yedek alınamadı: {Path}", target);
            history.Outcome = BackupOutcome.Failed;
            history.Error = ex.Message;
        }
        finally
        {
            gate?.Dispose();
        }
        history.FinishedAtUtc = DateTime.UtcNow;

        await using var db = factory.CreateDbContext();
        db.BackupHistory.Add(history);
        await db.SaveChangesAsync(ct);
        return history;
    }

    public async Task<IReadOnlyList<BackupHistory>> GetRecentAsync(int count, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.BackupHistory.AsNoTracking().OrderByDescending(b => b.StartedAtUtc).Take(count).ToListAsync(ct);
    }

    public async Task<DateTime?> LastSucceededAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.BackupHistory.AsNoTracking()
            .Where(b => b.Outcome == BackupOutcome.Succeeded)
            .OrderByDescending(b => b.StartedAtUtc)
            .Select(b => (DateTime?)b.StartedAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    private async Task CreateVerifiedAsync(string target, CancellationToken ct)
    {
        // Yarım kalan kopya yedek gibi görünmesin: önce geçici dosyaya yazılır, doğrulanınca adı değişir.
        var temp = target + ".tmp";
        try
        {
            Directory.CreateDirectory(BackupFolder);
            File.Delete(temp);
            await using (var from = new SqliteConnection(MonitorDbContextFactory.ConnectionString(source.FilePath)))
            {
                await from.OpenAsync(ct);
                await using var cmd = from.CreateCommand();
                // VACUUM INTO yol parametresi kabul etmez; tek tırnak kaçışlanır.
                cmd.CommandText = $"VACUUM INTO '{temp.Replace("'", "''")}'";
                await cmd.ExecuteNonQueryAsync(ct);
            }

            await using (var copy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temp, Pooling = false }.ConnectionString))
            {
                await copy.OpenAsync(ct);
                await using (var mode = copy.CreateCommand())
                {
                    // WAL başlığı kopyada kalırsa geri yüklenen dosya -wal/-shm yan dosyaları üretir.
                    mode.CommandText = "pragma journal_mode = delete";
                    await mode.ExecuteNonQueryAsync(ct);
                }
                await using var check = copy.CreateCommand();
                check.CommandText = "pragma integrity_check";
                var result = (await check.ExecuteScalarAsync(ct))?.ToString();
                if (result != "ok") throw new InvalidDataException("Yedek bütünlük denetiminden geçemedi: " + result);
            }

            File.Move(temp, target, overwrite: true);
        }
        catch
        {
            TryDelete(temp);
            throw;
        }
    }

    /// <summary>Yalnızca başarılı yedekten sonra çağrılır; en yeni <see cref="KeepCount"/> dosya kalır.</summary>
    private void Prune()
    {
        try
        {
            // Ad tarih-saat içerdiği için ad sıralaması zaman sıralamasıdır.
            var old = Directory.GetFiles(BackupFolder, Prefix + "*" + Suffix)
                .Select(Path.GetFileName).OfType<string>()
                .OrderByDescending(n => n, StringComparer.Ordinal)
                .Skip(KeepCount);
            foreach (var name in old) File.Delete(Path.Combine(BackupFolder, name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Eski yedekler silinemedi");
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
