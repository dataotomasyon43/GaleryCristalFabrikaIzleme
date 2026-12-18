using System.Collections.Concurrent;
using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.Application.Screens;

/// <param name="Key">Makineden bağımsız anlam (enerji ölçümü veya tag adı); ekran başka makineye bununla taşınır.</param>
public sealed record ScreenTag(int Id, string Key, string Label, string Group, string? Unit, bool IsBit);

public sealed class ScreenService(IScreenStore store, IConfigurationStore configuration, IHistoryStore history, TrendHistory trends, TimeProvider time)
{
    private Dictionary<int, (int LayoutId, IReadOnlyList<ScreenItem> Items)> _published = [];
    private readonly ConcurrentDictionary<int, bool> _seeded = new();

    public IScreenStore Store => store;
    public TrendHistory Trends => trends;

    /// <summary>Yayındaki ekran yoksa null; makine standart ekranla gösterilir.</summary>
    public IReadOnlyList<ScreenItem>? Published(int machineId) => _published.TryGetValue(machineId, out var p) ? p.Items : null;

    /// <summary>Yayınlar değiştiyse yeniden yükler.</summary>
    public async Task RefreshAsync(CancellationToken ct = default)
    {
        var current = (await store.GetVersionsAsync(ct)).Where(v => v.Status == LayoutStatus.Published).ToList();
        if (current.Count == _published.Count && current.All(v => _published.TryGetValue(v.MachineId, out var p) && p.LayoutId == v.LayoutId)) return;
        var next = new Dictionary<int, (int, IReadOnlyList<ScreenItem>)>();
        foreach (var v in current) next[v.MachineId] = (v.LayoutId, await store.LoadAsync(v.LayoutId, ct));
        _published = next;
    }

    /// <summary>İstenen tag'leri ve yayındaki trendlerin tag'lerini okur; trend geçmişi ekran kapalıyken de birikir.</summary>
    public async Task<IReadOnlyDictionary<int, Reading>> ReadAsync(IEnumerable<ScreenItem> items, CancellationToken ct = default)
    {
        var list = items.ToList();
        var trendTags = _published.Values.SelectMany(p => p.Items).Concat(list).Where(i => i.Type == WidgetCatalog.Trend).Select(i => i.TagId).OfType<int>().ToHashSet();
        var ids = list.SelectMany(i => i.TagIds()).Concat(trendTags).ToHashSet();
        if (ids.Count == 0) return new Dictionary<int, Reading>();
        var now = time.GetUtcNow().UtcDateTime;
        foreach (var id in trendTags)
        {
            // İlk okumada son 4 saat kayıtlı örneklerden doldurulur; açılış sonrası boş grafik kalmaz.
            if (!_seeded.TryAdd(id, true)) continue;
            try
            {
                var stored = await history.GetTagHistoryAsync(id, now - TrendHistory.Length, ct);
                trends.Seed(id, stored.Select(s => new TrendPoint(s.TimestampUtc, s.Value!.Value)));
            }
            catch
            {
                _seeded.TryRemove(id, out _);
                throw;
            }
        }
        var readings = (await store.GetLiveAsync(ids, ct)).ToDictionary(t => t.TagId, t => DashboardService.ToReading(t.Live, t.Unit, t.Decimals, now));
        foreach (var id in trendTags) if (readings.TryGetValue(id, out var r)) trends.Record(id, r);
        return readings;
    }

    /// <summary>Makinenin ekranında kullanılabilecek tag'ler: kendi PLC'si, enerji ve gaz ölçümleri, fabrika toplamı.</summary>
    public async Task<IReadOnlyList<ScreenTag>> GetTagsAsync(int machineId, CancellationToken ct = default)
    {
        var tags = (await configuration.GetTagsAsync(ct)).Where(t => t.IsActive).ToList();
        var result = new List<ScreenTag>(await GetMappedAsync(machineId, "Elektrik", "Gaz", "", ct));
        var mapped = result.Select(t => t.Id).ToHashSet();
        result.InsertRange(0, tags.Where(t => t.Connection?.MachineId == machineId && !mapped.Contains(t.Id))
            .Select(t => Create(t, "T:" + t.Name, t.Name, "Makine PLC'si")));
        result.AddRange(await GetHomeTagsAsync(ct));
        return result;
    }

    /// <summary>Ana sayfada kullanılabilecek tag'ler: fabrika toplamı enerji ve gaz ölçümleri.</summary>
    public Task<IReadOnlyList<ScreenTag>> GetHomeTagsAsync(CancellationToken ct = default) => GetMappedAsync(null, "Fabrika elektrik", "Fabrika gaz", "F", ct);

    private async Task<IReadOnlyList<ScreenTag>> GetMappedAsync(int? owner, string energyGroup, string gasGroup, string prefix, CancellationToken ct)
    {
        var result = new List<ScreenTag>();
        var energy = await configuration.GetEnergyMappingsAsync(owner, ct);
        result.AddRange(MetricCatalog.Energy.Select(m => (m, t: energy.FirstOrDefault(e => e.Metric == m.Energy)?.Tag))
            .Where(x => x.t is { IsActive: true }).Select(x => Create(x.t!, $"{prefix}E:{x.m.Energy}", x.m.Label, energyGroup)));
        var gas = await configuration.GetGasMappingsAsync(owner, ct);
        result.AddRange(MetricCatalog.Gas.Select(m => (m, t: gas.FirstOrDefault(g => g.Metric == m.Gas)?.Tag))
            .Where(x => x.t is { IsActive: true }).Select(x => Create(x.t!, $"{prefix}G:{x.m.Gas}", x.m.Label, gasGroup)));
        return result;
    }

