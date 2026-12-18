using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Interfaces;

public interface IHomeLayoutStore
{
    /// <summary>Kayıt yoksa varsayılan düzen döner.</summary>
    Task<HomeLayout> LoadAsync(CancellationToken ct = default);
    Task SaveAsync(HomeLayout layout, CancellationToken ct = default);
}
