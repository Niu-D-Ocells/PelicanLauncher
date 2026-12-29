using System.Security.Cryptography;
using PelicanLauncher.Core.Models;

namespace PelicanLauncher.Core.Services;

public sealed record ModUpdateResult(
    string ModId,
    string Version,
    string InstalledFolderPath,
    IReadOnlyList<string> RestoredPaths);

public sealed class ProprietaryModUpdater
{
    private static readonly string[] DefaultPreservePaths =
    [
        "data/device_key.json",
        "config.json"
    ];

    private readonly HttpClient _httpClient;

    public ProprietaryModUpdater(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
    }

    public async Task<ModUpdateResult> UpdateFromUrlAsync(
        ModEntry entry,
        string profileModsPath,
        string profileBackupPath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Managed != ModManagementKind.Auto)
        {
            throw new InvalidOperationException($"El mod '{entry.Id}' no está configurado como actualización automática.");
        }

        if (string.IsNullOrWhiteSpace(entry.DownloadUrl))
        {
            throw new InvalidOperationException($"El mod '{entry.Id}' no tiene 'downloadUrl' en el manifiesto.");
        }

        var tempZip = Path.Combine(Path.GetTempPath(), $"p4e-mod-{Guid.NewGuid():N}.zip");
        try
        {
            await DownloadFileAsync(entry.DownloadUrl, tempZip, progress, cancellationToken).ConfigureAwait(false);
            return InstallFromLocalZip(entry, tempZip, profileModsPath, profileBackupPath);
        }
        finally
        {
            TryDeleteFile(tempZip);
        }
    }

    public ModUpdateResult InstallFromLocalZip(
        ModEntry entry,
        string zipFilePath,
        string profileModsPath,
        string profileBackupPath)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (string.IsNullOrWhiteSpace(zipFilePath) || !File.Exists(zipFilePath))
        {
            throw new FileNotFoundException($"No se encontró el paquete ZIP '{zipFilePath}'.", zipFilePath);
        }

        if (!string.IsNullOrWhiteSpace(entry.Sha256))
        {
            var actualHash = ComputeSha256Hex(zipFilePath);
            var expectedHash = entry.Sha256.Trim();
            if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"Fallo de verificación SHA-256 para '{entry.Id}': esperado {expectedHash}, obtenido {actualHash}.");
            }
        }

        Directory.CreateDirectory(profileModsPath);
        Directory.CreateDirectory(profileBackupPath);

        var stagingDir = Path.Combine(Path.GetTempPath(), $"p4e-stage-{Guid.NewGuid():N}");
        var tempPreserveDir = Path.Combine(Path.GetTempPath(), $"p4e-keep-{Guid.NewGuid():N}");
        var persistentBackupDir = Path.Combine(profileBackupPath, SanitizeFolderName(entry.Id));

        try
        {
            ZipSecurityHelper.ExtractZipSafely(zipFilePath, stagingDir);

            var extractedMods = SmapiManifestScanner.Scan(stagingDir);
            var matchedSource = extractedMods.FirstOrDefault(m =>
                string.Equals(m.UniqueId, entry.Id, StringComparison.OrdinalIgnoreCase));

            if (matchedSource == null)
            {
                throw new InvalidDataException(
                    $"El ZIP descargado no contiene ningún manifest.json para '{entry.Id}'.");
            }

            if (!string.Equals(matchedSource.Version.Trim(), entry.Version.Trim(), StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"El ZIP contiene la versión '{matchedSource.Version}' de '{entry.Id}', pero el manifiesto exige '{entry.Version}'.");
            }

            var existingMatches = SmapiManifestScanner.Scan(profileModsPath)
                .Where(m => string.Equals(m.UniqueId, entry.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var preserveList = BuildPreserveList(entry.PreservePaths);
            var preservedRelativePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var existing in existingMatches)
            {
                BackupPreservedFiles(existing.FolderPath, preserveList, tempPreserveDir, persistentBackupDir, preservedRelativePaths);
            }

            var targetFolderName = ResolveTargetFolderName(entry, existingMatches, matchedSource.FolderPath, stagingDir);
            var targetFolderPath = Path.Combine(profileModsPath, targetFolderName);

            foreach (var existing in existingMatches)
            {
                TryDeleteDirectory(existing.FolderPath);
            }

            if (Directory.Exists(targetFolderPath))
            {
                TryDeleteDirectory(targetFolderPath);
            }

            ZipSecurityHelper.CopyDirectory(matchedSource.FolderPath, targetFolderPath);

            var restoredPaths = RestorePreservedFiles(tempPreserveDir, targetFolderPath, preservedRelativePaths);
            return new ModUpdateResult(entry.Id, matchedSource.Version, targetFolderPath, restoredPaths);
        }
        finally
        {
            TryDeleteDirectory(stagingDir);
            TryDeleteDirectory(tempPreserveDir);
        }
    }

    public static string ComputeSha256Hex(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        var hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private async Task DownloadFileAsync(
        string url,
        string destinationPath,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength ?? -1L;
        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

        var buffer = new byte[81920];
        long totalRead = 0;
        int bytesRead;

        while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
            totalRead += bytesRead;

            if (totalBytes > 0 && progress != null)
            {
                progress.Report(Math.Clamp((double)totalRead / totalBytes, 0d, 1d));
            }
        }

        progress?.Report(1d);
    }

    private static IReadOnlyList<string> BuildPreserveList(IReadOnlyList<string> manifestPreservePaths)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in DefaultPreservePaths)
        {
            set.Add(path.Replace('\\', '/'));
        }

        foreach (var path in manifestPreservePaths)
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                set.Add(path.Trim().Replace('\\', '/'));
            }
        }

        return set.ToList();
    }

    private static void BackupPreservedFiles(
        string existingFolder,
        IReadOnlyList<string> preservePaths,
        string tempPreserveDir,
        string persistentBackupDir,
        HashSet<string> preservedRelativePaths)
    {
        foreach (var rel in preservePaths)
        {
            var normalizedRel = rel.Replace('/', Path.DirectorySeparatorChar);
            var sourceFile = Path.Combine(existingFolder, normalizedRel);
            if (!File.Exists(sourceFile))
            {
                continue;
            }

            if (!IsPathInside(sourceFile, existingFolder))
            {
                continue;
            }

            CopyFileWithParents(sourceFile, Path.Combine(tempPreserveDir, normalizedRel));
            CopyFileWithParents(sourceFile, Path.Combine(persistentBackupDir, normalizedRel));

            if (rel.EndsWith("device_key.json", StringComparison.OrdinalIgnoreCase))
            {
                RestrictUnixPermissions(Path.Combine(tempPreserveDir, normalizedRel));
                RestrictUnixPermissions(Path.Combine(persistentBackupDir, normalizedRel));
            }

            preservedRelativePaths.Add(rel);
        }
    }

    private static IReadOnlyList<string> RestorePreservedFiles(
        string tempPreserveDir,
        string targetFolderPath,
        HashSet<string> preservedRelativePaths)
    {
        var restored = new List<string>();
        foreach (var rel in preservedRelativePaths)
        {
            var normalizedRel = rel.Replace('/', Path.DirectorySeparatorChar);
            var backupFile = Path.Combine(tempPreserveDir, normalizedRel);
            if (!File.Exists(backupFile))
            {
                continue;
            }

            var destinationFile = Path.Combine(targetFolderPath, normalizedRel);
            if (!IsPathInside(destinationFile, targetFolderPath))
            {
                continue;
            }

            CopyFileWithParents(backupFile, destinationFile);
            if (rel.EndsWith("device_key.json", StringComparison.OrdinalIgnoreCase))
            {
                RestrictUnixPermissions(destinationFile);
            }

            restored.Add(rel);
        }

        return restored;
    }

    private static string ResolveTargetFolderName(
        ModEntry entry,
        IReadOnlyList<InstalledModInfo> existingMatches,
        string matchedSourceFolder,
        string stagingDir)
    {
        if (existingMatches.Count == 1)
        {
            var existingName = Path.GetFileName(existingMatches[0].FolderPath);
            if (!string.IsNullOrWhiteSpace(existingName))
            {
                return existingName;
            }
        }

        var fullSource = Path.GetFullPath(matchedSourceFolder);
        var fullStaging = Path.GetFullPath(stagingDir);
        if (!string.Equals(fullSource, fullStaging, StringComparison.OrdinalIgnoreCase))
        {
            var sourceFolderName = Path.GetFileName(fullSource);
            if (!string.IsNullOrWhiteSpace(sourceFolderName))
            {
                return sourceFolderName;
            }
        }

        return SanitizeFolderName(string.IsNullOrWhiteSpace(entry.Name) ? entry.Id : entry.Name.Replace(" ", string.Empty));
    }

    private static void CopyFileWithParents(string source, string destination)
    {
        var dir = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.Copy(source, destination, overwrite: true);
    }

    private static bool IsPathInside(string candidatePath, string rootPath)
    {
        var fullCandidate = Path.GetFullPath(candidatePath);
        var fullRoot = Path.GetFullPath(rootPath);
        if (!fullRoot.EndsWith(Path.DirectorySeparatorChar))
        {
            fullRoot += Path.DirectorySeparatorChar;
        }

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        return fullCandidate.StartsWith(fullRoot, comparison);
    }

    private static void RestrictUnixPermissions(string filePath)
    {
        if (OperatingSystem.IsWindows() || !File.Exists(filePath))
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(filePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch
        {
            // Mejor esfuerzo en sistemas de archivos sin soporte POSIX.
        }
    }

    private static string SanitizeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Where(c => !invalid.Contains(c)).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "Mod" : cleaned;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignorar errores de limpieza temporal.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Ignorar errores de limpieza temporal.
        }
    }
}
