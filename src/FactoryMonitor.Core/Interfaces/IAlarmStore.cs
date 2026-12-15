using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Interfaces;

/// <summary>Alarm tanımı, tag'in makinesi ve son değeri.</summary>
public sealed record AlarmInput(AlarmDefinition Definition, int? MachineId, LiveValue? Live);

public sealed record AlarmHistoryFilter(
    int? MachineId = null, DateTime? FromUtc = null, DateTime? ToUtc = null, Severity? Severity = null, int Limit = 500);

public interface IAlarmStore
{
    Task<IReadOnlyList<AlarmDefinition>> GetDefinitionsAsync(CancellationToken ct = default);
    Task<int> AddDefinitionAsync(AlarmDefinition definition, CancellationToken ct = default);
    Task UpdateDefinitionAsync(AlarmDefinition definition, CancellationToken ct = default);
    /// <summary>Geçmiş olaylar silinmez; tanım bağı kopar.</summary>
    Task DeleteDefinitionAsync(int id, CancellationToken ct = default);

    /// <summary>Etkin tanımlar ve değerleri (değerlendirme için).</summary>
    Task<IReadOnlyList<AlarmInput>> GetInputsAsync(CancellationToken ct = default);
    /// <summary>Temizlenmemiş alarmlar, yeniden eskiye.</summary>
    Task<IReadOnlyList<AlarmEvent>> GetActiveAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AlarmEvent>> GetHistoryAsync(AlarmHistoryFilter filter, CancellationToken ct = default);

    /// <summary>Tanım için açık alarm varsa yazmaz ve false döner (tekrar yok).</summary>
    Task<bool> RaiseAsync(AlarmEvent alarm, CancellationToken ct = default);
    Task ClearAsync(long eventId, DateTime clearedAtUtc, CancellationToken ct = default);
    /// <summary>Onay zamanını ve denetim kaydını yazar. Zaten onaylıysa false döner.</summary>
    Task<bool> AcknowledgeAsync(long eventId, int? userId, DateTime atUtc, CancellationToken ct = default);
}
