using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record EventPeriodOption(string Label, int DaysBack, int Days);

public sealed record EventMachineOption(string Label, int? MachineId);

public sealed record EventRow(string Time, string Machine, string Kind, string Text);

public sealed partial class EventHistoryViewModel(IHistoryStore history, IConfigurationStore config, ILogger<EventHistoryViewModel> logger)
    : PageViewModel("Olay Geçmişi")
{
    public IReadOnlyList<EventPeriodOption> Periods { get; } =
    [
        new("Bugün", 0, 1), new("Dün", 1, 1), new("Son 7 gün", 6, 7), new("Son 30 gün", 29, 30),
    ];

    public ObservableCollection<EventMachineOption> Machines { get; } = [new("Tümü", null)];
    public ObservableCollection<EventRow> Rows { get; } = [];

    [ObservableProperty] public partial EventPeriodOption SelectedPeriod { get; set; } = null!;
    [ObservableProperty] public partial EventMachineOption SelectedMachine { get; set; } = null!;
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsEmpty { get; set; }

    public override async Task ActivateAsync()
    {
        SelectedPeriod ??= Periods[0];
        try
        {
            var selectedId = SelectedMachine?.MachineId;
            var machines = await config.GetMachinesAsync();
            Machines.Clear();
            Machines.Add(new("Tümü", null));
            foreach (var m in machines) Machines.Add(new(m.Name, m.Id));
            SelectedMachine = Machines.FirstOrDefault(m => m.MachineId == selectedId) ?? Machines[0];
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Makine listesi okunamadı");
            SelectedMachine ??= Machines[0];
        }
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            var period = SelectedPeriod ?? Periods[0];
            var cal = FactoryCalendar.Istanbul;
            var today = cal.Day(DateTime.UtcNow);
            var from = cal.Day(DateTime.UtcNow.AddDays(-period.DaysBack)).StartUtc;
            var to = period.Label == "Dün" ? today.StartUtc : today.EndUtc;
            var items = await history.GetTimelineAsync(from, to, SelectedMachine?.MachineId);
            Rows.Clear();
            foreach (var e in items)
                Rows.Add(new(cal.ToLocal(e.TimeUtc).ToString("dd.MM.yyyy HH:mm:ss"), e.Machine, e.Kind, e.Text));
            IsEmpty = Rows.Count == 0;
            Message = IsEmpty ? "Bu aralıkta olay yok." : null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Olay geçmişi okunamadı");
            Rows.Clear();
            IsEmpty = true;
            Message = "Olay geçmişi okunamadı.";
        }
    }
}
