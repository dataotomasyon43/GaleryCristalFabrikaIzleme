using FactoryMonitor.App.Controls;
using FactoryMonitor.App.Services;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FactoryMonitor.Application.History;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Designer;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public abstract class PageViewModel(string title) : ObservableObject
{
    public string Title { get; } = title;

    /// <summary>Her yenilemede ana pencere tarafından çağrılır.</summary>
    public virtual void Update(FactorySnapshot snapshot) { }

    public virtual Task ActivateAsync() => Task.CompletedTask;
}

/// <summary>Sonraki fazlarda geliştirilecek sayfa. Çalışıyormuş izlenimi vermez.</summary>
public sealed class PlannedPageViewModel(string title, string icon, string phase, string description) : PageViewModel(title)
{
    public string Icon { get; } = icon;
    public string Phase { get; } = phase;
    public string Description { get; } = description;
}

public sealed partial class MachineCardViewModel(MachineSnapshot initial, Action<int> open) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Power), nameof(CurrentHour), nameof(Today), nameof(GasToday))]
    public partial MachineSnapshot Snapshot { get; set; } = initial;

    public Reading Power => Snapshot[EnergyMetric.ActivePower];
    public Reading CurrentHour => Snapshot[EnergyMetric.CurrentHour];
    public Reading Today => Snapshot[EnergyMetric.Today];
    public Reading GasToday => Snapshot[GasMetric.Today];

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Open() => open(Snapshot.Machine.Id);
}

/// <summary>Ana sayfadaki bir KPI kartı.</summary>
public abstract class HomeCardViewModel(string id, string title) : ObservableObject
{
    public string Id { get; } = id;
    public string Title { get; } = title;
}

public sealed partial class ReadingCardViewModel(string id, string title, string unit, int decimals) : HomeCardViewModel(id, title)
{
    public string Unit { get; } = unit;
    public int Decimals { get; } = decimals;
    [ObservableProperty] public partial Reading Reading { get; set; } = Reading.None;
}

public sealed partial class TextCardViewModel(string id, string title) : HomeCardViewModel(id, title)
{
    [ObservableProperty] public partial string Text { get; set; } = "–";
}

