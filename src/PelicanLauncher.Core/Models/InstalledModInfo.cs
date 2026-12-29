namespace PelicanLauncher.Core.Models;

public sealed record InstalledModInfo(
    string UniqueId,
    string Name,
    string Version,
    string FolderPath,
    string ManifestPath);
