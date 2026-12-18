using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Application.Services;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class SettingsSection(string title, string icon, PageViewModel page, bool adminOnly = false) : ObservableObject
{
    /// <summary>Yalnız Yönetici rolü görür (Marka ve Kullanıcılar).</summary>
    public bool AdminOnly { get; } = adminOnly;
    public string Title { get; } = title;
    public string Icon { get; } = icon;
    public PageViewModel Page { get; } = page;
    [ObservableProperty] public partial bool IsSelected { get; set; }
}

public sealed partial class SettingsViewModel : PageViewModel
{
    public IReadOnlyList<SettingsSection> Sections { get; }
    /// <summary>Giriş yapan kullanıcının rolüne göre görünen bölümler.</summary>
    public ObservableCollection<SettingsSection> VisibleSections { get; } = [];
    public SettingsLockViewModel Lock { get; }

    [ObservableProperty] public partial SettingsSection Selected { get; set; }

    public SettingsViewModel(DataStorageViewModel storage, MachineSettingsViewModel machines, TagSettingsViewModel tags,
        ScreenSettingsViewModel screens, BrandingSettingsViewModel branding, PlcSettingsViewModel plc, UpdateViewModel update,
        UsersViewModel users, SettingsLockViewModel settingsLock, AlarmSettingsViewModel alarms,
        BackupSettingsViewModel backup, GeneralSettingsViewModel general, HomeLayoutSettingsViewModel homeLayout, LogViewerViewModel logs,
        ConfigurationService configuration, ILoggerFactory loggers) : base("Ayarlar")
    {
        SettingsSection Planned(string title, string icon, string phase, string text) =>
            new(title, icon, new PlannedPageViewModel(title, icon, phase, text));

        Sections =
        [
            new("Genel ayarlar", "SlidersHorizontal", general),
            new("Marka ve görünüm", "Palette", branding, adminOnly: true),
            new("Makine yönetimi", "Factory", machines),
            new("PLC bağlantıları", "Network", plc),
            new("Tag yönetimi", "Tags", tags),
            new("Enerji kaynakları", "Zap", new MappingSettingsViewModel(configuration, gas: false, loggers.CreateLogger<MappingSettingsViewModel>())),
            new("Gaz sayaçları", "Flame", new MappingSettingsViewModel(configuration, gas: true, loggers.CreateLogger<MappingSettingsViewModel>())),
            new("Ekran tasarımcısı", "LayoutTemplate", screens),
            new("Ana sayfa düzeni", "LayoutDashboard", homeLayout),
            Planned("Rapor şablonları", "FileText", "Faz 8", "Kaydedilmiş rapor tanımları."),
            new("Alarm tanımları", "BellRing", alarms),
            new("Kullanıcılar", "Users", users, adminOnly: true),
            new("Veri saklama", "Database", storage),
            new("Güncelleme", "Download", update),
            new("Yedekleme", "Archive", backup),
            new("Loglar", "ScrollText", logs),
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
        Lock.Unlocked += () =>
        {
            RefreshVisibleSections();
            return Selected.Page.ActivateAsync();
        };
    }

    private void RefreshVisibleSections()
    {
        var allowed = Sections.Where(s => !s.AdminOnly || Lock.CanOpenBranding && Lock.CanOpenUsers).ToList();
        VisibleSections.Clear();
        foreach (var s in allowed) VisibleSections.Add(s);
        if (allowed.Contains(Selected)) return;
        Selected.IsSelected = false;
        Selected = Sections.First(s => s.Page is DataStorageViewModel);
        Selected.IsSelected = true;
    }

    [RelayCommand]
    private async Task SelectAsync(SettingsSection section)
    {
        if (section.AdminOnly && Lock.IsUnlocked && !(Lock.CanOpenBranding && Lock.CanOpenUsers)) return;
        Selected.IsSelected = false;
        Selected = section;
        section.IsSelected = true;
        await section.Page.ActivateAsync();
    }

    public Task OpenStorageAsync() => SelectAsync(Sections.First(s => s.Page is DataStorageViewModel));

    public override Task ActivateAsync() => Lock.IsUnlocked ? Selected.Page.ActivateAsync() : Lock.TryOpenWithoutUsersAsync();
}
