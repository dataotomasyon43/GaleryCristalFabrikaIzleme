using FactoryMonitor.Application.Alarms;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.UnitTests;

public class AlarmEvaluatorTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static AlarmDefinition Def(AlarmCondition c = AlarmCondition.GreaterThan, double thr = 100, double hyst = 5, int delay = 0) =>
        new() { Name = "A", Condition = c, Threshold = thr, Hysteresis = hyst, DelaySeconds = delay };

    private static AlarmReading Good(double v, DateTime at) => new(v, DataQuality.Good, at);

    [Fact]
    public void Raises_immediately_without_delay()
    {
        var d = AlarmEvaluator.Evaluate(Def(), Good(101, T0), T0, new(false));
        Assert.Equal(AlarmAction.Raise, d.Action);
        Assert.True(d.State.Active);
    }

    [Fact]
    public void Delay_must_elapse_before_raise()
    {
        var def = Def(delay: 10);
        var d1 = AlarmEvaluator.Evaluate(def, Good(101, T0), T0, new(false));
        Assert.Equal(AlarmAction.None, d1.Action);
        Assert.Equal(T0, d1.State.PendingSinceUtc);
        var t5 = T0.AddSeconds(5);
        var d2 = AlarmEvaluator.Evaluate(def, Good(101, t5), t5, d1.State);
        Assert.Equal(AlarmAction.None, d2.Action);
        var t10 = T0.AddSeconds(10);
        var d3 = AlarmEvaluator.Evaluate(def, Good(101, t10), t10, d2.State);
        Assert.Equal(AlarmAction.Raise, d3.Action);
    }

    [Fact]
    public void Delay_resets_when_condition_drops()
    {
        var def = Def(delay: 10);
        var d1 = AlarmEvaluator.Evaluate(def, Good(101, T0), T0, new(false));
        var t3 = T0.AddSeconds(3);
        var d2 = AlarmEvaluator.Evaluate(def, Good(99, t3), t3, d1.State);
        Assert.Null(d2.State.PendingSinceUtc);
    }

    [Fact]
    public void Hysteresis_holds_alarm_until_value_is_far_enough()
    {
        var def = Def();
        var active = new AlarmState(true);
        Assert.Equal(AlarmAction.None, AlarmEvaluator.Evaluate(def, Good(98, T0), T0, active).Action);
        Assert.Equal(AlarmAction.None, AlarmEvaluator.Evaluate(def, Good(101, T0), T0, active).Action);
        Assert.Equal(AlarmAction.Clear, AlarmEvaluator.Evaluate(def, Good(95, T0), T0, active).Action);
    }

    [Fact]
    public void Less_than_uses_mirrored_hysteresis()
    {
        var def = Def(AlarmCondition.LessThan, 10, 2);
        Assert.Equal(AlarmAction.Raise, AlarmEvaluator.Evaluate(def, Good(9, T0), T0, new(false)).Action);
        Assert.Equal(AlarmAction.None, AlarmEvaluator.Evaluate(def, Good(11, T0), T0, new(true)).Action);
        Assert.Equal(AlarmAction.Clear, AlarmEvaluator.Evaluate(def, Good(12, T0), T0, new(true)).Action);
    }

    [Theory]
    [InlineData(AlarmCondition.Equal, 5, true)]
    [InlineData(AlarmCondition.Equal, 6, false)]
    [InlineData(AlarmCondition.NotEqual, 6, true)]
    [InlineData(AlarmCondition.NotEqual, 5, false)]
    public void Equality_conditions(AlarmCondition c, double v, bool raises)
    {
        var d = AlarmEvaluator.Evaluate(Def(c, 5, 0), Good(v, T0), T0, new(false));
        Assert.Equal(raises ? AlarmAction.Raise : AlarmAction.None, d.Action);
    }

    [Theory]
    [InlineData(DataQuality.Bad)]
    [InlineData(DataQuality.Stale)]
    [InlineData(DataQuality.Disconnected)]
    [InlineData(DataQuality.NoData)]
    public void Bad_quality_neither_raises_nor_clears(DataQuality q)
    {
        var def = Def();
        Assert.Equal(AlarmAction.None, AlarmEvaluator.Evaluate(def, new(101, q, T0), T0, new(false)).Action);
        var kept = AlarmEvaluator.Evaluate(def, new(50, q, T0), T0, new(true));
        Assert.Equal(AlarmAction.None, kept.Action);
        Assert.True(kept.State.Active);
    }

    [Fact]
    public void Old_reading_is_ignored()
    {
        var now = T0.AddSeconds(60);
        var kept = AlarmEvaluator.Evaluate(Def(), Good(50, T0), now, new(true));
        Assert.Equal(AlarmAction.None, kept.Action);
        Assert.True(kept.State.Active);
        Assert.Equal(AlarmAction.None, AlarmEvaluator.Evaluate(Def(), Good(150, T0), now, new(false)).Action);
    }

    [Fact]
    public void Nan_and_null_values_are_ignored()
    {
        Assert.Equal(AlarmAction.None, AlarmEvaluator.Evaluate(Def(), Good(double.NaN, T0), T0, new(false)).Action);
        Assert.Equal(AlarmAction.None, AlarmEvaluator.Evaluate(Def(), new(null, DataQuality.Good, T0), T0, new(false)).Action);
    }
}
