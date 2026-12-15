using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FactoryMonitor.App.Services;
using FactoryMonitor.App.ViewModels;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Designer;

namespace FactoryMonitor.App.Views;

public partial class DesignerWindow : Window
{
    private readonly DesignerViewModel _vm;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private Point _pressed;
    private bool _closing;

    public DesignerWindow(DesignerViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _vm = viewModel;
        SourceInitialized += (_, _) => WindowTheme.ApplyDarkTitleBar(this, (Color)FindResource("SurfaceColor"));
        _timer.Tick += async (_, _) =>
        {
            _timer.Stop();
            await _vm.RefreshDataAsync();
            if (IsLoaded) _timer.Start();
        };
        Loaded += (_, _) => _timer.Start();
        Closed += (_, _) => _timer.Stop();
    }

    private void OnLibraryMouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressed = e.GetPosition(this);
        if (e.ClickCount != 2 || ((FrameworkElement)sender).DataContext is not WidgetDefinition d) return;
        _vm.AddWidgetCommand.Execute(d);
        Surface.Focus();
    }

    private void OnLibraryMouseMove(object sender, MouseEventArgs e)
    {
        var d = e.GetPosition(this) - _pressed;
        if (e.LeftButton != MouseButtonState.Pressed || Math.Abs(d.X) + Math.Abs(d.Y) < 6) return;
        var source = (FrameworkElement)sender;
        if (source.DataContext is WidgetDefinition w) DragDrop.DoDragDrop(source, new DataObject(DesignSurface.DragFormat, w.Type), DragDropEffects.Copy);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_vm.IsPreview || !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        if (e.Key == Key.S) { _vm.SaveCommand.Execute(null); e.Handled = true; return; }
        // Yazı kutusundayken Ctrl+C, Ctrl+Z gibi kısayollar yazıya aittir.
        if (Keyboard.FocusedElement is TextBox) return;
        var editor = _vm.Editor;
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        switch (e.Key)
        {
            case Key.Z when shift: editor.Redo(); break;
            case Key.Z: editor.Undo(); break;
            case Key.Y: editor.Redo(); break;
            case Key.C: editor.Copy(); break;
            case Key.V: editor.Paste(); break;
            case Key.D: editor.Duplicate(); break;
            case Key.A: editor.SelectAll(); break;
            case Key.G when shift: editor.Ungroup(); break;
            case Key.G: editor.Group(); break;
            case Key.L: editor.ToggleLock(); break;
            default: return;
        }
        e.Handled = true;
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_closing || !_vm.IsDirty) return;
        e.Cancel = true;
        var answer = MessageBox.Show(this, "Kaydedilmemiş değişiklikler var. Taslak olarak kaydedilsin mi?", "Ekran tasarımcısı", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Cancel) return;
        if (answer == MessageBoxResult.Yes && !await _vm.SaveBeforeCloseAsync()) return;
        _closing = true;
        // Kapanma olayı bitmeden yeniden Close çağrılamaz.
        _ = Dispatcher.BeginInvoke(Close);
    }
}
