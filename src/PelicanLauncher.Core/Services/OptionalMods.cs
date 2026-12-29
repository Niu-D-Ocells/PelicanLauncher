using PelicanLauncher.Core.Models;

namespace PelicanLauncher.Core.Services;

public static class OptionalMods
{
    // Keep deactivated mods (including their configuration) outside SMAPI's search path.
    public static void Sync(string mods, ModpackManifest manifest, IReadOnlySet<string> enabled)
    {
        var inactive = Path.Combine(Directory.GetParent(mods)!.FullName, "DisabledMods");
        var activeMods = SmapiManifestScanner.Scan(mods);
        var inactiveMods = SmapiManifestScanner.Scan(inactive);
        foreach (var entry in manifest.Mods)
        {
            var activate = entry.Required || enabled.Contains(entry.Id);
            var from = activate ? inactive : mods;
            var to = activate ? mods : inactive;
            foreach (var mod in (activate ? inactiveMods : activeMods)
                .Where(m => m.UniqueId.Equals(entry.Id, StringComparison.OrdinalIgnoreCase)))
            {
                var relative = Path.GetRelativePath(from, mod.FolderPath);
                if (relative == ".") throw new IOException("El perfil no puede ser un mod individual.");
                var dest = Path.Combine(to, relative);
                if (Directory.Exists(dest))
                    throw new IOException($"Ya existe otra copia de {entry.Name}. Revisa la carpeta del perfil.");
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                Directory.Move(mod.FolderPath, dest);
            }
        }
    }
}
