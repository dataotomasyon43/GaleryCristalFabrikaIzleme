using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.App.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Reporting;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class ReportsViewModel(ReportService reports, IConfigurationStore config, IReportTemplateStore templates, BrandViewModel brand,
    IReportFileSaver saver, IReportPreviewer previewer, TimeProvider time, ILogger<ReportsViewModel> logger) : PageViewModel("Raporlar")
{
    private bool _loading;
    private int _version;

    public IReadOnlyList<ReportDefinition> Definitions { get; } = ReportCatalog.All;
    public ObservableCollection<MachineChoice> Machines { get; } = [];
    public ObservableCollection<ReportTemplate> Templates { get; } = [];

    [ObservableProperty] public partial ReportDefinition? SelectedReport { get; set; }
    [ObservableProperty] public partial bool IsCustom { get; set; }
    [ObservableProperty] public partial DateTime FromDate { get; set; }
    [ObservableProperty] public partial DateTime ToDate { get; set; }
    [ObservableProperty] public partial string RangeText { get; set; } = "";
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial string? Warning { get; set; }
    [ObservableProperty] public partial DataView? Preview { get; set; }
    [ObservableProperty] public partial ReportTemplate? SelectedTemplate { get; set; }
    [ObservableProperty] public partial string TemplateName { get; set; } = "";
    [ObservableProperty] public partial string? TemplateMessage { get; set; }

    public override async Task ActivateAsync()
    {
        _loading = true;
        if (SelectedReport is null)
        {
            var today = FactoryCalendar.Istanbul.ToLocal(time.GetUtcNow().UtcDateTime).Date;
            (FromDate, ToDate) = (today.AddDays(-6), today);
            SelectedReport = Definitions[1];
            IsCustom = false;
        }
        try
        {
            var machines = await Task.Run(() => config.GetMachinesAsync());
            var unchecked_ = Machines.Where(m => !m.IsSelected).Select(m => m.Id).ToHashSet();
            Machines.Clear();
            foreach (var m in machines.OrderBy(m => m.SortOrder).ThenBy(m => m.Name))
                Machines.Add(new(m.Id, m.IsActive ? m.Name : m.Name + " (pasif)", OnInputChanged) { IsSelected = !unchecked_.Contains(m.Id) });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Makine listesi okunamadı");
        }
        await LoadTemplatesAsync();
        _loading = false;
        await RefreshAsync();
    }

    partial void OnSelectedReportChanged(ReportDefinition? value)
    {
        IsCustom = value?.IsCustom == true;
        OnInputChanged();
    }

    partial void OnFromDateChanged(DateTime value) => OnInputChanged();
    partial void OnToDateChanged(DateTime value) => OnInputChanged();

    private void OnInputChanged()
    {
        if (!_loading) _ = RefreshAsync();
    }

    private ReportRequest? Request(out string? problem)
    {
        problem = null;
        if (SelectedReport is null) problem = "Soldan bir rapor seçin.";
        else if (!Machines.Any(m => m.IsSelected)) problem = "En az bir makine seçin.";
        else if (SelectedReport.IsCustom && ToDate.Date < FromDate.Date) problem = "Bitiş tarihi başlangıçtan önce olamaz.";
        return problem is not null ? null
            : new ReportRequest(SelectedReport!.Key, FromDate, ToDate, [.. Machines.Where(m => m.IsSelected).Select(m => new ReportMachine(m.Id, m.Name))]);
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        var version = ++_version;
        if (Request(out var problem) is not { } request)
        {
            Show(null, problem);
            return;
        }
        try
        {
            var branding = brand.Current;
            var report = await Task.Run(() => reports.BuildAsync(request, branding));
            if (version == _version) Show(report, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Rapor hazırlanamadı");
            if (version == _version) Show(null, "Rapor hazırlanamadı.");
        }
    }

    private void Show(ReportModel? report, string? message)
    {
        (Message, RangeText, Warning) = (message, report is null ? "" : $"Dönem: {report.RangeText} (bitiş hariç)", report?.Warning);
        Preview = report is null ? null : ToTable(report).DefaultView;
    }

    private static DataTable ToTable(ReportModel report)
    {
        var table = new DataTable();
        foreach (var c in report.Columns) table.Columns.Add(c.Header, typeof(string));
        foreach (var row in report.Rows.Concat(report.TotalRow is null ? [] : [report.TotalRow]))
            table.Rows.Add(report.Columns.Select((c, i) => ReportCellFormat.Text(c, i < row.Count ? row[i] : null)).Cast<object>().ToArray());
        return table;
    }

    [RelayCommand]
    private async Task PrintAsync()
    {
        if (Request(out var problem) is not { } request)
        {
            Message = problem;
            return;
        }
        try
        {
            var branding = brand.Current;
            var report = await Task.Run(() => reports.BuildAsync(request, branding));
            previewer.Show(report);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Yazdırma önizlemesi açılamadı");
            Message = "Yazdırma önizlemesi açılamadı.";
        }
    }

    [RelayCommand]
    private Task ExportAsync() => SaveAsync(false);

    [RelayCommand]
    private Task ExportPdfAsync() => SaveAsync(true);

    private async Task SaveAsync(bool pdf)
    {
        if (Request(out var problem) is not { } request)
        {
            Message = problem;
            return;
        }
        var kind = pdf ? "PDF" : "Excel";
        try
        {
            var branding = brand.Current;
            var report = await Task.Run(() => reports.BuildAsync(request, branding));
            var path = saver.PickPath($"{report.Title} {FactoryCalendar.Istanbul.ToLocal(time.GetUtcNow().UtcDateTime):yyyy-MM-dd}{(pdf ? ".pdf" : ".xlsx")}", pdf);
            if (path is null) return;
            await Task.Run(() => File.WriteAllBytes(path, pdf ? PdfExporter.Export(report) : ExcelExporter.Export(report)));
            Message = $"Rapor kaydedildi: {path}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Rapor dosyası yazılamadı");
            Message = "Dosya yazılamadı. Konumu ve izinleri kontrol edin.";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "{Kind} raporu oluşturulamadı", kind);
            Message = $"{kind} raporu oluşturulamadı.";
        }
    }

    private async Task LoadTemplatesAsync()
    {
        try
        {
            var list = await Task.Run(() => templates.GetAllAsync());
            Templates.Clear();
            foreach (var t in list) Templates.Add(t);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Rapor şablonları okunamadı");
        }
    }

    [RelayCommand]
    private async Task SaveTemplateAsync()
    {
        var name = TemplateName.Trim();
        if (name.Length == 0) { TemplateMessage = "Şablon adı yazın."; return; }
        if (Request(out var problem) is not { } request) { TemplateMessage = problem; return; }
        var definition = new ReportTemplateDefinition(request.Key, [.. request.Machines.Select(m => m.Id)],
            SelectedReport!.IsCustom ? FromDate.Date : null, SelectedReport.IsCustom ? ToDate.Date : null);
        try
        {
            await Task.Run(() => templates.SaveAsync(name, request.Key, definition.ToJson()));
            await LoadTemplatesAsync();
            SelectedTemplate = Templates.FirstOrDefault(t => t.Name == name);
            TemplateMessage = "Şablon kaydedildi.";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Şablon kaydedilemedi");
            TemplateMessage = "Şablon kaydedilemedi.";
        }
    }

    [RelayCommand]
    private async Task LoadTemplateAsync()
    {
        if (SelectedTemplate is not { } t) { TemplateMessage = "Önce bir şablon seçin."; return; }
        if (ReportTemplateDefinition.TryParse(t.DefinitionJson) is not { } d || ReportCatalog.Find(d.Key) is not { } report)
        {
            TemplateMessage = "Şablon okunamadı.";
            return;
        }
        _loading = true;
        SelectedReport = report;
        if (d.FromDate is { } from && d.ToDate is { } to) (FromDate, ToDate) = (from, to);
        foreach (var m in Machines) m.IsSelected = d.MachineIds.Contains(m.Id);
        _loading = false;
        TemplateName = t.Name;
        TemplateMessage = Machines.Any(m => m.IsSelected) ? "Şablon yüklendi." : "Şablon yüklendi, ancak makineleri artık yok.";
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task DeleteTemplateAsync()
    {
        if (SelectedTemplate is not { } t) { TemplateMessage = "Önce bir şablon seçin."; return; }
        try
        {
            await Task.Run(() => templates.DeleteAsync(t.Id));
            await LoadTemplatesAsync();
            TemplateMessage = "Şablon silindi.";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Şablon silinemedi");
            TemplateMessage = "Şablon silinemedi.";
        }
    }
}
