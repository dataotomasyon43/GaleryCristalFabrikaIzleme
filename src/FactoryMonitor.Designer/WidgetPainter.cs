using System.Globalization;
using System.Windows;
using System.Windows.Media;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Core.Time;
using MahApps.Metro.IconPacks;

namespace FactoryMonitor.Designer;

/// <summary>Göstergeleri çizer. Bütün türler aynı çerçeve, başlık ve kalite davranışını kullanır.</summary>
internal sealed class WidgetPainter(double pixelsPerDip, ScreenData data, bool isDesign)
{
    private const double Pad = 14, TitleSize = 15;
    /// <summary>KPI kartı tag'e bağlı değildir; değeri bu sanal numarayla göstergenin ortak hesabına verilir.</summary>
    private const int KpiTag = -1;
    // Kayıtlı örnekler dakikada bir yazılır; bu aralıktaki kopukluk çizgiyle birleştirilir.
    private static readonly TimeSpan TrendGap = TimeSpan.FromSeconds(90);

    /// <summary>Tek bir göstergedeki hata ekranın kalanını etkilemez.</summary>
    public void Draw(DrawingContext target, ScreenItem item)
    {
        var state = item.Type == WidgetCatalog.HomeKpi ? KpiState(item) : WidgetState.Evaluate(item, data.Readings);
        if (!state.IsVisible && !isDesign) return;
        var drawing = new DrawingGroup();
        try
        {
            using var dc = drawing.Open();
            new Canvas(dc, item, state, data, pixelsPerDip, isDesign).Draw();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException or FormatException)
        {
            return;
        }
        target.PushTransform(new TranslateTransform(item.X, item.Y));
        target.PushClip(new RectangleGeometry(new Rect(0, 0, item.Width, item.Height)));
        if (!state.IsVisible) target.PushOpacity(0.4);
        target.DrawDrawing(drawing);
        if (!state.IsVisible) target.Pop();
        target.Pop();
        target.Pop();
    }

    private WidgetState KpiState(ScreenItem item)
    {
        var card = item.Text(WidgetKeys.Card);
        var reading = data.Home?.Kpis.GetValueOrDefault(card ?? "") ?? Reading.None;
        var (unit, decimals) = HomeScreen.CardFormat(card);
        var bound = (item with { TagId = KpiTag }).With(WidgetKeys.Decimals, decimals.ToString(CultureInfo.InvariantCulture));
        if (reading.Unit is null) bound = bound.With(WidgetKeys.Unit, unit);
        return WidgetState.Evaluate(bound, new Dictionary<int, Reading>(data.Readings) { [KpiTag] = reading });
    }

    private enum At { Left, Center, Right }

    private sealed class Canvas(DrawingContext dc, ScreenItem item, WidgetState state, ScreenData data, double pixelsPerDip, bool isDesign)
    {
        private readonly double _w = item.Width, _h = item.Height;
        private readonly string _title = item.Text(WidgetKeys.Title) ?? item.Type switch
        {
            WidgetCatalog.HomeKpi => HomeScreen.CardTitle(item.Text(WidgetKeys.Card)),
            WidgetCatalog.HomeChart => HomeScreen.ChartTitle(item.Text(WidgetKeys.Chart)),
            _ => item.TagId is { } id && data.Tags.TryGetValue(id, out var tag) ? tag.Label : WidgetCatalog.Find(item.Type)?.Label ?? "",
        };
        private readonly Brush _secondary = Palette.Brush("TextSecondary"), _muted = Palette.Brush("TextMuted"), _line = Palette.Brush("Border");

        private Brush ValueBrush => state.IsValid ? Palette.Brush(state.Color) : _muted;
        private Brush TextBrush => !state.IsValid ? _muted : state.IsAlarm ? Palette.Brush(state.Color) : Palette.Brush("TextPrimary");

        public void Draw()
        {
            switch (item.Type)
            {
                case WidgetCatalog.Value: Card(null); break;
                case WidgetCatalog.Counter: Card(PackIconLucideKind.Binary); break;
                case WidgetCatalog.Energy: Card(PackIconLucideKind.Zap); break;
                case WidgetCatalog.Gas: Card(PackIconLucideKind.Flame); break;
                case WidgetCatalog.Gauge or WidgetCatalog.Pressure or WidgetCatalog.Speed: Gauge(); break;
                case WidgetCatalog.Bar: Bar(); break;
                case WidgetCatalog.Temperature: Thermometer(); break;
                case WidgetCatalog.Trend: Trend(); break;
                case WidgetCatalog.Table: Table(); break;
                case WidgetCatalog.Lamp: Lamp(); break;
                case WidgetCatalog.Motor or WidgetCatalog.Fan or WidgetCatalog.Pump or WidgetCatalog.Valve or WidgetCatalog.Silo
                    or WidgetCatalog.Conveyor or WidgetCatalog.Elevator: Equipment(); break;
                case WidgetCatalog.Status: Status(); break;
                case WidgetCatalog.Image: Picture(); break;
                case WidgetCatalog.Heading: FreeText(FontWeights.SemiBold); break;
                case WidgetCatalog.Label: FreeText(FontWeights.Normal); break;
                case WidgetCatalog.Divider: Divider(); break;
                case WidgetCatalog.HomeKpi: Kpi(); break;
                case WidgetCatalog.HomeMachine: OneMachine(); break;
                case WidgetCatalog.HomeMachines: AllMachines(); break;
                case WidgetCatalog.HomeChart: ColumnChart(); break;
                default: if (isDesign) Placeholder("Bu sürümün tanımadığı gösterge"); break;
            }
        }

