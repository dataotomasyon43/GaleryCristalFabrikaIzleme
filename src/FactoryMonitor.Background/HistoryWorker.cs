using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Time;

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
        await RebuildRecentAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.UtcNow;
            var minute = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc).AddMinutes(1);
            await Task.Delay(minute - now, stoppingToken);

            try
            {
                await history.WriteSamplesAsync(minute, stoppingToken);
                await history.RebuildHourAsync(FactoryCalendar.Istanbul.Hour(minute), stoppingToken);
                if (minute.Minute == 0)
                {
                    // Saat kapandı: son kez yeniden hesapla ve günü güncelle.
                    var closed = FactoryCalendar.Istanbul.Hour(minute.AddMinutes(-1));
                    await history.RebuildHourAsync(closed, stoppingToken);
                    await history.RebuildDayAsync(FactoryCalendar.Istanbul.Day(closed.StartUtc), stoppingToken);
                }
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

    /// <summary>Başlangıçta son 48 saati ve değen günleri yeniden hesaplar; kapalı kalınan süre kapanır.</summary>
    private async Task RebuildRecentAsync(CancellationToken ct)
    {
        try
        {
            var current = FactoryCalendar.Istanbul.Hour(DateTime.UtcNow);
            var days = new HashSet<DateTime>();
            for (var h = current.StartUtc.AddHours(-48); h <= current.StartUtc; h = h.AddHours(1))
            {
                await history.RebuildHourAsync(FactoryCalendar.Istanbul.Hour(h), ct);
                days.Add(FactoryCalendar.Istanbul.Day(h).StartUtc);
            }
            foreach (var d in days) await history.RebuildDayAsync(FactoryCalendar.Istanbul.Day(d), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Başlangıçta son 48 saatin özeti hesaplanamadı");
        }
    }
}
