using System.Text.Json;
using PelicanLauncher.Core.Models;

namespace PelicanLauncher.Core.Services;

public sealed record ManifestLoadResult(
    ModpackManifest Manifest,
    string SourceDescription,
    bool IsFromFallbackOrCache);

public sealed class ManifestLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly HttpClient _httpClient;

    public ManifestLoader(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
    }

    public async Task<ManifestLoadResult> LoadAsync(
        ServerProfileConfig profile,
        ProfileStore store,
        Func<string?>? embeddedFallbackJsonProvider = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(store);

        var cachePath = store.GetManifestCachePath(profile.Id);

        if (!string.IsNullOrWhiteSpace(profile.ManifestUrl))
        {
            try
            {
                var raw = await _httpClient.GetStringAsync(profile.ManifestUrl, cancellationToken).ConfigureAwait(false);
                var manifest = Parse(raw);
                if (profile.ManifestUrl == ProfileStore.PreviewUrl && manifest.ServerId != "pelican-preview")
                    throw new InvalidDataException("El manifiesto no corresponde al servidor preview.");
                SaveCache(cachePath, raw);
                return new ManifestLoadResult(manifest, profile.ManifestUrl, false);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidDataException)
            {
                if (File.Exists(cachePath))
                {
                    var cached = Parse(await File.ReadAllTextAsync(cachePath, cancellationToken).ConfigureAwait(false));
                    return new ManifestLoadResult(cached, $"caché local ({profile.Id})", true);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(profile.LocalManifestFallbackPath) &&
            File.Exists(profile.LocalManifestFallbackPath))
        {
            var localJson = await File.ReadAllTextAsync(profile.LocalManifestFallbackPath, cancellationToken).ConfigureAwait(false);
            var manifest = Parse(localJson);
            return new ManifestLoadResult(manifest, profile.LocalManifestFallbackPath, !string.IsNullOrWhiteSpace(profile.ManifestUrl));
        }

        if (File.Exists(cachePath))
        {
            var cached = Parse(await File.ReadAllTextAsync(cachePath, cancellationToken).ConfigureAwait(false));
            return new ManifestLoadResult(cached, $"caché local ({profile.Id})", true);
        }

        if (profile.Id == "pelican-preview" && embeddedFallbackJsonProvider != null)
        {
            var embedded = embeddedFallbackJsonProvider();
            if (!string.IsNullOrWhiteSpace(embedded))
            {
                var manifest = Parse(embedded);
                return new ManifestLoadResult(manifest, "manifiesto integrado", true);
            }
        }

        throw new InvalidOperationException($"No se pudo cargar el manifiesto para el perfil '{profile.Name}' ({profile.Id}).");
    }

    public static ModpackManifest Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("El manifiesto del modpack está vacío.");
        }

        var manifest = JsonSerializer.Deserialize<ModpackManifest>(json, JsonOptions);
        if (manifest == null || manifest.Mods == null)
        {
            throw new InvalidDataException("El manifiesto del modpack no tiene una estructura válida.");
        }

        if (string.IsNullOrWhiteSpace(manifest.ServerId))
        {
            throw new InvalidDataException("El manifiesto del modpack no declara 'serverId'.");
        }

        if (manifest.SchemaVersion != 1 || manifest.Mods.Count == 0 ||
            manifest.Mods.Any(m => m == null || string.IsNullOrWhiteSpace(m.Id) || string.IsNullOrWhiteSpace(m.Version)) ||
            manifest.Mods.Select(m => m.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != manifest.Mods.Count)
            throw new InvalidDataException("Lista de mods no válida o esquema incompatible.");

        foreach (var mod in manifest.Mods.Where(m => m.Managed == ModManagementKind.Auto))
        {
            if (!Uri.TryCreate(mod.DownloadUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps ||
                mod.Sha256 is not { Length: 64 } || !mod.Sha256.All(Uri.IsHexDigit))
                throw new InvalidDataException($"Se requiere HTTPS y SHA-256 para {mod.Id}.");
        }
        return manifest;
    }

    private static void SaveCache(string cachePath, string rawJson)
    {
        try
        {
            var dir = Path.GetDirectoryName(cachePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tmp = cachePath + ".tmp";
            File.WriteAllText(tmp, rawJson);
            File.Move(tmp, cachePath, overwrite: true);
        }
        catch (IOException)
        {
            // No bloquear la carga si falla la escritura de caché.
        }
    }
}
