using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;

namespace FactoryMonitor.Background;

/// <summary>
/// Günde bir kez, yerel saat 03:00'ten sonra yedek alır. Son başarılı yedek 24 saatten eskiyse
/// (ya da hiç yoksa) açılıştan 10 dakika sonra bir kez daha alır.
/// Bir gün içinde tek deneme yapılır; başarısız olursa ertesi gün yeniden denenir.
/// </summary>
public sealed class BackupWorker(IBackupService backup, DatabaseReadiness readiness, ILogger<BackupWorker> logger) : BackgroundService
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);
    private static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(5);
    private const int ScheduledHour = 3;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await readiness.WaitAsync(stoppingToken);
        var attemptedDay = DateTime.MinValue;

        var last = await LastSucceededOrNullAsync(stoppingToken);
        if (last is null || DateTime.UtcNow - last.Value > MaxAge)
        {
            await Task.Delay(StartupDelay, stoppingToken);
            // 03:00'ten önce alınan açılış yedeği o günün planlı yedeğinin yerini tutmaz.
            if (DateTime.Now.Hour >= ScheduledHour) attemptedDay = DateTime.Now.Date;
            await RunOnceAsync(stoppingToken);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(CheckEvery, stoppingToken);
            var now = DateTime.Now;
            if (now.Hour < ScheduledHour || now.Date == attemptedDay) continue;
            attemptedDay = now.Date;
            await RunOnceAsync(stoppingToken);
        }
    }

    private async Task<DateTime?> LastSucceededOrNullAsync(CancellationToken ct)
    {
        try
        {
            return await backup.LastSucceededAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Veritabanı okunamazsa yedek yine denensin; sonuç zaten kayda geçecek.
            logger.LogWarning(ex, "Son yedek zamanı okunamadı");
            return null;
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            var result = await backup.RunAsync(ct);
            if (result.Outcome == BackupOutcome.Succeeded)
                logger.LogInformation("Yedek alındı: {Path}, {Bytes} bayt", result.FilePath, result.SizeBytes);
            else
                logger.LogWarning("Yedek başarısız: {Error}", result.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Yedek kaydedilemedi");
        }
    }
}
