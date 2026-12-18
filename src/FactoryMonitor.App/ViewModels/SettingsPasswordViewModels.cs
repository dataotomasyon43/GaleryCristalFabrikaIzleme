using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

/// <summary>Ayarlar bölümünün kilidi. Bölümden çıkılınca yeniden kilitlenir.</summary>
public sealed partial class SettingsLockViewModel(IUserStore users, ILogger<SettingsLockViewModel> logger) : ObservableObject
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Penalty = TimeSpan.FromSeconds(30);

    private int _failures;
    private DateTime _blockedUntil;

    [ObservableProperty] public partial bool IsUnlocked { get; set; }
    [ObservableProperty] public partial string UserName { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial string? Message { get; set; }

    /// <summary>Giriş yapan kullanıcı. Hiç kullanıcı tanımlı değilken ayarlar açıktır ve bu değer null'dır.</summary>
    public UserInfo? CurrentUser { get; private set; }

    public string? Role => CurrentUser?.Role;
    public bool CanOpenBranding => SettingsAccess.CanOpenBranding(Role);
    public bool CanOpenUsers => SettingsAccess.CanOpenUsers(Role);

    public event Func<Task>? Unlocked;

    public void Lock()
    {
        CurrentUser = null;
        (IsUnlocked, UserName, Password, Message) = (false, "", "", null);
    }

    /// <summary>Kullanıcı tanımlı değilse ayarları şifresiz açar.</summary>
    public async Task TryOpenWithoutUsersAsync()
    {
        if (IsUnlocked) return;
        try
        {
            if (await Task.Run(() => users.HasUsersAsync())) return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kullanıcılar denetlenemedi");
            return;
        }
        CurrentUser = null;
        (_failures, Message, IsUnlocked) = (0, null, true);
        if (Unlocked is not null) await Unlocked();
    }

    [RelayCommand]
    private async Task UnlockAsync()
    {
        var wait = _blockedUntil - DateTime.UtcNow;
        if (wait > TimeSpan.Zero)
        {
            (Password, Message) = ("", $"Çok fazla hatalı deneme. {Math.Ceiling(wait.TotalSeconds):0} saniye bekleyin.");
            return;
        }
        var (name, entered) = (UserName, Password);
        if (name.Trim().Length == 0 || entered.Length == 0) return;
        UserInfo? user;
        try { user = await Task.Run(() => users.AuthenticateAsync(name, entered)); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Şifre denetlenemedi");
            (Password, Message) = ("", "Şifre denetlenemedi.");
            return;
        }
        Password = "";
        if (user is not null)
        {
            CurrentUser = user;
            (_failures, Message, IsUnlocked) = (0, null, true);
            if (Unlocked is not null) await Unlocked();
            return;
        }
        Message = "Kullanıcı adı veya şifre hatalı.";
        if (++_failures < MaxAttempts) return;
        logger.LogWarning("Ayarlar için {Count} hatalı giriş denemesi", _failures);
        (_failures, _blockedUntil) = (0, DateTime.UtcNow + Penalty);
    }
}

public sealed record RoleOption(string Value, string Label);

public sealed class UserRowViewModel(UserInfo info)
{
    public int Id { get; } = info.Id;
    public string UserName { get; } = info.UserName;
    public string RoleName { get; } = info.Role;
    public string RoleText { get; } = UserRoles.Display(info.Role);
    public bool IsActive { get; } = info.IsActive;
    public string StatusText => IsActive ? "Etkin" : "Pasif";
}

public sealed partial class UsersViewModel(IUserStore users, ILogger<UsersViewModel> logger) : PageViewModel("Kullanıcılar")
{
    public ObservableCollection<UserRowViewModel> Items { get; } = [];
    public IReadOnlyList<RoleOption> Roles { get; } = [.. UserRoles.All.Select(r => new RoleOption(r, UserRoles.Display(r)))];

    [ObservableProperty] public partial UserRowViewModel? Selected { get; set; }
    [ObservableProperty] public partial string NewUserName { get; set; } = "";
    [ObservableProperty] public partial string NewUserRole { get; set; } = UserRoles.Operator;
    [ObservableProperty] public partial string NewUserPassword { get; set; } = "";
    [ObservableProperty] public partial string ChangedPassword { get; set; } = "";
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsError { get; set; }

    public override async Task ActivateAsync()
    {
        (NewUserName, NewUserPassword, ChangedPassword, Message, IsError) = ("", "", "", null, false);
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        var selectedId = Selected?.Id;
        try
        {
            var list = await Task.Run(() => users.ListAsync());
            Items.Clear();
            foreach (var u in list) Items.Add(new UserRowViewModel(u));
            Selected = Items.FirstOrDefault(i => i.Id == selectedId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kullanıcılar okunamadı");
            (Message, IsError) = ("Kullanıcılar okunamadı.", true);
        }
    }

    private async Task<bool> RunAsync(Func<Task<string?>> action, string success)
    {
        try
        {
            var error = await Task.Run(action);
            (Message, IsError) = (error ?? success, error is not null);
            if (error is null) await ReloadAsync();
            return error is null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kullanıcı işlemi başarısız");
            (Message, IsError) = ("İşlem kaydedilemedi.", true);
            return false;
        }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var (name, role, pw) = (NewUserName, NewUserRole, NewUserPassword);
        if (await RunAsync(() => users.AddAsync(name, role, pw), "Kullanıcı eklendi.")) (NewUserName, NewUserPassword) = ("", "");
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        if (Selected is not { } sel) { (Message, IsError) = ("Önce bir kullanıcı seçin.", true); return; }
        var pw = ChangedPassword;
        if (await RunAsync(() => users.ChangePasswordAsync(sel.Id, pw), "Şifre değiştirildi.")) ChangedPassword = "";
    }

    [RelayCommand]
    private async Task ToggleActiveAsync()
    {
        if (Selected is not { } sel) { (Message, IsError) = ("Önce bir kullanıcı seçin.", true); return; }
        await RunAsync(() => users.SetActiveAsync(sel.Id, !sel.IsActive), sel.IsActive ? "Kullanıcı pasif yapıldı." : "Kullanıcı etkinleştirildi.");
    }

    [RelayCommand]
    private async Task ToggleRoleAsync()
    {
        if (Selected is not { } sel) { (Message, IsError) = ("Önce bir kullanıcı seçin.", true); return; }
        var role = sel.RoleName == UserRoles.Admin ? UserRoles.Operator : UserRoles.Admin;
        await RunAsync(() => users.SetRoleAsync(sel.Id, role), "Rol değiştirildi.");
    }
}
