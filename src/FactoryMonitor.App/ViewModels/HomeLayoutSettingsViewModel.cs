using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.App.Services;
using FactoryMonitor.Application.History;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

/// <summary>
/// Ayarlardaki "Ana sayfa düzeni": ana sayfa ekran tasarımcısında düzenlenir. Eski kart listesi (T21) yalnız
/// varsayılan ana sayfa üretilirken okunur; gizli kartlar gizli, sıra aynı kalır.
/// </summary>
public sealed partial class HomeLayoutSettingsViewModel(
    IHomeScreenStore screenStore, IHomeLayoutStore layoutStore, ScreenLoader screens, IConfigurationStore configuration, IDashboardService dashboard,
    IImagePicker images, ConsumptionService consumption, TimeProvider time, ILogger<HomeLayoutSettingsViewModel> logger)
    : EditorViewModel("Ana sayfa düzeni", logger)
{
    [ObservableProperty] public partial string Status { get; set; } = "";

    /// <summary>Tasarım penceresini açar; pencere kapanınca döner.</summary>
    public event Action<DesignerViewModel>? DesignerRequested;

    public override Task ActivateAsync() => GuardAsync(async () =>
    {
        await ReloadAsync();
        Show(null);
    });

    private async Task ReloadAsync()
    {
        var (published, draft) = await Task.Run(async () => (await screenStore.LoadPublishedAsync(), await screenStore.LoadDraftAsync()));
        Status = (published, draft) switch
        {
            (null, null) => "Standart ana sayfa gösteriliyor.",
            (null, _) => "Standart ana sayfa gösteriliyor, kaydedilmiş taslak var.",
            (_, null) => "Tasarlanmış ana sayfa yayında.",
            _ => "Tasarlanmış ana sayfa yayında, yayınlanmamış taslak var.",
        };
    }

    [RelayCommand]
    private Task EditAsync() => GuardAsync(async () =>
    {
        Show(null);
        var designer = new DesignerViewModel(null, screens, configuration, dashboard, images, logger, new HomeDesignTarget(screenStore, layoutStore, consumption, time));
        await designer.LoadAsync();
        DesignerRequested?.Invoke(designer);
        await ReloadAsync();
    });
}
