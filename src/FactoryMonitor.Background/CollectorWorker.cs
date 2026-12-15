using System.Text.Json;
using FactoryMonitor.Communication.Drivers;
using FactoryMonitor.Communication.Polling;
using FactoryMonitor.Communication.Simulation;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Background;

/// <summary>Etkin PLC'ler için birer okuma döngüsü başlatır. Ayar değişince servis yeniden başlatılmadan uygulanır.</summary>
public sealed class CollectorWorker(
    ICollectorStore store, IPlcReaderFactory readers, DatabaseReadiness readiness, ILoggerFactory loggers) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SimulationInterval = TimeSpan.FromSeconds(2);

    private readonly ILogger _logger = loggers.CreateLogger<CollectorWorker>();

    private sealed record Job(string Signature, CancellationTokenSource Stop, Task Run);

    /// <summary>Anahtar PLC bağlantısının numarasıdır; simülasyon tek iş olarak sıfır numarayla çalışır.</summary>
    private readonly Dictionary<int, Job> _jobs = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await readiness.WaitAsync(stoppingToken);
        string? signature = null;
        try
        {
            while (true)
            {
                try
                {
                    var config = await store.GetConfigurationAsync(stoppingToken);
                    if (config.Signature != signature)
                    {
                        await ApplyAsync(config, stoppingToken);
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
            await StopAsync(_jobs.Keys);
        }
    }

    /// <summary>Yalnızca tanımı değişen PLC'nin okuması yeniden başlatılır, diğerleri kesilmez.</summary>
    private async Task ApplyAsync(CollectorConfiguration config, CancellationToken ct)
    {
        var wanted = new Dictionary<int, (string Signature, Func<CancellationToken, Task> Run)>();
        if (config.SimulationEnabled)
            wanted[0] = (config.Signature, t => SimulateAsync(config.Bindings, t));
        else
            foreach (var c in config.Connections.Where(c => c.IsEnabled && c.IpAddress is not null))
            {
                PlcTag[] tags = [.. config.Bindings.Where(b => b.Tag.ConnectionId == c.Id).Select(b => b.Tag)];
                wanted[c.Id] = (JsonSerializer.Serialize(new { c, tags }),
                    t => new PlcPoller(c, tags, readers, store, loggers.CreateLogger<PlcPoller>()).RunAsync(t));
            }

        await StopAsync(_jobs.Where(j => !wanted.TryGetValue(j.Key, out var w) || w.Signature != j.Value.Signature).Select(j => j.Key));
        if (config.SimulationEnabled) _logger.LogWarning("SİMÜLASYON etkin. PLC'ler okunmuyor.");
        else
        {
            await store.ClearSimulatedAsync(ct);
            _logger.LogInformation("{Count} PLC bağlantısı okunacak", wanted.Count);
        }
        foreach (var (id, (signature, run)) in wanted)
        {
            if (_jobs.ContainsKey(id)) continue;
            var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _jobs[id] = new Job(signature, stop, run(stop.Token));
        }
    }

    private async Task StopAsync(IEnumerable<int> ids)
    {
        Job[] jobs = [.. ids.ToList().Select(id => { _jobs.Remove(id, out var job); return job!; })];
        foreach (var job in jobs) await job.Stop.CancelAsync();
        await Task.WhenAll(jobs.Select(j => j.Run));
        foreach (var job in jobs) job.Stop.Dispose();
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
