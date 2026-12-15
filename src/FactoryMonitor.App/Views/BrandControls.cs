using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FactoryMonitor.App.Views;

/// <summary>Yan menünün üstü: müşteri logosu ve program adı. Ayarlardaki önizleme de bunu kullanır.</summary>
public partial class BrandHeader : UserControl
{
    public static readonly DependencyProperty ProgramNameProperty = DependencyProperty.Register(nameof(ProgramName), typeof(string), typeof(BrandHeader));
    public static readonly DependencyProperty LogoProperty = DependencyProperty.Register(nameof(Logo), typeof(ImageSource), typeof(BrandHeader));

    public BrandHeader() => InitializeComponent();

    public string? ProgramName { get => (string?)GetValue(ProgramNameProperty); set => SetValue(ProgramNameProperty, value); }
    public ImageSource? Logo { get => (ImageSource?)GetValue(LogoProperty); set => SetValue(LogoProperty, value); }
}

/// <summary>Yan menünün altı: yazılımı yapan firma.</summary>
public partial class BrandFooter : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(BrandFooter));
    public static readonly DependencyProperty LogoProperty = DependencyProperty.Register(nameof(Logo), typeof(ImageSource), typeof(BrandFooter));

    public BrandFooter() => InitializeComponent();

    public string? Text { get => (string?)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public ImageSource? Logo { get => (ImageSource?)GetValue(LogoProperty); set => SetValue(LogoProperty, value); }
}
