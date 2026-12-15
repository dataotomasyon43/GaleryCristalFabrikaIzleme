using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Entities;

public class AuditLog
{
    public long Id { get; set; }
    public DateTime TimestampUtc { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }
    public required string Action { get; set; }
    public string? Target { get; set; }
    public string? DetailJson { get; set; }
}

public class BackupHistory
{
    public int Id { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public BackupOutcome Outcome { get; set; }
    public string? FilePath { get; set; }
    public long? SizeBytes { get; set; }
    public string? Error { get; set; }
}

/// <summary>Arka plan servisinin yaşam sinyali.</summary>
public class CollectorStatus
{
    public required string ServiceName { get; set; }
    public required string HostName { get; set; }
    public required string Version { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime HeartbeatAtUtc { get; set; }
}

public class DataQualityEvent
{
    public long Id { get; set; }
    public int TagId { get; set; }
    public PlcTag? Tag { get; set; }
    public DateTime TimestampUtc { get; set; }
    public DataQuality Quality { get; set; }
    public string? Detail { get; set; }
}
