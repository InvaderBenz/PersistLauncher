namespace PersistLauncher.Widgets;

public enum HealthLevel
{
    Ok,
    Warning,
    Error
}

public sealed record HealthCheckItem(
    HealthLevel Level,
    string Title,
    string Detail
);
