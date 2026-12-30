using PelicanLauncher.Core.Localization;
using PelicanLauncher.Core.Services;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PelicanLauncher.App.ViewModels;
using PelicanLauncher.App.Views;

namespace PelicanLauncher.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public static void ApplyLanguage(string? language)
    {
        Strings.Select(language);
        foreach (var (key, value) in Strings.Catalog(Strings.Language))
            Current!.Resources["L." + key] = value;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var store = new ProfileStore();
            var config = store.LoadConfig();
            ApplyLanguage(config.Language);
            var viewModel = new MainWindowViewModel(store, config: config);
            var window = new MainWindow
            {
                DataContext = viewModel
            };
            desktop.MainWindow = window;
            _ = viewModel.InitializeAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
