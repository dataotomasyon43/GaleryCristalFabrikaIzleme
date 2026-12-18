using FactoryMonitor.Core.Models;

namespace FactoryMonitor.UnitTests;

public class EnergyCostTests
{
    [Fact]
    public void Cost_is_consumption_times_price() => Assert.Equal(25.0, EnergyCost.Compute(100, 0.25));

    [Fact]
    public void Null_consumption_gives_null_cost() => Assert.Null(EnergyCost.Compute(null, 2.5));

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    public void Empty_or_zero_price_gives_no_cost(double? price) => Assert.Null(EnergyCost.Compute(100, price));

    [Fact]
    public void Zero_consumption_with_price_costs_zero() => Assert.Equal(0.0, EnergyCost.Compute(0, 2.5));

    [Fact]
    public void Total_uses_available_parts()
    {
        Assert.Null(EnergyCost.Total(null, null));
        Assert.Equal(10.0, EnergyCost.Total(10, null));
        Assert.Equal(15.0, EnergyCost.Total(10, 5));
    }

    [Fact]
    public void Prices_without_value_show_no_cost()
    {
        Assert.False(EnergyPrices.None.HasAny);
        Assert.False(new EnergyPrices(0, null, "TL").HasAny);
        var p = new EnergyPrices(null, 12, "TL");
        Assert.True(p.HasAny);
        Assert.True(p.HasGas);
        Assert.False(p.HasElectricity);
    }

    [Fact]
    public void Missing_cost_is_shown_as_dash() => Assert.Equal("–", EnergyCost.Format(null, "TL"));
}
