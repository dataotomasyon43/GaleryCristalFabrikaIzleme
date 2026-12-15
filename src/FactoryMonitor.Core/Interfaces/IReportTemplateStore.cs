using FactoryMonitor.Core.Entities;

namespace FactoryMonitor.Core.Interfaces;

public interface IReportTemplateStore
{
    Task<IReadOnlyList<ReportTemplate>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Aynı adlı şablon varsa üzerine yazar. Eklenen/güncellenen şablonu döner.</summary>
    Task<ReportTemplate> SaveAsync(string name, string reportType, string definitionJson, CancellationToken ct = default);

    Task DeleteAsync(int id, CancellationToken ct = default);
}
