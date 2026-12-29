using System.Diagnostics;

namespace PelicanLauncher.Core.Services;

// The staged executable runs from a separate directory, so Windows can release
// the previous executable and all its loaded framework DLLs before replacement.
public static class LauncherInstall
{
    private const string Prefix = ".pelican-update-";
    private static string Root => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static string Executable => OperatingSystem.IsWindows() ? "PelicanLauncher.App.exe" : "PelicanLauncher.App";

    public static void StartHelper(string stagedApp)
    {
        if (Path.GetFileName(Environment.ProcessPath) != Executable)
            throw new InvalidOperationException("Usa el paquete de escritorio para actualizar.");
        Start(stagedApp, "--apply-update", Environment.ProcessId.ToString()).Dispose();
    }

    private static Process Start(string path, params string[] args)
    {
        var info = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException("No se pudo iniciar el launcher.");
    }

    private static void WaitForExit(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            if (!process.WaitForExit(30000)) throw new IOException("El launcher anterior sigue abierto.");
        }
        catch (ArgumentException) { } // Already exited.
    }

    public static void Apply(int parentPid)
    {
        var stage = Directory.GetParent(Root)!;
        if (!stage.Name.StartsWith(Prefix, StringComparison.Ordinal) ||
            !Guid.TryParseExact(stage.Name[Prefix.Length..], "N", out var id) ||
            Path.GetFileName(Root) != "PelicanLauncher") return;
        var target = stage.Parent!.FullName;
        var app = Path.Combine(target, Executable);
        if (!File.Exists(app)) return;
        var backup = Path.Combine(stage.FullName, "previous");
        try
        {
            WaitForExit(parentPid);
            ReplaceFiles(Root, target, backup, () =>
            {
                using var launched = Start(app, "--updated", id.ToString("N"), Environment.ProcessId.ToString());
                for (int i = 0; i < 300; i++)
                {
                    if (File.Exists(Path.Combine(stage.FullName, "ready"))) return;
                    if (launched.WaitForExit(100)) throw new IOException("La nueva versión no ha arrancado.");
                }
                launched.Kill();
                launched.WaitForExit();
                throw new IOException("La nueva versión no responde.");
            });
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(Path.Combine(stage.FullName, "error.log"), ex.ToString()); }
            catch (Exception logError) when (logError is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine(logError);
            }
            Start(app, "--update-failed").Dispose();
        }
    }

    public static async Task ConfirmStartupAsync(string id, int helperPid)
    {
        if (!Guid.TryParseExact(id, "N", out var guid)) return;
        var stage = Path.Combine(Root, Prefix + guid.ToString("N"));
        if (!Directory.Exists(Path.Combine(stage, "previous"))) return;
        File.WriteAllText(Path.Combine(stage, "ready"), "");
        try
        {
            await Task.Run(() => WaitForExit(helperPid));
            Directory.Delete(stage, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(ex);
        }
    }

    public static void ReplaceFiles(string source, string target, string backup, Action verify)
    {
        var changes = new Stack<(string Path, string? Original)>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(source, file);
                var dest = Path.Combine(target, relative);
                var folder = Path.GetDirectoryName(dest)!;
                for (var parent = new DirectoryInfo(folder); parent != null && parent.FullName != target; parent = parent.Parent)
                    if (parent.LinkTarget != null) throw new IOException("La instalación contiene enlaces externos.");
                Directory.CreateDirectory(folder);
                string? previous = null;
                if (File.Exists(dest))
                {
                    previous = Path.Combine(backup, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(previous)!);
                    File.Move(dest, previous);
                }
                changes.Push((dest, previous));
                File.Copy(file, dest);
            }
            verify();
        }
        catch
        {
            foreach (var change in changes)
            {
                File.Delete(change.Path);
                if (change.Original != null) File.Move(change.Original, change.Path);
            }
            throw;
        }
    }
}
