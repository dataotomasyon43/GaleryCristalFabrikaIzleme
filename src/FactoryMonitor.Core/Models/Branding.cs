namespace FactoryMonitor.Core.Models;

/// <summary>Uygulamanın marka bilgisi. Logo null ise müşteri alanı gizlenir, firma logosu varsayılana döner.</summary>
public sealed record Branding(string ProgramName, string CompanyText, byte[]? CustomerLogo, byte[]? CompanyLogo)
{
    public const int MaxLogoBytes = 2 * 1024 * 1024;

    public static Branding Default { get; } = new("Factory Monitor", "Yazılım ve otomasyon", null, null);
}
