using System.Windows.Controls;
using FactoryMonitor.App.ViewModels;

namespace FactoryMonitor.App.Views;

public partial class DatabaseSettingsView : UserControl
{
    public DatabaseSettingsView()
    {
        InitializeComponent();
        // PasswordBox güvenlik nedeniyle bağlama desteklemez; değer burada aktarılır.
        DataContextChanged += (_, _) =>
        {
            if (DataContext is DatabaseSettingsViewModel vm) PasswordInput.Password = vm.Password;
        };
        PasswordInput.PasswordChanged += (_, _) =>
        {
            if (DataContext is DatabaseSettingsViewModel vm) vm.Password = PasswordInput.Password;
        };
    }
}
