using System.Globalization;

namespace FactoryMonitor.Reporting;

/// <summary>Rapor hücresinin gösterim metni; ekran tablosu ve yazdırma ortak kullanır.</summary>
public static class ReportCellFormat
{
    public static string Text(ReportColumn column, object? value) => value switch
    {
        double d when column.Kind == ReportColumnKind.Percent => d.ToString("P0", CultureInfo.CurrentCulture),
        double d => d.ToString(column.NumberFormat ?? "N2", CultureInfo.CurrentCulture),
        string s => s,
        _ => "",
    };
}
