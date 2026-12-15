using FactoryMonitor.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace FactoryMonitor.Infrastructure.Database;

/// <summary>Her çağrıda güncel ayarları okur; bağlantı bilgisi değişince uygulamayı yeniden başlatmak gerekmez.</summary>
public sealed class MonitorDbContextFactory(IDatabaseSettingsStore settings) : IDbContextFactory<MonitorDbContext>
{
    public MonitorDbContext CreateDbContext() => Create(BuildConnectionString(settings.Load()));

    public static MonitorDbContext Create(string connectionString) => new(
        new DbContextOptionsBuilder<MonitorDbContext>()
            .UseNpgsql(connectionString).UseSnakeCaseNamingConvention().Options);

    public static string BuildConnectionString(DatabaseSettings s) => new NpgsqlConnectionStringBuilder
    {
        Host = s.Host, Port = s.Port, Database = s.Database, Username = s.UserName, Password = s.Password,
        Timeout = 5, CommandTimeout = 30, ApplicationName = "MYG Factory Monitor",
    }.ConnectionString;
}

/// <summary>Yalnızca "dotnet ef migrations" komutu için.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<MonitorDbContext>
{
    public MonitorDbContext CreateDbContext(string[] args) =>
        MonitorDbContextFactory.Create("Host=localhost;Database=factory_monitor_design");
}
