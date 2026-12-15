using FactoryMonitor.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FactoryMonitor.Infrastructure.Database;

public sealed class DatabaseManager(
    IDbContextFactory<MonitorDbContext> factory, ConfigurationSeeder seeder, ILogger<DatabaseManager> logger) : IDatabaseManager
{
    private string? _lastError;

    public async Task<DatabaseResult> TestAsync(DatabaseSettings settings, CancellationToken ct = default)
    {
        try
        {
            await using var c = new NpgsqlConnection(MonitorDbContextFactory.BuildConnectionString(settings));
            await c.OpenAsync(ct);
            return new(true, $"Bağlantı başarılı. PostgreSQL {c.PostgreSqlVersion}");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InvalidCatalogName)
        {
            return new(true, $"Sunucuya bağlanıldı. \"{settings.Database}\" veritabanı henüz yok, kaydedince oluşturulacak.");
        }
        catch (Exception ex) when (IsDatabaseError(ex))
        {
            return new(false, Describe(ex));
        }
    }

    public async Task<DatabaseResult> InitializeAsync(CancellationToken ct = default)
    {
        try
        {
            await using var db = factory.CreateDbContext();
            await db.Database.MigrateAsync(ct);
            await seeder.SeedAsync(db, ct);
            _lastError = null;
            return new(true, "Veritabanı hazır.");
        }
        catch (Exception ex) when (IsDatabaseError(ex))
        {
            // Sürekli yeniden denendiği için aynı hata loga yalnızca bir kez yazılır.
            if (Interlocked.Exchange(ref _lastError, ex.Message) != ex.Message)
                logger.LogWarning("Veritabanı hazırlanamadı: {Message}", ex.Message);
            return new(false, Describe(ex));
        }
    }

    private static bool IsDatabaseError(Exception ex) =>
        ex is NpgsqlException or TimeoutException or System.Net.Sockets.SocketException or ArgumentException
        || ex.InnerException is NpgsqlException;

    private static string Describe(Exception ex) => (ex as PostgresException ?? ex.InnerException as PostgresException)?.SqlState switch
    {
        PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification => "Kullanıcı adı veya parola hatalı.",
        PostgresErrorCodes.InsufficientPrivilege => "Kullanıcının veritabanı oluşturma veya değiştirme yetkisi yok.",
        null when ex.Message.Contains("No password has been provided") => "Veritabanı parolası girilmemiş.",
        null => $"Sunucuya ulaşılamadı: {ex.Message}",
        _ => ex.Message,
    };
}
