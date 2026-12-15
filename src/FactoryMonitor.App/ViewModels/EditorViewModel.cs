using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record Option<T>(string Label, T Value);

/// <summary>Kayıt düzenleyen ayar sayfalarının ortak mesaj ve hata davranışı.</summary>
public abstract partial class EditorViewModel(string title, ILogger logger) : PageViewModel(title)
{
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsError { get; set; }
    /// <summary>İlk tıklama silmez, onay ister.</summary>
    [ObservableProperty] public partial bool IsConfirmingDelete { get; set; }

    protected void Show(string? message, bool isError = false) => (Message, IsError) = (message, isError);

    protected async Task GuardAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex)
        {
            logger.LogError(ex, "{Page}: işlem tamamlanamadı", Title);
            Show("İşlem tamamlanamadı: " + ex.Message, true);
        }
    }

    /// <summary>Hem 0,1 hem 0.1 yazımını kabul eder.</summary>
    internal static bool TryNumber(string? text, out double value) =>
        double.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    internal static string Format(double value) => value.ToString("0.##########", CultureInfo.CurrentCulture);
}
