using System.Text.Json.Serialization;

namespace PelicanLauncher.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ModManagementKind
{
    Auto,
    External
}

public sealed class ModpackManifest
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("serverId")]
    public string ServerId { get; set; } = string.Empty;

    [JsonPropertyName("serverName")]
    public string ServerName { get; set; } = string.Empty;

    [JsonPropertyName("serverAddress")]
    public string ServerAddress { get; set; } = string.Empty;

    [JsonPropertyName("discordUrl")]
    public string DiscordUrl { get; set; } = string.Empty;

    [JsonPropertyName("smapiMinVersion")]
    public string SmapiMinVersion { get; set; } = "4.1.0";

    [JsonPropertyName("stardewVersion")]
    public string StardewVersion { get; set; } = "1.6.15";

    [JsonPropertyName("mods")]
    public List<ModEntry> Mods { get; set; } = new();
}

public sealed class ModEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("managed")]
    public ModManagementKind Managed { get; set; } = ModManagementKind.External;

    [JsonPropertyName("required")]
    public bool Required { get; set; } = true;

    [JsonPropertyName("downloadUrl")]
    public string? DownloadUrl { get; set; }

    [JsonPropertyName("pageUrl")]
    public string? PageUrl { get; set; }

    [JsonPropertyName("sha256")]
    public string? Sha256 { get; set; }

    [JsonPropertyName("preservePaths")]
    public List<string> PreservePaths { get; set; } = new();
}
