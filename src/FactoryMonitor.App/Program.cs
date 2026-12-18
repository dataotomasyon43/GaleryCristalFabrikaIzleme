using System.Diagnostics;
using System.IO;
using FactoryMonitor.Infrastructure.Configuration;
using Velopack;

namespace FactoryMonitor.App;

/// <summary>Giriş noktası: önce Velopack kurulum/güncelleme/kaldırma kancaları, sonra WPF.</summary>
public static class Program
{
    [STAThread]
    public static int Main()
    {
        // Toplayıcı program klasöründeki dosyaları kilitler; güncelleme ve kaldırmadan önce kapatılır.
        VelopackApp.Build()
            .OnBeforeUpdateFastCallback(_ => StopCollector())
            .OnBeforeUninstallFastCallback(_ => StopCollector())
            .Run();

        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }

    public static void StopCollector()
    {
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Installation.CollectorPath)))
            using (p)
            {
                try
                {
                    if (!string.Equals(p.MainModule?.FileName, Installation.CollectorPath, StringComparison.OrdinalIgnoreCase)) continue;
                    p.Kill();
                    p.WaitForExit(5000);
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            }
    }
}
