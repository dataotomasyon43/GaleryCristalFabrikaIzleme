namespace FactoryMonitor.Core.Models;

public enum AggregateLevel { Hour, Day }

/// <summary>Bir makinenin bir saatlik veya günlük özeti. Zaman UTC'dir.</summary>
public sealed record AggregateRow(int MachineId, DateTime PeriodStartUtc, DateTime PeriodEndUtc, double Value, double CoveragePercent);
