namespace FactoryMonitor.Core.Interfaces;

/// <summary>Ayarlar bölümünün giriş şifresi.</summary>
public interface ISettingsPassword
{
    Task<bool> VerifyAsync(string password, CancellationToken ct = default);
    Task ChangeAsync(string newPassword, CancellationToken ct = default);
}
