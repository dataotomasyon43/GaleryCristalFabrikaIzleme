using System.Text.Json;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

public sealed class AlarmStore(IDbContextFactory<MonitorDbContext> factory) : IAlarmStore
{
    public async Task<IReadOnlyList<AlarmDefinition>> GetDefinitionsAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.AlarmDefinitions.AsNoTracking().OrderBy(a => a.Name).ToListAsync(ct);
    }

    public async Task<int> AddDefinitionAsync(AlarmDefinition definition, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        definition.Id = 0;
        definition.Tag = null;
        db.AlarmDefinitions.Add(definition);
        await db.SaveChangesAsync(ct);
        return definition.Id;
    }

    public async Task UpdateDefinitionAsync(AlarmDefinition definition, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        definition.Tag = null;
        db.AlarmDefinitions.Update(definition);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteDefinitionAsync(int id, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.AlarmEvents.Where(e => e.AlarmDefinitionId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.AlarmDefinitionId, (int?)null), ct);
        await db.AlarmDefinitions.Where(a => a.Id == id).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<AlarmInput>> GetInputsAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var defs = await db.AlarmDefinitions.AsNoTracking().Where(a => a.IsActive)
            .Select(a => new { Def = a, MachineId = a.Tag!.Connection!.MachineId }).ToListAsync(ct);
        var tagIds = defs.Select(d => d.Def.TagId).Distinct().ToList();
        var live = await db.LiveValues.AsNoTracking().Where(l => tagIds.Contains(l.TagId)).ToDictionaryAsync(l => l.TagId, ct);
        return [.. defs.Select(d => new AlarmInput(d.Def, d.MachineId, live.GetValueOrDefault(d.Def.TagId)))];
    }

    public async Task<IReadOnlyList<AlarmEvent>> GetActiveAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.AlarmEvents.AsNoTracking().Where(e => e.ClearedAtUtc == null)
            .OrderByDescending(e => e.RaisedAtUtc).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AlarmEvent>> GetHistoryAsync(AlarmHistoryFilter f, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var q = db.AlarmEvents.AsNoTracking().AsQueryable();
        if (f.MachineId is { } m) q = q.Where(e => e.MachineId == m);
        if (f.FromUtc is { } from) q = q.Where(e => e.RaisedAtUtc >= from);
        if (f.ToUtc is { } to) q = q.Where(e => e.RaisedAtUtc < to);
        if (f.Severity is { } s) q = q.Where(e => e.Severity == s);
        return await q.OrderByDescending(e => e.RaisedAtUtc).Take(Math.Clamp(f.Limit, 1, 5000)).ToListAsync(ct);
    }

    public async Task<bool> RaiseAsync(AlarmEvent alarm, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        if (alarm.AlarmDefinitionId is { } defId
            && await db.AlarmEvents.AnyAsync(e => e.AlarmDefinitionId == defId && e.ClearedAtUtc == null, ct))
            return false;
        alarm.Id = 0;
        db.AlarmEvents.Add(alarm);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task ClearAsync(long eventId, DateTime clearedAtUtc, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.AlarmEvents.Where(e => e.Id == eventId && e.ClearedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ClearedAtUtc, (DateTime?)clearedAtUtc), ct);
    }

    public async Task<bool> AcknowledgeAsync(long eventId, int? userId, DateTime atUtc, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var n = await db.AlarmEvents.Where(e => e.Id == eventId && e.AcknowledgedAtUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.AcknowledgedAtUtc, (DateTime?)atUtc)
                .SetProperty(e => e.AcknowledgedByUserId, userId), ct);
        if (n == 0) return false;
        db.AuditLogs.Add(new AuditLog
        {
            TimestampUtc = atUtc, UserId = userId, Action = "AlarmAcknowledge", Target = eventId.ToString(),
            DetailJson = JsonSerializer.Serialize(new { eventId }),
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
