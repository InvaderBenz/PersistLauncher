using PersistLauncher.Models;

namespace PersistLauncher.Services;

public sealed class PersistMetadataClient
{
    private readonly ManifestCache _cache;

    public PersistMetadataClient(HttpClient http, FileLog log, string manifestCacheDir)
    {
        _cache = new ManifestCache(http, log, manifestCacheDir);
    }

    public Task<CipRoot> GetCipMetadataAsync(string url, CancellationToken ct = default)
    {
        UrlPolicy.EnsureAllowedOrThrow(url);
        return _cache.GetJsonAsync<CipRoot>(url, ttl: TimeSpan.FromMinutes(5), ct);
    }

    public Task<PackageManifest> GetPackageManifestAsync(string manifestUrl, CancellationToken ct = default)
    {
        UrlPolicy.EnsureAllowedOrThrow(manifestUrl);
        return _cache.GetJsonAsync<PackageManifest>(manifestUrl, ttl: TimeSpan.FromMinutes(10), ct);
    }
}
