using FactoryMonitor.Application.History;

namespace FactoryMonitor.UnitTests;

public class AxisScaleTests
{
    [Theory]
    [InlineData(0.8, 1)]
    [InlineData(1.5, 2)]
    [InlineData(3, 5)]
    [InlineData(7, 10)]
    [InlineData(23, 50)]
    [InlineData(0.03, 0.05)]
    [InlineData(1000, 1000)]
    public void NiceStep_rounds_up_to_1_2_5(double raw, double expected) =>
        Assert.Equal(expected, AxisScale.NiceStep(raw), 9);

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Empty_or_invalid_data_gives_default_scale(double max)
    {
        var s = AxisScale.For(max);
        Assert.Equal(0, s.Min);
        Assert.Equal(1, s.Max);
    }

    [Theory]
    [InlineData(97)]
    [InlineData(100)]
    [InlineData(0.42)]
    [InlineData(12345)]
    public void Scale_covers_data_with_round_steps(double max)
    {
        var s = AxisScale.For(max);
        Assert.True(s.Max >= max);
        Assert.True(s.Max - max < s.Step);
        Assert.Equal(s.Step, AxisScale.NiceStep(s.Step), 9);
        Assert.InRange(s.TickCount, 2, 8);
    }

    [Fact]
    public void Exact_multiple_does_not_add_extra_step()
    {
        var s = AxisScale.For(100);
        Assert.Equal(100, s.Max, 9);
        Assert.Equal(25, s.Step, 9);
    }
}
