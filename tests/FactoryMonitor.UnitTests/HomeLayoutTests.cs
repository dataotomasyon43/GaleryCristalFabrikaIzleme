using FactoryMonitor.Core.Models;

namespace FactoryMonitor.UnitTests;

public sealed class HomeLayoutTests
{
    private static readonly string[] CurrentCards =
        ["Toplam anlık güç", "Bugün elektrik", "Bugün gaz", "Bu ay elektrik", "Bu ay gaz", "Çalışan makine"];

    [Fact]
    public void Default_equals_current_card_list()
    {
        Assert.Equal(CurrentCards, HomeLayout.Default.Cards.Select(c => HomeLayout.TitleOf(c.Id)));
        Assert.All(HomeLayout.Default.Cards, c => Assert.True(c.Visible));
        Assert.Equal(HomeLayout.Default.Serialize(), HomeLayout.Parse(null).Serialize());
        Assert.Equal(HomeLayout.Default.Serialize(), HomeLayout.Parse("saçma,::").Serialize());
    }

    [Fact]
    public void Order_and_visibility_round_trip()
    {
        var layout = new HomeLayout([
            new(HomeLayout.RunningId, true), new(HomeLayout.GasMonthId, false), new(HomeLayout.PowerId, true),
            new(HomeLayout.ElectricityTodayId, false), new(HomeLayout.GasTodayId, true), new(HomeLayout.ElectricityMonthId, true)]);

        var back = HomeLayout.Parse(layout.Serialize());

        Assert.Equal(layout.Cards, back.Cards);
        Assert.Equal([HomeLayout.RunningId, HomeLayout.PowerId, HomeLayout.GasTodayId, HomeLayout.ElectricityMonthId], back.VisibleIds);
    }

    [Fact]
    public void Unknown_and_duplicate_ids_are_dropped_and_missing_cards_are_appended()
    {
        var back = HomeLayout.Parse("gasToday:0,bilinmeyen:1,gasToday:1,power:1");

        Assert.Equal([HomeLayout.GasTodayId, HomeLayout.PowerId], back.Cards.Take(2).Select(c => c.Id));
        Assert.False(back.Cards[0].Visible);
        Assert.Equal(HomeLayout.Catalog.Count, back.Cards.Count);
        Assert.True(back.Cards.Skip(2).All(c => c.Visible));
    }
}
