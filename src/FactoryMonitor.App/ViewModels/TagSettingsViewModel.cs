using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Plc;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.App.ViewModels;

public sealed partial class TagSettingsViewModel(ConfigurationService service, IConnectionStore remote, ILogger<TagSettingsViewModel> logger)
    : EditorViewModel("Tag yönetimi", logger)
{
    [ObservableProperty] public partial IReadOnlyList<PlcConnection> Connections { get; set; } = [];
    [ObservableProperty] public partial PlcConnection? Connection { get; set; }
    [ObservableProperty] public partial ListCollectionView? Tags { get; set; }
    [ObservableProperty] public partial PlcTag? Selected { get; set; }
    [ObservableProperty] public partial string Filter { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";

    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Address { get; set; } = "";
    [ObservableProperty] public partial string Description { get; set; } = "";
    [ObservableProperty] public partial Option<TagDataType>? DataType { get; set; }
    [ObservableProperty] public partial IReadOnlyList<Option<TagDataType>> Types { get; set; } = [];
    [ObservableProperty] public partial Option<WordOrder> WordOrder { get; set; } = OrderOptions[0];
    [ObservableProperty] public partial string Scale { get; set; } = "1";
    [ObservableProperty] public partial string Offset { get; set; } = "0";
    [ObservableProperty] public partial string Unit { get; set; } = "";
    [ObservableProperty] public partial string Decimals { get; set; } = "0";
    [ObservableProperty] public partial Option<PollingGroup> Group { get; set; } = GroupOptions[0];
    [ObservableProperty] public partial bool IsActive { get; set; } = true;
    [ObservableProperty] public partial bool IsVerified { get; set; }

    private static readonly Option<WordOrder>[] OrderOptions =
        [new("Düşük word önce", Core.Enums.WordOrder.LowWordFirst), new("Yüksek word önce", Core.Enums.WordOrder.HighWordFirst)];
    private static readonly Option<PollingGroup>[] GroupOptions =
    [
        new("Durum (1 sn)", PollingGroup.FastDigital), new("Analog (2 sn)", PollingGroup.Analog), new("Enerji (3 sn)", PollingGroup.Energy),
        new("Gaz (5 sn)", PollingGroup.Gas), new("Yavaş (10 sn)", PollingGroup.Slow),
    ];
    public IReadOnlyList<Option<WordOrder>> Orders => OrderOptions;
    public IReadOnlyList<Option<PollingGroup>> Groups => GroupOptions;

    private PlcFamily Family => Connection?.Family ?? PlcFamily.SiemensS7;
    public bool ShowWordOrder => Family != PlcFamily.SiemensS7;
    public string AddressHint => TagOptions.Hint(Family);

    /// <summary>Makine ekranından gelindiğinde açılacak PLC.</summary>
    public int? RequestedConnection { get; set; }

    public override Task ActivateAsync() => GuardAsync(async () =>
    {
        var connection = RequestedConnection ?? Connection?.Id;
        RequestedConnection = null;
        Connections = await Task.Run(() => service.Store.GetConnectionsAsync());
        Connection = Connections.FirstOrDefault(c => c.Id == connection) ?? Connections.FirstOrDefault();
        await ReloadAsync(Selected?.Id);
    });

    partial void OnConnectionChanged(PlcConnection? value)
    {
        OnPropertyChanged(nameof(ShowWordOrder));
        OnPropertyChanged(nameof(AddressHint));
        if (value is not null) _ = GuardAsync(() => ReloadAsync(null));
    }

    partial void OnAddressChanged(string value)
    {
        if (DataType is { } type) DataType = Types.First(o => o.Value == TagOptions.Suggest(Family, value, type.Value));
    }

    partial void OnFilterChanged(string value)
    {
        Tags?.Refresh();
        UpdateSummary();
    }

    private async Task ReloadAsync(int? select)
    {
        if (Connection is not { } c) return;
        var tags = (await Task.Run(() => service.Store.GetTagsAsync())).Where(t => t.ConnectionId == c.Id).ToList();
        if (Connection != c) return;
        Tags = new ListCollectionView(tags) { Filter = Matches };
        UpdateSummary();
        Selected = tags.FirstOrDefault(t => t.Id == select);
        if (Selected is null) New();
    }

    private void UpdateSummary() => Summary = Tags is { } v ? $"{v.Count} tag" : "";

    private bool Matches(object o) => o is PlcTag t && Filter.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(f =>
        t.Name.Contains(f, StringComparison.CurrentCultureIgnoreCase) || t.Address.StartsWith(f, StringComparison.OrdinalIgnoreCase));

    partial void OnSelectedChanged(PlcTag? value)
    {
        if (value is not null) Load(value);
    }

    private void Load(PlcTag t)
    {
        DataType = null;
        (Name, Address, Description, Unit) = (t.Name, t.Address, t.Description ?? "", t.Unit ?? "");
        (Scale, Offset, Decimals) = (Format(t.Scale), Format(t.Offset), t.Decimals.ToString());
        Types = TagOptions.Types(Family);
        DataType = Types.FirstOrDefault(o => o.Value == t.DataType) ?? Types[0];
        WordOrder = OrderOptions.First(o => o.Value == t.WordOrder);
        Group = GroupOptions.First(o => o.Value == t.PollingGroup);
        (IsActive, IsVerified, IsConfirmingDelete) = (t.IsActive, t.Verification == TagVerification.VerifiedOnSite, false);
        Show(null);
    }

    [RelayCommand]
    private void New()
    {
        Selected = null;
        Load(new PlcTag { Name = "", Address = "", PollingGroup = PollingGroup.FastDigital });
    }

    /// <summary>Benzer tag'leri hızlı girmek için: form dolu kalır, kaydedince yeni tag olur.</summary>
    [RelayCommand]
    private void Duplicate()
    {
        Selected = null;
        (Name, IsVerified) = (Name + " kopya", false);
        Show("Adı ve adresi değiştirip kaydedin.");
    }

    [RelayCommand]
    private Task SaveAsync() => GuardAsync(async () =>
    {
        if (Draft() is not { } t) return;
        if (await Task.Run(() => service.SaveTagAsync(t)) is { } error) { Show(error, true); return; }
        await ReloadAsync(t.Id);
        Show("Kaydedildi. Birkaç saniye içinde okunmaya başlar.");
    });

    [RelayCommand]
    private Task DeleteAsync() => GuardAsync(async () =>
    {
        if (Selected is not { } t) return;
        if (!IsConfirmingDelete) { IsConfirmingDelete = true; Show("Silmeyi onaylamak için tekrar basın.", true); return; }
        IsConfirmingDelete = false;
        if (!await Task.Run(() => service.Store.DeleteTagAsync(t.Id)))
        {
            Show("Bu tag'in geçmiş kaydı var veya bir ekranda kullanılıyor, silinemez. \"Okunsun\" işaretini kaldırabilirsiniz.", true);
            return;
        }
        await ReloadAsync(null);
        Show($"\"{t.Name}\" silindi.");
    });

    /// <summary>Formdaki ayarlarla, kaydetmeden okur.</summary>
    [RelayCommand]
    private Task TestAsync() => GuardAsync(async () =>
    {
        if (Connection is not { } c || Draft() is not { } t) return;
        if (c.IpAddress is null) { Show("Önce PLC bağlantıları ekranından bu PLC'nin IP adresini girin.", true); return; }
        Show("Okunuyor…");
        var (result, error) = await remote.TestAsync(c, t.Address, t.RegisterCount);
        if (result is null) { Show(error, true); return; }
        if (!ShowWordOrder) t.WordOrder = Core.Enums.WordOrder.HighWordFirst;
        if (PlcAddress.TryParse(c.Family, t.Address, out var a) && a.TypeError(t.DataType) is { } typeError) { Show(typeError, true); return; }
        var value = RegisterDecoder.Decode([.. result.Registers], t);
        Show(t.DataType == TagDataType.Bool
            ? $"Okunan: {(value != 0 ? "1 (açık)" : "0 (kapalı)")}"
            : $"Okunan: {value.ToString("N" + t.Decimals)} {t.Unit}   (ham word: {string.Join(" | ", result.Registers)})");
    });

    private PlcTag? Draft()
    {
        if (Connection is not { } c) { Show("Önce bir PLC ekleyin.", true); return null; }
        if (DataType is not { } type) { Show("Veri tipini seçin.", true); return null; }
        if (!TryNumber(Scale, out var scale)) { Show("Ölçek sayı olmalıdır, örneğin 0,1.", true); return null; }
        if (!TryNumber(Offset, out var offset)) { Show("Offset sayı olmalıdır.", true); return null; }
        if (!int.TryParse(Decimals, out var decimals)) { Show("Ondalık basamak 0 ile 6 arasında olmalıdır.", true); return null; }
        var old = Selected;
        var sameSource = old is not null && old.Address.Equals(Address.Trim(), StringComparison.OrdinalIgnoreCase)
            && old.DataType == type.Value && (old.WordOrder == WordOrder.Value || !ShowWordOrder) && old.Scale == scale && old.Offset == offset;
        return new PlcTag
        {
            Id = old?.Id ?? 0, ConnectionId = c.Id, Name = Name.Trim(), Address = Address.Trim(),
            Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(), Unit = string.IsNullOrWhiteSpace(Unit) ? null : Unit.Trim(),
            DataType = type.Value, WordOrder = WordOrder.Value, ByteOrder = old?.ByteOrder ?? ByteOrder.BigEndian, Scale = scale, Offset = offset,
            Decimals = decimals, PollingGroup = Group.Value, IsActive = IsActive,
            Verification = IsVerified ? TagVerification.VerifiedOnSite
                : sameSource && old!.Verification == TagVerification.FromProjectFiles ? TagVerification.FromProjectFiles : TagVerification.Unverified,
        };
    }
}
