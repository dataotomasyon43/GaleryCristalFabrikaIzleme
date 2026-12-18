using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class HomeCardRow(string id, string title, bool visible) : ObservableObject
{
    public string Id { get; } = id;
    public string Title { get; } = title;
    [ObservableProperty] public partial bool IsVisible { get; set; } = visible;
}

public sealed partial class HomeLayoutSettingsViewModel(IHomeLayoutStore store, ILogger<HomeLayoutSettingsViewModel> logger)
    : EditorViewModel("Ana sayfa düzeni", logger)
{
    public ObservableCollection<HomeCardRow> Rows { get; } = [];

    public override Task ActivateAsync() => GuardAsync(async () =>
    {
        Fill(await Task.Run(() => store.LoadAsync()));
        Show(null);
    });

    private void Fill(HomeLayout layout)
    {
        Rows.Clear();
        foreach (var c in layout.Cards) Rows.Add(new HomeCardRow(c.Id, HomeLayout.TitleOf(c.Id), c.Visible));
    }

    /// <summary>Ekrandaki satırlardan düzen üretir.</summary>
    public HomeLayout ToLayout() => new([.. Rows.Select(r => new HomeCardSetting(r.Id, r.IsVisible))]);

    [RelayCommand]
    private void MoveUp(HomeCardRow? row) => Move(row, -1);

    [RelayCommand]
    private void MoveDown(HomeCardRow? row) => Move(row, 1);

    private void Move(HomeCardRow? row, int delta)
    {
        if (row is null) return;
        var from = Rows.IndexOf(row);
        var to = from + delta;
        if (from < 0 || to < 0 || to >= Rows.Count) return;
        Rows.Move(from, to);
        Show(null);
    }

    [RelayCommand]
    private void ResetToDefault()
    {
        Fill(HomeLayout.Default);
        Show("Varsayılan düzen yüklendi. Kaydet ile uygulanır.");
    }

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        var layout = ToLayout();
        await Task.Run(() => store.SaveAsync(layout));
        Show("Kaydedildi. Ana sayfaya dönünce uygulanır.");
    });
}
