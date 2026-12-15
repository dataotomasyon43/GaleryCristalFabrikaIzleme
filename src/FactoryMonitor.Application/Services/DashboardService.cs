using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Application.Services;

public interface IDashboardService
{
    Task<FactorySnapshot> GetSnapshotAsync(CancellationToken ct = default);
}

public sealed class DashboardService(IMonitorStore store, TimeProvider time) : IDashboardService
{
    /// <summary>Enerji polling üst sınırı 5 sn; iki kaçırılmış okumadan sonra değer eski sayılır.</summary>
    public static readonly TimeSpan MaxValueAge = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan MaxHeartbeatAge = TimeSpan.FromSeconds(30);

    public async Task<FactorySnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var machines = await store.GetActiveMachinesAsync(ct);
        var values = await store.GetLiveValuesAsync(ct);
        var process = (await store.GetMachineTagsAsync(ct)).ToLookup(v => v.MachineId);
        var heartbeat = await store.GetCollectorHeartbeatAsync(ct);
        var now = time.GetUtcNow().UtcDateTime;

        // ToLookup null anahtarı destekler: null = fabrika toplamı.
        var byMachine = values.ToLookup(v => v.MachineId);
        return new FactorySnapshot(
            [.. machines.Select(m => Build(m, byMachine[m.Id], [.. process[m.Id]], now))],
            Energy(byMachine[null], now),
            Gas(byMachine[null], now),
            heartbeat,
            heartbeat is { } h && now - h <= MaxHeartbeatAge);
    }

    private static MachineSnapshot Build(MachineInfo machine, IEnumerable<MappedLiveValue> values, IReadOnlyList<MachineTagValue> tags, DateTime now)
    {
        var list = values.ToList();
        var energy = Energy(list, now);
        var gas = Gas(list, now);

        var readings = tags.Select(t => (Tag: t, Reading: ToReading(t.Live, t.Unit, t.Decimals, now))).ToList();

        // Makinenin kendi çalışma biti önceliklidir. Tanımlı değilse veya okunamıyorsa akım ölçümünden türetilen bit kullanılır.
        var running = readings.FirstOrDefault(r => r.Tag.IsRunningTag).Reading is { IsValid: true } own
            ? own : energy.GetValueOrDefault(EnergyMetric.RunningByCurrent, Reading.None);
        var state = !running.IsValid ? MachineRunState.Unknown
            : running.Value != 0 ? MachineRunState.Running : MachineRunState.Stopped;

        return new MachineSnapshot(machine, state,
            machine.HasMachineConnection ? LinkQuality(readings.Select(r => r.Reading)) : DataQuality.NotConfigured,
            LinkQuality(energy.Values), energy, gas,
            [.. readings.Where(r => !r.Tag.IsMapped).Select(r => new ProcessValue(r.Tag.Name, r.Tag.DataType == TagDataType.Bool, r.Reading))]);
    }

    /// <summary>Tek iyi okuma hattın çalıştığını gösterir; yoksa en bilgilendirici durum seçilir.</summary>
    private static DataQuality LinkQuality(IEnumerable<Reading> readings)
    {
        var set = readings.Select(r => r.Quality).ToHashSet();
        foreach (var q in (DataQuality[])[DataQuality.Good, DataQuality.Disconnected, DataQuality.Stale, DataQuality.Bad])
            if (set.Contains(q)) return q;
        return DataQuality.NoData;
    }

    private static Dictionary<EnergyMetric, Reading> Energy(IEnumerable<MappedLiveValue> values, DateTime now) =>
        values.Where(v => v.Energy is not null).ToDictionary(v => v.Energy!.Value, v => ToReading(v, now));

    private static Dictionary<GasMetric, Reading> Gas(IEnumerable<MappedLiveValue> values, DateTime now) =>
        values.Where(v => v.Gas is not null).ToDictionary(v => v.Gas!.Value, v => ToReading(v, now));

    private static Reading ToReading(MappedLiveValue v, DateTime now) => ToReading(v.Live, v.Unit, v.Decimals, now);

    internal static Reading ToReading(LiveValue? live, string? unit, int decimals, DateTime now) => live is null
        ? new Reading(null, DataQuality.NoData, null, false, unit, decimals)
        : Reading.Evaluate(live.Value, live.Quality, live.ReadAtUtc, live.IsSimulated, unit, decimals, now, MaxValueAge);
}
