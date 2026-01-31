using System.Net.Http.Headers;
using System.Text.Json;

namespace PersistLauncher.Services;

public sealed class ManifestCache
{
    private readonly HttpClient _http;
    private readonly FileLog _log;
    private readonly string _cacheDir;

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private sealed record CacheMeta(string Url, string? ETag, DateTimeOffset? LastModifiedUtc, DateTimeOffset CachedAtUtc);

    public ManifestCache(HttpClient http, FileLog log, string cacheDir)
    {
        _http = http;
        _log = log;
        _cacheDir = cacheDir;
        Directory.CreateDirectory(_cacheDir);
    }

    public async Task<T> GetJsonAsync<T>(string url, TimeSpan ttl, CancellationToken ct = default)
    {
        var key = SafeKey(url);
        var jsonPath = Path.Combine(_cacheDir, key + ".json");
        var metaPath = Path.Combine(_cacheDir, key + ".meta.json");

        CacheMeta? meta = null;
        if (File.Exists(metaPath))
        {
            try { meta = JsonSerializer.Deserialize<CacheMeta>(await File.ReadAllTextAsync(metaPath, ct), JsonOpts); }
            catch { meta = null; }
        }

        if (File.Exists(jsonPath) && meta is not null)
        {
            var age = DateTimeOffset.UtcNow - meta.CachedAtUtc;
            if (age <= ttl)
            {
                _log.Debug($"ManifestCache HIT (fresh): {url}");
                var cached = await File.ReadAllTextAsync(jsonPath, ct);
                return JsonSerializer.Deserialize<T>(cached, JsonOpts)!;
            }
        }

        _log.Info($"ManifestCache FETCH: {url}");

        using var req = new HttpRequestMessage(HttpMethod.Get, url)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrHigher
        };

        if (meta?.ETag is not null)
            req.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(meta.ETag));
        if (meta?.LastModifiedUtc is not null)
            req.Headers.IfModifiedSince = meta.LastModifiedUtc;

        try
        {
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

            if (resp.StatusCode == System.Net.HttpStatusCode.NotModified && File.Exists(jsonPath))
            {
                _log.Debug($"ManifestCache NOT MODIFIED: {url}");
                var cached = await File.ReadAllTextAsync(jsonPath, ct);

                var updatedMeta = (meta ?? new CacheMeta(url, null, null, DateTimeOffset.UtcNow)) with { CachedAtUtc = DateTimeOffset.UtcNow };
                await File.WriteAllTextAsync(metaPath, JsonSerializer.Serialize(updatedMeta), ct);

                return JsonSerializer.Deserialize<T>(cached, JsonOpts)!;
            }

            resp.EnsureSuccessStatusCode();
            var body = await resp.Content.ReadAsStringAsync(ct);

            await File.WriteAllTextAsync(jsonPath, body, ct);

            var newMeta = new CacheMeta(
                Url: url,
                ETag: resp.Headers.ETag?.Tag,
                LastModifiedUtc: resp.Content.Headers.LastModified,
                CachedAtUtc: DateTimeOffset.UtcNow
            );
            await File.WriteAllTextAsync(metaPath, JsonSerializer.Serialize(newMeta), ct);

            return JsonSerializer.Deserialize<T>(body, JsonOpts)!;
        }
        catch (Exception ex)
        {
            if (File.Exists(jsonPath))
            {
                _log.Warn($"ManifestCache FALLBACK to cached due to error: {ex.Message}");
                var cached = await File.ReadAllTextAsync(jsonPath, ct);
                return JsonSerializer.Deserialize<T>(cached, JsonOpts)!;
            }
            throw;
        }
    }

    private static string SafeKey(string url)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(url));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
