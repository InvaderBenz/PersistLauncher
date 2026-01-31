namespace PersistLauncher.Services;

public static class Paths
{
    /// <summary>
    /// Root directory for launcher + packages in "portable layout".
    /// This is the directory where PersistLauncher.exe resides.
    /// </summary>
    public static string GetAppRoot()
        => Path.GetFullPath(AppContext.BaseDirectory);

    public static string GetLogPath()
        => Path.Combine(GetAppRoot(), "launcher.log");

    public static string GetPackagesRoot()
        => Path.Combine(GetAppRoot(), "packages");

    public static string GetPackageRoot(string directoryName)
        => Path.Combine(GetPackagesRoot(), directoryName);

    public static string GetVersionsRoot(string directoryName)
        => Path.Combine(GetPackageRoot(directoryName), "versions");

    public static string GetCurrentPointerPath(string directoryName)
        => Path.Combine(GetPackageRoot(directoryName), "current.txt");

    public static string GetCacheRoot(string directoryName)
        => Path.Combine(GetPackageRoot(directoryName), "cache");

    public static string GetManifestCacheRoot(string directoryName)
        => Path.Combine(GetCacheRoot(directoryName), "manifests");

    public static string GetDownloadCacheRoot(string directoryName)
        => Path.Combine(GetCacheRoot(directoryName), "downloads");

    public static string GetHashCachePath(string directoryName)
        => Path.Combine(GetCacheRoot(directoryName), "hashcache.json");

    public static string GetVersionInstallRoot(string directoryName, string version)
        => Path.Combine(GetVersionsRoot(directoryName), version);

    public static string GetCurrentInstallRoot(string directoryName)
    {
        var pointer = GetCurrentPointerPath(directoryName);
        if (!File.Exists(pointer)) return GetVersionsRoot(directoryName);
        var v = File.ReadAllText(pointer).Trim();
        return GetVersionInstallRoot(directoryName, v);
    }

    public static void SetCurrentVersion(string directoryName, string version)
    {
        var pointer = GetCurrentPointerPath(directoryName);
        Directory.CreateDirectory(Path.GetDirectoryName(pointer)!);

        var tmp = pointer + ".tmp";
        File.WriteAllText(tmp, version.Trim());
        File.Move(tmp, pointer, overwrite: true);
    }
}
