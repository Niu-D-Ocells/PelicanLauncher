using System.Text.Json;
using PelicanLauncher.Core.Models;

namespace PelicanLauncher.Core.Services;

public sealed class ProfileStore
{
    public const string PreviewUrl = "https://raw.githubusercontent.com/Niu-D-Ocells/PelicanLauncher/main/manifests/pelican-preview.json";
    public const string DefaultConfigFileName = "launcher-config.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string BaseDirectory { get; }

    public ProfileStore(string? baseDirectory = null)
    {
        BaseDirectory = string.IsNullOrWhiteSpace(baseDirectory)
            ? GetDefaultBaseDirectory()
            : Path.GetFullPath(baseDirectory);
    }

    public static string GetDefaultBaseDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "PelicanLauncher");
        }

        if (OperatingSystem.IsMacOS())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, "Library", "Application Support", "PelicanLauncher");
        }

        var xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (!string.IsNullOrWhiteSpace(xdgDataHome))
        {
            return Path.Combine(xdgDataHome, "PelicanLauncher");
        }

        var userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(userHome, ".local", "share", "PelicanLauncher");
    }

    public string ConfigFilePath => Path.Combine(BaseDirectory, DefaultConfigFileName);

    public string GetProfileDirectory(string profileId)
    {
        ValidateProfileId(profileId);
        return Path.Combine(BaseDirectory, "profiles", profileId);
    }

    public string GetProfileModsPath(string profileId) =>
        Path.Combine(GetProfileDirectory(profileId), "Mods");

    public string GetProfileBackupPath(string profileId) =>
        Path.Combine(GetProfileDirectory(profileId), "backups");

    public string GetManifestCachePath(string profileId) =>
        Path.Combine(GetProfileDirectory(profileId), "manifest-cache.json");

    public void EnsureProfileDirectories(string profileId)
    {
        Directory.CreateDirectory(GetProfileModsPath(profileId));
        Directory.CreateDirectory(GetProfileBackupPath(profileId));
    }

    public LauncherConfig LoadConfig()
    {
        if (!File.Exists(ConfigFilePath))
        {
            return CreateDefaultConfig();
        }

        try
        {
            var json = File.ReadAllText(ConfigFilePath);
            var config = JsonSerializer.Deserialize<LauncherConfig>(json, JsonOptions);
            if (config == null)
            {
                return CreateDefaultConfig();
            }

            if (config.Profiles.Count == 0)
            {
                config.Profiles.Add(CreateDefaultPreviewProfile());
                config.ActiveProfileId = config.Profiles[0].Id;
            }

            var preview = config.Profiles.FirstOrDefault(p => p.Id == "pelican-preview");
            if (preview != null && string.IsNullOrWhiteSpace(preview.ManifestUrl))
            {
                preview.ManifestUrl = PreviewUrl;
                preview.LocalManifestFallbackPath = CreateDefaultPreviewProfile().LocalManifestFallbackPath;
            }
            return config;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return CreateDefaultConfig();
        }
    }

    public void SaveConfig(LauncherConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        Directory.CreateDirectory(BaseDirectory);

        var json = JsonSerializer.Serialize(config, JsonOptions);
        var tmpPath = ConfigFilePath + ".tmp";

        using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(fs))
        {
            writer.Write(json);
            writer.Flush();
            fs.Flush(flushToDisk: true);
        }

        File.Move(tmpPath, ConfigFilePath, overwrite: true);
    }

    public static LauncherConfig CreateDefaultConfig()
    {
        var preview = CreateDefaultPreviewProfile();
        return new LauncherConfig
        {
            SchemaVersion = 1,
            ActiveProfileId = preview.Id,
            Profiles = new List<ServerProfileConfig> { preview }
        };
    }

    public static ServerProfileConfig CreateDefaultPreviewProfile() => new()
    {
        Id = "pelican-preview",
        Name = "Pelican 4Ever — Servidor Preview",
        ManifestUrl = PreviewUrl,
        LocalManifestFallbackPath = Path.Combine(AppContext.BaseDirectory, "manifests", "pelican-preview.json"),
        EnabledOptionalModIds = new List<string>()
    };

    public static string SanitizeProfileId(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "custom-server";
        }

        var chars = raw.Trim().ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '-')
            .ToArray();

        var sanitized = new string(chars).Trim('-');
        while (sanitized.Contains("--", StringComparison.Ordinal))
        {
            sanitized = sanitized.Replace("--", "-", StringComparison.Ordinal);
        }

        return string.IsNullOrWhiteSpace(sanitized) ? "custom-server" : sanitized;
    }

    private static void ValidateProfileId(string profileId)
    {
        if (string.IsNullOrWhiteSpace(profileId))
        {
            throw new ArgumentException("El identificador de perfil no puede estar vacío.", nameof(profileId));
        }

        if (profileId.Contains("..", StringComparison.Ordinal) ||
            profileId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            profileId.Contains('/') || profileId.Contains('\\'))
        {
            throw new ArgumentException($"Identificador de perfil inválido: '{profileId}'.", nameof(profileId));
        }
    }
}
