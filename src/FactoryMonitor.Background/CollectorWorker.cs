using FactoryMonitor.Communication.Drivers;
using FactoryMonitor.Communication.Polling;
using FactoryMonitor.Communication.Simulation;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Background;

/// <summary>Etkin PLC'ler için birer okuma döngüsü başlatır. Ayar değişince servis yeniden başlatılmadan uygulanır.</summary>
public sealed class CollectorWorker(
    ICollectorStore store, IPlcReaderFactory readers, ICollectorLease lease, DatabaseReadiness readiness, ILoggerFactory loggers) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SimulationInterval = TimeSpan.FromSeconds(2);

    private readonly ILogger _logger = loggers.CreateLogger<CollectorWorker>();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await readiness.WaitAsync(stoppingToken);
        string? signature = null;
        var running = Task.CompletedTask;
        CancellationTokenSource? scope = null;
        try
        {
            while (true)
            {
                try
                {
                    if (!await lease.HoldAsync(stoppingToken))
                    {
                        // Kilit başka bilgisayardaki serviste veya veritabanı kapalı: aynı PLC iki kez okunmaz.
                        if (signature is not null)
                        {
                            _logger.LogWarning("Veri toplama kilidi kaybedildi, okuma durduruldu");
                            await scope!.CancelAsync();
                            await running;
                            signature = null;
                        }
                        await Task.Delay(CheckInterval, stoppingToken);
                        continue;
                    }
                    var config = await store.GetConfigurationAsync(stoppingToken);
                    if (config.Signature != signature)
                    {
                        if (scope is not null) await scope.CancelAsync();
                        await running;
                        scope?.Dispose();
                        scope = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                        if (!config.SimulationEnabled) await store.ClearSimulatedAsync(stoppingToken);
                        running = Start(config, scope.Token);
                        signature = config.Signature;
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogWarning("Yapılandırma okunamadı, mevcut okumalar sürüyor. {Message}", ex.Message);
                }
                await Task.Delay(CheckInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            await running;
            scope?.Dispose();
        }
    }

    private Task Start(CollectorConfiguration config, CancellationToken ct)
    {
        if (config.SimulationEnabled)
        {
            _logger.LogWarning("SİMÜLASYON etkin. PLC'ler okunmuyor.");
            return SimulateAsync(config.Bindings, ct);
        }
        var enabled = config.Connections.Where(c => c.IsEnabled && c.IpAddress is not null).ToList();
        _logger.LogInformation("{Count} PLC bağlantısı okunacak", enabled.Count);
        return Task.WhenAll(enabled.Select(c => new PlcPoller(c,
            [.. config.Bindings.Where(b => b.Tag.ConnectionId == c.Id).Select(b => b.Tag)],
            readers, store, loggers.CreateLogger<PlcPoller>()).RunAsync(ct)));
    }

    private async Task SimulateAsync(IReadOnlyList<TagBinding> bindings, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await store.WriteLiveAsync(PlantSimulator.Generate(bindings, DateTime.UtcNow), ct);
                await Task.Delay(SimulationInterval, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                _logger.LogWarning("Simülasyon değeri yazılamadı. {Message}", ex.Message);
                await Task.Delay(CheckInterval, CancellationToken.None);
            }
        }
    }
}
