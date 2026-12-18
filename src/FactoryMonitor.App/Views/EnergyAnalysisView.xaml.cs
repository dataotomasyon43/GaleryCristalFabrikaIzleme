using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using FactoryMonitor.App.ViewModels;

namespace FactoryMonitor.App.Views;

public partial class EnergyAnalysisView : UserControl
{
    public EnergyAnalysisView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is INotifyPropertyChanged old) old.PropertyChanged -= OnChanged;
            if (e.NewValue is INotifyPropertyChanged vm) vm.PropertyChanged += OnChanged;
            UpdateCostColumns();
        };
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EnergyAnalysisViewModel.HasCost)) UpdateCostColumns();
    }

    private void UpdateCostColumns()
    {
        var visibility = DataContext is EnergyAnalysisViewModel { HasCost: true } ? Visibility.Visible : Visibility.Collapsed;
        ElectricityCostColumn.Visibility = GasCostColumn.Visibility = TotalCostColumn.Visibility = visibility;
    }
}
