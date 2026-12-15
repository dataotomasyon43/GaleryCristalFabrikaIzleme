using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Interfaces;

public interface IBrandingStore
{
    /// <summary>Bu bilgisayardaki son kopya. Veritabanı kapalıyken de doğru marka görünür.</summary>
    Branding LoadCached();
    Task<Branding> LoadAsync(CancellationToken ct = default);
    Task SaveAsync(Branding branding, CancellationToken ct = default);
}
