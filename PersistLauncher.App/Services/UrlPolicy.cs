using System;

namespace PersistLauncher.Services;

public static class UrlPolicy
{
    // Tight allowlist: only HTTPS and these hosts (and subdomains) are permitted.
    private static readonly string[] AllowedHostSuffixes = new[]
    {
        "persist.online",
    };

    public static void EnsureAllowedOrThrow(string url)
        => EnsureAllowedOrThrow(new Uri(url));

    public static void EnsureAllowedOrThrow(Uri uri)
    {
        if (!uri.IsAbsoluteUri)
            throw new InvalidOperationException($"URL must be absolute: {uri}");

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Only HTTPS is allowed: {uri}");

        var host = uri.Host;
        if (!IsHostAllowed(host))
            throw new InvalidOperationException($"Blocked host: {host}");
    }

    public static bool IsHostAllowed(string host)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;

        foreach (var suffix in AllowedHostSuffixes)
        {
            if (host.Equals(suffix, StringComparison.OrdinalIgnoreCase)) return true;
            if (host.EndsWith("." + suffix, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
