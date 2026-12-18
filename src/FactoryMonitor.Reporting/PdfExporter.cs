using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace FactoryMonitor.Reporting;

/// <summary>ExcelExporter ile aynı ReportModel'den A4 PDF üretir. Sütun sayısı 6'dan büyükse yatay sayfa.</summary>
public static class PdfExporter
{
    private const string FontName = "Arial";
    private const int MaxPortraitColumns = 6;

    static PdfExporter()
    {
        // Türkçe karakterler için Windows yazı tipleri (Arial) kullanılır.
        GlobalFontSettings.UseWindowsFontsUnderWindows = true;
    }

    public static byte[] Export(ReportModel report)
    {
        try
        {
            return Render(report, includeLogo: report.Logo is not null);
        }
        catch (Exception) when (report.Logo is not null)
        {
            // Bozuk logo raporu engellemez.
            return Render(report, includeLogo: false);
        }
    }

    private static byte[] Render(ReportModel report, bool includeLogo)
    {
        var document = new Document();
        document.Info.Title = report.Title;
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = FontName;
        normal.Font.Size = 9;

        var section = document.AddSection();
        var page = section.PageSetup;
        page.PageFormat = PageFormat.A4;
        page.Orientation = report.Columns.Count > MaxPortraitColumns ? Orientation.Landscape : Orientation.Portrait;
        page.LeftMargin = page.RightMargin = Unit.FromCentimeter(1.5);
        page.TopMargin = Unit.FromCentimeter(1.5);
        page.BottomMargin = Unit.FromCentimeter(1.8);
        var usable = (page.Orientation == Orientation.Landscape ? page.PageHeight : page.PageWidth) - page.LeftMargin - page.RightMargin;

        var footer = section.Footers.Primary.AddParagraph();
        footer.Format.Alignment = ParagraphAlignment.Right;
        footer.Format.Font.Size = 8;
        footer.AddText("Sayfa ");
        footer.AddPageField();
        footer.AddText(" / ");
        footer.AddNumPagesField();

        if (includeLogo)
        {
            var logo = section.AddImage("base64:" + Convert.ToBase64String(report.Logo!));
            logo.LockAspectRatio = true;
            logo.Height = Unit.FromCentimeter(1.6);
        }
        var title = section.AddParagraph(report.Title);
        title.Format.Font.Size = 16;
        title.Format.Font.Bold = true;
        section.AddParagraph(report.CompanyText);
        section.AddParagraph("Dönem (bitiş hariç): " + report.RangeText);
        var created = section.AddParagraph("Oluşturulma: " + report.CreatedLocal.ToString("dd.MM.yyyy HH:mm"));
        created.Format.SpaceAfter = Unit.FromPoint(6);
        if (report.Warning is not null)
        {
            var warn = section.AddParagraph("Uyarı: " + report.Warning);
            warn.Format.Font.Bold = true;
            warn.Format.Font.Color = Colors.DarkRed;
            warn.Format.SpaceAfter = Unit.FromPoint(6);
        }

        var cols = report.Columns.Count;
        var table = section.AddTable();
        table.Borders.Width = 0.5;
        table.Borders.Color = Colors.Gray;
        table.Format.Font.Size = cols > 10 ? 7 : 9;
        table.TopPadding = table.BottomPadding = Unit.FromPoint(2);
        for (var c = 0; c < cols; c++) table.AddColumn(Unit.FromPoint(usable.Point / Math.Max(cols, 1)));

        var head = table.AddRow();
        head.HeadingFormat = true; // her sayfada tekrarlanır
        head.Shading.Color = Color.FromRgb(0x1F, 0x3A, 0x5F);
        head.Format.Font.Color = Colors.White;
        head.Format.Font.Bold = true;
        head.Format.Alignment = ParagraphAlignment.Center;
        for (var c = 0; c < cols; c++) head.Cells[c].AddParagraph(report.Columns[c].Header);

        foreach (var values in report.Rows) AddRow(table, report.Columns, values, total: false);
        if (report.TotalRow is not null) AddRow(table, report.Columns, report.TotalRow, total: true);

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, false);
        return stream.ToArray();
    }

    private static void AddRow(Table table, IReadOnlyList<ReportColumn> columns, IReadOnlyList<object?> values, bool total)
    {
        var row = table.AddRow();
        if (total)
        {
            row.Format.Font.Bold = true;
            row.Shading.Color = Colors.LightGray;
        }
        for (var c = 0; c < columns.Count; c++)
        {
            var cell = row.Cells[c];
            cell.AddParagraph(ReportCellFormat.Text(columns[c], c < values.Count ? values[c] : null));
            cell.Format.Alignment = columns[c].Kind == ReportColumnKind.Text ? ParagraphAlignment.Left : ParagraphAlignment.Right;
        }
    }
}
