using FactoryMonitor.Application.Screens;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.UnitTests;

public class ScreenEditorTests
{
    private static ScreenEditor With(params (double X, double Y, double W, double H)[] boxes)
    {
        var e = new ScreenEditor();
        e.Load(boxes.Select(b => new ScreenItem { Type = WidgetCatalog.Value, X = b.X, Y = b.Y, Width = b.W, Height = b.H }));
        e.SelectAll();
        return e;
    }

    [Fact]
    public void Added_widget_snaps_and_stays_inside()
    {
        var e = new ScreenEditor();
        var a = e.Add(WidgetCatalog.Value, 503, 304);
        Assert.Equal((380, 250), (a.X, a.Y));
        var b = e.Add(WidgetCatalog.Value, 1599, 899);
        Assert.Equal((1600, 900), (b.Right, b.Bottom));
        Assert.Equal([b.Id], e.Selection);
        Assert.True(e.IsDirty);
    }

    [Fact]
    public void A_drag_is_one_undo_step()
    {
        var e = With((100, 100, 50, 50));
        e.BeginGesture();
        for (var i = 1; i <= 20; i++) e.MoveBy(i * 3, 0);
        Assert.Equal(160, e.Items[0].X);
        e.Undo();
        Assert.Equal(100, e.Items[0].X);
        Assert.False(e.CanUndo);
        e.Redo();
        Assert.Equal(160, e.Items[0].X);
        e.BeginGesture();
        e.MoveBy(10, 0);
        e.Undo();
        Assert.Equal(160, e.Items[0].X);
    }

    [Fact]
    public void Group_moves_together_and_stops_at_the_edge()
    {
        var e = With((20, 20, 50, 50), (100, 60, 50, 50), (500, 500, 50, 50));
        e.Select([e.Items[0].Id, e.Items[1].Id]);
        e.Group();
        e.Select([e.Items[0].Id]);
        Assert.Equal(2, e.Selection.Count);
        e.BeginGesture();
        e.MoveBy(-300, 10);
        Assert.Equal([(0d, 30d), (80d, 70d), (500d, 500d)], e.Items.Select(i => (i.X, i.Y)));
        e.Ungroup();
        e.Select([e.Items[0].Id]);
        Assert.Single(e.Selection);
    }

    [Fact]
    public void Resize_keeps_the_opposite_edge_and_a_minimum_size()
    {
        var e = With((100, 100, 200, 100));
        var id = e.Items[0].Id;
        e.BeginGesture();
        e.ResizeBy(id, new(-1, 0), 500, 0);
        Assert.Equal((290, 10, 100), (e.Items[0].X, e.Items[0].Width, e.Items[0].Height));
        e.ResizeBy(id, new(1, 1), 54, 3000);
        Assert.Equal((100, 100, 250, 800), (e.Items[0].X, e.Items[0].Y, e.Items[0].Width, e.Items[0].Height));
    }

    [Fact]
    public void Locked_widgets_do_not_move_or_disappear()
    {
        var e = With((100, 100, 50, 50));
        e.ToggleLock();
        e.BeginGesture();
        e.MoveBy(50, 50);
        e.Nudge(1, 0);
        e.Delete();
        Assert.Equal((100, 100), (Assert.Single(e.Items).X, e.Items[0].Y));
        e.ToggleLock();
        e.Delete();
        Assert.Empty(e.Items);
    }

    [Fact]
    public void Align_and_distribute()
    {
        var e = With((10, 10, 100, 20), (200, 40, 100, 20), (590, 70, 100, 20));
        e.Distribute(horizontal: true);
        Assert.Equal([10, 300, 590], e.Items.Select(i => i.X));
        e.Align(Alignment.Bottom);
        Assert.All(e.Items, i => Assert.Equal(90, i.Bottom));
        e.Select([e.Items[0].Id]);
        e.Align(Alignment.CenterX);
        Assert.Equal(750, e.Items[0].X);
    }

    [Fact]
    public void Layers_change_order()
    {
        var e = With((0, 0, 10, 10), (0, 0, 20, 20), (0, 0, 30, 30));
        e.Select([e.Items[0].Id]);
        e.MoveLayer(LayerMove.Forward);
        Assert.Equal([20, 10, 30], e.Items.Select(i => i.Width));
        e.MoveLayer(LayerMove.ToFront);
        Assert.Equal([20, 30, 10], e.Items.Select(i => i.Width));
        e.MoveLayer(LayerMove.ToBack);
        Assert.Equal([10, 20, 30], e.Items.Select(i => i.Width));
    }

    [Fact]
    public void Copies_get_their_own_identity_and_group()
    {
        var e = With((0, 0, 50, 50), (60, 0, 50, 50));
        e.Group();
        e.Copy();
        e.Paste();
        Assert.Equal(4, e.Items.Count);
        Assert.Equal(4, e.Items.Select(i => i.Id).Distinct().Count());
        Assert.Equal(2, e.Items.Select(i => i.GroupId).Distinct().Count());
        Assert.Equal((20, 20), (e.Items[2].X, e.Items[2].Y));
    }

