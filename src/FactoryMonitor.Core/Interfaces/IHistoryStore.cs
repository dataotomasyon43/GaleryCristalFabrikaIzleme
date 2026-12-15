using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.Core.Interfaces;

/// <summary>Dakikalık geçmiş örneklerinin yazılması ve eskilerin silinmesi. Yalnızca toplayıcı kullanır.</summary>
public interface IHistoryStore
{
    /// <summary>
    /// Anlık değerlerden o dakikanın örneklerini yazar. Aynı dakika için var olan satırlar atlanır.
    /// Eski veya geçersiz değer sayı olarak yazılmaz; boş değer ve gerçek kaliteyle yazılır.
    /// </summary>
    Task WriteSamplesAsync(DateTime minuteUtc, CancellationToken ct = default);

    /// <summary>Tag örnekleri ile enerji/gaz örnekleri için saklama süreleri farklı olduğundan iki ayrı sınır alır.</summary>
    Task DeleteOldAsync(DateTime tagSamplesBeforeUtc, DateTime energyGasSamplesBeforeUtc, CancellationToken ct = default);

    /// <summary>
    /// Saatin elektrik (kWh) ve gaz (m³) özetini sayaç farkından yeniden hesaplar (PcComputed). Aynı saat için satır güncellenir, çoğalmaz.
    /// Simüle örnekler hesaba girmez.
    /// </summary>
    Task RebuildHourAsync(Period hour, CancellationToken ct = default);

    /// <summary>Günün özetini o güne düşen saatlik satırların toplamından yeniden hesaplar.</summary>
    Task RebuildDayAsync(Period day, CancellationToken ct = default);

    /// <summary>Tag'in sinceUtc'den sonraki geçerli (iyi kaliteli, değeri olan) örneklerini zaman sırasıyla döner.</summary>
    Task<IReadOnlyList<TagSample>> GetTagHistoryAsync(int tagId, DateTime sinceUtc, CancellationToken ct = default);

    /// <summary>[fromUtc, toUtc) aralığındaki makine olayları zaman sırasıyla; machineId null ise tüm makineler.</summary>
    Task<IReadOnlyList<MachineEvent>> GetMachineEventsAsync(int? machineId, DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);

    /// <summary>Makinenin son olayı; beforeUtc verilirse yalnızca o andan önceki olaylara bakar. Olay yoksa null.</summary>
    Task<MachineEvent?> GetLastEventAsync(int machineId, DateTime? beforeUtc = null, CancellationToken ct = default);

    Task AddMachineEventAsync(MachineEvent machineEvent, CancellationToken ct = default);

    /// <summary>
    /// [fromUtc, toUtc) aralığındaki makine ve haberleşme olaylarını birleştirip en yeniden eskiye sıralar, en fazla 1000 satır.
    /// machineId null ise tüm makineler; verildiğinde yalnızca o makinenin olayları (ona bağlı PLC'ler dahil).
    /// </summary>
    Task<IReadOnlyList<TimelineEntry>> GetTimelineAsync(DateTime fromUtc, DateTime toUtc, int? machineId = null, CancellationToken ct = default);

    /// <summary>
    /// [fromUtc, toUtc) içinde başlayan saatlik veya günlük özet satırları (PcComputed). machineIds boşsa tüm makineler.
    /// </summary>
    Task<IReadOnlyList<AggregateRow>> GetAggregatesAsync(AggregateLevel level, AggregateMetric metric, DateTime fromUtc, DateTime toUtc,
        IReadOnlyCollection<int> machineIds, CancellationToken ct = default);
}
