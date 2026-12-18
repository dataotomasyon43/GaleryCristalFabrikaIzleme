using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Interfaces;

public interface IEnergyPriceStore
{
    Task<EnergyPrices> LoadAsync(CancellationToken ct = default);
    Task SaveAsync(EnergyPrices prices, CancellationToken ct = default);
}
