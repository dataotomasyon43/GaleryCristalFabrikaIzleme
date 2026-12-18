using System.Windows.Media;
using FactoryMonitor.Application.Screens;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.Designer;

/// <summary>Ekranın çizilmesi için gereken canlı veriler.</summary>
/// <param name="Home">Yalnız ana sayfa çizilirken dolu.</param>
public sealed record ScreenData(
    IReadOnlyDictionary<int, Reading> Readings, IReadOnlyDictionary<int, ScreenTag> Tags, MachineSnapshot? Machine,
    TrendHistory? Trends, IReadOnlyDictionary<int, ImageSource> Images, HomeData? Home = null)
{
    public static ScreenData Empty { get; } = new(new Dictionary<int, Reading>(), new Dictionary<int, ScreenTag>(), null, null, new Dictionary<int, ImageSource>());

    public ScreenData AsStale() => this with
    {
        Readings = Readings.ToDictionary(r => r.Key, r => r.Value.AsStale()), Machine = Machine?.AsStale(), Home = Home?.AsStale(),
    };
}
