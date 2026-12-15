using System.Windows;
using System.Windows.Controls;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.App.Controls;

public static class QualityDescriptions
{
    public static string Of(DataQuality q) => q switch
    {
        DataQuality.Good => "Güncel",
        DataQuality.Stale => "Eski değer, yeni okuma gelmiyor",
        DataQuality.Bad => "Geçersiz değer okundu",
        DataQuality.Disconnected => "Bağlantı yok",
        DataQuality.NotConfigured => "Tanımlı değil",
        _ => "Henüz okuma yapılmadı",
    };
}

public sealed class StatusIndicator : Control
{
    static StatusIndicator() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(StatusIndicator), new FrameworkPropertyMetadata(typeof(StatusIndicator)));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(StatusIndicator));
    public static readonly DependencyProperty StatusProperty =
        DependencyProperty.Register(nameof(Status), typeof(DataQuality), typeof(StatusIndicator),
            new PropertyMetadata(DataQuality.NoData, (d, e) => ((StatusIndicator)d).StatusText = QualityDescriptions.Of((DataQuality)e.NewValue)));
    public static readonly DependencyProperty StatusTextProperty =
        DependencyProperty.Register(nameof(StatusText), typeof(string), typeof(StatusIndicator),
            new PropertyMetadata(QualityDescriptions.Of(DataQuality.NoData)));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public DataQuality Status { get => (DataQuality)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }
    public string StatusText { get => (string)GetValue(StatusTextProperty); private set => SetValue(StatusTextProperty, value); }
}

public sealed class RunStateBadge : Control
{
    static RunStateBadge() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(RunStateBadge), new FrameworkPropertyMetadata(typeof(RunStateBadge)));

    public static readonly DependencyProperty StateProperty =
        DependencyProperty.Register(nameof(State), typeof(MachineRunState), typeof(RunStateBadge));

    public MachineRunState State { get => (MachineRunState)GetValue(StateProperty); set => SetValue(StateProperty, value); }
}

/// <summary>Kartları genişliğe göre eşit sütunlara böler; dar ve geniş monitörlerde aynı düzeni korur.</summary>
public sealed class AdaptiveGrid : Panel
{
    public double MinColumnWidth { get; set; } = 300;
    public int MaxColumns { get; set; } = 12;
    public double Gap { get; set; } = 12;

    private int Columns(double width) =>
        Math.Clamp((int)((width + Gap) / (MinColumnWidth + Gap)), 1, MaxColumns);

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? MinColumnWidth : available.Width;
        var cols = Columns(width);
        var cell = (width - Gap * (cols - 1)) / cols;
        foreach (UIElement c in InternalChildren) c.Measure(new Size(cell, double.PositiveInfinity));
        return new Size(width, Rows(cols).Sum() + Gap * Math.Max(0, Rows(cols).Count() - 1));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var cols = Columns(final.Width);
        var cell = (final.Width - Gap * (cols - 1)) / cols;
        var y = 0.0;
        var i = 0;
        foreach (var height in Rows(cols))
        {
            for (var c = 0; c < cols && i < InternalChildren.Count; c++, i++)
                InternalChildren[i].Arrange(new Rect(c * (cell + Gap), y, cell, height));
            y += height + Gap;
        }
        return final;
    }

    private IEnumerable<double> Rows(int cols) =>
        InternalChildren.Cast<UIElement>().Chunk(cols).Select(r => r.Max(e => e.DesiredSize.Height));
}
