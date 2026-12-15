using FactoryMonitor.Application.Validators;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Infrastructure.Database;

namespace FactoryMonitor.UnitTests;

/// <summary>Register haritasının PLC programındaki adres düzenine uyduğunu denetler.</summary>
public class SeedConfigTests
{
    private static readonly SeedConfig Config = ConfigurationSeeder.Read(ConfigurationSeeder.DefaultPath);

    private static string Address(string? machine, SeedKind kind, string metric) =>
        Config.Tags.Single(t => t.Machine == machine && t.Kind == kind && t.Metric == metric).Address;

    [Theory]
    [InlineData("FELDSPAT", SeedKind.Energy, "Total", "D21000")]
    [InlineData("KIRICI", SeedKind.Energy, "Today", "D21328")]
    [InlineData("MIKRONIZE", SeedKind.Energy, "PreviousMonth", "D21732")]
    [InlineData("MIKRONIZE", SeedKind.Energy, "RunningByCurrent", "M16")]
    [InlineData("KIRICI", SeedKind.Energy, "CurrentL3", "D1046")]
    [InlineData("KURUTMA", SeedKind.Gas, "PreviousDay", "D20808")]
    [InlineData(null, SeedKind.Energy, "Today", "D154")]
    [InlineData(null, SeedKind.Gas, "Today", "D54")]
    public void Address_matches_plc_program(string? machine, SeedKind kind, string metric, string address) =>
        Assert.Equal(address, Address(machine, kind, metric));

    [Fact]
    public void Addresses_and_metrics_are_unique()
    {
        Assert.Equal(Config.Tags.Count, Config.Tags.Select(t => t.Address).Distinct().Count());
        Assert.Equal(Config.Tags.Count, Config.Tags.Select(t => (t.Machine, t.Kind, t.Metric)).Distinct().Count());
    }

    [Fact]
    public void Every_metric_name_is_known() => Assert.All(Config.Tags, t =>
    {
        if (t.Kind == SeedKind.Gas) Enum.Parse<GasMetric>(t.Metric); else Enum.Parse<EnergyMetric>(t.Metric);
    });

    [Fact]
    public void Gas_tags_exist_only_for_machines_with_a_meter()
    {
        var withMeter = Config.Machines.Where(m => m.HasGasMeter).Select(m => m.Code).Order();
        Assert.Equal(withMeter, Config.Tags.Where(t => t.Kind == SeedKind.Gas && t.Machine != null).Select(t => t.Machine!).Distinct().Order());
    }

    [Fact]
    public void Machines_pass_validation() => Assert.All(Config.Machines,
        m => Assert.True(new MachineValidator().Validate(new Machine { Name = m.Name, Code = m.Code }).IsValid));

    [Fact]
    public void Connection_cannot_be_enabled_without_ip()
    {
        var c = new PlcConnection { Name = "x", Role = ConnectionRole.Energy, IsEnabled = true };
        Assert.False(new PlcConnectionValidator().Validate(c).IsValid);
        c.IpAddress = "192.168.1.10";
        Assert.True(new PlcConnectionValidator().Validate(c).IsValid);
    }
}
