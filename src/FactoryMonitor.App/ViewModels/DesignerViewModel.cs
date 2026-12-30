using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.App.Services;
using FactoryMonitor.Application.History;
using FactoryMonitor.Application.Screens;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Designer;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed record WidgetCategory(string Name, IReadOnlyList<WidgetDefinition> Widgets);

/// <summary>Araç çubuğu düğmesi. Simgesi olmayan öğe ayırıcıdır.</summary>
public sealed class ToolAction(string icon, string label, Action run, Func<bool> can) : ObservableObject
{
    public string Icon { get; } = icon;
    public string Label { get; } = label;
    public bool IsSeparator => Icon.Length == 0;
    public RelayCommand Command { get; } = new(run, can);
}

public sealed partial class CheckedTag(ScreenTag tag, bool isChecked, Action changed) : ObservableObject
{
    public ScreenTag Tag { get; } = tag;
    public string Label { get; } = $"{tag.Group}: {tag.Label}";
    [ObservableProperty] public partial bool IsChecked { get; set; } = isChecked;
    partial void OnIsCheckedChanged(bool value) => changed();
}

/// <summary>Özellik panelindeki bir satır.</summary>
public sealed partial class PropertyRow : ObservableObject
{
    private readonly Action<string?> _set;
    private bool _loading;

    public PropertyDefinition Definition { get; }
    public IReadOnlyList<PropertyChoice> Choices { get; }
    public IReadOnlyList<CheckedTag> Tags { get; private set; } = [];
    [ObservableProperty] public partial string? Value { get; set; }
    [ObservableProperty] public partial bool IsInvalid { get; set; }

    public PropertyRow(PropertyDefinition definition, IReadOnlyList<ScreenTag> tags, Action<string?> set, IReadOnlyList<PropertyChoice>? machines = null)
    {
        (Definition, _set) = (definition, set);
        Choices = definition.Kind switch
        {
            PropertyKind.Tag => [new("", "(seçilmedi)"), .. tags.Select(t => new PropertyChoice(t.Id.ToString(CultureInfo.InvariantCulture), $"{t.Group}: {t.Label}"))],
            PropertyKind.Machine => [new("", "(seçilmedi)"), .. machines ?? []],
            _ => definition.Choices,
        };
        if (definition.Kind == PropertyKind.TagList) Tags = [.. tags.Select(t => new CheckedTag(t, false, OnTagsChanged))];
    }

    /// <summary>Tasarımdaki değeri gösterir. Yazılmakta olan "0," gibi yarım sayı bozulmaz.</summary>
    public void Load(string? text)
    {
        _loading = true;
        if (Definition.Kind == PropertyKind.TagList)
        {
            var ids = (text ?? "").Split(',').ToHashSet();
            foreach (var t in Tags) t.IsChecked = ids.Contains(t.Tag.Id.ToString(CultureInfo.InvariantCulture));
        }
        else if (Definition.Kind == PropertyKind.Number)
        {
            var shown = EditorViewModel.TryNumber(Value, out var current) ? current : (double?)null;
            var stored = EditorViewModel.TryNumber(text, out var number) ? number : (double?)null;
            if (shown != stored || IsInvalid) Value = stored is { } n ? EditorViewModel.Format(n) : "";
            IsInvalid = false;
        }
        else Value = text ?? "";
        _loading = false;
    }

    partial void OnValueChanged(string? value)
    {
        if (_loading || value is null) return;
        if (Definition.Kind != PropertyKind.Number || value.Length == 0) { IsInvalid = false; _set(value); return; }
        IsInvalid = !EditorViewModel.TryNumber(value, out var n);
        if (!IsInvalid) _set(n.ToString(CultureInfo.InvariantCulture));
    }

    private void OnTagsChanged()
    {
        if (!_loading) _set(string.Join(',', Tags.Where(t => t.IsChecked).Select(t => t.Tag.Id)));
    }
}

public sealed record PropertySection(string Name, IReadOnlyList<PropertyRow> Rows);

/// <summary>Ana sayfa tasarlanırken kullanılan kayıtlar ve grafik verisi.</summary>
/// <param name="Layout">Eski kart düzeni (T21); yalnız varsayılan ana sayfa üretilirken okunur.</param>
public sealed record HomeDesignTarget(IHomeScreenStore Store, IHomeLayoutStore Layout, ConsumptionService Consumption, TimeProvider Time);

