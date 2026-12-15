using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Models;

public sealed record TagBinding(PlcTag Tag, int? MachineId, EnergyMetric? Energy, GasMetric? Gas);

public sealed record CollectorConfiguration(
    bool SimulationEnabled, IReadOnlyList<PlcConnection> Connections, IReadOnlyList<TagBinding> Bindings, string Signature);

/// <summary>Salt okunur deneme okuması; henüz kaydedilmemiş bağlantı bilgisiyle de yapılabilir.</summary>
public sealed record RawReadRequest(string IpAddress, int Port, byte UnitId, PlcFamily Family, int TimeoutMs, string Address, int Count = 2);

/// <summary>Registers: PLC'den gelen ham word'ler. Bit adresinde tek eleman vardır (0/1).</summary>
public sealed record RawReadResult(bool Success, string? Error, bool IsBit, IReadOnlyList<ushort> Registers);
