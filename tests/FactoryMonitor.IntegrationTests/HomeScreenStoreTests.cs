using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Infrastructure.Configuration;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.IntegrationTests;

public sealed class HomeScreenStoreTests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] MigratedCards =
        [HomeLayout.GasTodayId, HomeLayout.RunningId, HomeLayout.ElectricityTodayId, HomeLayout.ElectricityMonthId, HomeLayout.GasMonthId];

    private readonly string _dir = Directory.CreateTempSubdirectory("fm-homescreen").FullName;
    private readonly MonitorDbContextFactory _factory;

    public HomeScreenStoreTests() => _factory = new MonitorDbContextFactory(Path.Combine(_dir, "test.db"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
    }

    private async Task InitializeAsync()
    {
        var manager = new DatabaseManager(_factory, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance), NullLogger<DatabaseManager>.Instance);
        Assert.True((await manager.InitializeAsync(Ct)).Success);
    }

    private static void AssertSame(IReadOnlyList<ScreenItem> expected, IReadOnlyList<ScreenItem>? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Select(i => (i.Type, i.TagId, i.X, i.Y, i.Width, i.Height)), actual.Select(i => (i.Type, i.TagId, i.X, i.Y, i.Width, i.Height)));
        for (var i = 0; i < expected.Count; i++) Assert.Equal(expected[i].Properties.OrderBy(p => p.Key), actual[i].Properties.OrderBy(p => p.Key));
    }

    [Fact]
    public async Task Draft_and_published_home_round_trip()
    {
        await InitializeAsync();
        var store = new HomeScreenStore(_factory);

        Assert.Null(await store.LoadDraftAsync(Ct));
        Assert.Null(await store.LoadPublishedAsync(Ct));

        var draft = HomeScreen.CreateDefault(HomeLayout.Default);
        await store.SaveDraftAsync(draft, Ct);
        AssertSame(draft, await store.LoadDraftAsync(Ct));
        Assert.Null(await store.LoadPublishedAsync(Ct));

        IReadOnlyList<ScreenItem> published = [.. draft.Take(2), new ScreenItem { Type = WidgetCatalog.Label, X = 40, Y = 800, Width = 300, Height = 40 }.With(WidgetKeys.Text, "Vardiya notu")];
        await store.PublishAsync(published, Ct);
        AssertSame(published, await store.LoadPublishedAsync(Ct));
        Assert.Null(await store.LoadDraftAsync(Ct));
    }

    [Fact]
    public async Task Default_home_is_migrated_from_saved_card_settings()
    {
        await InitializeAsync();
        var layoutStore = new HomeLayoutStore(_factory);
        await layoutStore.SaveAsync(HomeLayout.Parse("gasToday:1,power:0,running:1"), Ct);

        var items = HomeScreen.CreateDefault(await layoutStore.LoadAsync(Ct));
        var cards = items.Where(i => i.Type == WidgetCatalog.HomeKpi).OrderBy(i => i.X).Select(i => i.Text(WidgetKeys.Card) ?? "").ToList();

        // Kayıtta olmayan kartlar sona görünür olarak eklenir; gizlenen kart gelmez.
        Assert.Equal(MigratedCards, cards);
    }
}
