using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Application.Screens;

public readonly record struct TrendPoint(DateTime TimeUtc, double Value);

/// <summary>Trend göstergelerinin bellekteki geçmişi. Kalıcı kayıt Faz 7'de eklenecek; program kapanınca silinir.</summary>
public sealed class TrendHistory
{
    public static readonly TimeSpan Length = TimeSpan.FromHours(4);

    private readonly Dictionary<int, List<TrendPoint>> _points = [];
    private readonly Lock _gate = new();

    /// <summary>Yalnızca geçerli okumalar eklenir; kopukluk grafikte boşluk olarak kalır.</summary>
    public void Record(int tagId, Reading reading)
    {
        if (reading is not { IsValid: true, Value: { } value, ReadAtUtc: { } time }) return;
        lock (_gate)
        {
            if (!_points.TryGetValue(tagId, out var list)) _points[tagId] = list = [];
            if (list.Count > 0 && time <= list[^1].TimeUtc) return;
            list.Add(new(time, value));
            if (list[0].TimeUtc < time - Length - TimeSpan.FromMinutes(10)) list.RemoveAll(p => p.TimeUtc < time - Length);
        }
    }

    public IReadOnlyList<TrendPoint> Get(int tagId, DateTime sinceUtc)
    {
        lock (_gate) return _points.TryGetValue(tagId, out var list) ? [.. list.SkipWhile(p => p.TimeUtc < sinceUtc)] : [];
    }
}
