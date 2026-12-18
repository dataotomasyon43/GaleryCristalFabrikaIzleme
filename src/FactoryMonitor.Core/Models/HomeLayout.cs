namespace FactoryMonitor.Core.Models;

/// <summary>Ana sayfadaki KPI kartının kimliği ve başlığı.</summary>
public sealed record HomeCardInfo(string Id, string Title);

/// <summary>Ayarlardaki bir kart: sıra listedeki konumdur.</summary>
public sealed record HomeCardSetting(string Id, bool Visible);

/// <summary>Ana sayfa KPI kartlarının sırası ve görünürlüğü. Varsayılan, mevcut düzendir.</summary>
public sealed record HomeLayout(IReadOnlyList<HomeCardSetting> Cards)
{
    public const string PowerId = "power", ElectricityTodayId = "electricityToday", GasTodayId = "gasToday",
        ElectricityMonthId = "electricityMonth", GasMonthId = "gasMonth", RunningId = "running";

    /// <summary>Mevcut kartlar, ana sayfadaki varsayılan sırayla.</summary>
    public static IReadOnlyList<HomeCardInfo> Catalog { get; } =
    [
        new(PowerId, "Toplam anlık güç"),
        new(ElectricityTodayId, "Bugün elektrik"),
        new(GasTodayId, "Bugün gaz"),
        new(ElectricityMonthId, "Bu ay elektrik"),
        new(GasMonthId, "Bu ay gaz"),
        new(RunningId, "Çalışan makine"),
    ];

    public static HomeLayout Default { get; } = new([.. Catalog.Select(c => new HomeCardSetting(c.Id, true))]);

    /// <summary>Görünür kartların kimlikleri, sırayla.</summary>
    public IEnumerable<string> VisibleIds => Cards.Where(c => c.Visible).Select(c => c.Id);

    /// <summary>
    /// Bilinmeyen ve tekrarlayan kimlikleri atar; listede olmayan kartları sona görünür olarak ekler.
    /// Böylece sonradan eklenen bir kart eski kayıtla kaybolmaz.
    /// </summary>
    public static HomeLayout Normalize(IEnumerable<HomeCardSetting>? stored)
    {
        var known = Catalog.Select(c => c.Id).ToHashSet();
        var result = new List<HomeCardSetting>();
        foreach (var s in stored ?? [])
            if (known.Contains(s.Id) && result.All(r => r.Id != s.Id)) result.Add(s);
        foreach (var c in Catalog)
            if (result.All(r => r.Id != c.Id)) result.Add(new HomeCardSetting(c.Id, true));
        return new HomeLayout(result);
    }

    /// <summary>Örn. "power:1,gasToday:0".</summary>
    public string Serialize() => string.Join(',', Cards.Select(c => $"{c.Id}:{(c.Visible ? 1 : 0)}"));

    /// <summary>Boş veya bozuk metin varsayılan düzeni verir.</summary>
    public static HomeLayout Parse(string? text)
    {
        var list = new List<HomeCardSetting>();
        foreach (var part in (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bits = part.Split(':');
            if (bits.Length == 2 && bits[0].Length > 0 && bits[1] is "0" or "1") list.Add(new HomeCardSetting(bits[0], bits[1] == "1"));
        }
        return Normalize(list);
    }

    public static string TitleOf(string id) => Catalog.First(c => c.Id == id).Title;
}
