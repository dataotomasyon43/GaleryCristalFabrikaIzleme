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

public sealed partial class DashboardViewModel(Action<int> openMachine, ConsumptionService consumption, IHomeLayoutStore layoutStore, TimeProvider time, ILogger<DashboardViewModel> logger) : PageViewModel("Ana Sayfa")
{
    private static readonly TimeSpan ChartRefreshInterval = TimeSpan.FromMinutes(5);
    private static readonly FactoryCalendar Calendar = FactoryCalendar.Istanbul;

    private IReadOnlyList<(int Id, string Name)> _machines = [];
    private DateTimeOffset _lastChartLoad = DateTimeOffset.MinValue;
    private bool _chartsLoading;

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
        if (!_chartsLoading) await LoadChartsAsync();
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
        _machines = s.Machines.Select(m => (m.Machine.Id, m.Machine.Name)).ToList();
        // Grafik sorguları arka planda çalışır; 2 sn'lik yenileme bunları beklemez.
        if (!_chartsLoading && time.GetUtcNow() - _lastChartLoad >= ChartRefreshInterval) _ = LoadChartsAsync();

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
            var ids = machines.Select(m => m.Id).ToList();
            var now = time.GetUtcNow().UtcDateTime;
            var hour = Calendar.Hour(now);
            var day = Calendar.Day(now);
            var hourQuery = new ConsumptionQuery(hour.StartUtc.AddHours(-23), hour.EndUtc, ConsumptionStep.Hour, AggregateMetric.ElectricityKwh, ids);
            var dayQuery = new ConsumptionQuery(day.StartUtc, day.EndUtc, ConsumptionStep.Day, AggregateMetric.ElectricityKwh, ids);
            var hourRows = await Task.Run(() => consumption.GetAsync(hourQuery));
            var dayRows = await Task.Run(() => consumption.GetAsync(dayQuery));

            var buckets = hourRows.Select(r => r.StartUtc).Distinct().Order().ToList();
            Last24hLabels = buckets.Select(b => Calendar.ToLocal(b).ToString("HH:00")).ToList();
            Last24hSeries = [new ChartSeries("Elektrik", "ChartElectricityBrush", buckets.Select(b => SumCovered(hourRows, b)).ToList())];

            TodayByMachineLabels = machines.Select(m => m.Name).ToList();
            TodayByMachineSeries = [new ChartSeries("Elektrik", "ChartElectricityBrush",
                machines.Select(m => ValueOrNull(dayRows.FirstOrDefault(r => r.MachineId == m.Id))).ToList())];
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

    /// <summary>Verisi olan makinelerin toplamı; hiçbirinde veri yoksa boşluk.</summary>
    private static double? SumCovered(IReadOnlyList<ConsumptionRow> rows, DateTime bucket)
    {
        var covered = rows.Where(r => r.StartUtc == bucket && r.Coverage > 0).ToList();
        return covered.Count == 0 ? null : covered.Sum(r => r.Value);
    }

    private static double? ValueOrNull(ConsumptionRow? row) => row is { Coverage: > 0 } ? row.Value : null;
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
