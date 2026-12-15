using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FactoryMonitor.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.Infrastructure.Configuration;

/// <summary>
/// Bağlantı bilgisini ProgramData altında tutar. Parola Windows DPAPI ile makine kapsamında şifrelenir:
/// arayüz ve Windows servisi farklı hesaplarla çalışsa da okuyabilir, dosya başka PC'de açılamaz.
/// </summary>
public sealed class DatabaseSettingsStore(string filePath, ILogger<DatabaseSettingsStore> logger) : IDatabaseSettingsStore
{
    private sealed record Stored(string Host, int Port, string Database, string UserName, string ProtectedPassword);

    private readonly Lock _gate = new();
    private (DateTime Stamp, DatabaseSettings Settings)? _cache;

    public DatabaseSettings Load()
    {
        lock (_gate)
        {
            if (!File.Exists(filePath)) return DatabaseSettings.Default;
            var stamp = File.GetLastWriteTimeUtc(filePath);
            if (_cache is { } c && c.Stamp == stamp) return c.Settings;

            DatabaseSettings settings;
            try
            {
                var s = JsonSerializer.Deserialize<Stored>(File.ReadAllText(filePath)) ?? throw new JsonException("Dosya boş");
                settings = new(s.Host, s.Port, s.Database, s.UserName, Unprotect(s.ProtectedPassword));
            }
            catch (Exception ex) when (ex is JsonException or CryptographicException or FormatException)
            {
                // Bozuk ayar uygulamayı çökertmez; kullanıcı Ayarlar > Veritabanı ekranından yeniden girer.
                logger.LogError(ex, "Veritabanı ayarı okunamadı, varsayılan kullanılıyor: {Path}", filePath);
                settings = DatabaseSettings.Default;
            }
            _cache = (stamp, settings);
            return settings;
        }
    }

    public void Save(DatabaseSettings s)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            var json = JsonSerializer.Serialize(new Stored(s.Host, s.Port, s.Database, s.UserName, Protect(s.Password)),
                new JsonSerializerOptions { WriteIndented = true });
            var temp = filePath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, filePath, overwrite: true);
            _cache = null;
        }
    }

    private static string Protect(string value) => OperatingSystem.IsWindows()
        ? Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.LocalMachine))
        : throw new PlatformNotSupportedException("Parola saklama yalnızca Windows'ta desteklenir.");

    private static string Unprotect(string value) => OperatingSystem.IsWindows()
        ? Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.LocalMachine))
        : throw new CryptographicException("Parola saklama yalnızca Windows'ta desteklenir.");
}
