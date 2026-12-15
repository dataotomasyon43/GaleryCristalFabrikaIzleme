using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class SettingsSection(string title, string icon, PageViewModel page) : ObservableObject
{
    public string Title { get; } = title;
    public string Icon { get; } = icon;
    public PageViewModel Page { get; } = page;
    [ObservableProperty] public partial bool IsSelected { get; set; }
}

public sealed partial class SettingsViewModel : PageViewModel
{
    public IReadOnlyList<SettingsSection> Sections { get; }
    public SettingsLockViewModel Lock { get; }

    [ObservableProperty] public partial SettingsSection Selected { get; set; }

    public SettingsViewModel(DataStorageViewModel storage, TagListViewModel tags,
        BrandingSettingsViewModel branding, PlcSettingsViewModel plc, UpdateViewModel update,
        ChangePasswordViewModel password, SettingsLockViewModel settingsLock) : base("Ayarlar")
    {
        SettingsSection Planned(string title, string icon, string phase, string text) =>
            new(title, icon, new PlannedPageViewModel(title, icon, phase, text));

        Sections =
        [
            Planned("Genel ayarlar", "SlidersHorizontal", "Faz 3", "Vardiya saatleri ve okuma periyotları."),
            new("Marka ve görünüm", "Palette", branding),
            Planned("Makine yönetimi", "Factory", "Faz 3", "Makine ekleme, düzenleme, sıralama ve pasife alma."),
            new("PLC bağlantıları", "Network", plc),
            new("Tag yönetimi", "Tags", tags),
            Planned("Enerji kaynakları", "Zap", "Faz 3", "Merkezi PLC tag'lerinin makinelerle eşleştirilmesi."),
            Planned("Gaz sayaçları", "Flame", "Faz 3", "Gaz sayacı eşleştirmesi ve pulse katsayıları."),
            Planned("Ekran tasarımcısı", "LayoutTemplate", "Faz 4", "Makine ekranlarının sürükle bırak ile tasarlanması."),
            Planned("Ana sayfa düzeni", "LayoutDashboard", "Faz 5", "KPI kartlarının seçimi ve sırası."),
            Planned("Rapor şablonları", "FileText", "Faz 8", "Kaydedilmiş rapor tanımları."),
            Planned("Alarm tanımları", "BellRing", "Faz 9", "Alarm sınırları, gecikme ve önem seviyesi."),
            Planned("Kullanıcı yönetimi", "Users", "Faz 9", "Kullanıcılar, roller ve yetkiler."),
            new("Ayar şifresi", "KeyRound", password),
            new("Veri saklama", "Database", storage),
            new("Güncelleme", "Download", update),
            Planned("Yedekleme", "Archive", "Faz 10", "Otomatik yedek ve geri yükleme."),
            Planned("Loglar", "ScrollText", "Faz 9", "Haberleşme ve sistem kayıtları."),
        ];
        Selected = Sections.First(s => s.Page is DataStorageViewModel);
        Selected.IsSelected = true;
        Lock = settingsLock;
        Lock.Unlocked += () => Selected.Page.ActivateAsync();
    }

    [RelayCommand]
    private async Task SelectAsync(SettingsSection section)
    {
        Selected.IsSelected = false;
        Selected = section;
        section.IsSelected = true;
        await section.Page.ActivateAsync();
    }

    public Task OpenStorageAsync() => SelectAsync(Sections.First(s => s.Page is DataStorageViewModel));

    public override Task ActivateAsync() => Lock.IsUnlocked ? Selected.Page.ActivateAsync() : Task.CompletedTask;
}

public sealed partial class TagListViewModel(IMonitorStore store) : PageViewModel("Tag yönetimi")
{
    [ObservableProperty] public partial ICollectionView? Tags { get; set; }
    [ObservableProperty] public partial string Filter { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";

    partial void OnFilterChanged(string value) { Tags?.Refresh(); UpdateSummary(); }

    public override async Task ActivateAsync()
    {
        try
        {
            var rows = await Task.Run(() => store.GetTagsAsync());
            var view = new ListCollectionView(rows.ToList()) { Filter = Matches };
            Tags = view;
            UpdateSummary();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Tags = null;
            Summary = "Tag listesi okunamadı.";
        }
    }

    private void UpdateSummary() => Summary = Tags is ListCollectionView v ? $"{v.Count} tag" : "";

    private bool Matches(object o) => o is TagRow t && Filter.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(f =>
        t.Name.Contains(f, StringComparison.CurrentCultureIgnoreCase) || t.Address.StartsWith(f, StringComparison.OrdinalIgnoreCase));
}
