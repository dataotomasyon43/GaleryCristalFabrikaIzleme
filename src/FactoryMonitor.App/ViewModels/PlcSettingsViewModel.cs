using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record RawInterpretation(string Label, string Value);

public sealed partial class PlcSettingsViewModel(
    IConnectionStore store, IValidator<PlcConnection> validator, ILogger<PlcSettingsViewModel> logger) : PageViewModel("PLC bağlantıları")
{
    private PlcConnection? _connection;

    [ObservableProperty] public partial string IpAddress { get; set; } = "";
    [ObservableProperty] public partial string Port { get; set; } = "502";
    [ObservableProperty] public partial string UnitId { get; set; } = "1";
    [ObservableProperty] public partial string TimeoutMs { get; set; } = "1500";
    [ObservableProperty] public partial bool IsEnabled { get; set; }
    [ObservableProperty] public partial bool IsSimulation { get; set; }
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsError { get; set; }

    [ObservableProperty] public partial string TestAddress { get; set; } = "D21000";
    [ObservableProperty] public partial string? TestMessage { get; set; }
    [ObservableProperty] public partial bool IsTestError { get; set; }
    [ObservableProperty] public partial IReadOnlyList<RawInterpretation> Interpretations { get; set; } = [];

    public override Task ActivateAsync() => GuardAsync(async () =>
    {
        _connection = await Task.Run(() => store.GetEnergyConnectionAsync());
        IsSimulation = await Task.Run(() => store.GetSimulationAsync());
        if (_connection is not { } c) return;
        (IpAddress, Port, UnitId, TimeoutMs) = (c.IpAddress ?? "", c.Port.ToString(), c.UnitId.ToString(), c.TimeoutMs.ToString());
        IsEnabled = c.IsEnabled;
        (Message, IsError) = (null, false);
    });

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        if (Apply(IsEnabled) is not { } error)
        {
            await Task.Run(() => store.SaveConnectionAsync(_connection!));
            await Task.Run(() => store.SetSimulationAsync(IsSimulation));
            (Message, IsError) = ("Kaydedildi. Birkaç saniye içinde uygulanır.", false);
        }
        else (Message, IsError) = (error, true);
    });

    /// <summary>Bağlantıyı kaydetmeden dener. Okumayı servis yapar; arayüz PLC'ye bağlanmaz.</summary>
    [RelayCommand]
    private async Task TestAsync()
    {
        Interpretations = [];
        var enabled = _connection?.IsEnabled ?? false;
        var error = Apply(enabled: true);
        if (_connection is { } c) c.IsEnabled = enabled;
        if (error is not null) { (TestMessage, IsTestError) = (error, true); return; }

        (TestMessage, IsTestError) = ("Okunuyor…", false);
        var request = new RawReadRequest(_connection!.IpAddress!, _connection.Port, _connection.UnitId, _connection.Family,
            _connection.TimeoutMs, TestAddress.Trim());
        try
        {
            var result = await Task.Run(() => store.ReadRawAsync(request, TimeSpan.FromMilliseconds(request.TimeoutMs * 2 + 5000)));
            if (result is null) (TestMessage, IsTestError) = ("Veri toplama yanıt vermedi. Üstteki Veri toplama göstergesini kontrol edin.", true);
            else if (!result.Success) (TestMessage, IsTestError) = (result.Error, true);
            else
            {
                (TestMessage, IsTestError) = ("PLC yanıt verdi. HMI'daki değerle eşleşen satır doğru biçimdir.", false);
                Interpretations = Interpret(result);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Deneme okuması yapılamadı");
            (TestMessage, IsTestError) = ("Veritabanına ulaşılamadı.", true);
        }
    }

    internal static IReadOnlyList<RawInterpretation> Interpret(RawReadResult r)
    {
        if (r.IsBit) return [new("Bit", r.Registers[0] == 1 ? "1 (açık)" : "0 (kapalı)")];
        var (a, b) = (r.Registers[0], r.Registers[1]);
        int low = b << 16 | a, high = a << 16 | b;
        return
        [
            new("Ham word'ler", $"{a}  |  {b}"),
            new("32 bit, düşük word önce (varsayılan)", low.ToString("N0")),
            new("   × 0,001 (kWh)", (low * 0.001).ToString("N3")),
            new("   × 0,1 (gaz, akım, gerilim)", (low * 0.1).ToString("N1")),
            new("32 bit, yüksek word önce", high.ToString("N0")),
            new("16 bit işaretli", ((short)a).ToString("N0")),
            new("FLOAT, düşük word önce", BitConverter.Int32BitsToSingle(low).ToString("G7")),
        ];
    }

    /// <summary>Formu doğrulayıp bağlantıya yazar; hata varsa metnini döndürür.</summary>
    private string? Apply(bool enabled)
    {
        if (_connection is not { } c) return "Bağlantı tanımı okunamadı. Veritabanını kontrol edin.";
        if (!byte.TryParse(UnitId, out var unit)) return "Unit ID 0 ile 255 arasında olmalıdır.";
        c.IpAddress = string.IsNullOrWhiteSpace(IpAddress) ? null : IpAddress.Trim();
        c.Port = int.TryParse(Port, out var p) ? p : 0;
        c.TimeoutMs = int.TryParse(TimeoutMs, out var t) ? t : 0;
        (c.UnitId, c.IsEnabled) = (unit, enabled);
        return validator.Validate(c) is { IsValid: false } r ? r.Errors[0].ErrorMessage : null;
    }

    private async Task GuardAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex)
        {
            logger.LogError(ex, "PLC ayarı işlenemedi");
            (Message, IsError) = ("Veritabanına ulaşılamadı.", true);
        }
    }
}
