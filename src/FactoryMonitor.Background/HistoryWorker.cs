using FactoryMonitor.Core.Interfaces;

namespace FactoryMonitor.Background;

/// <summary>Her tam dakikada anlık değerlerin örneğini yazar; günde bir kez saklama süresi dolanları siler.</summary>
public sealed class HistoryWorker(IHistoryStore history, DatabaseReadiness readiness, ILogger<HistoryWorker> logger) : BackgroundService
{
    private static readonly TimeSpan TagRetention = TimeSpan.FromDays(90);
    private static readonly TimeSpan EnergyGasRetention = TimeSpan.FromDays(400);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await readiness.WaitAsync(stoppingToken);
        var lastCleanup = DateTime.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.UtcNow;
            var minute = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc).AddMinutes(1);
            await Task.Delay(minute - now, stoppingToken);

            try
            {
                await history.WriteSamplesAsync(minute, stoppingToken);
                if (minute - lastCleanup >= TimeSpan.FromDays(1))
                {
                    await history.DeleteOldAsync(minute - TagRetention, minute - EnergyGasRetention, stoppingToken);
                    lastCleanup = minute;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Geçmiş örneği yazılamadı, sonraki dakikada yeniden denenecek");
            }
        }
    }
}
