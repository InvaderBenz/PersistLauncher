namespace PersistLauncher.Services;

public static class SelfUpdateService
{
    public static void Initialize()
    {
        // Safe to call even in dev; if Velopack isn't configured it will just do nothing useful.
        Velopack.VelopackApp.Build().Run();
    }

    // Provide your update feed URL when you publish releases
    public static async Task CheckForUpdatesAsync(string updateFeedUrl, FileLog log)
    {
        try
        {
            var mgr = new Velopack.UpdateManager(updateFeedUrl);
            var update = await mgr.CheckForUpdatesAsync();
            if (update is null) return;

            log.Info("Launcher update available. Downloading…");
            await mgr.DownloadUpdatesAsync(update);
            log.Info("Applying launcher update and restarting…");
            mgr.ApplyUpdatesAndRestart(update, restartArgs: null);
        }
        catch (Exception ex)
        {
            log.Warn($"Launcher self-update failed (handled): {ex.Message}");
        }
    }
}
