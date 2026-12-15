using FactoryMonitor.Core.Entities;

namespace FactoryMonitor.Infrastructure.Database;

internal static class SettingExtensions
{
    /// <summary>Değişikliği izleyiciye ekler; kaydetme çağırana aittir.</summary>
    public static async Task SetSettingAsync(this MonitorDbContext db, string key, string value, CancellationToken ct)
    {
        var row = await db.SystemSettings.FindAsync([key], ct);
        if (row is null) db.SystemSettings.Add(new SystemSetting { Key = key, Value = value, UpdatedAtUtc = DateTime.UtcNow });
        else (row.Value, row.UpdatedAtUtc) = (value, DateTime.UtcNow);
    }
}
