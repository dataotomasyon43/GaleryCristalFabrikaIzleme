using System.Collections.Immutable;
using System.Globalization;

namespace FactoryMonitor.Core.Screens;

/// <summary>Ekrandaki bir göstergenin değişmez tanımı. Listedeki sırası katman sırasıdır.</summary>
public sealed record ScreenItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Type { get; init; }
    public int? TagId { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public bool IsLocked { get; init; }
    public Guid? GroupId { get; init; }
    public ImmutableDictionary<string, string> Properties { get; init; } = ImmutableDictionary<string, string>.Empty;

    public double Right => X + Width;
    public double Bottom => Y + Height;

    /// <summary>Boşsa bileşenin varsayılanı döner.</summary>
    public string? Text(string key) => Properties.GetValueOrDefault(key) ?? WidgetCatalog.Find(Type)?.Defaults.GetValueOrDefault(key);

    public double? Number(string key) =>
        double.TryParse(Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : null;

    public int? Integer(string key) => int.TryParse(Text(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    public IReadOnlyList<int> TagList(string key) => [.. (Text(key) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(s => int.TryParse(s, out var id) ? id : 0).Where(id => id > 0)];

    /// <summary>Boş değer varsayılana döner. Yazı alanları istisnadır: varsayılan başlık da silinebilir.</summary>
    public ScreenItem With(string key, string? value)
    {
        var keepEmpty = value == "" && key is WidgetKeys.Title or WidgetKeys.Text or WidgetKeys.OnText or WidgetKeys.OffText
            && !string.IsNullOrEmpty(WidgetCatalog.Find(Type)?.Defaults.GetValueOrDefault(key));
        return this with { Properties = value is null || value == "" && !keepEmpty ? Properties.Remove(key) : Properties.SetItem(key, value) };
    }

    /// <summary>Göstergenin okuduğu bütün tag'ler.</summary>
    public IEnumerable<int> TagIds()
    {
        if (TagId is { } main) yield return main;
        foreach (var key in (string[])[WidgetKeys.ValueTag, WidgetKeys.VisibleTag])
            if (Integer(key) is { } id) yield return id;
        foreach (var id in TagList(WidgetKeys.Rows)) yield return id;
    }

    /// <summary>Tag numaralarını değiştirir; karşılığı olmayan bağlantı boşaltılır. Başka makineye kopyalarken kullanılır.</summary>
    public ScreenItem MapTags(Func<int, int?> map)
    {
        var item = this with { TagId = TagId is { } id ? map(id) : null };
        foreach (var key in (string[])[WidgetKeys.ValueTag, WidgetKeys.VisibleTag])
            if (Integer(key) is { } old) item = item.With(key, map(old)?.ToString(CultureInfo.InvariantCulture));
        return TagList(WidgetKeys.Rows) is { Count: > 0 } rows
            ? item.With(WidgetKeys.Rows, string.Join(',', rows.Select(map).OfType<int>())) : item;
    }
}
