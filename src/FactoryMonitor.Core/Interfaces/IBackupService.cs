using FactoryMonitor.Core.Entities;

namespace FactoryMonitor.Core.Interfaces;

public interface IBackupService
{
    /// <summary>Yedeklerin tutulduğu klasör (veri klasörü\backup).</summary>
    string BackupFolder { get; }

    /// <summary>Yedek alır, doğrular ve sonucu BackupHistory'ye yazar. Başarısız olursa eski yedeklere dokunmaz.</summary>
    Task<BackupHistory> RunAsync(CancellationToken ct = default);

    Task<IReadOnlyList<BackupHistory>> GetRecentAsync(int count, CancellationToken ct = default);

    /// <summary>Son başarılı yedeğin başlangıç zamanı (UTC).</summary>
    Task<DateTime?> LastSucceededAsync(CancellationToken ct = default);
}
