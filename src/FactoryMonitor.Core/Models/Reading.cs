using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Models;

/// <summary>Arayüze giden tek ölçüm: değer, kalite ve zaman birlikte taşınır.</summary>
public sealed record Reading(
    double? Value, DataQuality Quality, DateTime? ReadAtUtc, bool IsSimulated, string? Unit, int Decimals)
{
    public static Reading None { get; } = new(null, DataQuality.NotConfigured, null, false, null, 0);

    /// <summary>Değer yalnızca kalite iyiyse geçerli kabul edilir; eski değer asla güncel gibi kullanılmaz.</summary>
    public bool IsValid => Quality == DataQuality.Good && Value is not null;

    /// <summary>Kaynağa ulaşılamadığında iyi değer "eski" olur; diğer durumlar (tanımsız, kopuk) korunur.</summary>
    public Reading AsStale() => Quality == DataQuality.Good ? this with { Quality = DataQuality.Stale } : this;

    public static Reading Evaluate(
        double? value, DataQuality quality, DateTime? readAtUtc, bool isSimulated,
        string? unit, int decimals, DateTime nowUtc, TimeSpan maxAge)
    {
        if (quality == DataQuality.Good)
        {
            if (value is null || readAtUtc is null || !double.IsFinite(value.Value)) quality = DataQuality.Bad;
            else if (nowUtc - readAtUtc > maxAge) quality = DataQuality.Stale;
        }
        return new Reading(value, quality, readAtUtc, isSimulated, unit, decimals);
    }
}
