using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Interfaces;

public sealed record MappedLiveValue(
    int? MachineId, EnergyMetric? Energy, GasMetric? Gas, string? Unit, int Decimals, bool ConnectionEnabled, LiveValue? Live);

/// <summary>Arayüz servislerinin okuduğu veri deposu.</summary>
public interface IMonitorStore
{
    Task<IReadOnlyList<MachineInfo>> GetActiveMachinesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<MappedLiveValue>> GetLiveValuesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<TagRow>> GetTagsAsync(CancellationToken ct = default);
    Task<DateTime?> GetCollectorHeartbeatAsync(CancellationToken ct = default);
}

public interface ICollectorHeartbeat
{
    Task BeatAsync(CollectorStatus status, CancellationToken ct = default);
}
