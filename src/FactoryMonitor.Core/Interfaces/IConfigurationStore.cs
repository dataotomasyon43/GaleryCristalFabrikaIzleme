using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Interfaces;

/// <summary>Makine, PLC ve tag tanımlarının deposu. Kurallar ConfigurationService'tedir.</summary>
public interface IConfigurationStore
{
    Task<IReadOnlyList<Machine>> GetMachinesAsync(CancellationToken ct = default);
    /// <summary>Machine alanı dolu gelir.</summary>
    Task<IReadOnlyList<PlcConnection>> GetConnectionsAsync(CancellationToken ct = default);
    /// <summary>Connection alanı dolu gelir.</summary>
    Task<IReadOnlyList<PlcTag>> GetTagsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ShiftDefinition>> GetShiftsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<EnergyTagMapping>> GetEnergyMappingsAsync(int? machineId, CancellationToken ct = default);
    Task<IReadOnlyList<GasTagMapping>> GetGasMappingsAsync(int? machineId, CancellationToken ct = default);
    Task<int?> GetRunningTagAsync(int machineId, CancellationToken ct = default);
    Task SetRunningTagAsync(int machineId, int? tagId, CancellationToken ct = default);
    Task<int?> GetProductionTagAsync(int machineId, CancellationToken ct = default);
    Task SetProductionTagAsync(int machineId, int? tagId, CancellationToken ct = default);

    /// <summary>Id sıfırsa ekler, değilse günceller. İlişkili nesnelere dokunmaz.</summary>
    Task SaveAsync<T>(T entity, CancellationToken ct = default) where T : class;

    /// <summary>Bir makinenin eşleştirmelerini tek işlemde uygular. Adresi boş olan ölçüm kaldırılır.</summary>
    Task SaveMappingsAsync(int? machineId, bool gas, IReadOnlyList<MappingChange> changes, CancellationToken ct = default);

    /// <summary>Geçmiş kaydı varsa silmez ve false döner.</summary>
    Task<bool> DeleteTagAsync(int tagId, CancellationToken ct = default);
    Task<bool> DeleteConnectionAsync(int connectionId, CancellationToken ct = default);
}

/// <param name="Template">Tag yoksa bu tanımla oluşturulur; varsa kaynağı, adresi, tipi ve ölçeği buna göre güncellenir.</param>
public sealed record MappingChange(EnergyMetric? Energy, GasMetric? Gas, string? Address, PlcTag Template);
