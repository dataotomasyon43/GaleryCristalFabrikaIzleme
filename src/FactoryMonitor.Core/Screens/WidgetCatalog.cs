using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Screens;

public static class WidgetKeys
{
    public const string Title = "title", Text = "text", Unit = "unit", Decimals = "decimals", Min = "min", Max = "max",
        AlarmLow = "alarmLow", AlarmHigh = "alarmHigh", Color = "color", ActiveColor = "activeColor", AlarmColor = "alarmColor",
        FontSize = "fontSize", Background = "background", Border = "border", Align = "align", OnText = "onText", OffText = "offText",
        ValueTag = "valueTag", Rows = "rows", Minutes = "minutes", Image = "image", Stale = "stale",
        VisibleTag = "visibleTag", VisibleWhen = "visibleWhen", VisibleValue = "visibleValue",
        Card = "card", Chart = "chart", Machine = "machine";
}

public enum PropertyKind { Text, Number, Choice, Color, Tag, TagList, Image, Machine }

public sealed record PropertyChoice(string Value, string Label);

public sealed record PropertyDefinition(string Key, string Label, PropertyKind Kind, string Group, IReadOnlyList<PropertyChoice> Choices);

/// <param name="Type">Veritabanında saklanan anahtar; sonradan değiştirilmez.</param>
public sealed record WidgetDefinition(
    string Type, string Label, string Icon, string Category, double Width, double Height, bool UsesTag,
    IReadOnlyList<PropertyDefinition> Properties, IReadOnlyDictionary<string, string> Defaults);

/// <summary>Gösterge kütüphanesi. Yeni tür eklemek için buraya bir satır ve Designer projesine bir çizim eklemek yeterlidir.</summary>
public static class WidgetCatalog
{
    public const string Value = "value", Counter = "counter", Energy = "energy", Gas = "gas", Gauge = "gauge", Pressure = "pressure", Speed = "speed",
        Bar = "bar", Temperature = "temperature", Trend = "trend", Table = "table", Lamp = "lamp", Motor = "motor", Fan = "fan", Pump = "pump",
        Valve = "valve", Silo = "silo", Conveyor = "conveyor", Elevator = "elevator", Status = "status", Image = "image", Heading = "heading", Label = "text", Divider = "divider",
        HomeKpi = "homeKpi", HomeMachine = "homeMachine", HomeMachines = "homeMachines", HomeChart = "homeChart";

    /// <summary>Yalnız ana sayfa tasarımında kullanılan göstergeler.</summary>
    public const string HomeCategory = "Ana sayfa";

    /// <summary>Temadaki renkler; ekranlar uygulamanın görünümünden kopmaz.</summary>
    public static IReadOnlyList<PropertyChoice> Colors { get; } =
    [
        new("TextPrimary", "Beyaz"), new("TextSecondary", "Gri"), new("Idle", "Koyu gri"), new("PrimaryLight", "Mavi"), new("Success", "Yeşil"),
        new("Warning", "Turuncu"), new("Danger", "Kırmızı"), new("Accent", "Bordo"),
    ];

    private const string General = "Genel", Data = "Veri", Look = "Görünüm", Limits = "Sınırlar", Visibility = "Görünürlük";

