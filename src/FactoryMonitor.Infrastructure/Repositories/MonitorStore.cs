using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

public sealed class MonitorStore(IDbContextFactory<MonitorDbContext> factory) : IMonitorStore, ICollectorHeartbeat
{
    public const string CollectorName = "collector";

    public async Task<IReadOnlyList<MachineInfo>> GetActiveMachinesAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.Machines.AsNoTracking().Where(m => m.IsActive)
            .OrderBy(m => m.SortOrder).ThenBy(m => m.Name)
            .Select(m => new MachineInfo(m.Id, m.Name, m.Code, m.Icon, m.HasGasMeter, m.Connections.Any(c => c.IsEnabled)))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MappedLiveValue>> GetLiveValuesAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var energy = await (
            from m in db.EnergyTagMappings.AsNoTracking()
            where m.Tag!.IsActive
            join l in db.LiveValues.AsNoTracking() on m.TagId equals l.TagId into live
            from l in live.DefaultIfEmpty()
            select new MappedLiveValue(m.MachineId, m.Metric, null, m.Tag!.Unit, m.Tag.Decimals, m.Tag.Connection!.IsEnabled, l))
            .ToListAsync(ct);
        var gas = await (
            from m in db.GasTagMappings.AsNoTracking()
            where m.Tag!.IsActive
            join l in db.LiveValues.AsNoTracking() on m.TagId equals l.TagId into live
            from l in live.DefaultIfEmpty()
            select new MappedLiveValue(m.MachineId, null, m.Metric, m.Tag!.Unit, m.Tag.Decimals, m.Tag.Connection!.IsEnabled, l))
            .ToListAsync(ct);
        return [.. energy, .. gas];
    }

    public async Task<IReadOnlyList<TagRow>> GetTagsAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.PlcTags.AsNoTracking().OrderBy(t => t.Id)
            .Select(t => new { Connection = t.Connection!.Name, t.Name, t.Address, t.DataType, t.Scale, t.Unit, t.Verification, t.Description })
            .ToListAsync(ct);
        return [.. rows.Select(t => new TagRow(t.Connection, t.Name, t.Address, t.DataType, t.Scale, t.Unit, t.Verification, t.Description))];
    }

    public async Task<DateTime?> GetCollectorHeartbeatAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.CollectorStatus.AsNoTracking().Where(s => s.ServiceName == CollectorName)
            .Select(s => (DateTime?)s.HeartbeatAtUtc).FirstOrDefaultAsync(ct);
    }

    public async Task BeatAsync(CollectorStatus status, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var existing = await db.CollectorStatus.FindAsync([status.ServiceName], ct);
        if (existing is null) db.CollectorStatus.Add(status);
        else db.Entry(existing).CurrentValues.SetValues(status);
        await db.SaveChangesAsync(ct);
    }
}
