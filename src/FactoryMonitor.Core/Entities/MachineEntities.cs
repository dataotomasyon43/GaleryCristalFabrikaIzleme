using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Entities;

public class Machine
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Code { get; set; }
    public string? Description { get; set; }
    public string? Category { get; set; }
    public int SortOrder { get; set; }
    /// <summary>Lucide ikon adı.</summary>
    public string Icon { get; set; } = "Cog";
    public bool HasGasMeter { get; set; }
    /// <summary>Makine silinmez, pasife alınır; geçmiş verisi korunur.</summary>
    public bool IsActive { get; set; } = true;

    public List<PlcConnection> Connections { get; } = [];
    public List<EnergyTagMapping> EnergyMappings { get; } = [];
    public List<GasTagMapping> GasMappings { get; } = [];
    public List<ScreenLayout> Layouts { get; } = [];
}

public class PlcConnection
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public ConnectionRole Role { get; set; }
    /// <summary>Merkezi enerji PLC'si için boştur.</summary>
    public int? MachineId { get; set; }
    public Machine? Machine { get; set; }
    public PlcFamily Family { get; set; }
    public PlcProtocol Protocol { get; set; }
    /// <summary>Sahadan doğrulanana kadar boş kalır; boşken bağlantı etkinleştirilemez.</summary>
    public string? IpAddress { get; set; }
    public int Port { get; set; } = 502;
    /// <summary>Modbus'ta istasyon numarası, Siemens'te slot.</summary>
    public byte UnitId { get; set; } = 1;
    public int TimeoutMs { get; set; } = 1500;
    public int ReconnectDelayMs { get; set; } = 5000;
    public bool IsEnabled { get; set; }

    public List<PlcTag> Tags { get; } = [];

    public string Endpoint => IpAddress is null ? "IP girilmedi" : $"{IpAddress}:{Port}";
}

public class PlcTag
{
    public int Id { get; set; }
    public int ConnectionId { get; set; }
    public PlcConnection? Connection { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    /// <summary>PLC cihaz adresi: D21000, M0, DB10.DBD4 ...</summary>
    public required string Address { get; set; }
    public TagDataType DataType { get; set; }
    public WordOrder WordOrder { get; set; } = WordOrder.LowWordFirst;
    public ByteOrder ByteOrder { get; set; } = ByteOrder.BigEndian;
    public double Scale { get; set; } = 1;
    public double Offset { get; set; }
    public string? Unit { get; set; }
    public int Decimals { get; set; }
    public PollingGroup PollingGroup { get; set; }
    public TagVerification Verification { get; set; }
    public bool IsActive { get; set; } = true;

    public int RegisterCount => DataType switch
    {
        TagDataType.Int32 or TagDataType.UInt32 or TagDataType.Float32 => 2,
        TagDataType.Int64 or TagDataType.Float64 => 4,
        _ => 1,
    };
}

/// <summary>Makine boşsa satır fabrika toplamını gösterir.</summary>
public class EnergyTagMapping
{
    public int Id { get; set; }
    public int? MachineId { get; set; }
    public Machine? Machine { get; set; }
    public EnergyMetric Metric { get; set; }
    public int TagId { get; set; }
    public PlcTag? Tag { get; set; }
}

/// <inheritdoc cref="EnergyTagMapping"/>
public class GasTagMapping
{
    public int Id { get; set; }
    public int? MachineId { get; set; }
    public Machine? Machine { get; set; }
    public GasMetric Metric { get; set; }
    public int TagId { get; set; }
    public PlcTag? Tag { get; set; }
}

/// <summary>Makinenin kendi PLC'sindeki bir tag'in anlamı.</summary>
public class MachineTagMapping
{
    public int Id { get; set; }
    public int MachineId { get; set; }
    public Machine? Machine { get; set; }
    public MachineTagRole Role { get; set; }
    public int TagId { get; set; }
    public PlcTag? Tag { get; set; }
}
