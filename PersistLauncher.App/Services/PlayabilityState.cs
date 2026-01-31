using CommunityToolkit.Mvvm.ComponentModel;

namespace PersistLauncher.Services;

public enum PlayabilityStatus
{
    CanPlay,   // Green
    Updating,  // Orange
    Unavailable // Red (no game / corrupt / error)
}

public sealed partial class PlayabilityState : ObservableObject
{
    [ObservableProperty] private PlayabilityStatus _status = PlayabilityStatus.Unavailable;
    [ObservableProperty] private string _message = "Not installed";

    public void Set(PlayabilityStatus status, string message)
    {
        Status = status;
        Message = message;
    }
}
