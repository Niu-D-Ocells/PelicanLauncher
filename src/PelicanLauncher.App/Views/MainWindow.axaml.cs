using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PelicanLauncher.App.ViewModels;

namespace PelicanLauncher.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => FitLandscape();
        Drawers.SizeChanged += (_, _) => FitLandscape();
        Opened += OnLauncherOpened;
        Closing += (_, args) => args.Cancel = _installing;
        Closed += (_, _) => _lifetime.Cancel();
        ZipDropZone.AddHandler(DragDrop.DragOverEvent, OnZipDragOver);
        ZipDropZone.AddHandler(DragDrop.DropEvent, OnZipDrop);
    }

    private void FitLandscape()
    {
        Landscape.Height = Math.Clamp(Bounds.Height - Drawers.Bounds.Height - 568, 132, 225);
        Landscape.IsVisible = Bounds.Height - Drawers.Bounds.Height > 460;
    }

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    private async void OnSelectGameFolderClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel == null)
        {
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Selecciona la carpeta de instalación de Stardew Valley",
            AllowMultiple = false
        });

        var selected = folders.FirstOrDefault()?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(selected))
        {
            ViewModel.SetGameDirectory(selected);
        }
    }

    private async void OnImportZipClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel == null)
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Selecciona uno o varios archivos ZIP de mods",
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType("Archivos ZIP") { Patterns = ["*.zip"] }
            ]
        });

        var paths = files
            .Select(f => f.TryGetLocalPath())
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Cast<string>()
            .ToList();

        if (paths.Count > 0)
        {
            ViewModel.ImportZipFiles(paths);
        }
    }

    private void OnZipDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.Data.Contains(DataFormats.Files)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private void OnZipDrop(object? sender, DragEventArgs e)
    {
        if (ViewModel == null || !e.Data.Contains(DataFormats.Files))
        {
            return;
        }

        var files = e.Data.GetFiles();
        if (files == null)
        {
            return;
        }

        var zipPaths = files
            .Select(f => f.TryGetLocalPath())
            .Where(p => !string.IsNullOrWhiteSpace(p) && p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .Cast<string>()
            .ToList();

        if (zipPaths.Count > 0)
        {
            ViewModel.ImportZipFiles(zipPaths);
        }
    }

    private async void OnCopyFingerprintClick(object? sender, RoutedEventArgs e)
    {
        var fp = ViewModel?.GetFullFingerprintForCopy();
        if (string.IsNullOrWhiteSpace(fp) || Clipboard == null)
        {
            return;
        }

        var shortFp = fp.Length >= 12 ? fp[..12] : fp;
        await Clipboard.SetTextAsync(shortFp);
        if (ViewModel != null)
        {
            ViewModel.StatusMessage = $"Huella corta copiada: {shortFp}";
        }
    }

    private async void OnExportKeyClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel == null)
        {
            return;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar copia de seguridad de device_key.json",
            SuggestedFileName = "device_key.json",
            FileTypeChoices =
            [
                new FilePickerFileType("JSON") { Patterns = ["*.json"] }
            ]
        });

        var path = file?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path))
        {
            ViewModel.ExportDeviceKey(path);
        }
    }

    private async void OnImportKeyClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel == null)
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Selecciona tu archivo device_key.json",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("JSON") { Patterns = ["*.json"] }
            ]
        });

        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path))
        {
            ViewModel.ImportDeviceKey(path);
        }
    }
}