/// <summary>
/// Ana sayfa. Tasarımcıda yayınlanmış ana sayfa varsa o çizilir; yoksa kartlar, makineler ve grafiklerden oluşan standart sayfa gösterilir.
/// </summary>
public sealed partial class DashboardViewModel(Action<int> openMachine, ConsumptionService consumption, IHomeLayoutStore layoutStore, IHomeScreenStore screenStore,
    ScreenLoader screens, TimeProvider time, ILogger<DashboardViewModel> logger) : PageViewModel("Ana Sayfa")
{
    private IReadOnlyList<MachineInfo> _machines = [];
    private DateTimeOffset _lastChartLoad = DateTimeOffset.MinValue;
    private bool _chartsLoading, _screenLoading, _activated;
    private IReadOnlyDictionary<string, HomeChartData> _charts = new Dictionary<string, HomeChartData>();

    /// <summary>Yayınlanmış ana sayfa tasarımı; yoksa null ve standart sayfa gösterilir.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScreen))]
    public partial IReadOnlyList<ScreenItem>? Screen { get; set; }

    [ObservableProperty] public partial ScreenData ScreenData { get; set; } = ScreenData.Empty;

    public bool HasScreen => Screen is not null;

    public void OpenMachine(int id) => openMachine(id);

    public ObservableCollection<MachineCardViewModel> Machines { get; } = [];

    [ObservableProperty] public partial Reading Power { get; set; } = Reading.None;
    [ObservableProperty] public partial Reading ElectricityToday { get; set; } = Reading.None;
    [ObservableProperty] public partial Reading GasToday { get; set; } = Reading.None;
    [ObservableProperty] public partial Reading ElectricityMonth { get; set; } = Reading.None;
    [ObservableProperty] public partial Reading GasMonth { get; set; } = Reading.None;
    [ObservableProperty] public partial string RunningText { get; set; } = "–";

    [ObservableProperty] public partial IReadOnlyList<ChartSeries>? Last24hSeries { get; set; }
    [ObservableProperty] public partial IReadOnlyList<string>? Last24hLabels { get; set; }
    [ObservableProperty] public partial IReadOnlyList<ChartSeries>? TodayByMachineSeries { get; set; }
    [ObservableProperty] public partial IReadOnlyList<string>? TodayByMachineLabels { get; set; }

    /// <summary>Düzene göre oluşturulan KPI kartları; gizli kartlar yoktur.</summary>
    public ObservableCollection<HomeCardViewModel> Cards { get; } = [];

    private IReadOnlyList<string>? _cardIds;
    private FactorySnapshot? _lastSnapshot;

    public override async Task ActivateAsync()
    {
        await LoadLayoutAsync();
        await LoadScreenAsync();
        if (!_chartsLoading) await LoadChartsAsync();
    }

    /// <summary>Tasarımcıda yayınlanan ana sayfayı okur. Okunamazsa eldeki görünüm korunur.</summary>
    private async Task LoadScreenAsync()
    {
        try
        {
            Screen = await Task.Run(() => screenStore.LoadPublishedAsync());
            if (_lastSnapshot is { } s) await RefreshScreenAsync(s);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ana sayfa tasarımı okunamadı");
        }
    }

    private async Task RefreshScreenAsync(FactorySnapshot s)
    {
        if (Screen is not { } items || _screenLoading) return;
        _screenLoading = true;
        var home = HomeCharts.CreateData(s, _charts);
        try
        {
            ScreenData = await screens.ReadHomeAsync(items, home);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Tag değerleri okunamasa da kartlar ve makineler eldeki anlık görüntüyle gösterilir; eski değer güncel gibi görünmez.
            logger.LogDebug(ex, "Ana sayfa tag değerleri okunamadı");
            ScreenData = ScreenData.AsStale() with { Home = home };
        }
        finally
        {
            _screenLoading = false;
        }
    }

    private async Task LoadLayoutAsync()
    {
        try
        {
            var layout = await Task.Run(() => layoutStore.LoadAsync());
            BuildCards([.. layout.VisibleIds]);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ana sayfa düzeni okunamadı");
            if (_cardIds is null) BuildCards([.. HomeLayout.Default.VisibleIds]);
        }
    }

    private void BuildCards(IReadOnlyList<string> ids)
    {
        if (_cardIds is not null && _cardIds.SequenceEqual(ids)) return;
        _cardIds = ids;
        Cards.Clear();
        foreach (var id in ids) Cards.Add(CreateCard(id));
        if (_lastSnapshot is { } s) ApplyCards(s);
    }

    private static HomeCardViewModel CreateCard(string id)
    {
        var title = HomeLayout.TitleOf(id);
        return id switch
        {
            HomeLayout.PowerId => new ReadingCardViewModel(id, title, "kW", 1),
            HomeLayout.ElectricityTodayId or HomeLayout.ElectricityMonthId => new ReadingCardViewModel(id, title, "kWh", 0),
            HomeLayout.GasTodayId or HomeLayout.GasMonthId => new ReadingCardViewModel(id, title, "m³", 0),
            _ => new TextCardViewModel(id, title),
        };
    }

    private void ApplyCards(FactorySnapshot s)
    {
        foreach (var card in Cards)
        {
            switch (card)
            {
                case TextCardViewModel t: t.Text = RunningText; break;
                case ReadingCardViewModel r:
                    r.Reading = r.Id switch
                    {
                        HomeLayout.PowerId => Power,
                        HomeLayout.ElectricityTodayId => ElectricityToday,
                        HomeLayout.GasTodayId => GasToday,
                        HomeLayout.ElectricityMonthId => ElectricityMonth,
                        HomeLayout.GasMonthId => GasMonth,
                        _ => Reading.None,
                    };
                    break;
            }
        }
    }

    public override void Update(FactorySnapshot s)
    {
        _lastSnapshot = s;
        _machines = [.. s.Machines.Select(m => m.Machine)];
        // Uygulama ana sayfayla açılır ve sayfaya gezinilmez; düzen ve tasarım ilk veride okunur.
        if (!_activated)
        {
            _activated = true;
            _ = ActivateAsync();
        }
        // Grafik sorguları arka planda çalışır; 2 sn'lik yenileme bunları beklemez.
        if (!_chartsLoading && time.GetUtcNow() - _lastChartLoad >= HomeCharts.RefreshInterval) _ = LoadChartsAsync();
        if (Screen is not null) _ = RefreshScreenAsync(s);

        Power = s.EnergyTotals.GetValueOrDefault(EnergyMetric.ActivePower, Reading.None);
        ElectricityToday = s.EnergyTotals.GetValueOrDefault(EnergyMetric.Today, Reading.None);
        ElectricityMonth = s.EnergyTotals.GetValueOrDefault(EnergyMetric.CurrentMonth, Reading.None);
        GasToday = s.GasTotals.GetValueOrDefault(GasMetric.Today, Reading.None);
        GasMonth = s.GasTotals.GetValueOrDefault(GasMetric.CurrentMonth, Reading.None);

        var known = s.Machines.Count(m => m.RunState != MachineRunState.Unknown);
        RunningText = known == 0 ? "–" : $"{s.Machines.Count(m => m.RunState == MachineRunState.Running)} / {s.Machines.Count}";

        if (_cardIds is null) BuildCards([.. HomeLayout.Default.VisibleIds]);
        ApplyCards(s);

        // Makine listesi değişmediyse kartlar yerinde güncellenir; titreme ve odak kaybı olmaz.
        if (Machines.Select(m => m.Snapshot.Machine).SequenceEqual(s.Machines.Select(m => m.Machine)))
        {
            for (var i = 0; i < Machines.Count; i++) Machines[i].Snapshot = s.Machines[i];
            return;
        }
        Machines.Clear();
        foreach (var m in s.Machines) Machines.Add(new MachineCardViewModel(m, openMachine));
    }

    private async Task LoadChartsAsync()
    {
        var machines = _machines;
        if (_chartsLoading || machines.Count == 0) return;
        _chartsLoading = true;
        _lastChartLoad = time.GetUtcNow();
        try
        {
            _charts = await HomeCharts.LoadAsync(consumption, machines, time.GetUtcNow().UtcDateTime);
            if (_charts.GetValueOrDefault(HomeScreen.Last24hChart) is { } last24h)
            {
                Last24hLabels = last24h.Labels;
                Last24hSeries = [new ChartSeries("Elektrik", "ChartElectricityBrush", last24h.Values)];
            }
            if (_charts.GetValueOrDefault(HomeScreen.TodayByMachineChart) is { } today)
            {
                TodayByMachineLabels = today.Labels;
                TodayByMachineSeries = [new ChartSeries("Elektrik", "ChartElectricityBrush", today.Values)];
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ana sayfa grafikleri okunamadı");
        }
        finally
        {
            _chartsLoading = false;
        }
    }
}

public sealed record PeriodRow(string Label, Reading Electricity, Reading Gas);

public sealed record PhaseRow(string Label, Reading L1, Reading L2, Reading L3);

public sealed partial class MachineDetailViewModel : PageViewModel
{
    private static readonly (string Label, EnergyMetric E, GasMetric G)[] Periods =
    [
        ("Bu saat", EnergyMetric.CurrentHour, GasMetric.CurrentHour),
        ("Önceki saat", EnergyMetric.PreviousHour, GasMetric.PreviousHour),
        ("Bugün", EnergyMetric.Today, GasMetric.Today),
        ("Önceki gün", EnergyMetric.PreviousDay, GasMetric.PreviousDay),
        ("Bu ay", EnergyMetric.CurrentMonth, GasMetric.CurrentMonth),
        ("Önceki ay", EnergyMetric.PreviousMonth, GasMetric.PreviousMonth),
        ("Son başlatmadan beri", EnergyMetric.SinceLastStart, GasMetric.SinceLastStart),
        ("Önceki çalışma", EnergyMetric.PreviousRun, GasMetric.PreviousRun),
        ("Sayaç toplamı", EnergyMetric.Total, GasMetric.Total),
    ];

    private readonly ScreenLoader _screens;

    public MachineDetailViewModel(MachineSnapshot snapshot, ScreenLoader screens) : base(snapshot.Machine.Name)
    {
        _screens = screens;
        Snapshot = snapshot;
    }

    /// <summary>Yayınlanmış ekran tasarımı; yoksa standart ekran gösterilir.</summary>
    [ObservableProperty] public partial IReadOnlyList<ScreenItem>? Screen { get; set; }
    [ObservableProperty] public partial ScreenData ScreenData { get; set; } = ScreenData.Empty;

    public override Task ActivateAsync() => RefreshScreenAsync();

    public async Task RefreshScreenAsync()
    {
        var items = _screens.Service.Published(MachineId);
        if (items is not null) ScreenData = await _screens.ReadAsync(MachineId, items, Snapshot);
        Screen = items;
    }

    public void MarkStale() => ScreenData = ScreenData.AsStale();

    public int MachineId => Snapshot.Machine.Id;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeriodRows), nameof(PhaseRows), nameof(AverageCurrent), nameof(RunThreshold), nameof(Power), nameof(HasProcess))]
    public partial MachineSnapshot Snapshot { get; set; }

    public IReadOnlyList<PeriodRow> PeriodRows => [.. Periods.Select(p => new PeriodRow(p.Label, Snapshot[p.E], Snapshot[p.G]))];

    public IReadOnlyList<PhaseRow> PhaseRows =>
    [
        new("Akım", Snapshot[EnergyMetric.CurrentL1], Snapshot[EnergyMetric.CurrentL2], Snapshot[EnergyMetric.CurrentL3]),
        new("Gerilim", Snapshot[EnergyMetric.VoltageL1], Snapshot[EnergyMetric.VoltageL2], Snapshot[EnergyMetric.VoltageL3]),
    ];

    public bool HasProcess => Snapshot.Process.Count > 0;
    public Reading AverageCurrent => Snapshot[EnergyMetric.CurrentAverage];
    public Reading RunThreshold => Snapshot[EnergyMetric.RunThresholdCurrent];
    public Reading Power => Snapshot[EnergyMetric.ActivePower];

    public override void Update(FactorySnapshot s)
    {
        if (s.Machines.FirstOrDefault(m => m.Machine.Id == MachineId) is { } m) Snapshot = m;
    }
}
