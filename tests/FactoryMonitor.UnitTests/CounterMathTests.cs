using FactoryMonitor.Application.History;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.UnitTests;

public class CounterMathTests
{
    private static readonly DateTime Start = new(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Period Hour = new(Start, Start.AddHours(1));

    private static CounterSample S(int minute, double? value, bool sim = false) => new(Start.AddMinutes(minute), value, sim);

    [Fact]
    public void Normal_sums_differences_including_start_point()
    {
        var samples = Enumerable.Range(0, 60).Select(m => S(m, 100 + m)).Append(S(-1, 99)).ToList();
        var r = CounterMath.Compute(Hour, samples);
        Assert.Equal(60, r.Value, 6);
        Assert.Equal(1, r.Coverage, 6);
    }

    [Fact]
    public void Gap_counts_consumption_but_lowers_coverage()
    {
        var r = CounterMath.Compute(Hour, [S(-1, 100), S(0, 101), S(1, null), S(2, null), S(3, 110)]);
        Assert.Equal(10, r.Value, 6);
        Assert.Equal(2.0 / 60, r.Coverage, 6);
    }

    [Fact]
    public void Reset_counts_new_value_when_below_five_percent()
    {
        var r = CounterMath.Compute(Hour, [S(0, 1000), S(1, 1010), S(2, 3), S(3, 8)]);
        Assert.Equal(10 + 3 + 5, r.Value, 6);
    }

    [Fact]
    public void Int32_overflow_wrap_is_handled_like_reset()
    {
        var r = CounterMath.Compute(Hour, [S(0, int.MaxValue - 5.0), S(1, 4)]);
        Assert.Equal(4, r.Value, 6);
    }

    [Fact]
    public void Small_negative_step_is_ignored()
    {
        var r = CounterMath.Compute(Hour, [S(0, 1000), S(1, 900), S(2, 910)]);
        Assert.Equal(10, r.Value, 6);
    }

    [Fact]
    public void Different_kinds_are_not_differenced()
    {
        var r = CounterMath.Compute(Hour, [S(0, 100, sim: true), S(1, 5000), S(2, 5004)]);
        Assert.Equal(4, r.Value, 6);
    }

    [Fact]
    public void Empty_and_all_invalid_give_zero()
    {
        Assert.Equal(new CounterResult(0, 0), CounterMath.Compute(Hour, []));
        Assert.Equal(new CounterResult(0, 0), CounterMath.Compute(Hour, [S(0, null), S(1, null)]));
    }
}
