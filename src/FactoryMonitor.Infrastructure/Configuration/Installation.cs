using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Infrastructure.Configuration;

/// <summary>Kurulum kökü: App ve Service klasörlerinin yanındaki mode.txt dosyası kipi belirler.</summary>
public static class Installation
{
    public const string ModeFile = "mode.txt";

    public static string Root { get; } = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
    public static InstallMode Mode { get; } = ReadMode(Root);
    public static string DataDirectory { get; } = GetDataDirectory(Mode, Root);
    public static string CollectorPath => Path.Combine(Root, "Service", "MYG.FactoryMonitor.Service.exe");

    public static InstallMode ReadMode(string root)
    {
        var file = Path.Combine(root, ModeFile);
        return File.Exists(file) && Enum.TryParse<InstallMode>(File.ReadAllText(file).Trim(), ignoreCase: true, out var mode)
            ? mode : InstallMode.Development;
    }

    public static string GetDataDirectory(InstallMode mode, string root) => mode switch
    {
        // Servis (LocalSystem) ve kullanıcı aynı dosyayı kullanır.
        InstallMode.Service => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "MYG", "FactoryMonitor"),
        InstallMode.Portable => Path.Combine(root, "Data"),
        _ => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MYG", "FactoryMonitor"),
    };
}
