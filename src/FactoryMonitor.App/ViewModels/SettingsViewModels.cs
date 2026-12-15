using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Application.Services;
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
    public SettingsLockViewModel Lock { get; }

    [ObservableProperty] public partial SettingsSection Selected { get; set; }

    public SettingsViewModel(DataStorageViewModel storage, MachineSettingsViewModel machines, TagSettingsViewModel tags,
        BrandingSettingsViewModel branding, PlcSettingsViewModel plc, UpdateViewModel update,
        ChangePasswordViewModel password, SettingsLockViewModel settingsLock,
        ConfigurationService configuration, ILoggerFactory loggers) : base("Ayarlar")
    {
        SettingsSection Planned(string title, string icon, string phase, string text) =>
            new(title, icon, new PlannedPageViewModel(title, icon, phase, text));

        Sections =
        [
            Planned("Genel ayarlar", "SlidersHorizontal", "Faz 9", "Vardiya saatleri ve okuma periyotları."),
            new("Marka ve görünüm", "Palette", branding),
            new("Makine yönetimi", "Factory", machines),
            new("PLC bağlantıları", "Network", plc),
            new("Tag yönetimi", "Tags", tags),
            new("Enerji kaynakları", "Zap", new MappingSettingsViewModel(configuration, gas: false, loggers.CreateLogger<MappingSettingsViewModel>())),
            new("Gaz sayaçları", "Flame", new MappingSettingsViewModel(configuration, gas: true, loggers.CreateLogger<MappingSettingsViewModel>())),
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
        machines.PlcRequested += (machine, connection) =>
        {
            plc.Request(machine.Id, connection?.Id);
            SelectCommand.Execute(Sections.First(s => s.Page == plc));
        };
        machines.TagsRequested += connection =>
        {
            tags.RequestedConnection = connection.Id;
            SelectCommand.Execute(Sections.First(s => s.Page == tags));
        };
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
