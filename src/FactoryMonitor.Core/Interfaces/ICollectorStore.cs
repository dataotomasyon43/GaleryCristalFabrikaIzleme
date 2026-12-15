using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Interfaces;

/// <summary>Veri toplama servisinin yazdığı depo.</summary>
public interface ICollectorStore
{
    Task<CollectorConfiguration> GetConfigurationAsync(CancellationToken ct = default);
    Task WriteLiveAsync(IReadOnlyList<LiveValue> values, CancellationToken ct = default);
    /// <summary>Değer ve son başarılı okuma zamanı korunur, yalnızca kalite değişir.</summary>
    Task MarkDisconnectedAsync(int connectionId, CancellationToken ct = default);
    Task AddEventAsync(int connectionId, CommunicationEventType type, string? detail, CancellationToken ct = default);
    Task ClearSimulatedAsync(CancellationToken ct = default);
    Task<IReadOnlyList<(long Id, RawReadRequest Request)>> GetPendingReadsAsync(CancellationToken ct = default);
    Task CompleteReadAsync(long id, RawReadResult result, CancellationToken ct = default);
}

/// <summary>PLC ayar ekranının deposu.</summary>
public interface IConnectionStore
{
    Task<PlcConnection?> GetEnergyConnectionAsync(CancellationToken ct = default);
    Task SaveConnectionAsync(PlcConnection connection, CancellationToken ct = default);
    Task<bool> GetSimulationAsync(CancellationToken ct = default);
    Task SetSimulationAsync(bool enabled, CancellationToken ct = default);
    /// <summary>İsteği servise iletir; süre dolarsa null döner.</summary>
    Task<RawReadResult?> ReadRawAsync(RawReadRequest request, TimeSpan timeout, CancellationToken ct = default);
}