    private static readonly Dictionary<string, PropertyDefinition> All = new PropertyDefinition[]
    {
        P(WidgetKeys.Title, "Başlık", PropertyKind.Text, General),
        P(WidgetKeys.Text, "Metin", PropertyKind.Text, General),
        P(WidgetKeys.Image, "Resim", PropertyKind.Image, General),
        P(WidgetKeys.Rows, "Satırlar", PropertyKind.TagList, Data),
        P(WidgetKeys.ValueTag, "Ek değer (isteğe bağlı)", PropertyKind.Tag, Data),
        P(WidgetKeys.Unit, "Birim (boşsa tag'den)", PropertyKind.Text, Data),
        P(WidgetKeys.Decimals, "Ondalık (boşsa tag'den)", PropertyKind.Number, Data),
        P(WidgetKeys.OnText, "Açıkken yazı", PropertyKind.Text, Data),
        P(WidgetKeys.OffText, "Kapalıyken yazı", PropertyKind.Text, Data),
        P(WidgetKeys.Minutes, "Süre", PropertyKind.Choice, Data, ("5", "5 dakika"), ("15", "15 dakika"), ("60", "1 saat"), ("240", "4 saat")),
        P(WidgetKeys.Stale, "Bağlantı kopunca", PropertyKind.Choice, Data, ("dim", "Son değer soluk kalsın"), ("hide", "Değer gösterilmesin")),
        P(WidgetKeys.Min, "En az", PropertyKind.Number, Limits),
        P(WidgetKeys.Max, "En çok", PropertyKind.Number, Limits),
        P(WidgetKeys.AlarmLow, "Alt alarm sınırı", PropertyKind.Number, Limits),
        P(WidgetKeys.AlarmHigh, "Üst alarm sınırı", PropertyKind.Number, Limits),
        P(WidgetKeys.Color, "Normal renk", PropertyKind.Color, Look),
        P(WidgetKeys.ActiveColor, "Aktif renk", PropertyKind.Color, Look),
        P(WidgetKeys.AlarmColor, "Alarm rengi", PropertyKind.Color, Look),
        P(WidgetKeys.FontSize, "Yazı boyutu", PropertyKind.Number, Look),
        P(WidgetKeys.Align, "Hizalama", PropertyKind.Choice, Look, ("left", "Sola"), ("center", "Ortaya"), ("right", "Sağa")),
        P(WidgetKeys.Background, "Arka plan", PropertyKind.Choice, Look, ("panel", "Panel"), ("raised", "Açık panel"), ("none", "Yok")),
        P(WidgetKeys.Border, "Kenarlık", PropertyKind.Choice, Look, ("line", "Var"), ("none", "Yok")),
        P(WidgetKeys.VisibleTag, "Koşul tag'i (boşsa hep görünür)", PropertyKind.Tag, Visibility),
        P(WidgetKeys.VisibleWhen, "Şu durumda görünsün", PropertyKind.Choice, Visibility,
            ("on", "Açıkken (sıfırdan farklı)"), ("off", "Kapalıyken (sıfır)"), ("gt", "Değerden büyükken"), ("lt", "Değerden küçükken")),
        P(WidgetKeys.VisibleValue, "Karşılaştırma değeri", PropertyKind.Number, Visibility),
        P(WidgetKeys.Card, "Kart", PropertyKind.Choice, Data, [.. HomeLayout.Catalog.Select(c => (c.Id, c.Title))]),
        P(WidgetKeys.Chart, "Grafik", PropertyKind.Choice, Data,
            (HomeScreen.Last24hChart, HomeScreen.ChartTitle(HomeScreen.Last24hChart)), (HomeScreen.TodayByMachineChart, HomeScreen.ChartTitle(HomeScreen.TodayByMachineChart))),
        P(WidgetKeys.Machine, "Makine", PropertyKind.Machine, Data),
    }.ToDictionary(p => p.Key);

    private static readonly string[] Numeric = [WidgetKeys.Title, WidgetKeys.Unit, WidgetKeys.Decimals, WidgetKeys.Stale, WidgetKeys.AlarmLow, WidgetKeys.AlarmHigh,
        WidgetKeys.Color, WidgetKeys.AlarmColor, WidgetKeys.FontSize, WidgetKeys.Background, WidgetKeys.Border];
    private static readonly string[] Ranged = [.. Numeric, WidgetKeys.Min, WidgetKeys.Max];
    private static readonly string[] Digital = [WidgetKeys.Title, WidgetKeys.OnText, WidgetKeys.OffText, WidgetKeys.Stale, WidgetKeys.Color, WidgetKeys.ActiveColor,
        WidgetKeys.FontSize, WidgetKeys.Background, WidgetKeys.Border];
    private static readonly string[] Equipment = [.. Digital, WidgetKeys.ValueTag];

