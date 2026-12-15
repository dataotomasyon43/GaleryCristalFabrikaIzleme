using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using FactoryMonitor.App.Services;
using FactoryMonitor.App.ViewModels;
using FactoryMonitor.App.Views;
using FactoryMonitor.Application;
using FactoryMonitor.Infrastructure;
using FactoryMonitor.Infrastructure.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace FactoryMonitor.App;

public partial class App : System.Windows.Application
{
    private IHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Log.Logger = LoggingSetup.CreateLogger("app");
        DispatcherUnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, a) => { Log.Error(a.Exception, "Gözlenmeyen görev hatası"); a.SetObserved(); };

        var culture = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = culture;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(culture.IetfLanguageTag)));

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSerilog();
        builder.Services.AddFactoryMonitorApplication();
        builder.Services.AddFactoryMonitorInfrastructure();
        builder.Services.AddSingleton<CollectorLauncher>();
        builder.Services.AddSingleton<DataStorageViewModel>();
        builder.Services.AddSingleton<MachineSettingsViewModel>();
        builder.Services.AddSingleton<TagSettingsViewModel>();
        builder.Services.AddSingleton<IImagePicker, ImagePicker>();
        builder.Services.AddSingleton<BrandViewModel>();
        builder.Services.AddSingleton<BrandingSettingsViewModel>();
        builder.Services.AddSingleton<PlcSettingsViewModel>();
        builder.Services.AddSingleton<UpdateViewModel>();
        builder.Services.AddSingleton<SettingsLockViewModel>();
        builder.Services.AddSingleton<ChangePasswordViewModel>();
        builder.Services.AddSingleton<SettingsViewModel>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();
        _host = builder.Build();

        MainWindow = _host.Services.GetRequiredService<MainWindow>();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    /// <summary>Tek bir ekran hatası sürekli açık kalan izleme ekranını kapatmamalıdır.</summary>
    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Beklenmeyen arayüz hatası");
        if (Current.MainWindow?.IsLoaded != true) return; // açılışta hata: normal çökme, log yazıldı
        e.Handled = true;
    }
}
