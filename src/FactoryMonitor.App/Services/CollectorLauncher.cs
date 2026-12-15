using System.Diagnostics;
using System.IO;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.Services;

/// <summary>
/// Windows servisi kurulamayan bilgisayarlarda toplayıcıyı arka planda açar. Program kapansa da toplayıcı çalışmaya devam eder.
/// Zaten çalışıyorsa yeni açılan kopya kendiliğinden kapanır.
/// </summary>
public sealed class CollectorLauncher(ILogger<CollectorLauncher> logger)
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);
    private DateTime _lastStart = DateTime.MinValue;

    public bool IsManaged { get; } = Installation.Mode is InstallMode.User or InstallMode.Portable;

    /// <summary>Kullanıcı bilerek durdurduysa program kapanana kadar yeniden açılmaz.</summary>
    public bool IsPaused { get; private set; }

    public void EnsureRunning()
    {
        if (!IsManaged || IsPaused || DateTime.UtcNow - _lastStart < RetryInterval) return;
        _lastStart = DateTime.UtcNow;
        try
        {
            Process.Start(new ProcessStartInfo(Installation.CollectorPath)
            {
                UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Installation.CollectorPath),
            })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException)
        {
            logger.LogError(ex, "Veri toplayıcı başlatılamadı: {Path}", Installation.CollectorPath);
        }
    }

    public void Resume()
    {
        (IsPaused, _lastStart) = (false, DateTime.MinValue);
        EnsureRunning();
    }

    public void Pause()
    {
        IsPaused = true;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Installation.CollectorPath)))
            using (p)
            {
                try
                {
                    // Aynı bilgisayardaki başka bir kopyaya dokunulmaz.
                    if (string.Equals(p.MainModule?.FileName, Installation.CollectorPath, StringComparison.OrdinalIgnoreCase)) p.Kill();
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    logger.LogWarning(ex, "Veri toplayıcı durdurulamadı");
                }
            }
    }
}
