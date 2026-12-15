using System.Windows.Media;
using FactoryMonitor.Application.Screens;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Designer;

/// <summary>Ekranın çizilmesi için gereken canlı veriler.</summary>
public sealed record ScreenData(
    IReadOnlyDictionary<int, Reading> Readings, IReadOnlyDictionary<int, ScreenTag> Tags, MachineSnapshot? Machine,
    TrendHistory? Trends, IReadOnlyDictionary<int, ImageSource> Images)
{
    public static ScreenData Empty { get; } = new(new Dictionary<int, Reading>(), new Dictionary<int, ScreenTag>(), null, null, new Dictionary<int, ImageSource>());

    public ScreenData AsStale() => this with { Readings = Readings.ToDictionary(r => r.Key, r => r.Value.AsStale()), Machine = Machine?.AsStale() };
}
