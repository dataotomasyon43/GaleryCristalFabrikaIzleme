using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using FactoryMonitor.Application.History;

namespace FactoryMonitor.App.Controls;

public enum ChartKind { Column, Line, Area }

/// <param name="BrushKey">Tema fırçası kaynak adı, örneğin "ChartElectricityBrush".</param>
/// <param name="Values">Etiketlerle aynı sırada; null değer boşluk bırakır.</param>
public sealed record ChartSeries(string Name, string BrushKey, IReadOnlyList<double?> Values);

/// <summary>Sütun, çizgi ve alan grafiği. Çizim OnRender'da; paket yok.</summary>
public sealed class ChartView : FrameworkElement
{
    private const double LeftMargin = 52, TopMargin = 10, BottomMargin = 24, TextSize = 12;
    private int _hover = -1;

    public static readonly DependencyProperty SeriesProperty = Register<IReadOnlyList<ChartSeries>?>(nameof(Series), null);
    public static readonly DependencyProperty LabelsProperty = Register<IReadOnlyList<string>?>(nameof(Labels), null);
    public static readonly DependencyProperty KindProperty = Register(nameof(Kind), ChartKind.Column);
    public static readonly DependencyProperty UnitProperty = Register<string?>(nameof(Unit), null);
    public static readonly DependencyProperty EmptyTextProperty = Register(nameof(EmptyText), "Veri yok");

