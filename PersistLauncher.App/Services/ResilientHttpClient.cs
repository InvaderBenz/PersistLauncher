using Polly;
using Polly.Retry;
using System.Net;
using System.Net.Http;

namespace PersistLauncher.Services;

public static class ResilientHttpClient
{
    public static HttpClient Create(FileLog log)
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            EnableMultipleHttp2Connections = true,
            MaxConnectionsPerServer = 64,

            // Prefer IPv4, fallback to IPv6
            ConnectCallback = IPv4PreferredConnect.ConnectAsync
        };

        var client = new HttpClient(handler)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        return client;
    }

    public static AsyncRetryPolicy CreateRetryPolicy(FileLog log)
        => Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .Or<IOException>()
            .WaitAndRetryAsync(
                retryCount: 6,
                sleepDurationProvider: attempt =>
                {
                    var baseDelay = TimeSpan.FromMilliseconds(200 * Math.Pow(2, attempt));
                    var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250));
                    return baseDelay + jitter;
                },
                onRetry: (ex, delay, attempt, _) =>
                {
                    log.Warn($"Retry {attempt}/6 in {delay.TotalMilliseconds:0}ms due to {ex.GetType().Name}: {ex.Message}");
                });
}
