using System.Collections.Immutable;
using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.Application.Screens;

public enum Alignment { Left, CenterX, Right, Top, CenterY, Bottom }

public enum LayerMove { ToBack, Backward, Forward, ToFront }

/// <summary>Tutamacın hareket ettirdiği kenarlar: -1 sol/üst, 1 sağ/alt, 0 sabit.</summary>
public readonly record struct ResizeHandle(int X, int Y);

/// <summary>
/// Tasarımcının arayüzden bağımsız mantığı. Her değişiklik yeni bir değişmez liste üretir; geri alma eski listeye dönmekten ibarettir.
/// </summary>
public sealed class ScreenEditor(double width = 1600, double height = 900)
{
    public const double Grid = 10, MinSize = 10;
    private const int MaxHistory = 200;

    private static ImmutableList<ScreenItem> _clipboard = [];

    private sealed record Step(ImmutableList<ScreenItem> Items, ImmutableHashSet<Guid> Selection);

    private readonly LinkedList<Step> _undo = [];
    private readonly Stack<Step> _redo = new();
    private string? _mergeKey;
    private ImmutableList<ScreenItem> _saved = [];
    private ImmutableList<ScreenItem> _gestureStart = [];
    private int _gesture;

    public double Width { get; } = width;
    public double Height { get; } = height;
    public ImmutableList<ScreenItem> Items { get; private set; } = [];
    public ImmutableHashSet<Guid> Selection { get; private set; } = [];
    public bool SnapToGrid { get; set; } = true;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public bool CanPaste => !_clipboard.IsEmpty;
    public bool IsDirty => !ReferenceEquals(Items, _saved);
    public IReadOnlyList<ScreenItem> Selected => [.. Items.Where(i => Selection.Contains(i.Id))];
    private bool IsFree(ScreenItem i) => Selection.Contains(i.Id) && !i.IsLocked;

    public event Action? Changed;

    public void Load(IEnumerable<ScreenItem> items)
    {
        Items = _saved = [.. items];
        (Selection, _mergeKey) = ([], null);
        _undo.Clear();
        _redo.Clear();
        Changed?.Invoke();
    }

    public void MarkSaved()
    {
        _saved = Items;
        _mergeKey = null;
        Changed?.Invoke();
    }

    /// <summary>Bütün ekranı değiştirir (şablon, kopya, eski sürüm); geri alınabilir.</summary>
    public void Replace(IEnumerable<ScreenItem> items) => Apply([.. items], []);

    public void Undo() => Travel(_undo.Count > 0 ? _undo.Last!.Value : null, () => { _undo.RemoveLast(); _redo.Push(new(Items, Selection)); });

    public void Redo() => Travel(_redo.Count > 0 ? _redo.Peek() : null, () => { _redo.Pop(); _undo.AddLast(new Step(Items, Selection)); });

    private void Travel(Step? target, Action record)
    {
        if (target is null) return;
        record();
        (Items, Selection, _mergeKey) = (target.Items, target.Selection, null);
        Changed?.Invoke();
    }

    /// <param name="mergeKey">Aynı anahtarla art arda gelen değişiklikler (sürükleme, yazı yazma) tek geri alma adımıdır.</param>
    private void Apply(ImmutableList<ScreenItem> items, ImmutableHashSet<Guid>? selection = null, string? mergeKey = null)
    {
        if (items.SequenceEqual(Items)) return;
        if (mergeKey is null || mergeKey != _mergeKey)
        {
            _undo.AddLast(new Step(Items, Selection));
            if (_undo.Count > MaxHistory) _undo.RemoveFirst();
        }
        _redo.Clear();
        _mergeKey = mergeKey;
        (Items, Selection) = (items, selection ?? Selection);
        Changed?.Invoke();
    }

    private void Edit(Func<ScreenItem, bool> which, Func<ScreenItem, ScreenItem> change, string? mergeKey = null) =>
        Apply([.. Items.Select(i => which(i) ? change(i) : i)], null, mergeKey);

    // Seçim

    /// <summary>Gruptaki bir gösterge seçilince grubun tamamı seçilir.</summary>
    public void Select(IEnumerable<Guid> ids, bool toggle = false)
    {
        var wanted = Items.Where(i => ids.Contains(i.Id)).ToList();
        var groups = wanted.Select(i => i.GroupId).OfType<Guid>().ToHashSet();
        var set = Items.Where(i => wanted.Contains(i) || i.GroupId is { } g && groups.Contains(g)).Select(i => i.Id).ToImmutableHashSet();
        var next = !toggle ? set : set.IsSubsetOf(Selection) ? Selection.Except(set) : Selection.Union(set);
        if (next.SetEquals(Selection)) return;
        (Selection, _mergeKey) = (next, null);
        Changed?.Invoke();
    }

