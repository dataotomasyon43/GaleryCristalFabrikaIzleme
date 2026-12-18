using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Configuration;
using FactoryMonitor.Infrastructure.Database;
using FactoryMonitor.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace FactoryMonitor.IntegrationTests;

public sealed class HomeLayoutStoreTests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _dir = Directory.CreateTempSubdirectory("fm-home").FullName;
    private readonly MonitorDbContextFactory _factory;

    public HomeLayoutStoreTests() => _factory = new MonitorDbContextFactory(Path.Combine(_dir, "test.db"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
    }

    [Fact]
    public async Task Missing_record_gives_default_and_saved_layout_round_trips()
    {
        var manager = new DatabaseManager(_factory, new ConfigurationSeeder(NullLogger<ConfigurationSeeder>.Instance), NullLogger<DatabaseManager>.Instance);
        Assert.True((await manager.InitializeAsync(Ct)).Success);
        var store = new HomeLayoutStore(_factory);

        Assert.Equal(HomeLayout.Default.Cards, (await store.LoadAsync(Ct)).Cards);

        var layout = new HomeLayout([.. HomeLayout.Default.Cards.Reverse().Select((c, i) => c with { Visible = i % 2 == 0 })]);
        await store.SaveAsync(layout, Ct);

        Assert.Equal(layout.Cards, (await store.LoadAsync(Ct)).Cards);
    }
}
