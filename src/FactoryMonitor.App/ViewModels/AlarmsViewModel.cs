using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Time;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record AlarmRow(long Id, string Time, string Machine, string Severity, Severity Level, string Message, string Value,
    string Cleared, string Acknowledged, bool CanAcknowledge, bool IsSimulated);

public sealed partial class AlarmsViewModel(IAlarmStore alarms, IConfigurationStore config, TimeProvider time, ILogger<AlarmsViewModel> logger)
    : PageViewModel("Alarmlar")
{
    private static readonly FactoryCalendar Calendar = FactoryCalendar.Istanbul;
    private static readonly Option<int?> AllMachines = new("Tümü", null);
    private static readonly Option<Severity?> AllSeverities = new("Tümü", null);
    private IReadOnlyDictionary<int, string> _machines = new Dictionary<int, string>();
    private readonly SemaphoreSlim _refresh = new(1, 1);

    public IReadOnlyList<EventPeriodOption> Periods { get; } =
    [
        new("Bugün", 0, 1), new("Son 7 gün", 6, 7), new("Son 30 gün", 29, 30),
    ];

    public IReadOnlyList<Option<Severity?>> SeverityFilters { get; } =
    [
        AllSeverities, new("Bilgi", Severity.Info), new("Uyarı", Severity.Warning), new("Kritik", Severity.Critical),
    ];

    public ObservableCollection<Option<int?>> MachineFilters { get; } = [AllMachines];
    public ObservableCollection<AlarmRow> Active { get; } = [];
    public ObservableCollection<AlarmRow> History { get; } = [];

    [ObservableProperty] public partial EventPeriodOption SelectedPeriod { get; set; } = null!;
    [ObservableProperty] public partial Option<int?> SelectedMachine { get; set; } = AllMachines;
    [ObservableProperty] public partial Option<Severity?> SelectedSeverityFilter { get; set; } = AllSeverities;
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial string? HistoryMessage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActive), nameof(CountText))]
    public partial int ActiveCount { get; set; }

    public bool HasActive => ActiveCount > 0;
    public string CountText => $"{ActiveCount} alarm";

    public override async Task ActivateAsync()
    {
        SelectedPeriod ??= Periods[0];
        await RefreshActiveAsync();
        await RefreshHistoryAsync();
    }

    /// <summary>Ana pencere her turda çağırır; başlıktaki sayı ve aktif liste güncel kalır.</summary>
    public async Task RefreshActiveAsync()
    {
        if (!await _refresh.WaitAsync(0)) return;
        try
        {
            var events = await Task.Run(() => alarms.GetActiveAsync());
            await EnsureMachinesAsync(events);
            var rows = events.Select(ToRow).ToList();
            ActiveCount = rows.Count;
            if (!Active.SequenceEqual(rows))
            {
                Active.Clear();
                foreach (var r in rows) Active.Add(r);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Aktif alarmlar okunamadı");
            Message = "Aktif alarmlar okunamadı.";
        }
        finally
        {
            _refresh.Release();
        }
    }

    [RelayCommand]
    private async Task RefreshHistoryAsync()
    {
        try
        {
            var period = SelectedPeriod ?? Periods[0];
            var from = Calendar.Day(time.GetUtcNow().UtcDateTime.AddDays(-period.DaysBack)).StartUtc;
            var filter = new AlarmHistoryFilter(SelectedMachine?.Value, from, null, SelectedSeverityFilter?.Value);
            var events = await Task.Run(() => alarms.GetHistoryAsync(filter));
            await EnsureMachinesAsync(events);
            History.Clear();
            foreach (var e in events) History.Add(ToRow(e));
            HistoryMessage = History.Count == 0 ? "Bu aralıkta alarm yok." : null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Alarm geçmişi okunamadı");
            History.Clear();
            HistoryMessage = "Alarm geçmişi okunamadı.";
        }
    }

    [RelayCommand]
    private async Task AcknowledgeAsync(AlarmRow? row)
    {
        if (row is null) return;
        try
        {
            var now = time.GetUtcNow().UtcDateTime;
            await Task.Run(() => alarms.AcknowledgeAsync(row.Id, null, now));
            Message = null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Alarm onaylanamadı");
            Message = "Alarm onaylanamadı.";
        }
        await RefreshActiveAsync();
        await RefreshHistoryAsync();
    }

    partial void OnSelectedPeriodChanged(EventPeriodOption value) => _ = RefreshHistoryAsync();
    partial void OnSelectedMachineChanged(Option<int?> value) => _ = RefreshHistoryAsync();
    partial void OnSelectedSeverityFilterChanged(Option<Severity?> value) => _ = RefreshHistoryAsync();

    /// <summary>Makine listesi yalnızca bilinmeyen bir makine görülünce okunur.</summary>
    private async Task EnsureMachinesAsync(IReadOnlyList<AlarmEvent> events)
    {
        if (MachineFilters.Count > 1 && events.All(e => e.MachineId is not { } id || _machines.ContainsKey(id))) return;
        try
        {
            var machines = await Task.Run(() => config.GetMachinesAsync());
            _machines = machines.ToDictionary(m => m.Id, m => m.Name);
            var selected = SelectedMachine?.Value;
            MachineFilters.Clear();
            MachineFilters.Add(AllMachines);
            foreach (var m in machines) MachineFilters.Add(new(m.Name, m.Id));
            SelectedMachine = MachineFilters.FirstOrDefault(o => o.Value == selected) ?? AllMachines;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Makine listesi okunamadı");
        }
    }

    private AlarmRow ToRow(AlarmEvent e)
    {
        string Local(DateTime t) => Calendar.ToLocal(t).ToString("dd.MM.yyyy HH:mm:ss");
        return new AlarmRow(e.Id, Local(e.RaisedAtUtc),
            e.MachineId is { } id && _machines.TryGetValue(id, out var name) ? name : "–",
            e.Severity switch { Severity.Critical => "Kritik", Severity.Warning => "Uyarı", _ => "Bilgi" }, e.Severity,
            e.IsSimulated ? e.Message + " (simülasyon)" : e.Message,
            e.Value is { } v ? EditorViewModel.Format(v) : "–",
            e.ClearedAtUtc is { } c ? Local(c) : "Sürüyor",
            e.AcknowledgedAtUtc is { } a ? Local(a) : "Bekliyor",
            e.AcknowledgedAtUtc is null, e.IsSimulated);
    }
}
