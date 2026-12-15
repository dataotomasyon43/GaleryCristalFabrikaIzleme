using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Interfaces;

public sealed record MappedLiveValue(
    int? MachineId, EnergyMetric? Energy, GasMetric? Gas, string? Unit, int Decimals, bool ConnectionEnabled, LiveValue? Live);

/// <summary>Makinenin kendi PLC'sinden okunan değer.</summary>
/// <param name="IsMapped">Enerji veya gaz ölçümü olarak zaten gösteriliyor.</param>
public sealed record MachineTagValue(
    int MachineId, int TagId, string Name, string Address, TagDataType DataType, string? Unit, int Decimals, bool IsRunningTag, bool IsMapped, LiveValue? Live);

/// <summary>Arayüz servislerinin okuduğu veri deposu.</summary>
public interface IMonitorStore
{
    Task<IReadOnlyList<MachineInfo>> GetActiveMachinesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<MappedLiveValue>> GetLiveValuesAsync(CancellationToken ct = default);
    /// <summary>Yalnızca etkin makine bağlantılarının etkin tag'leri.</summary>
    Task<IReadOnlyList<MachineTagValue>> GetMachineTagsAsync(CancellationToken ct = default);
    Task<DateTime?> GetCollectorHeartbeatAsync(CancellationToken ct = default);
}

public interface ICollectorHeartbeat
{
    Task BeatAsync(CollectorStatus status, CancellationToken ct = default);
}
