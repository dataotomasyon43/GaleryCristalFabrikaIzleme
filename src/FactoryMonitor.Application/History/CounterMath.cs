using FactoryMonitor.Core.Time;

namespace FactoryMonitor.Application.History;

/// <summary>Kümülatif sayaçtan alınan bir örnek. Value null ise örnek geçersizdir (bayat, kötü kalite, boş).</summary>
public readonly record struct CounterSample(DateTime TimeUtc, double? Value, bool IsSimulated = false);

/// <param name="Value">Dönem tüketimi.</param>
/// <param name="Coverage">0-1: geçerli örnek bulunan dakika / dönemdeki dakika.</param>
public readonly record struct CounterResult(double Value, double Coverage);

/// <summary>Sayaç farkından tüketim hesabı. Saf fonksiyon; veritabanı bilmez.</summary>
public static class CounterMath
{
    /// <summary>Sayaç sıfırlanmış sayılması için yeni değerin önceki değere oranı üst sınırı.</summary>
    public const double ResetRatio = 0.05;

    /// <summary>
    /// Tüketim = ardışık geçerli ve aynı türden (gerçek/simüle) örnekler arasındaki pozitif farkların toplamı.
    /// Negatif fark sayaç sıfırlanması ya da Int32 taşmasıdır: yeni değer önceki değerin %5'inden küçükse
    /// yeni değer tüketim sayılır, değilse o adım yok sayılır.
    /// Sıralı listeye dönemden önceki son örnek de dahil edilmelidir (başlangıç noktası).
    /// Kapsama yalnızca dönem içindeki [Start, End) örneklerden hesaplanır.
    /// </summary>
    public static CounterResult Compute(Period period, IEnumerable<CounterSample> samples)
    {
        double total = 0;
        CounterSample? prev = null;
        var minutes = new HashSet<long>();

        foreach (var s in samples.OrderBy(x => x.TimeUtc))
        {
            if (s.Value is not { } v || double.IsNaN(v) || double.IsInfinity(v)) continue;
            if (s.TimeUtc >= period.EndUtc) continue;
            if (s.TimeUtc >= period.StartUtc) minutes.Add(s.TimeUtc.Ticks / TimeSpan.TicksPerMinute);

            if (prev is { } p && p.IsSimulated == s.IsSimulated)
            {
                var diff = v - p.Value!.Value;
                if (diff > 0) total += diff;
                else if (diff < 0 && v < p.Value.Value * ResetRatio) total += v;
            }
            prev = s;
        }

        var periodMinutes = (period.EndUtc - period.StartUtc).TotalMinutes;
        var coverage = periodMinutes <= 0 ? 0 : Math.Min(1, minutes.Count / periodMinutes);
        return new CounterResult(total, coverage);
    }
}
