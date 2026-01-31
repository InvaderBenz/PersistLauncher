using PersistLauncher.Models;

namespace PersistLauncher.Services;

public sealed class PackageInstaller
{
    private readonly HttpClient _http;
    private readonly FileLog _log;
    private readonly HashCache _hashCache;

    public PackageInstaller(HttpClient http, FileLog log, HashCache hashCache)
    {
        _http = http;
        _log = log;
        _hashCache = hashCache;
    }

    public async Task InstallStagedAsync(
        string packageDirectoryName,
        string manifestUrl,
        PackageManifest manifest,
        IProgress<LauncherProgress> progress,
        CancellationToken ct = default)
    {
        var newVersion = manifest.Version.Trim();
        var versionsRoot = Paths.GetVersionsRoot(packageDirectoryName);
        Directory.CreateDirectory(versionsRoot);

        var versionRoot = Paths.GetVersionInstallRoot(packageDirectoryName, newVersion);
        if (Directory.Exists(versionRoot) && Directory.EnumerateFileSystemEntries(versionRoot).Any())
        {
            _log.Info($"Version already installed: {newVersion} -> setting current pointer");
            Paths.SetCurrentVersion(packageDirectoryName, newVersion);
            return;
        }

        long unpackTotal = manifest.Files.Sum(f => f.UnpackedSize);
        long packedTotal = manifest.Files.Sum(f => f.PackedSize);
        long buffer = 512L * 1024 * 1024;
        DiskSpace.EnsureEnoughSpaceOrThrow(versionsRoot, unpackTotal + packedTotal + buffer, _log);

        var stageRoot = versionRoot + ".staging";
        if (Directory.Exists(stageRoot)) Directory.Delete(stageRoot, recursive: true);
        Directory.CreateDirectory(stageRoot);

        var packageBase = new Uri(new Uri(manifestUrl), ".");
        var downloadCache = Paths.GetDownloadCacheRoot(packageDirectoryName);
        Directory.CreateDirectory(downloadCache);

        var downloader = new ResumableDownloader(_http, _log);

        int i = 0;
        foreach (var f in manifest.Files)
        {
            i++;
            var pct = 10 + (80.0 * i / Math.Max(1, manifest.Files.Count));
            progress.Report(new("Preparing file", pct, f.LocalFile));
            ct.ThrowIfCancellationRequested();

            var targetPath = PathPolicy.SafeJoinUnderRoot(stageRoot, f.LocalFile);
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

            if (File.Exists(targetPath))
            {
                var hash = await Hashing.Sha256FileAsync(targetPath, _hashCache, _log, ct);
                if (hash.Equals(f.UnpackedHash, StringComparison.OrdinalIgnoreCase) &&
                    new FileInfo(targetPath).Length == f.UnpackedSize)
                {
                    _log.Debug($"Already staged OK: {f.LocalFile}");
                    continue;
                }
            }

            var packedUrl = new Uri(packageBase, f.Url);
            UrlPolicy.EnsureAllowedOrThrow(packedUrl);
            var packedFileName = Path.GetFileName(f.Url);
            var packedPath = Path.Combine(downloadCache, packedFileName);

            progress.Report(new("Downloading", pct, packedUrl.ToString()));
            await downloader.DownloadToFileResumableAsync(
                packedUrl, packedPath, expectedSize: f.PackedSize,
                requestTimeout: TimeSpan.FromSeconds(40),
                ct: ct);

            var packedHash = await Hashing.Sha256FileAsync(packedPath, _hashCache, _log, ct);
            if (!packedHash.Equals(f.PackedHash, StringComparison.OrdinalIgnoreCase))
            {
                _log.Warn($"Packed hash mismatch; deleting and retrying: {packedFileName}");
                SafeDelete(packedPath);
                throw new InvalidDataException($"Packed hash mismatch for {f.Url}");
            }

            progress.Report(new("Decompressing", pct, f.LocalFile));
            await LzmaDecompressor.DecompressAsync(packedPath, targetPath, ct);

            // Size enforcement after unpack
            var outLen = new FileInfo(targetPath).Length;
            if (outLen != f.UnpackedSize)
            {
                _log.Warn($"Unpacked size mismatch; deleting staged file: {f.LocalFile}");
                SafeDelete(targetPath);
                throw new InvalidDataException($"Unpacked size mismatch for {f.LocalFile}: got {outLen}, expected {f.UnpackedSize}");
            }

            var unpackHash = await Hashing.Sha256FileAsync(targetPath, _hashCache, _log, ct);
            if (!unpackHash.Equals(f.UnpackedHash, StringComparison.OrdinalIgnoreCase))
            {
                _log.Warn($"Unpacked hash mismatch; deleting staged file: {f.LocalFile}");
                SafeDelete(targetPath);
                throw new InvalidDataException($"Unpacked hash mismatch for {f.LocalFile}");
            }

            progress.Report(new("Staged", pct, f.LocalFile));
        }

        progress.Report(new("Applying update", 95, newVersion));
        if (Directory.Exists(versionRoot)) Directory.Delete(versionRoot, recursive: true);
        Directory.Move(stageRoot, versionRoot);

        Paths.SetCurrentVersion(packageDirectoryName, newVersion);
        _log.Info($"Update applied. Current version = {newVersion}");

        CleanupOldVersions(versionsRoot, keep: 2);
    }

    private void CleanupOldVersions(string versionsRoot, int keep)
    {
        try
        {
            var dirs = Directory.GetDirectories(versionsRoot)
                .Select(d => new DirectoryInfo(d))
                .Where(d => !d.Name.EndsWith(".staging", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(d => d.LastWriteTimeUtc)
                .ToList();

            foreach (var d in dirs.Skip(keep))
            {
                _log.Info($"Cleaning old version: {d.FullName}");
                try { d.Delete(recursive: true); } catch { }
            }
        }
        catch { }
    }

    private static void SafeDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
