using System.Collections.Immutable;
using System.Text.Json;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Screens;

public sealed record HomeChartData(IReadOnlyList<string> Labels, IReadOnlyList<double?> Values, string Unit);

/// <summary>Ana sayfa göstergelerinin canlı verisi: KPI'lar, makineler ve geçmiş grafikleri.</summary>
public sealed record HomeData(
    IReadOnlyDictionary<string, Reading> Kpis, string RunningText, IReadOnlyList<MachineSnapshot> Machines, IReadOnlyDictionary<string, HomeChartData> Charts)
{
    public static HomeData Empty { get; } = new(new Dictionary<string, Reading>(), "–", [], new Dictionary<string, HomeChartData>());

    public HomeData AsStale() => this with
    {
        Kpis = Kpis.ToDictionary(k => k.Key, k => k.Value.AsStale()), Machines = [.. Machines.Select(m => m.AsStale())],
    };
}

/// <summary>Ekran tasarımcısında düzenlenen ana sayfa: varsayılan düzen, veri ve saklama biçimi.</summary>
public static class HomeScreen
{
    public const string Last24hChart = "last24h", TodayByMachineChart = "todayByMachine";

    private const double CanvasWidth = 1600, CanvasHeight = 900, Margin = 24, Gap = 16, KpiHeight = 110, ChartHeight = 300;

    public static string CardTitle(string? id) => HomeLayout.Catalog.FirstOrDefault(c => c.Id == id)?.Title ?? "KPI kartı";

    public static string ChartTitle(string? id) => id == TodayByMachineChart ? "Makinelere göre bugün" : "Son 24 saat elektrik";

    /// <summary>Kartın birimi ve ondalığı; ölçümün kendi birimi varsa o kullanılır.</summary>
    public static (string? Unit, int Decimals) CardFormat(string? id) => id switch
    {
        HomeLayout.PowerId => ("kW", 1),
        HomeLayout.ElectricityTodayId or HomeLayout.ElectricityMonthId => ("kWh", 0),
        HomeLayout.GasTodayId or HomeLayout.GasMonthId => ("m³", 0),
        _ => (null, 0),
    };

    public static IReadOnlyDictionary<string, Reading> Kpis(FactorySnapshot s) => new Dictionary<string, Reading>
    {
        [HomeLayout.PowerId] = s.EnergyTotals.GetValueOrDefault(EnergyMetric.ActivePower, Reading.None),
        [HomeLayout.ElectricityTodayId] = s.EnergyTotals.GetValueOrDefault(EnergyMetric.Today, Reading.None),
        [HomeLayout.ElectricityMonthId] = s.EnergyTotals.GetValueOrDefault(EnergyMetric.CurrentMonth, Reading.None),
        [HomeLayout.GasTodayId] = s.GasTotals.GetValueOrDefault(GasMetric.Today, Reading.None),
        [HomeLayout.GasMonthId] = s.GasTotals.GetValueOrDefault(GasMetric.CurrentMonth, Reading.None),
    };

    /// <summary>"3 / 5"; hiçbir makinenin durumu bilinmiyorsa "–".</summary>
    public static string RunningText(FactorySnapshot s) => s.Machines.All(m => m.RunState == MachineRunState.Unknown)
        ? "–" : $"{s.Machines.Count(m => m.RunState == MachineRunState.Running)} / {s.Machines.Count}";

    /// <summary>
    /// Tasarım yayınlanmamışken gösterilen, eski ana sayfanın karşılığı: üstte KPI kartları, ortada makineler, altta iki grafik.
    /// Ayarlardaki eski kart düzeni (gizli kartlar, sıra) korunur.
    /// </summary>
    public static IReadOnlyList<ScreenItem> CreateDefault(HomeLayout layout)
    {
        var items = new List<ScreenItem>();
        var ids = layout.VisibleIds.ToList();
        var width = CanvasWidth - 2 * Margin;
        var y = 20.0;
        if (ids.Count > 0)
        {
            var w = Math.Floor((width - Gap * (ids.Count - 1)) / ids.Count);
            for (var i = 0; i < ids.Count; i++)
            {
                // Son kart kalan boşluğu doldurur; sağ kenar hizalı kalır.
                var x = Margin + i * (w + Gap);
                var last = i == ids.Count - 1 ? Margin + width - x : w;
                items.Add(new ScreenItem { Type = WidgetCatalog.HomeKpi, X = x, Y = y, Width = last, Height = KpiHeight }.With(WidgetKeys.Card, ids[i]));
            }
            y += KpiHeight + 20;
        }
        var chartY = CanvasHeight - 20 - ChartHeight;
        items.Add(new ScreenItem { Type = WidgetCatalog.HomeMachines, X = Margin, Y = y, Width = width, Height = chartY - 20 - y });
        var half = (width - 14) / 2;
        items.Add(new ScreenItem { Type = WidgetCatalog.HomeChart, X = Margin, Y = chartY, Width = half, Height = ChartHeight }.With(WidgetKeys.Chart, Last24hChart));
        items.Add(new ScreenItem { Type = WidgetCatalog.HomeChart, X = Margin + half + 14, Y = chartY, Width = half, Height = ChartHeight }
            .With(WidgetKeys.Chart, TodayByMachineChart));
        return items;
    }

    private sealed record Stored(string Type, int? Tag, double X, double Y, double W, double H, bool Locked, Guid? Group, Dictionary<string, string>? Props);

    public static string Serialize(IReadOnlyList<ScreenItem> items) => JsonSerializer.Serialize(items.Select(i =>
        new Stored(i.Type, i.TagId, i.X, i.Y, i.Width, i.Height, i.IsLocked, i.GroupId, i.Properties.Count == 0 ? null : new Dictionary<string, string>(i.Properties))));

    /// <summary>Boş veya bozuk metin null verir; çağıran varsayılan düzene döner.</summary>
    public static IReadOnlyList<ScreenItem>? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var stored = JsonSerializer.Deserialize<List<Stored>>(text);
            if (stored is null) return null;
            return [.. stored.Where(s => !string.IsNullOrEmpty(s.Type) && double.IsFinite(s.X) && double.IsFinite(s.Y) && s.W > 0 && s.H > 0).Select(s => new ScreenItem
            {
                Type = s.Type, TagId = s.Tag, X = s.X, Y = s.Y, Width = s.W, Height = s.H, IsLocked = s.Locked, GroupId = s.Group,
                Properties = s.Props?.ToImmutableDictionary() ?? ImmutableDictionary<string, string>.Empty,
            })];
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
