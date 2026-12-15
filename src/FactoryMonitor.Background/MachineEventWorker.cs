using FactoryMonitor.Application.History;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;

namespace FactoryMonitor.Background;

/// <summary>
/// 5 sn'de bir makine durumunu okur; Çalışıyor/Duruyor/Veri yok değişimini art arda 2 okumada onaylayınca olay yazar.
/// Başlangıçta son kayıtlı durum veritabanından alınır; aynı durum için tekrar olay yazılmaz.
/// </summary>
public sealed class MachineEventWorker(IDashboardService dashboard, IHistoryStore history, DatabaseReadiness readiness,
    TimeProvider time, ILogger<MachineEventWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    private readonly RunStateDebouncer _debounce = new(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await readiness.WaitAsync(stoppingToken);
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try { await TickAsync(stoppingToken); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Makine olayları işlenemedi, sonraki turda yeniden denenecek");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task TickAsync(CancellationToken ct)
    {
        var snapshot = await dashboard.GetSnapshotAsync(ct);
        var now = time.GetUtcNow().UtcDateTime;
        foreach (var m in snapshot.Machines)
        {
            var id = m.Machine.Id;
            if (!_debounce.IsSeeded(id))
            {
                var last = await history.GetLastEventAsync(id, ct: ct);
                _debounce.Seed(id, last is null ? null : RunTimeMath.StateOf(last.Type));
            }
            if (_debounce.Observe(id, m.RunState, now) is not { } change) continue;

            await history.AddMachineEventAsync(new MachineEvent
            {
                MachineId = id,
                TimestampUtc = change.AtUtc,
                Type = change.State switch
                {
                    MachineRunState.Running => MachineEventType.Started,
                    MachineRunState.Stopped => MachineEventType.Stopped,
                    _ => MachineEventType.DataLost,
                },
                IsSimulated = m.HasSimulatedData,
            }, ct);
            _debounce.Commit(id, change.State);
        }
    }
}
