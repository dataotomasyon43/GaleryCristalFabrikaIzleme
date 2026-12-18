using ClosedXML.Excel;

namespace FactoryMonitor.Reporting;

public static class ExcelExporter
{
    public const string DefaultNumberFormat = "#,##0.00";
    private const string PercentFormat = "0%";

    /// <summary>Düzen: başlık, firma, dönem, oluşturma zamanı, (uyarı), boş satır, sütun başlıkları, veri, toplam. Başlık satırı dondurulur.</summary>
    public static byte[] Export(ReportModel report)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("Rapor");
        var cols = report.Columns.Count;
        var row = 1;

        ws.Cell(row, 1).Value = report.Title;
        ws.Cell(row, 1).Style.Font.SetBold().Font.SetFontSize(16);
        ws.Cell(++row, 1).Value = report.CompanyText;
        ws.Cell(++row, 1).Value = "Dönem (bitiş hariç): " + report.RangeText;
        ws.Cell(++row, 1).Value = "Oluşturulma: " + report.CreatedLocal.ToString("dd.MM.yyyy HH:mm");
        if (report.Warning is not null)
        {
            var warn = ws.Range(++row, 1, row, cols);
            warn.Merge().Value = "Uyarı: " + report.Warning;
            warn.Style.Font.SetBold().Font.SetFontColor(XLColor.DarkRed).Fill.SetBackgroundColor(XLColor.LightYellow);
        }
        row += 2;

        var header = row;
        for (var c = 0; c < cols; c++) ws.Cell(header, c + 1).Value = report.Columns[c].Header;
        var headerRange = ws.Range(header, 1, header, cols);
        headerRange.Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(XLColor.FromHtml("#1F3A5F"));
        headerRange.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        foreach (var values in report.Rows) WriteRow(ws, ++row, report.Columns, values);
        if (report.TotalRow is not null)
        {
            WriteRow(ws, ++row, report.Columns, report.TotalRow);
            var total = ws.Range(row, 1, row, cols);
            total.Style.Font.SetBold().Border.SetTopBorder(XLBorderStyleValues.Medium).Fill.SetBackgroundColor(XLColor.LightGray);
        }
        if (row > header) ws.Range(header, 1, row, cols).Style.Border.SetInsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorder(XLBorderStyleValues.Thin);

        ws.SheetView.FreezeRows(header);
        // Başlık bloğu uzun metinleri sütun genişliğini şişirmesin: yalnızca tablo aralığına göre ayarlanır.
        for (var c = 1; c <= cols; c++) ws.Column(c).AdjustToContents(header, Math.Max(row, header));
        foreach (var c in ws.ColumnsUsed()) if (c.Width < 12) c.Width = 12;
        AddLogo(ws, report.Logo, cols);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void WriteRow(IXLWorksheet ws, int row, IReadOnlyList<ReportColumn> columns, IReadOnlyList<object?> values)
    {
        for (var c = 0; c < columns.Count && c < values.Count; c++)
        {
            var cell = ws.Cell(row, c + 1);
            switch (values[c])
            {
                case double d:
                    cell.Value = d;
                    cell.Style.NumberFormat.Format = columns[c].Kind == ReportColumnKind.Percent ? PercentFormat : columns[c].NumberFormat ?? DefaultNumberFormat;
                    break;
                case string s: cell.Value = s; break;
            }
        }
    }

    private static void AddLogo(IXLWorksheet ws, byte[]? logo, int cols)
    {
        if (logo is null) return;
        try
        {
            using var image = new MemoryStream(logo);
            var picture = ws.AddPicture(image).MoveTo(ws.Cell(1, cols + 1));
            const double height = 48;
            picture.Scale(height / picture.Height);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or InvalidOperationException)
        {
            // Bozuk logo raporu engellemez.
        }
    }
}
