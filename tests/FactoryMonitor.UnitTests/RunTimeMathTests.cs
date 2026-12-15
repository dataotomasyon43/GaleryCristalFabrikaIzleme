using FactoryMonitor.Application.History;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.UnitTests;

public class RunTimeMathTests
{
    private static readonly DateTime Start = new(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Period Hour = new(Start, Start.AddHours(1));

    private static RunEvent E(int minute, MachineEventType t) => new(Start.AddMinutes(minute), t);

    [Fact]
    public void No_events_uses_state_before()
    {
        var r = RunTimeMath.Compute(Hour, [], MachineRunState.Running);
        Assert.Equal(3600, r.RunningSeconds);
        Assert.Equal(0, r.StoppedSeconds);
        Assert.Equal(0, r.UnknownSeconds);
        Assert.Equal(0, r.StopCount);
    }

    [Fact]
    public void No_events_and_no_prior_state_is_unknown()
    {
        var r = RunTimeMath.Compute(Hour, [], MachineRunState.Unknown);
        Assert.Equal(3600, r.UnknownSeconds);
        Assert.Equal(0, r.KnownSeconds);
    }

    [Fact]
    public void Splits_time_and_counts_stops()
    {
        var r = RunTimeMath.Compute(Hour,
            [E(10, MachineEventType.Stopped), E(20, MachineEventType.Started), E(50, MachineEventType.Stopped)], MachineRunState.Running);
        Assert.Equal(40 * 60, r.RunningSeconds);
        Assert.Equal(20 * 60, r.StoppedSeconds);
        Assert.Equal(2, r.StopCount);
    }

    [Fact]
    public void Data_lost_is_not_run_time_and_not_a_stop()
    {
        var r = RunTimeMath.Compute(Hour,
            [E(10, MachineEventType.DataLost), E(30, MachineEventType.Started)], MachineRunState.Running);
        Assert.Equal(40 * 60, r.RunningSeconds);
        Assert.Equal(20 * 60, r.UnknownSeconds);
        Assert.Equal(0, r.StopCount);
    }

    [Fact]
    public void Events_outside_period_only_set_state()
    {
        var r = RunTimeMath.Compute(Hour,
            [E(-30, MachineEventType.Started), E(-10, MachineEventType.Stopped), E(30, MachineEventType.Started), E(90, MachineEventType.Stopped)],
            MachineRunState.Unknown);
        Assert.Equal(30 * 60, r.StoppedSeconds);
        Assert.Equal(30 * 60, r.RunningSeconds);
        Assert.Equal(0, r.StopCount);
    }

    [Fact]
    public void Duplicate_and_unordered_events_are_harmless()
    {
        var r = RunTimeMath.Compute(Hour,
            [E(30, MachineEventType.Stopped), E(10, MachineEventType.Started), E(10, MachineEventType.Started)], MachineRunState.Stopped);
        Assert.Equal(20 * 60, r.RunningSeconds);
        Assert.Equal(40 * 60, r.StoppedSeconds);
        Assert.Equal(1, r.StopCount);
    }

    [Fact]
    public void Debouncer_needs_two_consecutive_reads()
    {
        var d = new RunStateDebouncer();
        d.Seed(1, MachineRunState.Stopped);
        Assert.Null(d.Observe(1, MachineRunState.Running, Start));
        Assert.Null(d.Observe(1, MachineRunState.Stopped, Start.AddSeconds(5)));   // titreme: sıfırlanır
        Assert.Null(d.Observe(1, MachineRunState.Running, Start.AddSeconds(10)));
        var c = d.Observe(1, MachineRunState.Running, Start.AddSeconds(15));
        Assert.NotNull(c);
        Assert.Equal(MachineRunState.Running, c.Value.State);
        Assert.Equal(Start.AddSeconds(10), c.Value.AtUtc);
    }

    [Fact]
    public void Restart_with_same_recorded_state_makes_no_event()
    {
        var d = new RunStateDebouncer();
        d.Seed(1, MachineRunState.Running);
        for (var i = 0; i < 5; i++) Assert.Null(d.Observe(1, MachineRunState.Running, Start.AddSeconds(i * 5)));
    }

    [Fact]
    public void Unknown_without_history_is_not_recorded_but_first_known_state_is()
    {
        var d = new RunStateDebouncer();
        d.Seed(1, null);
        Assert.Null(d.Observe(1, MachineRunState.Unknown, Start));
        Assert.Null(d.Observe(1, MachineRunState.Unknown, Start.AddSeconds(5)));
        Assert.Null(d.Observe(1, MachineRunState.Stopped, Start.AddSeconds(10)));
        Assert.NotNull(d.Observe(1, MachineRunState.Stopped, Start.AddSeconds(15)));
    }

    [Fact]
    public void Uncommitted_change_is_retried()
    {
        var d = new RunStateDebouncer();
        d.Seed(1, MachineRunState.Stopped);
        d.Observe(1, MachineRunState.Running, Start);
        Assert.NotNull(d.Observe(1, MachineRunState.Running, Start.AddSeconds(5)));
        Assert.NotNull(d.Observe(1, MachineRunState.Running, Start.AddSeconds(10)));   // yazma başarısız oldu, tekrar döner
        d.Commit(1, MachineRunState.Running);
        Assert.Null(d.Observe(1, MachineRunState.Running, Start.AddSeconds(15)));
    }
}
