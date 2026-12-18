using System.Globalization;
using Serilog;
using Serilog.Events;

namespace FactoryMonitor.Infrastructure.Logging;

public static class LoggingSetup
{
    public const string AppLog = "app";
    public const string CollectorLog = "collector";

    public static string LogDirectory => Path.Combine(InfrastructureServices.DataDirectory, "logs");

    public static Serilog.ILogger CreateLogger(string fileName) => new LoggerConfiguration()
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
        .WriteTo.File(Path.Combine(LogDirectory, fileName + "-.log"),
            rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30, formatProvider: CultureInfo.InvariantCulture)
        .CreateLogger();
}
