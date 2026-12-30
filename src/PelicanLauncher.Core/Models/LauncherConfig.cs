using System.Text.Json.Serialization;

namespace PelicanLauncher.Core.Models;

public sealed class LauncherConfig
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("language")]
    public string? Language { get; set; }

    [JsonPropertyName("gameDirectory")]
    public string? GameDirectory { get; set; }

    [JsonPropertyName("activeProfileId")]
    public string ActiveProfileId { get; set; } = "pelican-preview";

    [JsonPropertyName("profiles")]
    public List<ServerProfileConfig> Profiles { get; set; } = new();
}

public sealed class ServerProfileConfig
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonIgnore]
    public bool IsPreview => Id == "pelican-preview";

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("manifestUrl")]
    public string? ManifestUrl { get; set; }

    [JsonPropertyName("localManifestFallbackPath")]
    public string? LocalManifestFallbackPath { get; set; }

    [JsonPropertyName("serverAddressOverride")]
    public string? ServerAddressOverride { get; set; }

    [JsonPropertyName("enabledOptionalModIds")]
    public List<string> EnabledOptionalModIds { get; set; } = new();
}
