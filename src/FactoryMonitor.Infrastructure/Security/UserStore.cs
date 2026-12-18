using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Security;

/// <summary>Kullanıcılar ve roller. Şifreler PBKDF2 özeti olarak saklanır.</summary>
public sealed class UserStore(IDbContextFactory<MonitorDbContext> factory, string serviceHash = SettingsPassword.ServiceHash) : IUserStore
{
    internal const string LegacyKey = "security.settingsPassword";
    public const string MigratedUserName = "yonetici";
    public const string ServiceUserName = "servis";

    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<bool> HasUsersAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await MigrateLegacyAsync(db, ct);
        return await db.Users.AnyAsync(ct);
    }

    public async Task<UserInfo?> AuthenticateAsync(string userName, string password, CancellationToken ct = default)
    {
        var name = userName.Trim();
        if (name.Length == 0 || password.Length == 0) return null;
        if (name.Equals(ServiceUserName, StringComparison.OrdinalIgnoreCase) && PasswordHash.Verify(password, serviceHash))
            return new UserInfo(0, ServiceUserName, UserRoles.Admin, true);
        try
        {
            await using var db = factory.CreateDbContext();
            await MigrateLegacyAsync(db, ct);
            var users = await db.Users.AsNoTracking().Include(u => u.Role).Where(u => u.IsActive).ToListAsync(ct);
            var user = users.FirstOrDefault(u => u.UserName.Equals(name, StringComparison.OrdinalIgnoreCase));
            // Kullanıcı bulunmasa da özet doğrulanır: yanıt süresi kullanıcı varlığını ele vermesin.
            var ok = PasswordHash.Verify(password, user?.PasswordHash ?? serviceHash);
            return ok && user is not null ? ToInfo(user) : null;
        }
        catch (SqliteException) { return null; }
    }

    public async Task<IReadOnlyList<UserInfo>> ListAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await MigrateLegacyAsync(db, ct);
        var users = await db.Users.AsNoTracking().Include(u => u.Role).OrderBy(u => u.UserName).ToListAsync(ct);
        return [.. users.Select(ToInfo)];
    }

    public async Task<string?> AddAsync(string userName, string role, string password, CancellationToken ct = default)
    {
        var name = userName.Trim();
        if (name.Length is < 2 or > 32) return "Kullanıcı adı 2 ile 32 karakter arasında olmalıdır.";
        if (name.Equals(ServiceUserName, StringComparison.OrdinalIgnoreCase)) return "Bu kullanıcı adı ayrılmıştır.";
        if (!UserRoles.All.Contains(role)) return "Rol geçersiz.";
        if (PasswordError(password) is { } pe) return pe;
        await Gate.WaitAsync(ct);
        try
        {
            await using var db = factory.CreateDbContext();
            var names = await db.Users.Select(u => u.UserName).ToListAsync(ct);
            if (names.Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase))) return "Bu kullanıcı adı zaten var.";
            var r = await GetRoleAsync(db, role, ct);
            db.Users.Add(new User { UserName = name, DisplayName = name, PasswordHash = PasswordHash.Create(password), Role = r, IsActive = true });
            await db.SaveChangesAsync(ct);
            return null;
        }
        finally { Gate.Release(); }
    }

    public async Task<string?> ChangePasswordAsync(int id, string newPassword, CancellationToken ct = default)
    {
        if (PasswordError(newPassword) is { } pe) return pe;
        await using var db = factory.CreateDbContext();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return "Kullanıcı bulunamadı.";
        user.PasswordHash = PasswordHash.Create(newPassword);
        await db.SaveChangesAsync(ct);
        return null;
    }

    public async Task<string?> SetActiveAsync(int id, bool active, CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            await using var db = factory.CreateDbContext();
            var user = await db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id, ct);
            if (user is null) return "Kullanıcı bulunamadı.";
            if (!active && await IsLastActiveAdminAsync(db, user, ct)) return LastAdminMessage;
            user.IsActive = active;
            await db.SaveChangesAsync(ct);
            return null;
        }
        finally { Gate.Release(); }
    }

    public async Task<string?> SetRoleAsync(int id, string role, CancellationToken ct = default)
    {
        if (!UserRoles.All.Contains(role)) return "Rol geçersiz.";
        await Gate.WaitAsync(ct);
        try
        {
            await using var db = factory.CreateDbContext();
            var user = await db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id, ct);
            if (user is null) return "Kullanıcı bulunamadı.";
            if (role != UserRoles.Admin && await IsLastActiveAdminAsync(db, user, ct)) return LastAdminMessage;
            user.Role = await GetRoleAsync(db, role, ct);
            await db.SaveChangesAsync(ct);
            return null;
        }
        finally { Gate.Release(); }
    }

    private const string LastAdminMessage = "Son etkin yönetici pasif yapılamaz veya rolü düşürülemez.";

    private static string? PasswordError(string password) =>
        password.Length is < 4 or > 32 ? "Şifre 4 ile 32 karakter arasında olmalıdır." : null;

    private static UserInfo ToInfo(User u) => new(u.Id, u.UserName, u.Role?.Name ?? UserRoles.Operator, u.IsActive);

    /// <summary>Kullanıcı etkin bir yönetici ve başka etkin yönetici yoksa true.</summary>
    private static async Task<bool> IsLastActiveAdminAsync(MonitorDbContext db, User user, CancellationToken ct)
    {
        if (!user.IsActive || user.Role?.Name != UserRoles.Admin) return false;
        return !await db.Users.AnyAsync(u => u.Id != user.Id && u.IsActive && u.Role!.Name == UserRoles.Admin, ct);
    }

    private static async Task<Role> GetRoleAsync(MonitorDbContext db, string name, CancellationToken ct)
    {
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Name == name, ct);
        if (role is not null) return role;
        role = new Role { Name = name };
        db.Roles.Add(role);
        return role;
    }

    /// <summary>Kullanıcı yoksa ve eski ayar şifresi kayıtlıysa, aynı özetle "yonetici" kullanıcısı oluşturulur.</summary>
    private static async Task MigrateLegacyAsync(MonitorDbContext db, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            if (await db.Users.AnyAsync(ct)) return;
            var legacy = await db.SystemSettings.AsNoTracking().Where(s => s.Key == LegacyKey).Select(s => s.Value).FirstOrDefaultAsync(ct);
            if (string.IsNullOrEmpty(legacy)) return;
            var role = await GetRoleAsync(db, UserRoles.Admin, ct);
            await GetRoleAsync(db, UserRoles.Operator, ct);
            db.Users.Add(new User { UserName = MigratedUserName, DisplayName = MigratedUserName, PasswordHash = legacy, Role = role, IsActive = true });
            await db.SaveChangesAsync(ct);
        }
        finally { Gate.Release(); }
    }
}
