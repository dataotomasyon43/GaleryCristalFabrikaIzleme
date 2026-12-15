using System.Collections.Concurrent;
using FactoryMonitor.Core.Plc;
using FactoryMonitor.Communication.Drivers;
using FactoryMonitor.Communication.Polling;
using FactoryMonitor.Communication.Simulation;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.UnitTests;

public class PlcAddressTests
{
    [Theory]
    [InlineData(PlcFamily.DeltaAs, "D21000", PlcArea.HoldingRegister, 21000)]
    [InlineData(PlcFamily.DeltaAs, " m16 ", PlcArea.Coil, 16)]
    [InlineData(PlcFamily.DeltaAs, "SR391", PlcArea.HoldingRegister, 0xC000 + 391)]
    [InlineData(PlcFamily.DeltaAs, "X0.4", PlcArea.DiscreteInput, 0x6004)]
    [InlineData(PlcFamily.DeltaDvp, "D500", PlcArea.HoldingRegister, 0x11F4)]
    [InlineData(PlcFamily.DeltaDvp, "D4096", PlcArea.HoldingRegister, 0x9000)]
    [InlineData(PlcFamily.DeltaDvp, "M100", PlcArea.Coil, 0x0864)]
    [InlineData(PlcFamily.DeltaDvp, "X10", PlcArea.DiscreteInput, 0x0408)]
    [InlineData(PlcFamily.GenericModbus, "IR7", PlcArea.InputRegister, 7)]
    public void Parses(PlcFamily family, string text, PlcArea area, int offset) =>
        Assert.Equal(new PlcAddress(area, offset), PlcAddress.Parse(family, text));

    [Theory]
    [InlineData("D30000")]
    [InlineData("D-1")]
    [InlineData("D")]
    [InlineData("21000")]
    [InlineData("Q5")]
    [InlineData("X0.16")]
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_invalid(string? text) => Assert.False(PlcAddress.TryParse(PlcFamily.DeltaAs, text, out _));
}

public class RegisterDecoderTests
{
    private static PlcTag Tag(TagDataType type, WordOrder order = WordOrder.LowWordFirst, double scale = 1) =>
        new() { Name = "t", Address = "D0", DataType = type, WordOrder = order, Scale = scale };

    [Fact]
    public void Int32_low_word_first_with_scale() =>
        Assert.Equal(1234.567, RegisterDecoder.Decode([0xD687, 0x0012], Tag(TagDataType.Int32, scale: 0.001)), 6);

    [Fact]
    public void Int32_high_word_first() =>
        Assert.Equal(1234567, RegisterDecoder.Decode([0x0012, 0xD687], Tag(TagDataType.Int32, WordOrder.HighWordFirst)));

    [Fact]
    public void Signed_and_unsigned_differ()
    {
        Assert.Equal(-1, RegisterDecoder.Decode([0xFFFF, 0xFFFF], Tag(TagDataType.Int32)));
        Assert.Equal(uint.MaxValue, RegisterDecoder.Decode([0xFFFF, 0xFFFF], Tag(TagDataType.UInt32)));
        Assert.Equal(-2, RegisterDecoder.Decode([0xFFFE], Tag(TagDataType.Int16)));
    }

    [Fact]
    public void Float_and_int64()
    {
        Assert.Equal(12.5, RegisterDecoder.Decode([0x0000, 0x4148], Tag(TagDataType.Float32)));
        Assert.Equal(1L << 32, RegisterDecoder.Decode([0, 0, 1, 0], Tag(TagDataType.Int64)));
    }
}

public class ReadPlanTests
{
    private static PlcTag Tag(string address, TagDataType type = TagDataType.Int32) => new() { Name = address, Address = address, DataType = type };

    [Fact]
    public void Nearby_tags_share_a_block_and_distant_ones_do_not()
    {
        var (blocks, _) = ReadPlan.Create(PlcFamily.DeltaAs, [Tag("D1004"), Tag("D1000"), Tag("D2000")]);
        Assert.Equal([(1000, 6), (2000, 2)], blocks.Select(b => (b.Range.Offset, b.Range.Count)));
        Assert.Equal([0, 4], blocks[0].Tags.Select(t => t.Index));
    }

    [Fact]
    public void Block_never_exceeds_the_limit()
    {
        var (blocks, _) = ReadPlan.Create(PlcFamily.DeltaAs, Enumerable.Range(0, 200).Select(i => Tag($"D{i * 2}")));
        Assert.All(blocks, b => Assert.InRange(b.Range.Count, 1, ReadPlan.MaxRegisters));
        Assert.Equal(200, blocks.Sum(b => b.Tags.Count));
    }

