using FactoryMonitor.Application.Screens;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.IntegrationTests;

public sealed class ScreenStoreTests : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _dir = Directory.CreateTempSubdirectory("fm-screen").FullName;
    private ScreenStore _store = null!;
    private ConfigurationStore _config = null!;
    private ScreenService _service = null!;
    private CollectorStore _collector = null!;
    private int _machine, _other;

    public async ValueTask InitializeAsync()
    {
        var factory = new MonitorDbContextFactory(Path.Combine(_dir, "t.db"));
        await new DatabaseManager(factory, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance), NullLogger<DatabaseManager>.Instance).InitializeAsync(Ct);
        (_store, _config, _collector) = (new ScreenStore(factory), new ConfigurationStore(factory), new CollectorStore(factory));
        _service = new ScreenService(_store, _config, new HistoryStore(factory), new TrendHistory(), TimeProvider.System);
        var machines = await _config.GetMachinesAsync(Ct);
        (_machine, _other) = (machines.Single(m => m.Code == "FELDSPAT").Id, machines.Single(m => m.Code == "KIRICI").Id);
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
        return ValueTask.CompletedTask;
    }

    private static ScreenItem Item(string type = WidgetCatalog.Value, int? tag = null) => new() { Type = type, TagId = tag, X = 10, Y = 20, Width = 100, Height = 50 };

    private async Task<ScreenStoreSnapshot> StateAsync() =>
        new([.. (await _store.GetVersionsAsync(Ct)).Where(v => v.MachineId == _machine).OrderBy(v => v.Version).Select(v => (v.Version, v.Status, v.WidgetCount))]);
    private sealed record ScreenStoreSnapshot(IReadOnlyList<(int, LayoutStatus, int)> Versions);

    [Fact]
    public async Task Content_round_trips()
    {
        var group = Guid.NewGuid();
        var tag = (await _config.GetTagsAsync(Ct))[0].Id;
        ScreenItem[] items =
        [
            Item(WidgetCatalog.Gauge, tag).With(WidgetKeys.Title, "Basınç ığüş") with { GroupId = group, IsLocked = true },
            Item(WidgetCatalog.Heading) with { GroupId = group, X = 12.5 }, Item("gelecek-surum", 999_999),
        ];
        await _store.SaveDraftAsync(_machine, items, Ct);
        var loaded = await _store.LoadAsync((await _store.GetVersionsAsync(Ct)).Single().LayoutId, Ct);
        Assert.Equal(items.Select(i => (i.Type, i.X, i.Y, i.Width, i.Height, i.IsLocked)), loaded.Select(i => (i.Type, i.X, i.Y, i.Width, i.Height, i.IsLocked)));
        Assert.Equal([tag, null, null], loaded.Select(i => i.TagId));
        Assert.Equal("Basınç ığüş", loaded[0].Text(WidgetKeys.Title));
        Assert.True(loaded[0].GroupId is not null && loaded[0].GroupId == loaded[1].GroupId && loaded[2].GroupId is null);
    }

    [Fact]
    public async Task Draft_does_not_change_the_published_screen()
    {
        await _store.SaveDraftAsync(_machine, [Item()], Ct);
        await _store.SaveDraftAsync(_machine, [Item(), Item() with { GroupId = Guid.NewGuid() }], Ct);
        Assert.Equal([(1, LayoutStatus.Draft, 2)], (await StateAsync()).Versions);
        await _service.RefreshAsync(Ct);
        Assert.Null(_service.Published(_machine));

        await _store.PublishAsync(_machine, [Item(), Item()], Ct);
        await _store.SaveDraftAsync(_machine, [], Ct);
        Assert.Equal([(1, LayoutStatus.Published, 2), (2, LayoutStatus.Draft, 0)], (await StateAsync()).Versions);
        await _service.RefreshAsync(Ct);
        Assert.Equal(2, _service.Published(_machine)!.Count);

        await _store.PublishAsync(_machine, [Item()], Ct);
        Assert.Equal([(1, LayoutStatus.Archived, 2), (2, LayoutStatus.Published, 1)], (await StateAsync()).Versions);
        await _service.RefreshAsync(Ct);
        Assert.Single(_service.Published(_machine)!);

        await _store.UnpublishAsync(_machine, Ct);
        await _service.RefreshAsync(Ct);
        Assert.Null(_service.Published(_machine));
    }

    [Fact]
    public async Task Old_versions_are_limited()
    {
        for (var i = 0; i < 24; i++) await _store.PublishAsync(_machine, [Item()], Ct);
        var versions = (await StateAsync()).Versions;
        Assert.Equal(21, versions.Count);
        Assert.Equal((24, LayoutStatus.Published, 1), versions[^1]);
    }

    [Fact]
    public async Task Template_uses_defined_measurements_and_fits()
    {
        foreach (var machine in await _config.GetMachinesAsync(Ct))
        {
            var tags = await _service.GetTagsAsync(machine.Id, Ct);
            var items = ScreenService.CreateTemplate(tags);
            Assert.InRange(items.Count, 8, 40);
            Assert.All(items, i => Assert.True(i is { X: >= 0, Y: >= 0, Right: <= 1600, Bottom: <= 900 }));
            Assert.All(items.Where(i => WidgetCatalog.Find(i.Type)!.UsesTag), i => Assert.Contains(tags, t => t.Id == i.TagId));
        }
    }

    [Fact]
    public async Task Copy_translates_tags_to_the_other_machine()
    {
        var source = await _service.GetTagsAsync(_machine, Ct);
        int Id(string key) => source.Single(t => t.Key == key).Id;
        await _store.PublishAsync(_machine,
        [
            Item(tag: Id("E:Today")), Item(WidgetCatalog.Gas, Id("G:Today")),
            Item(WidgetCatalog.Table).With(WidgetKeys.Rows, $"{Id("E:Total")},{Id("G:Total")}"), Item(tag: Id("FE:Today")),
        ], Ct);
        var (items, missing) = await _service.CopyFromAsync((await _store.GetVersionsAsync(Ct)).Single().LayoutId, _machine, _other, Ct);
        var target = (await _service.GetTagsAsync(_other, Ct)).ToDictionary(t => t.Key, t => t.Id);
        Assert.Equal([target["E:Today"], null, null, target["FE:Today"]], items.Select(i => i.TagId));
        Assert.Equal([target["E:Total"]], items[2].TagList(WidgetKeys.Rows));
        Assert.Equal(2, missing);
    }

    [Fact]
    public async Task Readings_feed_widgets_and_published_trends()
    {
        var tags = await _service.GetTagsAsync(_machine, Ct);
        var (a, b) = (tags.Single(t => t.Key == "E:Today").Id, tags.Single(t => t.Key == "E:CurrentAverage").Id);
        await _store.PublishAsync(_machine, [Item(WidgetCatalog.Trend, b)], Ct);
        await _service.RefreshAsync(Ct);
        await _collector.WriteLiveAsync([.. new[] { a, b }.Select(i => new LiveValue { TagId = i, Value = i, Quality = DataQuality.Good, ReadAtUtc = DateTime.UtcNow })], Ct);
        var r = await _service.ReadAsync([Item(tag: a)], Ct);
        Assert.Equal((a, "kWh", true), ((int)r[a].Value!.Value, r[a].Unit, r[a].IsValid));
        Assert.Single(_service.Trends.Get(b, DateTime.UtcNow.AddMinutes(-1)));
    }

    [Fact]
    public async Task Same_image_is_stored_once()
    {
        var id = await _store.AddImageAsync([1, 2, 3], Ct);
        Assert.Equal(id, await _store.AddImageAsync([1, 2, 3], Ct));
        Assert.Equal([1, 2, 3], await _store.GetImageAsync(id, Ct));
        Assert.Null(await _store.GetImageAsync(99, Ct));
    }
}
