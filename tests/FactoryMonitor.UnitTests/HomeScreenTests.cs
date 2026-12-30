using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.UnitTests;

public sealed class HomeScreenTests
{
    private static readonly string[] Charts = [HomeScreen.Last24hChart, HomeScreen.TodayByMachineChart];
    private static readonly string[] MigratedCards = [HomeLayout.RunningId, HomeLayout.PowerId, HomeLayout.GasTodayId, HomeLayout.ElectricityMonthId];

    private static IReadOnlyList<string> Cards(IEnumerable<ScreenItem> items) =>
        [.. items.Where(i => i.Type == WidgetCatalog.HomeKpi).OrderBy(i => i.X).Select(i => i.Text(WidgetKeys.Card) ?? "")];

    [Fact]
    public void Default_home_contains_all_current_cards_machines_and_charts()
    {
        var items = HomeScreen.CreateDefault(HomeLayout.Default);

        Assert.Equal(HomeLayout.Catalog.Select(c => c.Id), Cards(items));
        Assert.Single(items, i => i.Type == WidgetCatalog.HomeMachines);
        Assert.Equal(Charts, items.Where(i => i.Type == WidgetCatalog.HomeChart).OrderBy(i => i.X).Select(i => i.Text(WidgetKeys.Chart) ?? ""));
        Assert.All(items, i => Assert.NotNull(WidgetCatalog.Find(i.Type)));
        // Her şey tasarım alanının içinde ve üst üste binmeden.
        Assert.All(items, i => Assert.True(i.X >= 0 && i.Y >= 0 && i.Right <= 1600 && i.Bottom <= 900 && i.Width > 0 && i.Height > 0));
        for (var a = 0; a < items.Count; a++)
            for (var b = a + 1; b < items.Count; b++)
                Assert.False(items[a].X < items[b].Right && items[b].X < items[a].Right && items[a].Y < items[b].Bottom && items[b].Y < items[a].Bottom,
                    $"{items[a].Type} ile {items[b].Type} üst üste");
    }

    [Fact]
    public void Default_home_follows_old_card_settings()
    {
        var layout = HomeLayout.Parse("running:1,gasMonth:0,power:1,electricityToday:0,gasToday:1,electricityMonth:1");

        var items = HomeScreen.CreateDefault(layout);

        Assert.Equal(MigratedCards, Cards(items));
    }

    [Fact]
    public void Default_home_without_cards_still_has_machines_and_charts()
    {
        var layout = new HomeLayout([.. HomeLayout.Catalog.Select(c => new HomeCardSetting(c.Id, false))]);

        var items = HomeScreen.CreateDefault(layout);

        Assert.Empty(Cards(items));
        Assert.Single(items, i => i.Type == WidgetCatalog.HomeMachines);
        Assert.Equal(2, items.Count(i => i.Type == WidgetCatalog.HomeChart));
    }

    [Fact]
    public void Saved_home_round_trips()
    {
        var group = Guid.NewGuid();
        IReadOnlyList<ScreenItem> items =
        [
            new ScreenItem { Type = WidgetCatalog.HomeKpi, X = 10, Y = 20, Width = 250, Height = 110, IsLocked = true }.With(WidgetKeys.Card, HomeLayout.GasTodayId),
            new ScreenItem { Type = WidgetCatalog.HomeMachine, X = 300, Y = 20, Width = 330, Height = 220, GroupId = group }.With(WidgetKeys.Machine, "7"),
            new ScreenItem { Type = WidgetCatalog.Value, TagId = 42, X = 640.5, Y = 20, Width = 240, Height = 110 }.With(WidgetKeys.Title, "Fabrika gücü"),
            new ScreenItem { Type = WidgetCatalog.HomeChart, X = 10, Y = 500, Width = 768, Height = 300 }.With(WidgetKeys.Chart, HomeScreen.TodayByMachineChart),
        ];

        var loaded = HomeScreen.Parse(HomeScreen.Serialize(items));

        Assert.NotNull(loaded);
        Assert.Equal(items.Count, loaded.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var (a, b) = (items[i], loaded[i]);
            Assert.Equal((a.Type, a.TagId, a.X, a.Y, a.Width, a.Height, a.IsLocked, a.GroupId), (b.Type, b.TagId, b.X, b.Y, b.Width, b.Height, b.IsLocked, b.GroupId));
            Assert.Equal(a.Properties.OrderBy(p => p.Key), b.Properties.OrderBy(p => p.Key));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bozuk")]
    [InlineData("{\"a\":1}")]
    public void Empty_or_broken_text_gives_null(string? text) => Assert.Null(HomeScreen.Parse(text));

    [Fact]
    public void Home_palette_is_separate_from_machine_palette()
    {
        var home = WidgetCatalog.Definitions.Where(WidgetCatalog.IsForHome).Select(d => d.Type).ToList();
        var machine = WidgetCatalog.Definitions.Where(WidgetCatalog.IsForMachine).Select(d => d.Type).ToList();

        Assert.Contains(WidgetCatalog.HomeKpi, home);
        Assert.Contains(WidgetCatalog.HomeChart, home);
        Assert.Contains(WidgetCatalog.HomeMachine, home);
        Assert.Contains(WidgetCatalog.Label, home);
        Assert.DoesNotContain(WidgetCatalog.HomeKpi, machine);
        Assert.DoesNotContain(WidgetCatalog.Motor, home);
    }
}