    [Fact]
    public void Invalid_tags_are_reported() =>
        Assert.Equal(["Z1", "M0"], ReadPlan.Create(PlcFamily.DeltaAs, [Tag("Z1"), Tag("M0"), Tag("D0")]).Invalid.Select(t => t.Address));

    [Fact]
    public void Real_register_map_is_valid_and_needs_few_requests()
    {
        var tags = ConfigurationSeeder.Read(ConfigurationSeeder.DefaultPath).Tags.Select(t => Tag(t.Address, t.DataType));
        var (blocks, invalid) = ReadPlan.Create(PlcFamily.DeltaAs, tags);
        Assert.Empty(invalid);
        Assert.Equal(181, blocks.Sum(b => b.Tags.Count));
        Assert.InRange(blocks.Count, 1, 30);
    }
}

public sealed class ModbusTcpReaderTests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly FakeModbusServer _server = new();

    public void Dispose() => _server.Dispose();

    private Task<ModbusTcpReader> ConnectAsync(int timeout = 1000) =>
        ModbusTcpReader.ConnectAsync(new PlcEndpoint("127.0.0.1", _server.Port, 1, timeout), Ct);

    [Fact]
    public async Task Reads_registers_and_bits()
    {
        _server.SetInt32(21000, 1234567);
        _server.Coils[16] = true;
        await using var r = await ConnectAsync();
        Assert.Equal([0xD687, 0x0012], (await r.ReadRegistersAsync(PlcArea.HoldingRegister, 21000, 2, Ct)).Select(x => (int)x));
        var bits = await r.ReadBitsAsync(PlcArea.Coil, 0, 17, Ct);
        Assert.Equal(16, Array.IndexOf(bits, true));
    }

    [Fact]
    public async Task Rejection_keeps_the_connection_usable()
    {
        _server.Rejects = (offset, _) => offset == 5;
        await using var r = await ConnectAsync();
        await Assert.ThrowsAsync<PlcRequestRejectedException>(() => r.ReadRegistersAsync(PlcArea.HoldingRegister, 5, 1, Ct));
        Assert.Single(await r.ReadRegistersAsync(PlcArea.HoldingRegister, 6, 1, Ct));
    }

    [Fact]
    public async Task Silent_plc_times_out()
    {
        _server.Silent = true;
        await using var r = await ConnectAsync(200);
        await Assert.ThrowsAsync<PlcConnectionException>(() => r.ReadRegistersAsync(PlcArea.HoldingRegister, 0, 1, Ct));
    }

    [Fact]
    public async Task Reply_to_another_request_is_not_accepted()
    {
        _server.WrongTransaction = true;
        await using var r = await ConnectAsync();
        await Assert.ThrowsAsync<PlcConnectionException>(() => r.ReadRegistersAsync(PlcArea.HoldingRegister, 0, 1, Ct));
    }

    [Fact]
    public async Task Closed_port_is_a_connection_error()
    {
        _server.Dispose();
        await Assert.ThrowsAsync<PlcConnectionException>(() => ConnectAsync());
    }
}

