namespace FactoryMonitor.Core.Interfaces;

/// <summary>Rol adları. Roller tablosunda bu adlarla saklanır.</summary>
public static class UserRoles
{
    public const string Admin = "Yonetici";
    public const string Operator = "Operator";

    public static readonly IReadOnlyList<string> All = [Admin, Operator];

    public static string Display(string role) => role == Admin ? "Yönetici" : role == Operator ? "Operatör" : role;
}

/// <summary>Ayarlar sayfalarının rol denetimi. Rol null ise kullanıcı tanımlı değildir ve ayarlar açıktır.</summary>
public static class SettingsAccess
{
    public static bool IsAdmin(string? role) => role is null or UserRoles.Admin;

    /// <summary>Marka ve kullanıcılar sayfaları yalnız yöneticiye açıktır.</summary>
    public static bool CanOpenBranding(string? role) => IsAdmin(role);

    public static bool CanOpenUsers(string? role) => IsAdmin(role);
}

public sealed record UserInfo(int Id, string UserName, string Role, bool IsActive);

public interface IUserStore
{
    /// <summary>Hiç kullanıcı yoksa ve eski ayar şifresi varsa "yonetici" kullanıcısını oluşturur (bir kez).</summary>
    Task<bool> HasUsersAsync(CancellationToken ct = default);

    /// <summary>Ad ve şifre doğruysa ve kullanıcı etkinse kullanıcıyı döndürür; aksi halde null.</summary>
    Task<UserInfo?> AuthenticateAsync(string userName, string password, CancellationToken ct = default);

    Task<IReadOnlyList<UserInfo>> ListAsync(CancellationToken ct = default);

    /// <summary>Başarılıysa null, değilse Türkçe hata metni döner.</summary>
    Task<string?> AddAsync(string userName, string role, string password, CancellationToken ct = default);
    Task<string?> ChangePasswordAsync(int id, string newPassword, CancellationToken ct = default);
    Task<string?> SetActiveAsync(int id, bool active, CancellationToken ct = default);
    Task<string?> SetRoleAsync(int id, string role, CancellationToken ct = default);
}