    private const string Values = "Değer", States = "Durum", Others = "Düzen";

    public static IReadOnlyList<WidgetDefinition> Definitions { get; } =
    [
        W(Value, "Sayısal değer", "Hash", Values, 240, 110, true, Numeric),
        W(Counter, "Sayaç", "Binary", Values, 280, 110, true, Numeric),
        W(Energy, "Enerji", "Zap", Values, 240, 110, true, Numeric),
        W(Gas, "Gaz", "Flame", Values, 240, 110, true, Numeric, (WidgetKeys.Color, "Warning")),
        W(Gauge, "Analog gösterge", "Gauge", Values, 220, 200, true, Ranged, (WidgetKeys.Color, "PrimaryLight")),
        W(Pressure, "Basınç", "CircleGauge", Values, 220, 200, true, Ranged, (WidgetKeys.Title, "Basınç"), (WidgetKeys.Max, "10"), (WidgetKeys.Color, "PrimaryLight")),
        W(Speed, "Devir", "Gauge", Values, 220, 200, true, Ranged, (WidgetKeys.Title, "Devir"), (WidgetKeys.Max, "3000"), (WidgetKeys.Color, "PrimaryLight")),
        W(Temperature, "Sıcaklık", "Thermometer", Values, 140, 240, true, Ranged, (WidgetKeys.Title, "Sıcaklık"), (WidgetKeys.Max, "200"), (WidgetKeys.Color, "Warning")),
        W(Bar, "Bar gösterge", "ChartColumn", Values, 320, 90, true, Ranged, (WidgetKeys.Color, "PrimaryLight")),
        W(Trend, "Trend grafik", "ChartLine", Values, 480, 240, true, [.. Ranged, WidgetKeys.Minutes], (WidgetKeys.Color, "PrimaryLight")),
        W(Table, "Tablo", "Table", Values, 360, 260, false, [WidgetKeys.Title, WidgetKeys.Rows, WidgetKeys.Stale, WidgetKeys.FontSize, WidgetKeys.Background, WidgetKeys.Border]),
        W(Lamp, "Durum lambası", "Lightbulb", States, 220, 60, true, Digital),
        W(Motor, "Motor", "Cog", States, 160, 170, true, Equipment, (WidgetKeys.Title, "Motor")),
        W(Fan, "Fan", "Fan", States, 160, 170, true, Equipment, (WidgetKeys.Title, "Fan")),
        W(Pump, "Pompa", "Droplets", States, 160, 170, true, Equipment, (WidgetKeys.Title, "Pompa")),
        W(Valve, "Vana", "Waypoints", States, 160, 170, true, Equipment, (WidgetKeys.Title, "Vana"), (WidgetKeys.OnText, "Açık"), (WidgetKeys.OffText, "Kapalı")),
        W(Silo, "Silo", "Cylinder", States, 160, 170, true, Equipment, (WidgetKeys.Title, "Silo")),
        W(Conveyor, "Konveyör", "MoveRight", States, 160, 170, true, Equipment, (WidgetKeys.Title, "Konveyör")),
        W(Elevator, "Elevatör", "ArrowUpDown", States, 160, 170, true, Equipment, (WidgetKeys.Title, "Elevatör")),
        W(Status, "Durum paneli", "Activity", States, 460, 80, false, [WidgetKeys.Background, WidgetKeys.Border]),
        W(Image, "Makine görseli", "Image", Others, 480, 320, false, [WidgetKeys.Image, WidgetKeys.Background, WidgetKeys.Border], (WidgetKeys.Background, "none"), (WidgetKeys.Border, "none")),
        W(Heading, "Başlık", "Heading", Others, 360, 40, false, TextKeys, (WidgetKeys.Text, "Başlık"), (WidgetKeys.FontSize, "22")),
        W(Label, "Metin", "Type", Others, 260, 60, false, TextKeys, (WidgetKeys.Text, "Metin"), (WidgetKeys.FontSize, "14"), (WidgetKeys.Color, "TextSecondary")),
        W(Divider, "Ayırıcı", "Minus", Others, 480, 10, false, [WidgetKeys.Color], (WidgetKeys.Color, "Idle")),
        W(HomeKpi, "KPI kartı", "LayoutDashboard", HomeCategory, 250, 110, false,
            [WidgetKeys.Card, WidgetKeys.Title, WidgetKeys.Color, WidgetKeys.FontSize, WidgetKeys.Background, WidgetKeys.Border], (WidgetKeys.Card, HomeLayout.PowerId)),
        W(HomeMachine, "Makine kutusu", "Cog", HomeCategory, 330, 220, false, [WidgetKeys.Machine]),
        W(HomeMachines, "Bütün makineler", "Activity", HomeCategory, 1552, 440, false, [WidgetKeys.Background, WidgetKeys.Border],
            (WidgetKeys.Background, "none"), (WidgetKeys.Border, "none")),
        W(HomeChart, "Ana sayfa grafiği", "ChartColumn", HomeCategory, 768, 300, false,
            [WidgetKeys.Chart, WidgetKeys.Title, WidgetKeys.Background, WidgetKeys.Border], (WidgetKeys.Chart, HomeScreen.Last24hChart)),
    ];

