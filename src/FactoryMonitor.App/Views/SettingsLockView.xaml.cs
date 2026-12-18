using System.Windows.Controls;

namespace FactoryMonitor.App.Views;

public partial class SettingsLockView : UserControl
{
    public SettingsLockView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(UserInput.Focus, System.Windows.Threading.DispatcherPriority.Input); };
    }
}