        // Ortak parçalar

        private void Frame()
        {
            var fill = item.Text(WidgetKeys.Background) switch { "none" => null, "raised" => Palette.Brush("SurfaceElevated"), _ => Palette.Brush("Surface") };
            var pen = state.IsAlarm ? new Pen(Palette.Brush(state.Color), 2) : item.Text(WidgetKeys.Border) == "none" ? null : new Pen(_line, 1);
            var inset = (pen?.Thickness ?? 0) / 2;
            dc.DrawRoundedRectangle(fill, pen, Box(inset, inset, _w - 2 * inset, _h - 2 * inset), 4, 4);
        }

        private static Rect Box(double x, double y, double w, double h) => new(x, y, Math.Max(0, w), Math.Max(0, h));

        private FormattedText? Text(string? text, double size, Brush brush, double maxWidth, bool numeric = false, FontWeight? weight = null, double maxHeight = 0)
        {
            if (string.IsNullOrEmpty(text) || maxWidth < 4) return null;
            var f = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(Palette.Font(numeric), FontStyles.Normal, weight ?? FontWeights.Normal, FontStretches.Normal), Math.Clamp(size, 6, 200), brush, pixelsPerDip)
            {
                MaxTextWidth = maxWidth, Trimming = TextTrimming.CharacterEllipsis,
            };
            if (maxHeight > 0) f.MaxTextHeight = Math.Max(size, maxHeight); else f.MaxLineCount = 1;
            return f;
        }

        private void Put(FormattedText? text, double x, double y, At at = At.Left)
        {
            if (text is not null) dc.DrawText(text, new Point(at switch { At.Center => x - text.Width / 2, At.Right => x - text.Width, _ => x }, y));
        }

        private void Icon(PackIconLucideKind kind, double x, double y, double size, Brush brush)
        {
            // Simge verisi kendi ölçeğinde ve dikeyde ters saklanır; çevrilip istenen boyuta sığdırılır.
            var g = Palette.Icon(kind);
            var b = g.Bounds;
            if (b.IsEmpty) return;
            var k = size / Math.Max(b.Width, b.Height);
            dc.PushTransform(new MatrixTransform(k, 0, 0, -k, x + (size - b.Width * k) / 2 - b.X * k, y + (size - b.Height * k) / 2 + b.Bottom * k));
            dc.DrawGeometry(brush, null, g);
            dc.Pop();
        }

        /// <summary>Başlık ve güncel olmayan değer uyarısı. Başlığın altındaki ilk boş noktayı döndürür.</summary>
        private double Header(double rightSpace = 0)
        {
            var x = Pad;
            if (state.IsDimmed) { Icon(PackIconLucideKind.Clock, x, 12, 14, Palette.Brush("Warning")); x += 18; }
            Put(Text(_title, TitleSize, _secondary, _w - x - Pad - rightSpace), x, 9);
            return _title.Length > 0 || state.IsDimmed ? 32 : 8;
        }

        /// <summary>Değer ve birimi verilen genişliğe sığdırır.</summary>
        private void Value(double x, double y, double maxWidth, double size, At at, Brush brush)
        {
            size = item.Number(WidgetKeys.FontSize) ?? size;
            var unit = Text(state.Unit, Math.Max(13, size * 0.5), _secondary, maxWidth);
            var gap = unit is null ? 0 : 5 + unit.Width;
            var value = Text(state.Text, size, brush, 10_000, numeric: true)!;
            if (value.Width + gap > maxWidth && value.Width > 0)
            {
                size = Math.Max(9, size * Math.Max(0.1, (maxWidth - gap) / value.Width));
                value = Text(state.Text, size, brush, 10_000, numeric: true)!;
            }
            var left = at switch { At.Center => x - (value.Width + gap) / 2, At.Right => x - value.Width - gap, _ => x };
            Put(value, left, y);
            if (unit is not null) Put(unit, left + value.Width + 5, y + value.Baseline - unit.Baseline);
        }

        // Göstergeler

        private void Card(PackIconLucideKind? icon)
        {
            Frame();
            var top = Header(icon is null ? 0 : 24);
            if (icon is { } kind) Icon(kind, _w - Pad - 16, 10, 16, state.IsValid ? Palette.Brush(item.Text(WidgetKeys.Color) is "TextPrimary" ? "PrimaryLight" : state.Color) : _muted);
            var size = Math.Clamp((_h - top) * 0.5, 14, 64);
            Value(Pad, top + Math.Max(0, (_h - top - Pad / 2 - size * 1.3) / 2), _w - 2 * Pad, size, At.Left, icon is null ? ValueBrush : TextBrush);
        }

