using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record ValueFormat(string Label, TagDataType DataType, WordOrder WordOrder);

/// <summary>Bir ölçümün hangi PLC'den, hangi adresten ve nasıl okunacağı.</summary>
public sealed partial class MappingRow : ObservableObject
{
    public MetricInfo Metric { get; }
    public IReadOnlyList<PlcConnection> Sources { get; }
    public bool IsNumber { get; }
    public string? Unit { get; }
    [ObservableProperty] public partial PlcConnection? Source { get; set; }
    [ObservableProperty] public partial string Address { get; set; }
    [ObservableProperty] public partial IReadOnlyList<ValueFormat> Formats { get; set; } = [];
    [ObservableProperty] public partial ValueFormat? Format { get; set; }
    [ObservableProperty] public partial string Scale { get; set; }

    public MappingRow(MetricInfo metric, IReadOnlyList<PlcConnection> sources, PlcTag? tag)
    {
        (Metric, Sources, Unit) = (metric, sources, tag?.Unit ?? metric.Unit);
        IsNumber = metric.DataType != TagDataType.Bool;
        Address = "";
        Scale = EditorViewModel.Format(tag?.Scale ?? metric.Scale);
        Source = sources.FirstOrDefault(c => tag is null ? c.Role == ConnectionRole.Energy : c.Id == tag.ConnectionId);
        if (tag is null) return;
        Address = tag.Address;
        Scale = EditorViewModel.Format(tag.Scale);
        Select(tag.DataType, tag.WordOrder);
    }

    partial void OnSourceChanged(PlcConnection? value)
    {
        if (value is null) return;
        Formats = !IsNumber ? [new("Bit", TagDataType.Bool, WordOrder.LowWordFirst)]
            : [.. TagOptions.Types(value.Family).Where(t => t.Value != TagDataType.Bool).SelectMany(t => Variants(t, value.Family))];
        // Merkezi PLC tam sayı ve ölçek kullanır; diğer cihazlarda genellikle gerçek sayı bulunur.
        var central = value.Role == ConnectionRole.Energy;
        Select(!IsNumber || central ? Metric.DataType : TagDataType.Float32, WordOrder.LowWordFirst);
        Scale = central ? EditorViewModel.Format(Metric.Scale) : "1";
        OnAddressChanged(Address);
    }

    partial void OnAddressChanged(string value)
    {
        if (Source is { } s && Format is { } f && IsNumber && TagOptions.Suggest(s.Family, value, f.DataType) is var type && type != f.DataType)
            Select(type, f.WordOrder);
    }

    private void Select(TagDataType type, WordOrder order) =>
        Format = Formats.FirstOrDefault(f => f.DataType == type && f.WordOrder == order) ?? Formats.FirstOrDefault(f => f.DataType == type) ?? Formats[0];

    private static IEnumerable<ValueFormat> Variants(Option<TagDataType> type, PlcFamily family)
    {
        var order = family == PlcFamily.SiemensS7 ? WordOrder.HighWordFirst : WordOrder.LowWordFirst;
        yield return new(type.Label, type.Value, order);
        if (order == WordOrder.LowWordFirst && type.Value is not (TagDataType.Int16 or TagDataType.UInt16))
            yield return new(type.Label + ", yüksek word önce", type.Value, WordOrder.HighWordFirst);
    }
}

/// <summary>Bir makinenin enerji veya gaz ölçümlerinin okunduğu adresler. Tag'ler arka planda oluşturulur.</summary>
public sealed partial class MappingSettingsViewModel(ConfigurationService service, bool gas, ILogger<MappingSettingsViewModel> logger)
    : EditorViewModel(gas ? "Gaz sayaçları" : "Enerji kaynakları", logger)
{
    [ObservableProperty] public partial IReadOnlyList<Option<Machine?>> Owners { get; set; } = [];
    [ObservableProperty] public partial Option<Machine?>? Owner { get; set; }
    [ObservableProperty] public partial IReadOnlyList<MappingRow> Rows { get; set; } = [];

    public string Hint { get; } = gas
        ? "Her ölçümün hangi PLC'den ve adresten okunacağı. Gaz sayacı olmayan makinede hepsini boş bırakın, ekranda gaz gösterilmez."
        : "Her ölçümün hangi PLC'den ve adresten okunacağı. Adresi boş bırakılan ölçüm okunmaz.";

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
        var connections = await Task.Run(() => service.Store.GetConnectionsAsync());
        IReadOnlyList<MappingRow> rows = gas
            ? await Task.Run(async () => { var m = await service.Store.GetGasMappingsAsync(machineId); return Build(x => m.FirstOrDefault(y => y.Metric == x.Gas)?.Tag); })
            : await Task.Run(async () => { var m = await service.Store.GetEnergyMappingsAsync(machineId); return Build(x => m.FirstOrDefault(y => y.Metric == x.Energy)?.Tag); });
        if (Owner == owner) Rows = rows;

        IReadOnlyList<MappingRow> Build(Func<MetricInfo, PlcTag?> tag) =>
            [.. metrics.Select(m => (m, t: tag(m))).Select(x => new MappingRow(x.m, Sources(x.t), x.t))];

        // Merkezi PLC ve makinenin kendi bağlantıları. Fabrika toplamı her bağlantıdan okunabilir.
        IReadOnlyList<PlcConnection> Sources(PlcTag? t) =>
            [.. connections.Where(c => machineId is null || c.Role == ConnectionRole.Energy || c.MachineId == machineId || c.Id == t?.ConnectionId)];
    }

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        if (Owner is not { } owner) return;
        var inputs = new List<MappingInput>();
        foreach (var r in Rows)
        {
            if (!TryNumber(r.Scale, out var scale)) { Show($"{r.Metric.Label}: ölçek sayı olmalıdır, örneğin 0,1.", true); return; }
            inputs.Add(new MappingInput(r.Metric, r.Address, r.Source?.Id, r.Format?.DataType, scale, r.Format?.WordOrder ?? WordOrder.LowWordFirst));
        }
        if (await Task.Run(() => service.SaveMappingsAsync(owner.Value, gas, inputs)) is { } error) { Show(error, true); return; }
        await LoadAsync(owner);
        Show("Kaydedildi. Birkaç saniye içinde okunmaya başlar.");
    });
}
