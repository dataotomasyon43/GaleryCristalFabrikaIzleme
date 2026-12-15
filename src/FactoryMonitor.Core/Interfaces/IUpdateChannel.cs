using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Interfaces;

/// <summary>Aynı bilgisayardaki arayüz ile servis arasındaki güncelleme haberleşmesi. Veritabanı gerektirmez.</summary>
public interface IUpdateChannel
{
    UpdateState ReadState();
    void WriteState(UpdateState state);
    UpdateSettings ReadSettings();
    void WriteSettings(UpdateSettings settings);
    void Send(UpdateRequest request);
    UpdateRequest? Take();
}

public interface IReleaseSource
{
    /// <summary>Yayınlanmış sürüm yoksa null döner.</summary>
    Task<ReleaseInfo?> GetLatestAsync(CancellationToken ct);
    /// <summary>İndirir ve SHA-256 özetini doğrular; uyuşmazsa dosyayı siler ve hata verir.</summary>
    Task DownloadAsync(ReleaseInfo release, string path, CancellationToken ct);
}

/// <summary>Aynı veritabanını kullanan servislerden yalnızca birinin PLC okumasını sağlar.</summary>
public interface ICollectorLease : IAsyncDisposable
{
    Task<bool> HoldAsync(CancellationToken ct);
}
