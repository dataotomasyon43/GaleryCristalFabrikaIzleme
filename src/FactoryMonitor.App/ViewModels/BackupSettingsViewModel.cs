using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record BackupRow(string Time, string Size, string Result);

public sealed partial class BackupSettingsViewModel(IBackupService backup, ILogger<BackupSettingsViewModel> logger) : PageViewModel("Yedekleme")
{
    public const string RestoreText =
        "Geri yüklemek için programı ve veri toplamayı kapatıp yedek dosyasını veri klasörüne factory-monitor.db adıyla kopyalayın.";

    public ObservableCollection<BackupRow> Rows { get; } = [];
    public string Folder => backup.BackupFolder;

    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsError { get; set; }
    [NotifyPropertyChangedFor(nameof(NotBusy))]
    [ObservableProperty] public partial bool IsBusy { get; set; }

    public bool NotBusy => !IsBusy;

    public override async Task ActivateAsync()
    {
        try
        {
            var recent = await backup.GetRecentAsync(20);
            Rows.Clear();
            foreach (var b in recent)
                Rows.Add(new BackupRow(
                    b.StartedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                    b.SizeBytes is { } s ? $"{s / 1048576.0:N1} MB" : "-",
                    b.Outcome switch
                    {
                        BackupOutcome.Succeeded => "Başarılı",
                        BackupOutcome.Failed => "Başarısız: " + b.Error,
                        _ => "Sürüyor",
                    }));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Yedek geçmişi okunamadı");
            (Message, IsError) = ("Yedek geçmişi okunamadı: " + ex.Message, true);
        }
    }

    [RelayCommand]
    private async Task BackupNowAsync()
    {
        IsBusy = true;
        (Message, IsError) = ("Yedekleniyor…", false);
        try
        {
            var r = await Task.Run(() => backup.RunAsync());
            if (r.Outcome == BackupOutcome.Succeeded) (Message, IsError) = ("Yedek alındı: " + r.FilePath, false);
            else (Message, IsError) = ("Yedek alınamadı: " + r.Error, true);
            await ActivateAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Yedek alınamadı");
            (Message, IsError) = ("Yedek alınamadı: " + ex.Message, true);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        Directory.CreateDirectory(Folder);
        Process.Start(new ProcessStartInfo(Folder) { UseShellExecute = true })?.Dispose();
    }
}