    private static ScreenTag Create(PlcTag t, string key, string label, string group) => new(t.Id, key, label, group, t.Unit, t.DataType == TagDataType.Bool);

    /// <summary>Başka makinenin ekranını, tag bağlantılarını bu makinedeki karşılıklarına çevirerek kopyalar.</summary>
    /// <returns>Karşılığı bulunamayan, boş bırakılan bağlantı sayısı da döner.</returns>
    public async Task<(IReadOnlyList<ScreenItem> Items, int Missing)> CopyFromAsync(int layoutId, int sourceMachineId, int targetMachineId, CancellationToken ct = default)
    {
        var keys = (await GetTagsAsync(sourceMachineId, ct)).ToDictionary(t => t.Id, t => t.Key);
        var targets = (await GetTagsAsync(targetMachineId, ct)).GroupBy(t => t.Key).ToDictionary(g => g.Key, g => g.First().Id);
        var missing = 0;
        var items = (await store.LoadAsync(layoutId, ct)).Select(i => i.MapTags(id =>
        {
            if (keys.TryGetValue(id, out var key) && targets.TryGetValue(key, out var target)) return target;
            missing++;
            return null;
        })).ToList();
        return (items, missing);
    }

    /// <summary>Makinede tanımlı tag'lerden başlangıç ekranı hazırlar.</summary>
    public static IReadOnlyList<ScreenItem> CreateTemplate(IReadOnlyList<ScreenTag> tags)
    {
        var items = new List<ScreenItem>();
        ScreenItem New(string type, double x, double y, double w, double h, int? tag = null, string? title = null) =>
            new ScreenItem { Type = type, X = x, Y = y, Width = w, Height = h, TagId = tag }.With(WidgetKeys.Title, title);
        ScreenTag? Find(string key) => tags.FirstOrDefault(t => t.Key == key);

        items.Add(New(WidgetCatalog.Status, 20, 20, 1560, 70));

        (string Type, string Key, string Title)[] cards =
        [
            (WidgetCatalog.Value, "E:ActivePower", "Anlık güç"), (WidgetCatalog.Energy, "E:CurrentHour", "Bu saat"), (WidgetCatalog.Energy, "E:Today", "Bugün"),
            (WidgetCatalog.Energy, "E:CurrentMonth", "Bu ay"), (WidgetCatalog.Gas, "G:Today", "Bugün gaz"), (WidgetCatalog.Gas, "G:CurrentMonth", "Bu ay gaz"),
            (WidgetCatalog.Counter, "E:Total", "Sayaç toplamı"),
        ];
        var present = cards.Where(c => Find(c.Key) is not null).Take(6).ToList();
        var width = present.Count == 0 ? 0 : Math.Floor((1560 - 20.0 * (present.Count - 1)) / present.Count / 10) * 10;
        for (var i = 0; i < present.Count; i++)
            items.Add(New(present[i].Type, 20 + i * (width + 20), 110, i == present.Count - 1 ? 1560 - i * (width + 20) : width, 120, Find(present[i].Key)!.Id, present[i].Title)
                .With(WidgetKeys.Decimals, present[i].Type == WidgetCatalog.Counter ? "0" : "1"));

        // Sol: trend ve faz barları. Sağ: makinenin kendi PLC'si.
        var own = tags.Where(t => t.Key.StartsWith("T:", StringComparison.Ordinal)).ToList();
        var left = own.Count > 0 ? 1040.0 : 1560;
        if ((Find("E:ActivePower") ?? Find("E:CurrentAverage")) is { } trend)
            items.Add(New(WidgetCatalog.Trend, 20, 250, left, 350, trend.Id, trend.Label));
        string[] phases = ["E:CurrentL1", "E:CurrentL2", "E:CurrentL3", "E:VoltageL1", "E:VoltageL2", "E:VoltageL3"];
        var cell = Math.Floor((left - 40) / 3 / 10) * 10;
        for (var i = 0; i < phases.Length; i++)
            if (Find(phases[i]) is { } t)
                items.Add(New(WidgetCatalog.Bar, 20 + i % 3 * (cell + 20), 620 + i / 3 * 130, cell, 110, t.Id, t.Label).With(WidgetKeys.Max, "500"));

        var y = 250.0;
        foreach (var t in own.Where(t => t.IsBit).Take(6))
        {
            items.Add(New(WidgetCatalog.Lamp, 1080, y, 500, 50, t.Id, t.Label));
            y += 60;
        }
        if (own.Where(t => !t.IsBit).ToList() is { Count: > 0 } analog)
            items.Add(New(WidgetCatalog.Table, 1080, y, 500, 860 - y, null, "Makine PLC'si").With(WidgetKeys.Rows, string.Join(',', analog.Select(t => t.Id))));
        return items;
    }
}
