using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class MappingRow(MetricInfo metric, string address, PlcTag? tag) : ObservableObject
{
    public MetricInfo Metric { get; } = metric;
    [ObservableProperty] public partial string Address { get; set; } = address;
    public string Format { get; } = (tag?.DataType ?? metric.DataType) == Core.Enums.TagDataType.Bool
        ? "bit" : $"× {EditorViewModel.Format(tag?.Scale ?? metric.Scale)} {tag?.Unit ?? metric.Unit}";
}

/// <summary>Bir makinenin merkezi PLC'deki enerji veya gaz adresleri. Tag'ler arka planda oluşturulur.</summary>
public sealed partial class MappingSettingsViewModel(ConfigurationService service, bool gas, ILogger<MappingSettingsViewModel> logger)
    : EditorViewModel(gas ? "Gaz sayaçları" : "Enerji kaynakları", logger)
{
    [ObservableProperty] public partial IReadOnlyList<Option<Machine?>> Owners { get; set; } = [];
    [ObservableProperty] public partial Option<Machine?>? Owner { get; set; }
    [ObservableProperty] public partial IReadOnlyList<MappingRow> Rows { get; set; } = [];

    public string Hint { get; } = gas
        ? "Merkezi PLC'deki gaz adresleri. Gaz sayacı olmayan makinede hepsini boş bırakın, ekranda gaz gösterilmez."
        : "Merkezi PLC'deki elektrik adresleri. Boş bırakılan ölçüm okunmaz.";

    public override Task ActivateAsync() => GuardAsync(async () =>
    {
        var id = Owner?.Value?.Id;
        var wasTotal = Owner is { Value: null };
        var machines = await Task.Run(() => service.Store.GetMachinesAsync());
        Owners = [.. machines.Select(m => new Option<Machine?>(m.Name, m)), new("Fabrika toplamı", null)];
        Owner = wasTotal ? Owners[^1] : Owners.FirstOrDefault(o => o.Value is { } m && m.Id == id) ?? Owners[0];
    });

    partial void OnOwnerChanged(Option<Machine?>? value)
    {
        Show(null);
        if (value is not null) _ = GuardAsync(() => LoadAsync(value));
    }

    private async Task LoadAsync(Option<Machine?> owner)
    {
        var machineId = owner.Value?.Id;
        var metrics = (gas, owner.Value) switch
        {
            (true, null) => MetricCatalog.GasTotals, (true, _) => MetricCatalog.Gas,
            (false, null) => MetricCatalog.EnergyTotals, _ => MetricCatalog.Energy,
        };
        IReadOnlyList<MappingRow> rows = gas
            ? await Task.Run(async () => { var m = await service.Store.GetGasMappingsAsync(machineId); return Build(x => m.FirstOrDefault(y => y.Metric == x.Gas)?.Tag); })
            : await Task.Run(async () => { var m = await service.Store.GetEnergyMappingsAsync(machineId); return Build(x => m.FirstOrDefault(y => y.Metric == x.Energy)?.Tag); });
        if (Owner == owner) Rows = rows;

        IReadOnlyList<MappingRow> Build(Func<MetricInfo, PlcTag?> tag) =>
            [.. metrics.Select(m => (m, t: tag(m))).Select(x => new MappingRow(x.m, x.t?.Address ?? "", x.t))];
    }

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        if (Owner is not { } owner) return;
        var inputs = Rows.Select(r => new MappingInput(r.Metric, r.Address)).ToList();
        if (await Task.Run(() => service.SaveMappingsAsync(owner.Value, gas, inputs)) is { } error) { Show(error, true); return; }
        await LoadAsync(owner);
        Show("Kaydedildi. Birkaç saniye içinde okunmaya başlar.");
    });
}