public sealed class PlcPollerTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class MemoryStore : ICollectorStore
    {
        public ConcurrentDictionary<int, LiveValue> Live { get; } = new();
        public ConcurrentQueue<CommunicationEventType> Events { get; } = new();
        public volatile bool Disconnected;

        public Task WriteLiveAsync(IReadOnlyList<LiveValue> values, CancellationToken ct)
        {
            foreach (var v in values) Live[v.TagId] = v;
            if (values.Count > 0) Disconnected = false;
            return Task.CompletedTask;
        }
        public Task MarkDisconnectedAsync(int connectionId, CancellationToken ct) { Disconnected = true; return Task.CompletedTask; }
        public Task AddEventAsync(int connectionId, CommunicationEventType type, string? detail, CancellationToken ct) { Events.Enqueue(type); return Task.CompletedTask; }
        public Task<CollectorConfiguration> GetConfigurationAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task ClearSimulatedAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<(long Id, RawReadRequest Request)>> GetPendingReadsAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task CompleteReadAsync(long id, RawReadResult result, CancellationToken ct) => throw new NotSupportedException();
    }

    private static PlcTag Tag(int id, string address, PollingGroup group, TagDataType type = TagDataType.Int32, double scale = 1) =>
        new() { Id = id, Name = address, Address = address, DataType = type, Scale = scale, PollingGroup = group };

    private static (Task Run, CancellationTokenSource Stop) Start(int port, ICollectorStore store, params PlcTag[] tags)
    {
        var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var connection = new PlcConnection { Id = 1, Name = "PLC", Family = PlcFamily.DeltaAs, IpAddress = "127.0.0.1", Port = port, TimeoutMs = 400, ReconnectDelayMs = 100 };
        return (new PlcPoller(connection, tags, new PlcReaderFactory(), store, NullLogger.Instance).RunAsync(stop.Token), stop);
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++) await Task.Delay(50, Ct);
        Assert.True(condition());
    }

    [Fact]
    public async Task Reads_scales_detects_loss_and_reconnects()
    {
        var store = new MemoryStore();
        var server = new FakeModbusServer();
        var port = server.Port;
        server.SetInt32(21000, 5000);
        server.Coils[0] = true;
        var (run, stop) = Start(port, store, Tag(1, "D21000", PollingGroup.Energy, scale: 0.001), Tag(2, "M0", PollingGroup.FastDigital, TagDataType.Bool));

        await Until(() => store.Live.Count == 2);
        Assert.Equal(5, store.Live[1].Value!.Value, 6);
        Assert.Equal(1, store.Live[2].Value);
        Assert.Equal([1, 3], server.Functions.Distinct().Order().Select(f => (int)f));

        server.Dispose();
        await Until(() => store.Disconnected);

        using var restarted = new FakeModbusServer(port);
        restarted.SetInt32(21000, 6000);
        await Until(() => store.Live[1].Value is > 5.9);
        await stop.CancelAsync();
        await run;
        Assert.Equal([CommunicationEventType.Connected, CommunicationEventType.Disconnected, CommunicationEventType.Connected], store.Events);
    }

    [Fact]
    public async Task Rejected_block_is_bad_but_others_keep_working()
    {
        var store = new MemoryStore();
        using var server = new FakeModbusServer { Rejects = (offset, _) => offset >= 2000 };
        server.SetInt32(1000, 42);
        var (run, stop) = Start(server.Port, store, Tag(1, "D1000", PollingGroup.Energy), Tag(2, "D2000", PollingGroup.Energy));
        await Until(() => store.Live.Count == 2);
        await stop.CancelAsync();
        await run;
        Assert.Equal((DataQuality.Good, 42d), (store.Live[1].Quality, store.Live[1].Value!.Value));
        Assert.Equal(DataQuality.Bad, store.Live[2].Quality);
        Assert.False(store.Disconnected);
    }

    [Fact]
    public async Task One_bad_address_does_not_spoil_its_neighbours()
    {
        var store = new MemoryStore();
        using var server = new FakeModbusServer { Rejects = (offset, count) => offset <= 1002 && offset + count > 1002 };
        server.SetInt32(1000, 42);
        server.SetInt32(1004, 43);
        var (run, stop) = Start(server.Port, store, Tag(1, "D1000", PollingGroup.Energy), Tag(2, "D1002", PollingGroup.Energy), Tag(3, "D1004", PollingGroup.Energy));
        await Until(() => store.Live.Count == 3);
        await stop.CancelAsync();
        await run;
        Assert.Equal([42d, null, 43d], new[] { 1, 2, 3 }.Select(i => store.Live[i].Value));
        Assert.Equal([CommunicationEventType.ReadError, CommunicationEventType.Connected], store.Events);
    }

    [Fact]
    public async Task Unreachable_plc_is_never_reported_as_connected()
    {
        var store = new MemoryStore();
        int port;
        using (var s = new FakeModbusServer()) port = s.Port;
        var (run, stop) = Start(port, store, Tag(1, "D0", PollingGroup.Energy));
        await Until(() => store.Disconnected);
        await stop.CancelAsync();
        await run;
        Assert.Equal([CommunicationEventType.Disconnected], store.Events);
        Assert.Empty(store.Live);
    }

    [Fact]
    public void Slowest_group_is_faster_than_the_stale_limit() =>
        Assert.True(PlcPoller.Intervals.Values.Max() < Application.Services.DashboardService.MaxValueAge);
}

public class PlantSimulatorTests
{
    [Fact]
    public void Every_value_is_flagged_and_totals_match_machines()
    {
        TagBinding Bind(int id, int? machine) =>
            new(new PlcTag { Id = id, Name = "t", Address = "D0" }, machine, EnergyMetric.Today, null);
        var v = PlantSimulator.Generate([Bind(1, 1), Bind(2, 2), Bind(3, null)], new DateTime(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc));
        Assert.All(v, x => Assert.True(x.IsSimulated));
        Assert.Equal(v[0].Value!.Value + v[1].Value!.Value, v[2].Value!.Value, 6);
    }
}
