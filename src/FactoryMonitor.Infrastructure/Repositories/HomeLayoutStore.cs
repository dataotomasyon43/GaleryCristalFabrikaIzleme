using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

/// <summary>Ana sayfa kart düzeni SystemSettings içinde tek anahtarda tutulur.</summary>
public sealed class HomeLayoutStore(IDbContextFactory<MonitorDbContext> factory) : IHomeLayoutStore
{
    private const string Key = "home.layout";

    public async Task<HomeLayout> LoadAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var text = await db.SystemSettings.AsNoTracking().Where(x => x.Key == Key).Select(x => x.Value).FirstOrDefaultAsync(ct);
        return HomeLayout.Parse(text);
    }

    public async Task SaveAsync(HomeLayout layout, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.SetSettingAsync(Key, HomeLayout.Normalize(layout.Cards).Serialize(), ct);
        await db.SaveChangesAsync(ct);
    }
}
