using FactoryMonitor.Core.Plc;
using FactoryMonitor.Communication.Drivers;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Background;

/// <summary>Arayüzden gelen bağlantı testi ve ham okuma isteklerini yürütür.</summary>
public sealed class RawReadWorker(
    ICollectorStore store, IPlcReaderFactory readers, DatabaseReadiness readiness, ILogger<RawReadWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await readiness.WaitAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(700));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                foreach (var (id, request) in await store.GetPendingReadsAsync(stoppingToken))
                    await store.CompleteReadAsync(id, await ReadAsync(readers, request, stoppingToken), stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogDebug(ex, "Okuma istekleri işlenemedi");
            }
        }
    }

    public static async Task<RawReadResult> ReadAsync(IPlcReaderFactory readers, RawReadRequest r, CancellationToken ct)
    {
        if (!ModbusAddress.TryParse(r.Family, r.Address, out var address))
            return new(false, $"\"{r.Address}\" geçerli bir adres değil. Örnek: D21000, M0", false, []);
        try
        {
            await using var reader = await readers.ConnectAsync(PlcProtocol.ModbusTcp,
                new PlcEndpoint(r.IpAddress, r.Port, r.UnitId, r.TimeoutMs), ct);
            if (address.IsBit)
                return new(true, null, true, [(await reader.ReadBitsAsync(address.Area, address.Offset, 1, ct))[0] ? (ushort)1 : (ushort)0]);
            return new(true, null, false, await reader.ReadRegistersAsync(address.Area, address.Offset, Math.Clamp(r.Count, 1, 4), ct));
        }
        catch (Exception ex) when (ex is PlcConnectionException or PlcRequestRejectedException)
        {
            return new(false, ex.Message, address.IsBit, []);
        }
    }
}
