using System.Windows.Controls;
using System.Windows.Input;
using FactoryMonitor.App.ViewModels;
using FactoryMonitor.Designer;

namespace FactoryMonitor.App.Views;

public partial class DashboardView : UserControl
{
    public DashboardView() => InitializeComponent();

    private int? MachineAt(MouseEventArgs e) => DataContext is DashboardViewModel vm
        ? HomeTiles.MachineAt(vm.Screen, vm.ScreenData.Home, e.GetPosition(Screen)) : null;

    /// <summary>Tasarlanmış ana sayfada makine kutusuna tıklanınca makine sayfası açılır.</summary>
    private void OnScreenClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is DashboardViewModel vm && MachineAt(e) is { } id) vm.OpenMachine(id);
    }

    private void OnScreenMouseMove(object sender, MouseEventArgs e) => Screen.Cursor = MachineAt(e) is null ? null : Cursors.Hand;
}
