using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Infrastructure.Updates;

public sealed class GitHubReleaseSource(HttpClient http, Uri latestReleaseUrl) : IReleaseSource
{
    /// <summary>Repo yeniden adlandırılırsa GitHub eski adresi yönlendirir; kurulu programlar güncellenmeye devam eder.</summary>
    public const string Repository = "dataotomasyon43/GaleryCristalFabrikaIzleme";
    /// <summary>Yalnızca CI denemesi için. Makine düzeyinde ortam değişkenini ancak yönetici tanımlayabilir.</summary>
    public const string OverrideVariable = "FACTORYMONITOR_UPDATE_URL";

    private const string AssetPrefix = "FactoryMonitor-Setup-";

    public static Uri LatestReleaseUrl =>
        Environment.GetEnvironmentVariable(OverrideVariable, EnvironmentVariableTarget.Machine) is { Length: > 0 } url
            ? new Uri(url) : new Uri($"https://api.github.com/repos/{Repository}/releases/latest");

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MYG-FactoryMonitor");
        return client;
    }

    public async Task<ReleaseInfo?> GetLatestAsync(CancellationToken ct)
    {
        using var response = await http.GetAsync(latestReleaseUrl, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = json.RootElement;
        if (!Version.TryParse(root.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version)) return null;

        var name = $"{AssetPrefix}{version}.exe";
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != name) continue;
            // Özeti olmayan dosya kurulmaz.
            var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
            if (digest is null || !digest.StartsWith("sha256:", StringComparison.Ordinal)) return null;
            return new ReleaseInfo(version, name, new Uri(asset.GetProperty("browser_download_url").GetString()!),
                asset.GetProperty("size").GetInt64(), digest["sha256:".Length..]);
        }
        return null;
    }

    public async Task DownloadAsync(ReleaseInfo release, string path, CancellationToken ct)
    {
        try
        {
            using (var response = await http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
                await using var target = File.Create(path);
                await response.Content.CopyToAsync(target, ct);
            }
            await using var file = File.OpenRead(path);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(file, ct));
            if (!hash.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("İndirilen dosya doğrulanamadı.");
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }
}
