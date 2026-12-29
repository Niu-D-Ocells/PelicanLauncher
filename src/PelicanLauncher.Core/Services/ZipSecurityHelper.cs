using System.IO.Compression;

namespace PelicanLauncher.Core.Services;

public static class ZipSecurityHelper
{
    public static void ExtractZipSafely(string zipFilePath, string destinationDirectory)
    {
        if (string.IsNullOrWhiteSpace(zipFilePath) || !File.Exists(zipFilePath))
        {
            throw new FileNotFoundException($"No se encontró el archivo ZIP '{zipFilePath}'.", zipFilePath);
        }

        using var archive = ZipFile.OpenRead(zipFilePath);
        ExtractArchiveSafely(archive, destinationDirectory);
    }

    public static void ExtractArchiveSafely(ZipArchive archive, string destinationDirectory)
    {
        ArgumentNullException.ThrowIfNull(archive);
        if (string.IsNullOrWhiteSpace(destinationDirectory))
        {
            throw new ArgumentException("El directorio destino no puede estar vacío.", nameof(destinationDirectory));
        }

        Directory.CreateDirectory(destinationDirectory);
        var fullDestRoot = Path.GetFullPath(destinationDirectory);
        if (!fullDestRoot.EndsWith(Path.DirectorySeparatorChar))
        {
            fullDestRoot += Path.DirectorySeparatorChar;
        }

        foreach (var entry in archive.Entries)
        {
            var normalizedEntryName = entry.FullName.Replace('\\', Path.DirectorySeparatorChar)
                                                    .Replace('/', Path.DirectorySeparatorChar);

            if (string.IsNullOrEmpty(normalizedEntryName))
            {
                continue;
            }

            if (Path.IsPathRooted(normalizedEntryName))
            {
                throw new InvalidDataException($"Entrada ZIP no permitida (ruta absoluta): '{entry.FullName}'.");
            }

            var destinationPath = Path.GetFullPath(Path.Combine(fullDestRoot, normalizedEntryName));
            var comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            if (!destinationPath.StartsWith(fullDestRoot, comparison))
            {
                throw new InvalidDataException($"Intento de Zip Slip detectado en la entrada: '{entry.FullName}'.");
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(destinationPath);
                continue;
            }

            var parentDir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            entry.ExtractToFile(destinationPath, overwrite: true);
        }
    }

    public static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        Directory.CreateDirectory(destinationDirectory);

        foreach (var file in Directory.EnumerateFiles(sourceDirectory))
        {
            var targetFile = Path.Combine(destinationDirectory, Path.GetFileName(file));
            File.Copy(file, targetFile, overwrite: true);
        }

        foreach (var subDir in Directory.EnumerateDirectories(sourceDirectory))
        {
            var targetSubDir = Path.Combine(destinationDirectory, Path.GetFileName(subDir));
            CopyDirectory(subDir, targetSubDir);
        }
    }
}
