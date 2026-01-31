namespace PersistLauncher.Services;

public static class AppServices
{
    public static LauncherState State { get; } = new();
    public static PlayabilityState Playability { get; } = new();
}
