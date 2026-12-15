using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure.Configuration;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using FactoryMonitor.Infrastructure.Updates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FactoryMonitor.Infrastructure;

public static class InfrastructureServices
{
    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "MYG", "FactoryMonitor");

    public static IServiceCollection AddFactoryMonitorInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IDatabaseSettingsStore>(sp =>
            ActivatorUtilities.CreateInstance<DatabaseSettingsStore>(sp, Path.Combine(DataDirectory, "database.json")));
        services.AddSingleton<IDbContextFactory<MonitorDbContext>, MonitorDbContextFactory>();
        services.AddSingleton<ConfigurationSeeder>();
        services.AddSingleton<IDatabaseManager, DatabaseManager>();
        services.AddSingleton<MonitorStore>();
        services.AddSingleton<IMonitorStore>(sp => sp.GetRequiredService<MonitorStore>());
        services.AddSingleton<ICollectorHeartbeat>(sp => sp.GetRequiredService<MonitorStore>());
        services.AddSingleton<IUpdateChannel>(new UpdateChannel(Path.Combine(DataDirectory, "update")));
        services.AddSingleton<CollectorStore>();
        services.AddSingleton<ICollectorStore>(sp => sp.GetRequiredService<CollectorStore>());
        services.AddSingleton<IConnectionStore>(sp => sp.GetRequiredService<CollectorStore>());
        services.AddSingleton<IBrandingStore>(sp =>
            ActivatorUtilities.CreateInstance<BrandingStore>(sp, Path.Combine(DataDirectory, "branding.json")));
        return services;
    }
}
