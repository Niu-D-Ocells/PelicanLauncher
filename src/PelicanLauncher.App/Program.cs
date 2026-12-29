using Avalonia;

namespace PelicanLauncher.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args is ["--apply-update", var parent] && int.TryParse(parent, out var pid))
        {
            PelicanLauncher.Core.Services.LauncherInstall.Apply(pid);
            return;
        }
        BuildAvaloniaApp()
            .StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
