using CommunityToolkit.Mvvm.ComponentModel;

namespace PersistLauncher.Services;

public sealed partial class LauncherState : ObservableObject
{
    [ObservableProperty] private string _stage = "Idle";
    [ObservableProperty] private double _percent = 0;
    [ObservableProperty] private string _detail = "";
    [ObservableProperty] private bool _isBusy = false;

    public void Update(string stage, double percent, string detail)
    {
        Stage = stage;
        Percent = percent;
        Detail = detail;
        IsBusy = percent < 100 && !string.Equals(stage, "Idle", StringComparison.OrdinalIgnoreCase);
    }
}
