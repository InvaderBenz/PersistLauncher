using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PersistLauncher.Services;
using System.Diagnostics;
using System.Reflection;

namespace PersistLauncher.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly FileLog _log = new(Paths.GetLogPath());
    private readonly LauncherOrchestrator _orchestrator;

    public DashboardViewModel Dashboard { get; }

    public string AppVersion =>
        $"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0"}";

    public PlayabilityStatus PlayStatus => AppServices.Playability.Status;
    public string PlayStatusMessage => AppServices.Playability.Message;

    public MainViewModel()
    {
        Dashboard = new DashboardViewModel(_log);
        _orchestrator = new LauncherOrchestrator(_log);

        // Keep footer indicator live
        AppServices.Playability.PropertyChanged += (_, __) =>
        {
            OnPropertyChanged(nameof(PlayStatus));
            OnPropertyChanged(nameof(PlayStatusMessage));
        };
    }

    public async Task StartAsync()
    {
        try
        {
            _log.Info("MainViewModel.StartAsync");
            await Dashboard.StartAsync();

            // Start orchestrator without blocking widgets; update status widget via AppServices.State
            _ = Task.Run(async () =>
            {
                var progress = new Progress<LauncherProgress>(p =>
                {
                    AppServices.State.Update(p.Stage, p.Percent, p.Detail ?? "");
                });
                await _orchestrator.RunAsync(progress);
            });
        }
        catch (Exception ex)
        {
            _log.Error("StartAsync failed (handled)", ex);
            AppServices.Playability.Set(PlayabilityStatus.Unavailable, "Launcher error");
        }
    }

    public async Task StopAsync()
    {
        try
        {
            _log.Info("MainViewModel.StopAsync");
            await Dashboard.StopAsync();
        }
        catch { }
    }

    [RelayCommand]
    private void Play() => _orchestrator.TryLaunchGame();

    [RelayCommand]
    private async Task Repair()
    {
        var progress = new Progress<LauncherProgress>(p =>
        {
            AppServices.State.Update(p.Stage, p.Percent, p.Detail ?? "");
        });
        await _orchestrator.RunAsync(progress);
    }

    [RelayCommand]
    private void Settings()
    {
        // placeholder
    }

    [RelayCommand]
    private void OpenDiscord() => OpenUrl("https://discord.gg/YOUR_INVITE");

    [RelayCommand]
    private void OpenX() => OpenUrl("https://x.com/YOUR_HANDLE");

    [RelayCommand]
    private void OpenCipSoft() => OpenUrl("https://www.cipsoft.com/");

    private void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
        catch (Exception ex) { _log.Error("OpenUrl failed (handled)", ex); }
    }
}
