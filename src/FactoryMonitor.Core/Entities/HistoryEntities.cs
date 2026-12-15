using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Entities;

/// <summary>Tag'in son değeri. Toplayıcı servis yazar, arayüz yalnızca okur.</summary>
public class LiveValue
{
    public int TagId { get; set; }
    public PlcTag? Tag { get; set; }
    public double? Value { get; set; }
    public DataQuality Quality { get; set; }
    /// <summary>Son BAŞARILI okuma zamanı; hata durumunda ilerletilmez.</summary>
    public DateTime? ReadAtUtc { get; set; }
    /// <summary>Gerçek PLC yerine simülatörden geldi. Arayüz bunu açıkça göstermek zorundadır.</summary>
    public bool IsSimulated { get; set; }
}

public class TagSample
{
    public int TagId { get; set; }
    public PlcTag? Tag { get; set; }
    public DateTime TimestampUtc { get; set; }
    public double? Value { get; set; }
    public DataQuality Quality { get; set; }
    public bool IsSimulated { get; set; }
}

public class EnergySample
{
    public int MachineId { get; set; }
    public Machine? Machine { get; set; }
    public DateTime TimestampUtc { get; set; }
    /// <summary>Kümülatif sayaç (kWh).</summary>
    public double? TotalKwh { get; set; }
    public double? PowerKw { get; set; }
    public double? CurrentAverage { get; set; }
    public DataQuality Quality { get; set; }
    public bool IsSimulated { get; set; }
}

public class GasSample
{
    public int MachineId { get; set; }
    public Machine? Machine { get; set; }
    public DateTime TimestampUtc { get; set; }
    /// <summary>Kümülatif sayaç (m³).</summary>
    public double? TotalM3 { get; set; }
    public DataQuality Quality { get; set; }
    public bool IsSimulated { get; set; }
}

public class ProductionSample
{
    public int MachineId { get; set; }
    public Machine? Machine { get; set; }
    public DateTime TimestampUtc { get; set; }
    public double? TotalTon { get; set; }
    public double? TonPerHour { get; set; }
    public DataQuality Quality { get; set; }
    public bool IsSimulated { get; set; }
}

public class MachineEvent
{
    public long Id { get; set; }
    public int MachineId { get; set; }
    public Machine? Machine { get; set; }
    public DateTime TimestampUtc { get; set; }
    public MachineEventType Type { get; set; }
    public bool IsSimulated { get; set; }
}

public class AlarmEvent
{
    public long Id { get; set; }
    public int? AlarmDefinitionId { get; set; }
    public AlarmDefinition? AlarmDefinition { get; set; }
    public int? MachineId { get; set; }
    public Machine? Machine { get; set; }
    public Severity Severity { get; set; }
    public required string Message { get; set; }
    public double? Value { get; set; }
    public DateTime RaisedAtUtc { get; set; }
    public DateTime? ClearedAtUtc { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public int? AcknowledgedByUserId { get; set; }
    public User? AcknowledgedByUser { get; set; }
    public bool IsSimulated { get; set; }
}

public class CommunicationEvent
{
    public long Id { get; set; }
    public int ConnectionId { get; set; }
    public PlcConnection? Connection { get; set; }
    public DateTime TimestampUtc { get; set; }
    public CommunicationEventType Type { get; set; }
    public string? Detail { get; set; }
}
