using System.Text.Json;

namespace PelicanLauncher.Core.Services;

public sealed record DeviceIdentityInfo(
    bool Exists,
    string? KeyFilePath,
    string? FullFingerprint,
    string? ShortFingerprint);

public static class DeviceIdentityService
{
    public const string PelicanModUniqueId = "Pelican4Ever.SVRTMP";
    public const string RelativeKeyPath = "data/device_key.json";

    public static DeviceIdentityInfo ReadIdentity(string profileModsPath)
    {
        var keyFilePath = FindExistingKeyFilePath(profileModsPath);
        if (keyFilePath == null || !File.Exists(keyFilePath))
        {
            return new DeviceIdentityInfo(false, null, null, null);
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(keyFilePath));
            var fingerprint = ReadStringCaseInsensitive(doc.RootElement, "Fingerprint")?.Trim();
            if (string.IsNullOrWhiteSpace(fingerprint))
            {
                return new DeviceIdentityInfo(true, keyFilePath, null, null);
            }

            var shortFp = fingerprint.Length >= 12
                ? fingerprint[..12]
                : fingerprint;

            return new DeviceIdentityInfo(true, keyFilePath, fingerprint, shortFp);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return new DeviceIdentityInfo(true, keyFilePath, null, null);
        }
    }

    public static void ExportKey(string profileModsPath, string destinationFilePath)
    {
        var sourcePath = FindExistingKeyFilePath(profileModsPath)
            ?? throw new FileNotFoundException("No se encontró device_key.json en el perfil actual.");

        var destDir = Path.GetDirectoryName(destinationFilePath);
        if (!string.IsNullOrEmpty(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        File.Copy(sourcePath, destinationFilePath, overwrite: true);
        RestrictUnixPermissions(destinationFilePath);
    }

    public static DeviceIdentityInfo ImportKey(string sourceKeyFilePath, string profileModsPath)
    {
        if (string.IsNullOrWhiteSpace(sourceKeyFilePath) || !File.Exists(sourceKeyFilePath))
        {
            throw new FileNotFoundException($"No se encontró el archivo de clave '{sourceKeyFilePath}'.", sourceKeyFilePath);
        }

        var json = File.ReadAllText(sourceKeyFilePath);
        ValidateKeyJson(json);

        var modFolder = FindPelicanModFolder(profileModsPath)
            ?? Path.Combine(profileModsPath, "Pelican4Ever");

        var targetPath = Path.Combine(modFolder, "data", "device_key.json");
        var targetDir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }

        var tmpPath = targetPath + ".tmp";
        File.WriteAllText(tmpPath, json);
        RestrictUnixPermissions(tmpPath);
        File.Move(tmpPath, targetPath, overwrite: true);
        RestrictUnixPermissions(targetPath);

        return ReadIdentity(profileModsPath);
    }

    public static void ValidateKeyJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("El archivo device_key.json está vacío.");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("El archivo seleccionado no es un JSON válido.", ex);
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("El archivo device_key.json no contiene un objeto JSON.");
            }

            var pkcs8 = ReadStringCaseInsensitive(doc.RootElement, "Pkcs8Base64");
            if (string.IsNullOrWhiteSpace(pkcs8))
            {
                throw new InvalidDataException("El archivo no contiene una clave privada válida ('Pkcs8Base64').");
            }
        }
    }

    private static string? FindExistingKeyFilePath(string profileModsPath)
    {
        var modFolder = FindPelicanModFolder(profileModsPath);
        if (modFolder != null)
        {
            var candidate = Path.Combine(modFolder, "data", "device_key.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        var defaultCandidate = Path.Combine(profileModsPath, "Pelican4Ever", "data", "device_key.json");
        return File.Exists(defaultCandidate) ? defaultCandidate : null;
    }

    private static string? FindPelicanModFolder(string profileModsPath)
    {
        var installed = SmapiManifestScanner.Scan(profileModsPath);
        return installed
            .FirstOrDefault(m => string.Equals(m.UniqueId, PelicanModUniqueId, StringComparison.OrdinalIgnoreCase))
            ?.FolderPath;
    }

    private static string? ReadStringCaseInsensitive(JsonElement obj, string propertyName)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                return prop.Value.ValueKind == JsonValueKind.String
                    ? prop.Value.GetString()
                    : prop.Value.ToString();
            }
        }

        return null;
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
            // Mejor esfuerzo.
        }
    }
}
