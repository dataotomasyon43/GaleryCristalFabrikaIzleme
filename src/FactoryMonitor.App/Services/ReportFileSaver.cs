using Microsoft.Win32;

namespace FactoryMonitor.App.Services;

public interface IReportFileSaver
{
    /// <summary>Vazgeçilirse null döner.</summary>
    string? PickPath(string suggestedName);
}

public sealed class ReportFileSaver : IReportFileSaver
{
    public string? PickPath(string suggestedName)
    {
        var dialog = new SaveFileDialog { Title = "Raporu kaydet", Filter = "Excel çalışma kitabı (*.xlsx)|*.xlsx", DefaultExt = ".xlsx", FileName = suggestedName, OverwritePrompt = true };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
