using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FactoryMonitor.Infrastructure.Database;

public sealed class MonitorDbContextFactory(string filePath) : IDbContextFactory<MonitorDbContext>
{
    private readonly DbContextOptions<MonitorDbContext> _options = new DbContextOptionsBuilder<MonitorDbContext>()
        .UseSqlite(ConnectionString(filePath)).UseSnakeCaseNamingConvention()
        .AddInterceptors(new PragmaInterceptor()).Options;

    public string FilePath { get; } = filePath;

    public MonitorDbContext CreateDbContext() => new(_options);

    public static string ConnectionString(string path) => new SqliteConnectionStringBuilder
    {
        DataSource = path, ForeignKeys = true, DefaultTimeout = 15,
    }.ConnectionString;

    /// <summary>WAL ile birlikte NORMAL: elektrik kesilirse dosya bozulmaz, en fazla son birkaç kayıt kaybolur.</summary>
    private sealed class PragmaInterceptor : DbConnectionInterceptor
    {
        private const string Sql = "pragma synchronous = normal";

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            using var c = connection.CreateCommand();
            c.CommandText = Sql;
            c.ExecuteNonQuery();
        }

        public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken ct = default)
        {
            await using var c = connection.CreateCommand();
            c.CommandText = Sql;
            await c.ExecuteNonQueryAsync(ct);
        }
    }
}

/// <summary>Yalnızca "dotnet ef migrations" komutu için.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<MonitorDbContext>
{
    public MonitorDbContext CreateDbContext(string[] args) => new MonitorDbContextFactory("design.db").CreateDbContext();
}
