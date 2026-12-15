using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Entities;

/// <summary>
/// Bir makinenin bir dönemdeki toplamı. Dönem sınırları fabrika yerel saatine göre hesaplanır, UTC saklanır.
/// </summary>
public abstract class AggregateBase
{
    public long Id { get; set; }
    public int MachineId { get; set; }
    public Machine? Machine { get; set; }
    public AggregateMetric Metric { get; set; }
    public AggregateSource Source { get; set; }
    public DateTime PeriodStartUtc { get; set; }
    public DateTime PeriodEndUtc { get; set; }
    public double Value { get; set; }
    /// <summary>Dönemin geçerli veriyle kaplanan yüzdesi; 100'den küçükse rapor eksik veri uyarısı verir.</summary>
    public double CoveragePercent { get; set; }
    public bool IsSimulated { get; set; }
}

public class HourlyAggregate : AggregateBase;

public class DailyAggregate : AggregateBase;

public class WeeklyAggregate : AggregateBase;

public class MonthlyAggregate : AggregateBase;

public class ShiftAggregate : AggregateBase
{
    public int ShiftDefinitionId { get; set; }
    public ShiftDefinition? ShiftDefinition { get; set; }
}