    /// <summary>Ana sayfada makineye bağlı tag yoktur; durum göstergeleri makine ekranına aittir.</summary>
    public static bool IsForHome(WidgetDefinition d) => d.Category is HomeCategory or Values or Others;

    public static bool IsForMachine(WidgetDefinition d) => d.Category != HomeCategory;

    private static string[] TextKeys => [WidgetKeys.Text, WidgetKeys.FontSize, WidgetKeys.Color, WidgetKeys.Align];

    private static readonly Dictionary<string, WidgetDefinition> ByType = Definitions.ToDictionary(d => d.Type);

    /// <summary>Daha yeni bir sürümle kaydedilmiş, bu sürümün tanımadığı tür için null döner.</summary>
    public static WidgetDefinition? Find(string type) => ByType.GetValueOrDefault(type);

    private static PropertyDefinition P(string key, string label, PropertyKind kind, string group, params (string Value, string Label)[] choices) =>
        new(key, label, kind, group, kind == PropertyKind.Color ? Colors : [.. choices.Select(c => new PropertyChoice(c.Value, c.Label))]);

    private static WidgetDefinition W(string type, string label, string icon, string category, double width, double height, bool usesTag,
        IEnumerable<string> keys, params (string Key, string Value)[] defaults)
    {
        var values = new Dictionary<string, string>
        {
            [WidgetKeys.Color] = usesTag && category == States ? "Idle" : "TextPrimary", [WidgetKeys.ActiveColor] = "Success", [WidgetKeys.AlarmColor] = "Danger",
            [WidgetKeys.Background] = "panel", [WidgetKeys.Border] = "line", [WidgetKeys.Stale] = "dim", [WidgetKeys.Align] = "left",
            [WidgetKeys.Min] = "0", [WidgetKeys.Max] = "100", [WidgetKeys.Minutes] = "15", [WidgetKeys.VisibleWhen] = "on",
            [WidgetKeys.OnText] = type == Lamp ? "Açık" : "Çalışıyor", [WidgetKeys.OffText] = type == Lamp ? "Kapalı" : "Duruyor",
        };
        foreach (var (key, value) in defaults) values[key] = value;
        // Trend sınırları boşsa grafiğe göre ayarlanır.
        if (type == Trend) { values.Remove(WidgetKeys.Min); values.Remove(WidgetKeys.Max); }
        string[] common = [WidgetKeys.VisibleTag, WidgetKeys.VisibleWhen, WidgetKeys.VisibleValue];
        var wanted = keys.Concat(common).ToHashSet();
        return new(type, label, icon, category, width, height, usesTag, [.. All.Values.Where(p => wanted.Contains(p.Key))], values);
    }
}
