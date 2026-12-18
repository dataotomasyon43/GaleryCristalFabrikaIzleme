using FactoryMonitor.Application.History;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.Reporting;

public sealed record ReportMachine(int Id, string Name);

/// <param name="FromDate">Yalnızca özel aralıkta: yerel başlangıç günü (dahil).</param>
/// <param name="ToDate">Yalnızca özel aralıkta: yerel bitiş günü (dahil).</param>
public sealed record ReportRequest(string Key, DateTime? FromDate, DateTime? ToDate, IReadOnlyList<ReportMachine> Machines, string? Title = null);

public sealed class ReportService(ConsumptionService consumption, IHistoryStore history, IEnergyPriceStore priceStore, TimeProvider time)
{
    public const string MissingDataText = "Bu aralıkta eksik veri var, toplam gerçek değerden düşük olabilir.";
    public const string NoDataText = "Bu aralıkta veri yok.";
    private const double MinCoverage = 0.95;
    private static readonly FactoryCalendar Calendar = FactoryCalendar.Istanbul;

    /// <exception cref="ArgumentException">Rapor anahtarı bilinmiyor, tarihler eksik veya ters.</exception>
    public async Task<ReportModel> BuildAsync(ReportRequest request, Branding branding, CancellationToken ct = default)
    {
        var def = ReportCatalog.Find(request.Key) ?? throw new ArgumentException("Bilinmeyen rapor.", nameof(request));
        var now = time.GetUtcNow().UtcDateTime;
        var period = ResolvePeriod(def, request, now);
        var range = $"{Calendar.ToLocal(period.StartUtc):dd.MM.yyyy HH:mm} – {Calendar.ToLocal(period.EndUtc):dd.MM.yyyy HH:mm}";

        var (columns, rows, total, warning) = def.Kind == ReportKind.RunTime
            ? await BuildRunTimeAsync(period, request.Machines, now, ct)
            : await BuildConsumptionAsync(def, period, request.Machines, ct);
        return new ReportModel(string.IsNullOrWhiteSpace(request.Title) ? def.Title : request.Title.Trim(), range, Calendar.ToLocal(now), branding.CompanyText, columns, rows, total, warning, branding.CompanyLogo);
    }

    public static Period ResolvePeriod(ReportDefinition def, ReportRequest request, DateTime nowUtc)
    {
        if (!def.IsCustom) return ReportCatalog.Resolve(def.Range, Calendar, nowUtc)!.Value;
        if (request.FromDate is not { } from || request.ToDate is not { } to) throw new ArgumentException("Tarih aralığı seçilmeli.", nameof(request));
        if (to.Date < from.Date) throw new ArgumentException("Bitiş tarihi başlangıçtan önce olamaz.", nameof(request));
        return new Period(Calendar.LocalDay(from).StartUtc, Calendar.LocalDay(to).EndUtc);
    }

