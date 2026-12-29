using System.IO.Compression;
using System.Text;
using PelicanLauncher.Core.Models;
using PelicanLauncher.Core.Services;
using Xunit;

namespace PelicanLauncher.Tests;

public sealed class PelicanLauncherCoreTests : IDisposable
{
    private readonly string _tempRoot;

    public PelicanLauncherCoreTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"p4e-launcher-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public void Preview_MigratesOldConfigAndRequiresVerifiedDownloads()
    {
        var store = new ProfileStore(_tempRoot);
        var config = store.LoadConfig();
        config.Profiles.Single().ManifestUrl = null;
        store.SaveConfig(config);
        Assert.Equal(ProfileStore.PreviewUrl, store.LoadConfig().Profiles.Single().ManifestUrl);
        const string json = """{"serverId":"test","mods":[{"id":"Example.Mod","version":"1","managed":"auto","downloadUrl":"https://example.org/mod.zip"}]}""";
        Assert.Throws<InvalidDataException>(() => ManifestLoader.Parse(json));
    }

    [Fact]
    public void ExternalImport_CannotReplaceManagedMod()
    {
        var manifest = new ModpackManifest
        {
            Mods = [new ModEntry { Id = "Example.Own", Managed = ModManagementKind.Auto }]
        };
        var zip = CreateModZip(Path.Combine(_tempRoot, "own.zip"),
            ("Own/manifest.json", """{"UniqueID":"Example.Own","Version":"1.0.0"}"""));
        Assert.False(ExternalModImporter.ImportZip(zip, manifest, Path.Combine(_tempRoot, "mods")).Success);
    }

