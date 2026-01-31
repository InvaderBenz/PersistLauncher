namespace PersistLauncher.Services;

public static class DiskSpace
{
    public static void EnsureEnoughSpaceOrThrow(string targetRoot, long bytesNeeded, FileLog log)
    {
        var full = Path.GetFullPath(targetRoot);
        var drive = new DriveInfo(Path.GetPathRoot(full)!);

        log.Info($"Disk space check: need {bytesNeeded} bytes; available {drive.AvailableFreeSpace} bytes");

        if (drive.AvailableFreeSpace < bytesNeeded)
            throw new IOException($"Not enough disk space. Need {(bytesNeeded / (1024 * 1024))} MB but only {(drive.AvailableFreeSpace / (1024 * 1024))} MB available.");
    }
}
