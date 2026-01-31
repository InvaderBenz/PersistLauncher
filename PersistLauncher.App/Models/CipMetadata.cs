using System.Text.Json.Serialization;

namespace PersistLauncher.Models;

public sealed class CipRoot
{
    [JsonPropertyName("launcher")] public LauncherSection Launcher { get; set; } = new();
    [JsonPropertyName("packages")] public List<PackageSection> Packages { get; set; } = new();
    [JsonPropertyName("hints")] public string? HintsUrl { get; set; }
    [JsonPropertyName("funnel")] public string? FunnelUrl { get; set; }
}

public sealed class LauncherSection
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("builds")] public List<BuildRef> Builds { get; set; } = new();
}

public sealed class PackageSection
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("directoryname")] public string DirectoryName { get; set; } = "";
    [JsonPropertyName("installautomatically")] public bool InstallAutomatically { get; set; }
    [JsonPropertyName("builds")] public List<BuildRef> Builds { get; set; } = new();
}

public sealed class BuildRef
{
    [JsonPropertyName("os")] public string Os { get; set; } = "";
    [JsonPropertyName("architecture")] public string Architecture { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
}
