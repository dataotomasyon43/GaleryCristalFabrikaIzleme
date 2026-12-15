using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record RawInterpretation(string Label, string Value);

public sealed partial class PlcSettingsViewModel(ConfigurationService service, IConnectionStore remote, ILogger<PlcSettingsViewModel> logger)
    : EditorViewModel("PLC bağlantıları", logger)
{
    private bool _loading;

    [ObservableProperty] public partial IReadOnlyList<PlcConnection> Connections { get; set; } = [];
    [ObservableProperty] public partial PlcConnection? Selected { get; set; }
    [ObservableProperty] public partial bool IsMachineConnection { get; set; }
    [ObservableProperty] public partial bool CanDelete { get; set; }

    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<Machine> Machines { get; set; } = [];
    [ObservableProperty] public partial Machine? Machine { get; set; }
    [ObservableProperty] public partial Option<PlcFamily> Family { get; set; } = FamilyOptions[0];
    [ObservableProperty] public partial string IpAddress { get; set; } = "";
    [ObservableProperty] public partial string Port { get; set; } = "502";
    [ObservableProperty] public partial string UnitId { get; set; } = "1";
    [ObservableProperty] public partial string TimeoutMs { get; set; } = "1500";
    [ObservableProperty] public partial bool IsEnabled { get; set; }

    [ObservableProperty] public partial bool IsSimulation { get; set; }
    [ObservableProperty] public partial string TestAddress { get; set; } = "D21000";
    [ObservableProperty] public partial string? TestMessage { get; set; }
    [ObservableProperty] public partial bool IsTestError { get; set; }
    [ObservableProperty] public partial IReadOnlyList<RawInterpretation> Interpretations { get; set; } = [];

    private static readonly Option<PlcFamily>[] FamilyOptions =
    [
        new("Delta AS serisi", PlcFamily.DeltaAs), new("Delta DVP serisi", PlcFamily.DeltaDvp), new("Diğer (Modbus adresiyle)", PlcFamily.GenericModbus),
    ];
    public IReadOnlyList<Option<PlcFamily>> Families => FamilyOptions;

    public string AddressHint => Family.Value switch
    {
        PlcFamily.DeltaAs => "Örnek adresler: D21000, M0, X0.4",
        PlcFamily.DeltaDvp => "Örnek adresler: D500, M100, X10",
        _ => "Örnek adresler: HR100 (holding), IR100 (input), C10 (coil), DI10. Sıfırdan başlar.",
    };

    partial void OnFamilyChanged(Option<PlcFamily> value) => OnPropertyChanged(nameof(AddressHint));

    public override Task ActivateAsync() => GuardAsync(() => ReloadAsync(Selected?.Id));

    private async Task ReloadAsync(int? select)
    {
        var (connections, machines, simulation) = await Task.Run(async () =>
            (await service.Store.GetConnectionsAsync(), await service.Store.GetMachinesAsync(), await remote.GetSimulationAsync()));
        _loading = true;
        (Connections, Machines, IsSimulation) = (connections, machines, simulation);
        _loading = false;
        Selected = connections.FirstOrDefault(c => c.Id == select) ?? connections.FirstOrDefault();
    }

    partial void OnSelectedChanged(PlcConnection? value)
    {
        if (value is not null) Load(value);
    }

    private void Load(PlcConnection c)
    {
        IsMachineConnection = c.Role == ConnectionRole.Machine;
        CanDelete = IsMachineConnection && c.Id != 0;
        (Name, IpAddress, Port, UnitId, TimeoutMs, IsEnabled) =
            (c.Name, c.IpAddress ?? "", c.Port.ToString(), c.UnitId.ToString(), c.TimeoutMs.ToString(), c.IsEnabled);
        Machine = Machines.FirstOrDefault(m => m.Id == c.MachineId);
        Family = FamilyOptions.First(f => f.Value == c.Family);
        TestAddress = IsMachineConnection ? "D0" : "D21000";
        (TestMessage, Interpretations, IsConfirmingDelete) = (null, [], false);
        Show(null);
    }

    partial void OnMachineChanged(Machine? value)
    {
        if (Selected is null && value is not null && (Name.Length == 0 || Name.EndsWith(" PLC", StringComparison.Ordinal))) Name = value.Name + " PLC";
    }

    [RelayCommand]
    private void New()
    {
        Selected = null;
        Load(new PlcConnection { Name = "", Role = ConnectionRole.Machine, Family = PlcFamily.DeltaDvp });
    }

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        if (Draft(IsEnabled) is not { } c) return;
        var isNew = c.Id == 0;
        if (await Task.Run(() => service.SaveConnectionAsync(c)) is { } error) { Show(error, true); return; }
        await ReloadAsync(c.Id);
        Show(isNew ? "Bağlantı eklendi. Okunacak adresleri Tag yönetimi ekranından girin." : "Kaydedildi. Birkaç saniye içinde uygulanır.");
    });

    [RelayCommand]
    private Task DeleteAsync() => GuardAsync(async () =>
    {
        if (Selected is not { } c) return;
        if (!IsConfirmingDelete) { IsConfirmingDelete = true; Show("Bağlantı ve tag'leri silinecek. Onaylamak için tekrar basın.", true); return; }
        IsConfirmingDelete = false;
        if (!await Task.Run(() => service.Store.DeleteConnectionAsync(c.Id)))
        {
            Show("Bu PLC'nin geçmiş kaydı var, silinemez. Veri okumayı kapatabilirsiniz.", true);
            return;
        }
        Selected = null;
        await ReloadAsync(null);
        Show($"\"{c.Name}\" silindi.");
    });

    partial void OnIsSimulationChanged(bool value)
    {
        if (!_loading) _ = GuardAsync(() => Task.Run(() => remote.SetSimulationAsync(value)));
    }

    /// <summary>Bağlantıyı kaydetmeden dener. Okumayı toplayıcı yapar; arayüz PLC'ye bağlanmaz.</summary>
    [RelayCommand]
    private Task TestAsync() => GuardAsync(async () =>
    {
        Interpretations = [];
        if (Draft(enabled: true) is not { } c) return;
        if (string.IsNullOrEmpty(c.IpAddress)) { (TestMessage, IsTestError) = ("Önce IP adresini girin.", true); return; }
        (TestMessage, IsTestError) = ("Okunuyor…", false);
        var (result, error) = await remote.TestAsync(c, TestAddress, 2);
        (TestMessage, IsTestError) = (error ?? "PLC yanıt verdi. HMI'daki değerle eşleşen satır doğru biçimdir.", error is not null);
        if (result is not null) Interpretations = Interpret(result);
    });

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

    private PlcConnection? Draft(bool enabled)
    {
        if (!byte.TryParse(UnitId, out var unit)) { Show("Unit ID 0 ile 255 arasında olmalıdır.", true); return null; }
        return new PlcConnection
        {
            Id = Selected?.Id ?? 0, Name = Name.Trim(), Role = Selected?.Role ?? ConnectionRole.Machine,
            MachineId = IsMachineConnection ? Machine?.Id : null, Family = Family.Value, Protocol = PlcProtocol.ModbusTcp,
            IpAddress = string.IsNullOrWhiteSpace(IpAddress) ? null : IpAddress.Trim(), Port = int.TryParse(Port, out var p) ? p : 0, UnitId = unit,
            TimeoutMs = int.TryParse(TimeoutMs, out var t) ? t : 0, ReconnectDelayMs = Selected?.ReconnectDelayMs ?? 5000, IsEnabled = enabled,
        };
    }
}

internal static class RemoteReadExtensions
{
    public static async Task<(RawReadResult? Result, string? Error)> TestAsync(this IConnectionStore store, PlcConnection c, string address, int count)
    {
        var request = new RawReadRequest(c.IpAddress!, c.Port, c.UnitId, c.Family, c.TimeoutMs, address.Trim(), count);
        var result = await Task.Run(() => store.ReadRawAsync(request, TimeSpan.FromMilliseconds(Math.Max(request.TimeoutMs, 0) * 2 + 5000)));
        return result switch
        {
            null => (null, "Veri toplama yanıt vermedi. Üstteki Veri toplama göstergesini kontrol edin."),
            { Success: false } => (null, result.Error),
            _ => (result, null),
        };
    }
}