    public IReadOnlyList<ChartSeries>? Series { get => (IReadOnlyList<ChartSeries>?)GetValue(SeriesProperty); set => SetValue(SeriesProperty, value); }
    public IReadOnlyList<string>? Labels { get => (IReadOnlyList<string>?)GetValue(LabelsProperty); set => SetValue(LabelsProperty, value); }
    public ChartKind Kind { get => (ChartKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string EmptyText { get => (string)GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }

    private static DependencyProperty Register<T>(string name, T def) =>
        DependencyProperty.Register(name, typeof(T), typeof(ChartView),
            new FrameworkPropertyMetadata(def, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((ChartView)d)._hover = -1));

    private static Brush Res(string key, Brush fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? fallback;

    private FormattedText Text(string s, Brush brush, double size = TextSize, bool bold = false) => new(
        s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(System.Windows.Application.Current?.TryFindResource("NumericFont") as FontFamily ?? new FontFamily("Segoe UI"),
            FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
        size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private int Count => Labels?.Count ?? 0;

    private Rect Plot(bool legend)
    {
        var extra = legend ? 20 : 0;
        return new Rect(LeftMargin, TopMargin + extra, Math.Max(0, ActualWidth - LeftMargin - 8),
            Math.Max(0, ActualHeight - TopMargin - BottomMargin - extra));
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); // fare olayları için
        var series = Series ?? [];
        var muted = Res("TextMutedBrush", Brushes.Gray);
        var n = Count;
        var hasData = n > 0 && series.Any(s => s.Values.Take(n).Any(v => v is not null));
        if (!hasData)
        {
            var t = Text(EmptyText, muted, 14);
            dc.DrawText(t, new Point((ActualWidth - t.Width) / 2, (ActualHeight - t.Height) / 2));
            return;
        }
        var max = series.SelectMany(s => s.Values.Take(n)).Where(v => v is > 0).Select(v => v!.Value).DefaultIfEmpty(0).Max();
        var legend = series.Count >= 2;
        var plot = Plot(legend);
        if (plot.Width < 40 || plot.Height < 30) return;

        var scale = AxisScale.For(max);
        double Y(double v) => plot.Bottom - v / scale.Max * plot.Height;
        var grid = new Pen(Res("ChartGridBrush", Brushes.DimGray), 1);
        for (var i = 0; i < scale.TickCount; i++)
        {
            var v = scale.Min + i * scale.Step;
            var y = Math.Round(Y(v)) + 0.5;
            dc.DrawLine(grid, new Point(plot.X, y), new Point(plot.Right, y));
            var t = Text(v.ToString("0.##", CultureInfo.CurrentCulture), muted);
            dc.DrawText(t, new Point(plot.X - 6 - t.Width, y - t.Height / 2));
        }

        // X etiketleri: en geniş etiketten adım hesaplanır, çakışma olmaz.
        var slot = plot.Width / n;
        var labels = Labels!.Select(l => Text(l, muted)).ToList();
        var every = Math.Max(1, (int)Math.Ceiling((labels.Max(l => l.Width) + 6) / slot));
        for (var i = 0; i < n; i += every)
            dc.DrawText(labels[i], new Point(plot.X + slot * (i + 0.5) - labels[i].Width / 2, plot.Bottom + 5));

        if (_hover >= 0 && _hover < n)
            dc.DrawRectangle(Res("SurfaceElevatedBrush", Brushes.Gray), null, new Rect(plot.X + slot * _hover, plot.Y, slot, plot.Height));

        if (Kind == ChartKind.Column) DrawColumns(dc, series, plot, slot, Y);
        else DrawLines(dc, series, plot, slot, Y);

        if (legend) DrawLegend(dc, series);
        if (_hover >= 0 && _hover < n) DrawTooltip(dc, series, plot, slot);
    }

    private void DrawColumns(DrawingContext dc, IReadOnlyList<ChartSeries> series, Rect plot, double slot, Func<double, double> y)
    {
        var inner = slot * 0.7;
        var w = inner / series.Count;
        for (var s = 0; s < series.Count; s++)
        {
            var brush = Res(series[s].BrushKey, Brushes.SteelBlue);
            for (var i = 0; i < Count && i < series[s].Values.Count; i++)
            {
                if (series[s].Values[i] is not { } v || v <= 0) continue;
                var x = plot.X + slot * i + (slot - inner) / 2 + w * s;
                var top = y(v);
                dc.DrawRectangle(brush, null, new Rect(x, top, Math.Max(1, w - 1), Math.Max(1, plot.Bottom - top)));
            }
        }
    }

    private void DrawLines(DrawingContext dc, IReadOnlyList<ChartSeries> series, Rect plot, double slot, Func<double, double> y)
    {
        foreach (var s in series)
        {
            var brush = Res(s.BrushKey, Brushes.SteelBlue);
            var pen = new Pen(brush, 2) { LineJoin = PenLineJoin.Round };
            // Boşluk (null) çizgiyi böler; her kesintisiz parça ayrı çizilir.
            var run = new List<Point>();
            for (var i = 0; i < Count && i < s.Values.Count; i++)
            {
                if (s.Values[i] is { } v) run.Add(new Point(plot.X + slot * (i + 0.5), y(Math.Max(0, v))));
                else { DrawRun(dc, run, brush, pen, plot); run.Clear(); }
            }
            DrawRun(dc, run, brush, pen, plot);
        }
    }

    private void DrawRun(DrawingContext dc, List<Point> run, Brush brush, Pen pen, Rect plot)
    {
        if (run.Count == 0) return;
        if (run.Count == 1) { dc.DrawEllipse(brush, null, run[0], 2.5, 2.5); return; }
        if (Kind == ChartKind.Area)
        {
            var area = new StreamGeometry();
            using (var c = area.Open())
            {
                c.BeginFigure(new Point(run[0].X, plot.Bottom), true, true);
                c.PolyLineTo(run, false, false);
                c.LineTo(new Point(run[^1].X, plot.Bottom), false, false);
            }
            area.Freeze();
            var fill = brush.Clone();
            fill.Opacity = 0.25;
            dc.DrawGeometry(fill, null, area);
        }
        var line = new StreamGeometry();
        using (var c = line.Open())
        {
            c.BeginFigure(run[0], false, false);
            c.PolyLineTo(run.Skip(1).ToList(), true, true);
        }
        line.Freeze();
        dc.DrawGeometry(null, pen, line);
    }

    private void DrawLegend(DrawingContext dc, IReadOnlyList<ChartSeries> series)
    {
        var x = LeftMargin;
        foreach (var s in series)
        {
            dc.DrawRectangle(Res(s.BrushKey, Brushes.SteelBlue), null, new Rect(x, TopMargin + 3, 10, 10));
            var t = Text(s.Name, Res("TextSecondaryBrush", Brushes.LightGray));
            dc.DrawText(t, new Point(x + 14, TopMargin));
            x += 14 + t.Width + 16;
        }
    }

    private void DrawTooltip(DrawingContext dc, IReadOnlyList<ChartSeries> series, Rect plot, double slot)
    {
        var primary = Res("TextPrimaryBrush", Brushes.White);
        var secondary = Res("TextSecondaryBrush", Brushes.LightGray);
        var unit = string.IsNullOrEmpty(Unit) ? "" : " " + Unit;
        var head = Text(Labels![_hover], primary, TextSize, true);
        var rows = series.Select(s =>
        {
            var v = _hover < s.Values.Count ? s.Values[_hover] : null;
            var value = v is { } d ? d.ToString("N1", CultureInfo.CurrentCulture) + unit : "–";
            return (Name: Text(s.Name, secondary), Value: Text(value, primary), s.BrushKey);
        }).ToList();
        var nameW = rows.Max(r => r.Name.Width);
        var valueW = rows.Max(r => r.Value.Width);
        var rowH = head.Height + 2;
        var w = Math.Max(head.Width, 14 + nameW + 12 + valueW) + 16;
        var h = 10 + rowH * (rows.Count + 1);
        var cx = plot.X + slot * (_hover + 0.5);
        var x = cx + 12 + w > ActualWidth ? cx - 12 - w : cx + 12;
        x = Math.Max(0, x);
        var y = Math.Clamp(plot.Y + 4, 0, Math.Max(0, ActualHeight - h));
        dc.DrawRoundedRectangle(Res("SurfaceElevatedBrush", Brushes.DimGray), new Pen(Res("BorderBrush", Brushes.Gray), 1), new Rect(x, y, w, h), 4, 4);
        dc.DrawText(head, new Point(x + 8, y + 6));
        var ty = y + 6 + rowH;
        foreach (var r in rows)
        {
            dc.DrawRectangle(Res(r.BrushKey, Brushes.SteelBlue), null, new Rect(x + 8, ty + 4, 8, 8));
            dc.DrawText(r.Name, new Point(x + 22, ty));
            dc.DrawText(r.Value, new Point(x + 22 + nameW + 12, ty));
            ty += rowH;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var plot = Plot((Series?.Count ?? 0) >= 2);
        var p = e.GetPosition(this);
        var i = Count > 0 && plot.Width > 0 && p.X >= plot.X && p.X < plot.Right && p.Y >= plot.Y && p.Y <= plot.Bottom
            ? (int)((p.X - plot.X) / (plot.Width / Count)) : -1;
        if (i == _hover) return;
        _hover = i;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover < 0) return;
        _hover = -1;
        InvalidateVisual();
    }
}
