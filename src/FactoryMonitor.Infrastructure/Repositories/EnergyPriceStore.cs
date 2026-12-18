using System.Globalization;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

/// <summary>Birim fiyatlar SystemSettings içinde tutulur; boş değer "fiyat yok" demektir.</summary>
public sealed class EnergyPriceStore(IDbContextFactory<MonitorDbContext> factory) : IEnergyPriceStore
{
    private const string ElectricityKey = "price.electricityPerKwh", GasKey = "price.gasPerM3", CurrencyKey = "price.currency";

    public async Task<EnergyPrices> LoadAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var s = await db.SystemSettings.AsNoTracking().Where(x => x.Key == ElectricityKey || x.Key == GasKey || x.Key == CurrencyKey)
            .ToDictionaryAsync(x => x.Key, x => x.Value, ct);
        var currency = s.GetValueOrDefault(CurrencyKey)?.Trim();
        return new EnergyPrices(Parse(s.GetValueOrDefault(ElectricityKey)), Parse(s.GetValueOrDefault(GasKey)),
            string.IsNullOrEmpty(currency) ? EnergyPrices.DefaultCurrency : currency);
    }

    public async Task SaveAsync(EnergyPrices p, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.SetSettingAsync(ElectricityKey, Format(p.ElectricityPerKwh), ct);
        await db.SetSettingAsync(GasKey, Format(p.GasPerM3), ct);
        await db.SetSettingAsync(CurrencyKey, string.IsNullOrWhiteSpace(p.Currency) ? EnergyPrices.DefaultCurrency : p.Currency.Trim(), ct);
        await db.SaveChangesAsync(ct);
    }

    private static string Format(double? v) => v is > 0 ? v.Value.ToString("R", CultureInfo.InvariantCulture) : "";

    private static double? Parse(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : null;
}
