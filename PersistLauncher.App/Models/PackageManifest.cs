using System.Text.Json.Serialization;

namespace PersistLauncher.Models;

public sealed class PackageManifest
{
    [JsonPropertyName("version")] public string Version { get; set; } = "";
    [JsonPropertyName("files")] public List<PackageFile> Files { get; set; } = new();
    [JsonPropertyName("executable")] public string? Executable { get; set; }
}

public sealed class PackageFile
{
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("localfile")] public string LocalFile { get; set; } = "";
    [JsonPropertyName("packedhash")] public string PackedHash { get; set; } = "";
    [JsonPropertyName("packedsize")] public long PackedSize { get; set; }
    [JsonPropertyName("unpackedhash")] public string UnpackedHash { get; set; } = "";
    [JsonPropertyName("unpackedsize")] public long UnpackedSize { get; set; }
    [JsonPropertyName("executable")] public bool Executable { get; set; }
}
