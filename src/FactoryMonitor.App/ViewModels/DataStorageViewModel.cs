using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.App.Services;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class DataStorageViewModel(
    IDatabaseManager database, CollectorLauncher collector, ILogger<DataStorageViewModel> logger) : PageViewModel("Veri saklama")
{
    [ObservableProperty] public partial string SizeText { get; set; } = "";
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsError { get; set; }
    [ObservableProperty] public partial bool IsPaused { get; set; }

    public string FilePath => database.FilePath;
    public bool CanControlCollector => collector.IsManaged;

    public string ModeText { get; } = Installation.Mode switch
    {
        InstallMode.Service => "Windows servisi olarak çalışıyor. Kimse oturum açmasa da veri toplanır.",
        InstallMode.User => "Bu kullanıcı oturum açtığında başlar. Program kapalıyken de çalışır, oturum kapanınca durur.",
        InstallMode.Portable => "Program açılınca başlar, kapatınca arka planda çalışmaya devam eder. Bilgisayar yeniden başlarsa programı açmak gerekir.",
        _ => "Geliştirme ortamı. Toplayıcı elle başlatılır.",
    };

    public override Task ActivateAsync()
    {
        (Message, IsError) = (null, false);
        long size = 0;
        foreach (var f in new[] { FilePath, FilePath + "-wal" })
            if (File.Exists(f)) size += new FileInfo(f).Length;
        SizeText = $"{size / 1048576.0:N1} MB";
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void OpenFolder() => Process.Start(new ProcessStartInfo(Path.GetDirectoryName(FilePath)!) { UseShellExecute = true })?.Dispose();

    [RelayCommand]
    private async Task BackupAsync()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Yedeği kaydet", Filter = "Veritabanı yedeği (*.db)|*.db", FileName = $"factory-monitor-{DateTime.Now:yyyy-MM-dd-HHmm}.db",
        };
        if (dialog.ShowDialog() != true) return;
        if (string.Equals(Path.GetFullPath(dialog.FileName), FilePath, StringComparison.OrdinalIgnoreCase))
        {
            (Message, IsError) = ("Yedek, kullanılan veritabanının üzerine yazılamaz.", true);
            return;
        }
        (Message, IsError) = ("Yedekleniyor…", false);
        try
        {
            await Task.Run(() => database.BackupAsync(dialog.FileName));
            Message = "Yedek alındı: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Yedek alınamadı");
            (Message, IsError) = ("Yedek alınamadı: " + ex.Message, true);
        }
    }

    [RelayCommand]
    private void ToggleCollector()
    {
        if (collector.IsPaused) collector.Resume(); else collector.Pause();
        IsPaused = collector.IsPaused;
    }
}
