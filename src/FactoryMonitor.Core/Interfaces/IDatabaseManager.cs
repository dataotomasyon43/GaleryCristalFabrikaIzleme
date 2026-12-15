namespace FactoryMonitor.Core.Interfaces;

public sealed record DatabaseResult(bool Success, string Message);

public interface IDatabaseManager
{
    string FilePath { get; }

    /// <summary>Dosya yoksa oluşturur, şemayı günceller; boşsa başlangıç yapılandırmasını yükler.</summary>
    Task<DatabaseResult> InitializeAsync(CancellationToken ct = default);

    /// <summary>Veri toplama sürerken tutarlı bir kopya alır.</summary>
    Task BackupAsync(string targetPath, CancellationToken ct = default);
}
