using System.Diagnostics;

namespace PelicanLauncher.Core.Services;

public static class SmapiProcessLauncher
{
    public static ProcessStartInfo BuildStartInfo(
        GameInstallationInfo installation,
        string profileModsPath)
    {
        ArgumentNullException.ThrowIfNull(installation);
        if (!installation.IsReady)
        {
            throw new InvalidOperationException("La instalación de Stardew Valley o SMAPI no está lista.");
        }

        if (string.IsNullOrWhiteSpace(profileModsPath))
        {
            throw new ArgumentException("La ruta de mods del perfil no puede estar vacía.", nameof(profileModsPath));
        }

        var fullModsPath = Path.GetFullPath(profileModsPath);
        Directory.CreateDirectory(fullModsPath);

        var startInfo = new ProcessStartInfo
        {
            FileName = installation.SmapiExecutablePath!,
            WorkingDirectory = installation.GameDirectory!,
            UseShellExecute = false
        };

        startInfo.ArgumentList.Add("--mods-path");
        startInfo.ArgumentList.Add(fullModsPath);

        return startInfo;
    }

    public static Process Launch(GameInstallationInfo installation, string profileModsPath)
    {
        var startInfo = BuildStartInfo(installation, profileModsPath);
        return Process.Start(startInfo)
            ?? throw new InvalidOperationException("No se pudo iniciar el proceso de SMAPI.");
    }
}