    [Fact]
    public void Typing_a_title_is_one_step_and_empty_returns_to_default()
    {
        var e = new ScreenEditor();
        e.Add(WidgetCatalog.Motor, 500, 500);
        foreach (var s in (string[])["A", "An", "Ana"]) e.SetProperty(WidgetKeys.Title, s);
        Assert.Equal("Ana", e.Items[0].Text(WidgetKeys.Title));
        e.SetProperty(WidgetKeys.Max, "5"); // motorda sınır yok
        Assert.Single(e.Items[0].Properties);
        e.Undo();
        Assert.Equal("Motor", e.Items[0].Text(WidgetKeys.Title));
    }

    [Fact]
    public void Saved_state_is_remembered_through_undo()
    {
        var e = With((0, 0, 50, 50));
        Assert.False(e.IsDirty);
        e.Nudge(10, 0);
        e.MarkSaved();
        Assert.False(e.IsDirty);
        e.Undo();
        Assert.True(e.IsDirty);
        e.Redo();
        Assert.False(e.IsDirty);
    }
}

public class WidgetStateTests
{
    private static Reading R(double? v, DataQuality q = DataQuality.Good) => new(v, q, DateTime.UtcNow, false, "bar", 1);
    private static ScreenItem Item(string type, params (string, string)[] p) => p.Aggregate(new ScreenItem { Type = type, TagId = 1 }, (i, x) => i.With(x.Item1, x.Item2));
    private static WidgetState State(ScreenItem i, Reading r, Reading? condition = null) =>
        WidgetState.Evaluate(i, condition is null ? new Dictionary<int, Reading> { [1] = r } : new Dictionary<int, Reading> { [1] = r, [2] = condition });

    [Fact]
    public void Alarm_limits_choose_the_color()
    {
        var i = Item(WidgetCatalog.Pressure, (WidgetKeys.AlarmHigh, "8"), (WidgetKeys.AlarmLow, "2"));
        Assert.Equal((false, "PrimaryLight", 0.5), (State(i, R(5)).IsAlarm, State(i, R(5)).Color, State(i, R(5)).Fraction!.Value));
        Assert.Equal((true, "Danger"), (State(i, R(8.1)).IsAlarm, State(i, R(8.1)).Color));
        Assert.True(State(i, R(1)).IsAlarm);
    }

    [Fact]
    public void Old_value_is_never_on_or_in_alarm()
    {
        var motor = State(Item(WidgetCatalog.Motor), R(1, DataQuality.Disconnected));
        Assert.Equal((false, false, "Idle"), (motor.IsOn, motor.IsValid, motor.Color));
        var gauge = Item(WidgetCatalog.Gauge, (WidgetKeys.AlarmHigh, "8"));
        var old = State(gauge, R(50, DataQuality.Stale));
        Assert.Equal((true, false), (old.IsDimmed, old.IsAlarm));
        var hidden = State(gauge.With(WidgetKeys.Stale, "hide"), R(50, DataQuality.Stale));
        Assert.Equal(("–", false), (hidden.Text, hidden.Fraction.HasValue));
        Assert.Equal("–", State(gauge, Reading.None).Text);
    }

    [Theory]
    [InlineData("on", 1, true)]
    [InlineData("on", 0, false)]
    [InlineData("off", 0, true)]
    [InlineData("gt", 11, true)]
    [InlineData("gt", 10, false)]
    [InlineData("lt", 9, true)]
    public void Visibility_condition(string when, double value, bool visible)
    {
        var i = Item(WidgetCatalog.Value, (WidgetKeys.VisibleTag, "2"), (WidgetKeys.VisibleWhen, when), (WidgetKeys.VisibleValue, "10"));
        Assert.Equal(visible, State(i, R(1), R(value)).IsVisible);
        Assert.True(State(i, R(1), R(value, DataQuality.Stale)).IsVisible);
    }

    [Fact]
    public void Catalog_is_consistent()
    {
        Assert.Equal(24, WidgetCatalog.Definitions.Count);
        Assert.All(WidgetCatalog.Definitions, d =>
        {
            foreach (var p in d.Properties.Where(p => p.Choices.Count > 0)) Assert.Contains(p.Choices, c => c.Value == d.Defaults[p.Key]);
        });
        Assert.Null(WidgetCatalog.Find("gelecek-surum"));
    }

    [Fact]
    public void Trend_keeps_only_valid_new_points()
    {
        var h = new TrendHistory();
        var t = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
        Reading At(int sec, DataQuality q = DataQuality.Good) => new(sec, q, t.AddSeconds(sec), false, null, 0);
        h.Record(1, At(0));
        h.Record(1, At(0));
        h.Record(1, At(5, DataQuality.Stale));
        h.Record(1, At(10));
        Assert.Equal([0d, 10d], h.Get(1, t).Select(p => p.Value));
        Assert.Single(h.Get(1, t.AddSeconds(1)));
    }

    [Fact]
    public void Seed_adds_older_points_in_order_without_duplicates()
    {
        var h = new TrendHistory();
        var t = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
        h.Record(1, new(5d, DataQuality.Good, t.AddMinutes(5), false, null, 0));
        h.Seed(1, [new(t.AddMinutes(3), 3d), new(t, 0d), new(t.AddMinutes(2), 2d), new(t.AddMinutes(5), 99d), new(t.AddMinutes(1), 1d), new(t, 0d)]);
        Assert.Equal([0d, 1d, 2d, 3d, 5d], h.Get(1, t).Select(p => p.Value));
        h.Seed(1, [new(t, 0d), new(t.AddMinutes(1), 1d)]);
        Assert.Equal([0d, 1d, 2d, 3d, 5d], h.Get(1, t).Select(p => p.Value));
    }
}
