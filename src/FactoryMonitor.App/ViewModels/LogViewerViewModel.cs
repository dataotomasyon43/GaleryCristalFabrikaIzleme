using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Infrastructure.Logging;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public enum LogLevelFilter { All, WarningsAndErrors }

public sealed partial class LogViewerViewModel(ILogger<LogViewerViewModel> logger) : EditorViewModel("Loglar", logger)
{
    public static IReadOnlyList<Option<string>> Sources { get; } =
    [
        new("Uygulama", LoggingSetup.AppLog), new("Toplayıcı", LoggingSetup.CollectorLog),
    ];

    public static IReadOnlyList<Option<LogLevelFilter>> Levels { get; } =
    [
        new("Tümü", LogLevelFilter.All), new("Uyarı ve hata", LogLevelFilter.WarningsAndErrors),
    ];

    private IReadOnlyList<string> _lines = [];

    [ObservableProperty] public partial Option<string> SelectedSource { get; set; } = Sources[0];
    [ObservableProperty] public partial Option<LogLevelFilter> SelectedLevel { get; set; } = Levels[0];
    [ObservableProperty] public partial string SearchText { get; set; } = "";
    [ObservableProperty] public partial string Text { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";

    public override Task ActivateAsync() => ReloadAsync();

    partial void OnSelectedSourceChanged(Option<string> value) => _ = ReloadAsync();
    partial void OnSelectedLevelChanged(Option<LogLevelFilter> value) => Render();
    partial void OnSearchTextChanged(string value) => Render();

    private Task ReloadAsync() => GuardAsync(async () =>
    {
        var source = SelectedSource.Value;
        _lines = await Task.Run(() => LogReader.ReadTail(LoggingSetup.LogDirectory, source));
        Render();
    });

    private void Render()
    {
        var filtered = LogReader.Filter(_lines, SelectedLevel.Value == LogLevelFilter.WarningsAndErrors, SearchText);
        Text = string.Join(Environment.NewLine, filtered);
        Summary = _lines.Count == 0
            ? "Bu kaynak için kayıt dosyası yok."
            : $"{filtered.Count} satır gösteriliyor (son {LogReader.MaxLines} satır okunur).";
    }

    [RelayCommand]
    private Task OpenFolderAsync() => GuardAsync(() =>
    {
        Directory.CreateDirectory(LoggingSetup.LogDirectory);
        Process.Start(new ProcessStartInfo(LoggingSetup.LogDirectory) { UseShellExecute = true })?.Dispose();
        return Task.CompletedTask;
    });
}
