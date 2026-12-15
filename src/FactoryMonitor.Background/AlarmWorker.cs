using System.Globalization;
using FactoryMonitor.Application.Alarms;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;

namespace FactoryMonitor.Background;

/// <summary>
/// 2 sn'de bir alarm tanımlarını değerlendirir. Açık alarmlar veritabanından okunur, bu yüzden yeniden başlatmada
/// aktif alarmlar aktif kalır ve tekrar yazılmaz. Gecikme sayacı bellektedir; yeniden başlatmada sıfırlanır.
/// </summary>
public sealed class AlarmWorker(IAlarmStore store, DatabaseReadiness readiness, TimeProvider time, ILogger<AlarmWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private readonly Dictionary<int, DateTime> _pending = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await readiness.WaitAsync(stoppingToken);
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try { await TickAsync(stoppingToken); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Alarmlar değerlendirilemedi, sonraki turda yeniden denenecek");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task TickAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var open = (await store.GetActiveAsync(ct)).Where(e => e.AlarmDefinitionId.HasValue)
            .GroupBy(e => e.AlarmDefinitionId!.Value).ToDictionary(g => g.Key, g => g.First());

        foreach (var input in await store.GetInputsAsync(ct))
        {
            var def = input.Definition;
            var live = input.Live;
            var reading = new AlarmReading(live?.Value, live?.Quality ?? DataQuality.NoData, live?.ReadAtUtc);
            var state = new AlarmState(open.ContainsKey(def.Id), _pending.TryGetValue(def.Id, out var p) ? p : null);
            var d = AlarmEvaluator.Evaluate(def, reading, now, state);

            if (d.State.PendingSinceUtc is { } since) _pending[def.Id] = since; else _pending.Remove(def.Id);

            if (d.Action == AlarmAction.Raise)
            {
                var value = live!.Value!.Value.ToString("0.##", CultureInfo.InvariantCulture);
                var thr = def.Threshold.ToString("0.##", CultureInfo.InvariantCulture);
                await store.RaiseAsync(new AlarmEvent
                {
                    AlarmDefinitionId = def.Id, MachineId = input.MachineId, Severity = def.Severity,
                    Message = $"{def.Name}: {value} (eşik {thr})",
                    Value = live.Value, RaisedAtUtc = now, IsSimulated = live.IsSimulated,
                }, ct);
            }
            else if (d.Action == AlarmAction.Clear && open.TryGetValue(def.Id, out var ev))
            {
                await store.ClearAsync(ev.Id, now, ct);
            }
        }
    }
}
