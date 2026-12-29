using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PelicanLauncher.Core.Services;

public sealed record LauncherRelease(string Tag, string FileName, long Bytes, string Sha256)
{
    public string Page => $"https://github.com/Niu-D-Ocells/PelicanLauncher/releases/tag/{Tag}";
    public string Download => $"https://github.com/Niu-D-Ocells/PelicanLauncher/releases/download/{Tag}/{FileName}";
}

public sealed class LauncherUpdates(HttpClient http)
{
    private const string Latest = "https://api.github.com/repos/Niu-D-Ocells/PelicanLauncher/releases/latest";
    private const long MaxBytes = 256L * 1024 * 1024;

    public async Task<LauncherRelease?> CheckAsync(string current, bool windows, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Latest);
        request.Headers.UserAgent.ParseAdd("PelicanLauncher/" + current);
        using var response = await http.SendAsync(request, token);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var release = document.RootElement;
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean())
            return null;

        var tag = release.GetProperty("tag_name").GetString() ?? "";
        if (!Regex.IsMatch(tag, @"\Av?[0-9]+\.[0-9]+\.[0-9]+\z") ||
            !Version.TryParse(tag.TrimStart('v'), out var next))
            throw new InvalidDataException("Etiqueta de versión desconocida.");
        var installed = Version.Parse(current.Split('-', '+')[0]);
        if (next < installed || (next == installed && !current.Split('+')[0].Contains('-'))) return null;

        var suffix = windows ? "win-x64.zip" : "linux-x64.tar.gz";
        var file = $"PelicanLauncher.{next}.{suffix}";
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != file) continue;
            var size = asset.GetProperty("size").GetInt64();
            if (size is <= 0 or > MaxBytes || !asset.TryGetProperty("digest", out var digest) ||
                digest.GetString() is not { } hash || !Regex.IsMatch(hash, @"\Asha256:[a-fA-F0-9]{64}\z"))
                throw new InvalidDataException("Paquete sin tamaño o SHA-256 válido.");
            return new LauncherRelease(tag, file, size, hash[7..]);
        }
        throw new InvalidDataException("La versión aún no tiene paquete para este sistema.");
    }

    // Only the explicit confirmation action calls this method.
    public async Task<string> StageAsync(LauncherRelease release, string install, IProgress<double>? progress,
        CancellationToken token)
    {
        var stage = Path.Combine(install, ".pelican-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            var archive = Path.Combine(stage, release.FileName);
            using var request = new HttpRequestMessage(HttpMethod.Get, release.Download);
            request.Headers.UserAgent.ParseAdd("PelicanLauncher");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            await using (var input = await response.Content.ReadAsStreamAsync(token))
            await using (var output = File.Open(archive, FileMode.CreateNew, FileAccess.Write))
            {
                var buffer = new byte[81920];
                int count;
                while ((count = await input.ReadAsync(buffer, token)) != 0)
                {
                    if (output.Position + count > release.Bytes) throw new InvalidDataException("Tamaño incorrecto.");
                    await output.WriteAsync(buffer.AsMemory(0, count), token);
                    progress?.Report(output.Position * 100d / release.Bytes);
                }
                if (output.Position != release.Bytes) throw new InvalidDataException("Descarga incompleta.");
            }

            return await Task.Run(() =>
            {
                if (!release.Sha256.Equals(ProprietaryModUpdater.ComputeSha256Hex(archive), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("La verificación SHA-256 ha fallado.");
                var folder = Path.Combine(stage, "PelicanLauncher");
                var windows = release.FileName.EndsWith(".zip", StringComparison.Ordinal);
                if (windows)
                {
                    using var zip = ZipFile.OpenRead(archive);
                    if (zip.Entries.Sum(e => e.Length) > MaxBytes * 2)
                        throw new InvalidDataException("Paquete demasiado grande.");
                    ZipSecurityHelper.ExtractArchiveSafely(zip, stage);
                }
                else
                {
                    using var gzip = new GZipStream(File.OpenRead(archive), CompressionMode.Decompress);
                    using var tar = new TarReader(gzip);
                    long total = 0;
                    while (tar.GetNextEntry() is { } entry)
                    {
                        token.ThrowIfCancellationRequested();
                        if (entry.EntryType == TarEntryType.Directory) continue;
                        var path = Path.GetFullPath(entry.Name, stage);
                        if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) ||
                            !path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                            entry.Length > MaxBytes * 2 - total)
                            throw new InvalidDataException("Contenido de paquete no válido.");
                        total += entry.Length;
                        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                        entry.ExtractToFile(path, false);
                    }
                }
                File.Delete(archive);
                var app = Path.Combine(folder, windows ? "PelicanLauncher.App.exe" : "PelicanLauncher.App");
                var dll = Path.Combine(folder, "PelicanLauncher.App.dll");
                if (!File.Exists(app) || !File.Exists(dll) ||
                    System.Diagnostics.FileVersionInfo.GetVersionInfo(dll).ProductVersion?.Split('+')[0] != release.Tag.TrimStart('v'))
                    throw new InvalidDataException("El paquete no contiene la versión anunciada.");
                if (!OperatingSystem.IsWindows() && !windows)
                    File.SetUnixFileMode(app, File.GetUnixFileMode(app) | UnixFileMode.UserExecute);
                token.ThrowIfCancellationRequested();
                return app;
            }, token);
        }
        catch
        {
            Directory.Delete(stage, true);
            throw;
        }
    }
}
