using System.Text.Json;
using System.Text.Json.Serialization;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.Infrastructure.Database;

/// <summary>
/// Boş veritabanına Seed/initial-config.json içeriğini yükler. Sonrasında tek kaynak veritabanıdır;
/// dosya bir daha okunmaz ve kullanıcının değişiklikleri ezilmez.
/// </summary>
public sealed class ConfigurationSeeder(ILogger<ConfigurationSeeder> logger)
{
    private const string SeededKey = "configuration.seeded";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "Seed", "initial-config.json");

    public async Task SeedAsync(MonitorDbContext db, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.SystemSettings.AnyAsync(s => s.Key == SeededKey, ct)) return;

        var config = Read(DefaultPath);
        var machines = config.Machines.ToDictionary(m => m.Code, m => new Machine
        {
            Name = m.Name, Code = m.Code, Icon = m.Icon, SortOrder = m.SortOrder, HasGasMeter = m.HasGasMeter,
        });
        db.Machines.AddRange(machines.Values);

        var c = config.EnergyConnection;
        var connection = new PlcConnection
        {
            Name = c.Name, Role = ConnectionRole.Energy, Family = c.Family, Protocol = c.Protocol,
            IpAddress = c.IpAddress, Port = c.Port, UnitId = c.UnitId, IsEnabled = false, // sahada açılır
        };
        db.PlcConnections.Add(connection);
        // Örnek makine PLC'si; diğerleri ekrandan eklenir.
        db.PlcConnections.AddRange(config.MachineConnections.Select(m => new PlcConnection
        {
            Name = m.Name, Role = ConnectionRole.Machine, Machine = machines[m.Machine!], Family = m.Family, Protocol = m.Protocol,
            IpAddress = m.IpAddress, Port = m.Port, UnitId = m.UnitId, IsEnabled = false,
        }));

        foreach (var t in config.Tags)
        {
            var machine = t.Machine is null ? null : machines[t.Machine];
            var tag = new PlcTag
            {
                Connection = connection, Name = $"{t.Machine ?? "FABRIKA"}.{t.Kind}.{t.Metric}", Description = t.Note,
                Address = t.Address, DataType = t.DataType, Scale = t.Scale, Unit = t.Unit, Decimals = t.Decimals,
                PollingGroup = t.Group, Verification = TagVerification.FromProjectFiles,
            };
            if (t.Kind == SeedKind.Gas)
                db.GasTagMappings.Add(new GasTagMapping { Machine = machine, Metric = Enum.Parse<GasMetric>(t.Metric), Tag = tag });
            else
                db.EnergyTagMappings.Add(new EnergyTagMapping { Machine = machine, Metric = Enum.Parse<EnergyMetric>(t.Metric), Tag = tag });
        }

        db.SystemSettings.Add(new SystemSetting { Key = SeededKey, Value = "1", UpdatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        logger.LogInformation("Başlangıç yapılandırması yüklendi: {Machines} makine, {Tags} tag", machines.Count, config.Tags.Count);
    }

    public static SeedConfig Read(string path) =>
        JsonSerializer.Deserialize<SeedConfig>(File.ReadAllText(path), Json)
        ?? throw new InvalidDataException($"Başlangıç yapılandırması boş: {path}");
}

public enum SeedKind { Energy, Gas }

public sealed record SeedConfig(IReadOnlyList<SeedMachine> Machines, SeedConnection EnergyConnection,
    IReadOnlyList<SeedConnection> MachineConnections, IReadOnlyList<SeedTag> Tags);

public sealed record SeedMachine(string Name, string Code, string Icon, int SortOrder, bool HasGasMeter);

public sealed record SeedConnection(string Name, PlcFamily Family, PlcProtocol Protocol, int Port, byte UnitId,
    string? IpAddress = null, string? Machine = null);

public sealed record SeedTag(
    string? Machine, SeedKind Kind, string Metric, string Address, TagDataType DataType, double Scale,
    string? Unit, int Decimals, PollingGroup Group, string? Note);
