namespace FactoryMonitor.Core.Models;

public enum UpdateStatus { Unknown, Checking, UpToDate, Available, Downloading, Installing, Failed }

/// <param name="FailedVersion">Kurulamayan sürüm gece otomatik olarak tekrar denenmez.</param>
public sealed record UpdateState(
    UpdateStatus Status, string CurrentVersion, string? AvailableVersion = null, string? Message = null,
    DateTime? CheckedAtUtc = null, string? FailedVersion = null)
{
    public static UpdateState Initial { get; } = new(UpdateStatus.Unknown, "");
}

public sealed record UpdateSettings(bool AutoInstall, int Hour)
{
    /// <summary>Üretim sırasında habersiz kurulum olmasın diye varsayılan kapalıdır.</summary>
    public static UpdateSettings Default { get; } = new(false, 3);
}

public enum UpdateRequest { Check, Install }

public sealed record ReleaseInfo(Version Version, string AssetName, Uri DownloadUrl, long Size, string Sha256);

public static class UpdatePolicy
{
    /// <summary>Otomatik kurulum yalnızca seçilen saat diliminde ve daha önce başarısız olmamış sürüm için yapılır.</summary>
    public static bool ShouldAutoInstall(UpdateState state, UpdateSettings settings, DateTime localNow) =>
        settings.AutoInstall && state is { Status: UpdateStatus.Available, AvailableVersion: not null }
        && state.AvailableVersion != state.FailedVersion && localNow.Hour == settings.Hour;

    /// <summary>Servis yeniden başladığında yarım kalan kurulumun sonucunu belirler.</summary>
    public static UpdateState AfterRestart(UpdateState previous, string currentVersion) => previous switch
    {
        { Status: UpdateStatus.Installing } when previous.AvailableVersion == currentVersion =>
            new(UpdateStatus.UpToDate, currentVersion, Message: $"{currentVersion} sürümüne güncellendi.", CheckedAtUtc: previous.CheckedAtUtc),
        { Status: UpdateStatus.Installing } =>
            new(UpdateStatus.Failed, currentVersion, previous.AvailableVersion, "Güncelleme kurulamadı, önceki sürüm çalışıyor.",
                previous.CheckedAtUtc, previous.AvailableVersion),
        _ => new(UpdateStatus.Unknown, currentVersion, FailedVersion: previous.FailedVersion),
    };
}
