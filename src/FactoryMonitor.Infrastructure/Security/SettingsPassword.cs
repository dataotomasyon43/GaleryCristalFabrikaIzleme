using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Security;

public sealed class SettingsPassword(IDbContextFactory<MonitorDbContext> factory, string serviceHash = SettingsPassword.ServiceHash) : ISettingsPassword
{
    private const string Key = "security.settingsPassword";
    /// <summary>Kullanıcı değiştirene kadar geçerli ilk şifre.</summary>
    private const string Default = "1234";
    /// <summary>Servis şifresi: kullanıcı şifresi unutulsa veya veritabanı açılmasa da geçerlidir.</summary>
    internal const string ServiceHash = "100000.hX01Yrh4hl3bn+Soug6MQg==.mEAiT4qOoPitQ2o46Gy4dljefCQSEBSPwL0UgADqxqw=";

    public async Task<bool> VerifyAsync(string password, CancellationToken ct = default)
    {
        if (PasswordHash.Verify(password, serviceHash)) return true;
        string? stored;
        try
        {
            await using var db = factory.CreateDbContext();
            stored = await db.SystemSettings.AsNoTracking().Where(s => s.Key == Key).Select(s => s.Value).FirstOrDefaultAsync(ct);
        }
        // Veritabanı okunamazsa değiştirilmiş şifre bilinemez; ilk şifreye dönmek güvenliği düşürürdü.
        catch (SqliteException) { return false; }
        return stored is null ? password == Default : PasswordHash.Verify(password, stored);
    }

    public async Task ChangeAsync(string newPassword, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.SetSettingAsync(Key, PasswordHash.Create(newPassword), ct);
        await db.SaveChangesAsync(ct);
    }
}
