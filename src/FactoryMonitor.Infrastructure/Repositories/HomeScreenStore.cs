using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

/// <summary>
/// Ana sayfa tasarımı SystemSettings içinde JSON olarak tutulur. Makine ekranı tabloları makineye bağlı olduğundan
/// ana sayfa için şema değişikliği gerekmez.
/// </summary>
public sealed class HomeScreenStore(IDbContextFactory<MonitorDbContext> factory) : IHomeScreenStore
{
    private const string DraftKey = "home.screen.draft", PublishedKey = "home.screen.published";

    public Task<IReadOnlyList<ScreenItem>?> LoadDraftAsync(CancellationToken ct = default) => LoadAsync(DraftKey, ct);

    public Task<IReadOnlyList<ScreenItem>?> LoadPublishedAsync(CancellationToken ct = default) => LoadAsync(PublishedKey, ct);

    private async Task<IReadOnlyList<ScreenItem>?> LoadAsync(string key, CancellationToken ct)
    {
        await using var db = factory.CreateDbContext();
        var text = await db.SystemSettings.AsNoTracking().Where(x => x.Key == key).Select(x => x.Value).FirstOrDefaultAsync(ct);
        return HomeScreen.Parse(text);
    }

    public async Task SaveDraftAsync(IReadOnlyList<ScreenItem> items, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.SetSettingAsync(DraftKey, HomeScreen.Serialize(items), ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task PublishAsync(IReadOnlyList<ScreenItem> items, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.SetSettingAsync(PublishedKey, HomeScreen.Serialize(items), ct);
        await db.SaveChangesAsync(ct);
        await db.SystemSettings.Where(x => x.Key == DraftKey).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
    }
}
