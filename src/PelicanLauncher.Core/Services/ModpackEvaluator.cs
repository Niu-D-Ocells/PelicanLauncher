using PelicanLauncher.Core.Models;

namespace PelicanLauncher.Core.Services;

public static class ModpackEvaluator
{
    public static ProfileEvaluationSummary Evaluate(
        ModpackManifest manifest,
        IReadOnlyList<InstalledModInfo> installedMods,
        IReadOnlySet<string>? enabledOptionalModIds = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(installedMods);

        var items = new List<ModEvaluationResult>(manifest.Mods.Count);
        var requiredTotal = 0;
        var requiredReady = 0;
        var autoUpdatesPending = 0;
        var externalActionsPending = 0;

        foreach (var entry in manifest.Mods)
        {
            var isOptionalEnabled = entry.Required ||
                (enabledOptionalModIds != null &&
                 enabledOptionalModIds.Contains(entry.Id, StringComparer.OrdinalIgnoreCase));

            var matches = installedMods
                .Where(m => string.Equals(m.UniqueId, entry.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();

            ModInstallState state;
            string? installedVersion = null;
            string? installedFolder = null;

            if (matches.Count > 1)
            {
                state = ModInstallState.DuplicateDetected;
                installedVersion = string.Join(", ", matches.Select(m => m.Version));
                installedFolder = matches[0].FolderPath;
            }
            else if (matches.Count == 1)
            {
                var match = matches[0];
                installedVersion = match.Version.Trim();
                installedFolder = match.FolderPath;

                state = string.Equals(installedVersion, entry.Version.Trim(), StringComparison.Ordinal)
                    ? ModInstallState.Ok
                    : ModInstallState.VersionMismatch;
            }
            else
            {
                state = isOptionalEnabled
                    ? ModInstallState.Missing
                    : ModInstallState.OptionalNotInstalled;
            }

            if (entry.Required)
            {
                requiredTotal++;
                if (state == ModInstallState.Ok)
                {
                    requiredReady++;
                }
            }

            if (isOptionalEnabled && state != ModInstallState.Ok)
            {
                if (entry.Managed == ModManagementKind.Auto)
                {
                    autoUpdatesPending++;
                }
                else
                {
                    externalActionsPending++;
                }
            }

            items.Add(new ModEvaluationResult(
                entry,
                state,
                installedVersion,
                installedFolder,
                isOptionalEnabled,
                matches.Count));
        }

        var allowed = items.Where(i => i.IsOptionalEnabled).Select(i => i.Entry.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var extra = installedMods.FirstOrDefault(m => !allowed.Contains(m.UniqueId));
        var canLaunch = extra == null && requiredReady == requiredTotal &&
                        items.All(i => !i.IsOptionalEnabled || i.State == ModInstallState.Ok);

        return new ProfileEvaluationSummary(
            canLaunch,
            requiredTotal,
            requiredReady,
            autoUpdatesPending,
            externalActionsPending,
            items, extra?.UniqueId);
    }
}
