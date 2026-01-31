using System.Windows;
using System.Windows.Threading;
using PersistLauncher.Services;

namespace PersistLauncher;

public partial class App : Application
{
    private static readonly FileLog Log = new(Paths.GetLogPath());

    protected override void OnStartup(StartupEventArgs e)
    {
        // Velopack hook (safe no-op if not packaged yet)
        try { SelfUpdateService.Initialize(); } catch (Exception ex) { Log.Warn($"Velopack init failed (handled): {ex.Message}"); }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        Log.Info("PersistLauncher starting");
        Log.Info($"OS: {Environment.OSVersion}");
        Log.Info($".NET: {Environment.Version}");
        Log.Info($"AppRoot: {Paths.GetAppRoot()}");

        if (!InstallLocationGuard.IsWritable(Paths.GetAppRoot(), out var err))
        {
            Log.Warn($"Install location is not writable (admin would be required). This launcher is designed for per-user installs. Details: {err}");
            AppServices.Playability.Set(PlayabilityStatus.Unavailable, "Launcher install folder not writable");
        }
        else
        {
            Directory.CreateDirectory(Paths.GetPackagesRoot());
        }

        base.OnStartup(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("UI thread exception (handled)", e.Exception);
        e.Handled = true;
        MessageBox.Show("Something went wrong, but the launcher can keep running. See launcher.log.",
            "PersistLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void OnUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        Log.Error("AppDomain unhandled exception", e.ExceptionObject as Exception);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error("Unobserved task exception (observed)", e.Exception);
        e.SetObserved();
    }
}
