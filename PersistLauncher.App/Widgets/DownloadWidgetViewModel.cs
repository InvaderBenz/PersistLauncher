using PersistLauncher.Services;

namespace PersistLauncher.Widgets;

public sealed class DownloadWidgetViewModel : WidgetViewModelBase
{
    public override string Id => "download";
    public override string Title => "Update Status";
    public override int Order => 0;

    protected override TimeSpan RefreshInterval => TimeSpan.FromSeconds(1);

    private static LauncherState State => AppServices.State;

    public string Stage => State.Stage;
    public double Percent => State.Percent;
    public string Detail => State.Detail;

    public DownloadWidgetViewModel(FileLog log) : base(log)
    {
        State.PropertyChanged += (_, __) =>
        {
            OnPropertyChanged(nameof(Stage));
            OnPropertyChanged(nameof(Percent));
            OnPropertyChanged(nameof(Detail));
        };
    }

    protected override Task RefreshCoreAsync(CancellationToken ct)
    {
        StatusText = State.IsBusy ? "Working…" : "Idle";
        return Task.CompletedTask;
    }
}
