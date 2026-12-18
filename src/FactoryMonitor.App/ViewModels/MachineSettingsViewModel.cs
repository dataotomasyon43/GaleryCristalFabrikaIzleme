using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class MachineSettingsViewModel(ConfigurationService service, ILogger<MachineSettingsViewModel> logger)
    : EditorViewModel("Makine yönetimi", logger)
{
    private static readonly Option<int?> CurrentBased = new("Akımdan belirlensin (enerji PLC)", null);
    private static readonly Option<int?> NoProduction = new("Tanımlı değil", null);

    [ObservableProperty] public partial IReadOnlyList<Machine> Machines { get; set; } = [];
    [ObservableProperty] public partial Machine? Selected { get; set; }
    [ObservableProperty] public partial bool IsNew { get; set; }
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Code { get; set; } = "";
    [ObservableProperty] public partial string Category { get; set; } = "";
    [ObservableProperty] public partial string Description { get; set; } = "";
    [ObservableProperty] public partial string Icon { get; set; } = "Cog";
    [ObservableProperty] public partial bool IsActive { get; set; } = true;
    [ObservableProperty] public partial IReadOnlyList<Option<int?>> RunningTags { get; set; } = [CurrentBased];
    [ObservableProperty] public partial Option<int?>? RunningTag { get; set; } = CurrentBased;
    [ObservableProperty] public partial IReadOnlyList<Option<int?>> ProductionTags { get; set; } = [NoProduction];
    [ObservableProperty] public partial Option<int?>? ProductionTag { get; set; } = NoProduction;

    /// <summary>Makinenin PLC'leri; her satırdan PLC ayarına veya okunacak adreslere geçilir.</summary>
    [ObservableProperty] public partial IReadOnlyList<PlcConnection> Connections { get; set; } = [];
    public event Action<Machine, PlcConnection?>? PlcRequested;
    public event Action<PlcConnection>? TagsRequested;

    [RelayCommand]
    private void OpenPlc(PlcConnection? connection)
    {
        if (Selected is { } m) PlcRequested?.Invoke(m, connection);
    }

    [RelayCommand]
    private void OpenTags(PlcConnection connection) => TagsRequested?.Invoke(connection);

    public IReadOnlyList<string> Icons { get; } =
    [
        "Cog", "Factory", "Mountain", "Gem", "Hammer", "Flame", "Sparkles", "Fan",
        "Wind", "Droplets", "Thermometer", "Gauge", "Zap", "Layers", "Package", "Truck",
    ];

    public override Task ActivateAsync() => GuardAsync(() => ReloadAsync(Selected?.Id));

    private async Task ReloadAsync(int? select)
    {
        Show(null);
        Machines = await Task.Run(() => service.Store.GetMachinesAsync());
        Selected = Machines.FirstOrDefault(m => m.Id == select) ?? Machines.FirstOrDefault();
        if (Selected is null) New();
    }

    partial void OnSelectedChanged(Machine? value)
    {
        if (value is null) return;
        Load(value, isNew: false);
        _ = GuardAsync(() => LoadRelatedAsync(value));
    }

    private void Load(Machine m, bool isNew)
    {
        IsNew = isNew;
        (Name, Code, Category, Description, Icon, IsActive) = (m.Name, m.Code, m.Category ?? "", m.Description ?? "", m.Icon, m.IsActive);
        Connections = [];
        (RunningTags, RunningTag) = ([CurrentBased], CurrentBased);
        (ProductionTags, ProductionTag) = ([NoProduction], NoProduction);
        Show(null);
    }

    private async Task LoadRelatedAsync(Machine m)
    {
        var (connections, tags, current, currentProduction) = await Task.Run(async () => (await service.Store.GetConnectionsAsync(), await service.Store.GetTagsAsync(),
            await service.Store.GetRunningTagAsync(m.Id), await service.Store.GetProductionTagAsync(m.Id)));
        if (Selected != m) return;
        Connections = [.. connections.Where(c => c.MachineId == m.Id)];
        RunningTags = [CurrentBased, .. tags
            .Where(t => t.Connection!.MachineId == m.Id && t.DataType == TagDataType.Bool && t.IsActive)
            .Select(t => new Option<int?>($"{t.Name} ({t.Address})", t.Id))];
        RunningTag = RunningTags.FirstOrDefault(o => o.Value == current) ?? CurrentBased;
        ProductionTags = [NoProduction, .. tags
            .Where(t => t.Connection!.MachineId == m.Id && t.DataType != TagDataType.Bool && t.IsActive)
            .Select(t => new Option<int?>($"{t.Name} ({t.Address})", t.Id))];
        ProductionTag = ProductionTags.FirstOrDefault(o => o.Value == currentProduction) ?? NoProduction;
    }

    [RelayCommand]
    private void New()
    {
        Selected = null;
        Load(new Machine { Name = "", Code = "" }, isNew: true);
    }

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        var m = Selected ?? new Machine { Name = "", Code = "" };
        var draft = new Machine
        {
            Id = m.Id, SortOrder = m.SortOrder, HasGasMeter = m.HasGasMeter, Name = Name.Trim(), Code = Code.Trim(), Icon = Icon, IsActive = IsActive,
            Category = Empty(Category), Description = Empty(Description),
        };
        var (running, production, wasNew) = (RunningTag?.Value, ProductionTag?.Value, m.Id == 0);
        var error = await Task.Run(async () =>
        {
            if (await service.SaveMachineAsync(draft) is { } e) return e;
            await service.Store.SetRunningTagAsync(draft.Id, running);
            await service.Store.SetProductionTagAsync(draft.Id, production);
            return null;
        });
        if (error is not null) { Show(error, true); return; }
        await ReloadAsync(draft.Id);
        Show(wasNew ? "Makine eklendi. Şimdi aşağıdan PLC'sini ekleyin." : "Kaydedildi.");
    });

    [RelayCommand]
    private Task MoveAsync(string direction) => GuardAsync(async () =>
    {
        if (Selected is not { } m) return;
        await Task.Run(() => service.MoveMachineAsync(m.Id, int.Parse(direction)));
        await ReloadAsync(m.Id);
    });

    private static string? Empty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
