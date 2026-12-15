using FactoryMonitor.App.Services;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Designer;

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

public sealed partial class DashboardViewModel(Action<int> openMachine) : PageViewModel("Ana Sayfa")
{
    public ObservableCollection<MachineCardViewModel> Machines { get; } = [];

    [ObservableProperty] public partial Reading Power { get; set; } = Reading.None;
    [ObservableProperty] public partial Reading ElectricityToday { get; set; } = Reading.None;
    [ObservableProperty] public partial Reading GasToday { get; set; } = Reading.None;
    [ObservableProperty] public partial Reading ElectricityMonth { get; set; } = Reading.None;
    [ObservableProperty] public partial Reading GasMonth { get; set; } = Reading.None;
    [ObservableProperty] public partial string RunningText { get; set; } = "–";

    public override void Update(FactorySnapshot s)
    {
        Power = s.EnergyTotals.GetValueOrDefault(EnergyMetric.ActivePower, Reading.None);
        ElectricityToday = s.EnergyTotals.GetValueOrDefault(EnergyMetric.Today, Reading.None);
        ElectricityMonth = s.EnergyTotals.GetValueOrDefault(EnergyMetric.CurrentMonth, Reading.None);
        GasToday = s.GasTotals.GetValueOrDefault(GasMetric.Today, Reading.None);
        GasMonth = s.GasTotals.GetValueOrDefault(GasMetric.CurrentMonth, Reading.None);

        var known = s.Machines.Count(m => m.RunState != MachineRunState.Unknown);
        RunningText = known == 0 ? "–" : $"{s.Machines.Count(m => m.RunState == MachineRunState.Running)} / {s.Machines.Count}";

        // Makine listesi değişmediyse kartlar yerinde güncellenir; titreme ve odak kaybı olmaz.
        if (Machines.Select(m => m.Snapshot.Machine).SequenceEqual(s.Machines.Select(m => m.Machine)))
        {
            for (var i = 0; i < Machines.Count; i++) Machines[i].Snapshot = s.Machines[i];
            return;
        }
        Machines.Clear();
        foreach (var m in s.Machines) Machines.Add(new MachineCardViewModel(m, openMachine));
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
