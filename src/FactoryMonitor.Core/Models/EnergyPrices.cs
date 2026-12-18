using System.Globalization;

namespace FactoryMonitor.Core.Models;

/// <summary>Güncel birim fiyatlar. Fiyat geçmişi tutulmaz; boş veya 0 fiyat "maliyet gösterilmez" demektir.</summary>
public sealed record EnergyPrices(double? ElectricityPerKwh, double? GasPerM3, string Currency)
{
    public const string DefaultCurrency = "TL";

    public static EnergyPrices None { get; } = new(null, null, DefaultCurrency);

    public bool HasElectricity => EnergyCost.IsUsable(ElectricityPerKwh);
    public bool HasGas => EnergyCost.IsUsable(GasPerM3);
    public bool HasAny => HasElectricity || HasGas;
}

public static class EnergyCost
{
    public static bool IsUsable(double? price) => price is > 0 && double.IsFinite(price.Value);

    /// <summary>Tüketim × birim fiyat. Tüketim yoksa veya fiyat boş/0 ise null.</summary>
    public static double? Compute(double? consumption, double? price) =>
        consumption is { } c && double.IsFinite(c) && IsUsable(price) ? c * price!.Value : null;

    /// <summary>Elektrik ve gaz maliyetinin toplamı; ikisi de yoksa null, biri varsa onu verir.</summary>
    public static double? Total(double? electricity, double? gas) =>
        electricity is null && gas is null ? null : (electricity ?? 0) + (gas ?? 0);

    public static string Format(double? cost, string currency) =>
        cost is { } v ? $"{v.ToString("N2", CultureInfo.CurrentCulture)} {currency}" : "–";
}
