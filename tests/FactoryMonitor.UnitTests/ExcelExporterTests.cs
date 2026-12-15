using ClosedXML.Excel;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Reporting;

namespace FactoryMonitor.UnitTests;

public class ExcelExporterTests
{
    private static ReportModel Sample(string? warning) => new(
        "Elektrik – Bugün", "15.12.2026 00:00 – 16.12.2026 00:00", new DateTime(2026, 12, 15, 17, 0, 0), "Test firma",
        [new("Dönem"), new("Makine"), new("Tüketim (kWh)", ReportColumnKind.Number), new("Veri kapsamı", ReportColumnKind.Percent)],
        [["15.12.2026 00:00", "Feldspat", 1.5, 1.0], ["15.12.2026 01:00", "Feldspat", 2.5, 0.5]],
        ["Toplam", "1 makine", 4.0, null], warning);

    private static IXLWorksheet Open(byte[] bytes) => new XLWorkbook(new MemoryStream(bytes)).Worksheet(1);

    [Fact]
    public void Exported_file_has_expected_total_and_period_borders()
    {
        var ws = Open(ExcelExporter.Export(Sample(null)));

        var total = ws.RowsUsed().Single(r => r.Cell(1).GetString() == "Toplam");
        Assert.Equal(4.0, total.Cell(3).GetDouble(), 6);
        Assert.Contains(ws.CellsUsed(), c => c.GetString().Contains("15.12.2026 00:00 – 16.12.2026 00:00"));
        Assert.Equal("Tüketim (kWh)", ws.CellsUsed().Single(c => c.GetString().StartsWith("Tüketim")).GetString());
        Assert.DoesNotContain(ws.CellsUsed(), c => c.GetString().StartsWith("Uyarı"));
    }

    [Fact]
    public void Header_is_frozen_and_warning_row_is_written_when_data_is_incomplete()
    {
        var ws = Open(ExcelExporter.Export(Sample(ReportService.MissingDataText)));

        Assert.Contains(ws.CellsUsed(), c => c.GetString() == "Uyarı: " + ReportService.MissingDataText);
        var header = ws.RowsUsed().Single(r => r.Cell(1).GetString() == "Dönem");
        Assert.Equal(header.RowNumber(), ws.SheetView.SplitRow);
    }

    [Fact]
    public void Catalog_resolves_previous_month_borders_in_factory_time()
    {
        var now = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
        var p = ReportCatalog.Resolve(ReportRange.PreviousMonth, FactoryCalendar.Istanbul, now)!.Value;
        Assert.Equal(new DateTime(2026, 11, 1), FactoryCalendar.Istanbul.ToLocal(p.StartUtc));
        Assert.Equal(new DateTime(2026, 12, 1), FactoryCalendar.Istanbul.ToLocal(p.EndUtc));
    }

    [Fact]
    public void Template_definition_round_trips_and_rejects_garbage()
    {
        var d = new ReportTemplateDefinition("gas.custom", [1, 2], new DateTime(2026, 12, 1), new DateTime(2026, 12, 5));
        Assert.Equal(d.Key, ReportTemplateDefinition.TryParse(d.ToJson())!.Key);
        Assert.Equal([1, 2], ReportTemplateDefinition.TryParse(d.ToJson())!.MachineIds);
        Assert.Null(ReportTemplateDefinition.TryParse("{bozuk"));
    }
}
