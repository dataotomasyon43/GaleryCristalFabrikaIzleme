using Microsoft.Win32;

namespace FactoryMonitor.App.Services;

public interface IReportFileSaver
{
    /// <summary>Vazgeçilirse null döner.</summary>
    string? PickPath(string suggestedName, bool pdf = false);
}

public sealed class ReportFileSaver : IReportFileSaver
{
    public string? PickPath(string suggestedName, bool pdf = false)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Raporu kaydet",
            Filter = pdf ? "PDF belgesi (*.pdf)|*.pdf" : "Excel çalışma kitabı (*.xlsx)|*.xlsx",
            DefaultExt = pdf ? ".pdf" : ".xlsx",
            FileName = suggestedName,
            OverwritePrompt = true,
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
