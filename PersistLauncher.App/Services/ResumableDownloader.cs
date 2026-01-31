using PersistLauncher.Services;
using Polly.Retry;
using System.Net;

namespace PersistLauncher.Services;

public sealed class ResumableDownloader
{
    private readonly HttpClient _http;
    private readonly AsyncRetryPolicy _retry;
    private readonly FileLog _log;

    public ResumableDownloader(HttpClient http, FileLog log)
    {
        _http = http;
        _log = log;
        _retry = ResilientHttpClient.CreateRetryPolicy(log);
    }

    public async Task DownloadToFileResumableAsync(
        Uri url,
        string finalPath,
        long? expectedSize,
        TimeSpan requestTimeout,
        CancellationToken ct)
    {
        UrlPolicy.EnsureAllowedOrThrow(url);
        Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);

        var tmp = finalPath + ".tmp";

        await _retry.ExecuteAsync(async () =>
        {
            long existing = File.Exists(tmp) ? new FileInfo(tmp).Length : 0;

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(requestTimeout);

            using var req = new HttpRequestMessage(HttpMethod.Get, url)
            {
                Version = HttpVersion.Version20,
                VersionPolicy = HttpVersionPolicy.RequestVersionOrHigher
            };

            if (existing > 0)
            {
                req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(existing, null);
                _log.Info($"Resuming download at byte {existing}: {url}");
            }
            else
            {
                _log.Info($"Starting download: {url}");
            }

            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);

            if (existing > 0 && resp.StatusCode == HttpStatusCode.OK)
            {
                _log.Warn("Server ignored Range; restarting download from 0.");
                TryDelete(tmp);
                existing = 0;
            }

            resp.EnsureSuccessStatusCode();

            await using var net = await resp.Content.ReadAsStreamAsync(cts.Token);
            await using var file = new FileStream(tmp, FileMode.Append, FileAccess.Write, FileShare.Read,
                bufferSize: 1 << 16, FileOptions.Asynchronous);

            await net.CopyToAsync(file, 1 << 16, cts.Token);

            if (expectedSize.HasValue)
            {
                var len = new FileInfo(tmp).Length;
                if (len != expectedSize.Value)
                    throw new InvalidDataException($"Size mismatch after download: got {len}, expected {expectedSize}");
            }

            File.Move(tmp, finalPath, overwrite: true);
        });
    }

    private static void TryDelete(string p)
    {
        try { if (File.Exists(p)) File.Delete(p); } catch { }
    }
}
