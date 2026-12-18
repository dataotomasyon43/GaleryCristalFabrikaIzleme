using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Infrastructure.Configuration;

/// <summary>
/// Kurulum yeri. Velopack kurulumunda program ve toplayıcı aynı "current" klasöründedir (üst klasörde Update.exe),
/// veriler %LocalAppData%\MYG\FactoryMonitor altında tutulur. Diğer durumlarda eski düzen: App/Service klasörleri ve mode.txt.
/// </summary>
public static class Installation
{
    public const string ModeFile = "mode.txt";
    public const string Repository = "dataotomasyon43/GaleryCristalFabrikaIzleme";
    public const string CollectorExe = "GaleryCristalFabrikaIzleme.Service.exe";

    public static bool IsVelopack { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, "..", "Update.exe"));
    public static string Root { get; } = IsVelopack ? AppContext.BaseDirectory : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
    public static InstallMode Mode { get; } = IsVelopack ? InstallMode.User : ReadMode(Root);
    public static string DataDirectory { get; } = GetDataDirectory(Mode, Root);
    public static string CollectorPath => IsVelopack ? Path.Combine(Root, CollectorExe) : Path.Combine(Root, "Service", CollectorExe);

    public static InstallMode ReadMode(string root)
    {
        var file = Path.Combine(root, ModeFile);
        return File.Exists(file) && Enum.TryParse<InstallMode>(File.ReadAllText(file).Trim(), ignoreCase: true, out var mode)
            ? mode : InstallMode.Development;
    }

    public static string GetDataDirectory(InstallMode mode, string root) => mode switch
    {
        InstallMode.Service => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "MYG", "FactoryMonitor"),
        InstallMode.Portable => Path.Combine(root, "Data"),
        _ => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MYG", "FactoryMonitor"),
    };
}
