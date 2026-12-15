using System.Text.Json;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

public sealed class CollectorStore(IDbContextFactory<MonitorDbContext> factory) : ICollectorStore, IConnectionStore
{
    private const string SimulationKey = "simulation.enabled";
    /// <summary>Servis kapalıyken birikmiş eski istekler sonradan çalıştırılmaz.</summary>
    private static readonly TimeSpan CommandLifetime = TimeSpan.FromSeconds(30);

    public async Task<CollectorConfiguration> GetConfigurationAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var simulation = await IsSimulationAsync(db, ct);
        var connections = await db.PlcConnections.AsNoTracking().OrderBy(c => c.Id).ToListAsync(ct);
        var tags = await db.PlcTags.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync(ct);
        var energy = await db.EnergyTagMappings.AsNoTracking().ToDictionaryAsync(m => m.TagId, ct);
        var gas = await db.GasTagMappings.AsNoTracking().ToDictionaryAsync(m => m.TagId, ct);

        var bindings = tags.Select(t => new TagBinding(t,
            energy.GetValueOrDefault(t.Id)?.MachineId ?? gas.GetValueOrDefault(t.Id)?.MachineId,
            energy.GetValueOrDefault(t.Id)?.Metric, gas.GetValueOrDefault(t.Id)?.Metric)).ToList();
        var signature = JsonSerializer.Serialize(new { simulation, connections, bindings });
        return new CollectorConfiguration(simulation, connections, bindings, signature);
    }

    public async Task WriteLiveAsync(IReadOnlyList<LiveValue> values, CancellationToken ct = default)
    {
        if (values.Count == 0) return;
        await using var db = factory.CreateDbContext();
        await db.Database.OpenConnectionAsync(ct);
        var connection = (SqliteConnection)db.Database.GetDbConnection();
        await using var tx = (SqliteTransaction)await connection.BeginTransactionAsync(ct);
        await using var command = connection.CreateCommand();
        command.Transaction = tx;
        // Toplayıcı çalışırken silinen tag yabancı anahtar hatası vermesin diye plc_tags üzerinden eklenir.
        command.CommandText = """
            insert into live_values (tag_id, value, quality, read_at_utc, is_simulated)
            select id, $value, $quality, $time, $simulated from plc_tags where id = $tag
            on conflict (tag_id) do update set
              value = excluded.value, quality = excluded.quality,
              read_at_utc = coalesce(excluded.read_at_utc, live_values.read_at_utc), is_simulated = excluded.is_simulated
            """;
        var (tag, value, quality, time, simulated) = (
            command.Parameters.Add("$tag", SqliteType.Integer), command.Parameters.Add("$value", SqliteType.Real),
            command.Parameters.Add("$quality", SqliteType.Text), command.Parameters.Add("$time", SqliteType.Integer),
            command.Parameters.Add("$simulated", SqliteType.Integer));
        foreach (var v in values)
        {
            tag.Value = v.TagId;
            value.Value = (object?)v.Value ?? DBNull.Value;
            quality.Value = v.Quality.ToString();
            time.Value = v.ReadAtUtc is { } t ? UtcMillisecondsConverter.ToMilliseconds(t) : DBNull.Value;
            simulated.Value = v.IsSimulated ? 1 : 0;
            await command.ExecuteNonQueryAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task MarkDisconnectedAsync(int connectionId, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"""
            insert into live_values (tag_id, quality, is_simulated)
            select id, 'Disconnected', 0 from plc_tags where connection_id = {connectionId} and is_active
            on conflict (tag_id) do update set quality = 'Disconnected' where live_values.quality <> 'Disconnected'
            """, ct);
    }

    public async Task AddEventAsync(int connectionId, CommunicationEventType type, string? detail, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        db.CommunicationEvents.Add(new CommunicationEvent
        {
            ConnectionId = connectionId, TimestampUtc = DateTime.UtcNow, Type = type,
            Detail = detail is { Length: > 2000 } ? detail[..2000] : detail,
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task ClearSimulatedAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.LiveValues.Where(v => v.IsSimulated).ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<(long Id, RawReadRequest Request)>> GetPendingReadsAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var oldest = DateTime.UtcNow - CommandLifetime;
        var rows = await db.CollectorCommands.AsNoTracking()
            .Where(c => c.CompletedAtUtc == null && c.CreatedAtUtc > oldest).OrderBy(c => c.Id).Take(5).ToListAsync(ct);
        return [.. rows.Select(r => (r.Id, JsonSerializer.Deserialize<RawReadRequest>(r.RequestJson)!))];
    }

    public async Task CompleteReadAsync(long id, RawReadResult result, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var json = JsonSerializer.Serialize(result);
        await db.CollectorCommands.Where(c => c.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.CompletedAtUtc, DateTime.UtcNow).SetProperty(c => c.ResultJson, json), ct);
    }

    public async Task<PlcConnection?> GetEnergyConnectionAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.PlcConnections.AsNoTracking().OrderBy(c => c.Id).FirstOrDefaultAsync(c => c.Role == ConnectionRole.Energy, ct);
    }

    public async Task SaveConnectionAsync(PlcConnection connection, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        db.Entry(connection).State = EntityState.Modified;
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> GetSimulationAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await IsSimulationAsync(db, ct);
    }

    public async Task SetSimulationAsync(bool enabled, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.SetSettingAsync(SimulationKey, enabled ? "1" : "0", ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<RawReadResult?> ReadRawAsync(RawReadRequest request, TimeSpan timeout, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var expired = DateTime.UtcNow.AddHours(-1);
        await db.CollectorCommands.Where(c => c.CreatedAtUtc < expired).ExecuteDeleteAsync(ct);
        var command = new CollectorCommand { RequestJson = JsonSerializer.Serialize(request), CreatedAtUtc = DateTime.UtcNow };
        db.CollectorCommands.Add(command);
        await db.SaveChangesAsync(ct);

        for (var end = DateTime.UtcNow + timeout; DateTime.UtcNow < end; await Task.Delay(300, ct))
        {
            var json = await db.CollectorCommands.AsNoTracking().Where(c => c.Id == command.Id).Select(c => c.ResultJson).FirstOrDefaultAsync(ct);
            if (json is not null) return JsonSerializer.Deserialize<RawReadResult>(json);
        }
        return null;
    }

    private static Task<bool> IsSimulationAsync(MonitorDbContext db, CancellationToken ct) =>
        db.SystemSettings.AnyAsync(s => s.Key == SimulationKey && s.Value == "1", ct);
}
