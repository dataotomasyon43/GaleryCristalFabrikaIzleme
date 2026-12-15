using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure.Repositories;

namespace FactoryMonitor.Background;

/// <summary>
/// Veritabanını hazırlar ve servisin çalıştığını bildirir. Veritabanı yokken servis durmaz, yeniden dener.
/// </summary>
public sealed class HeartbeatWorker(
    IDatabaseManager database, ICollectorHeartbeat heartbeat, DatabaseReadiness readiness, ILogger<HeartbeatWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var started = DateTime.UtcNow;
        var version = typeof(HeartbeatWorker).Assembly.GetName().Version?.ToString(3) ?? "0";
        var ready = false;

        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                if (!ready) ready = (await database.InitializeAsync(stoppingToken)).Success;
                if (ready) readiness.Set();
                if (ready)
                    await heartbeat.BeatAsync(new CollectorStatus
                    {
                        ServiceName = MonitorStore.CollectorName, HostName = Environment.MachineName, Version = version,
                        StartedAtUtc = started, HeartbeatAtUtc = DateTime.UtcNow,
                    }, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Yaşam sinyali yazılamadı, yeniden denenecek");
                ready = false;
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

/// <summary>Diğer işçiler şema hazır olmadan veritabanına dokunmaz.</summary>
public sealed class DatabaseReadiness
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Set() => _ready.TrySetResult();
    public Task WaitAsync(CancellationToken ct) => _ready.Task.WaitAsync(ct);
}
