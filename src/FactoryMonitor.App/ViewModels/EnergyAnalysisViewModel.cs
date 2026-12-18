using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.App.Controls;
using FactoryMonitor.Application.History;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record EnergyTypeOption(string Label, AggregateMetric Metric, string Unit, string BrushKey);

public sealed record StepOption(string Label, ConsumptionStep Step);

public sealed record ChartKindOption(string Label, ChartKind Kind);

public sealed record QuickRangeOption(string Label, Func<FactoryCalendar, DateTime, Period?> Resolve);

public sealed record EnergyRow(string Period, string Machine, string Value, string Coverage, bool IsTotal,
    string ElectricityCost = "", string GasCost = "", string TotalCost = "");

public sealed partial class MachineChoice(int id, string name, Action changed) : ObservableObject
{
    public int Id { get; } = id;
    public string Name { get; } = name;

    [ObservableProperty] public partial bool IsSelected { get; set; } = true;

    partial void OnIsSelectedChanged(bool value) => changed();
}

public sealed partial class EnergyAnalysisViewModel(ConsumptionService consumption, IConfigurationStore config, IEnergyPriceStore prices, TimeProvider time, ILogger<EnergyAnalysisViewModel> logger)
    : PageViewModel("Enerji Analizi")
{
    public const string MissingDataText = "Bu aralıkta eksik veri var, toplam gerçek tüketimden düşük olabilir.";
    private const double MinCoverage = 0.95;
    private const int MaxHourlyDays = 31;
    private static readonly string[] SeriesBrushes = ["ChartSeries1Brush", "ChartSeries2Brush", "ChartSeries3Brush", "ChartSeries4Brush", "ChartSeries5Brush", "ChartSeries6Brush"];
    private static readonly FactoryCalendar Calendar = FactoryCalendar.Istanbul;

    private bool _loading;
    private int _version;

    public IReadOnlyList<EnergyTypeOption> EnergyTypes { get; } =
    [
        new("Elektrik", AggregateMetric.ElectricityKwh, "kWh", "ChartElectricityBrush"),
        new("Gaz", AggregateMetric.GasM3, "m³", "ChartGasBrush"),
    ];

    public IReadOnlyList<StepOption> Steps { get; } =
        [new("Saat", ConsumptionStep.Hour), new("Gün", ConsumptionStep.Day), new("Hafta", ConsumptionStep.Week), new("Ay", ConsumptionStep.Month), new("Yıl", ConsumptionStep.Year)];

    public IReadOnlyList<ChartKindOption> ChartKinds { get; } = [new("Sütun", ChartKind.Column), new("Çizgi", ChartKind.Line), new("Alan", ChartKind.Area)];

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
    public ObservableCollection<EnergyRow> Rows { get; } = [];

    [ObservableProperty] public partial EnergyTypeOption SelectedEnergyType { get; set; } = null!;
    [ObservableProperty] public partial StepOption SelectedStep { get; set; } = null!;
    [ObservableProperty] public partial ChartKindOption SelectedChartKind { get; set; } = null!;
    [ObservableProperty] public partial QuickRangeOption SelectedRange { get; set; } = null!;
    [ObservableProperty] public partial DateTime FromDate { get; set; }
    [ObservableProperty] public partial DateTime ToDate { get; set; }
    [ObservableProperty] public partial string RangeText { get; set; } = "";
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool HasMissingData { get; set; }
    [ObservableProperty] public partial IReadOnlyList<ChartSeries>? ChartSeriesList { get; set; }
    [ObservableProperty] public partial IReadOnlyList<string>? ChartLabels { get; set; }
    [ObservableProperty] public partial string ChartUnit { get; set; } = "kWh";
    [ObservableProperty] public partial bool HasCost { get; set; }
    [ObservableProperty] public partial string CostSummary { get; set; } = "";

    public const string CostHintText = "Güncel birim fiyatla hesaplanır.";

    public override async Task ActivateAsync()
    {
        if (SelectedEnergyType is null)
        {
            _loading = true;
            (SelectedEnergyType, SelectedStep, SelectedChartKind) = (EnergyTypes[0], Steps[1], ChartKinds[0]);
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

    partial void OnSelectedEnergyTypeChanged(EnergyTypeOption value) => OnInputChanged();
    partial void OnSelectedStepChanged(StepOption value) => OnInputChanged();
    partial void OnSelectedChartKindChanged(ChartKindOption value) => OnInputChanged();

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
        if (_loading || SelectedEnergyType is null || SelectedStep is null || SelectedRange is null) return;
        _ = RefreshAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (SelectedEnergyType is null || SelectedStep is null) return;
        var version = ++_version;
        var (type, step) = (SelectedEnergyType, SelectedStep);
        var (from, to) = (FromDate.Date, ToDate.Date);
        var ids = Machines.Where(m => m.IsSelected).ToList();
        RangeText = from == to ? $"{from:dd.MM.yyyy}" : $"{from:dd.MM.yyyy} – {to:dd.MM.yyyy}";

        string? problem = null;
        if (to < from) problem = "Bitiş tarihi başlangıçtan önce olamaz.";
        else if (ids.Count == 0) problem = "En az bir makine seçin.";
        else if (step.Step == ConsumptionStep.Hour && (to - from).TotalDays >= MaxHourlyDays) problem = $"Saatlik görünüm en fazla {MaxHourlyDays} gün için kullanılabilir.";
        if (problem is not null)
        {
            Show(problem, [], [], type, false);
            return;
        }

        try
        {
            var fromUtc = Calendar.LocalDay(from).StartUtc;
            var toUtc = Calendar.LocalDay(to).EndUtc;
            var query = new ConsumptionQuery(fromUtc, toUtc, step.Step, type.Metric, ids.Select(m => m.Id).ToList());
            var data = await Task.Run(() => consumption.GetAsync(query));
            if (version != _version) return;

            var buckets = data.Select(r => r.StartUtc).Distinct().Order().ToList();
            if (buckets.Count == 0)
            {
                Show("Bu aralıkta veri yok.", [], [], type, false);
                return;
            }
            var labels = buckets.Select(b => Label(step.Step, Calendar.ToLocal(b))).ToList();
            var series = ids.Select((m, i) => new ChartSeries(m.Name, ids.Count == 1 ? type.BrushKey : SeriesBrushes[i % SeriesBrushes.Length],
                buckets.Select(b => data.FirstOrDefault(r => r.MachineId == m.Id && r.StartUtc == b) is { Coverage: > 0 } r ? (double?)r.Value : null).ToList())).ToList();

            const string format = "N1";
            var names = ids.ToDictionary(m => m.Id, m => m.Name);
            var price = await Task.Run(() => LoadPricesAsync());
            if (version != _version) return;

            // Maliyet için seçili olmayan enerji türünün tüketimi de gerekir; yalnızca fiyatı tanımlı tür okunur.
            var other = EnergyTypes.First(t => t.Metric != type.Metric);
            var otherData = price.HasAny && PriceOf(price, other) > 0
                ? await Task.Run(() => consumption.GetAsync(query with { Metric = other.Metric }))
                : null;
            if (version != _version) return;
            var elecData = type.Metric == AggregateMetric.ElectricityKwh ? data : otherData;
            var gasData = type.Metric == AggregateMetric.GasM3 ? data : otherData;
            var elecLookup = elecData?.ToDictionary(r => (r.MachineId, r.StartUtc));
            var gasLookup = gasData?.ToDictionary(r => (r.MachineId, r.StartUtc));

            double? Cost(Dictionary<(int, DateTime), ConsumptionRow>? lookup, ConsumptionRow r, double? unitPrice) =>
                lookup is not null && lookup.TryGetValue((r.MachineId, r.StartUtc), out var x) ? EnergyCost.Compute(x.Value, unitPrice) : null;

            double elecSum = 0, gasSum = 0;
            bool elecAny = false, gasAny = false;
            var rows = new List<EnergyRow>();
            foreach (var r in data.OrderBy(r => r.StartUtc).ThenBy(r => ids.FindIndex(m => m.Id == r.MachineId)))
            {
                var e = price.HasElectricity ? Cost(elecLookup, r, price.ElectricityPerKwh) : null;
                var g = price.HasGas ? Cost(gasLookup, r, price.GasPerM3) : null;
                if (e is { } ev) { elecSum += ev; elecAny = true; }
                if (g is { } gv) { gasSum += gv; gasAny = true; }
                rows.Add(new EnergyRow(PeriodText(step.Step, r.StartUtc, r.EndUtc), names[r.MachineId], $"{r.Value.ToString(format, CultureInfo.CurrentCulture)} {type.Unit}",
                    r.Coverage.ToString("P0", CultureInfo.CurrentCulture), false,
                    EnergyCost.Format(e, price.Currency), EnergyCost.Format(g, price.Currency), EnergyCost.Format(EnergyCost.Total(e, g), price.Currency)));
            }
            double? elecTotal = elecAny ? elecSum : null, gasTotal = gasAny ? gasSum : null, grand = EnergyCost.Total(elecTotal, gasTotal);
            rows.Add(new("Toplam", $"{ids.Count} makine", $"{data.Sum(r => r.Value).ToString(format, CultureInfo.CurrentCulture)} {type.Unit}", "", true,
                EnergyCost.Format(elecTotal, price.Currency), EnergyCost.Format(gasTotal, price.Currency), EnergyCost.Format(grand, price.Currency)));
            Show(null, rows, series, type, data.Any(r => r.Coverage < MinCoverage), labels);
            (HasCost, CostSummary) = price.HasAny ? (true, $"Toplam maliyet: {EnergyCost.Format(grand, price.Currency)} (elektrik {EnergyCost.Format(elecTotal, price.Currency)}, gaz {EnergyCost.Format(gasTotal, price.Currency)}). {CostHintText}") : (false, "");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Enerji analizi okunamadı");
            if (version == _version) Show("Veriler okunamadı.", [], [], type, false);
        }
    }

    private async Task<EnergyPrices> LoadPricesAsync()
    {
        try { return await prices.LoadAsync(); }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Birim fiyatlar okunamadı");
            return EnergyPrices.None;
        }
    }

    private static double? PriceOf(EnergyPrices p, EnergyTypeOption t) => t.Metric == AggregateMetric.GasM3 ? p.GasPerM3 : p.ElectricityPerKwh;

    private void Show(string? message, IReadOnlyList<EnergyRow> rows, IReadOnlyList<ChartSeries> series, EnergyTypeOption type, bool missing, IReadOnlyList<string>? labels = null)
    {
        Rows.Clear();
        (HasCost, CostSummary) = (false, "");
        foreach (var r in rows) Rows.Add(r);
        (Message, HasMissingData, ChartSeriesList, ChartLabels, ChartUnit) = (message, missing, series, labels ?? Array.Empty<string>(), type.Unit);
    }

    private static string Label(ConsumptionStep step, DateTime local) => step switch
    {
        ConsumptionStep.Hour => local.ToString("dd.MM HH:mm"),
        ConsumptionStep.Month => local.ToString("MMM yyyy"),
        ConsumptionStep.Year => local.ToString("yyyy"),
        _ => local.ToString("dd.MM"),
    };

    private static string PeriodText(ConsumptionStep step, DateTime startUtc, DateTime endUtc)
    {
        var start = Calendar.ToLocal(startUtc);
        var last = Calendar.ToLocal(endUtc.AddTicks(-1));
        return step switch
        {
            ConsumptionStep.Hour => start.ToString("dd.MM.yyyy HH:mm"),
            ConsumptionStep.Day => start.ToString("dd.MM.yyyy"),
            ConsumptionStep.Month => start.ToString("MMMM yyyy"),
            ConsumptionStep.Year => start.ToString("yyyy"),
            _ => $"{start:dd.MM.yyyy} – {last:dd.MM.yyyy}",
        };
    }
}