        private void Gauge()
        {
            Frame();
            var top = Header();
            var radius = Math.Max(10, Math.Min((_w - 2 * Pad) / 2, (_h - top - Pad) / 1.72));
            var center = new Point(_w / 2, top + radius);
            var thick = Math.Clamp(radius * 0.16, 5, 18);
            Arc(center, radius - thick / 2, 0, 1, _line, thick);
            if (state.Fraction is { } f && f > 0.002) Arc(center, radius - thick / 2, 0, f, ValueBrush, thick);
            if (Position(WidgetKeys.AlarmHigh) is { } high) Arc(center, radius + 1, high, 1, Palette.Brush(item.Text(WidgetKeys.AlarmColor)), 2);
            if (Position(WidgetKeys.AlarmLow) is { } low) Arc(center, radius + 1, 0, low, Palette.Brush(item.Text(WidgetKeys.AlarmColor)), 2);
            var size = radius * 0.42;
            Value(center.X, center.Y - size * 0.7, (radius - thick) * 1.7, size, At.Center, TextBrush);
            var y = center.Y + radius * 0.72;
            Put(Text(item.Text(WidgetKeys.Min), 13, _muted, radius), center.X - radius * 0.72, y);
            Put(Text(item.Text(WidgetKeys.Max), 13, _muted, radius), center.X + radius * 0.72, y, At.Right);
        }

        private double? Position(string key) => item.Number(key) is { } v && item.Number(WidgetKeys.Min) is { } min && item.Number(WidgetKeys.Max) is { } max && max > min
            ? Math.Clamp((v - min) / (max - min), 0, 1) : null;

