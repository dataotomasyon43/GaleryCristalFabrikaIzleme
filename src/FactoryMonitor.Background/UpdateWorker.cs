using System.Diagnostics;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Infrastructure;
using FactoryMonitor.Infrastructure.Configuration;

namespace FactoryMonitor.Background;

/// <summary>
/// Yeni sürümü denetler ve kurar. Servis kipinde kurulum dosyası, normal kullanıcıların yazamadığı program klasörüne
/// indirilir; böylece doğrulama ile çalıştırma arasında değiştirilemez. Taşınabilir kipte yalnızca haber verilir.
/// </summary>
public sealed class UpdateWorker(IUpdateChannel channel, IReleaseSource releases, ILogger<UpdateWorker> logger) : BackgroundService
{
    private const string AppProcess = "MYG.FactoryMonitor";
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    private readonly string _version = typeof(UpdateWorker).Assembly.GetName().Version!.ToString(3);
    private ReleaseInfo? _release;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (Installation.Mode == InstallMode.Development)
        {
            Try(() => channel.WriteState(new(UpdateStatus.Unknown, _version, Message: "Güncelleme yalnızca kurulu programda çalışır.")));
            return;
        }
        Try(() => channel.WriteState(UpdatePolicy.AfterRestart(channel.ReadState(), _version)));
        Try(CleanDownloads);

        var nextCheck = DateTime.UtcNow.AddSeconds(20);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var request = channel.Take();
                if (request == UpdateRequest.Check || DateTime.UtcNow >= nextCheck)
                {
                    nextCheck = DateTime.UtcNow + CheckInterval;
                    await CheckAsync(stoppingToken);
                }
                var local = FactoryCalendar.Istanbul.ToLocal(DateTime.UtcNow);
                if (request == UpdateRequest.Install || UpdatePolicy.ShouldAutoInstall(channel.ReadState(), channel.ReadSettings(), local))
                    await InstallAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Güncelleme işlemi tamamlanamadı");
                var message = ex is HttpRequestException ? "Güncelleme sunucusuna ulaşılamadı. İnternet bağlantısını kontrol edin." : ex.Message;
                Try(() => channel.WriteState(new(UpdateStatus.Failed, _version, _release?.Version.ToString(3), message, DateTime.UtcNow,
                    _release?.Version.ToString(3))));
            }
        }
    }

    private async Task CheckAsync(CancellationToken ct)
    {
        var failed = channel.ReadState().FailedVersion;
        _release = null;
        channel.WriteState(new(UpdateStatus.Checking, _version, FailedVersion: failed));
        var latest = await releases.GetLatestAsync(ct);
        if (latest is null || latest.Version <= Version.Parse(_version))
        {
            channel.WriteState(new(UpdateStatus.UpToDate, _version, CheckedAtUtc: DateTime.UtcNow,
                Message: latest is null ? "Yayınlanmış sürüm bulunamadı." : null));
            return;
        }
        _release = latest;
        logger.LogInformation("Yeni sürüm bulundu: {Version}", latest.Version);
        channel.WriteState(new(UpdateStatus.Available, _version, latest.Version.ToString(3), CheckedAtUtc: DateTime.UtcNow, FailedVersion: failed,
            Message: Installation.Mode == InstallMode.Portable ? "Yeni zip dosyasını indirip App ve Service klasörlerinin üzerine çıkarın." : null));
    }

    private async Task InstallAsync(CancellationToken ct)
    {
        if (Installation.Mode == InstallMode.Portable) return;
        if (_release is null) await CheckAsync(ct);
        if (_release is not { } release) return;
        var target = release.Version.ToString(3);

        channel.WriteState(new(UpdateStatus.Downloading, _version, target, CheckedAtUtc: DateTime.UtcNow));
        Directory.CreateDirectory(DownloadDirectory);
        var setup = Path.Combine(DownloadDirectory, release.AssetName);
        await releases.DownloadAsync(release, setup, ct);

        // Arayüz bu durumu görünce kendini kapatır ve kurulum bitince yeniden açılır.
        channel.WriteState(new(UpdateStatus.Installing, _version, target, CheckedAtUtc: DateTime.UtcNow));
        for (var i = 0; i < 15 && Process.GetProcessesByName(AppProcess).Length > 0; i++) await Task.Delay(1000, ct);
        foreach (var p in Process.GetProcessesByName(AppProcess)) Try(p.Kill);

        logger.LogInformation("{Version} kuruluyor", target);
        var log = Path.Combine(InfrastructureServices.DataDirectory, "logs", $"setup-{target}.log");
        Process.Start(new ProcessStartInfo(setup)
        {
            ArgumentList = { Installation.Mode == InstallMode.Service ? "/ALLUSERS" : "/CURRENTUSER", "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", $"/LOG={log}" },
            UseShellExecute = false,
        });
        // Kurulum bu servisi durdurup yenisini başlatır. Durdurmadıysa kurulum başarısızdır.
        await Task.Delay(TimeSpan.FromMinutes(5), ct);
        throw new InvalidOperationException("Güncelleme kurulamadı. Ayrıntı: " + log);
    }

    private static string DownloadDirectory => Path.Combine(Installation.Root, "Updates");

    private static void CleanDownloads()
    {
        if (Directory.Exists(DownloadDirectory)) Directory.Delete(DownloadDirectory, recursive: true);
    }

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) { logger.LogWarning(ex, "Güncelleme durumu işlenemedi"); }
    }
}
