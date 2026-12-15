using System.Buffers.Binary;
using FactoryMonitor.Communication.Drivers;
using FactoryMonitor.Communication.Polling;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Plc;

namespace FactoryMonitor.UnitTests;

public class SiemensAddressTests
{
    [Theory]
    [InlineData("DB10.DBD4", PlcArea.S7DataBlock, 4, 10, AddressWidth.DoubleWord, 0)]
    [InlineData("%db1.dbx12.7", PlcArea.S7DataBlock, 12, 1, AddressWidth.Bit, 7)]
    [InlineData("DB5.DBB3", PlcArea.S7DataBlock, 3, 5, AddressWidth.Byte, 0)]
    [InlineData("MW20", PlcArea.S7Memory, 20, 0, AddressWidth.Word, 0)]
    [InlineData("M0.1", PlcArea.S7Memory, 0, 0, AddressWidth.Bit, 1)]
    [InlineData("E0.3", PlcArea.S7Input, 0, 0, AddressWidth.Bit, 3)]
    [InlineData("%IW64", PlcArea.S7Input, 64, 0, AddressWidth.Word, 0)]
    [InlineData("Q1.0", PlcArea.S7Output, 1, 0, AddressWidth.Bit, 0)]
    public void Parses(string text, PlcArea area, int offset, int db, AddressWidth width, int bit) =>
        Assert.Equal(new PlcAddress(area, offset, db, width, bit), PlcAddress.Parse(PlcFamily.SiemensS7, text));

    [Theory]
    [InlineData("DB0.DBD4")]
    [InlineData("DB10.DBX4")]
    [InlineData("DB10.DB4.0")]
    [InlineData("DB10.DBX4.8")]
    [InlineData("MX0.0")]
    [InlineData("M10")]
    [InlineData("D21000")]
    [InlineData("DB99999.DBW0")]
    [InlineData("")]
    public void Rejects(string text) => Assert.False(PlcAddress.TryParse(PlcFamily.SiemensS7, text, out _));

    [Theory]
    [InlineData("DB1.DBD0", TagDataType.Float32, true)]
    [InlineData("DB1.DBD0", TagDataType.Float64, true)]
    [InlineData("DB1.DBD0", TagDataType.Int16, false)]
    [InlineData("DB1.DBW0", TagDataType.Int16, true)]
    [InlineData("DB1.DBW0", TagDataType.Float32, false)]
    [InlineData("DB1.DBB0", TagDataType.UInt8, true)]
    [InlineData("DB1.DBX0.0", TagDataType.Bool, true)]
    [InlineData("DB1.DBW0", TagDataType.Bool, false)]
    public void Type_must_match_the_width(string text, TagDataType type, bool valid) =>
        Assert.Equal(valid, PlcAddress.Parse(PlcFamily.SiemensS7, text).TypeError(type) is null);
}

public sealed class S7ReaderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static PlcTag Tag(string address, TagDataType type) =>
        new() { Name = address, Address = address, DataType = type, WordOrder = WordOrder.HighWordFirst };

    private static Task<S7Reader> ConnectAsync(FakeS7Server s, int timeout = 1000) => S7Reader.ConnectAsync(new PlcEndpoint("127.0.0.1", s.Port, 1, timeout), Ct);

    [Fact]
    public async Task Reads_every_type_with_one_request()
    {
        using var server = new FakeS7Server();
        server.Data[0] = 0b0000_1000;
        server.Data[1] = 200;
        BinaryPrimitives.WriteInt16BigEndian(server.Data.AsSpan(2), -123);
        BinaryPrimitives.WriteSingleBigEndian(server.Data.AsSpan(4), 47.5f);
        BinaryPrimitives.WriteInt32BigEndian(server.Data.AsSpan(8), -1_234_567);
        BinaryPrimitives.WriteDoubleBigEndian(server.Data.AsSpan(12), 1234.5678);
        var (blocks, invalid) = ReadPlan.Create(PlcFamily.SiemensS7,
        [
            Tag("DB10.DBX0.3", TagDataType.Bool), Tag("DB10.DBX0.4", TagDataType.Bool), Tag("DB10.DBB1", TagDataType.UInt8), Tag("DB10.DBW2", TagDataType.Int16),
            Tag("DB10.DBD4", TagDataType.Float32), Tag("DB10.DBD8", TagDataType.Int32), Tag("DB10.DBD12", TagDataType.Float64),
        ]);
        Assert.Empty(invalid);
        var block = Assert.Single(blocks);
        Assert.Equal(new PlcRange(PlcArea.S7DataBlock, 0, 20, 10), block.Range);

        await using var reader = await ConnectAsync(server);
        var data = await reader.ReadAsync(block.Range, Ct);
        Assert.Equal([1, 0, 200, -123, 47.5, -1_234_567, 1234.5678], block.Tags.Select(t => t.Decode(data)));
    }

    [Fact]
    public void Different_data_blocks_are_read_separately() => Assert.Equal(2, ReadPlan.Create(PlcFamily.SiemensS7,
        [Tag("DB1.DBW0", TagDataType.Int16), Tag("DB2.DBW2", TagDataType.Int16)]).Blocks.Count);

    [Theory]
    [InlineData("DB11.DBW0", "Optimized")]
    [InlineData("DB10.DBW200", "aralık dışında")]
    public async Task Bad_address_is_explained_and_connection_survives(string address, string expected)
    {
        using var server = new FakeS7Server();
        await using var reader = await ConnectAsync(server);
        var range = PlcAddress.Parse(PlcFamily.SiemensS7, address).Range(1);
        Assert.Contains(expected, (await Assert.ThrowsAsync<PlcRequestRejectedException>(() => reader.ReadAsync(range, Ct))).Message);
        Assert.Equal(2, (await reader.ReadAsync(range with { Db = 10, Offset = 0 }, Ct)).Length);
    }

    [Fact]
    public async Task Closed_put_get_access_is_explained()
    {
        using var server = new FakeS7Server { AccessDenied = true };
        await using var reader = await ConnectAsync(server);
        var ex = await Assert.ThrowsAsync<PlcRequestRejectedException>(() => reader.ReadAsync(new PlcRange(PlcArea.S7Memory, 0, 1), Ct));
        Assert.Contains("PUT/GET", ex.Message);
    }

    [Fact]
    public async Task Device_that_is_not_siemens_is_refused()
    {
        using var modbus = new FakeModbusServer();
        await Assert.ThrowsAsync<PlcConnectionException>(() => S7Reader.ConnectAsync(new PlcEndpoint("127.0.0.1", modbus.Port, 1, 500), Ct));
    }
}
