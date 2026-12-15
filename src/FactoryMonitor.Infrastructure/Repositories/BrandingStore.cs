using System.Text.Json;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FactoryMonitor.Infrastructure.Repositories;

/// <summary>Marka veritabanında tutulur, böylece bütün izleme PC'lerinde aynıdır; yerelde yedek kopyası durur.</summary>
public sealed class BrandingStore(
    IDbContextFactory<MonitorDbContext> factory, string cachePath, ILogger<BrandingStore> logger) : IBrandingStore
{
    private const string NameKey = "brand.programName", TextKey = "brand.companyText";
    private const string CustomerKey = "customer", CompanyKey = "company";

    public Branding LoadCached()
    {
        try
        {
            return File.Exists(cachePath) ? JsonSerializer.Deserialize<Branding>(File.ReadAllText(cachePath)) ?? Branding.Default : Branding.Default;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Marka önbelleği okunamadı");
            return Branding.Default;
        }
    }

    public async Task<Branding> LoadAsync(CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        var settings = await db.SystemSettings.AsNoTracking().Where(s => s.Key == NameKey || s.Key == TextKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        var logos = await db.BrandAssets.AsNoTracking().ToDictionaryAsync(a => a.Key, a => a.Data, ct);
        var branding = new Branding(
            settings.GetValueOrDefault(NameKey, Branding.Default.ProgramName),
            settings.GetValueOrDefault(TextKey, Branding.Default.CompanyText),
            logos.GetValueOrDefault(CustomerKey), logos.GetValueOrDefault(CompanyKey));
        WriteCache(branding);
        return branding;
    }

    public async Task SaveAsync(Branding b, CancellationToken ct = default)
    {
        await using var db = factory.CreateDbContext();
        await db.SetSettingAsync(NameKey, b.ProgramName, ct);
        await db.SetSettingAsync(TextKey, b.CompanyText, ct);
        await SetLogoAsync(db, CustomerKey, b.CustomerLogo, ct);
        await SetLogoAsync(db, CompanyKey, b.CompanyLogo, ct);
        await db.SaveChangesAsync(ct);
        WriteCache(b);
    }

    private static async Task SetLogoAsync(MonitorDbContext db, string key, byte[]? data, CancellationToken ct)
    {
        var row = await db.BrandAssets.FindAsync([key], ct);
        if (data is null) { if (row is not null) db.BrandAssets.Remove(row); }
        else if (row is null) db.BrandAssets.Add(new BrandAsset { Key = key, Data = data, UpdatedAtUtc = DateTime.UtcNow });
        else (row.Data, row.UpdatedAtUtc) = (data, DateTime.UtcNow);
    }

    private void WriteCache(Branding b)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
            File.WriteAllText(cachePath, JsonSerializer.Serialize(b));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Marka önbelleği yazılamadı");
        }
    }
}
