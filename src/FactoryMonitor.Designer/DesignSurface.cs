using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using FactoryMonitor.Application.Screens;
using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.Designer;

/// <summary>Fare ve klavyeyle düzenlenen ekran. Bütün değişiklikler ScreenEditor üzerinden yapılır.</summary>
public sealed class DesignSurface : ScreenView
{
    public const string DragFormat = "GaleryCristalFabrikaIzleme.Widget";

    private static readonly ResizeHandle[] Handles = [new(-1, -1), new(0, -1), new(1, -1), new(1, 0), new(1, 1), new(0, 1), new(-1, 1), new(-1, 0)];

    private enum Mode { None, Move, Resize, Marquee }

    private Mode _mode;
    private Point _start, _current;
    private (Guid Id, ResizeHandle Handle) _resizing;
    private bool _addToSelection;

    public DesignSurface()
    {
        (Focusable, AllowDrop, ClipToBounds, FocusVisualStyle) = (true, true, true, null);
    }

    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(nameof(Editor), typeof(ScreenEditor), typeof(DesignSurface),
        new PropertyMetadata(null, (d, e) => ((DesignSurface)d).Attach((ScreenEditor?)e.OldValue, (ScreenEditor?)e.NewValue)));

    public ScreenEditor? Editor { get => (ScreenEditor?)GetValue(EditorProperty); set => SetValue(EditorProperty, value); }

    private void Attach(ScreenEditor? old, ScreenEditor? editor)
    {
        if (old is not null) old.Changed -= Refresh;
        if (editor is not null) editor.Changed += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        Items = Editor?.Items;
        InvalidateVisual();
    }

    /// <summary>Ekran küçültülmüş gösterilse de tutamaçlar aynı boyda kalsın.</summary>
    private double Unit
    {
        get
        {
            if (PresentationSource.FromVisual(this)?.RootVisual is not { } root) return 1;
            var shown = TransformToAncestor(root).TransformBounds(new Rect(0, 0, 100, 100)).Width;
            return shown > 0 ? 100 / shown : 1;
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Palette.Brush("Background"), null, new Rect(0, 0, CanvasWidth, CanvasHeight));
        if (Editor is not { } editor) return;
        if (editor.SnapToGrid)
        {
            var pen = new Pen(Palette.Brush("Surface"), 1);
            for (var x = 50.0; x < CanvasWidth; x += 50) dc.DrawLine(pen, new Point(x, 0), new Point(x, CanvasHeight));
            for (var y = 50.0; y < CanvasHeight; y += 50) dc.DrawLine(pen, new Point(0, y), new Point(CanvasWidth, y));
        }
        DrawItems(dc, isDesign: true);

        var unit = Unit;
        var accent = Palette.Brush("PrimaryLight");
        var selected = editor.Selected;
        foreach (var i in selected)
            dc.DrawRectangle(null, new Pen(i.IsLocked ? Palette.Brush("Warning") : accent, 1.5 * unit), new Rect(i.X, i.Y, i.Width, i.Height));
        if (selected is [{ IsLocked: false } one])
            foreach (var h in Handles)
                dc.DrawRectangle(Brushes.White, new Pen(accent, unit), HandleBox(one, h, unit));
        if (_mode == Mode.Marquee)
            dc.DrawRectangle(Palette.Brush("PrimarySubtle"), new Pen(accent, unit), new Rect(_start, _current));
    }

    private static Rect HandleBox(ScreenItem i, ResizeHandle h, double unit)
    {
        var size = 9 * unit;
        return new Rect(i.X + i.Width * (h.X + 1) / 2 - size / 2, i.Y + i.Height * (h.Y + 1) / 2 - size / 2, size, size);
    }

    private ResizeHandle? HandleAt(Point p)
    {
        if (Editor?.Selected is not [{ IsLocked: false } one]) return null;
        var unit = Unit;
        foreach (var h in Handles)
        {
            var box = HandleBox(one, h, unit);
            box.Inflate(2 * unit, 2 * unit);
            if (box.Contains(p)) return h;
        }
        return null;
    }

    private ScreenItem? ItemAt(Point p) => Editor?.Items.LastOrDefault(i => p.X >= i.X && p.X <= i.Right && p.Y >= i.Y && p.Y <= i.Bottom);

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Editor is not { } editor) return;
        Focus();
        CaptureMouse();
        _start = _current = e.GetPosition(this);
        _addToSelection = Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        e.Handled = true;
        if (HandleAt(_start) is { } handle)
        {
            (_mode, _resizing) = (Mode.Resize, (editor.Selected[0].Id, handle));
            editor.BeginGesture();
        }
        else if (ItemAt(_start) is { } item)
        {
            if (_addToSelection || !editor.Selection.Contains(item.Id)) editor.Select([item.Id], _addToSelection);
            _mode = Mode.Move;
            editor.BeginGesture();
        }
        else
        {
            if (!_addToSelection) editor.Select([]);
            _mode = Mode.Marquee;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = e.GetPosition(this);
        if (_mode == Mode.None)
        {
            Cursor = HandleAt(p) is { } h
                ? h switch { { X: 0 } => Cursors.SizeNS, { Y: 0 } => Cursors.SizeWE, _ => h.X == h.Y ? Cursors.SizeNWSE : Cursors.SizeNESW }
                : ItemAt(p) is { IsLocked: false } ? Cursors.SizeAll : null;
            return;
        }
        // Tıklarken oluşan küçük titreme göstergeyi kaydırmasın.
        if ((p - _start).Length < 3 * Unit && _current == _start) return;
        _current = p;
        var d = p - _start;
        switch (_mode)
        {
            case Mode.Move: Editor?.MoveBy(d.X, d.Y); break;
            case Mode.Resize: Editor?.ResizeBy(_resizing.Id, _resizing.Handle, d.X, d.Y); break;
            case Mode.Marquee: InvalidateVisual(); break;
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_mode == Mode.Marquee && _current != _start)
        {
            var r = new Rect(_start, _current);
            Editor?.SelectInside(r.X, r.Y, r.Width, r.Height, _addToSelection);
        }
        _mode = Mode.None;
        InvalidateVisual();
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DragFormat) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    protected override void OnDrop(DragEventArgs e)
    {
        if (Editor is null || e.Data.GetData(DragFormat) is not string type || WidgetCatalog.Find(type) is null) return;
        var p = e.GetPosition(this);
        Editor.Add(type, p.X, p.Y);
        Focus();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Editor is not { } editor) return;
        var step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 1 : ScreenEditor.Grid;
        switch (e.Key)
        {
            case Key.Left: editor.Nudge(-step, 0); break;
            case Key.Right: editor.Nudge(step, 0); break;
            case Key.Up: editor.Nudge(0, -step); break;
            case Key.Down: editor.Nudge(0, step); break;
            case Key.Delete: editor.Delete(); break;
            case Key.Escape: editor.Select([]); break;
            default: return;
        }
        e.Handled = true;
    }
}
