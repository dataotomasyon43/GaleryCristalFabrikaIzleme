using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.Application.History;

public readonly record struct RunEvent(DateTime TimeUtc, MachineEventType Type);

/// <param name="UnknownSeconds">Veri yokken geçen süre; çalışma süresine de duruşa da sayılmaz.</param>
/// <param name="StopCount">Çalışırken durmaya geçiş sayısı (veri kaybı duruş sayılmaz).</param>
public readonly record struct RunTimeResult(double RunningSeconds, double StoppedSeconds, double UnknownSeconds, int StopCount)
{
    /// <summary>Durumu bilinen süre.</summary>
    public double KnownSeconds => RunningSeconds + StoppedSeconds;
}

/// <summary>Makine olaylarından çalışma/duruş süresi hesabı. Saf fonksiyon; veritabanı bilmez.</summary>
public static class RunTimeMath
{
    public static MachineRunState StateOf(MachineEventType type) => type switch
    {
        MachineEventType.Started => MachineRunState.Running,
        MachineEventType.Stopped => MachineRunState.Stopped,
        _ => MachineRunState.Unknown,
    };

    /// <summary>
    /// Dönemdeki süreyi durumlara böler. <paramref name="stateBefore"/> dönemden önceki son olayın durumudur
    /// (olay yoksa Unknown). Dönem dışı olaylar sıraya girer ama yalnızca dönemin içine düşen kısım sayılır.
    /// </summary>
    public static RunTimeResult Compute(Period period, IEnumerable<RunEvent> events, MachineRunState stateBefore)
    {
        double running = 0, stopped = 0, unknown = 0;
        var stops = 0;
        var state = stateBefore;
        var cursor = period.StartUtc;

        void Add(DateTime until)
        {
            if (until <= cursor) return;
            var seconds = (until - cursor).TotalSeconds;
            switch (state)
            {
                case MachineRunState.Running: running += seconds; break;
                case MachineRunState.Stopped: stopped += seconds; break;
                default: unknown += seconds; break;
            }
            cursor = until;
        }

        foreach (var e in events.OrderBy(x => x.TimeUtc))
        {
            if (e.TimeUtc >= period.EndUtc) break;
            var next = StateOf(e.Type);
            if (e.TimeUtc < period.StartUtc) { state = next; continue; }
            Add(e.TimeUtc);
            if (state == MachineRunState.Running && next == MachineRunState.Stopped) stops++;
            state = next;
        }
        Add(period.EndUtc);
        return new RunTimeResult(running, stopped, unknown, stops);
    }
}

/// <summary>
/// Çalışıyor/Duruyor/Veri yok geçişlerini filtreler: yeni durum art arda <see cref="Required"/> okumada korunursa onaylanır.
/// Kaydedilmiş durumla aynı olan okuma olay üretmez; böylece servis yeniden başlayınca olay çoğalmaz.
/// </summary>
public sealed class RunStateDebouncer(int required = 2)
{
    public int Required { get; } = required;

    private sealed class Entry
    {
        public MachineRunState? Recorded;
        public MachineRunState Pending;
        public int Count;
        public DateTime Since;
    }

    private readonly Dictionary<int, Entry> _machines = [];

    public bool IsSeeded(int machineId) => _machines.ContainsKey(machineId);

    /// <summary>Veritabanındaki son olayın durumunu verir (olay yoksa null).</summary>
    public void Seed(int machineId, MachineRunState? recorded) => _machines[machineId] = new Entry { Recorded = recorded };

    /// <summary>Onaylanmış değişiklik varsa durumu ve ilk görüldüğü zamanı döner. Yazıldıktan sonra <see cref="Commit"/> çağrılmalı.</summary>
    public (MachineRunState State, DateTime AtUtc)? Observe(int machineId, MachineRunState state, DateTime nowUtc)
    {
        if (!_machines.TryGetValue(machineId, out var e)) e = _machines[machineId] = new Entry();
        if (state == e.Recorded || (e.Recorded is null && state == MachineRunState.Unknown))
        {
            e.Count = 0;
            return null;
        }
        if (e.Count > 0 && e.Pending == state) e.Count++;
        else (e.Pending, e.Count, e.Since) = (state, 1, nowUtc);
        return e.Count >= Required ? (state, e.Since) : null;
    }

    public void Commit(int machineId, MachineRunState state)
    {
        var e = _machines[machineId];
        e.Recorded = state;
        e.Count = 0;
    }
}
