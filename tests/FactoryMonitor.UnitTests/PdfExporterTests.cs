using System.Text;
using System.Text.RegularExpressions;
using FactoryMonitor.Reporting;

namespace FactoryMonitor.UnitTests;

public class PdfExporterTests
{
    [Fact]
    public void Two_page_report_produces_pdf_file()
    {
        var rows = Enumerable.Range(0, 120)
            .Select(i => (IReadOnlyList<object?>)[$"Satır {i} çğışöü", "Feldspat", (double)i, 0.5])
            .ToList();
        var report = new ReportModel("Elektrik – Bugün", "15.12.2026 00:00 – 16.12.2026 00:00", new DateTime(2026, 12, 15, 17, 0, 0), "Test firma",
            [new("Dönem"), new("Makine"), new("Tüketim (kWh)", ReportColumnKind.Number), new("Veri kapsamı", ReportColumnKind.Percent)],
            rows, ["Toplam", "1 makine", 7140.0, null]);

        var bytes = PdfExporter.Export(report);

        Assert.NotEmpty(bytes);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.True(Regex.Matches(Encoding.Latin1.GetString(bytes), @"/Type\s*/Page\b").Count >= 2);
    }
}
