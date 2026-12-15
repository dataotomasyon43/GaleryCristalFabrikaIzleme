using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using FactoryMonitor.Reporting;

namespace FactoryMonitor.App.Services;

/// <summary>
/// Raporu A4 yazdırma belgesine çevirir. Kâğıt beyaz, metin koyudur: yazdırma çıktısı uygulama temasından bağımsız olsun diye
/// renkler burada sabittir.
/// </summary>
public static class ReportPrinter
{
    private const double PortraitWidth = 793.7;   // A4, 96 DIP
    private const double PortraitHeight = 1122.5;
    private const double Margin = 40;
    private const double FooterHeight = 24;
    private const double RowHeight = 20;
    private const double HeaderHeight = 24;
    private const int LandscapeAboveColumns = 6;
    private const double CellFontSize = 12;

    private static readonly Brush Ink = Freeze(new SolidColorBrush(Color.FromRgb(0x1B, 0x1F, 0x24)));
    private static readonly Brush Muted = Freeze(new SolidColorBrush(Color.FromRgb(0x5A, 0x64, 0x70)));
    private static readonly Brush Rule = Freeze(new SolidColorBrush(Color.FromRgb(0xC8, 0xCD, 0xD3)));

    private enum RowKind { Header, Data, Total }

    public static FixedDocument Build(ReportModel report)
    {
        var landscape = report.Columns.Count > LandscapeAboveColumns;
        var (width, height) = landscape ? (PortraitHeight, PortraitWidth) : (PortraitWidth, PortraitHeight);
        var columnCount = Math.Max(1, report.Columns.Count);
        var contentWidth = width - 2 * Margin;
        var columnWidth = contentWidth / columnCount;
        var innerHeight = height - 2 * Margin;
        var tableArea = innerHeight - FooterHeight;

        var rows = report.Rows.Concat(report.TotalRow is null ? [] : [report.TotalRow]).ToList();
        var slices = ReportPaging.Split(rows.Select(_ => RowHeight).ToList(),
            tableArea - InfoHeight(report) - HeaderHeight, tableArea - HeaderHeight);
        var headerTexts = report.Columns.Select(c => c.Header).ToList();

        var document = new FixedDocument();
        for (var p = 0; p < slices.Count; p++)
        {
            var slice = slices[p];
            var stack = new StackPanel();
            if (p == 0) stack.Children.Add(InfoBlock(report, contentWidth));
            stack.Children.Add(Row(report.Columns, columnWidth, HeaderHeight, RowKind.Header, headerTexts));
            for (var r = slice.Start; r < slice.Start + slice.Count; r++)
            {
                var isTotal = report.TotalRow is not null && r == rows.Count - 1;
                var texts = report.Columns.Select((c, i) => i < rows[r].Count ? ReportCellFormat.Text(c, rows[r][i]) : "").ToList();
                stack.Children.Add(Row(report.Columns, columnWidth, RowHeight, isTotal ? RowKind.Total : RowKind.Data, texts));
            }

            var body = new Grid { Width = contentWidth, Height = innerHeight };
            body.Children.Add(stack);
            body.Children.Add(new TextBlock
            {
                Text = $"Sayfa {p + 1} / {slices.Count}",
                Foreground = Muted,
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
            });

            var page = new FixedPage { Width = width, Height = height, Background = Brushes.White };
            FixedPage.SetLeft(body, Margin);
            FixedPage.SetTop(body, Margin);
            page.Children.Add(body);
            document.Pages.Add(new PageContent { Child = page });
        }
        return document;
    }

    /// <summary>İlk sayfadaki başlık bloğunun yüksekliği; <see cref="InfoBlock"/> ile aynı değerleri kullanır.</summary>
    private static double InfoHeight(ReportModel report) => 30 + 20 + 20 + 20 + (report.Warning is null ? 0 : 20) + 16;

    private static StackPanel InfoBlock(ReportModel report, double width)
    {
        var stack = new StackPanel { Width = width };
        stack.Children.Add(Line(report.Title, 18, 30, bold: true, width));
        stack.Children.Add(Line(report.CompanyText, CellFontSize, 20, bold: false, width));
        stack.Children.Add(Line("Dönem (bitiş hariç): " + report.RangeText, CellFontSize, 20, bold: false, width));
        stack.Children.Add(Line("Oluşturulma: " + report.CreatedLocal.ToString("dd.MM.yyyy HH:mm"), CellFontSize, 20, bold: false, width));
        if (report.Warning is not null) stack.Children.Add(Line("Uyarı: " + report.Warning, CellFontSize, 20, bold: true, width));
        stack.Children.Add(new Border { Height = 16 });
        return stack;
    }

    private static TextBlock Line(string text, double size, double height, bool bold, double width) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = Ink,
        Height = height,
        Width = width,
        TextWrapping = TextWrapping.NoWrap,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private static Border Row(IReadOnlyList<ReportColumn> columns, double columnWidth, double height, RowKind kind, IReadOnlyList<string> texts)
    {
        var grid = new Grid { Height = height };
        for (var c = 0; c < columns.Count; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(columnWidth) });
            var cell = new TextBlock
            {
                Text = c < texts.Count ? texts[c] : "",
                Foreground = Ink,
                FontSize = CellFontSize,
                FontWeight = kind == RowKind.Data ? FontWeights.Normal : FontWeights.SemiBold,
                TextAlignment = columns[c].Kind == ReportColumnKind.Text ? TextAlignment.Left : TextAlignment.Right,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(4, 0, 4, 0),
            };
            Grid.SetColumn(cell, c);
            grid.Children.Add(cell);
        }

        return kind switch
        {
            RowKind.Header => new Border { Height = height, BorderBrush = Ink, BorderThickness = new Thickness(0, 0, 0, 1), Child = grid },
            RowKind.Total => new Border { Height = height, BorderBrush = Ink, BorderThickness = new Thickness(0, 1, 0, 0), Child = grid },
            _ => new Border { Height = height, BorderBrush = Rule, BorderThickness = new Thickness(0, 0, 0, 0.5), Child = grid },
        };
    }

    private static Brush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }
}
