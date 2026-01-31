using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PersistLauncher.Services;

namespace PersistLauncher.Widgets;

public abstract partial class WidgetViewModelBase : ObservableObject, IWidget
{
    protected readonly FileLog Log;

    protected WidgetViewModelBase(FileLog log) => Log = log;

    public abstract string Id { get; }
    public abstract string Title { get; }
    public virtual int Order => 0;

    [ObservableProperty] private bool _isEnabled = true;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private DateTime? _lastUpdatedUtc;

    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    protected virtual TimeSpan RefreshInterval => TimeSpan.FromSeconds(30);

    public Task StartAsync(CancellationToken appCt)
    {
        if (!IsEnabled) return Task.CompletedTask;

        _cts?.Cancel();
        _cts = CancellationTokenSource.CreateLinkedTokenSource(appCt);
        _loopTask = Task.Run(() => RefreshLoopAsync(_cts.Token));
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        try
        {
            _cts?.Cancel();
            if (_loopTask is not null) await _loopTask;
        }
        catch { }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            _loopTask = null;
        }
    }

    [RelayCommand]
    public async Task RefreshOnceAsync()
    {
        if (!IsEnabled) return;
        await SafeRefreshAsync(CancellationToken.None);
    }

    private async Task RefreshLoopAsync(CancellationToken ct)
    {
        var timer = new PeriodicTimer(RefreshInterval);
        try
        {
            await SafeRefreshAsync(ct);
            while (await timer.WaitForNextTickAsync(ct))
                await SafeRefreshAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Log.Error($"Widget loop crashed: {Id} (handled)", ex);
            ErrorText = "Widget stopped due to an internal error.";
        }
        finally
        {
            timer.Dispose();
        }
    }

    private async Task SafeRefreshAsync(CancellationToken ct)
    {
        if (!IsEnabled) return;

        try
        {
            IsLoading = true;
            ErrorText = "";
            StatusText = "Updating…";

            await RefreshCoreAsync(ct);

            LastUpdatedUtc = DateTime.UtcNow;
            StatusText = "Up to date";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Log.Error($"Widget refresh failed: {Id} (handled)", ex);
            ErrorText = ex.Message;
            StatusText = "Error";
        }
        finally
        {
            IsLoading = false;
        }
    }

    protected abstract Task RefreshCoreAsync(CancellationToken ct);
}
