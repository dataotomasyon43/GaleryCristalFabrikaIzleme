using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

/// <summary>Ayarlar bölümünün kilidi. Bölümden çıkılınca yeniden kilitlenir.</summary>
public sealed partial class SettingsLockViewModel(ISettingsPassword password, ILogger<SettingsLockViewModel> logger) : ObservableObject
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Penalty = TimeSpan.FromSeconds(30);

    private int _failures;
    private DateTime _blockedUntil;

    [ObservableProperty] public partial bool IsUnlocked { get; set; }
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial string? Message { get; set; }

    public event Func<Task>? Unlocked;

    public void Lock() => (IsUnlocked, Password, Message) = (false, "", null);

    [RelayCommand]
    private async Task UnlockAsync()
    {
        var wait = _blockedUntil - DateTime.UtcNow;
        if (wait > TimeSpan.Zero)
        {
            (Password, Message) = ("", $"Çok fazla hatalı deneme. {Math.Ceiling(wait.TotalSeconds):0} saniye bekleyin.");
            return;
        }
        var entered = Password;
        if (entered.Length == 0) return;
        bool ok;
        try { ok = await Task.Run(() => password.VerifyAsync(entered)); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Şifre denetlenemedi");
            (Password, Message) = ("", "Şifre denetlenemedi.");
            return;
        }
        Password = "";
        if (ok)
        {
            (_failures, Message, IsUnlocked) = (0, null, true);
            if (Unlocked is not null) await Unlocked();
            return;
        }
        Message = "Şifre hatalı.";
        if (++_failures < MaxAttempts) return;
        logger.LogWarning("Ayarlar için {Count} hatalı şifre denemesi", _failures);
        (_failures, _blockedUntil) = (0, DateTime.UtcNow + Penalty);
    }
}

public sealed partial class ChangePasswordViewModel(ISettingsPassword password, ILogger<ChangePasswordViewModel> logger) : PageViewModel("Ayar şifresi")
{
    [ObservableProperty] public partial string NewPassword { get; set; } = "";
    [ObservableProperty] public partial string Repeat { get; set; } = "";
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsError { get; set; }

    public override Task ActivateAsync()
    {
        (NewPassword, Repeat, Message, IsError) = ("", "", null, false);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (NewPassword.Length is < 4 or > 32) { (Message, IsError) = ("Şifre 4 ile 32 karakter arasında olmalıdır.", true); return; }
        if (NewPassword != Repeat) { (Message, IsError) = ("İki şifre aynı değil.", true); return; }
        var value = NewPassword;
        try
        {
            await Task.Run(() => password.ChangeAsync(value));
            (NewPassword, Repeat, Message, IsError) = ("", "", "Şifre değiştirildi.", false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Şifre değiştirilemedi");
            (Message, IsError) = ("Şifre kaydedilemedi.", true);
        }
    }
}
