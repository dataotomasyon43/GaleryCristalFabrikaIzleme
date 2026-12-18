using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

public sealed class ConfigurationStore(IDbContextFactory<MonitorDbContext> factory) : IConfigurationStore
{
    public async Task<IReadOnlyList<Machine>> GetMachinesAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.Machines.AsNoTracking().OrderBy(m => m.SortOrder).ThenBy(m => m.Name).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PlcConnection>> GetConnectionsAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.PlcConnections.AsNoTracking().Include(c => c.Machine).OrderBy(c => c.MachineId != null).ThenBy(c => c.Name).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PlcTag>> GetTagsAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.PlcTags.AsNoTracking().Include(t => t.Connection).OrderBy(t => t.ConnectionId).ThenBy(t => t.Id).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ShiftDefinition>> GetShiftsAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var shifts = await db.ShiftDefinitions.AsNoTracking().ToListAsync(ct);
        return [.. shifts.OrderBy(s => s.StartTime).ThenBy(s => s.Id)];
    }

    public async Task<IReadOnlyList<EnergyTagMapping>> GetEnergyMappingsAsync(int? machineId, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.EnergyTagMappings.AsNoTracking().Include(m => m.Tag).Where(m => m.MachineId == machineId).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<GasTagMapping>> GetGasMappingsAsync(int? machineId, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.GasTagMappings.AsNoTracking().Include(m => m.Tag).Where(m => m.MachineId == machineId).ToListAsync(ct);
    }

    public Task<int?> GetRunningTagAsync(int machineId, CancellationToken ct = default) => GetMachineTagAsync(machineId, MachineTagRole.Running, ct);

    public Task SetRunningTagAsync(int machineId, int? tagId, CancellationToken ct = default) => SetMachineTagAsync(machineId, MachineTagRole.Running, tagId, ct);

    public Task<int?> GetProductionTagAsync(int machineId, CancellationToken ct = default) => GetMachineTagAsync(machineId, MachineTagRole.ProductionCounter, ct);

    public Task SetProductionTagAsync(int machineId, int? tagId, CancellationToken ct = default) => SetMachineTagAsync(machineId, MachineTagRole.ProductionCounter, tagId, ct);

    private async Task<int?> GetMachineTagAsync(int machineId, MachineTagRole role, CancellationToken ct)
    {
        await using var db = factory.CreateDbContext();
        return await db.MachineTagMappings.Where(m => m.MachineId == machineId && m.Role == role)
            .Select(m => (int?)m.TagId).FirstOrDefaultAsync(ct);
    }

    private async Task SetMachineTagAsync(int machineId, MachineTagRole role, int? tagId, CancellationToken ct)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.MachineTagMappings.FirstOrDefaultAsync(m => m.MachineId == machineId && m.Role == role, ct);
        if (tagId is not { } id) { if (row is not null) db.Remove(row); }
        else if (row is null) db.Add(new MachineTagMapping { MachineId = machineId, Role = role, TagId = id });
        else row.TagId = id;
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveAsync<T>(T entity, CancellationToken ct = default) where T : class
    {
        await using var db = factory.CreateDbContext();
        var entry = db.Entry(entity);
        entry.State = entry.IsKeySet ? EntityState.Modified : EntityState.Added;
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveMappingsAsync(int? machineId, bool gas, IReadOnlyList<MappingChange> changes, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var energyRows = await db.EnergyTagMappings.Include(m => m.Tag).Where(m => m.MachineId == machineId).ToListAsync(ct);
        var gasRows = await db.GasTagMappings.Include(m => m.Tag).Where(m => m.MachineId == machineId).ToListAsync(ct);

        foreach (var c in changes)
        {
            var energyRow = energyRows.FirstOrDefault(m => m.Metric == c.Energy);
            var gasRow = gasRows.FirstOrDefault(m => m.Metric == c.Gas);
            var tag = energyRow?.Tag ?? gasRow?.Tag;
            if (c.Address is null)
            {
                // Tag silinmez, geçmişi olabilir; yalnızca okunmaz.
                if (tag is not null) tag.IsActive = false;
                if (energyRow is not null) db.Remove(energyRow);
                if (gasRow is not null) db.Remove(gasRow);
                continue;
            }
            // Kaynak PLC değişse de ölçümün tag'i, dolayısıyla geçmişi aynı kalır.
            tag ??= await db.PlcTags.Where(t => t.Name == c.Template.Name)
                .OrderByDescending(t => t.ConnectionId == c.Template.ConnectionId).FirstOrDefaultAsync(ct);
            if (tag is null) db.Add(tag = c.Template);
            else if (Source(tag) != Source(c.Template))
            {
                (tag.ConnectionId, tag.Address, tag.DataType, tag.Scale, tag.WordOrder, tag.ByteOrder) = Source(c.Template);
                tag.Verification = TagVerification.Unverified;
            }
            tag.IsActive = true;

            if (c.Energy is { } e && energyRow is null) db.Add(new EnergyTagMapping { MachineId = machineId, Metric = e, Tag = tag });
            if (c.Gas is { } g && gasRow is null) db.Add(new GasTagMapping { MachineId = machineId, Metric = g, Tag = tag });
        }

        if (gas && machineId is not null)
            (await db.Machines.FirstAsync(m => m.Id == machineId, ct)).HasGasMeter = changes.Any(c => c.Address is not null);
        await db.SaveChangesAsync(ct);
    }

    private static (int, string, TagDataType, double, WordOrder, ByteOrder) Source(PlcTag t) =>
        (t.ConnectionId, t.Address, t.DataType, t.Scale, t.WordOrder, t.ByteOrder);

    public async Task<bool> DeleteTagAsync(int tagId, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await HasHistoryAsync(db, db.PlcTags.Where(t => t.Id == tagId), ct)) return false;
        await DeleteTagsAsync(db, db.PlcTags.Where(t => t.Id == tagId), ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteConnectionAsync(int connectionId, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var tags = db.PlcTags.Where(t => t.ConnectionId == connectionId);
        if (await HasHistoryAsync(db, tags, ct)) return false;
        await DeleteTagsAsync(db, tags, ct);
        await db.CommunicationEvents.Where(e => e.ConnectionId == connectionId).ExecuteDeleteAsync(ct);
        await db.PlcConnections.Where(c => c.Id == connectionId).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private static async Task<bool> HasHistoryAsync(MonitorDbContext db, IQueryable<PlcTag> tags, CancellationToken ct) =>
        await db.TagSamples.AnyAsync(s => tags.Any(t => t.Id == s.TagId), ct)
        || await db.AlarmDefinitions.AnyAsync(a => tags.Any(t => t.Id == a.TagId), ct)
        || await db.ScreenWidgets.AnyAsync(w => tags.Any(t => t.Id == w.TagId), ct);

    private static async Task DeleteTagsAsync(MonitorDbContext db, IQueryable<PlcTag> tags, CancellationToken ct)
    {
        await db.LiveValues.Where(x => tags.Any(t => t.Id == x.TagId)).ExecuteDeleteAsync(ct);
        await db.DataQualityEvents.Where(x => tags.Any(t => t.Id == x.TagId)).ExecuteDeleteAsync(ct);
        await db.EnergyTagMappings.Where(x => tags.Any(t => t.Id == x.TagId)).ExecuteDeleteAsync(ct);
        await db.GasTagMappings.Where(x => tags.Any(t => t.Id == x.TagId)).ExecuteDeleteAsync(ct);
        await db.MachineTagMappings.Where(x => tags.Any(t => t.Id == x.TagId)).ExecuteDeleteAsync(ct);
        await tags.ExecuteDeleteAsync(ct);
    }
}
