using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using WhereWindsMeetMidiPlayer.Infrastructure;
using WhereWindsMeetMidiPlayer.Models;

namespace WhereWindsMeetMidiPlayer.Services;

public sealed class AppUpdateService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(15) };
    /// <summary>
    /// Manifest attached to every GitHub release by publish-github-release.ps1. "latest" always
    /// resolves to the newest published release, so no token and no per-release URL is needed.
    /// </summary>
    public const string GitHubManifestUrl =
        "https://github.com/delkimo-svg/Where-Winds-Meet-Debra-Midi-Player/releases/latest/download/debra-update-manifest.json";

    private static readonly TimeSpan ManifestTimeout = TimeSpan.FromSeconds(15);
    private const string StagingFolderName = ".debra-update";
    private const string BackupSuffix = ".old-update";

    public string InstallDirectory =>
        AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    public async Task<ReleaseManifest?> ResolveManifestAsync(
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        var localTestPath = Path.Combine(InstallDirectory, "debra-update-manifest.local.json");
        if (File.Exists(localTestPath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(localTestPath, cancellationToken).ConfigureAwait(false);
                return JsonSerializer.Deserialize<ReleaseManifest>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (Exception ex)
            {
                AppPaths.WriteDiagnosticLog("update-manifest-local-test", ex);
            }
        }

        if (!string.IsNullOrWhiteSpace(settings.ReleaseManifestUrl))
            return await FetchManifestAsync(settings.ReleaseManifestUrl, cancellationToken).ConfigureAwait(false);

        // GitHub only: the release is public, so the app needs no bot token to find an update.
        var fromGitHub = await FetchManifestAsync(GitHubManifestUrl, cancellationToken).ConfigureAwait(false);
        if (fromGitHub is not null)
            return fromGitHub;

        var localPath = Path.Combine(InstallDirectory, "debra-update-manifest.json");
        if (File.Exists(localPath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(localPath, cancellationToken).ConfigureAwait(false);
                return JsonSerializer.Deserialize<ReleaseManifest>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (Exception ex)
            {
                AppPaths.WriteDiagnosticLog("update-manifest-local", ex);
            }
        }

        var urlFile = Path.Combine(InstallDirectory, "debra-update-manifest.url");
        if (File.Exists(urlFile))
        {
            try
            {
                var url = (await File.ReadAllTextAsync(urlFile, cancellationToken).ConfigureAwait(false)).Trim();
                return await FetchManifestAsync(url, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AppPaths.WriteDiagnosticLog("update-manifest-url-file", ex);
            }
        }

        return null;
    }

    public async Task<ReleaseManifest?> FetchManifestAsync(string? manifestUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(manifestUrl))
            return null;

        try
        {
            // The shared client allows 15 minutes for archives; a manifest must answer fast so an
            // unreachable host does not hold up the fallbacks.
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ManifestTimeout);
            var json = await Http.GetStringAsync(manifestUrl, timeout.Token).ConfigureAwait(false);
            return JsonSerializer.Deserialize<ReleaseManifest>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch (Exception ex)
        {
            AppPaths.WriteDiagnosticLog("update-manifest", ex);
            return null;
        }
    }

    public bool IsUpdateAvailable(ReleaseManifest? manifest, string? dismissedVersion) =>
        manifest is not null
        && AppReleaseInfo.IsNewerThanCurrent(manifest.Version)
        && !string.Equals(dismissedVersion, manifest.Version, StringComparison.OrdinalIgnoreCase);

    public string ResolveDownloadFileName(ReleaseManifest manifest)
    {
        if (!string.IsNullOrWhiteSpace(manifest.FileName))
            return manifest.FileName.Trim();

        return $"DebraMidiPlayer-{manifest.Version}-portable.rar";
    }

    /// <summary>Hosts a release archive may be served from — blocks a tampered manifest
    /// from redirecting the updater to an arbitrary server.</summary>
    private static readonly string[] AllowedDownloadHostSuffixes =
    [
        "github.com",
        "githubusercontent.com"
    ];

    private static bool IsAllowedDownloadUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && AllowedDownloadHostSuffixes.Any(suffix =>
            uri.Host.Equals(suffix, StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith("." + suffix, StringComparison.OrdinalIgnoreCase));

    public async Task<string> DownloadPortableArchiveAsync(
        ReleaseManifest manifest,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(manifest.DownloadUrl))
            throw new InvalidOperationException("No download URL in the release manifest.");

        if (!IsAllowedDownloadUrl(manifest.DownloadUrl))
            throw new InvalidOperationException(
                $"Update download blocked: untrusted host in manifest URL ({manifest.DownloadUrl}).");

        var fileName = ResolveDownloadFileName(manifest);
        var targetPath = Path.Combine(InstallDirectory, fileName);

        using var response = await Http.GetAsync(
            manifest.DownloadUrl,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? -1;
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var file = File.Create(targetPath);

        var buffer = new byte[1024 * 128];
        long readTotal = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            readTotal += read;
            if (total > 0)
                progress?.Report(Math.Clamp(readTotal / (double)total, 0, 1));
        }

        progress?.Report(1);
        await file.FlushAsync(cancellationToken).ConfigureAwait(false);
        file.Close();

        if (!string.IsNullOrWhiteSpace(manifest.Sha256))
        {
            var actual = await ComputeSha256Async(targetPath, cancellationToken).ConfigureAwait(false);
            if (!actual.Equals(manifest.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(targetPath); } catch { /* best effort */ }
                throw new InvalidOperationException(
                    "Update download failed integrity check (SHA-256 mismatch) — the file was discarded. Try again or download from GitHub directly.");
            }
        }

        return targetPath;
    }

    /// <summary>Only flat portable ZIPs can be installed in place; a .rar is left for the user.</summary>
    public bool CanAutoInstall(string archivePath) =>
        archivePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

    public Task InstallArchiveAsync(string archivePath) => Task.Run(() => InstallArchive(archivePath));

    /// <summary>
    /// Swaps the install for the archive's content while the app is running. Windows refuses to
    /// overwrite a running exe but lets it be renamed, so every changed file is renamed aside
    /// (<see cref="BackupSuffix"/>) and the new one moved in. Any failure puts everything back,
    /// leaving the old version intact. Leftovers are removed by <see cref="CleanUpAfterUpdate"/>.
    /// </summary>
    private void InstallArchive(string archivePath)
    {
        var install = InstallDirectory;
        var staging = Path.Combine(install, StagingFolderName);
        if (Directory.Exists(staging))
            Directory.Delete(staging, recursive: true);

        ZipFile.ExtractToDirectory(archivePath, staging);
        if (!File.Exists(Path.Combine(staging, AppReleaseInfo.ExecutableFileName)))
        {
            TryDeleteDirectory(staging);
            throw new InvalidOperationException(
                $"The update archive does not contain {AppReleaseInfo.ExecutableFileName} at its root.");
        }

        var swapped = new List<(string Target, string? Backup)>();
        try
        {
            foreach (var source in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(install, Path.GetRelativePath(staging, source));
                string? backup = null;
                if (File.Exists(target))
                {
                    // Unchanged files (most assets) are left alone: some are held open by the UI.
                    if (FilesAreIdentical(source, target))
                        continue;

                    backup = target + BackupSuffix;
                    File.Delete(backup);
                    File.Move(target, backup);
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                }

                swapped.Add((target, backup));
                File.Move(source, target);
            }
        }
        catch
        {
            for (var i = swapped.Count - 1; i >= 0; i--)
            {
                var (target, backup) = swapped[i];
                try
                {
                    File.Delete(target);
                    if (backup is not null)
                        File.Move(backup, target);
                }
                catch (Exception ex)
                {
                    AppPaths.WriteDiagnosticLog("update-install-rollback", ex);
                }
            }

            TryDeleteDirectory(staging);
            throw;
        }

        TryDeleteDirectory(staging);
        try { File.Delete(archivePath); } catch { /* best effort */ }
    }

    public void StartInstalledVersion()
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = Path.Combine(InstallDirectory, AppReleaseInfo.ExecutableFileName),
            WorkingDirectory = InstallDirectory,
            UseShellExecute = true
        });
    }

    /// <summary>
    /// Removes what an in-place update left behind (renamed old files, staging folder). Runs in
    /// the background at startup and retries, because the previous version may still be exiting.
    /// </summary>
    public static void CleanUpAfterUpdate()
    {
        var install = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        _ = Task.Run(async () =>
        {
            for (var attempt = 0; attempt < 5; attempt++)
            {
                var pending = false;
                try
                {
                    var leftovers = Directory.EnumerateFiles(install, "*" + BackupSuffix).ToList();
                    var assets = Path.Combine(install, "Assets");
                    if (Directory.Exists(assets))
                        leftovers.AddRange(Directory.EnumerateFiles(assets, "*" + BackupSuffix, SearchOption.AllDirectories));

                    foreach (var file in leftovers)
                    {
                        try { File.Delete(file); }
                        catch { pending = true; }
                    }

                    var staging = Path.Combine(install, StagingFolderName);
                    if (Directory.Exists(staging) && !TryDeleteDirectory(staging))
                        pending = true;
                }
                catch (Exception ex)
                {
                    AppPaths.WriteDiagnosticLog("update-cleanup", ex);
                    return;
                }

                if (!pending)
                    return;

                await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            }
        });
    }

    private static bool TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool FilesAreIdentical(string a, string b)
    {
        try
        {
            if (new FileInfo(a).Length != new FileInfo(b).Length)
                return false;

            using var sha = System.Security.Cryptography.SHA256.Create();
            using var streamA = OpenShared(a);
            var hashA = sha.ComputeHash(streamA);
            using var streamB = OpenShared(b);
            return hashA.AsSpan().SequenceEqual(sha.ComputeHash(streamB));
        }
        catch
        {
            return false;
        }
    }

    private static FileStream OpenShared(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = await sha.ComputeHashAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash);
    }
}