    public void SelectAll() => Select(Items.Select(i => i.Id));

    public void SelectInside(double x, double y, double width, double height, bool add) =>
        Select(Items.Where(i => i.X < x + width && i.Right > x && i.Y < y + height && i.Bottom > y).Select(i => i.Id).Concat(add ? Selection : []));

    // Ekleme, kopyalama, silme

    /// <param name="centerX">Göstergenin ortasının geleceği nokta.</param>
    public ScreenItem Add(string type, double centerX, double centerY)
    {
        var d = WidgetCatalog.Find(type) ?? throw new ArgumentException($"Bilinmeyen gösterge: {type}", nameof(type));
        var item = new ScreenItem
        {
            Type = type, Width = d.Width, Height = d.Height,
            X = Math.Clamp(Snap(centerX - d.Width / 2), 0, Width - d.Width), Y = Math.Clamp(Snap(centerY - d.Height / 2), 0, Height - d.Height),
        };
        Apply(Items.Add(item), [item.Id]);
        return item;
    }

    public void Copy() => _clipboard = [.. Selected];

    public void Paste() => Insert(_clipboard);

    public void Duplicate() => Insert(Selected);

    private void Insert(IReadOnlyList<ScreenItem> source)
    {
        if (source.Count == 0) return;
        var groups = source.Select(i => i.GroupId).OfType<Guid>().Distinct().ToDictionary(g => g, _ => Guid.NewGuid());
        var (dx, dy) = Clamp(source, 2 * Grid, 2 * Grid);
        ImmutableList<ScreenItem> copies = [.. source.Select(i => i with
        {
            Id = Guid.NewGuid(), X = i.X + dx, Y = i.Y + dy, IsLocked = false, GroupId = i.GroupId is { } g ? groups[g] : null,
        })];
        Apply(Items.AddRange(copies), [.. copies.Select(i => i.Id)]);
        _clipboard = ReferenceEquals(source, _clipboard) ? copies : _clipboard;
    }

    public void Delete() => Apply(Items.RemoveAll(IsFree), [.. Selected.Where(i => i.IsLocked).Select(i => i.Id)]);

    // Taşıma ve boyutlandırma

    /// <summary>Fareyle sürüklemenin başı; bırakılana kadarki bütün hareket tek adım sayılır.</summary>
    public void BeginGesture()
    {
        _gestureStart = Items;
        _gesture++;
    }

    /// <summary>Sürükleme başından beri toplam hareket.</summary>
    public void MoveBy(double dx, double dy)
    {
        var moving = _gestureStart.Where(IsFree).ToList();
        if (moving.Count == 0) return;
        var (left, top) = (moving.Min(i => i.X), moving.Min(i => i.Y));
        (dx, dy) = Clamp(moving, Snap(left + dx) - left, Snap(top + dy) - top);
        Apply([.. _gestureStart.Select(i => IsFree(i) ? i with { X = i.X + dx, Y = i.Y + dy } : i)], null, $"gesture{_gesture}");
    }

    public void Nudge(double dx, double dy)
    {
        var moving = Selected.Where(i => !i.IsLocked).ToList();
        if (moving.Count == 0) return;
        (dx, dy) = Clamp(moving, dx, dy);
        Edit(IsFree, i => i with { X = i.X + dx, Y = i.Y + dy }, "nudge");
    }

    public void ResizeBy(Guid id, ResizeHandle handle, double dx, double dy)
    {
        if (_gestureStart.Find(i => i.Id == id) is not { IsLocked: false } s) return;
        var (left, right) = Edge(s.X, s.Right, handle.X, dx, Width);
        var (top, bottom) = Edge(s.Y, s.Bottom, handle.Y, dy, Height);
        Edit(i => i.Id == id, i => i with { X = left, Y = top, Width = right - left, Height = bottom - top }, $"gesture{_gesture}");
    }

    private (double Start, double End) Edge(double start, double end, int side, double delta, double limit) => side switch
    {
        < 0 => (Math.Clamp(Snap(start + delta), 0, end - MinSize), end),
        > 0 => (start, Math.Clamp(Snap(end + delta), start + MinSize, limit)),
        _ => (start, end),
    };

