using PersistLauncher.Models;
using System.Diagnostics;

namespace PersistLauncher.Services;

public sealed class LauncherOrchestrator
{
    private readonly FileLog _log;
    private readonly HttpClient _http;

    private string? _gameExePath;

    public LauncherOrchestrator(FileLog log)
    {
        _log = log;
        _http = ResilientHttpClient.Create(_log);
    }

    public async Task RunAsync(IProgress<LauncherProgress> progress)
    {
        try
        {
            AppServices.Playability.Set(PlayabilityStatus.Updating, "Checking for updates…");
            progress.Report(new("Fetching cipmetadata.json", 2, "Contacting CDN…"));

            var metaCacheRoot = Path.Combine(Paths.GetAppRoot(), "cache", "manifests");
            Directory.CreateDirectory(metaCacheRoot);
            var metaClient = new PersistMetadataClient(_http, _log, metaCacheRoot);

            var cip = await metaClient.GetCipMetadataAsync("https://www.persist.online/launcher/cipmetadata.json");

            var persistPkg = cip.Packages.First(p => p.Name.Equals("Persist", StringComparison.OrdinalIgnoreCase));
            var persistBuild = persistPkg.Builds.First(b => b.Os == "windows" && b.Architecture == "x86_64");

            progress.Report(new("Fetching package manifest", 6, persistBuild.Url));
            var manifestCacheRoot = Paths.GetManifestCacheRoot(persistPkg.DirectoryName);
            var pkgMetaClient = new PersistMetadataClient(_http, _log, manifestCacheRoot);
            var manifest = await pkgMetaClient.GetPackageManifestAsync(persistBuild.Url);

            var hashCache = new HashCache(Paths.GetHashCachePath(persistPkg.DirectoryName), _log);
            var installer = new PackageInstaller(_http, _log, hashCache);

            progress.Report(new("Updating game (staged)", 10, manifest.Version));
            await installer.InstallStagedAsync(persistPkg.DirectoryName, persistBuild.Url, manifest, progress);

            var currentRoot = Paths.GetCurrentInstallRoot(persistPkg.DirectoryName);

            var exeRel = manifest.Executable;
            if (string.IsNullOrWhiteSpace(exeRel))
                exeRel = "Persist.exe"; // fallback

            _gameExePath = PathPolicy.SafeJoinUnderRoot(currentRoot, exeRel);

            AppServices.Playability.Set(PlayabilityStatus.CanPlay, "Ready to play");
            progress.Report(new("Ready", 100, ""));
        }
        catch (Exception ex)
        {
            _log.Error("RunAsync failed (handled)", ex);
            AppServices.Playability.Set(PlayabilityStatus.Unavailable, "Update failed");
            progress.Report(new("Error (see launcher.log)", 100, ex.Message));
        }
    }

    public void TryLaunchGame()
    {
        try
        {
            if (_gameExePath is null || !File.Exists(_gameExePath))
            {
                _log.Warn("TryLaunchGame: executable missing");
                AppServices.Playability.Set(PlayabilityStatus.Unavailable, "Game not available");
                return;
            }

            _log.Info($"Launching game: {_gameExePath}");
            Process.Start(new ProcessStartInfo
            {
                FileName = _gameExePath,
                WorkingDirectory = Path.GetDirectoryName(_gameExePath)!,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _log.Error("TryLaunchGame failed (handled)", ex);
        }
    }
}

public sealed record LauncherProgress(string Stage, double Percent, string? Detail);
