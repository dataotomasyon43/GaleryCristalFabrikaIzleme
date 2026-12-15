using FactoryMonitor.Application.Screens;
using FactoryMonitor.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FactoryMonitor.Application;

public static class ApplicationServices
{
    public static IServiceCollection AddFactoryMonitorApplication(this IServiceCollection services)
    {
        ValidatorOptions.Global.LanguageManager.Culture = new("tr");
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IDashboardService, DashboardService>();
        services.AddSingleton<ConfigurationService>();
        services.AddSingleton<TrendHistory>();
        services.AddSingleton<History.ConsumptionService>();
        services.AddSingleton<ScreenService>();
        foreach (var v in AssemblyScanner.FindValidatorsInAssembly(typeof(ApplicationServices).Assembly))
            services.AddSingleton(v.InterfaceType, v.ValidatorType);
        return services;
    }
}
