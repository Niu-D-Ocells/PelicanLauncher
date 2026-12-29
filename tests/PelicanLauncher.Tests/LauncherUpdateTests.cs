using System.Net;
using PelicanLauncher.Core.Services;
using PelicanLauncher.Core.Models;
using Xunit;

namespace PelicanLauncher.Tests;

public sealed class LauncherUpdateTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("launcher-tests-").FullName;
    public void Dispose() => Directory.Delete(_root, true);

    private sealed class FakeHttp(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Requests { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests++;
            return Task.FromResult(respond(request));
        }
    }

    private static FakeHttp Release(string tag, bool windows, string? hash = null) => new(request =>
    {
        Assert.Equal("https://api.github.com/repos/Niu-D-Ocells/PelicanLauncher/releases/latest", request.RequestUri!.ToString());
        var name = $"PelicanLauncher.{tag.TrimStart('v')}." + (windows ? "win-x64.zip" : "linux-x64.tar.gz");
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = System.Net.Http.Json.JsonContent.Create(new
            {
                tag_name = tag, draft = false, prerelease = false,
                assets = new[] { new { name, size = 1024, digest = "sha256:" + (hash ?? new string('a',64)) } }
            })
        };
    });

    [Theory]
    [InlineData(true, "0.1.0-beta.2","v0.1.0",true)]
    [InlineData(false, "0.1.0","0.1.0",false)]
    [InlineData(false, "0.1.0","0.1.1",true)]
    [InlineData(true, "0.1.11","0.1.9",false)]
    public async Task Check_OnlyFetchesMetadata(bool windows, string current, string tag, bool offered)
    {
        var handler = Release(tag, windows);
        var offer = await new LauncherUpdates(new HttpClient(handler)).CheckAsync(current, windows, default);
        Assert.Equal(offered, offer != null);
        Assert.Equal(1, handler.Requests);
        if (offered) Assert.EndsWith(windows ? "win-x64.zip" : "linux-x64.tar.gz", offer!.Download);
    }

    [Fact]
    public async Task NoStableReleaseIsNormal()
    {
        var handler = new FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        Assert.Null(await new LauncherUpdates(new HttpClient(handler)).CheckAsync("0.1.0", false, default));
    }

    [Fact]
    public async Task RejectsMissingOrWrongDigest()
    {
        var check = new LauncherUpdates(new HttpClient(Release("1.0.0", false, "")));
        await Assert.ThrowsAsync<InvalidDataException>(() => check.CheckAsync("0.1.0", false, default));
        var offer = await new LauncherUpdates(new HttpClient(Release("1.0.0", false))).CheckAsync("0.1.0", false, default);
        var handler = new FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[1024]) });
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new LauncherUpdates(new HttpClient(handler)).StageAsync(offer!, _root, null, default));
        Assert.Empty(Directory.GetFileSystemEntries(_root));
    }

    [Fact]
    public void FailedStartupRestoresOriginalInstallation()
    {
        var source = Directory.CreateDirectory(Path.Combine(_root, "new")).FullName;
        var target = Directory.CreateDirectory(Path.Combine(_root, "app")).FullName;
        File.WriteAllText(Path.Combine(source, "app"), "next");
        File.WriteAllText(Path.Combine(source, "extra"), "next");
        File.WriteAllText(Path.Combine(target, "app"), "original");
        File.WriteAllText(Path.Combine(target, "user"), "untouched");
        Assert.Throws<IOException>(() => LauncherInstall.ReplaceFiles(source, target, Path.Combine(_root, "backup"),
            () => throw new IOException("Startup failed")));
        Assert.Equal("original", File.ReadAllText(Path.Combine(target, "app")));
        Assert.Equal("untouched", File.ReadAllText(Path.Combine(target, "user")));
        Assert.False(File.Exists(Path.Combine(target, "extra")));
    }

    [Fact]
    public void RejectsUnexpectedModsInProfile()
    {
        var manifest = new ModpackManifest { Mods = [new ModEntry { Id="Server.Mod", Version="1" }] };
        InstalledModInfo[] installed =
        [
            new("Server.Mod", "Server", "1", "Server", "manifest.json"),
            new("Personal.Extra", "Personal", "1", "Personal", "manifest.json")
        ];
        var summary = ModpackEvaluator.Evaluate(manifest, installed);
        Assert.False(summary.CanLaunch);
        Assert.Equal("Personal.Extra", summary.UnexpectedMod);
    }

    [Fact]
    public void OptionalModsCanBeDisabledAndRestoredWithTheirConfig()
    {
        var mods = Path.Combine(_root, "Mods");
        var folder = Directory.CreateDirectory(Path.Combine(mods, "PelicanChat")).FullName;
        File.WriteAllText(Path.Combine(folder, "manifest.json"), """{"UniqueID":"Pelican4Ever.Chat","Version":"0.1.1"}""");
        File.WriteAllText(Path.Combine(folder, "config.json"), "custom");
        var manifest = new ModpackManifest { Mods = [new ModEntry { Id="Pelican4Ever.Chat", Required=false, Version="0.1.1" }] };
        OptionalMods.Sync(mods, manifest, new HashSet<string>());
        Assert.Empty(SmapiManifestScanner.Scan(mods));
        Assert.True(ModpackEvaluator.Evaluate(manifest, SmapiManifestScanner.Scan(mods)).CanLaunch);
        var enabled = new HashSet<string> { "Pelican4Ever.Chat" };
        Assert.False(ModpackEvaluator.Evaluate(manifest, SmapiManifestScanner.Scan(mods), enabled).CanLaunch);
        OptionalMods.Sync(mods, manifest, enabled);
        Assert.Single(SmapiManifestScanner.Scan(mods));
        Assert.Equal("custom", File.ReadAllText(Path.Combine(folder, "config.json")));
    }
}
