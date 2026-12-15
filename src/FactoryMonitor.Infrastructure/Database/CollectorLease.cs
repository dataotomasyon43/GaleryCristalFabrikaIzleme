using FactoryMonitor.Core.Interfaces;
using Npgsql;

namespace FactoryMonitor.Infrastructure.Database;

/// <summary>PostgreSQL oturum kilidi. Kilidi tutan servis kapanırsa kilit kendiliğinden serbest kalır.</summary>
public sealed class CollectorLease(IDatabaseSettingsStore settings) : ICollectorLease
{
    private const long LockId = 0x4D59_4743;
    private NpgsqlConnection? _connection;

    public async Task<bool> HoldAsync(CancellationToken ct)
    {
        if (_connection is not null)
        {
            try
            {
                await ExecuteAsync("select true", ct);
                return true;
            }
            catch (Exception) when (!ct.IsCancellationRequested) { await DisposeAsync(); }
        }
        // Havuz kapalı: bağlantı kapanınca oturum, dolayısıyla kilit de gerçekten biter.
        var cs = new NpgsqlConnectionStringBuilder(MonitorDbContextFactory.BuildConnectionString(settings.Load())) { Pooling = false };
        _connection = new NpgsqlConnection(cs.ConnectionString);
        try
        {
            await _connection.OpenAsync(ct);
            if (await ExecuteAsync($"select pg_try_advisory_lock({LockId})", ct)) return true;
        }
        catch (NpgsqlException) { }
        await DisposeAsync();
        return false;
    }

    private async Task<bool> ExecuteAsync(string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, _connection);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is null) return;
        await _connection.DisposeAsync();
        _connection = null;
    }
}