    private async Task<(IReadOnlyList<ReportColumn>, IReadOnlyList<IReadOnlyList<object?>>, IReadOnlyList<object?>?, string?)> BuildConsumptionAsync(
        ReportDefinition def, Period period, IReadOnlyList<ReportMachine> machines, CancellationToken ct)
    {
        var gas = def.Kind == ReportKind.Gas;
        var unit = gas ? "m³" : "kWh";
        var hourly = def.Range is ReportRange.LastHour or ReportRange.Today or ReportRange.Yesterday
            || (def.IsCustom && period.EndUtc - period.StartUtc <= TimeSpan.FromDays(2.1));
        var step = hourly ? ConsumptionStep.Hour : ConsumptionStep.Day;
        var data = await consumption.GetAsync(new ConsumptionQuery(period.StartUtc, period.EndUtc, step,
            gas ? AggregateMetric.GasM3 : AggregateMetric.ElectricityKwh, [.. machines.Select(m => m.Id)]), ct);

        var names = machines.ToDictionary(m => m.Id, m => m.Name);
        var order = machines.Select((m, i) => (m.Id, i)).ToDictionary(x => x.Id, x => x.i);
        // Fiyat okunamazsa rapor maliyetsiz üretilir; tüketim raporu fiyat yüzünden başarısız olmaz.
        var prices = EnergyPrices.None;
        try { prices = await priceStore.LoadAsync(ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { }
        var unitPrice = gas ? prices.GasPerM3 : prices.ElectricityPerKwh;
        var withCost = EnergyCost.IsUsable(unitPrice);

        var rows = data.OrderBy(r => r.StartUtc).ThenBy(r => order[r.MachineId])
            .Select(r =>
            {
                List<object?> row = [Calendar.ToLocal(r.StartUtc).ToString(hourly ? "dd.MM.yyyy HH:mm" : "dd.MM.yyyy"), names[r.MachineId], r.Value, r.Coverage];
                if (withCost) row.Add(EnergyCost.Compute(r.Value, unitPrice));
                return (IReadOnlyList<object?>)row;
            }).ToList();
        List<ReportColumn> columns = [new("Dönem"), new("Makine"), new($"Tüketim ({unit})", ReportColumnKind.Number), new("Veri kapsamı", ReportColumnKind.Percent)];
        if (withCost) columns.Add(new($"Maliyet ({prices.Currency})", ReportColumnKind.Number));
        IReadOnlyList<object?>? total = null;
        if (rows.Count > 0)
        {
            List<object?> t = ["Toplam", $"{machines.Count} makine", data.Sum(r => r.Value), null];
            if (withCost) t.Add(EnergyCost.Compute(data.Sum(r => r.Value), unitPrice));
            total = t;
        }
        var warning = data.Count == 0 ? NoDataText : data.Any(r => r.Coverage < MinCoverage) ? MissingDataText : null;
        return (columns, rows, total, warning);
    }

    private async Task<(IReadOnlyList<ReportColumn>, IReadOnlyList<IReadOnlyList<object?>>, IReadOnlyList<object?>?, string?)> BuildRunTimeAsync(
        Period period, IReadOnlyList<ReportMachine> machines, DateTime nowUtc, CancellationToken ct)
    {
        // Gelecek süre çalışma/duruş sayılmaz: hesap anına kadar bakılır.
        var calc = new Period(period.StartUtc, period.EndUtc < nowUtc ? period.EndUtc : nowUtc);
        ReportColumn[] columns =
        [
            new("Makine"), new("Çalışma (saat)", ReportColumnKind.Number), new("Duruş (saat)", ReportColumnKind.Number),
            new("Veri yok (saat)", ReportColumnKind.Number), new("Duruş sayısı", ReportColumnKind.Number, "0"),
        ];
        if (calc.EndUtc <= calc.StartUtc) return (columns, [], null, NoDataText);

        var rows = new List<IReadOnlyList<object?>>();
        double run = 0, stop = 0, unknown = 0;
        var stops = 0;
        foreach (var m in machines)
        {
            var before = await history.GetLastEventAsync(m.Id, calc.StartUtc, ct);
            var events = await history.GetMachineEventsAsync(m.Id, calc.StartUtc, calc.EndUtc, ct);
            var r = RunTimeMath.Compute(calc, events.Select(e => new RunEvent(e.TimestampUtc, e.Type)),
                before is null ? MachineRunState.Unknown : RunTimeMath.StateOf(before.Type));
            rows.Add([m.Name, r.RunningSeconds / 3600, r.StoppedSeconds / 3600, r.UnknownSeconds / 3600, (double)r.StopCount]);
            (run, stop, unknown, stops) = (run + r.RunningSeconds, stop + r.StoppedSeconds, unknown + r.UnknownSeconds, stops + r.StopCount);
        }
        var all = run + stop + unknown;
        var warning = all > 0 && (run + stop) / all < MinCoverage ? MissingDataText : null;
        IReadOnlyList<object?>? total = rows.Count == 0 ? null : ["Toplam", run / 3600, stop / 3600, unknown / 3600, (double)stops];
        return (columns, rows, total, warning);
    }
}