    /// <summary>Özellik panelinden sayı girişi.</summary>
    public void SetBounds(double? x = null, double? y = null, double? w = null, double? h = null) => Edit(IsFree, i =>
    {
        var (width, height) = (Math.Clamp(w ?? i.Width, MinSize, Width), Math.Clamp(h ?? i.Height, MinSize, Height));
        return i with { Width = width, Height = height, X = Math.Clamp(x ?? i.X, 0, Width - width), Y = Math.Clamp(y ?? i.Y, 0, Height - height) };
    }, "bounds");

    private double Snap(double v) => SnapToGrid ? Math.Round(v / Grid) * Grid : Math.Round(v);

    private (double, double) Clamp(IReadOnlyCollection<ScreenItem> items, double dx, double dy) =>
        (Math.Clamp(dx, -items.Min(i => i.X), Math.Max(-items.Min(i => i.X), Width - items.Max(i => i.Right))),
         Math.Clamp(dy, -items.Min(i => i.Y), Math.Max(-items.Min(i => i.Y), Height - items.Max(i => i.Bottom))));

    // Düzenleme

    /// <summary>Tek gösterge ekrana, birden fazlası birbirine göre hizalanır.</summary>
    public void Align(Alignment side)
    {
        var all = Selected;
        if (all.Count == 0) return;
        var (l, t, r, b) = all.Count == 1 ? (0, 0, Width, Height) : (all.Min(i => i.X), all.Min(i => i.Y), all.Max(i => i.Right), all.Max(i => i.Bottom));
        Edit(IsFree, i => side switch
        {
            Alignment.Left => i with { X = l }, Alignment.Right => i with { X = r - i.Width }, Alignment.CenterX => i with { X = Math.Round((l + r - i.Width) / 2) },
            Alignment.Top => i with { Y = t }, Alignment.Bottom => i with { Y = b - i.Height }, _ => i with { Y = Math.Round((t + b - i.Height) / 2) },
        });
    }

    /// <summary>Aralıkları eşitler; ilk ve son gösterge yerinde kalır.</summary>
    public void Distribute(bool horizontal)
    {
        var list = Selected.Where(i => !i.IsLocked).OrderBy(i => horizontal ? i.X : i.Y).ToList();
        if (list.Count < 3) return;
        double Size(ScreenItem i) => horizontal ? i.Width : i.Height;
        double Start(ScreenItem i) => horizontal ? i.X : i.Y;
        var gap = (Start(list[^1]) + Size(list[^1]) - Start(list[0]) - list.Sum(Size)) / (list.Count - 1);
        var at = Start(list[0]);
        var place = new Dictionary<Guid, double>();
        foreach (var i in list)
        {
            place[i.Id] = Math.Round(at);
            at += Size(i) + gap;
        }
        Edit(i => place.ContainsKey(i.Id), i => horizontal ? i with { X = place[i.Id] } : i with { Y = place[i.Id] });
    }

    public void Group()
    {
        if (Selection.Count < 2) return;
        var id = Guid.NewGuid();
        Edit(i => Selection.Contains(i.Id), i => i with { GroupId = id });
    }

    public void Ungroup() => Edit(i => Selection.Contains(i.Id), i => i with { GroupId = null });

    public void ToggleLock()
    {
        var locked = Selected.Any(i => !i.IsLocked);
        Edit(i => Selection.Contains(i.Id), i => i with { IsLocked = locked });
    }

    public void MoveLayer(LayerMove move)
    {
        bool Chosen(ScreenItem i) => Selection.Contains(i.Id);
        if (move == LayerMove.ToFront) { Apply([.. Items.Where(i => !Chosen(i)), .. Items.Where(Chosen)]); return; }
        if (move == LayerMove.ToBack) { Apply([.. Items.Where(Chosen), .. Items.Where(i => !Chosen(i))]); return; }
        var list = Items.ToArray();
        if (move == LayerMove.Forward)
        {
            for (var i = list.Length - 2; i >= 0; i--) if (Chosen(list[i]) && !Chosen(list[i + 1])) (list[i], list[i + 1]) = (list[i + 1], list[i]);
        }
        else for (var i = 1; i < list.Length; i++) if (Chosen(list[i]) && !Chosen(list[i - 1])) (list[i], list[i - 1]) = (list[i - 1], list[i]);
        Apply([.. list]);
    }

    /// <summary>Seçili göstergelerden bu özelliği destekleyenlere uygulanır.</summary>
    public void SetProperty(string key, string? value) => Edit(
        i => Selection.Contains(i.Id) && WidgetCatalog.Find(i.Type)?.Properties.Any(p => p.Key == key) == true, i => i.With(key, value), "property:" + key);

    public void SetTag(int? tagId) => Edit(i => Selection.Contains(i.Id) && WidgetCatalog.Find(i.Type)?.UsesTag == true, i => i with { TagId = tagId });
}
