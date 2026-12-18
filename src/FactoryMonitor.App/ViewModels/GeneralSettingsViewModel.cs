using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

/// <summary>Ekrandaki bir vardiya satırı. Saatler metin olarak tutulur; kaydetmede HH:mm olarak çözülür.</summary>
public sealed partial class ShiftRow(int id) : ObservableObject
{
    public int Id { get; } = id;
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Start { get; set; } = "";
    [ObservableProperty] public partial string End { get; set; } = "";
}

public sealed partial class GeneralSettingsViewModel(IConfigurationStore config, IEnergyPriceStore prices, ILogger<GeneralSettingsViewModel> logger)
    : EditorViewModel("Genel ayarlar", logger)
{
    public ObservableCollection<ShiftRow> Shifts { get; } = [];

    [ObservableProperty] public partial string ElectricityPrice { get; set; } = "";
    [ObservableProperty] public partial string GasPrice { get; set; } = "";
    [ObservableProperty] public partial string Currency { get; set; } = EnergyPrices.DefaultCurrency;

    public override Task ActivateAsync() => GuardAsync(ReloadAsync);

    private async Task ReloadAsync()
    {
        var current = await Task.Run(() => prices.LoadAsync());
        (ElectricityPrice, GasPrice, Currency) = (PriceText(current.ElectricityPerKwh), PriceText(current.GasPerM3), current.Currency);
        var shifts = await Task.Run(() => config.GetShiftsAsync());
        Shifts.Clear();
        foreach (var s in shifts)
            Shifts.Add(new ShiftRow(s.Id) { Name = s.Name, Start = Clock(s.StartTime), End = Clock(s.EndTime) });
        Show(null);
    }

    [RelayCommand]
    private void AddShift()
    {
        Shifts.Add(new ShiftRow(0));
        Show(null);
    }

    /// <summary>Kaydedilmiş vardiya veritabanından silinmez (üretim kayıtları ona bağlı); yalnızca kaydedilmemiş satır kaldırılır.</summary>
    [RelayCommand]
    private void RemoveShift(ShiftRow? row)
    {
        if (row is null) return;
        if (row.Id != 0) { Show("Kayıtlı vardiya silinemez. Adını ve saatlerini değiştirebilirsiniz.", true); return; }
        Shifts.Remove(row);
        Show(null);
    }

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        var list = new List<ShiftDefinition>();
        foreach (var row in Shifts)
        {
            if (!TryClock(row.Start, out var start) || !TryClock(row.End, out var end))
            {
                Show($"\"{row.Name.Trim()}\" için saatler SS:DD biçiminde olmalı (örn. 06:00).", true);
                return;
            }
            list.Add(new ShiftDefinition { Id = row.Id, Name = row.Name.Trim(), StartTime = start, EndTime = end });
        }
        if (ShiftSchedule.Validate(list) is { } error) { Show(error, true); return; }
        if (!TryPrice(ElectricityPrice, out var electricity)) { Show("Elektrik birim fiyatı geçerli bir sayı olmalı (boş bırakılabilir).", true); return; }
        if (!TryPrice(GasPrice, out var gas)) { Show("Gaz birim fiyatı geçerli bir sayı olmalı (boş bırakılabilir).", true); return; }
        var currency = string.IsNullOrWhiteSpace(Currency) ? EnergyPrices.DefaultCurrency : Currency.Trim();

        await Task.Run(async () =>
        {
            foreach (var shift in list) await config.SaveAsync(shift);
            await prices.SaveAsync(new EnergyPrices(electricity, gas, currency));
        });
        await ReloadAsync();
        Show("Kaydedildi.");
    });

    private static string PriceText(double? price) => price is > 0 ? price.Value.ToString("0.####", CultureInfo.CurrentCulture) : "";

    /// <summary>Boş metin geçerlidir (fiyat yok). Virgül ve nokta ondalık ayracı olarak kabul edilir.</summary>
    private static bool TryPrice(string? text, out double? price)
    {
        price = null;
        var t = text?.Trim().Replace(',', '.');
        if (string.IsNullOrEmpty(t)) return true;
        if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || !double.IsFinite(v) || v < 0) return false;
        price = v > 0 ? v : null;
        return true;
    }

    private static bool TryClock(string? text, out TimeOnly time) =>
        TimeOnly.TryParseExact(text?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static string Clock(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);
}
