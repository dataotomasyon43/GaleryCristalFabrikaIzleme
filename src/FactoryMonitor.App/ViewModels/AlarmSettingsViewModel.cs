using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record AlarmDefinitionRow(AlarmDefinition Definition, string TagText, string Rule)
{
    public string Name => Definition.Name;
    public bool IsActive => Definition.IsActive;
}

public sealed partial class AlarmSettingsViewModel(IAlarmStore alarms, IConfigurationStore config, ILogger<AlarmSettingsViewModel> logger)
    : EditorViewModel("Alarm tanımları", logger)
{
    public static IReadOnlyList<Option<AlarmCondition>> Conditions { get; } =
    [
        new("Üst sınırı aşarsa", AlarmCondition.GreaterThan),
        new("Alt sınırın altına inerse", AlarmCondition.LessThan),
        new("Eşitse", AlarmCondition.Equal),
        new("Eşit değilse", AlarmCondition.NotEqual),
    ];

    public static IReadOnlyList<Option<Severity>> Severities { get; } =
    [
        new("Bilgi", Severity.Info), new("Uyarı", Severity.Warning), new("Kritik", Severity.Critical),
    ];

    private IReadOnlyDictionary<int, PlcTag> _tags = new Dictionary<int, PlcTag>();

    [ObservableProperty] public partial IReadOnlyList<AlarmDefinitionRow> Definitions { get; set; } = [];
    [ObservableProperty] public partial AlarmDefinitionRow? Selected { get; set; }
    [ObservableProperty] public partial IReadOnlyList<Option<int>> Tags { get; set; } = [];
    [ObservableProperty] public partial bool IsNew { get; set; }
    [ObservableProperty] public partial bool HasTags { get; set; }
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial Option<int>? SelectedTag { get; set; }
    [ObservableProperty] public partial Option<AlarmCondition> SelectedCondition { get; set; } = Conditions[0];
    [ObservableProperty] public partial string Threshold { get; set; } = "0";
    [ObservableProperty] public partial string Hysteresis { get; set; } = "0";
    [ObservableProperty] public partial string DelaySeconds { get; set; } = "0";
    [ObservableProperty] public partial Option<Severity> SelectedSeverity { get; set; } = Severities[1];
    [ObservableProperty] public partial bool IsActive { get; set; } = true;

    public override Task ActivateAsync() => GuardAsync(() => ReloadAsync(Selected?.Definition.Id));

    private async Task ReloadAsync(int? select)
    {
        Show(null);
        var (defs, tags) = await Task.Run(async () => (await alarms.GetDefinitionsAsync(), await config.GetTagsAsync()));
        _tags = tags.ToDictionary(t => t.Id);
        Tags = [.. tags.OrderBy(t => t.Name).Select(t => new Option<int>(TagText(t), t.Id))];
        HasTags = Tags.Count > 0;
        Definitions = [.. defs.Select(d => new AlarmDefinitionRow(d, TagName(d.TagId), RuleText(d)))];
        Selected = Definitions.FirstOrDefault(d => d.Definition.Id == select) ?? Definitions.FirstOrDefault();
        if (Selected is null) New();
    }

    partial void OnSelectedChanged(AlarmDefinitionRow? value)
    {
        if (value is not null) Load(value.Definition, isNew: false);
    }

    private void Load(AlarmDefinition d, bool isNew)
    {
        IsNew = isNew;
        Name = d.Name;
        SelectedTag = Tags.FirstOrDefault(t => t.Value == d.TagId);
        SelectedCondition = Conditions.First(c => c.Value == d.Condition);
        Threshold = Format(d.Threshold);
        Hysteresis = Format(d.Hysteresis);
        DelaySeconds = d.DelaySeconds.ToString();
        SelectedSeverity = Severities.First(s => s.Value == d.Severity);
        IsActive = d.IsActive;
        IsConfirmingDelete = false;
        Show(null);
    }

    [RelayCommand]
    private void New()
    {
        Selected = null;
        Load(new AlarmDefinition { Name = "" }, isNew: true);
    }

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(Name)) { Show("Alarm adını yazın.", true); return; }
        if (SelectedTag is null) { Show("Bir tag seçin.", true); return; }
        if (!TryNumber(Threshold, out var threshold)) { Show("Sınır değeri sayı olmalı.", true); return; }
        if (!TryNumber(Hysteresis, out var hysteresis) || hysteresis < 0) { Show("Geri dönüş farkı sıfır veya pozitif sayı olmalı.", true); return; }
        if (!int.TryParse(DelaySeconds.Trim(), out var delay) || delay < 0) { Show("Gecikme saniye olarak sıfır veya pozitif tam sayı olmalı.", true); return; }

        var draft = new AlarmDefinition
        {
            Id = Selected?.Definition.Id ?? 0, Name = Name.Trim(), TagId = SelectedTag.Value, Condition = SelectedCondition.Value,
            Threshold = threshold, Hysteresis = hysteresis, DelaySeconds = delay, Severity = SelectedSeverity.Value, IsActive = IsActive,
        };
        var saved = await Task.Run(async () =>
        {
            if (draft.Id == 0) return await alarms.AddDefinitionAsync(draft);
            await alarms.UpdateDefinitionAsync(draft);
            return draft.Id;
        });
        await ReloadAsync(saved);
        Show("Kaydedildi.");
    });

    [RelayCommand]
    private Task DeleteAsync() => GuardAsync(async () =>
    {
        if (Selected is not { } row) return;
        if (!IsConfirmingDelete) { IsConfirmingDelete = true; Show("Silmeyi onaylamak için tekrar basın. Geçmiş alarm kayıtları silinmez.", true); return; }
        IsConfirmingDelete = false;
        await Task.Run(() => alarms.DeleteDefinitionAsync(row.Definition.Id));
        await ReloadAsync(null);
        Show("Silindi.");
    });

    private string TagName(int id) => _tags.TryGetValue(id, out var t) ? t.Name : "Silinmiş tag";

    private static string TagText(PlcTag t) => $"{t.Name} ({t.Address})";

    private string RuleText(AlarmDefinition d) => $"{TagName(d.TagId)} {d.Condition switch
    {
        AlarmCondition.GreaterThan => ">",
        AlarmCondition.LessThan => "<",
        AlarmCondition.Equal => "=",
        _ => "≠",
    }} {Format(d.Threshold)}";
}
