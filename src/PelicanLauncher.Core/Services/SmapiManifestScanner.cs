using System.Text.Json;
using PelicanLauncher.Core.Models;

namespace PelicanLauncher.Core.Services;

public static class SmapiManifestScanner
{
    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static IReadOnlyList<InstalledModInfo> Scan(string modsDirectory)
    {
        var results = new List<InstalledModInfo>();
        if (string.IsNullOrWhiteSpace(modsDirectory) || !Directory.Exists(modsDirectory))
        {
            return results;
        }

        ScanDirectory(modsDirectory, results);
        return results;
    }

    public static InstalledModInfo? TryParseManifest(string manifestPath)
    {
        if (string.IsNullOrWhiteSpace(manifestPath) || !File.Exists(manifestPath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(manifestPath);
            using var doc = JsonDocument.Parse(json, DocumentOptions);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var uniqueId = ReadStringPropertyCaseInsensitive(root, "UniqueID");
            var version = ReadStringPropertyCaseInsensitive(root, "Version");
            var name = ReadStringPropertyCaseInsensitive(root, "Name") ?? uniqueId ?? string.Empty;

            if (string.IsNullOrWhiteSpace(uniqueId) || string.IsNullOrWhiteSpace(version))
            {
                return null;
            }

            var folderPath = Path.GetDirectoryName(Path.GetFullPath(manifestPath)) ?? string.Empty;
            return new InstalledModInfo(
                uniqueId.Trim(),
                name.Trim(),
                version.Trim(),
                folderPath,
                Path.GetFullPath(manifestPath));
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }

    private static void ScanDirectory(string currentDir, List<InstalledModInfo> results)
    {
        var directManifest = Path.Combine(currentDir, "manifest.json");
        if (File.Exists(directManifest))
        {
            var info = TryParseManifest(directManifest);
            if (info != null)
            {
                results.Add(info);
            }

            // En SMAPI, una carpeta con manifest.json es un mod hoja y no contiene sub-mods.
            return;
        }

        IEnumerable<string> subDirs;
        try
        {
            subDirs = Directory.EnumerateDirectories(currentDir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var subDir in subDirs)
        {
            var name = Path.GetFileName(subDir);
            if (string.IsNullOrEmpty(name) || name.StartsWith('.'))
            {
                // Convención SMAPI: las carpetas que empiezan por '.' se ignoran.
                continue;
            }

            ScanDirectory(subDir, results);
        }
    }

    private static string? ReadStringPropertyCaseInsensitive(JsonElement obj, string propertyName)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    return prop.Value.GetString();
                }

                return prop.Value.ToString();
            }
        }

        return null;
    }
}
