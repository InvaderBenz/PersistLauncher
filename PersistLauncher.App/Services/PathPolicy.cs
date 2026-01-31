using System;
using System.Linq;

namespace PersistLauncher.Services;

public static class PathPolicy
{
    public static string SafeJoinUnderRoot(string root, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            throw new InvalidOperationException("Relative path is empty.");

        // Normalize separators
        var p = relativePath.Replace('\\', '/').Trim();

        // Block absolute paths, UNC, drive letters
        if (p.StartsWith("/", StringComparison.Ordinal) ||
            p.StartsWith("//", StringComparison.Ordinal) ||
            p.Contains(":"))
        {
            throw new InvalidOperationException($"Blocked absolute/drive path: {relativePath}");
        }

        // Block traversal
        if (p.Split('/').Any(seg => seg == ".."))
            throw new InvalidOperationException($"Blocked path traversal: {relativePath}");

        var combined = Path.Combine(root, p.Replace('/', Path.DirectorySeparatorChar));
        var fullRoot = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
        var fullCombined = Path.GetFullPath(combined);

        if (!fullCombined.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Blocked path escape: {relativePath}");

        return fullCombined;
    }
}
