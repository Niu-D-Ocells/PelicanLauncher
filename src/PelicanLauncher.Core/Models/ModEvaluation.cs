namespace PelicanLauncher.Core.Models;

public enum ModInstallState
{
    Ok,
    Missing,
    VersionMismatch,
    OptionalNotInstalled,
    DuplicateDetected
}

public sealed record ModEvaluationResult(
    ModEntry Entry,
    ModInstallState State,
    string? InstalledVersion,
    string? InstalledFolderPath,
    bool IsOptionalEnabled,
    int MatchCount);

public sealed record ProfileEvaluationSummary(
    bool CanLaunch,
    int RequiredTotal,
    int RequiredReady,
    int AutoUpdatesPending,
    int ExternalActionsPending,
    IReadOnlyList<ModEvaluationResult> Items,
    string? UnexpectedMod = null);
