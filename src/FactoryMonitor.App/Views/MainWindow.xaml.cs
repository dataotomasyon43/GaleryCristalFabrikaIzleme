using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using FactoryMonitor.App.Services;
using FactoryMonitor.App.ViewModels;

namespace FactoryMonitor.App.Views;

public partial class MainWindow : Window
{
    private readonly CancellationTokenSource _closing = new();

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        // Pencere küçük ekrana sığmıyorsa taşmak yerine tam ekran açılır.
        var area = SystemParameters.WorkArea;
        if (Width > area.Width || Height > area.Height) WindowState = WindowState.Maximized;
        SourceInitialized += (_, _) => WindowTheme.ApplyDarkTitleBar(this, (Color)FindResource("SurfaceColor"));
        Loaded += (_, _) => _ = viewModel.RunAsync(_closing.Token);
        Closed += (_, _) => _closing.Cancel();

        viewModel.Update.CloseRequested += Close;
        viewModel.Tick();
        var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clock.Tick += (_, _) => viewModel.Tick();
        clock.Start();
    }
}
