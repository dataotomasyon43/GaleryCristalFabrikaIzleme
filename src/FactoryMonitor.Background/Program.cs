using FactoryMonitor.Background;
using FactoryMonitor.Communication.Drivers;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Updates;
using FactoryMonitor.Infrastructure.Logging;
using Serilog;

Log.Logger = LoggingSetup.CreateLogger("collector");
try
{
    var builder = Host.CreateApplicationBuilder(args);
    builder.Services.AddWindowsService(o => o.ServiceName = "MYG Factory Monitor Collector");
    builder.Services.AddSerilog();
    builder.Services.AddFactoryMonitorInfrastructure();
    builder.Services.AddSingleton<IPlcReaderFactory, PlcReaderFactory>();
    builder.Services.AddSingleton<DatabaseReadiness>();
    builder.Services.AddHostedService<HeartbeatWorker>();
    builder.Services.AddHostedService<CollectorWorker>();
    builder.Services.AddHostedService<RawReadWorker>();
    builder.Services.AddSingleton<ICollectorLease, CollectorLease>();
    builder.Services.AddSingleton<IReleaseSource>(_ =>
        new GitHubReleaseSource(GitHubReleaseSource.CreateClient(), GitHubReleaseSource.LatestReleaseUrl));
    builder.Services.AddHostedService<UpdateWorker>();
    builder.Build().Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Servis beklenmedik şekilde durdu");
    throw;
}
finally
{
    Log.CloseAndFlush();
}
