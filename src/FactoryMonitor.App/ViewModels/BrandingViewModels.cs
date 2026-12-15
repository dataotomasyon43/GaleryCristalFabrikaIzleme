using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.App.Services;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

/// <summary>Ana pencerenin gösterdiği güncel marka.</summary>
public sealed partial class BrandViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgramName), nameof(CompanyText), nameof(CustomerLogo), nameof(CompanyLogo))]
    public partial Branding Current { get; set; }

    public BrandViewModel(IBrandingStore store) => Current = store.LoadCached();

    public string ProgramName => Current.ProgramName;
    public string CompanyText => Current.CompanyText;
    public ImageSource? CustomerLogo => LogoImage.TryLoad(Current.CustomerLogo);
    public ImageSource CompanyLogo => LogoImage.TryLoad(Current.CompanyLogo) ?? LogoImage.DefaultCompany;
}

public sealed partial class BrandingSettingsViewModel(
    IBrandingStore store, BrandViewModel brand, IImagePicker picker, IValidator<Branding> validator,
    ILogger<BrandingSettingsViewModel> logger) : PageViewModel("Marka ve görünüm")
{
    private byte[]? _customer = brand.Current.CustomerLogo;
    private byte[]? _company = brand.Current.CompanyLogo;

    [ObservableProperty] public partial string ProgramName { get; set; } = brand.ProgramName;
    [ObservableProperty] public partial string CompanyText { get; set; } = brand.CompanyText;
    [ObservableProperty] public partial ImageSource? CustomerLogo { get; set; } = brand.CustomerLogo;
    [ObservableProperty] public partial ImageSource CompanyLogo { get; set; } = brand.CompanyLogo;
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsError { get; set; }

    public override Task ActivateAsync()
    {
        Reset();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void PickCustomer()
    {
        if (Pick("Müşteri logosu") is { } p) (_customer, CustomerLogo) = p;
    }

    [RelayCommand]
    private void PickCompany()
    {
        if (Pick("Firma logosu") is { } p) (_company, CompanyLogo) = p;
    }

    [RelayCommand]
    private void RemoveCustomer() => (_customer, CustomerLogo) = (null, null);

    [RelayCommand]
    private void ResetCompany() => (_company, CompanyLogo) = (null, LogoImage.DefaultCompany);

    [RelayCommand]
    private void Reset()
    {
        (_customer, _company) = (brand.Current.CustomerLogo, brand.Current.CompanyLogo);
        (ProgramName, CompanyText) = (brand.ProgramName, brand.CompanyText);
        (CustomerLogo, CompanyLogo) = (brand.CustomerLogo, brand.CompanyLogo);
        Show(null, false);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var draft = new Branding(ProgramName.Trim(), CompanyText.Trim(), _customer, _company);
        var result = validator.Validate(draft);
        if (!result.IsValid) { Show(result.Errors[0].ErrorMessage, true); return; }
        try
        {
            await Task.Run(() => store.SaveAsync(draft));
            brand.Current = draft;
            Show("Kaydedildi.", false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Marka kaydedilemedi");
            Show("Kaydedilemedi. Veritabanı bağlantısını kontrol edin.", true);
        }
    }

    private (byte[] Data, ImageSource Image)? Pick(string title)
    {
        try
        {
            if (picker.Pick(title) is not { } data) return null;
            if (data.Length > Branding.MaxLogoBytes) Show("Logo 2 MB'tan küçük olmalıdır.", true);
            else if (LogoImage.TryLoad(data) is not { } image) Show("Dosya okunamadı. PNG veya JPG seçin.", true);
            else { Show(null, false); return (data, image); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Show("Dosya açılamadı: " + ex.Message, true);
        }
        return null;
    }

    private void Show(string? message, bool isError) => (Message, IsError) = (message, isError);
}
