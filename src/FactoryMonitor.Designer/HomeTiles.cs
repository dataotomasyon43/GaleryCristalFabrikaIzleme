using System.Windows;
using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.Designer;

/// <summary>Ana sayfadaki makine kutularının yerleşimi. Çizim ve tıklama aynı hesabı kullanır.</summary>
public static class HomeTiles
{
    public const double Gap = 14;
    private const double MinWidth = 290;
    private const int MaxColumns = 4;

    /// <summary>Kutuları verilen alana satır satır yerleştirir; koordinatlar alanın sol üstüne göredir.</summary>
    public static IReadOnlyList<Rect> Layout(double width, double height, int count)
    {
        if (count <= 0 || width <= 0 || height <= 0) return [];
        var columns = Math.Clamp((int)((width + Gap) / (MinWidth + Gap)), 1, Math.Min(MaxColumns, count));
        var rows = (count + columns - 1) / columns;
        var w = Math.Max(0, (width - Gap * (columns - 1)) / columns);
        var h = Math.Max(0, (height - Gap * (rows - 1)) / rows);
        return [.. Enumerable.Range(0, count).Select(i => new Rect(i % columns * (w + Gap), i / columns * (h + Gap), w, h))];
    }

    /// <summary>Noktadaki makine kutusunun makine numarası. Üstteki başka gösterge tıklamayı kapatır.</summary>
    public static int? MachineAt(IReadOnlyList<ScreenItem>? items, HomeData? home, Point p)
    {
        if (items is null || home is null) return null;
        for (var i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i];
            if (p.X < item.X || p.X > item.Right || p.Y < item.Y || p.Y > item.Bottom) continue;
            switch (item.Type)
            {
                case WidgetCatalog.HomeMachine:
                    return item.Integer(WidgetKeys.Machine) is { } id && home.Machines.Any(m => m.Machine.Id == id) ? id : null;
                case WidgetCatalog.HomeMachines:
                    var boxes = Layout(item.Width, item.Height, home.Machines.Count);
                    for (var b = 0; b < boxes.Count; b++)
                        if (boxes[b].Contains(new Point(p.X - item.X, p.Y - item.Y))) return home.Machines[b].Machine.Id;
                    return null;
                default:
                    return null;
            }
        }
        return null;
    }
}
