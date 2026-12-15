using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class UpdateViewModel : PageViewModel
{
    private readonly IUpdateChannel _channel;
    private readonly ILogger<UpdateViewModel> _logger;
    private bool _loading;
    private bool _closing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAvailable), nameof(BannerText), nameof(StatusText), nameof(IsError), nameof(CheckedText))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(CheckCommand))]
    public partial UpdateState State { get; set; } = UpdateState.Initial;

    [ObservableProperty] public partial bool AutoInstall { get; set; }
    [ObservableProperty] public partial int Hour { get; set; }

    /// <summary>Servis kurulumu başlatırken program kapanmalıdır.</summary>
    public event Action? CloseRequested;

    public UpdateViewModel(IUpdateChannel channel, ILogger<UpdateViewModel> logger) : base("Güncelleme")
    {
        (_channel, _logger) = (channel, logger);
        LoadSettings();
    }

    public string CurrentVersion { get; } = typeof(UpdateViewModel).Assembly.GetName().Version!.ToString(3);
    /// <summary>Taşınabilir sürüm kendini değiştiremez.</summary>
    public bool IsInstallable { get; } = Installation.Mode != InstallMode.Portable;
    public bool IsAvailable => State.Status is UpdateStatus.Available or UpdateStatus.Downloading;
    public bool IsError => State.Status == UpdateStatus.Failed;
    public string BannerText => State.Status == UpdateStatus.Downloading
        ? $"{State.AvailableVersion} sürümü indiriliyor…" : $"Yeni sürüm hazır: {State.AvailableVersion}";
    public string CheckedText => State.CheckedAtUtc is { } t ? $"Son denetim: {FactoryCalendar.Istanbul.ToLocal(t):dd.MM.yyyy HH:mm}" : "Henüz denetlenmedi";

    public string StatusText => State.Status switch
    {
        UpdateStatus.Checking => "Denetleniyor…",
        UpdateStatus.UpToDate => State.Message ?? "Program güncel.",
        UpdateStatus.Available => State.Message ?? $"{State.AvailableVersion} sürümü kurulmaya hazır.",
        UpdateStatus.Downloading => $"{State.AvailableVersion} sürümü indiriliyor…",
        UpdateStatus.Installing => "Kuruluyor, program yeniden açılacak…",
        UpdateStatus.Failed => State.Message ?? "Güncelleme tamamlanamadı.",
        _ => State.Message ?? "Servisten bilgi bekleniyor.",
    };

    public override Task ActivateAsync()
    {
        LoadSettings();
        return Task.CompletedTask;
    }

    /// <summary>Ana pencere saniyede bir çağırır.</summary>
    public void Refresh()
    {
        State = _channel.ReadState();
        if (State.Status != UpdateStatus.Installing || _closing) return;
        // Eski kalmış bir "kuruluyor" kaydı programı kapatmasın.
        if (State.CheckedAtUtc is not { } t || DateTime.UtcNow - t > TimeSpan.FromMinutes(1)) return;
        _closing = true;
        StartRelauncher();
        CloseRequested?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private void Check() => Send(UpdateRequest.Check);

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private void Install() => Send(UpdateRequest.Install);

    private bool CanCheck => State.Status is not (UpdateStatus.Checking or UpdateStatus.Downloading or UpdateStatus.Installing);
    private bool CanInstall => IsInstallable && (State.Status == UpdateStatus.Available || (IsError && State.AvailableVersion is not null));

    partial void OnAutoInstallChanged(bool value) => SaveSettings();
    partial void OnHourChanged(int value) => SaveSettings();

    private void LoadSettings()
    {
        _loading = true;
        (AutoInstall, Hour) = _channel.ReadSettings();
        _loading = false;
    }

    private void SaveSettings()
    {
        if (!_loading) Guard(() => _channel.WriteSettings(new(AutoInstall, Hour)));
    }

    private void Send(UpdateRequest request) => Guard(() => _channel.Send(request));

    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Güncelleme isteği yazılamadı");
            State = State with { Status = UpdateStatus.Failed, Message = "İstek yazılamadı: " + ex.Message };
        }
    }

    /// <summary>Kurulum sürecinin bitmesini bekleyip programı kullanıcının oturumunda yeniden açar.</summary>
    private void StartRelauncher()
    {
        var exe = Environment.ProcessPath!.Replace("'", "''");
        var script = "$s='FactoryMonitor-Setup*';"
            + "for($i=0;$i -lt 60 -and -not (Get-Process $s -EA 0);$i++){Start-Sleep 1};"
            + "while(Get-Process $s -EA 0){Start-Sleep 1};Start-Sleep 2;"
            + $"Start-Process -FilePath '{exe}'";
        try
        {
            Process.Start(new ProcessStartInfo("powershell.exe")
            {
                ArgumentList = { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", script },
                UseShellExecute = false, CreateNoWindow = true,
                // Çalışma klasörü program klasörü olursa kurulum klasörü silemez.
                WorkingDirectory = Path.GetTempPath(),
            });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException)
        {
            _logger.LogError(ex, "Program güncelleme sonrası kendiliğinden açılamayacak");
        }
    }
}
