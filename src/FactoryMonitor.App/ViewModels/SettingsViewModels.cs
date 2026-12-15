using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FluentValidation;
using Microsoft.Extensions.Logging;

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

    [ObservableProperty] public partial SettingsSection Selected { get; set; }

    public SettingsViewModel(DatabaseSettingsViewModel database, TagListViewModel tags,
        BrandingSettingsViewModel branding, PlcSettingsViewModel plc, UpdateViewModel update) : base("Ayarlar")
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
            new("Veritabanı", "Database", database),
            new("Güncelleme", "Download", update),
            Planned("Yedekleme", "Archive", "Faz 10", "Otomatik yedek ve geri yükleme."),
            Planned("Loglar", "ScrollText", "Faz 9", "Haberleşme ve sistem kayıtları."),
        ];
        Selected = Sections.First(s => s.Page is DatabaseSettingsViewModel);
        Selected.IsSelected = true;
    }

    [RelayCommand]
    private async Task SelectAsync(SettingsSection section)
    {
        Selected.IsSelected = false;
        Selected = section;
        section.IsSelected = true;
        await section.Page.ActivateAsync();
    }

    public Task OpenDatabaseAsync() => SelectAsync(Sections.First(s => s.Page is DatabaseSettingsViewModel));

    public override Task ActivateAsync() => Selected.Page.ActivateAsync();
}

public sealed partial class DatabaseSettingsViewModel : PageViewModel
{
    private readonly IDatabaseSettingsStore _store;
    private readonly IDatabaseManager _manager;
    private readonly IValidator<DatabaseSettings> _validator;
    private readonly ILogger<DatabaseSettingsViewModel> _logger;

    [ObservableProperty] public partial string Host { get; set; }
    [ObservableProperty] public partial string Port { get; set; }
    [ObservableProperty] public partial string Database { get; set; }
    [ObservableProperty] public partial string UserName { get; set; }
    [ObservableProperty] public partial string Password { get; set; }
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsError { get; set; }

    /// <summary>Ayar kaydedilip veritabanı hazırlandığında ana pencere hemen yenilenir.</summary>
    public event Action? Saved;

    public DatabaseSettingsViewModel(IDatabaseSettingsStore store, IDatabaseManager manager,
        IValidator<DatabaseSettings> validator, ILogger<DatabaseSettingsViewModel> logger) : base("Veritabanı")
    {
        (_store, _manager, _validator, _logger) = (store, manager, validator, logger);
        var s = store.Load();
        (Host, Port, Database, UserName, Password) = (s.Host, s.Port.ToString(), s.Database, s.UserName, s.Password);
    }

    [RelayCommand]
    private Task TestAsync() => GuardAsync(async settings =>
    {
        Show("Bağlanıyor…", false);
        var r = await Task.Run(() => _manager.TestAsync(settings));
        Show(r.Message, !r.Success);
    });

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async settings =>
    {
        Show("Kaydediliyor…", false);
        var test = await Task.Run(() => _manager.TestAsync(settings));
        if (!test.Success) { Show("Kaydedilmedi. " + test.Message, true); return; }

        try { _store.Save(settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Show("Ayar dosyası yazılamadı: " + ex.Message, true);
            return;
        }
        var r = await Task.Run(() => _manager.InitializeAsync());
        Show(r.Success ? "Kaydedildi. " + r.Message : r.Message, !r.Success);
        if (r.Success) Saved?.Invoke();
    });

    /// <summary>Beklenmeyen hata kullanıcıya gösterilir; ekran "Kaydediliyor…" durumunda takılı kalmaz.</summary>
    private async Task GuardAsync(Func<DatabaseSettings, Task> action)
    {
        if (Validate() is not { } settings) return;
        try { await action(settings); }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Veritabanı ayarı işlenemedi");
            Show("İşlem tamamlanamadı: " + ex.Message, true);
        }
    }

    private DatabaseSettings? Validate()
    {
        var s = new DatabaseSettings(Host.Trim(), int.TryParse(Port, out var p) ? p : 0, Database.Trim(), UserName.Trim(), Password);
        var result = _validator.Validate(s);
        if (result.IsValid) return s;
        Show(result.Errors[0].ErrorMessage, true);
        return null;
    }

    private void Show(string message, bool isError) => (Message, IsError) = (message, isError);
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
            Summary = "Tag listesi okunamadı. Veritabanı bağlantısını kontrol edin.";
        }
    }

    private void UpdateSummary() => Summary = Tags is ListCollectionView v ? $"{v.Count} tag" : "";

    private bool Matches(object o) => o is TagRow t && Filter.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(f =>
        t.Name.Contains(f, StringComparison.CurrentCultureIgnoreCase) || t.Address.StartsWith(f, StringComparison.OrdinalIgnoreCase));
}
