using System.Windows;
using System.Windows.Media;
using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.Designer;

/// <summary>Tasarlanmış ekranı sabit 1600x900 alana çizer. Monitöre uydurmak için Viewbox içinde kullanılır.</summary>
public class ScreenView : FrameworkElement
{
    public const double CanvasWidth = 1600, CanvasHeight = 900;

    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(nameof(Items), typeof(IReadOnlyList<ScreenItem>), typeof(ScreenView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(nameof(Data), typeof(ScreenData), typeof(ScreenView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<ScreenItem>? Items { get => (IReadOnlyList<ScreenItem>?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public ScreenData? Data { get => (ScreenData?)GetValue(DataProperty); set => SetValue(DataProperty, value); }

    protected override Size MeasureOverride(Size availableSize) => new(CanvasWidth, CanvasHeight);
    protected override Size ArrangeOverride(Size finalSize) => new(CanvasWidth, CanvasHeight);

    protected override void OnRender(DrawingContext dc) => DrawItems(dc, isDesign: false);

    protected void DrawItems(DrawingContext dc, bool isDesign)
    {
        var painter = new WidgetPainter(VisualTreeHelper.GetDpi(this).PixelsPerDip, Data ?? ScreenData.Empty, isDesign);
        foreach (var item in Items ?? []) painter.Draw(dc, item);
    }
}
