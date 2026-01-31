using System.Net.Http.Headers;
using System.Text.Json;

namespace PersistLauncher.Services;

public sealed class HttpTextCache
{
    private readonly HttpClient _http;
    private readonly FileLog _log;
    private readonly string _cacheDir;

    private sealed record Meta(string Url, string? ETag, DateTimeOffset? LastModifiedUtc, DateTimeOffset CachedAtUtc);

    public HttpTextCache(HttpClient http, FileLog log, string cacheDir)
    {
        _http = http;
        _log = log;
        _cacheDir = cacheDir;
        Directory.CreateDirectory(_cacheDir);
    }

    public async Task<string> GetAsync(string url, TimeSpan ttl, CancellationToken ct = default)
    {
        var key = SafeKey(url);
        var bodyPath = Path.Combine(_cacheDir, key + ".txt");
        var metaPath = Path.Combine(_cacheDir, key + ".meta.json");

        Meta? meta = null;
        if (File.Exists(metaPath))
        {
            try { meta = JsonSerializer.Deserialize<Meta>(await File.ReadAllTextAsync(metaPath, ct)); }
            catch { meta = null; }
        }

        if (File.Exists(bodyPath) && meta is not null)
        {
            var age = DateTimeOffset.UtcNow - meta.CachedAtUtc;
            if (age <= ttl)
            {
                _log.Debug($"HttpTextCache HIT (fresh): {url}");
                return await File.ReadAllTextAsync(bodyPath, ct);
            }
        }

        _log.Info($"HttpTextCache FETCH: {url}");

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

            if (resp.StatusCode == System.Net.HttpStatusCode.NotModified && File.Exists(bodyPath))
            {
                _log.Debug($"HttpTextCache NOT MODIFIED: {url}");
                var cached = await File.ReadAllTextAsync(bodyPath, ct);

                var updatedMeta = (meta ?? new Meta(url, null, null, DateTimeOffset.UtcNow)) with { CachedAtUtc = DateTimeOffset.UtcNow };
                await File.WriteAllTextAsync(metaPath, JsonSerializer.Serialize(updatedMeta), ct);

                return cached;
            }

            resp.EnsureSuccessStatusCode();
            var body = await resp.Content.ReadAsStringAsync(ct);

            await File.WriteAllTextAsync(bodyPath, body, ct);

            var newMeta = new Meta(
                Url: url,
                ETag: resp.Headers.ETag?.Tag,
                LastModifiedUtc: resp.Content.Headers.LastModified,
                CachedAtUtc: DateTimeOffset.UtcNow
            );

            await File.WriteAllTextAsync(metaPath, JsonSerializer.Serialize(newMeta), ct);
            return body;
        }
        catch (Exception ex)
        {
            if (File.Exists(bodyPath))
            {
                _log.Warn($"HttpTextCache FALLBACK to cached due to error: {ex.Message}");
                return await File.ReadAllTextAsync(bodyPath, ct);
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
