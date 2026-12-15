namespace FactoryMonitor.Core.Entities;

public class BrandAsset
{
    public required string Key { get; set; }
    public required byte[] Data { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>
/// Arayüzün servisten istediği tek seferlik okuma. Arayüz PLC'ye bağlanmaz; isteği yazar, servis yanıtlar.
/// </summary>
public class CollectorCommand
{
    public long Id { get; set; }
    public required string RequestJson { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? ResultJson { get; set; }
}