/// <summary>Bir makinenin ekranını veya ana sayfayı tasarlar. <c>machine</c> null ise hedef ana sayfadır.</summary>
public sealed partial class DesignerViewModel : EditorViewModel
{
    private const string TagKey = "#tag", X = "#x", Y = "#y", W = "#w", H = "#h";

    private readonly Machine? _machine;
    private readonly HomeDesignTarget? _home;
    private readonly ScreenLoader _screens;
    private readonly IConfigurationStore _configuration;
    private readonly IDashboardService _dashboard;
    private readonly IImagePicker _images;
    private IReadOnlyList<ScreenTag> _tags = [];
    private IReadOnlyList<PropertyChoice> _machineChoices = [];
    private IReadOnlyDictionary<string, HomeChartData> _charts = new Dictionary<string, HomeChartData>();
    private DateTimeOffset _chartsLoadedAt = DateTimeOffset.MinValue;
    private string _sectionKey = "";

    public ScreenEditor Editor { get; } = new();
    public bool IsHome => _home is not null;
    public string MachineName => _machine?.Name ?? "Ana sayfa";
    public IReadOnlyList<WidgetCategory> Library { get; }
    public IReadOnlyList<ToolAction> Tools { get; }

    [ObservableProperty] public partial ScreenData Data { get; set; } = ScreenData.Empty;
    [ObservableProperty] public partial IReadOnlyList<ScreenItem> Items { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<PropertySection> Sections { get; set; } = [];
    [ObservableProperty] public partial string SelectionTitle { get; set; } = "";
    [ObservableProperty] public partial bool HasSelection { get; set; }
    [ObservableProperty] public partial bool IsPreview { get; set; }
    [ObservableProperty] public partial bool IsDirty { get; set; }
    [ObservableProperty] public partial IReadOnlyList<Option<ScreenVersion>> Versions { get; set; } = [];
    [ObservableProperty] public partial Option<ScreenVersion>? Version { get; set; }
    [ObservableProperty] public partial IReadOnlyList<Option<ScreenVersion>> Others { get; set; } = [];
    [ObservableProperty] public partial Option<ScreenVersion>? Other { get; set; }

    public DesignerViewModel(Machine? machine, ScreenLoader screens, IConfigurationStore configuration, IDashboardService dashboard, IImagePicker images, ILogger logger,
        HomeDesignTarget? home = null)
        : base("Ekran tasarımcısı", logger)
    {
        if ((machine is null) == (home is null)) throw new ArgumentException("Makine veya ana sayfa hedeflerinden biri verilmelidir.");
        (_machine, _home, _screens, _configuration, _dashboard, _images) = (machine, home, screens, configuration, dashboard, images);
        Func<WidgetDefinition, bool> usable = home is null ? WidgetCatalog.IsForMachine : WidgetCatalog.IsForHome;
        // Ana sayfada kendi göstergeleri listenin başında durur.
        Library = [.. WidgetCatalog.Definitions.Where(usable).GroupBy(d => d.Category)
            .OrderBy(g => home is not null && g.Key == WidgetCatalog.HomeCategory ? 0 : 1).Select(g => new WidgetCategory(g.Key, [.. g]))];
        bool Any() => Editor.Selection.Count > 0;
        bool Two() => Editor.Selection.Count > 1;
        bool Three() => Editor.Selection.Count > 2;
        ToolAction Line() => new("", "", () => { }, () => false);
        Tools =
        [
            new("Undo2", "Geri al (Ctrl+Z)", Editor.Undo, () => Editor.CanUndo), new("Redo2", "Yinele (Ctrl+Y)", Editor.Redo, () => Editor.CanRedo), Line(),
            new("Copy", "Kopyala (Ctrl+C)", Editor.Copy, Any), new("ClipboardPaste", "Yapıştır (Ctrl+V)", Editor.Paste, () => Editor.CanPaste),
            new("CopyPlus", "Çoğalt (Ctrl+D)", Editor.Duplicate, Any), new("Trash2", "Sil (Delete)", Editor.Delete, Any), Line(),
            new("AlignStartVertical", "Sola hizala", () => Editor.Align(Alignment.Left), Any), new("AlignCenterVertical", "Yatayda ortala", () => Editor.Align(Alignment.CenterX), Any),
            new("AlignEndVertical", "Sağa hizala", () => Editor.Align(Alignment.Right), Any), new("AlignStartHorizontal", "Üste hizala", () => Editor.Align(Alignment.Top), Any),
            new("AlignCenterHorizontal", "Dikeyde ortala", () => Editor.Align(Alignment.CenterY), Any), new("AlignEndHorizontal", "Alta hizala", () => Editor.Align(Alignment.Bottom), Any),
            new("AlignHorizontalSpaceBetween", "Yatay aralıkları eşitle", () => Editor.Distribute(true), Three),
            new("AlignVerticalSpaceBetween", "Dikey aralıkları eşitle", () => Editor.Distribute(false), Three), Line(),
            new("Group", "Grupla (Ctrl+G)", Editor.Group, Two), new("Ungroup", "Grubu çöz (Ctrl+Shift+G)", Editor.Ungroup, () => Editor.Selected.Any(i => i.GroupId is not null)),
            new("Lock", "Kilitle veya kilidi aç (Ctrl+L)", Editor.ToggleLock, Any), Line(),
            new("BringToFront", "En öne getir", () => Editor.MoveLayer(LayerMove.ToFront), Any), new("ArrowUp", "Bir öne", () => Editor.MoveLayer(LayerMove.Forward), Any),
            new("ArrowDown", "Bir arkaya", () => Editor.MoveLayer(LayerMove.Backward), Any), new("SendToBack", "En arkaya gönder", () => Editor.MoveLayer(LayerMove.ToBack), Any), Line(),
            new("Grid3x3", "Izgaraya yapış (aç/kapat)", ToggleSnap, () => true),
        ];
        Editor.Changed += OnEdited;
    }

    private void ToggleSnap()
    {
        Editor.SnapToGrid = !Editor.SnapToGrid;
        OnEdited();
        Show(Editor.SnapToGrid ? "Izgaraya yapışma açık." : "Izgaraya yapışma kapalı.");
    }

    public async Task LoadAsync()
    {
        if (_home is { } home)
        {
            await LoadHomeAsync(home);
            return;
        }
        if (_machine is not { } machine) return;
        _tags = await Task.Run(() => _screens.Service.GetTagsAsync(machine.Id));
        var versions = await ReloadVersionsAsync();
        // Varsa taslaktan, yoksa yayındaki ekrandan devam edilir.
        var current = versions.Where(v => v.MachineId == machine.Id).OrderBy(v => v.Status).FirstOrDefault(v => v.Status != LayoutStatus.Archived);
        Editor.Load(current is null ? [] : await Task.Run(() => _screens.Service.Store.LoadAsync(current.LayoutId)));
        if (current is null) Show("Boş ekran. Soldan gösterge sürükleyin veya sağdan hazır ekran oluşturun.");
        await RefreshDataAsync();
    }

    /// <summary>Taslak varsa ondan, yoksa yayındaki ana sayfadan, o da yoksa şu anki ana sayfanın karşılığından başlanır.</summary>
    private async Task LoadHomeAsync(HomeDesignTarget home)
    {
        var (tags, machines, draft, published) = await Task.Run(async () =>
            (await _screens.Service.GetHomeTagsAsync(), await _configuration.GetMachinesAsync(), await home.Store.LoadDraftAsync(), await home.Store.LoadPublishedAsync()));
        _tags = tags;
        _machineChoices = [.. machines.Where(m => m.IsActive).Select(m => new PropertyChoice(m.Id.ToString(CultureInfo.InvariantCulture), m.Name))];
        var items = draft ?? published;
        Editor.Load(items ?? await DefaultHomeAsync(home));
        Show(draft is not null ? "Kaydedilmiş taslak yüklendi. Ana sayfa yayınlayana kadar değişmez."
            : items is null ? "Ana sayfanın şu anki düzeni yüklendi. Göstergeleri taşıyıp boyutlandırın, sonra Yayınla'ya basın." : null);
        await RefreshDataAsync();
    }

    /// <summary>Ayarlardaki eski kart düzenine (gizli kartlar, sıra) göre üretilen varsayılan ana sayfa.</summary>
    private static async Task<IReadOnlyList<ScreenItem>> DefaultHomeAsync(HomeDesignTarget home) =>
        HomeScreen.CreateDefault(await Task.Run(() => home.Layout.LoadAsync()));

    private async Task<IReadOnlyList<ScreenVersion>> ReloadVersionsAsync()
    {
        if (_machine is not { } machine) return [];
        var (versions, machines) = await Task.Run(async () => (await _screens.Service.Store.GetVersionsAsync(), await _configuration.GetMachinesAsync()));
        Versions = [.. versions.Where(v => v.MachineId == machine.Id && v.Status != LayoutStatus.Draft).Select(v =>
            new Option<ScreenVersion>($"Sürüm {v.Version}, {FactoryCalendar.Istanbul.ToLocal(v.PublishedAtUtc ?? v.CreatedAtUtc):d MMM HH:mm}{(v.Status == LayoutStatus.Published ? " (yayında)" : "")}", v))];
        Version = Versions.FirstOrDefault();
        Others = [.. machines.Where(m => m.Id != machine.Id).Select(m => (m, v: versions.Where(v => v.MachineId == m.Id).OrderBy(v => v.Status == LayoutStatus.Published ? 0 : 1).FirstOrDefault()))
            .Where(x => x.v is not null).Select(x => new Option<ScreenVersion>(x.m.Name, x.v!))];
        Other = Others.FirstOrDefault();
        return versions;
    }

    /// <summary>Pencere açıkken düzenli çağrılır; gösterge tasarlanırken gerçek değerini gösterir.</summary>
    public async Task RefreshDataAsync()
    {
        try
        {
            var snapshot = await Task.Run(() => _dashboard.GetSnapshotAsync());
            if (_home is { } home)
            {
                var now = home.Time.GetUtcNow();
                if (now - _chartsLoadedAt >= HomeCharts.RefreshInterval)
                {
                    _chartsLoadedAt = now;
                    _charts = await HomeCharts.LoadAsync(home.Consumption, [.. snapshot.Machines.Select(m => m.Machine)], now.UtcDateTime);
                }
                Data = await _screens.ReadHomeAsync(Editor.Items, HomeCharts.CreateData(snapshot, _charts));
                return;
            }
            if (_machine is not { } target) return;
            var machine = snapshot.Machines.FirstOrDefault(m => m.Machine.Id == target.Id);
            Data = await _screens.ReadAsync(target.Id, Editor.Items, machine);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Data = Data.AsStale(); }
    }

    private void OnEdited()
    {
        Items = Editor.Items;
        IsDirty = Editor.IsDirty;
        foreach (var t in Tools) t.Command.NotifyCanExecuteChanged();
        ShowProperties();
    }

    private void ShowProperties()
    {
        var selected = Editor.Selected;
        HasSelection = selected.Count > 0;
        if (selected.Count == 0) { (Sections, _sectionKey) = ([], ""); return; }
        var definitions = selected.Select(i => WidgetCatalog.Find(i.Type)).OfType<WidgetDefinition>().Distinct().ToList();
        SelectionTitle = selected.Count > 1 ? $"{selected.Count} gösterge seçili" : definitions.FirstOrDefault()?.Label ?? "Bilinmeyen gösterge";

        // Satırlar yalnızca seçim değişince yeniden kurulur; yazarken odak kaybolmaz.
        var key = string.Join(',', Editor.Selection.Order());
        if (key != _sectionKey)
        {
            _sectionKey = key;
            var common = definitions.Count == 0 ? [] : definitions[0].Properties.Where(p => definitions.All(d => d.Properties.Contains(p))).ToList();
            var rows = common.Select(p => Row(p, v => Editor.SetProperty(p.Key, v))).ToList();
            if (definitions.Count > 0 && definitions.All(d => d.UsesTag))
                rows.Insert(0, Row(new(TagKey, "Bağlı tag", PropertyKind.Tag, "Veri", []), v => Editor.SetTag(int.TryParse(v, out var id) ? id : null)));
            static PropertyDefinition Place(string k, string label) => new(k, label, PropertyKind.Number, "Konum ve boyut", []);
            if (selected.Count == 1)
                rows.AddRange([Row(Place(X, "Soldan"), v => Editor.SetBounds(x: Number(v))), Row(Place(Y, "Üstten"), v => Editor.SetBounds(y: Number(v))),
                    Row(Place(W, "Genişlik"), v => Editor.SetBounds(w: Number(v))), Row(Place(H, "Yükseklik"), v => Editor.SetBounds(h: Number(v)))]);
            Sections = [.. rows.GroupBy(r => r.Definition.Group).OrderBy(g => Order(g.Key)).Select(g => new PropertySection(g.Key, [.. g]))];
        }
        foreach (var row in Sections.SelectMany(s => s.Rows)) row.Load(Read(selected, row.Definition.Key));

        PropertyRow Row(PropertyDefinition d, Action<string?> set) => new(d, _tags, set, _machineChoices);
        static double? Number(string? v) => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;
        static int Order(string group) => group switch { "Veri" => 0, "Genel" => 1, "Sınırlar" => 2, "Görünüm" => 3, "Görünürlük" => 4, _ => 5 };
    }

    /// <summary>Seçili göstergelerde değer farklıysa boş gösterilir.</summary>
    private static string? Read(IReadOnlyList<ScreenItem> items, string key)
    {
        var values = items.Select(i => key switch
        {
            TagKey => i.TagId?.ToString(CultureInfo.InvariantCulture), X => Text(i.X), Y => Text(i.Y), W => Text(i.Width), H => Text(i.Height), _ => i.Text(key),
        }).Distinct().ToList();
        return values.Count == 1 ? values[0] : null;
        static string Text(double v) => v.ToString(CultureInfo.InvariantCulture);
    }

    [RelayCommand]
    private void AddWidget(WidgetDefinition d) => Editor.Add(d.Type, Editor.Width / 2, Editor.Height / 2);

    [RelayCommand]
    private Task PickImageAsync(PropertyRow row) => GuardAsync(async () =>
    {
        if (_images.Pick("Makine görseli seçin") is not { } file) return;
        if (await _screens.AddImageAsync(file) is not { } id) { Show("Bu dosya resim olarak açılamadı.", true); return; }
        Editor.SetProperty(row.Definition.Key, id.ToString(CultureInfo.InvariantCulture));
        await RefreshDataAsync();
        Show(null);
    });

    [RelayCommand]
    private Task CreateTemplateAsync() => GuardAsync(async () =>
    {
        Editor.Replace(ScreenService.CreateTemplate(_tags));
        await RefreshDataAsync();
        Show("Hazır ekran oluşturuldu. Beğenmezseniz geri alabilirsiniz.");
    });

    [RelayCommand]
    private Task ResetHomeAsync() => GuardAsync(async () =>
    {
        if (_home is not { } home) return;
        Editor.Replace(await DefaultHomeAsync(home));
        await RefreshDataAsync();
        Show("Varsayılan ana sayfa yüklendi. Beğenmezseniz geri alabilirsiniz; uygulamak için Yayınla'ya basın.");
    });

    [RelayCommand]
    private Task CopyOtherAsync() => GuardAsync(async () =>
    {
        if (Other is not { } o || _machine is not { } target) return;
        var (items, missing) = await Task.Run(() => _screens.Service.CopyFromAsync(o.Value.LayoutId, o.Value.MachineId, target.Id));
        Editor.Replace(items);
        await RefreshDataAsync();
        Show(missing == 0 ? $"{o.Label} ekranı kopyalandı, bağlantılar bu makineye çevrildi."
            : $"{o.Label} ekranı kopyalandı. {missing} bağlantının bu makinede karşılığı yok, boş bırakıldı.", missing > 0);
    });

    [RelayCommand]
    private Task RestoreAsync() => GuardAsync(async () =>
    {
        if (Version is not { } v) return;
        Editor.Replace(await Task.Run(() => _screens.Service.Store.LoadAsync(v.Value.LayoutId)));
        await RefreshDataAsync();
        Show($"Sürüm {v.Value.Version} yüklendi. Yayına almak için Yayınla'ya basın.");
    });

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        var items = Editor.Items;
        if (_home is { } home) await Task.Run(() => home.Store.SaveDraftAsync(items));
        else if (_machine is { } machine) await Task.Run(() => _screens.Service.Store.SaveDraftAsync(machine.Id, items));
        if (ReferenceEquals(items, Editor.Items)) Editor.MarkSaved();
        Show(IsHome ? "Taslak kaydedildi. Ana sayfa yayınlayana kadar değişmez." : "Taslak kaydedildi. Makine ekranı yayınlayana kadar değişmez.");
    });

    [RelayCommand]
    private Task PublishAsync() => GuardAsync(async () =>
    {
        var items = Editor.Items;
        if (items.IsEmpty) { Show("Boş ekran yayınlanamaz.", true); return; }
        if (_home is { } home)
        {
            await Task.Run(() => home.Store.PublishAsync(items));
            if (ReferenceEquals(items, Editor.Items)) Editor.MarkSaved();
            Show("Yayınlandı. Ana sayfaya dönünce yeni düzen gösterilir.");
            return;
        }
        if (_machine is not { } machine) return;
        await Task.Run(() => _screens.Service.Store.PublishAsync(machine.Id, items));
        if (ReferenceEquals(items, Editor.Items)) Editor.MarkSaved();
        await ReloadVersionsAsync();
        Show($"Yayınlandı. {machine.Name} ekranı birkaç saniye içinde yenilenir.");
    });

    /// <summary>Kaydetme başarısızsa false döner ve pencere açık kalır.</summary>
    public async Task<bool> SaveBeforeCloseAsync()
    {
        await SaveAsync();
        return !Editor.IsDirty;
    }
}
