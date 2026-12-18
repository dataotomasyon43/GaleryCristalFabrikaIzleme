using FactoryMonitor.Application;
using FactoryMonitor.Background;
using FactoryMonitor.Communication.Drivers;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Infrastructure;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Logging;
using Serilog;

Log.Logger = LoggingSetup.CreateLogger(LoggingSetup.CollectorLog);
// Aynı veriyi iki toplayıcı yazmasın: ikinci kopya sessizce kapanır.
using var single = FileLock.TryAcquire(Path.Combine(InfrastructureServices.DataDirectory, "collector.lock"));
if (single is null) return;

try
{
    var builder = Host.CreateApplicationBuilder(args);
    builder.Services.AddWindowsService(o => o.ServiceName = "Galery Cristal Fabrika Izleme Toplayici");
    builder.Services.AddSerilog();
    builder.Services.AddFactoryMonitorInfrastructure();
    builder.Services.AddFactoryMonitorApplication();
    builder.Services.AddSingleton<IPlcReaderFactory, PlcReaderFactory>();
    builder.Services.AddSingleton<DatabaseReadiness>();
    builder.Services.AddHostedService<HeartbeatWorker>();
    builder.Services.AddHostedService<CollectorWorker>();
    builder.Services.AddHostedService<RawReadWorker>();
    builder.Services.AddHostedService<HistoryWorker>();
    builder.Services.AddHostedService<MachineEventWorker>();
    builder.Services.AddHostedService<AlarmWorker>();
    builder.Services.AddHostedService<BackupWorker>();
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
