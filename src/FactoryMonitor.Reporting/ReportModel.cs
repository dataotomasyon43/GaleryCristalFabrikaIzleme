namespace FactoryMonitor.Reporting;

public enum ReportColumnKind { Text, Number, Percent }

/// <param name="NumberFormat">Excel biçimi; yalnızca Number için (varsayılan #,##0.00).</param>
public sealed record ReportColumn(string Header, ReportColumnKind Kind = ReportColumnKind.Text, string? NumberFormat = null);

/// <summary>Ekran önizlemesi ve Excel çıktısı için ortak rapor. Hücreler: string, double veya null; Percent sütunu 0-1 verir.</summary>
/// <param name="RangeText">Dönem sınırları, ör. "01.12.2026 00:00 – 02.12.2026 00:00" (bitiş hariç).</param>
/// <param name="CreatedLocal">Fabrika yerel saati.</param>
/// <param name="Warning">Veri eksikse uyarı metni; yoksa null.</param>
public sealed record ReportModel(string Title, string RangeText, DateTime CreatedLocal, string CompanyText,
    IReadOnlyList<ReportColumn> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows, IReadOnlyList<object?>? TotalRow,
    string? Warning = null, byte[]? Logo = null);
