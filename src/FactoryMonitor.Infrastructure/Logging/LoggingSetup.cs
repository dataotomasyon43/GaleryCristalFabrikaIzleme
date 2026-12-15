using System.Globalization;
using Serilog;
using Serilog.Events;

namespace FactoryMonitor.Infrastructure.Logging;

public static class LoggingSetup
{
    public static Serilog.ILogger CreateLogger(string fileName) => new LoggerConfiguration()
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
        .WriteTo.File(Path.Combine(InfrastructureServices.DataDirectory, "logs", fileName + "-.log"),
            rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30, formatProvider: CultureInfo.InvariantCulture)
        .CreateLogger();
}
