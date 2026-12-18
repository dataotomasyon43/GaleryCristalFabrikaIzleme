using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.Reporting;

/// <summary>Hazır şablon: rapor türü + dönem kuralı. Dönem kuralı rapor anahtarındaki aralıktan gelir; tarih seçim anında hesaplanır. Makine: varsayılan hepsi.</summary>
public sealed record BuiltInReportTemplate(string Id, string Name, string Key)
{
    public ReportDefinition? Definition => ReportCatalog.Find(Key);

    /// <summary>Dönem kuralını verilen ana göre yerel gün aralığına çevirir (bitiş günü dahil). Özel aralık için null.</summary>
    public (DateTime From, DateTime To)? ResolveLocalDates(FactoryCalendar calendar, DateTime nowUtc)
    {
        if (Definition is not { } def || ReportCatalog.Resolve(def.Range, calendar, nowUtc) is not { } p) return null;
        return (calendar.ToLocal(p.StartUtc).Date, calendar.ToLocal(p.EndUtc.AddTicks(-1)).Date);
    }

    /// <summary>Başlığı şablon adı olan geçerli rapor isteği. Makine listesi boşsa null döner.</summary>
    public ReportRequest? ToRequest(IReadOnlyList<ReportMachine> machines) =>
        Definition is null || machines.Count == 0 ? null : new ReportRequest(Key, null, null, machines, Name);
}

public static class BuiltInReportTemplates
{
    public static IReadOnlyList<BuiltInReportTemplate> All { get; } =
    [
        new("gunluk-enerji", "Günlük enerji raporu", ReportCatalog.MakeKey(ReportKind.Electricity, ReportRange.Today)),
        new("dun-enerji", "Dünkü enerji raporu", ReportCatalog.MakeKey(ReportKind.Electricity, ReportRange.Yesterday)),
        new("haftalik-enerji", "Haftalık enerji özeti", ReportCatalog.MakeKey(ReportKind.Electricity, ReportRange.ThisWeek)),
        new("aylik-enerji-maliyet", "Aylık enerji ve maliyet raporu", ReportCatalog.MakeKey(ReportKind.Electricity, ReportRange.PreviousMonth)),
        new("gunluk-gaz", "Günlük gaz raporu", ReportCatalog.MakeKey(ReportKind.Gas, ReportRange.Today)),
        new("calisma-durus", "Çalışma ve duruş özeti", ReportCatalog.MakeKey(ReportKind.RunTime, ReportRange.Yesterday)),
    ];

    public static bool IsBuiltInName(string name) =>
        All.Any(t => string.Equals(t.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>Şablon listesi satırı: hazır veya kullanıcı şablonu. Hazır şablonlar silinemez ve üzerine yazılamaz.</summary>
public sealed record ReportTemplateItem(BuiltInReportTemplate? Ready, ReportTemplate? Stored)
{
    public bool IsBuiltIn => Ready is not null;
    public bool CanDelete => Ready is null && Stored is not null;
    public string Name => Ready?.Name ?? Stored?.Name ?? "";
    public string DisplayName => IsBuiltIn ? $"{Name}  [Hazır]" : Name;

    /// <summary>Hazır şablonlar önce, ardından kullanıcı şablonları.</summary>
    public static IReadOnlyList<ReportTemplateItem> Build(IEnumerable<ReportTemplate> stored) =>
        [.. BuiltInReportTemplates.All.Select(r => new ReportTemplateItem(r, null)), .. stored.Select(s => new ReportTemplateItem(null, s))];
}
