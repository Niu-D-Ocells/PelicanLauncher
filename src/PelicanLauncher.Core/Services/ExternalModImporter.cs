using PelicanLauncher.Core.Models;

namespace PelicanLauncher.Core.Services;

public enum ImportedModOutcome
{
    ImportedExactMatch,
    ImportedVersionMismatch,
    IgnoredUnrelated
}

public sealed record ImportedModItem(
    string UniqueId,
    string Name,
    string Version,
    string? ExpectedVersion,
    ImportedModOutcome Outcome,
    string? TargetFolderPath);

public sealed record ExternalImportResult(
    bool Success,
    string SummaryMessage,
    IReadOnlyList<ImportedModItem> Items);

public static class ExternalModImporter
{
    public static ExternalImportResult ImportZip(
        string zipFilePath,
        ModpackManifest manifest,
        string profileModsPath)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrWhiteSpace(zipFilePath) || !File.Exists(zipFilePath))
        {
            return new ExternalImportResult(
                false,
                $"No se encontró el archivo ZIP: '{zipFilePath}'.",
                Array.Empty<ImportedModItem>());
        }

        Directory.CreateDirectory(profileModsPath);
        var stagingDir = Path.Combine(Path.GetTempPath(), $"p4e-import-{Guid.NewGuid():N}");

        try
        {
            ZipSecurityHelper.ExtractZipSafely(zipFilePath, stagingDir);
            var discovered = SmapiManifestScanner.Scan(stagingDir);
            if (discovered.Count == 0)
            {
                return new ExternalImportResult(
                    false,
                    "El archivo ZIP no contiene ningún manifest.json válido de SMAPI.",
                    Array.Empty<ImportedModItem>());
            }

            var manifestById = manifest.Mods.Where(m => m.Managed == ModManagementKind.External).ToDictionary(
                m => m.Id,
                m => m,
                StringComparer.OrdinalIgnoreCase);

            var relevant = discovered
                .Where(m => manifestById.ContainsKey(m.UniqueId))
                .ToList();

            var items = new List<ImportedModItem>(discovered.Count);

            if (relevant.Count == 0)
            {
                foreach (var mod in discovered)
                {
                    items.Add(new ImportedModItem(
                        mod.UniqueId,
                        mod.Name,
                        mod.Version,
                        null,
                        ImportedModOutcome.IgnoredUnrelated,
                        null));
                }

                return new ExternalImportResult(
                    false,
                    "El ZIP no contiene ninguno de los mods declarados en el manifiesto del servidor.",
                    items);
            }

            var existingInstalled = SmapiManifestScanner.Scan(profileModsPath);
            var exactCount = 0;
            var mismatchCount = 0;

            foreach (var mod in discovered)
            {
                if (!manifestById.TryGetValue(mod.UniqueId, out var expectedEntry))
                {
                    items.Add(new ImportedModItem(
                        mod.UniqueId,
                        mod.Name,
                        mod.Version,
                        null,
                        ImportedModOutcome.IgnoredUnrelated,
                        null));
                    continue;
                }

                var previousCopies = existingInstalled
                    .Where(e => string.Equals(e.UniqueId, mod.UniqueId, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var folderName = ResolveFolderName(mod, stagingDir);
                if (folderName is "." or ".." || folderName.StartsWith('.'))
                    throw new InvalidDataException("Nombre de carpeta no válido.");
                var targetPath = Path.Combine(profileModsPath, folderName);
                if (Directory.Exists(targetPath) && !previousCopies.Any(m => m.FolderPath == Path.GetFullPath(targetPath)))
                    throw new InvalidDataException($"La carpeta {folderName} ya pertenece a otro mod.");

                foreach (var prev in previousCopies)
                {
                    if (Directory.Exists(prev.FolderPath))
                    {
                        Directory.Delete(prev.FolderPath, recursive: true);
                    }
                }


                ZipSecurityHelper.CopyDirectory(mod.FolderPath, targetPath);

                var isExact = string.Equals(mod.Version.Trim(), expectedEntry.Version.Trim(), StringComparison.Ordinal);
                if (isExact)
                {
                    exactCount++;
                }
                else
                {
                    mismatchCount++;
                }

                items.Add(new ImportedModItem(
                    mod.UniqueId,
                    mod.Name,
                    mod.Version,
                    expectedEntry.Version,
                    isExact ? ImportedModOutcome.ImportedExactMatch : ImportedModOutcome.ImportedVersionMismatch,
                    targetPath));
            }

            var message = mismatchCount == 0
                ? $"Importado(s) {exactCount} mod(s) con la versión exacta requerida."
                : $"Importado(s) {exactCount} exacto(s) y {mismatchCount} con versión distinta a la requerida.";

            return new ExternalImportResult(true, message, items);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or InvalidOperationException)
        {
            return new ExternalImportResult(
                false,
                $"No se pudo importar el ZIP: {ex.Message}",
                Array.Empty<ImportedModItem>());
        }
        finally
        {
            try
            {
                if (Directory.Exists(stagingDir))
                {
                    Directory.Delete(stagingDir, recursive: true);
                }
            }
            catch
            {
                // Ignorar errores de limpieza temporal.
            }
        }
    }

    private static string ResolveFolderName(InstalledModInfo mod, string stagingDir)
    {
        var fullModDir = Path.GetFullPath(mod.FolderPath);
        var fullStaging = Path.GetFullPath(stagingDir);

        if (!string.Equals(fullModDir, fullStaging, StringComparison.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(fullModDir);
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }
        }

        var invalid = Path.GetInvalidFileNameChars();
        var cleanId = new string(mod.UniqueId.Where(c => !invalid.Contains(c)).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleanId) ? "ImportedMod" : cleanId;
    }
}
