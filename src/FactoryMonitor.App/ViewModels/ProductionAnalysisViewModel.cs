using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Application.History;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Time;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record ProductionRow(string Period, string Machine, string Tonnage, string RunTime, string StopTime, string Kwh, string KwhPerTon, bool IsTotal);

public sealed partial class ProductionAnalysisViewModel(ConsumptionService consumption, IConfigurationStore config, TimeProvider time, ILogger<ProductionAnalysisViewModel> logger)
    : PageViewModel("Üretim Analizi")
{
    public const string NoCounterText = "Bu makine için üretim sayacı tanımlı değil. Ayarlar > Makineler'den tag seçin.";
    private const double MinCoverage = 0.95;
    private static readonly FactoryCalendar Calendar = FactoryCalendar.Istanbul;

    private bool _loading;
    private int _version;

    public IReadOnlyList<StepOption> Steps { get; } =
        [new("Gün", ConsumptionStep.Day), new("Hafta", ConsumptionStep.Week), new("Ay", ConsumptionStep.Month), new("Yıl", ConsumptionStep.Year)];

    public IReadOnlyList<QuickRangeOption> QuickRanges { get; } =
    [
        new("Bugün", (c, now) => c.Day(now)),
        new("Dün", (c, now) => c.Day(c.Day(now).StartUtc.AddTicks(-1))),
        new("Bu hafta", (c, now) => c.Week(now)),
        new("Önceki hafta", (c, now) => c.Week(c.Week(now).StartUtc.AddTicks(-1))),
        new("Bu ay", (c, now) => c.Month(now)),
        new("Önceki ay", (c, now) => c.Month(c.Month(now).StartUtc.AddTicks(-1))),
        new("Bu yıl", (c, now) => c.Year(now)),
        new("Özel", (_, _) => null),
    ];

    public ObservableCollection<MachineChoice> Machines { get; } = [];
    public ObservableCollection<ProductionRow> Rows { get; } = [];

    [ObservableProperty] public partial StepOption SelectedStep { get; set; } = null!;
    [ObservableProperty] public partial QuickRangeOption SelectedRange { get; set; } = null!;
    [ObservableProperty] public partial DateTime FromDate { get; set; }
    [ObservableProperty] public partial DateTime ToDate { get; set; }
    [ObservableProperty] public partial string RangeText { get; set; } = "";
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial string? Notice { get; set; }
    [ObservableProperty] public partial bool HasMissingData { get; set; }

    public override async Task ActivateAsync()
    {
        if (SelectedStep is null)
        {
            _loading = true;
            SelectedStep = Steps[0];
            SelectedRange = QuickRanges[4];
            ApplyQuickRange();
            _loading = false;
        }
        try
        {
            var machines = await Task.Run(() => config.GetMachinesAsync());
            var unchecked_ = Machines.Where(m => !m.IsSelected).Select(m => m.Id).ToHashSet();
            _loading = true;
            Machines.Clear();
            foreach (var m in machines.OrderBy(m => m.SortOrder).ThenBy(m => m.Name))
                Machines.Add(new(m.Id, m.IsActive ? m.Name : m.Name + " (pasif)", OnInputChanged) { IsSelected = !unchecked_.Contains(m.Id) });
            _loading = false;
        }
        catch (Exception ex)
        {
            _loading = false;
            logger.LogWarning(ex, "Makine listesi okunamadı");
        }
        await RefreshAsync();
    }

    partial void OnSelectedStepChanged(StepOption value) => OnInputChanged();

    partial void OnSelectedRangeChanged(QuickRangeOption value)
    {
        if (_loading) return;
        ApplyQuickRange();
        OnInputChanged();
    }

    partial void OnFromDateChanged(DateTime value) => OnDateEdited();
    partial void OnToDateChanged(DateTime value) => OnDateEdited();

    private void OnDateEdited()
    {
        if (_loading) return;
        _loading = true;
        SelectedRange = QuickRanges[^1];
        _loading = false;
        OnInputChanged();
    }

    private void ApplyQuickRange()
    {
        if (SelectedRange.Resolve(Calendar, time.GetUtcNow().UtcDateTime) is not { } p) return;
        var was = _loading;
        _loading = true;
        FromDate = Calendar.ToLocal(p.StartUtc).Date;
        ToDate = Calendar.ToLocal(p.EndUtc.AddTicks(-1)).Date;
        _loading = was;
    }

    private void OnInputChanged()
    {
        if (_loading || SelectedStep is null || SelectedRange is null) return;
        _ = RefreshAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (SelectedStep is null) return;
        var version = ++_version;
        var step = SelectedStep.Step;
        var (from, to) = (FromDate.Date, ToDate.Date);
        var chosen = Machines.Where(m => m.IsSelected).ToList();
        RangeText = from == to ? $"{from:dd.MM.yyyy}" : $"{from:dd.MM.yyyy} – {to:dd.MM.yyyy}";

        string? problem = null;
        if (to < from) problem = "Bitiş tarihi başlangıçtan önce olamaz.";
        else if (chosen.Count == 0) problem = "En az bir makine seçin.";
        if (problem is not null)
        {
            Show(problem, null, [], false);
            return;
        }

        try
        {
            // Üretim sayacı tanımlı olmayan makine için tonaj hesaplanamaz.
            var mapped = new List<MachineChoice>();
            var unmapped = new List<MachineChoice>();
            foreach (var m in chosen)
            {
                var id = m.Id;
                var tag = await Task.Run(() => config.GetProductionTagAsync(id));
                (tag is null ? unmapped : mapped).Add(m);
            }
            if (version != _version) return;
            if (mapped.Count == 0)
            {
                Show(NoCounterText, null, [], false);
                return;
            }
            var notice = unmapped.Count == 0 ? null : $"{string.Join(", ", unmapped.Select(m => m.Name))}: {NoCounterText}";

            var fromUtc = Calendar.LocalDay(from).StartUtc;
            var toUtc = Calendar.LocalDay(to).EndUtc;
            var ids = mapped.Select(m => m.Id).ToList();
            ConsumptionQuery Q(AggregateMetric metric) => new(fromUtc, toUtc, step, metric, ids);
            var ton = await Task.Run(() => consumption.GetAsync(Q(AggregateMetric.ProductionTon)));
            var kwh = (await Task.Run(() => consumption.GetAsync(Q(AggregateMetric.ElectricityKwh)))).ToDictionary(r => (r.MachineId, r.StartUtc));
            var run = (await Task.Run(() => consumption.GetAsync(Q(AggregateMetric.RunSeconds)))).ToDictionary(r => (r.MachineId, r.StartUtc));
            if (version != _version) return;

            if (ton.Count == 0)
            {
                Show("Bu aralıkta veri yok.", notice, [], false);
                return;
            }

            var now = time.GetUtcNow().UtcDateTime;
            var names = mapped.ToDictionary(m => m.Id, m => m.Name);
            var culture = CultureInfo.CurrentCulture;
            var rows = new List<ProductionRow>();
            double sumTon = 0, sumKwh = 0, sumRun = 0, sumStop = 0;
            bool anyKwh = false, missing = false;
            foreach (var r in ton.OrderBy(r => r.StartUtc).ThenBy(r => ids.IndexOf(r.MachineId)))
            {
                var key = (r.MachineId, r.StartUtc);
                double runS = 0, stopS = 0;
                var hasRun = run.TryGetValue(key, out var rr) && rr.Coverage > 0;
                if (hasRun)
                {
                    var elapsed = (Min(rr!.EndUtc, now) - rr.StartUtc).TotalSeconds;
                    runS = rr.Value;
                    stopS = ProductionMath.StopSeconds(rr.Value, rr.Coverage, elapsed);
                    sumRun += runS;
                    sumStop += stopS;
                }
                var hasKwh = kwh.TryGetValue(key, out var kr) && kr.Coverage > 0;
                if (hasKwh)
                {
                    sumKwh += kr!.Value;
                    anyKwh = true;
                }
                sumTon += r.Value;
                missing |= r.Coverage < MinCoverage || (hasKwh && kr!.Coverage < MinCoverage);
                rows.Add(new(PeriodText(step, r.StartUtc, r.EndUtc), names[r.MachineId], Tons(r.Value, culture), hasRun ? Duration(runS) : "–", hasRun ? Duration(stopS) : "–",
                    hasKwh ? Kwh(kr!.Value, culture) : "–", Ratio(hasKwh ? ProductionMath.KwhPerTon(kr!.Value, r.Value) : null, culture), false));
            }
            rows.Add(new("Toplam", $"{mapped.Count} makine", Tons(sumTon, culture), Duration(sumRun), Duration(sumStop), anyKwh ? Kwh(sumKwh, culture) : "–",
                Ratio(anyKwh ? ProductionMath.KwhPerTon(sumKwh, sumTon) : null, culture), true));
            Show(null, notice, rows, missing);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Üretim analizi okunamadı");
            if (version == _version) Show("Veriler okunamadı.", null, [], false);
        }
    }

    private void Show(string? message, string? notice, IReadOnlyList<ProductionRow> rows, bool missing)
    {
        Rows.Clear();
        foreach (var r in rows) Rows.Add(r);
        (Message, Notice, HasMissingData) = (message, notice, missing);
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

    private static string Tons(double v, CultureInfo c) => $"{v.ToString("N2", c)} ton";

    private static string Kwh(double v, CultureInfo c) => $"{v.ToString("N1", c)} kWh";

    /// <summary>Tonaj sıfırsa kWh/ton hesaplanmaz.</summary>
    private static string Ratio(double? v, CultureInfo c) => v is { } x ? $"{x.ToString("N1", c)} kWh/ton" : "–";

    private static string Duration(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Round(seconds / 60) * 60);
        return $"{(int)t.TotalHours} sa {t.Minutes:00} dk";
    }

    private static string PeriodText(ConsumptionStep step, DateTime startUtc, DateTime endUtc)
    {
        var start = Calendar.ToLocal(startUtc);
        var last = Calendar.ToLocal(endUtc.AddTicks(-1));
        return step switch
        {
            ConsumptionStep.Day => start.ToString("dd.MM.yyyy"),
            ConsumptionStep.Month => start.ToString("MMMM yyyy"),
            ConsumptionStep.Year => start.ToString("yyyy"),
            _ => $"{start:dd.MM.yyyy} – {last:dd.MM.yyyy}",
        };
    }
}
