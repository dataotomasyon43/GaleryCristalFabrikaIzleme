using System.Collections.Immutable;
using System.Security.Cryptography;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FactoryMonitor.Infrastructure.Repositories;

public sealed class ScreenStore(IDbContextFactory<MonitorDbContext> factory) : IScreenStore
{
    private const int KeptArchives = 20;

    public async Task<IReadOnlyList<ScreenVersion>> GetVersionsAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.ScreenLayouts.AsNoTracking().OrderByDescending(l => l.Version)
            .Select(l => new ScreenVersion(l.Id, l.MachineId, l.Version, l.Status, l.CreatedAtUtc, l.PublishedAtUtc, l.Widgets.Count)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ScreenItem>> LoadAsync(int layoutId, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var widgets = await db.ScreenWidgets.AsNoTracking().Include(w => w.Properties).Where(w => w.LayoutId == layoutId).OrderBy(w => w.ZIndex).ToListAsync(ct);
        var groups = widgets.Select(w => w.GroupId).OfType<int>().Distinct().ToDictionary(g => g, _ => Guid.NewGuid());
        return [.. widgets.Select(w => new ScreenItem
        {
            Type = w.WidgetType, TagId = w.TagId, X = w.X, Y = w.Y, Width = w.Width, Height = w.Height, IsLocked = w.IsLocked,
            GroupId = w.GroupId is { } g ? groups[g] : null,
            Properties = w.Properties.Where(p => p.Value is not null).ToImmutableDictionary(p => p.Key, p => p.Value!),
        })];
    }

    public Task SaveDraftAsync(int machineId, IReadOnlyList<ScreenItem> items, CancellationToken ct = default) =>
        WriteAsync(machineId, items, LayoutStatus.Draft, ct);

    public Task PublishAsync(int machineId, IReadOnlyList<ScreenItem> items, CancellationToken ct = default) =>
        WriteAsync(machineId, items, LayoutStatus.Published, ct);

    private async Task WriteAsync(int machineId, IReadOnlyList<ScreenItem> items, LayoutStatus status, CancellationToken ct)
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var all = db.ScreenLayouts.Where(l => l.MachineId == machineId);
        // Taslak yerinde güncellenmez, aynı sürüm numarasıyla yeniden yazılır; yarım kalan kayıt olmaz.
        var draft = await all.Where(l => l.Status == LayoutStatus.Draft).Select(l => (int?)l.Version).FirstOrDefaultAsync(ct);
        await all.Where(l => l.Status == LayoutStatus.Draft).ExecuteDeleteAsync(ct);
        var version = draft ?? (await all.MaxAsync(l => (int?)l.Version, ct) ?? 0) + 1;
        if (status == LayoutStatus.Published)
            await all.Where(l => l.Status == LayoutStatus.Published).ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, LayoutStatus.Archived), ct);

        var now = DateTime.UtcNow;
        var layout = new ScreenLayout
        {
            MachineId = machineId, Version = version, Status = status, CreatedAtUtc = now, PublishedAtUtc = status == LayoutStatus.Published ? now : null,
        };
        var groups = items.Select(i => i.GroupId).OfType<Guid>().Distinct().ToDictionary(g => g, _ => new WidgetGroup());
        layout.Groups.AddRange(groups.Values);
        // Silinmiş tag'e bağlı gösterge kaydı engellemesin; bağlantısı boş kalır.
        var known = (await db.PlcTags.Select(t => t.Id).ToListAsync(ct)).ToHashSet();
        for (var z = 0; z < items.Count; z++)
        {
            var i = items[z];
            var widget = new ScreenWidget
            {
                WidgetType = i.Type, TagId = i.TagId is { } t && known.Contains(t) ? t : null, X = i.X, Y = i.Y, Width = i.Width, Height = i.Height, ZIndex = z,
                IsLocked = i.IsLocked, Group = i.GroupId is { } g ? groups[g] : null,
            };
            widget.Properties.AddRange(i.Properties.Select(p => new WidgetProperty { Key = p.Key, Value = p.Value }));
            layout.Widgets.Add(widget);
        }
        db.Add(layout);
        await db.SaveChangesAsync(ct);

        if (status == LayoutStatus.Published)
        {
            var old = await all.Where(l => l.Status == LayoutStatus.Archived).OrderByDescending(l => l.Version).Skip(KeptArchives).Select(l => l.Id).ToListAsync(ct);
            await db.ScreenLayouts.Where(l => old.Contains(l.Id)).ExecuteDeleteAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task UnpublishAsync(int machineId, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.ScreenLayouts.Where(l => l.MachineId == machineId && l.Status == LayoutStatus.Published)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, LayoutStatus.Archived), ct);
    }

    public async Task<IReadOnlyList<TagLive>> GetLiveAsync(IReadOnlyCollection<int> tagIds, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var ids = tagIds.ToArray();
        return await (
            from t in db.PlcTags.AsNoTracking()
            where ids.Contains(t.Id) && t.IsActive
            join l in db.LiveValues.AsNoTracking() on t.Id equals l.TagId into live
            from l in live.DefaultIfEmpty()
            select new TagLive(t.Id, t.Unit, t.Decimals, l)).ToListAsync(ct);
    }

    public async Task<int> AddImageAsync(byte[] data, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var hash = Convert.ToHexString(SHA256.HashData(data));
        if (await db.ScreenImages.Where(i => i.Hash == hash).Select(i => (int?)i.Id).FirstOrDefaultAsync(ct) is { } id) return id;
        var image = new ScreenImage { Hash = hash, Data = data };
        db.Add(image);
        await db.SaveChangesAsync(ct);
        return image.Id;
    }

    public async Task<byte[]?> GetImageAsync(int imageId, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        return await db.ScreenImages.Where(i => i.Id == imageId).Select(i => i.Data).FirstOrDefaultAsync(ct);
    }
}
