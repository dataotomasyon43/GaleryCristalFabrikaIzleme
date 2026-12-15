using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

public sealed class ReportTemplateStore(IDbContextFactory<MonitorDbContext> factory, TimeProvider time) : IReportTemplateStore
{
    public async Task<IReadOnlyList<ReportTemplate>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.ReportTemplates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);
    }

    public async Task<ReportTemplate> SaveAsync(string name, string reportType, string definitionJson, CancellationToken ct = default)
    {
        name = name.Trim();
        await using var db = factory.CreateDbContext();
        var template = await db.ReportTemplates.FirstOrDefaultAsync(t => t.Name == name, ct);
        if (template is null)
        {
            template = new ReportTemplate { Name = name, ReportType = reportType, DefinitionJson = definitionJson, CreatedAtUtc = time.GetUtcNow().UtcDateTime };
            db.ReportTemplates.Add(template);
        }
        else (template.ReportType, template.DefinitionJson) = (reportType, definitionJson);
        await db.SaveChangesAsync(ct);
        return template;
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.ReportTemplates.Where(t => t.Id == id).ExecuteDeleteAsync(ct);
    }
}
