using FactoryMonitor.Core.Time;

namespace FactoryMonitor.Reporting;

public enum ReportKind { Electricity, Gas, RunTime }

public enum ReportRange { LastHour, Today, Yesterday, ThisWeek, PreviousWeek, ThisMonth, PreviousMonth, Custom }

public sealed record ReportDefinition(string Key, string Title, ReportKind Kind, ReportRange Range)
{
    public bool IsCustom => Range == ReportRange.Custom;
}

public static class ReportCatalog
{
    private static readonly (ReportRange Range, string Label)[] Ranges =
    [
        (ReportRange.LastHour, "Son saat"), (ReportRange.Today, "Bugün"), (ReportRange.Yesterday, "Dün"),
        (ReportRange.ThisWeek, "Bu hafta"), (ReportRange.PreviousWeek, "Önceki hafta"),
        (ReportRange.ThisMonth, "Bu ay"), (ReportRange.PreviousMonth, "Önceki ay"), (ReportRange.Custom, "Özel aralık"),
    ];

    private static readonly (ReportKind Kind, string Label)[] Kinds =
        [(ReportKind.Electricity, "Elektrik"), (ReportKind.Gas, "Gaz"), (ReportKind.RunTime, "Çalışma ve duruş süresi")];

    public static IReadOnlyList<ReportDefinition> All { get; } =
        [.. Kinds.SelectMany(k => Ranges.Select(r => new ReportDefinition(MakeKey(k.Kind, r.Range), $"{k.Label} – {r.Label}", k.Kind, r.Range)))];

    public static string MakeKey(ReportKind kind, ReportRange range) => $"{kind}.{range}".ToLowerInvariant();

    public static ReportDefinition? Find(string key) => All.FirstOrDefault(d => d.Key == key);

    /// <summary>"Son saat" tamamlanan son saattir (saatlik özetler saat başına hizalıdır). Özel aralık için null döner.</summary>
    public static Period? Resolve(ReportRange range, FactoryCalendar c, DateTime nowUtc) => range switch
    {
        ReportRange.LastHour => new Period(c.Hour(nowUtc).StartUtc.AddHours(-1), c.Hour(nowUtc).StartUtc),
        ReportRange.Today => c.Day(nowUtc),
        ReportRange.Yesterday => c.Day(c.Day(nowUtc).StartUtc.AddTicks(-1)),
        ReportRange.ThisWeek => c.Week(nowUtc),
        ReportRange.PreviousWeek => c.Week(c.Week(nowUtc).StartUtc.AddTicks(-1)),
        ReportRange.ThisMonth => c.Month(nowUtc),
        ReportRange.PreviousMonth => c.Month(c.Month(nowUtc).StartUtc.AddTicks(-1)),
        _ => null,
    };
}