    [Fact]
    public async Task CustomProfile_DoesNotLoadEmbeddedPreview()
    {
        var custom = new ServerProfileConfig { Id = "custom" };
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ManifestLoader().LoadAsync(custom, new ProfileStore(_tempRoot), () => "{}"));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Ignorar errores de limpieza.
        }
    }

    [Fact]
    public void SmapiManifestScanner_IgnoresDotFoldersAndAllowsCommentsAndTrailingCommas()
    {
        var modsDir = Path.Combine(_tempRoot, "Mods");
        var validDir = Path.Combine(modsDir, "ContentPatcher");
        var dotDir = Path.Combine(modsDir, ".disabled");
        Directory.CreateDirectory(validDir);
        Directory.CreateDirectory(dotDir);

        File.WriteAllText(Path.Combine(validDir, "manifest.json"), """
        {
          // comentario SMAPI
          "Name": "Content Patcher",
          "UniqueID": "Pathoschild.ContentPatcher",
          "Version": "2.9.1",
        }
        """);

        File.WriteAllText(Path.Combine(dotDir, "manifest.json"), """
        {
          "Name": "Ignored",
          "UniqueID": "Ignored.Mod",
          "Version": "1.0.0"
        }
        """);

        var scanned = SmapiManifestScanner.Scan(modsDir);
        Assert.Single(scanned);
        Assert.Equal("Pathoschild.ContentPatcher", scanned[0].UniqueId);
        Assert.Equal("2.9.1", scanned[0].Version);
    }

    [Fact]
    public void ModpackEvaluator_EnforcesExactVersionsAndOptionalToggles()
    {
        var manifest = new ModpackManifest
        {
            ServerId = "test",
            Mods =
            [
                new ModEntry { Id = "Pelican4Ever.SVRTMP", Name = "Pelican 4Ever", Version = "0.7.1", Managed = ModManagementKind.Auto, Required = true },
                new ModEntry { Id = "Pathoschild.ContentPatcher", Name = "Content Patcher", Version = "2.9.1", Managed = ModManagementKind.External, Required = true },
                new ModEntry { Id = "Example.OptionalMod", Name = "Optional Mod", Version = "7.5.0", Managed = ModManagementKind.External, Required = false }
            ]
        };

        var installed = new List<InstalledModInfo>
        {
            new("Pelican4Ever.SVRTMP", "Pelican 4Ever", "0.7.1", "/mods/p4e", "/mods/p4e/manifest.json"),
            new("pathoschild.contentpatcher", "Content Patcher", "2.9.0", "/mods/cp", "/mods/cp/manifest.json")
        };

        var summary = ModpackEvaluator.Evaluate(manifest, installed);
        Assert.False(summary.CanLaunch);
        Assert.Equal(2, summary.RequiredTotal);
        Assert.Equal(1, summary.RequiredReady);
        Assert.Equal(0, summary.AutoUpdatesPending);
        Assert.Equal(1, summary.ExternalActionsPending);
        Assert.Equal(ModInstallState.Ok, summary.Items[0].State);
        Assert.Equal(ModInstallState.VersionMismatch, summary.Items[1].State);
        Assert.Equal(ModInstallState.OptionalNotInstalled, summary.Items[2].State);

        var enabledOptional = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Example.OptionalMod" };
        var withOptional = ModpackEvaluator.Evaluate(manifest, installed, enabledOptional);
        Assert.Equal(ModInstallState.Missing, withOptional.Items[2].State);
        Assert.Equal(2, withOptional.ExternalActionsPending);
    }

    [Fact]
    public void ProprietaryModUpdater_PreservesDeviceKeyAndConfig_AndValidatesSha256()
    {
        var profileMods = Path.Combine(_tempRoot, "profile", "Mods");
        var backups = Path.Combine(_tempRoot, "profile", "backups");
        var existingModDir = Path.Combine(profileMods, "Pelican4Ever");
        Directory.CreateDirectory(Path.Combine(existingModDir, "data"));

        File.WriteAllText(Path.Combine(existingModDir, "manifest.json"), """
        { "Name": "Pelican 4Ever", "UniqueID": "Pelican4Ever.SVRTMP", "Version": "0.7.0" }
        """);
        File.WriteAllText(Path.Combine(existingModDir, "data", "device_key.json"), """
        { "SchemaVersion": 2, "Pkcs8Base64": "YWJj", "Fingerprint": "a1b2c3d4e5f69999" }
        """);
        File.WriteAllText(Path.Combine(existingModDir, "config.json"), """
        { "SomeSetting": true }
        """);

        var zipPath = CreateModZip(
            Path.Combine(_tempRoot, "Pelican4Ever.0.7.1.zip"),
            ("Pelican4Ever/manifest.json", """{ "Name": "Pelican 4Ever", "UniqueID": "Pelican4Ever.SVRTMP", "Version": "0.7.1" }"""),
            ("Pelican4Ever/Pelican4Ever.dll", "binary-placeholder"));

        var sha256 = ProprietaryModUpdater.ComputeSha256Hex(zipPath);
        var entry = new ModEntry
        {
            Id = "Pelican4Ever.SVRTMP",
            Name = "Pelican 4Ever",
            Version = "0.7.1",
            Managed = ModManagementKind.Auto,
            Required = true,
            Sha256 = sha256,
            PreservePaths = ["data/device_key.json", "config.json"]
        };

        var updater = new ProprietaryModUpdater();
        var result = updater.InstallFromLocalZip(entry, zipPath, profileMods, backups);

        Assert.Equal("0.7.1", result.Version);
        Assert.Contains("data/device_key.json", result.RestoredPaths);
        Assert.Contains("config.json", result.RestoredPaths);
        Assert.True(File.Exists(Path.Combine(result.InstalledFolderPath, "data", "device_key.json")));
        Assert.True(File.Exists(Path.Combine(result.InstalledFolderPath, "config.json")));
        Assert.Contains("a1b2c3d4e5f69999", File.ReadAllText(Path.Combine(result.InstalledFolderPath, "data", "device_key.json")));
        Assert.True(File.Exists(Path.Combine(backups, "Pelican4Ever.SVRTMP", "data", "device_key.json")));

        var badEntry = new ModEntry
        {
            Id = entry.Id,
            Name = entry.Name,
            Version = entry.Version,
            Managed = ModManagementKind.Auto,
            Sha256 = "0000000000000000000000000000000000000000000000000000000000000000"
        };

        Assert.Throws<InvalidDataException>(() => updater.InstallFromLocalZip(badEntry, zipPath, profileMods, backups));
    }

    [Fact]
    public void ZipSecurityHelper_RejectsZipSlipTraversal()
    {
        var zipPath = Path.Combine(_tempRoot, "evil.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("../escape.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("malicious");
        }

        var dest = Path.Combine(_tempRoot, "safe");
        Assert.Throws<InvalidDataException>(() => ZipSecurityHelper.ExtractZipSafely(zipPath, dest));
    }

    [Fact]
    public void ExternalModImporter_SupportsMultiModPack_AndRejectsUnrelatedZip()
    {
        var manifest = new ModpackManifest
        {
            ServerId = "preview",
            Mods =
            [
                new ModEntry { Id = "Nature.NatureInTheValley", Name = "NITV", Version = "1.3.4", Managed = ModManagementKind.External },
                new ModEntry { Id = "Nature.NatureInValleyContent", Name = "NITV Content", Version = "1.3.4", Managed = ModManagementKind.External }
            ]
        };

        var profileMods = Path.Combine(_tempRoot, "profileMods");
        var packZip = CreateModZip(
            Path.Combine(_tempRoot, "nitv-pack.zip"),
            ("NatureInTheValley/manifest.json", """{ "Name": "NITV", "UniqueID": "Nature.NatureInTheValley", "Version": "1.3.4" }"""),
            ("[CP] NatureInValleyContent/manifest.json", """{ "Name": "NITV Content", "UniqueID": "Nature.NatureInValleyContent", "Version": "1.3.3" }"""),
            ("RandomMod/manifest.json", """{ "Name": "Random", "UniqueID": "Someone.Random", "Version": "9.9.9" }"""));

        var result = ExternalModImporter.ImportZip(packZip, manifest, profileMods);
        Assert.True(result.Success);
        Assert.Contains(result.Items, i => i.UniqueId == "Nature.NatureInTheValley" && i.Outcome == ImportedModOutcome.ImportedExactMatch);
        Assert.Contains(result.Items, i => i.UniqueId == "Nature.NatureInValleyContent" && i.Outcome == ImportedModOutcome.ImportedVersionMismatch);
        Assert.Contains(result.Items, i => i.UniqueId == "Someone.Random" && i.Outcome == ImportedModOutcome.IgnoredUnrelated);

        var installed = SmapiManifestScanner.Scan(profileMods);
        Assert.Equal(2, installed.Count);

        var unrelatedZip = CreateModZip(
            Path.Combine(_tempRoot, "unrelated.zip"),
            ("Other/manifest.json", """{ "Name": "Other", "UniqueID": "Other.Mod", "Version": "1.0.0" }"""));

        var unrelatedResult = ExternalModImporter.ImportZip(unrelatedZip, manifest, profileMods);
        Assert.False(unrelatedResult.Success);
    }

    [Fact]
    public void DeviceIdentityService_ImportsReadsAndExportsKey()
    {
        var profileMods = Path.Combine(_tempRoot, "idMods");
        Directory.CreateDirectory(profileMods);

        var keySource = Path.Combine(_tempRoot, "source_key.json");
        File.WriteAllText(keySource, """
        {
          "SchemaVersion": 2,
          "Pkcs8Base64": "dGVzdC1rZXk=",
          "Fingerprint": "abcdef1234567890fedcba"
        }
        """);

        var imported = DeviceIdentityService.ImportKey(keySource, profileMods);
        Assert.True(imported.Exists);
        Assert.Equal("abcdef123456", imported.ShortFingerprint);

        var exportedPath = Path.Combine(_tempRoot, "backup", "exported.json");
        DeviceIdentityService.ExportKey(profileMods, exportedPath);
        Assert.True(File.Exists(exportedPath));

        var invalidKey = Path.Combine(_tempRoot, "invalid.json");
        File.WriteAllText(invalidKey, """{ "Hello": "World" }""");
        Assert.Throws<InvalidDataException>(() => DeviceIdentityService.ImportKey(invalidKey, profileMods));
    }

    [Fact]
    public void GameInstallationDetector_ParsesSteamLibraryFoldersVdf()
    {
        const string vdf = """
        "libraryfolders"
        {
            "0"
            {
                "path"      "/home/player/.local/share/Steam"
            }
            "1"
            {
                "path"      "D:\\SteamLibrary"
            }
        }
        """;

        var paths = GameInstallationDetector.ParseSteamLibraryFoldersVdf(vdf);
        Assert.Equal(2, paths.Count);
        Assert.Equal("/home/player/.local/share/Steam", paths[0]);
        Assert.Equal(@"D:\SteamLibrary", paths[1]);
    }

    [Fact]
    public void SmapiProcessLauncher_BuildsIsolatedModsPathArguments()
    {
        var gameDir = Path.Combine(_tempRoot, "Stardew Valley");
        var smapiPath = Path.Combine(gameDir, OperatingSystem.IsWindows() ? "StardewModdingAPI.exe" : "StardewModdingAPI");
        var profileMods = Path.Combine(_tempRoot, "profiles", "pelican-preview", "Mods");

        var installation = new GameInstallationInfo(gameDir, smapiPath, true, true);
        var startInfo = SmapiProcessLauncher.BuildStartInfo(installation, profileMods);

        Assert.Equal(smapiPath, startInfo.FileName);
        Assert.Equal(gameDir, startInfo.WorkingDirectory);
        Assert.False(startInfo.UseShellExecute);
        Assert.Equal(["--mods-path", Path.GetFullPath(profileMods)], startInfo.ArgumentList);
        Assert.True(Directory.Exists(profileMods));
    }

    private static string CreateModZip(string zipPath, params (string EntryName, string Content)[] entries)
    {
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var (entryName, content) in entries)
        {
            var entry = archive.CreateEntry(entryName);
            using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
            writer.Write(content);
        }

        return zipPath;
    }
}
