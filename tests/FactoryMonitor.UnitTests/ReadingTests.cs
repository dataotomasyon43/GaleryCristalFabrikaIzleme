using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.UnitTests;

public class ReadingTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);

    private static Reading Eval(double? value, DataQuality quality, int ageSeconds) =>
        Reading.Evaluate(value, quality, Now.AddSeconds(-ageSeconds), false, "kWh", 1, Now, TimeSpan.FromSeconds(15));

    [Fact]
    public void Fresh_good_value_is_valid() => Assert.True(Eval(12.5, DataQuality.Good, 3).IsValid);

    [Fact]
    public void Old_value_becomes_stale_and_is_not_valid()
    {
        var r = Eval(12.5, DataQuality.Good, 16);
        Assert.Equal(DataQuality.Stale, r.Quality);
        Assert.False(r.IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Missing_or_non_finite_value_is_bad(double? value) =>
        Assert.Equal(DataQuality.Bad, Eval(value, DataQuality.Good, 1).Quality);

    [Fact]
    public void Disconnected_stays_disconnected() =>
        Assert.Equal(DataQuality.Disconnected, Eval(12.5, DataQuality.Disconnected, 60).Quality);
}
