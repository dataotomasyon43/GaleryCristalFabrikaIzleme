using System.Windows;
using System.Windows.Controls;
using FactoryMonitor.App.ViewModels;

namespace FactoryMonitor.App.Views;

public partial class ScreenSettingsView : UserControl
{
    public ScreenSettingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is ScreenSettingsViewModel old) old.DesignerRequested -= Open;
            if (e.NewValue is ScreenSettingsViewModel vm) vm.DesignerRequested += Open;
        };
        Unloaded += (_, _) => { if (DataContext is ScreenSettingsViewModel vm) vm.DesignerRequested -= Open; };
        Loaded += (_, _) => { if (DataContext is ScreenSettingsViewModel vm) { vm.DesignerRequested -= Open; vm.DesignerRequested += Open; } };
    }

    private void Open(DesignerViewModel designer) => new DesignerWindow(designer) { Owner = Window.GetWindow(this) }.ShowDialog();
}
