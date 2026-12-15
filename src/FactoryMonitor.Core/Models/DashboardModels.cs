using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Models;

public sealed record MachineInfo(int Id, string Name, string Code, string Icon, bool HasGasMeter, bool HasMachineConnection);

public sealed record ProcessValue(string Name, bool IsBit, Reading Reading);

public sealed record MachineSnapshot(
    MachineInfo Machine,
    MachineRunState RunState,
    DataQuality MachineLink,
    DataQuality EnergyLink,
    IReadOnlyDictionary<EnergyMetric, Reading> Energy,
    IReadOnlyDictionary<GasMetric, Reading> Gas,
    IReadOnlyList<ProcessValue> Process)
{
    public Reading this[EnergyMetric m] => Energy.GetValueOrDefault(m, Reading.None);
    public Reading this[GasMetric m] => Gas.GetValueOrDefault(m, Reading.None);

    public bool HasSimulatedData => Energy.Values.Any(r => r.IsSimulated) || Gas.Values.Any(r => r.IsSimulated) || Process.Any(p => p.Reading.IsSimulated);

    /// <summary>Veritabanına ulaşılamadığında son değerler ekranda geçerliymiş gibi kalmasın diye kullanılır.</summary>
    public MachineSnapshot AsStale() => this with
    {
        RunState = MachineRunState.Unknown,
        EnergyLink = EnergyLink == DataQuality.Good ? DataQuality.Stale : EnergyLink,
        MachineLink = MachineLink == DataQuality.Good ? DataQuality.Stale : MachineLink,
        Process = [.. Process.Select(p => p with { Reading = p.Reading.AsStale() })],
        Energy = Energy.ToDictionary(x => x.Key, x => x.Value.AsStale()),
        Gas = Gas.ToDictionary(x => x.Key, x => x.Value.AsStale()),
    };

    public DateTime? LastReadUtc => Energy.Values.Concat(Gas.Values).Concat(Process.Select(p => p.Reading)).Max(r => r.ReadAtUtc);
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
