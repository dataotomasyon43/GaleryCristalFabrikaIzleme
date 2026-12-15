using System.Net;
using System.Security.Cryptography;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Infrastructure.Updates;

namespace FactoryMonitor.UnitTests;

public sealed class UpdateTests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly string _dir = Directory.CreateTempSubdirectory("fm-update").FullName;
    private static readonly byte[] Setup = [1, 2, 3, 4];

    public void Dispose() => Directory.Delete(_dir, true);

    private sealed class FakeHttp(Func<Uri, HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) => Task.FromResult(reply(r.RequestUri!));
    }

    private static GitHubReleaseSource Source(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new HttpClient(new FakeHttp(u => u.AbsolutePath == "/latest"
            ? new HttpResponseMessage(status) { Content = new StringContent(json) }
            : new HttpResponseMessage { Content = new ByteArrayContent(Setup) })), new Uri("https://x/latest"));

    private static string Release(string digest, string name = "FactoryMonitor-Setup-0.2.7.exe") =>
        $$"""{"tag_name":"v0.2.7","assets":[{"name":"{{name}}","size":4,"digest":{{digest}},"browser_download_url":"https://x/setup"}]}""";

    private static string Hash => Convert.ToHexString(SHA256.HashData(Setup)).ToLowerInvariant();

    [Fact]
    public async Task Verified_package_is_downloaded()
    {
        var source = Source(Release($"\"sha256:{Hash}\""));
        var release = (await source.GetLatestAsync(Ct))!;
        Assert.Equal(new Version(0, 2, 7), release.Version);
        var path = Path.Combine(_dir, "s.exe");
        await source.DownloadAsync(release, path, Ct);
        Assert.Equal(Setup, await File.ReadAllBytesAsync(path, Ct));
    }

    [Fact]
    public async Task Tampered_package_is_deleted()
    {
        var source = Source(Release($"\"sha256:{new string('0', 64)}\""));
        var path = Path.Combine(_dir, "s.exe");
        var release = (await source.GetLatestAsync(Ct))!;
        await Assert.ThrowsAsync<InvalidDataException>(() => source.DownloadAsync(release, path, Ct));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Release_without_digest_or_package_is_ignored()
    {
        Assert.Null(await Source(Release("null")).GetLatestAsync(Ct));
        Assert.Null(await Source(Release($"\"sha256:{Hash}\"", "baska.exe")).GetLatestAsync(Ct));
        Assert.Null(await Source("", HttpStatusCode.NotFound).GetLatestAsync(Ct));
    }

    [Fact]
    public void Channel_round_trips_and_takes_a_request_once()
    {
        var c = new UpdateChannel(_dir);
        Assert.Equal(UpdateState.Initial, c.ReadState());
        Assert.Equal(UpdateSettings.Default, c.ReadSettings());
        var state = new UpdateState(UpdateStatus.Available, "0.2.1", "0.2.7");
        c.WriteState(state);
        c.WriteSettings(new(true, 4));
        c.Send(UpdateRequest.Install);
        Assert.Equal(state, c.ReadState());
        Assert.Equal(new UpdateSettings(true, 4), c.ReadSettings());
        Assert.Equal(UpdateRequest.Install, c.Take());
        Assert.Null(c.Take());
        File.WriteAllText(Path.Combine(_dir, "state.json"), "bozuk");
        Assert.Equal(UpdateState.Initial, c.ReadState());
    }

    [Theory]
    [InlineData(true, 3, null, true)]
    [InlineData(false, 3, null, false)]
    [InlineData(true, 4, null, false)]
    [InlineData(true, 3, "0.2.7", false)]
    public void Auto_install_rules(bool enabled, int hour, string? failed, bool expected) =>
        Assert.Equal(expected, UpdatePolicy.ShouldAutoInstall(
            new(UpdateStatus.Available, "0.2.1", "0.2.7", FailedVersion: failed), new(enabled, 3), new DateTime(2026, 12, 15, hour, 10, 0)));

    [Fact]
    public void Result_is_known_after_restart()
    {
        var installing = new UpdateState(UpdateStatus.Installing, "0.2.1", "0.2.7");
        Assert.Equal(UpdateStatus.UpToDate, UpdatePolicy.AfterRestart(installing, "0.2.7").Status);
        var failed = UpdatePolicy.AfterRestart(installing, "0.2.1");
        Assert.Equal((UpdateStatus.Failed, "0.2.7"), (failed.Status, failed.FailedVersion));
    }
}
