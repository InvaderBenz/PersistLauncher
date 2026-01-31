using System.Security.Cryptography;

namespace PersistLauncher.Services;

public static class Hashing
{
    public static async Task<string> Sha256FileAsync(string path, HashCache cache, FileLog log, CancellationToken ct)
    {
        if (cache.TryGetValid(path, out var cached))
        {
            log.Debug($"HashCache HIT: {path}");
            return cached;
        }

        await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 1 << 20, FileOptions.Asynchronous | FileOptions.SequentialScan);

        using var sha = SHA256.Create();
        var hash = await sha.ComputeHashAsync(fs, ct);
        var hex = Convert.ToHexString(hash).ToLowerInvariant();

        cache.Put(path, hex);
        log.Debug($"HashCache MISS computed: {path}");
        return hex;
    }
}
