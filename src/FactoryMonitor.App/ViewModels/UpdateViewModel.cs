using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.App.Services;
using FactoryMonitor.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;

namespace FactoryMonitor.App.ViewModels;

/// <summary>
/// Elle güncelleme (Velopack + GitHub Releases). Kendiliğinden denetlemez ve kurmaz:
/// kullanıcı "Güncellemeleri denetle" der, yeni sürüm varsa indirir, "Güncelle ve yeniden başlat" ile kurar.
/// </summary>
public sealed partial class UpdateViewModel : PageViewModel
{
    public const string RepositoryUrl = "https://github.com/" + Installation.Repository;

    private readonly UpdateManager _manager = new(new GithubSource(RepositoryUrl, accessToken: null, prerelease: false));
    private readonly CollectorLauncher _collector;
    private readonly ILogger<UpdateViewModel> _logger;
    private UpdateInfo? _pending;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand), nameof(InstallCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BannerText))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    public partial string? AvailableVersion { get; set; }

    [ObservableProperty] public partial string StatusText { get; set; }
    [ObservableProperty] public partial bool IsError { get; set; }
    [ObservableProperty] public partial string CheckedText { get; set; } = "Henüz denetlenmedi";

    public UpdateViewModel(CollectorLauncher collector, ILogger<UpdateViewModel> logger) : base("Güncelleme")
    {
        (_collector, _logger) = (collector, logger);
        StatusText = _manager.IsInstalled
            ? "Yeni sürüm olup olmadığını görmek için denetle."
            : "Geliştirme derlemesi: güncelleme yalnızca kurulu programda çalışır.";
    }

    public string CurrentVersion => _manager.CurrentVersion?.ToString()
        ?? typeof(UpdateViewModel).Assembly.GetName().Version!.ToString(3);

    public bool IsAvailable => AvailableVersion is not null;
    public string BannerText => $"Yeni sürüm hazır: {AvailableVersion}";

    partial void OnAvailableVersionChanged(string? value) => OnPropertyChanged(nameof(IsAvailable));

    private bool CanCheck => !IsBusy && _manager.IsInstalled;
    private bool CanInstall => !IsBusy && _pending is not null;

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        (IsBusy, IsError, StatusText) = (true, false, "Denetleniyor…");
        try
        {
            var info = await _manager.CheckForUpdatesAsync();
            CheckedText = $"Son denetim: {DateTime.Now:dd.MM.yyyy HH:mm}";
            if (info is null)
            {
                (_pending, AvailableVersion, StatusText) = (null, null, $"Program güncel (v{CurrentVersion}).");
                return;
            }
            var version = info.TargetFullRelease.Version.ToString();
            StatusText = $"v{version} indiriliyor…";
            await _manager.DownloadUpdatesAsync(info);
            (_pending, AvailableVersion, StatusText) = (info, version, $"v{version} indirildi. Kurmak için \"Güncelle ve yeniden başlat\".");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Güncelleme denetlenemedi");
            (IsError, StatusText) = (true, "Güncelleme denetlenemedi: " + ex.Message);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private void Install()
    {
        if (_pending is null) return;
        (IsBusy, StatusText) = (true, "Kuruluyor, program yeniden açılacak…");
        try
        {
            // Toplayıcı dosyaları kilitler; yeni sürüm açılınca CollectorLauncher yeniden başlatır.
            _collector.Pause();
            Program.StopCollector();
            _manager.ApplyUpdatesAndRestart(_pending);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Güncelleme kurulamadı");
            _collector.Resume();
            (IsBusy, IsError, StatusText) = (false, true, "Güncelleme kurulamadı: " + ex.Message);
        }
    }
}