        /// <summary>270 derecelik göstergede iki oran arasındaki yay.</summary>
        private void Arc(Point c, double r, double from, double to, Brush brush, double thickness)
        {
            if (to - from < 0.001 || r < 1) return;
            Point On(double f) { var a = (135 + 270 * f) * Math.PI / 180; return new(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
            var g = new StreamGeometry();
            using (var s = g.Open())
            {
                s.BeginFigure(On(from), false, false);
                s.ArcTo(On(to), new Size(r, r), 0, (to - from) * 270 > 180, SweepDirection.Clockwise, true, false);
            }
            dc.DrawGeometry(null, new Pen(brush, thickness), g);
        }

        private void Bar()
        {
            Frame();
            Put(Text(_title, TitleSize, _secondary, _w * 0.5 - Pad), Pad, 11);
            Value(_w - Pad, 6, _w * 0.45, 22, At.Right, TextBrush);
            var scale = _h >= 80;
            var bar = Box(Pad, 40, _w - 2 * Pad, _h - 40 - (scale ? 28 : Pad));
            dc.DrawRoundedRectangle(Palette.Brush("SurfaceElevated"), null, bar, 3, 3);
            if (state.Fraction is { } f) dc.DrawRoundedRectangle(ValueBrush, null, Box(bar.X, bar.Y, bar.Width * f, bar.Height), 3, 3);
            foreach (var key in (string[])[WidgetKeys.AlarmLow, WidgetKeys.AlarmHigh])
                if (Position(key) is { } p) dc.DrawRectangle(Palette.Brush(item.Text(WidgetKeys.AlarmColor)), null, Box(bar.X + bar.Width * p - 1, bar.Y - 3, 2, bar.Height + 6));
            if (!scale) return;
            Put(Text(item.Text(WidgetKeys.Min), 13, _muted, _w / 2), Pad, _h - 22);
            Put(Text(item.Text(WidgetKeys.Max), 13, _muted, _w / 2), _w - Pad, _h - 22, At.Right);
        }

        private void Thermometer()
        {
            Frame();
            var top = Header();
            var size = Math.Clamp(_h * 0.1, 14, 40);
            var bottom = _h - size * 1.3 - Pad;
            var r = Math.Clamp((bottom - top) * 0.09, 7, 18);
            var bulb = new Point(_w / 2, bottom - r - 4);
            var (tubeTop, tubeBottom) = (top + 4, bulb.Y - r);
            dc.DrawRoundedRectangle(Palette.Brush("SurfaceElevated"), null, Box(bulb.X - r * 0.55, tubeTop, r * 1.1, bulb.Y - tubeTop), r * 0.55, r * 0.55);
            dc.DrawEllipse(state.Fraction is null ? Palette.Brush("SurfaceElevated") : ValueBrush, null, bulb, r, r);
            if (state.Fraction is { } f)
            {
                var y = tubeBottom - (tubeBottom - tubeTop) * f;
                dc.DrawRoundedRectangle(ValueBrush, null, Box(bulb.X - r * 0.55, y, r * 1.1, bulb.Y - y), r * 0.55, r * 0.55);
            }
            Put(Text(item.Text(WidgetKeys.Max), 13, _muted, _w / 2 - r), bulb.X + r + 4, tubeTop - 2);
            Put(Text(item.Text(WidgetKeys.Min), 13, _muted, _w / 2 - r), bulb.X + r + 4, tubeBottom - 12);
            Value(_w / 2, bottom, _w - Pad, size, At.Center, TextBrush);
        }

        private void Trend()
        {
            Frame();
            Header(_w * 0.4);
            Value(_w - Pad, 6, _w * 0.38, 22, At.Right, TextBrush);
            var minutes = item.Integer(WidgetKeys.Minutes) ?? 15;
            var now = DateTime.UtcNow;
            var start = now.AddMinutes(-minutes);
            var points = item.TagId is { } id ? data.Trends?.Get(id, start) ?? [] : [];
            var plot = Box(56, 40, _w - 56 - Pad, _h - 40 - 28);
            if (plot.Width < 20 || plot.Height < 20) return;

            var low = item.Number(WidgetKeys.Min) ?? (points.Count > 0 ? points.Min(p => p.Value) : 0);
            var high = item.Number(WidgetKeys.Max) ?? (points.Count > 0 ? points.Max(p => p.Value) : 1);
            // Sabit değer düz çizgi olsun, ölçek gürültüyü büyütmesin.
            var margin = Math.Max((high - low) * 0.1, Math.Max(Math.Abs(high) * 0.01, 1e-6));
            if (item.Number(WidgetKeys.Min) is null) low -= margin;
            if (item.Number(WidgetKeys.Max) is null) high += margin;
            if (high <= low) high = low + 1;
            var decimals = high - low >= 10 ? 0 : high - low >= 1 ? 1 : 2;
            double Y(double v) => plot.Bottom - (Math.Clamp(v, low, high) - low) / (high - low) * plot.Height;

            for (var i = 0; i <= 3; i++)
            {
                var v = low + (high - low) * i / 3;
                dc.DrawLine(new Pen(_line, 1), new Point(plot.X, Y(v)), new Point(plot.Right, Y(v)));
                Put(Text(WidgetState.Format(v, decimals), 13, _muted, 46), plot.X - 6, Y(v) - 8, At.Right);
            }
            Put(Text(minutes >= 60 ? $"{minutes / 60} saat önce" : $"{minutes} dk önce", 13, _muted, plot.Width / 2), plot.X, plot.Bottom + 6);
            Put(Text("şimdi", 13, _muted, plot.Width / 2), plot.Right, plot.Bottom + 6, At.Right);
            if (points.Count < 2)
            {
                Put(Text("Veri birikiyor", 13, _muted, plot.Width), plot.X + plot.Width / 2, plot.Y + plot.Height / 2 - 10, At.Center);
                return;
            }
            var g = new StreamGeometry();
            using (var s = g.Open())
            {
                DateTime? last = null;
                foreach (var p in points)
                {
                    var at = new Point(plot.X + (p.TimeUtc - start).TotalMinutes / minutes * plot.Width, Y(p.Value));
                    if (last is null || p.TimeUtc - last > TrendGap) s.BeginFigure(at, false, false); else s.LineTo(at, true, true);
                    last = p.TimeUtc;
                }
            }
            dc.DrawGeometry(null, new Pen(Palette.Brush(item.Text(WidgetKeys.Color)), 2) { LineJoin = PenLineJoin.Round }, g);
        }

        private void Table()
        {
            Frame();
            Put(Text(_title, 17, Palette.Brush("TextPrimary"), _w - 2 * Pad, weight: FontWeights.SemiBold), Pad, 10);
            var rows = item.TagList(WidgetKeys.Rows);
            var top = _title.Length > 0 ? 40.0 : 8;
            if (rows.Count == 0)
            {
                Put(Text("Satır seçilmedi", 13, _muted, _w - 2 * Pad), _w / 2, (_h + top) / 2 - 10, At.Center);
                return;
            }
            var size = item.Number(WidgetKeys.FontSize) ?? 16;
            var height = Math.Clamp((_h - top - 4) / rows.Count, size * 1.5, size * 2.4);
            var fits = Math.Max(0, (int)((_h - top - 4) / height));
            for (var i = 0; i < Math.Min(fits, rows.Count); i++)
            {
                var y = top + i * height;
                dc.DrawLine(new Pen(_line, 1), new Point(Pad, y), new Point(_w - Pad, y));
                var row = WidgetState.Evaluate(item with { TagId = rows[i] }, data.Readings);
                var known = data.Tags.GetValueOrDefault(rows[i]);
                var textY = y + (height - size * 1.35) / 2;
                if (i == fits - 1 && rows.Count > fits)
                {
                    Put(Text($"ve {rows.Count - fits + 1} satır daha, göstergeyi büyütün", size * 0.9, Palette.Brush("Warning"), _w - 2 * Pad), Pad, textY);
                    break;
                }
                var reading = data.Readings.GetValueOrDefault(rows[i]);
                var value = known?.IsBit == true && row.Text != "–" ? reading!.Value != 0 ? "Açık" : "Kapalı" : string.IsNullOrEmpty(row.Unit) ? row.Text : $"{row.Text} {row.Unit}";
                var right = Text(value, size, row.IsValid ? Palette.Brush("TextPrimary") : _muted, _w * 0.5, numeric: true);
                Put(right, _w - Pad, textY, At.Right);
                Put(Text(known?.Label ?? "Silinmiş tag", size, _secondary, _w - 2 * Pad - (right?.Width ?? 0) - 10), Pad, textY);
            }
        }

        private string StateText => !state.IsValid ? state.IsDimmed ? "Güncel değil" : "Veri yok" : item.Text(state.IsOn ? WidgetKeys.OnText : WidgetKeys.OffText) ?? "";

        private void Lamp()
        {
            Frame();
            var size = item.Number(WidgetKeys.FontSize) ?? 16;
            var r = Math.Clamp(_h * 0.16, 5, 16);
            var center = new Point(Pad + r, _h / 2);
            if (state.IsValid && state.IsOn) dc.DrawEllipse(Translucent(state.Color), null, center, r * 1.6, r * 1.6);
            dc.DrawEllipse(state.IsValid ? Palette.Brush(state.Color) : null, state.IsValid ? null : new Pen(_muted, 1.5), center, r, r);
            var x = Pad + 2 * r + 12;
            var text = Text(StateText, size, state.IsValid && state.IsOn ? Palette.Brush(state.Color) : _secondary, _w * 0.45, weight: FontWeights.SemiBold);
            Put(text, _w - Pad, _h / 2 - size * 0.68, At.Right);
            Put(Text(_title, size, Palette.Brush("TextPrimary"), _w - x - Pad - (text?.Width ?? 0) - 8), x, _h / 2 - size * 0.68);
        }

        private static SolidColorBrush Translucent(string color) => new((Palette.Brush(color) as SolidColorBrush)?.Color ?? Colors.Gray) { Opacity = 0.25 };

        /// <summary>P&amp;ID benzeri simge: daire içinde M, kanat veya pompa üçgeni.</summary>
        private void Equipment()
        {
            Frame();
            var size = item.Number(WidgetKeys.FontSize) ?? 16;
            var extra = item.Integer(WidgetKeys.ValueTag) is { } tag ? WidgetState.Evaluate(item with { TagId = tag }, data.Readings) : null;
            var text = size * (extra is null ? 3 : 4.4);
            var r = Math.Max(8, Math.Min(_w / 2 - Pad, (_h - text - Pad - 8) / 2));
            var c = new Point(_w / 2, Pad + r);
            var brush = ValueBrush;
            dc.DrawEllipse(state is { IsValid: true, IsOn: true } ? Translucent(state.Color) : null, new Pen(brush, Math.Clamp(r * 0.08, 2, 5)), c, r - 2, r - 2);
            if (item.Type == WidgetCatalog.Motor)
            {
                var m = Text("M", r * 0.95, brush, 2 * r, weight: FontWeights.SemiBold)!;
                Put(m, c.X, c.Y - m.Height / 2, At.Center);
            }
            else if (item.Type == WidgetCatalog.Fan) Icon(PackIconLucideKind.Fan, c.X - r * 0.62, c.Y - r * 0.62, r * 1.24, brush);
            else
            {
                var g = new StreamGeometry();
                using (var s = g.Open()) EquipmentSymbol(s, item.Type, c, r);
                dc.DrawGeometry(brush, null, g);
            }
            var y = c.Y + r + 8;
            Put(Text(_title, size, Palette.Brush("TextPrimary"), _w - Pad, weight: FontWeights.SemiBold), c.X, y, At.Center);
            Put(Text(StateText, size * 0.9, state is { IsValid: true, IsOn: true } ? brush : _secondary, _w - Pad), c.X, y + size * 1.4, At.Center);
            if (extra is not null)
                Put(Text($"{extra.Text} {extra.Unit}".Trim(), size, extra.IsValid ? Palette.Brush("TextPrimary") : _muted, _w - Pad, numeric: true), c.X, y + size * 2.8, At.Center);
        }

        /// <summary>Daire içindeki simge. Pompa üçgeni varsayılandır.</summary>
        private static void EquipmentSymbol(StreamGeometryContext s, string type, Point c, double r)
        {
            switch (type)
            {
                case WidgetCatalog.Valve:
                    // İki üçgen merkezde birbirine değer.
                    Polygon(s, new Point(c.X - r * 0.7, c.Y - r * 0.5), new Point(c.X, c.Y), new Point(c.X - r * 0.7, c.Y + r * 0.5));
                    Polygon(s, new Point(c.X + r * 0.7, c.Y - r * 0.5), new Point(c.X, c.Y), new Point(c.X + r * 0.7, c.Y + r * 0.5));
                    break;
                case WidgetCatalog.Silo:
                    // Üstte dikdörtgen gövde, altta koni.
                    Polygon(s, new Point(c.X - r * 0.5, c.Y - r * 0.7), new Point(c.X + r * 0.5, c.Y - r * 0.7), new Point(c.X + r * 0.5, c.Y + r * 0.1),
                        new Point(c.X, c.Y + r * 0.8), new Point(c.X - r * 0.5, c.Y + r * 0.1));
                    break;
                case WidgetCatalog.Conveyor:
                    RoundedBar(s, new Rect(c.X - r * 0.6, c.Y - r * 0.2, r * 1.2, r * 0.4), r * 0.2);
                    Wheel(s, new Point(c.X - r * 0.6, c.Y), r * 0.22);
                    Wheel(s, new Point(c.X + r * 0.6, c.Y), r * 0.22);
                    break;
                case WidgetCatalog.Elevator:
                    RoundedBar(s, new Rect(c.X - r * 0.2, c.Y - r * 0.6, r * 0.4, r * 1.2), r * 0.2);
                    Wheel(s, new Point(c.X, c.Y - r * 0.6), r * 0.22);
                    Wheel(s, new Point(c.X, c.Y + r * 0.6), r * 0.22);
                    break;
                default:
                    Polygon(s, new Point(c.X - r * 0.4, c.Y - r * 0.55), new Point(c.X + r * 0.6, c.Y), new Point(c.X - r * 0.4, c.Y + r * 0.55));
                    break;
            }
        }

        private static void Polygon(StreamGeometryContext s, params Point[] points)
        {
            s.BeginFigure(points[0], true, true);
            foreach (var p in points.AsSpan(1)) s.LineTo(p, true, false);
        }

        private static void RoundedBar(StreamGeometryContext s, Rect b, double rad)
        {
            s.BeginFigure(new Point(b.Left + rad, b.Top), true, true);
            s.LineTo(new Point(b.Right - rad, b.Top), true, false);
            s.ArcTo(new Point(b.Right, b.Top + rad), new Size(rad, rad), 0, false, SweepDirection.Clockwise, true, false);
            s.LineTo(new Point(b.Right, b.Bottom - rad), true, false);
            s.ArcTo(new Point(b.Right - rad, b.Bottom), new Size(rad, rad), 0, false, SweepDirection.Clockwise, true, false);
            s.LineTo(new Point(b.Left + rad, b.Bottom), true, false);
            s.ArcTo(new Point(b.Left, b.Bottom - rad), new Size(rad, rad), 0, false, SweepDirection.Clockwise, true, false);
            s.LineTo(new Point(b.Left, b.Top + rad), true, false);
            s.ArcTo(new Point(b.Left + rad, b.Top), new Size(rad, rad), 0, false, SweepDirection.Clockwise, true, false);
        }

        private static void Wheel(StreamGeometryContext s, Point c, double r)
        {
            s.BeginFigure(new Point(c.X + r, c.Y), true, true);
            s.ArcTo(new Point(c.X - r, c.Y), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            s.ArcTo(new Point(c.X + r, c.Y), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
        }

        private void Status()
        {
            Frame();
            var m = data.Machine;
            var (label, color) = m?.RunState switch
            {
                MachineRunState.Running => ("Çalışıyor", "Success"), MachineRunState.Stopped => ("Duruyor", "Idle"), _ => ("Veri yok", "Idle"),
            };
            var cy = _h / 2;
            var badge = Text(label, 16, Palette.Brush(color == "Idle" ? "TextSecondary" : color), 200, weight: FontWeights.SemiBold)!;
            dc.DrawRoundedRectangle(Translucent(color), null, Box(Pad, cy - 16, badge.Width + 24, 32), 3, 3);
            Put(badge, Pad + 12, cy - badge.Height / 2);
            var x = Pad + badge.Width + 44;
            x = Link("Makine PLC", m?.MachineLink ?? DataQuality.NoData, x, cy);
            x = Link("Enerji PLC", m?.EnergyLink ?? DataQuality.NoData, x, cy);
            var last = m?.LastReadUtc is { } t ? "Son okuma: " + FactoryCalendar.Istanbul.ToLocal(t).ToString("HH:mm:ss", CultureInfo.CurrentCulture) : "Okuma yok";
            if (Text(last, 15, _secondary, _w - x - Pad) is { } text && x + text.Width + Pad <= _w) Put(text, _w - Pad, cy - text.Height / 2, At.Right);
        }

        private double Link(string label, DataQuality q, double x, double cy, double k = 1)
        {
            var (icon, color) = q switch
            {
                DataQuality.Good => (PackIconLucideKind.CircleCheck, "Success"), DataQuality.Stale => (PackIconLucideKind.Clock, "Warning"),
                DataQuality.Bad => (PackIconLucideKind.TriangleAlert, "Warning"), DataQuality.Disconnected => (PackIconLucideKind.CircleX, "Danger"),
                _ => (PackIconLucideKind.CircleDashed, "Idle"),
            };
            Icon(icon, x, cy - 8 * k, 16 * k, Palette.Brush(color));
            var text = Text(label, 15 * k, _secondary, _w - x - 22 * k - Pad);
            Put(text, x + 24 * k, cy - (text?.Height ?? 0) / 2);
            return x + 50 * k + (text?.Width ?? 0);
        }

        private void Picture()
        {
            Frame();
            if (item.Integer(WidgetKeys.Image) is { } id && data.Images.TryGetValue(id, out var image) && image is { Width: > 0, Height: > 0 })
            {
                var k = Math.Min(_w / image.Width, _h / image.Height);
                dc.DrawImage(image, Box((_w - image.Width * k) / 2, (_h - image.Height * k) / 2, image.Width * k, image.Height * k));
            }
            else if (isDesign) Placeholder("Sağdan resim seçin");
        }

        private void Placeholder(string text)
        {
            dc.DrawRectangle(null, new Pen(_muted, 1) { DashStyle = DashStyles.Dash }, Box(1, 1, _w - 2, _h - 2));
            Put(Text(text, 13, _muted, _w - 8), _w / 2, _h / 2 - 9, At.Center);
        }

        private void FreeText(FontWeight weight)
        {
            var text = Text(item.Text(WidgetKeys.Text), item.Number(WidgetKeys.FontSize) ?? 14, Palette.Brush(item.Text(WidgetKeys.Color)), _w, weight: weight, maxHeight: _h);
            if (text is null) { if (isDesign) Placeholder("Metin"); return; }
            text.TextAlignment = item.Text(WidgetKeys.Align) switch { "center" => TextAlignment.Center, "right" => TextAlignment.Right, _ => TextAlignment.Left };
            dc.DrawText(text, new Point(0, 0));
        }

        private void Divider()
        {
            var brush = Palette.Brush(item.Text(WidgetKeys.Color));
            if (_w >= _h) dc.DrawRectangle(brush, null, Box(0, _h / 2 - 1, _w, 2)); else dc.DrawRectangle(brush, null, Box(_w / 2 - 1, 0, 2, _h));
        }

        // Ana sayfa

        private void Kpi()
        {
            if (item.Text(WidgetKeys.Card) != HomeLayout.RunningId) { Card(null); return; }
            Frame();
            var top = Header();
            var size = item.Number(WidgetKeys.FontSize) ?? Math.Clamp((_h - top) * 0.5, 14, 64);
            var text = data.Home?.RunningText ?? "–";
            Put(Text(text, size, text == "–" ? _muted : Palette.Brush(item.Text(WidgetKeys.Color)), _w - 2 * Pad, numeric: true),
                Pad, top + Math.Max(0, (_h - top - Pad / 2 - size * 1.3) / 2));
        }

        private void OneMachine()
        {
            var machine = item.Integer(WidgetKeys.Machine) is { } id ? data.Home?.Machines.FirstOrDefault(m => m.Machine.Id == id) : null;
            if (machine is not null) { Tile(Box(0, 0, _w, _h), machine); return; }
            if (isDesign) Placeholder(item.Integer(WidgetKeys.Machine) is null ? "Sağdan makine seçin" : "Makine bulunamadı");
        }

        private void AllMachines()
        {
            Frame();
            var machines = data.Home?.Machines ?? [];
            if (machines.Count == 0)
            {
                Put(Text("Tanımlı makine yok", 15, _muted, _w - 2 * Pad), _w / 2, _h / 2 - 10, At.Center);
                return;
            }
            var boxes = HomeTiles.Layout(_w, _h, machines.Count);
            for (var i = 0; i < boxes.Count; i++) Tile(boxes[i], machines[i]);
        }

        /// <summary>Eski ana sayfadaki makine kartının karşılığı. Küçük kutuda yazılar oranla küçülür.</summary>
        private void Tile(Rect r, MachineSnapshot m)
        {
            dc.DrawRoundedRectangle(Palette.Brush("Surface"), new Pen(_line, 1), Box(r.X + 0.5, r.Y + 0.5, r.Width - 1, r.Height - 1), 4, 4);
            var k = Math.Clamp(Math.Min(r.Width / 330, r.Height / 220), 0.45, 1.6);
            var pad = 16 * k;
            var (x, y, w) = (r.X + pad, r.Y + pad, r.Width - 2 * pad);
            if (w < 20) return;

            var (label, color) = m.RunState switch
            {
                MachineRunState.Running => ("Çalışıyor", "Success"), MachineRunState.Stopped => ("Duruyor", "Idle"), _ => ("Veri yok", "Idle"),
            };
            var badge = Text(label, 13 * k, Palette.Brush(color == "Idle" ? "TextSecondary" : color), w / 2, weight: FontWeights.SemiBold);
            var badgeWidth = badge is null ? 0 : badge.Width + 16 * k;
            if (badge is not null)
            {
                dc.DrawRoundedRectangle(Translucent(color), null, Box(r.Right - pad - badgeWidth, y, badgeWidth, badge.Height + 6 * k), 3, 3);
                Put(badge, r.Right - pad - badgeWidth + 8 * k, y + 3 * k);
            }
            var nameX = x;
            if (Enum.TryParse<PackIconLucideKind>(m.Machine.Icon, out var kind))
            {
                Icon(kind, x, y + 2 * k, 18 * k, _secondary);
                nameX += 28 * k;
            }
            Put(Text(m.Machine.Name, 18 * k, Palette.Brush("TextPrimary"), r.Right - pad - badgeWidth - 10 * k - nameX, weight: FontWeights.SemiBold), nameX, y);

            y += 38 * k;
            var half = w / 2;
            Metric(x, y, half, "Bugün elektrik", m[EnergyMetric.Today], "kWh", 24 * k, k);
            if (m.Machine.HasGasMeter) Metric(x + half, y, half, "Bugün gaz", m[GasMetric.Today], "m³", 24 * k, k);
            y += 62 * k;
            Metric(x, y, half, "Bu saat", m[EnergyMetric.CurrentHour], "kWh", 16 * k, k);
            Metric(x + half, y, half, "Anlık güç", m[EnergyMetric.ActivePower], "kW", 16 * k, k);

            // Alt satır yalnız yer varsa çizilir.
            var footer = r.Bottom - pad - 18 * k;
            if (footer < y + 44 * k) return;
            dc.DrawLine(new Pen(_line, 1), new Point(x, footer - 8 * k), new Point(r.Right - pad, footer - 8 * k));
            var cy = footer + 9 * k;
            var next = Link("Makine PLC", m.MachineLink, x, cy, k * 0.85);
            next = Link("Enerji PLC", m.EnergyLink, next, cy, k * 0.85);
            var last = m.LastReadUtc is { } t ? FactoryCalendar.Istanbul.ToLocal(t).ToString("HH:mm:ss", CultureInfo.CurrentCulture) : "Okuma yok";
            if (Text(last, 12 * k, _muted, Math.Max(4, r.Right - pad - next)) is { } lastText && next + lastText.Width <= r.Right - pad)
                Put(lastText, r.Right - pad, cy - lastText.Height / 2, At.Right);
        }

        /// <summary>Etiket ve değer. Geçersiz değer "–" yazılır; eski değer güncel gibi gösterilmez.</summary>
        private void Metric(double x, double y, double maxWidth, string label, Reading reading, string unit, double size, double k)
        {
            Put(Text(label, 12 * k, _secondary, maxWidth - 4), x, y);
            var valid = reading.IsValid;
            var value = Text(valid ? WidgetState.Format(reading.Value!.Value, 1) : "–", size, valid ? Palette.Brush("TextPrimary") : _muted, maxWidth - 4, numeric: true);
            if (value is null) return;
            var top = y + 17 * k;
            Put(value, x, top);
            if (valid && Text(reading.Unit ?? unit, Math.Max(9, size * 0.5), _secondary, maxWidth - value.Width - 10) is { } u)
                Put(u, x + value.Width + 4, top + value.Baseline - u.Baseline);
        }

        private void ColumnChart()
        {
            Frame();
            var top = Header(60);
            var chart = data.Home?.Charts.GetValueOrDefault(item.Text(WidgetKeys.Chart) ?? HomeScreen.Last24hChart);
            if (chart is not null) Put(Text(chart.Unit, 13, _muted, 56), _w - Pad, 11, At.Right);
            var plot = Box(56, top + 6, _w - 56 - Pad, _h - top - 6 - 28);
            if (plot.Width < 20 || plot.Height < 20) return;
            if (chart is null || chart.Values.Count == 0 || chart.Values.All(v => v is null))
            {
                Put(Text("Geçmiş veri birikiyor.", 13, _muted, plot.Width), plot.X + plot.Width / 2, plot.Y + plot.Height / 2 - 10, At.Center);
                return;
            }
            var high = chart.Values.Max(v => v ?? 0);
            high = high <= 0 ? 1 : high * 1.1;
            var decimals = high >= 10 ? 0 : 1;
            for (var i = 0; i <= 3; i++)
            {
                var gy = plot.Bottom - plot.Height * i / 3;
                dc.DrawLine(new Pen(_line, 1), new Point(plot.X, gy), new Point(plot.Right, gy));
                Put(Text(WidgetState.Format(high * i / 3, decimals), 13, _muted, 46), plot.X - 6, gy - 8, At.Right);
            }
            var n = chart.Values.Count;
            var slot = plot.Width / n;
            var bar = Math.Max(1, slot * 0.6);
            var brush = Palette.Brush("ChartElectricity");
            for (var i = 0; i < n; i++)
            {
                if (chart.Values[i] is not { } v || v <= 0) continue;
                var h = Math.Min(plot.Height, v / high * plot.Height);
                dc.DrawRoundedRectangle(brush, null, Box(plot.X + i * slot + (slot - bar) / 2, plot.Bottom - h, bar, h), 2, 2);
            }
            // Etiketler sığdığı kadar seyreltilir.
            var step = Math.Max(1, (int)Math.Ceiling(n * 64 / plot.Width));
            for (var i = 0; i < n && i < chart.Labels.Count; i += step)
                Put(Text(chart.Labels[i], 12, _muted, slot * step - 4), plot.X + i * slot + slot / 2, plot.Bottom + 6, At.Center);
        }
    }
}
