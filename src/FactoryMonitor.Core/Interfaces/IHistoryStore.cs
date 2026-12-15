namespace FactoryMonitor.Core.Interfaces;

/// <summary>Dakikalık geçmiş örneklerinin yazılması ve eskilerin silinmesi. Yalnızca toplayıcı kullanır.</summary>
public interface IHistoryStore
{
    /// <summary>
    /// Anlık değerlerden o dakikanın örneklerini yazar. Aynı dakika için var olan satırlar atlanır.
    /// Eski veya geçersiz değer sayı olarak yazılmaz; boş değer ve gerçek kaliteyle yazılır.
    /// </summary>
    Task WriteSamplesAsync(DateTime minuteUtc, CancellationToken ct = default);

    /// <summary>Tag örnekleri ile enerji/gaz örnekleri için saklama süreleri farklı olduğundan iki ayrı sınır alır.</summary>
    Task DeleteOldAsync(DateTime tagSamplesBeforeUtc, DateTime energyGasSamplesBeforeUtc, CancellationToken ct = default);
}
