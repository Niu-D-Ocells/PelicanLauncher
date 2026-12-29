using System.Diagnostics;
using System.Reflection;
using Avalonia.Interactivity;
using PelicanLauncher.Core.Services;

namespace PelicanLauncher.App.Views;

public partial class MainWindow
{
    private static readonly HttpClient Client = new();
    private readonly LauncherUpdates _updates = new(Client);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly string _version = typeof(MainWindow).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
    private LauncherRelease? _offer;
    private bool _installing;

    private async void OnLauncherOpened(object? sender, EventArgs e)
    {
        LauncherVersion.Content = $"Launcher {_version}  ↻";
        var args = Environment.GetCommandLineArgs().Skip(1).ToArray();
        if (args is ["--updated", var id, var process] && int.TryParse(process, out var pid))
        {
            await LauncherInstall.ConfirmStartupAsync(id, pid);
            LauncherVersion.Content = $"Actualizado · {_version}";
            return;
        }
        if (args is ["--update-failed"])
        {
            LauncherVersion.Content = "Falló la actualización · Reintentar";
            return;
        }
        await CheckLauncherAsync(false);
    }

    private async void CheckLauncherClick(object? sender, RoutedEventArgs e) => await CheckLauncherAsync(true);

    private async Task CheckLauncherAsync(bool manual)
    {
        LauncherVersion.IsEnabled = false;
        if (manual) LauncherVersion.Content = "Buscando versión…";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            _offer = await _updates.CheckAsync(_version, OperatingSystem.IsWindows(), timeout.Token);
            if (_offer == null)
            {
                if (manual) LauncherVersion.Content = $"Sin novedades · {_version}";
                return;
            }
            LauncherVersion.Content = $"Nueva versión · {_offer.Tag}";
            OfferText.Text = $"PelicanLauncher {_version}  →  {_offer.Tag}  ·  {_offer.Bytes / 1048576d:F1} MB";
            UpdateHint.Text = "El launcher se reiniciará. Tus perfiles y mods se conservarán.";
            if (ViewModel?.IsBusy == true) return;
            MainLayout.IsEnabled = false;
            UpdateOverlay.IsVisible = true;
            LaterButton.Focus();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            LauncherVersion.Content = $"Launcher {_version} · Reintentar";
        }
        finally { LauncherVersion.IsEnabled = true; }
    }

    private void LaterClick(object? sender, RoutedEventArgs e)
    {
        if (_installing) return;
        UpdateOverlay.IsVisible = false;
        MainLayout.IsEnabled = true;
        LauncherVersion.Focus();
    }

    private void ReleaseNotesClick(object? sender, RoutedEventArgs e)
    {
        if (_offer == null) return;
        try { Process.Start(new ProcessStartInfo(_offer.Page) { UseShellExecute = true }); }
        catch { UpdateHint.Text = _offer.Page; }
    }

    private async void InstallLauncherClick(object? sender, RoutedEventArgs e)
    {
        if (_offer == null || _installing || ViewModel?.IsBusy == true) return;
        _installing = true;
        UpdateActions.IsEnabled = false;
        DownloadProgress.Value = 0;
        DownloadProgress.IsVisible = true;
        UpdateHint.Text = "Descargando y verificando el launcher…";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            var app = await _updates.StageAsync(_offer, AppContext.BaseDirectory,
                new Progress<double>(p => DownloadProgress.Value = p), timeout.Token);
            LauncherInstall.StartHelper(app);
            _installing = false;
            Close();
        }
        catch (Exception ex)
        {
            UpdateHint.Text = ex is UnauthorizedAccessException
                ? "No hay permiso de escritura. Mueve el launcher a una carpeta propia."
                : $"No se pudo actualizar. {ex.Message}";
            DownloadProgress.IsVisible = false;
            UpdateActions.IsEnabled = true;
            _installing = false;
        }
    }
}
