using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.App.Services;
using FactoryMonitor.Application.History;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class NavItem(string title, string icon, Func<PageViewModel?> page) : ObservableObject
{
    public string Title { get; } = title;
    public string Icon { get; } = icon;
    public Func<PageViewModel?> Page { get; } = page;
    public int? MachineId { get; init; }
    [ObservableProperty] public partial bool IsSelected { get; set; }
    [ObservableProperty] public partial MachineRunState RunState { get; set; }
}

public sealed partial class MainViewModel : ObservableObject
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    private readonly IDashboardService _dashboard;
    private readonly IDatabaseManager _database;
    private readonly ILogger<MainViewModel> _logger;
    private readonly DashboardViewModel _home;
    private readonly SettingsViewModel _settings;
    /// <summary>Ayarlar yan menüde değil, başlıktaki dişli simgesiyle açılır.</summary>
    private readonly NavItem _settingsItem;
    private readonly EventHistoryViewModel _events;
    private readonly EnergyAnalysisViewModel _energy;
    private readonly ReportsViewModel _reports;
    private readonly IBrandingStore _brandingStore;
    private readonly CollectorLauncher _collector;
    private readonly ScreenLoader _screens;
    private FactorySnapshot? _last;

    public BrandViewModel Brand { get; }
    public UpdateViewModel Update { get; }
    /// <summary>Başlıktaki alarm sayısı da buradan okunur.</summary>
    public AlarmsViewModel Alarms { get; }

    public ObservableCollection<NavItem> MainItems { get; }
    public ObservableCollection<NavItem> MachineItems { get; } = [];

    [ObservableProperty] public partial PageViewModel CurrentPage { get; set; }
    [ObservableProperty] public partial string Clock { get; set; } = "";
    [ObservableProperty] public partial DataQuality DatabaseStatus { get; set; } = DataQuality.NoData;
    [ObservableProperty] public partial DataQuality CollectorStatus { get; set; } = DataQuality.NoData;
    [ObservableProperty] public partial DataQuality EnergyPlcStatus { get; set; } = DataQuality.NoData;
    [ObservableProperty] public partial string? DatabaseError { get; set; }
    [ObservableProperty] public partial bool IsSimulated { get; set; }

    public MainViewModel(IDashboardService dashboard, IDatabaseManager database, SettingsViewModel settings, CollectorLauncher collector,
        ScreenLoader screens, BrandViewModel brand, IBrandingStore brandingStore, UpdateViewModel update, EventHistoryViewModel events, EnergyAnalysisViewModel energy,
        ReportsViewModel reports, AlarmsViewModel alarms, ConsumptionService consumption, TimeProvider time, ILogger<DashboardViewModel> homeLogger, ILogger<MainViewModel> logger)
    {
        Alarms = alarms;
        (_events, _energy, _reports) = (events, energy, reports);
        (_dashboard, _database, _settings, _logger) = (dashboard, database, settings, logger);
        (Brand, _brandingStore, Update) = (brand, brandingStore, update);
        _home = new DashboardViewModel(OpenMachine, consumption, time, homeLogger);
        _collector = collector;
        _screens = screens;

        NavItem Planned(string title, string icon, string phase, string text)
        {
            var page = new PlannedPageViewModel(title, icon, phase, text);
            return new NavItem(title, icon, () => page);
        }
        MainItems =
        [
            new("Ana Sayfa", "LayoutDashboard", () => _home),
            new("Enerji Analizi", "ChartColumn", () => _energy),
            Planned("Üretim Analizi", "ChartLine", "Faz 9", "Tonaj, çalışma ve duruş süreleri, ton başına enerji."),
            new("Raporlar", "FileText", () => _reports),
            new("Alarmlar", "BellRing", () => Alarms),
            new("Olay Geçmişi", "History", () => _events),
        ];
        _settingsItem = new("Ayarlar", "Settings", () => _settings);
        CurrentPage = _home;
        MainItems[0].IsSelected = true;
    }

    [RelayCommand]
    private async Task NavigateAsync(NavItem item)
    {
        if (item.Page() is not { } page) return;
        foreach (var i in MainItems.Concat(MachineItems)) i.IsSelected = i == item;
        if (page != _settings) _settings.Lock.Lock();
        CurrentPage = page;
        await page.ActivateAsync();
    }

    [RelayCommand]
    private async Task OpenStorageSettingsAsync()
    {
        await NavigateAsync(_settingsItem);
        await _settings.OpenStorageAsync();
    }

    [RelayCommand]
    private Task OpenSettingsAsync() => NavigateAsync(_settingsItem);

    [RelayCommand]
    private Task OpenAlarmsAsync() => NavigateAsync(MainItems.First(i => i.Title == "Alarmlar"));

    private void OpenMachine(int id)
    {
        if (MachineItems.FirstOrDefault(m => m.MachineId == id) is { } item) NavigateCommand.Execute(item);
    }

    /// <summary>Pencere açık kaldığı sürece çalışır. Veritabanı kopması döngüyü durdurmaz.</summary>
    public async Task RunAsync(CancellationToken ct)
    {
        var ready = false;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!ready)
                {
                    var r = await Task.Run(() => _database.InitializeAsync(ct), ct);
                    ready = r.Success;
                    if (ready) Brand.Current = await Task.Run(() => _brandingStore.LoadAsync(ct), ct);
                    else ShowDatabaseError(r.Message);
                }
                if (ready)
                {
                    Apply(await Task.Run(() => _dashboard.GetSnapshotAsync(ct), ct));
                    await Alarms.RefreshActiveAsync(); // hata kendi içinde loglanır, döngüyü durdurmaz
                    await Task.Run(() => _screens.Service.RefreshAsync(ct), ct);
                    if (CurrentPage is MachineDetailViewModel machine) await machine.RefreshScreenAsync();
                    else await Task.Run(() => _screens.Service.ReadAsync([], ct), ct); // trend geçmişi birikmeye devam etsin
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                if (ready) _logger.LogWarning(ex, "Canlı veriler okunamadı");
                ready = false;
                ShowDatabaseError("Veritabanı okunamadı, yeniden deneniyor.");
            }
            catch (OperationCanceledException) { return; }

            try { await Task.Delay(ready ? RefreshInterval : RetryInterval, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    public void Tick()
    {
        Clock = FactoryCalendar.Istanbul.ToLocal(DateTime.UtcNow).ToString("d MMMM yyyy dddd  HH:mm:ss");
    }

    private void Apply(FactorySnapshot s)
    {
        _last = s;
        DatabaseStatus = DataQuality.Good;
        DatabaseError = null;
        CollectorStatus = s.IsCollectorAlive ? DataQuality.Good
            : s.CollectorHeartbeatUtc is null ? DataQuality.NoData : DataQuality.Disconnected;
        if (!s.IsCollectorAlive) _collector.EnsureRunning();
        Show(s);
    }

    private void ShowDatabaseError(string message)
    {
        DatabaseStatus = DataQuality.Disconnected;
        CollectorStatus = DataQuality.NoData;
        DatabaseError = message;
        if (_last is not null) Show(_last.AsStale());
        (CurrentPage as MachineDetailViewModel)?.MarkStale();
    }

    private void Show(FactorySnapshot s)
    {
        IsSimulated = s.HasSimulatedData;
        var links = s.Machines.Select(m => m.EnergyLink).ToHashSet();
        EnergyPlcStatus = links.Count == 0 ? DataQuality.NoData
            : links.Contains(DataQuality.Good) ? DataQuality.Good : links.Min();

        SyncMachines(s);
        _home.Update(s);
        if (CurrentPage != _home) CurrentPage.Update(s);
    }

    private void SyncMachines(FactorySnapshot s)
    {
        var current = MachineItems.Select(i => (i.MachineId, i.Title, i.Icon));
        if (!current.SequenceEqual(s.Machines.Select(m => ((int?)m.Machine.Id, m.Machine.Name, m.Machine.Icon))))
        {
            var selected = (CurrentPage as MachineDetailViewModel)?.MachineId;
            MachineItems.Clear();
            foreach (var m in s.Machines)
            {
                var id = m.Machine.Id;
                MachineItems.Add(new NavItem(m.Machine.Name, m.Machine.Icon,
                    () => _last?.Machines.FirstOrDefault(x => x.Machine.Id == id) is { } x
                        ? new MachineDetailViewModel(DatabaseError is null ? x : x.AsStale(), _screens) : null)
                { MachineId = id, IsSelected = id == selected });
            }
            // Açık olan makine pasife alındıysa ana sayfaya dönülür.
            if (selected is not null && MachineItems.All(i => i.MachineId != selected)) NavigateCommand.Execute(MainItems[0]);
        }
        for (var i = 0; i < MachineItems.Count; i++) MachineItems[i].RunState = s.Machines[i].RunState;
    }
}
