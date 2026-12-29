using System.Text.RegularExpressions;

namespace PelicanLauncher.Core.Services;

public sealed record GameInstallationInfo(
    string? GameDirectory,
    string? SmapiExecutablePath,
    bool HasGame,
    bool HasSmapi)
{
    public bool IsReady => HasGame && HasSmapi &&
                           !string.IsNullOrWhiteSpace(GameDirectory) &&
                           !string.IsNullOrWhiteSpace(SmapiExecutablePath);
}

public static partial class GameInstallationDetector
{
    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VdfPathRegex();

    public static GameInstallationInfo Detect()
    {
        var candidates = GetCandidateGameDirectories();
        foreach (var candidate in candidates)
        {
            var info = ValidateInstallation(candidate);
            if (info.HasGame)
            {
                return info;
            }
        }

        return new GameInstallationInfo(null, null, false, false);
    }

    public static GameInstallationInfo ValidateInstallation(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return new GameInstallationInfo(folderPath, null, false, false);
        }

        var fullDir = Path.GetFullPath(folderPath);
        var hasGame = File.Exists(Path.Combine(fullDir, "Stardew Valley.dll")) ||
                      File.Exists(Path.Combine(fullDir, "Stardew Valley.exe")) ||
                      File.Exists(Path.Combine(fullDir, "StardewValley"));

        var smapiCandidates = OperatingSystem.IsWindows()
            ? new[] { "StardewModdingAPI.exe" }
            : new[] { "StardewModdingAPI", "StardewModdingAPI.exe" };

        string? smapiPath = null;
        foreach (var candidate in smapiCandidates)
        {
            var path = Path.Combine(fullDir, candidate);
            if (File.Exists(path))
            {
                smapiPath = path;
                break;
            }
        }

        return new GameInstallationInfo(fullDir, smapiPath, hasGame, smapiPath != null);
    }

    public static IReadOnlyList<string> ParseSteamLibraryFoldersVdf(string vdfContent)
    {
        if (string.IsNullOrWhiteSpace(vdfContent))
        {
            return Array.Empty<string>();
        }

        var paths = new List<string>();
        foreach (Match match in VdfPathRegex().Matches(vdfContent))
        {
            if (match.Groups.Count < 2)
            {
                continue;
            }

            var rawPath = match.Groups[1].Value.Replace(@"\\", @"\");
            if (!string.IsNullOrWhiteSpace(rawPath) &&
                !paths.Contains(rawPath, StringComparer.OrdinalIgnoreCase))
            {
                paths.Add(rawPath);
            }
        }

        return paths;
    }

    private static IReadOnlyList<string> GetCandidateGameDirectories()
    {
        var results = new List<string>();
        var steamRoots = GetSteamRoots();

        foreach (var root in steamRoots)
        {
            AddIfUnique(results, Path.Combine(root, "steamapps", "common", "Stardew Valley"));

            var vdfPath = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdfPath))
            {
                try
                {
                    var libs = ParseSteamLibraryFoldersVdf(File.ReadAllText(vdfPath));
                    foreach (var lib in libs)
                    {
                        AddIfUnique(results, Path.Combine(lib, "steamapps", "common", "Stardew Valley"));
                    }
                }
                catch (IOException)
                {
                    // Continuar con el resto de rutas.
                }
            }
        }

        if (OperatingSystem.IsWindows())
        {
            AddIfUnique(results, @"C:\Program Files (x86)\Steam\steamapps\common\Stardew Valley");
            AddIfUnique(results, @"C:\Program Files\Steam\steamapps\common\Stardew Valley");
            AddIfUnique(results, @"C:\Program Files (x86)\GOG Galaxy\Games\Stardew Valley");
            AddIfUnique(results, @"C:\GOG Games\Stardew Valley");
        }
        else if (OperatingSystem.IsMacOS())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            AddIfUnique(results, Path.Combine(home, "Library", "Application Support", "Steam", "steamapps", "common", "Stardew Valley", "Contents", "MacOS"));
            AddIfUnique(results, "/Applications/Stardew Valley.app/Contents/MacOS");
        }
        else
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            AddIfUnique(results, Path.Combine(home, "GOG Games", "Stardew Valley", "game"));
        }

        return results;
    }

    private static IReadOnlyList<string> GetSteamRoots()
    {
        var roots = new List<string>();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (OperatingSystem.IsWindows())
        {
            AddIfUnique(roots, @"C:\Program Files (x86)\Steam");
            AddIfUnique(roots, @"C:\Program Files\Steam");
        }
        else if (OperatingSystem.IsMacOS())
        {
            AddIfUnique(roots, Path.Combine(home, "Library", "Application Support", "Steam"));
        }
        else
        {
            AddIfUnique(roots, Path.Combine(home, ".steam", "steam"));
            AddIfUnique(roots, Path.Combine(home, ".local", "share", "Steam"));
            AddIfUnique(roots, Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"));
        }

        return roots;
    }

    private static void AddIfUnique(List<string> list, string path)
    {
        if (!string.IsNullOrWhiteSpace(path) && !list.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            list.Add(path);
        }
    }
}
