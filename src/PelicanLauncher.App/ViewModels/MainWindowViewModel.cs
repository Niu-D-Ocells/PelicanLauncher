using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PelicanLauncher.Core.Models;
using PelicanLauncher.Core.Services;

namespace PelicanLauncher.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly ProfileStore _profileStore;
    private readonly ManifestLoader _manifestLoader;
    private readonly ProprietaryModUpdater _updater;
    private LauncherConfig _config;
    private ModpackManifest? _currentManifest;
    private bool _profileBlocked;
    private GameInstallationInfo _installation = new(null, null, false, false);

    public ObservableCollection<ServerProfileConfig> Profiles { get; } = new();
    public ObservableCollection<ModRowViewModel> ModRows { get; } = new();

    public Bitmap? SeasonalStallBitmap { get; }
    public string SeasonalStallAssetUri { get; }

    [ObservableProperty]
    private ServerProfileConfig? _selectedProfile;

    [ObservableProperty]
    private string _statusMessage = "Inicializando lanzador...";

    [ObservableProperty]
    private string _manifestSourceText = string.Empty;

    [ObservableProperty]
    private string _gameDirectoryText = "Detectando instalación de Stardew Valley...";

    [ObservableProperty]
    private string _smapiStatusText = "Buscando SMAPI...";

    [ObservableProperty]
    private string _smapiBadgeBackground = "#3B2F2F";

    [ObservableProperty]
    private bool _needsGameSetup;

    [ObservableProperty]
    private bool _showInstallSmapiLink;

    [ObservableProperty]
    private string _summaryText = "Sin evaluar";

    [ObservableProperty]
    private bool _canLaunch;

    [ObservableProperty]
    private string _playButtonText = "Faltan mods";

    [ObservableProperty]
    private bool _hasAutoUpdatesPending;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private double _updateProgress;

    [ObservableProperty]
    private bool _isAddProfilePanelOpen;

    [ObservableProperty]
    private bool _isSettingsDrawerOpen;

    [ObservableProperty]
    private string _newProfileName = string.Empty;

    [ObservableProperty]
    private string _newProfileManifestSource = string.Empty;

    [ObservableProperty]
    private string _deviceFingerprintDisplay = "Se generará al conectar";

    [ObservableProperty]
    private bool _hasDeviceKey;

    [ObservableProperty]
    private bool _hasDiscordUrl;

    [ObservableProperty]
    private string _discordUrl = string.Empty;

    [ObservableProperty]
    private string _serverAddressDisplay = string.Empty;

    [ObservableProperty]
    private bool _hasServerAddress;

    private string? _fullFingerprint;

    public MainWindowViewModel(
        ProfileStore? profileStore = null,
        ManifestLoader? manifestLoader = null,
        ProprietaryModUpdater? updater = null)
    {
        SeasonalStallAssetUri = ResolveSeasonalStallUri(DateTime.Now.Month);
        SeasonalStallBitmap = TryLoadAvaloniaBitmap(SeasonalStallAssetUri);

        _profileStore = profileStore ?? new ProfileStore();
        _manifestLoader = manifestLoader ?? new ManifestLoader();
        _updater = updater ?? new ProprietaryModUpdater();
        _config = _profileStore.LoadConfig();

        foreach (var profile in _config.Profiles)
        {
            Profiles.Add(profile);
        }

        _selectedProfile = Profiles.FirstOrDefault(p =>
                               string.Equals(p.Id, _config.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                           ?? Profiles.FirstOrDefault();
    }

    public async Task InitializeAsync()
    {
        RefreshGameInstallation();
        await LoadActiveProfileAsync();
    }

    partial void OnSelectedProfileChanged(ServerProfileConfig? value)
    {
        if (value == null)
        {
            return;
        }

        _config.ActiveProfileId = value.Id;
        _profileStore.SaveConfig(_config);
        _ = LoadActiveProfileAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        RefreshGameInstallation();
        await LoadActiveProfileAsync();
    }

    [RelayCommand]
    private void ToggleAddProfilePanel()
    {
        IsAddProfilePanelOpen = !IsAddProfilePanelOpen;
        if (IsAddProfilePanelOpen)
        {
            IsSettingsDrawerOpen = false;
            NewProfileName = string.Empty;
            NewProfileManifestSource = string.Empty;
        }
    }

    [RelayCommand]
    private void ToggleSettingsDrawer()
    {
        IsSettingsDrawerOpen = !IsSettingsDrawerOpen;
        if (IsSettingsDrawerOpen)
        {
            IsAddProfilePanelOpen = false;
        }
    }

    [RelayCommand]
    private void AddProfile()
    {
        var name = NewProfileName.Trim();
        var source = NewProfileManifestSource.Trim();

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(source))
        {
            StatusMessage = "Introduce un nombre y una URL HTTP(S) o ruta local al modpack.json.";
            return;
        }

        var id = ProfileStore.SanitizeProfileId(name);
        var suffix = 2;
        var baseId = id;
        while (_config.Profiles.Any(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)))
        {
            id = $"{baseId}-{suffix++}";
        }

        var isUrl = source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    source.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        var profile = new ServerProfileConfig
        {
            Id = id,
            Name = name,
            ManifestUrl = isUrl ? source : null,
            LocalManifestFallbackPath = isUrl ? null : source
        };

        _config.Profiles.Add(profile);
        _config.ActiveProfileId = profile.Id;
        _profileStore.SaveConfig(_config);

        Profiles.Add(profile);
        IsAddProfilePanelOpen = false;
        SelectedProfile = profile;
    }

    [RelayCommand]
    private async Task UpdateProprietaryModsAsync()
    {
        if (SelectedProfile == null || _currentManifest == null || IsBusy)
        {
            return;
        }

        var pending = ModRows
            .Where(r => r.IsAuto && r.State != ModInstallState.Ok && (r.IsRequired || r.IsOptionalEnabled))
            .Select(r => r.Entry)
            .ToList();

        if (pending.Count == 0)
        {
            StatusMessage = "Todos los mods propios ya están al día.";
            return;
        }

        IsBusy = true;
        UpdateProgress = 0;

        try
        {
            _profileStore.EnsureProfileDirectories(SelectedProfile.Id);
            var modsPath = _profileStore.GetProfileModsPath(SelectedProfile.Id);
            var backupPath = _profileStore.GetProfileBackupPath(SelectedProfile.Id);

            var updated = 0;
            for (var i = 0; i < pending.Count; i++)
            {
                var entry = pending[i];
                StatusMessage = $"Actualizando {entry.Name} {entry.Version}...";
                var progress = new Progress<double>(p =>
                {
                    UpdateProgress = ((i + p) / pending.Count) * 100d;
                });

                var result = await _updater.UpdateFromUrlAsync(entry, modsPath, backupPath, progress);
                updated++;

                if (result.RestoredPaths.Count > 0)
                {
                    StatusMessage = $"{entry.Name} actualizado (preservado: {string.Join(", ", result.RestoredPaths)}).";
                }
            }

            UpdateProgress = 100;
            StatusMessage = updated == 1 ? "Se actualizó un mod propio." : $"Se actualizaron {updated} mods propios.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al actualizar mods propios: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            EvaluateCurrentProfile();
        }
    }

    [RelayCommand]
    private void OpenUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"No se pudo abrir el enlace: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenInstallSmapi() => OpenUrl("https://smapi.io/");

    [RelayCommand]
    private void OpenDiscord() => OpenUrl(DiscordUrl);

    [RelayCommand]
    private void OpenProfileFolder()
    {
        if (SelectedProfile == null)
        {
            return;
        }

        _profileStore.EnsureProfileDirectories(SelectedProfile.Id);
        var modsPath = _profileStore.GetProfileModsPath(SelectedProfile.Id);
        OpenUrl(modsPath);
    }

    [RelayCommand]
    private void LaunchGame()
    {
        if (SelectedProfile == null)
        {
            return;
        }

        if (!_installation.IsReady)
        {
            StatusMessage = "Configura una carpeta válida de Stardew Valley con SMAPI antes de lanzar.";
            return;
        }

        if (IsBusy || _currentManifest == null) return;
        EvaluateCurrentProfile();
        if (!CanLaunch)
        {
            if (!_profileBlocked)
                StatusMessage = "Faltan mods seleccionados o alguna versión no coincide con el servidor.";
            return;
        }

        try
        {
            var modsPath = _profileStore.GetProfileModsPath(SelectedProfile.Id);
            SmapiProcessLauncher.Launch(_installation, modsPath);
            StatusMessage = $"Iniciado '{SelectedProfile.Name}' en perfil aislado.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"No se pudo iniciar SMAPI: {ex.Message}";
        }
    }

    public void SetGameDirectory(string folderPath)
    {
        _config.GameDirectory = folderPath;
        _profileStore.SaveConfig(_config);
        RefreshGameInstallation();
        EvaluateCurrentProfile();
    }

    public void ImportZipFiles(IEnumerable<string> zipPaths)
    {
        if (SelectedProfile == null || _currentManifest == null || IsBusy)
        {
            StatusMessage = "Espera a que se cargue el manifiesto del perfil antes de importar ZIPs.";
            return;
        }

        _profileStore.EnsureProfileDirectories(SelectedProfile.Id);
        var modsPath = _profileStore.GetProfileModsPath(SelectedProfile.Id);
        var messages = new List<string>();

        foreach (var path in zipPaths)
        {
            var result = ExternalModImporter.ImportZip(path, _currentManifest, modsPath);
            messages.Add($"{Path.GetFileName(path)}: {result.SummaryMessage}");
        }

        StatusMessage = messages.Count > 0
            ? string.Join(" | ", messages)
            : "No se seleccionaron archivos ZIP.";
        EvaluateCurrentProfile();
    }

    public string? GetFullFingerprintForCopy() => _fullFingerprint;

    public void ExportDeviceKey(string destinationPath)
    {
        if (SelectedProfile == null)
        {
            return;
        }

        try
        {
            var modsPath = _profileStore.GetProfileModsPath(SelectedProfile.Id);
            DeviceIdentityService.ExportKey(modsPath, destinationPath);
            StatusMessage = $"Clave exportada en '{destinationPath}'.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"No se pudo exportar la clave: {ex.Message}";
        }
    }

    public void ImportDeviceKey(string sourcePath)
    {
        if (SelectedProfile == null)
        {
            return;
        }

        try
        {
            _profileStore.EnsureProfileDirectories(SelectedProfile.Id);
            var modsPath = _profileStore.GetProfileModsPath(SelectedProfile.Id);
            var identity = DeviceIdentityService.ImportKey(sourcePath, modsPath);
            ApplyDeviceIdentity(identity);
            StatusMessage = identity.ShortFingerprint != null
                ? $"Clave importada (huella: {identity.ShortFingerprint})."
                : "Clave importada correctamente.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"No se pudo importar la clave: {ex.Message}";
        }
    }

    private int _loadRevision;

    private async Task LoadActiveProfileAsync()
    {
        if (SelectedProfile == null)
        {
            return;
        }

        var revision = ++_loadRevision;
        _currentManifest = null;
        ModRows.Clear();
        CanLaunch = false;
        HasAutoUpdatesPending = false;
        _profileStore.EnsureProfileDirectories(SelectedProfile.Id);

        try
        {
            var loadResult = await _manifestLoader.LoadAsync(
                SelectedProfile,
                _profileStore,
                ReadEmbeddedPreviewManifest);

            if (revision != _loadRevision) return;
            _currentManifest = loadResult.Manifest;
            ManifestSourceText = $"Origen: {loadResult.SourceDescription}";
            DiscordUrl = _currentManifest.DiscordUrl;
            HasDiscordUrl = !string.IsNullOrWhiteSpace(DiscordUrl);

            var address = !string.IsNullOrWhiteSpace(SelectedProfile.ServerAddressOverride)
                ? SelectedProfile.ServerAddressOverride
                : _currentManifest.ServerAddress;

            ServerAddressDisplay = address;
            HasServerAddress = !string.IsNullOrWhiteSpace(address);

            StatusMessage = loadResult.IsFromFallbackOrCache || string.IsNullOrEmpty(SelectedProfile.ManifestUrl)
                ? "Perfil cargado (sin conexión o fuente local)."
                : "Manifiesto sincronizado con el servidor.";
            EvaluateCurrentProfile();
        }
        catch (Exception ex)
        {
            if (revision != _loadRevision) return;
            _currentManifest = null;
            ModRows.Clear();
            CanLaunch = false;
            PlayButtonText = "Sin manifiesto";
            HasAutoUpdatesPending = false;
            SummaryText = "Error de manifiesto";
            StatusMessage = $"No se pudo cargar el manifiesto: {ex.Message}";
        }
    }

    private void RefreshGameInstallation()
    {
        _installation = !string.IsNullOrWhiteSpace(_config.GameDirectory)
            ? GameInstallationDetector.ValidateInstallation(_config.GameDirectory)
            : GameInstallationDetector.Detect();

        NeedsGameSetup = !_installation.IsReady;

        if (_installation.HasGame && _installation.GameDirectory != null)
        {
            GameDirectoryText = _installation.GameDirectory;
        }
        else
        {
            GameDirectoryText = "No detectado — selecciona la carpeta de Stardew Valley";
        }

        if (_installation.IsReady)
        {
            SmapiStatusText = "SMAPI listo";
            SmapiBadgeBackground = "#2E7D52";
            ShowInstallSmapiLink = false;
        }
        else if (_installation.HasGame)
        {
            SmapiStatusText = "Falta SMAPI";
            SmapiBadgeBackground = "#9B2C2C";
            ShowInstallSmapiLink = true;
        }
        else
        {
            SmapiStatusText = "Sin juego";
            SmapiBadgeBackground = "#975A16";
            ShowInstallSmapiLink = true;
        }

        UpdatePlayButtonState();
    }

    private void EvaluateCurrentProfile()
    {
        if (SelectedProfile == null || _currentManifest == null)
        {
            return;
        }

        var modsPath = _profileStore.GetProfileModsPath(SelectedProfile.Id);
        var optionalSet = new HashSet<string>(SelectedProfile.EnabledOptionalModIds, StringComparer.OrdinalIgnoreCase);

        try
        {
            _profileBlocked = false;
            OptionalMods.Sync(modsPath, _currentManifest, optionalSet);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CanLaunch = false;
            HasAutoUpdatesPending = false;
            _profileBlocked = true;
            PlayButtonText = "Revisar perfil";
            StatusMessage = ex.Message;
            return;
        }
        var installedMods = SmapiManifestScanner.Scan(modsPath);
        var summary = ModpackEvaluator.Evaluate(_currentManifest, installedMods, optionalSet);

        ModRows.Clear();
        foreach (var item in summary.Items)
        {
            ModRows.Add(new ModRowViewModel(item, OnOptionalModToggled));
        }

        HasAutoUpdatesPending = summary.AutoUpdatesPending > 0;
        CanLaunch = summary.CanLaunch && _installation.IsReady;
        UpdatePlayButtonState();

        if (summary.UnexpectedMod != null)
        {
            _profileBlocked = true;
            PlayButtonText = "Revisar perfil";
            StatusMessage = $"Mod ajeno al perfil: {summary.UnexpectedMod}. Retíralo del perfil y pulsa Refrescar.";
        }

        var selected = summary.Items.Where(item => item.IsOptionalEnabled).ToList();
        SummaryText = $"{selected.Count(item => item.State == ModInstallState.Ok)}/{selected.Count} listos";

        var identity = DeviceIdentityService.ReadIdentity(modsPath);
        ApplyDeviceIdentity(identity);
    }

    private void UpdatePlayButtonState()
    {
        if (!_installation.IsReady)
        {
            PlayButtonText = _installation.HasGame ? "Falta SMAPI" : "Sin juego";
        }
        else if (CanLaunch)
        {
            PlayButtonText = "▶  Jugar";
        }
        else
        {
            PlayButtonText = "Faltan mods";
        }
    }

    private void ApplyDeviceIdentity(DeviceIdentityInfo identity)
    {
        HasDeviceKey = identity.Exists;
        _fullFingerprint = identity.FullFingerprint;

        if (!identity.Exists)
        {
            DeviceFingerprintDisplay = "Se generará al conectar";
        }
        else if (!string.IsNullOrWhiteSpace(identity.ShortFingerprint))
        {
            DeviceFingerprintDisplay = identity.ShortFingerprint;
        }
        else
        {
            DeviceFingerprintDisplay = "Clave detectada";
        }
    }

    private void OnOptionalModToggled(string modId, bool isEnabled)
    {
        if (SelectedProfile == null)
        {
            return;
        }

        SelectedProfile.EnabledOptionalModIds.RemoveAll(id =>
            string.Equals(id, modId, StringComparison.OrdinalIgnoreCase));

        if (isEnabled)
        {
            SelectedProfile.EnabledOptionalModIds.Add(modId);
        }

        _profileStore.SaveConfig(_config);
        EvaluateCurrentProfile();
        if (isEnabled && HasAutoUpdatesPending && !_profileBlocked)
            StatusMessage = "Pulsa Actualizar mods para instalar los seleccionados.";
        else if (!_profileBlocked)
            StatusMessage = "Preferencias de mods guardadas para este perfil.";
    }

    private static string ResolveSeasonalStallUri(int month) => month switch
    {
        3 or 4 or 5 => "avares://PelicanLauncher.App/Assets/market_stall_spring.png",
        6 or 7 or 8 => "avares://PelicanLauncher.App/Assets/market_stall_summer.png",
        9 or 10 or 11 => "avares://PelicanLauncher.App/Assets/market_stall_fall.png",
        _ => "avares://PelicanLauncher.App/Assets/market_stall_winter.png"
    };

    private static Bitmap? TryLoadAvaloniaBitmap(string uri)
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri(uri));
            return new Bitmap(stream);
        }
        catch
        {
            return null;
        }
    }

    private static string? ReadEmbeddedPreviewManifest()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("PelicanLauncher.App.manifests.pelican-preview.json");
        if (stream == null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
