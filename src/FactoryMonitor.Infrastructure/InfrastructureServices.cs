using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure.Configuration;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using FactoryMonitor.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FactoryMonitor.Infrastructure;

public static class InfrastructureServices
{
    public static string DataDirectory => Installation.DataDirectory;

    public static IServiceCollection AddFactoryMonitorInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(new MonitorDbContextFactory(Path.Combine(DataDirectory, "factory-monitor.db")));
        services.AddSingleton<IDbContextFactory<MonitorDbContext>>(sp => sp.GetRequiredService<MonitorDbContextFactory>());
        services.AddSingleton<ConfigurationSeeder>();
        services.AddSingleton<IDatabaseManager, DatabaseManager>();
        services.AddSingleton<MonitorStore>();
        services.AddSingleton<IMonitorStore>(sp => sp.GetRequiredService<MonitorStore>());
        services.AddSingleton<ICollectorHeartbeat>(sp => sp.GetRequiredService<MonitorStore>());
        services.AddSingleton<ISettingsPassword, SettingsPassword>();
        services.AddSingleton<IUserStore, UserStore>();
        services.AddSingleton<CollectorStore>();
        services.AddSingleton<IConfigurationStore, ConfigurationStore>();
        services.AddSingleton<IEnergyPriceStore, EnergyPriceStore>();
        services.AddSingleton<IHomeLayoutStore, HomeLayoutStore>();
        services.AddSingleton<IHomeScreenStore, HomeScreenStore>();
        services.AddSingleton<IScreenStore, ScreenStore>();
        services.AddSingleton<IAlarmStore, AlarmStore>();
        services.AddSingleton<IHistoryStore, HistoryStore>();
        services.AddSingleton<IBackupService, BackupService>();
        services.AddSingleton<IReportTemplateStore, ReportTemplateStore>();
        services.AddSingleton<ICollectorStore>(sp => sp.GetRequiredService<CollectorStore>());
        services.AddSingleton<IConnectionStore>(sp => sp.GetRequiredService<CollectorStore>());
        services.AddSingleton<IBrandingStore>(sp =>
            ActivatorUtilities.CreateInstance<BrandingStore>(sp, Path.Combine(DataDirectory, "branding.json")));
        return services;
    }
}
