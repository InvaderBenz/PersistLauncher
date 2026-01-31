namespace PersistLauncher.Widgets;

public interface IWidget
{
    string Id { get; }
    string Title { get; }
    int Order { get; }
    bool IsEnabled { get; set; }

    Task StartAsync(CancellationToken appCt);
    Task StopAsync();
    Task RefreshOnceAsync();
}
