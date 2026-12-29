using CommunityToolkit.Mvvm.ComponentModel;
using PelicanLauncher.Core.Models;

namespace PelicanLauncher.App.ViewModels;

public sealed partial class ModRowViewModel : ObservableObject
{
    private readonly Action<string, bool> _onOptionalToggled;
    private bool _suppressToggleCallback;

    public ModEntry Entry { get; }
    public ModInstallState State { get; }
    public string Name => Entry.Name;
    public Avalonia.Media.IImage ModIcon => ModIcons.For(Entry.Id);
    public string UniqueId => Entry.Id;
    public string RequiredVersion => Entry.Version;
    public string InstalledVersionDisplay { get; }
    public string VersionSummaryText { get; }
    public string StatusBadgeText { get; }
    public string StatusBadgeBackground { get; }
    public string ManagementText { get; }
    public bool IsRequired => Entry.Required;
    public bool IsOptional => !Entry.Required;
    public bool IsExternal => Entry.Managed == ModManagementKind.External;
    public bool IsAuto => Entry.Managed == ModManagementKind.Auto;
    public bool HasPageUrl => IsExternal && !string.IsNullOrWhiteSpace(Entry.PageUrl);
    public bool ShowDownloadButton => HasPageUrl && State != ModInstallState.Ok && (IsRequired || IsOptionalEnabled);

    [ObservableProperty]
    private bool _isOptionalEnabled;

    public ModRowViewModel(ModEvaluationResult evaluation, Action<string, bool> onOptionalToggled)
    {
        _onOptionalToggled = onOptionalToggled;
        Entry = evaluation.Entry;
        State = evaluation.State;

        _suppressToggleCallback = true;
        _isOptionalEnabled = evaluation.IsOptionalEnabled;
        _suppressToggleCallback = false;

        InstalledVersionDisplay = string.IsNullOrWhiteSpace(evaluation.InstalledVersion)
            ? "—"
            : evaluation.InstalledVersion;

        VersionSummaryText = evaluation.State switch
        {
            ModInstallState.VersionMismatch => $"{InstalledVersionDisplay} → {RequiredVersion}",
            _ => RequiredVersion
        };

        ManagementText = Entry.Managed == ModManagementKind.Auto ? "Automático" : "ZIP externo";

        (StatusBadgeText, StatusBadgeBackground) = evaluation.State switch
        {
            ModInstallState.Ok => ("Listo", "#2E7D52"),
            ModInstallState.Missing => ("Falta", "#9B2C2C"),
            ModInstallState.VersionMismatch => ("Versión ≠", "#975A16"),
            ModInstallState.DuplicateDetected => ("Duplicado", "#9B2C2C"),
            ModInstallState.OptionalNotInstalled => ("Inactivo", "#82613E"),
            _ => ("?", "#3B2F2F")
        };
    }

    partial void OnIsOptionalEnabledChanged(bool value)
    {
        if (_suppressToggleCallback || !IsOptional)
        {
            return;
        }

        _onOptionalToggled(Entry.Id, value);
    }
}
