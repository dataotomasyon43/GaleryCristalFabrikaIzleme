using FactoryMonitor.Application.Services;
using FactoryMonitor.Application.Validators;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.IntegrationTests;

public sealed class ConfigurationTests : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _dir = Directory.CreateTempSubdirectory("fm-cfg").FullName;
    private MonitorDbContextFactory _factory = null!;
    private ConfigurationStore _store = null!;
    private ConfigurationService _service = null!;

    public async ValueTask InitializeAsync()
    {
        _factory = new MonitorDbContextFactory(Path.Combine(_dir, "t.db"));
        await new DatabaseManager(_factory, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance), NullLogger<DatabaseManager>.Instance).InitializeAsync(Ct);
        _store = new ConfigurationStore(_factory);
        _service = new ConfigurationService(_store, new MachineValidator(), new PlcConnectionValidator(), new PlcTagValidator());
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
        return ValueTask.CompletedTask;
    }

    private async Task<(Machine Machine, PlcConnection Plc)> AddMachineAsync(string name = "Değirmen 3")
    {
        var m = new Machine { Name = name, Code = "" };
        Assert.Null(await _service.SaveMachineAsync(m, Ct));
        var c = new PlcConnection { Name = name + " PLC", Role = ConnectionRole.Machine, MachineId = m.Id, Family = PlcFamily.DeltaDvp, IpAddress = "10.0.0.9", IsEnabled = true };
        Assert.Null(await _service.SaveConnectionAsync(c, Ct));
        return (m, c);
    }

    [Theory]
    [InlineData("Değirmen 3", "DEGIRMEN_3")]
    [InlineData("Kırıcı", "KIRICI")]
    [InlineData("  Öğütücü (yeni) ", "OGUTUCU_YENI")]
    [InlineData("İkinci Şütte", "IKINCI_SUTTE")]
    public void Code_is_created_from_turkish_names(string name, string code) => Assert.Equal(code, ConfigurationService.CreateCode(name));

    [Fact]
    public async Task New_machine_goes_last_and_can_be_moved()
    {
        var (m, _) = await AddMachineAsync();
        Assert.Equal((8, "DEGIRMEN_3"), (m.SortOrder, m.Code));
        await _service.MoveMachineAsync(m.Id, -1, Ct);
        Assert.Equal(["Değirmen 3", "Mikronize"], (await _store.GetMachinesAsync(Ct)).TakeLast(2).Select(x => x.Name));
        Assert.Equal(8, (await new MonitorStore(_factory).GetActiveMachinesAsync(Ct)).Count);
    }

    [Fact]
    public async Task Duplicates_are_rejected()
    {
        Assert.Contains("zaten var", await _service.SaveMachineAsync(new Machine { Name = "KIRICI", Code = "BASKA" }, Ct));
        Assert.Contains("kullanılıyor", await _service.SaveMachineAsync(new Machine { Name = "Yeni", Code = "KIRICI" }, Ct));
        var (_, c) = await AddMachineAsync();
        Assert.Null(await _service.SaveTagAsync(new PlcTag { ConnectionId = c.Id, Name = "Fan", Address = "m10", DataType = TagDataType.Bool }, Ct));
        Assert.Contains("zaten var", await _service.SaveTagAsync(new PlcTag { ConnectionId = c.Id, Name = "fan", Address = "M11", DataType = TagDataType.Bool }, Ct));
    }

    [Theory]
    [InlineData("D99999", TagDataType.Int32, "geçerli bir adres değil")]
    [InlineData("M10", TagDataType.Int16, "Bool")]
    [InlineData("", TagDataType.Int16, "PLC adresi")]
    public async Task Bad_tags_are_rejected(string address, TagDataType type, string expected)
    {
        var (_, c) = await AddMachineAsync();
        Assert.Contains(expected, await _service.SaveTagAsync(new PlcTag { ConnectionId = c.Id, Name = "X", Address = address, DataType = type }, Ct));
    }

    [Fact]
    public async Task Production_tag_is_stored_separately_from_running_tag()
    {
        var (m, c) = await AddMachineAsync();
        var running = new PlcTag { ConnectionId = c.Id, Name = "Çalışıyor", Address = "M100", DataType = TagDataType.Bool };
        var ton = new PlcTag { ConnectionId = c.Id, Name = "Ton", Address = "D100", DataType = TagDataType.UInt16 };
        Assert.Null(await _service.SaveTagAsync(running, Ct));
        Assert.Null(await _service.SaveTagAsync(ton, Ct));
        await _store.SetRunningTagAsync(m.Id, running.Id, Ct);
        Assert.Null(await _store.GetProductionTagAsync(m.Id, Ct));

        await _store.SetProductionTagAsync(m.Id, ton.Id, Ct);
        Assert.Equal(ton.Id, await _store.GetProductionTagAsync(m.Id, Ct));
        Assert.Equal(running.Id, await _store.GetRunningTagAsync(m.Id, Ct));

        await _store.SetProductionTagAsync(m.Id, null, Ct);
        Assert.Null(await _store.GetProductionTagAsync(m.Id, Ct));
        Assert.Equal(running.Id, await _store.GetRunningTagAsync(m.Id, Ct));
    }

    [Fact]
    public async Task Machine_tags_reach_the_dashboard_store()
    {
        var (m, c) = await AddMachineAsync();
        var tag = new PlcTag { ConnectionId = c.Id, Name = "Çalışıyor", Address = "M100", DataType = TagDataType.Bool };
        Assert.Null(await _service.SaveTagAsync(tag, Ct));
        await _store.SetRunningTagAsync(m.Id, tag.Id, Ct);
        Assert.Equal(tag.Id, await _store.GetRunningTagAsync(m.Id, Ct));
        var value = Assert.Single(await new MonitorStore(_factory).GetMachineTagsAsync(Ct));
        Assert.Equal((m.Id, true), (value.MachineId, value.IsRunningTag));
        Assert.Contains((await new CollectorStore(_factory).GetConfigurationAsync(Ct)).Bindings, b => b.Tag.Id == tag.Id);
    }

    [Fact]
    public async Task Mapping_creates_updates_and_removes_tags()
    {
        var (m, _) = await AddMachineAsync();
        MappingInput In(EnergyMetric metric, string? address) => new(MetricCatalog.Energy.Single(x => x.Energy == metric), address);

        Assert.Null(await _service.SaveMappingsAsync(m, gas: false, [In(EnergyMetric.Total, "d21036"), In(EnergyMetric.Today, "D21336"), In(EnergyMetric.RunningByCurrent, "M18")], Ct));
        var total = (await _store.GetEnergyMappingsAsync(m.Id, Ct)).Single(x => x.Metric == EnergyMetric.Total).Tag!;
        Assert.Equal(("D21036", 0.001, "kWh", TagVerification.Unverified), (total.Address, total.Scale, total.Unit, total.Verification));

        Assert.Null(await _service.SaveMappingsAsync(m, gas: false, [In(EnergyMetric.Total, "D21040"), In(EnergyMetric.Today, null), In(EnergyMetric.RunningByCurrent, "M18")], Ct));
        var after = await _store.GetEnergyMappingsAsync(m.Id, Ct);
        Assert.Equal(2, after.Count);
        var changed = after.Single(x => x.Metric == EnergyMetric.Total).Tag!;
        Assert.Equal((total.Id, "D21040"), (changed.Id, changed.Address));
        Assert.False((await _store.GetTagsAsync(Ct)).Single(t => t.Name == "DEGIRMEN_3.Energy.Today").IsActive);

        // Kaldırılan ölçüm yeniden girilince eski tag kullanılır, ad çakışması olmaz.
        Assert.Null(await _service.SaveMappingsAsync(m, gas: false, [In(EnergyMetric.Today, "D21336")], Ct));
        Assert.True((await _store.GetTagsAsync(Ct)).Single(t => t.Name == "DEGIRMEN_3.Energy.Today").IsActive);
    }

    [Fact]
    public async Task Saving_unchanged_mapping_keeps_everything()
    {
        var machine = (await _store.GetMachinesAsync(Ct)).Single(m => m.Code == "FELDSPAT");
        var before = await _store.GetEnergyMappingsAsync(machine.Id, Ct);
        var inputs = MetricCatalog.Energy.Select(x => new MappingInput(x, before.FirstOrDefault(b => b.Metric == x.Energy)?.Tag!.Address)).ToList();
        Assert.Null(await _service.SaveMappingsAsync(machine, gas: false, inputs, Ct));
        var after = await _store.GetEnergyMappingsAsync(machine.Id, Ct);
        Assert.Equal(before.Select(b => (b.Metric, b.TagId, b.Tag!.Verification)).Order(), after.Select(b => (b.Metric, b.TagId, b.Tag!.Verification)).Order());
        Assert.Equal(181, (await _store.GetTagsAsync(Ct)).Count);
    }

    [Fact]
    public async Task Mapping_checks_addresses_and_controls_gas_display()
    {
        var m = (await _store.GetMachinesAsync(Ct)).Single(x => x.Code == "KIRICI");
        var (total, bit) = (MetricCatalog.Energy.Single(x => x.Energy == EnergyMetric.Total), MetricCatalog.Energy.Single(x => x.Energy == EnergyMetric.RunningByCurrent));
        Assert.Contains("register", await _service.SaveMappingsAsync(m, false, [new(total, "M5")], Ct));
        Assert.Contains("bit", await _service.SaveMappingsAsync(m, false, [new(bit, "D5")], Ct));
        Assert.Contains("iki ölçümde", await _service.SaveMappingsAsync(m, true, [new(MetricCatalog.Gas[0], "D20014"), new(MetricCatalog.Gas[1], "D20014")], Ct));

        Assert.Null(await _service.SaveMappingsAsync(m, true, [new(MetricCatalog.Gas[0], "D20014")], Ct));
        Assert.True((await _store.GetMachinesAsync(Ct)).Single(x => x.Id == m.Id).HasGasMeter);
        Assert.Null(await _service.SaveMappingsAsync(m, true, [new(MetricCatalog.Gas[0], " ")], Ct));
        Assert.False((await _store.GetMachinesAsync(Ct)).Single(x => x.Id == m.Id).HasGasMeter);
    }

    [Fact]
    public async Task Measurement_can_come_from_the_machines_own_siemens_plc()
    {
        var (m, _) = await AddMachineAsync();
        var plc = new PlcConnection { Name = "S7", Role = ConnectionRole.Machine, MachineId = m.Id, Family = PlcFamily.SiemensS7, Port = 102, IpAddress = "10.0.0.8" };
        Assert.Null(await _service.SaveConnectionAsync(plc, Ct));
        Assert.Equal(PlcProtocol.S7, plc.Protocol);
        var (power, total) = (MetricCatalog.Energy.Single(x => x.Energy == EnergyMetric.ActivePower), MetricCatalog.Energy.Single(x => x.Energy == EnergyMetric.Total));
        Assert.Null(await _service.SaveMappingsAsync(m, false, [new(power, "D500"), new(total, "D21036")], Ct));
        var before = (await _store.GetEnergyMappingsAsync(m.Id, Ct)).Single(x => x.Metric == EnergyMetric.ActivePower).Tag!;

        Assert.Contains("32 bit", await _service.SaveMappingsAsync(m, false, [new(power, "DB10.DBW4", plc.Id, TagDataType.Float32, 1)], Ct));
        Assert.Null(await _service.SaveMappingsAsync(m, false, [new(power, "db10.dbd4", plc.Id, TagDataType.Float32, 1), new(total, "D21036")], Ct));
        var rows = await _store.GetEnergyMappingsAsync(m.Id, Ct);
        var after = rows.Single(x => x.Metric == EnergyMetric.ActivePower).Tag!;
        Assert.Equal((before.Id, plc.Id, "DB10.DBD4", TagDataType.Float32, 1d, WordOrder.HighWordFirst),
            (after.Id, after.ConnectionId, after.Address, after.DataType, after.Scale, after.WordOrder));
        Assert.Equal(before.ConnectionId, rows.Single(x => x.Metric == EnergyMetric.Total).Tag!.ConnectionId);
    }

    [Fact]
    public async Task Example_machine_plc_is_present_but_not_read()
    {
        var plc = Assert.Single(await _store.GetConnectionsAsync(Ct), c => c.Role == ConnectionRole.Machine);
        Assert.Equal((PlcFamily.SiemensS7, 102, false, "LOESCHE"), (plc.Family, plc.Port, plc.IsEnabled, plc.Machine!.Code));
    }

    [Fact]
    public async Task Delete_is_allowed_only_without_history()
    {
        var (m, c) = await AddMachineAsync();
        PlcTag New(string name, string address) => new() { ConnectionId = c.Id, Name = name, Address = address, DataType = TagDataType.Bool };
        var (a, b) = (New("A", "M1"), New("B", "M2"));
        await _service.SaveTagAsync(a, Ct);
        await _service.SaveTagAsync(b, Ct);
        await _store.SetRunningTagAsync(m.Id, a.Id, Ct);
        await new CollectorStore(_factory).WriteLiveAsync([new LiveValue { TagId = a.Id, Value = 1, Quality = DataQuality.Good, ReadAtUtc = DateTime.UtcNow }], Ct);
        Assert.True(await _store.DeleteTagAsync(a.Id, Ct));
        Assert.Null(await _store.GetRunningTagAsync(m.Id, Ct));

        await using (var db = _factory.CreateDbContext())
        {
            db.TagSamples.Add(new TagSample { TagId = b.Id, TimestampUtc = DateTime.UtcNow, Value = 1, Quality = DataQuality.Good });
            await db.SaveChangesAsync(Ct);
        }
        Assert.False(await _store.DeleteTagAsync(b.Id, Ct));
        Assert.False(await _store.DeleteConnectionAsync(c.Id, Ct));

        await using (var db = _factory.CreateDbContext()) await db.TagSamples.ExecuteDeleteAsync(Ct);
        await new CollectorStore(_factory).AddEventAsync(c.Id, CommunicationEventType.Connected, null, Ct);
        Assert.True(await _store.DeleteConnectionAsync(c.Id, Ct));
        Assert.DoesNotContain(await _store.GetConnectionsAsync(Ct), x => x.Id == c.Id);
        Assert.Equal(181, (await _store.GetTagsAsync(Ct)).Count);
    }
}
