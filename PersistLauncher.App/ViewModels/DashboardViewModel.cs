using PersistLauncher.Services;
using PersistLauncher.Widgets;
using System.Collections.ObjectModel;

namespace PersistLauncher.ViewModels;

public sealed class DashboardViewModel
{
    private readonly FileLog _log;
    private readonly CancellationTokenSource _appCts = new();

    public ObservableCollection<IWidget> Widgets { get; } = new();

    // Direct access for side panels / bindings
    public DownloadWidgetViewModel Download { get; }
    public InstallHealthWidgetViewModel InstallHealth { get; }
    public WordPressArticlesWidgetViewModel Articles { get; }

    public DashboardViewModel(FileLog log)
    {
        _log = log;

        var http = ResilientHttpClient.Create(_log);
        var httpCacheDir = Path.Combine(Paths.GetAppRoot(), "cache", "http");
        var textCache = new HttpTextCache(http, _log, httpCacheDir);
        var rss = new RssFeedClient(textCache, _log);

        // Widgets
        Download = new DownloadWidgetViewModel(_log);
        InstallHealth = new InstallHealthWidgetViewModel(_log, http, rss);
        Articles = new WordPressArticlesWidgetViewModel(_log, rss);

        Widgets.Add(Download);
        Widgets.Add(InstallHealth);
        Widgets.Add(Articles);

        // Order
        var sorted = Widgets.OrderBy(w => w.Order).ToList();
        Widgets.Clear();
        foreach (var w in sorted) Widgets.Add(w);
    }

    public async Task StartAsync()
    {
        _log.Info("Dashboard.StartAsync");
        foreach (var w in Widgets)
        {
            try { await w.StartAsync(_appCts.Token); }
            catch (Exception ex) { _log.Error($"Widget {w.Id} start failed (handled)", ex); }
        }
    }

    public async Task StopAsync()
    {
        _log.Info("Dashboard.StopAsync");
        _appCts.Cancel();
        foreach (var w in Widgets)
        {
            try { await w.StopAsync(); }
            catch { }
        }
    }

    public Task RefreshOnceAsync()
        => Task.WhenAll(Widgets.Select(w => w.RefreshOnceAsync()));
}
