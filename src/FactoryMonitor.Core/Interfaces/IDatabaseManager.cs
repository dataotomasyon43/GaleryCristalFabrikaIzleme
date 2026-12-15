namespace FactoryMonitor.Core.Interfaces;

public sealed record DatabaseSettings(string Host, int Port, string Database, string UserName, string Password)
{
    public static DatabaseSettings Default { get; } = new("localhost", 5432, "factory_monitor", "postgres", "");
}

public sealed record DatabaseResult(bool Success, string Message);

public interface IDatabaseSettingsStore
{
    DatabaseSettings Load();
    void Save(DatabaseSettings settings);
}

public interface IDatabaseManager
{
    Task<DatabaseResult> TestAsync(DatabaseSettings settings, CancellationToken ct = default);

    /// <summary>Şemayı günceller; veritabanı boşsa başlangıç yapılandırmasını yükler.</summary>
    Task<DatabaseResult> InitializeAsync(CancellationToken ct = default);
}
