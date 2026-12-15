using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.UnitTests;

public class DashboardServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);

    private static MappedLiveValue Value(int? machine, EnergyMetric metric, double value, int age = 1,
        DataQuality q = DataQuality.Good, bool simulated = false) =>
        new(machine, metric, null, "kWh", 0, true,
            new LiveValue { Value = value, Quality = q, ReadAtUtc = Now.AddSeconds(-age), IsSimulated = simulated });

    private static Task<FactorySnapshot> Snapshot(DateTime? heartbeat, params MappedLiveValue[] values) =>
        new DashboardService(new FakeStore(heartbeat, values, []), new FixedTime()).GetSnapshotAsync(TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(1, MachineRunState.Running)]
    [InlineData(0, MachineRunState.Stopped)]
    public async Task Run_state_follows_running_bit(double bit, MachineRunState expected) =>
        Assert.Equal(expected, (await Snapshot(null, Value(1, EnergyMetric.RunningByCurrent, bit))).Machines[0].RunState);

    [Fact]
    public async Task Run_state_is_unknown_when_bit_is_stale() =>
        Assert.Equal(MachineRunState.Unknown,
            (await Snapshot(null, Value(1, EnergyMetric.RunningByCurrent, 1, age: 60))).Machines[0].RunState);

    [Fact]
    public async Task One_machine_losing_data_does_not_affect_the_other()
    {
        var s = await Snapshot(null,
            Value(1, EnergyMetric.Today, 10, q: DataQuality.Disconnected), Value(2, EnergyMetric.Today, 20));
        Assert.Equal(DataQuality.Disconnected, s.Machines[0].EnergyLink);
        Assert.Equal(DataQuality.Good, s.Machines[1].EnergyLink);
    }

    [Fact]
    public async Task Factory_totals_are_separate_from_machines()
    {
        var s = await Snapshot(null, Value(null, EnergyMetric.Today, 99), Value(1, EnergyMetric.Today, 5));
        Assert.Equal(99, s.EnergyTotals[EnergyMetric.Today].Value);
        Assert.Equal(5, s.Machines[0][EnergyMetric.Today].Value);
    }

    [Fact]
    public async Task Simulated_data_is_flagged() =>
        Assert.True((await Snapshot(null, Value(1, EnergyMetric.Today, 5, simulated: true))).HasSimulatedData);

    [Fact]
    public async Task Collector_is_dead_after_missed_heartbeats()
    {
        Assert.True((await Snapshot(Now.AddSeconds(-10))).IsCollectorAlive);
        Assert.False((await Snapshot(Now.AddSeconds(-31))).IsCollectorAlive);
        Assert.False((await Snapshot(null)).IsCollectorAlive);
    }

    [Fact]
    public async Task Losing_the_database_invalidates_good_values_without_blaming_the_plc()
    {
        var s = (await Snapshot(Now, Value(1, EnergyMetric.Today, 10), Value(1, EnergyMetric.RunningByCurrent, 1),
            Value(2, EnergyMetric.Today, 20, q: DataQuality.Disconnected))).AsStale();
        Assert.False(s.Machines[0][EnergyMetric.Today].IsValid);
        Assert.Equal(DataQuality.Stale, s.Machines[0].EnergyLink);
        Assert.Equal(MachineRunState.Unknown, s.Machines[0].RunState);
        Assert.Equal(DataQuality.Disconnected, s.Machines[1].EnergyLink);
        Assert.False(s.IsCollectorAlive);
    }

    [Fact]
    public async Task Machine_own_bit_wins_and_current_is_the_fallback()
    {
        MachineTagValue Own(double value, int age) => new(1, 5, "Çalışıyor", "M100", TagDataType.Bool, null, 0, true, false,
            new LiveValue { Value = value, Quality = DataQuality.Good, ReadAtUtc = Now.AddSeconds(-age) });
        async Task<MachineSnapshot> Get(MachineTagValue own) =>
            (await new DashboardService(new FakeStore(null, [Value(1, EnergyMetric.RunningByCurrent, 1)], [own]), new FixedTime())
                .GetSnapshotAsync(TestContext.Current.CancellationToken)).Machines[0];

        var fresh = await Get(Own(0, 1));
        Assert.Equal((MachineRunState.Stopped, DataQuality.Good), (fresh.RunState, fresh.MachineLink));
        Assert.Equal("Çalışıyor", Assert.Single(fresh.Process).Name);
        var stale = await Get(Own(0, 60));
        Assert.Equal((MachineRunState.Running, DataQuality.Stale), (stale.RunState, stale.MachineLink));
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class FakeStore(DateTime? heartbeat, MappedLiveValue[] values, MachineTagValue[] tags) : IMonitorStore
    {
        public Task<IReadOnlyList<MachineInfo>> GetActiveMachinesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MachineInfo>>([new(1, "A", "A", "Cog", false, true), new(2, "B", "B", "Cog", false, false)]);
        public Task<IReadOnlyList<MappedLiveValue>> GetLiveValuesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MappedLiveValue>>(values);
        public Task<IReadOnlyList<MachineTagValue>> GetMachineTagsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<MachineTagValue>>(tags);
        public Task<DateTime?> GetCollectorHeartbeatAsync(CancellationToken ct) => Task.FromResult(heartbeat);
    }
}
