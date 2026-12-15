using FactoryMonitor.Core.Interfaces;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.Infrastructure.Database;

public sealed class DatabaseManager(
    MonitorDbContextFactory factory, ConfigurationSeeder seeder, ILogger<DatabaseManager> logger) : IDatabaseManager
{
    private string? _lastError;

    public string FilePath => factory.FilePath;

    public async Task<DatabaseResult> InitializeAsync(CancellationToken ct = default)
    {
        try
        {
            // Arayüz ve toplayıcı aynı anda açılabilir; şemayı tek süreç hazırlar.
            using var gate = await FileLock.AcquireAsync(FilePath + ".init", TimeSpan.FromSeconds(60), ct);
            await using var db = factory.CreateDbContext();
            // Göç sırasında kapanan bir süreç EF'in kendi kilidini geride bırakır ve sonraki açılışı sonsuza dek bekletir.
            // Yukarıdaki kilit bizdeyken bu kaydı silmek güvenlidir.
            await db.Database.ExecuteSqlRawAsync("""pragma journal_mode = wal; drop table if exists "__EFMigrationsLock";""", ct);
            await db.Database.MigrateAsync(ct);
            await seeder.SeedAsync(db, ct);
            _lastError = null;
            return new(true, "Veritabanı hazır.");
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException || ex.InnerException is SqliteException)
        {
            // Sürekli yeniden denendiği için aynı hata loga yalnızca bir kez yazılır.
            if (Interlocked.Exchange(ref _lastError, ex.Message) != ex.Message)
                logger.LogWarning(ex, "Veritabanı açılamadı: {Path}", FilePath);
            return new(false, Describe(ex));
        }
    }

    public async Task BackupAsync(string targetPath, CancellationToken ct = default)
    {
        // Yarım kalan kopya geçerli bir yedek gibi görünmesin diye önce geçici dosyaya yazılır.
        var temp = targetPath + ".tmp";
        File.Delete(temp);
        await using (var source = new SqliteConnection(MonitorDbContextFactory.ConnectionString(FilePath)))
        await using (var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temp, Pooling = false }.ConnectionString))
        {
            await source.OpenAsync(ct);
            await target.OpenAsync(ct);
            await Task.Run(() => source.BackupDatabase(target), ct);
            await using var c = target.CreateCommand();
            c.CommandText = "pragma journal_mode = delete";
            await c.ExecuteNonQueryAsync(ct);
        }
        File.Move(temp, targetPath, overwrite: true);
    }

    private static string Describe(Exception ex) => (ex as SqliteException ?? ex.InnerException as SqliteException)?.SqliteErrorCode switch
    {
        11 or 26 => "Veritabanı dosyası bozuk. Yedekten geri yükleyin.",
        13 => "Disk dolu, veritabanına yazılamıyor.",
        8 or 14 => "Veri klasörüne yazılamıyor. Klasör iznini kontrol edin.",
        5 or 6 => "Veritabanı meşgul, yeniden deneniyor.",
        _ => "Veritabanı açılamadı: " + ex.Message,
    };
}
