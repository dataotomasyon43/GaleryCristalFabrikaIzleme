using FactoryMonitor.Communication.DataTypes;
using FactoryMonitor.Communication.Drivers;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.Communication.Polling;

/// <summary>Tek bir PLC'yi okur. Her PLC kendi döngüsünde çalışır; birinin hatası diğerini etkilemez.</summary>
public sealed class PlcPoller(
    PlcConnection connection, IReadOnlyList<PlcTag> tags, IPlcReaderFactory factory, ICollectorStore store, ILogger logger)
{
    /// <summary>En uzun periyot, arayüzdeki 15 saniyelik "eski değer" sınırının altında kalmalıdır.</summary>
    public static readonly IReadOnlyDictionary<PollingGroup, TimeSpan> Intervals = new Dictionary<PollingGroup, TimeSpan>
    {
        [PollingGroup.FastDigital] = TimeSpan.FromSeconds(1),
        [PollingGroup.Analog] = TimeSpan.FromSeconds(2),
        [PollingGroup.Energy] = TimeSpan.FromSeconds(3),
        [PollingGroup.Gas] = TimeSpan.FromSeconds(5),
        [PollingGroup.Slow] = TimeSpan.FromSeconds(10),
    };

    private sealed class Group(TimeSpan interval, IReadOnlyList<ReadBlock> blocks)
    {
        public TimeSpan Interval { get; } = interval;
        public IReadOnlyList<ReadBlock> Blocks { get; } = blocks;
        public DateTime NextUtc { get; set; } = DateTime.MinValue;
    }

    private readonly HashSet<int> _rejected = [];
    private bool? _connected;
    private bool _storeFailed;

    public async Task RunAsync(CancellationToken ct)
    {
        var groups = new List<Group>();
        foreach (var g in tags.GroupBy(t => t.PollingGroup))
        {
            var (blocks, invalid) = ReadPlan.Create(connection.Family, g);
            groups.Add(new Group(Intervals[g.Key], blocks));
            foreach (var tag in invalid)
                logger.LogWarning("{Plc}: {Tag} okunmayacak, adres veya tip geçersiz ({Address}, {Type})", connection.Name, tag.Name, tag.Address, tag.DataType);
            await StoreAsync(t => store.WriteLiveAsync([.. invalid.Select(Bad)], t), ct);
        }
        if (groups.All(g => g.Blocks.Count == 0)) return;

        var endpoint = new PlcEndpoint(connection.IpAddress!, connection.Port, connection.UnitId, connection.TimeoutMs);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var reader = await factory.ConnectAsync(connection.Protocol, endpoint, ct);
                foreach (var g in groups) g.NextUtc = DateTime.MinValue;
                while (true)
                {
                    foreach (var g in groups.Where(g => g.NextUtc <= DateTime.UtcNow))
                    {
                        // Gecikme birikmez: sonraki okuma şimdiye göre planlanır.
                        g.NextUtc = DateTime.UtcNow + g.Interval;
                        await PollAsync(reader, g, ct);
                    }
                    var wait = groups.Min(g => g.NextUtc) - DateTime.UtcNow;
                    if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                if (ex is not PlcConnectionException) logger.LogError(ex, "{Plc}: beklenmeyen okuma hatası", connection.Name);
                await OnDisconnectedAsync(ex.Message, ct);
            }
            try { await Task.Delay(connection.ReconnectDelayMs, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task PollAsync(IPlcReader reader, Group group, CancellationToken ct)
    {
        var values = new List<LiveValue>();
        foreach (var block in group.Blocks)
        {
            try
            {
                if (block.Area is Addressing.ModbusArea.Coil or Addressing.ModbusArea.DiscreteInput)
                {
                    var bits = await reader.ReadBitsAsync(block.Area, block.Offset, block.Count, ct);
                    values.AddRange(block.Tags.Select(t => Good(t.Tag, bits[t.Index] ? 1 : 0)));
                }
                else
                {
                    var words = await reader.ReadRegistersAsync(block.Area, block.Offset, block.Count, ct);
                    values.AddRange(block.Tags.Select(t => Good(t.Tag, RegisterDecoder.Decode(words.AsSpan(t.Index, t.Count), t.Tag))));
                }
            }
            catch (PlcRequestRejectedException ex)
            {
                values.AddRange(block.Tags.Select(t => Bad(t.Tag)));
                if (_rejected.Add(block.Tags[0].Tag.Id))
                {
                    var detail = $"{block.Tags[0].Tag.Address} - {block.Tags[^1].Tag.Address}: {ex.Message}";
                    logger.LogWarning("{Plc}: {Detail}", connection.Name, detail);
                    await StoreAsync(t => store.AddEventAsync(connection.Id, CommunicationEventType.ReadError, detail, t), ct);
                }
                continue;
            }
            _rejected.Remove(block.Tags[0].Tag.Id);
        }

        // "Bağlandı" ancak PLC gerçekten yanıt verdikten sonra yazılır.
        if (_connected != true)
        {
            _connected = true;
            logger.LogInformation("{Plc}: bağlandı ({Ip}:{Port})", connection.Name, connection.IpAddress, connection.Port);
            await StoreAsync(t => store.AddEventAsync(connection.Id, CommunicationEventType.Connected, null, t), ct);
        }
        await StoreAsync(t => store.WriteLiveAsync(values, t), ct);
    }

    private async Task OnDisconnectedAsync(string reason, CancellationToken ct)
    {
        if (_connected != false)
        {
            _connected = false;
            logger.LogWarning("{Plc}: bağlantı yok. {Reason}", connection.Name, reason);
            await StoreAsync(t => store.AddEventAsync(connection.Id, CommunicationEventType.Disconnected, reason, t), ct);
        }
        await StoreAsync(t => store.MarkDisconnectedAsync(connection.Id, t), ct);
    }

    /// <summary>Veritabanı hatası PLC bağlantısını düşürmez.</summary>
    private async Task StoreAsync(Func<CancellationToken, Task> write, CancellationToken ct)
    {
        try
        {
            await write(ct);
            _storeFailed = false;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            if (!_storeFailed) logger.LogWarning("{Plc}: veritabanına yazılamadı. {Message}", connection.Name, ex.Message);
            _storeFailed = true;
        }
    }

    private static LiveValue Good(PlcTag tag, double value) => double.IsFinite(value)
        ? new LiveValue { TagId = tag.Id, Value = value, Quality = DataQuality.Good, ReadAtUtc = DateTime.UtcNow } : Bad(tag);

    private static LiveValue Bad(PlcTag tag) => new() { TagId = tag.Id, Quality = DataQuality.Bad };
}
