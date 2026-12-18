using System.Windows;
using FactoryMonitor.App.Views;
using FactoryMonitor.Reporting;

namespace FactoryMonitor.App.Services;

public interface IReportPreviewer
{
    /// <summary>UI iş parçacığında çağrılmalıdır.</summary>
    void Show(ReportModel report);
}

/// <summary>Önizleme penceresini açar; yazdırma ve PDF işlemi pencerenin DocumentViewer araç çubuğundan yapılır.</summary>
public sealed class ReportPreviewer : IReportPreviewer
{
    public void Show(ReportModel report)
    {
        var window = new ReportPreviewWindow(ReportPrinter.Build(report))
        {
            Title = report.Title,
            Owner = System.Windows.Application.Current.MainWindow,
        };
        window.Show();
    }
}
