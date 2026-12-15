using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.App.Services;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Time;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class ScreenRow(Machine machine, ScreenVersion? published, ScreenVersion? draft) : ObservableObject
{
    public Machine Machine { get; } = machine;
    public bool IsPublished { get; } = published is not null;
    public string Status { get; } = (published, draft) switch
    {
        (null, null) => "Standart ekran",
        (null, _) => "Standart ekran, kaydedilmiş taslak var",
        ({ } p, null) => $"Sürüm {p.Version} yayında ({Date(p.PublishedAtUtc)})",
        ({ } p, _) => $"Sürüm {p.Version} yayında ({Date(p.PublishedAtUtc)}), yayınlanmamış taslak var",
    };
    [ObservableProperty] public partial bool IsConfirming { get; set; }

    private static string Date(DateTime? utc) => utc is { } t ? FactoryCalendar.Istanbul.ToLocal(t).ToString("d MMM HH:mm") : "";
}

public sealed partial class ScreenSettingsViewModel(
    ScreenLoader screens, IConfigurationStore configuration, IDashboardService dashboard, IImagePicker images, ILogger<ScreenSettingsViewModel> logger)
    : EditorViewModel("Ekran tasarımcısı", logger)
{
    [ObservableProperty] public partial IReadOnlyList<ScreenRow> Rows { get; set; } = [];

    /// <summary>Tasarım penceresini açar; pencere kapanınca döner.</summary>
    public event Action<DesignerViewModel>? DesignerRequested;

    public override Task ActivateAsync() => GuardAsync(ReloadAsync);

    private async Task ReloadAsync()
    {
        var (machines, versions) = await Task.Run(async () => (await configuration.GetMachinesAsync(), await screens.Service.Store.GetVersionsAsync()));
        Rows = [.. machines.Select(m => new ScreenRow(m,
            versions.FirstOrDefault(v => v.MachineId == m.Id && v.Status == LayoutStatus.Published),
            versions.FirstOrDefault(v => v.MachineId == m.Id && v.Status == LayoutStatus.Draft)))];
    }

    [RelayCommand]
    private Task DesignAsync(ScreenRow row) => GuardAsync(async () =>
    {
        Show(null);
        var designer = new DesignerViewModel(row.Machine, screens, configuration, dashboard, images, logger);
        await designer.LoadAsync();
        DesignerRequested?.Invoke(designer);
        await ReloadAsync();
    });

    [RelayCommand]
    private Task UnpublishAsync(ScreenRow row) => GuardAsync(async () =>
    {
        if (!row.IsConfirming) { row.IsConfirming = true; return; }
        await Task.Run(() => screens.Service.Store.UnpublishAsync(row.Machine.Id));
        await ReloadAsync();
        Show($"{row.Machine.Name} standart ekrana döndü. Tasarım eski sürümler arasında duruyor.");
    });
}
