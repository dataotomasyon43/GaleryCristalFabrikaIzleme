using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Models;

public sealed record MachineInfo(int Id, string Name, string Code, string Icon, bool HasGasMeter, bool HasMachineConnection);

public sealed record MachineSnapshot(
    MachineInfo Machine,
    MachineRunState RunState,
    DataQuality MachineLink,
    DataQuality EnergyLink,
    IReadOnlyDictionary<EnergyMetric, Reading> Energy,
    IReadOnlyDictionary<GasMetric, Reading> Gas)
{
    public Reading this[EnergyMetric m] => Energy.GetValueOrDefault(m, Reading.None);
    public Reading this[GasMetric m] => Gas.GetValueOrDefault(m, Reading.None);

    public bool HasSimulatedData => Energy.Values.Any(r => r.IsSimulated) || Gas.Values.Any(r => r.IsSimulated);

    /// <summary>Veritabanına ulaşılamadığında son değerler ekranda geçerliymiş gibi kalmasın diye kullanılır.</summary>
    public MachineSnapshot AsStale() => this with
    {
        RunState = MachineRunState.Unknown,
        EnergyLink = EnergyLink == DataQuality.Good ? DataQuality.Stale : EnergyLink,
        Energy = Energy.ToDictionary(x => x.Key, x => x.Value.AsStale()),
        Gas = Gas.ToDictionary(x => x.Key, x => x.Value.AsStale()),
    };

    public DateTime? LastReadUtc => Energy.Values.Concat(Gas.Values).Max(r => r.ReadAtUtc);
}

public sealed record FactorySnapshot(
    IReadOnlyList<MachineSnapshot> Machines,
    IReadOnlyDictionary<EnergyMetric, Reading> EnergyTotals,
    IReadOnlyDictionary<GasMetric, Reading> GasTotals,
    DateTime? CollectorHeartbeatUtc,
    bool IsCollectorAlive)
{
    public FactorySnapshot AsStale() => this with
    {
        Machines = [.. Machines.Select(m => m.AsStale())],
        EnergyTotals = EnergyTotals.ToDictionary(x => x.Key, x => x.Value.AsStale()),
        GasTotals = GasTotals.ToDictionary(x => x.Key, x => x.Value.AsStale()),
        IsCollectorAlive = false,
    };

    public bool HasSimulatedData => Machines.Any(m => m.HasSimulatedData)
        || EnergyTotals.Values.Any(r => r.IsSimulated) || GasTotals.Values.Any(r => r.IsSimulated);
}

public sealed record TagRow(
    string Owner, string Name, string Address, TagDataType DataType, double Scale, string? Unit,
    TagVerification Verification, string? Description);
