using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PersistLauncher.Services;

namespace PersistLauncher.Widgets;

public sealed partial class InstallHealthWidgetViewModel : WidgetViewModelBase
{
    private readonly HttpClient _http;
    private readonly RssFeedClient _rss;

    public override string Id => "install_health";
    public override string Title => "Install Health";
    public override int Order => 5;

    protected override TimeSpan RefreshInterval => TimeSpan.FromMinutes(2);

    public ObservableCollection<HealthCheckItem> Checks { get; } = new();

    [ObservableProperty] private HealthLevel _overall = HealthLevel.Ok;
    [ObservableProperty] private string _summary = "—";
    [ObservableProperty] private int _score = 0;
    [ObservableProperty] private string _detail = "";

    public InstallHealthWidgetViewModel(FileLog log, HttpClient http, RssFeedClient rss) : base(log)
    {
        _http = http;
        _rss = rss;
    }

    protected override async Task RefreshCoreAsync(CancellationToken ct)
    {
        var items = new List<HealthCheckItem>();

        // 1) App root writable (no-admin install requirement)
        if (!InstallLocationGuard.IsWritable(Paths.GetAppRoot(), out var rootErr))
        {
            items.Add(new(HealthLevel.Error, "Launcher folder writable", $"Not writable: {rootErr}"));
            Finalize(items);
            return;
        }
        items.Add(new(HealthLevel.Ok, "Launcher folder writable", "OK"));

        // 2) Fetch cipmetadata best-effort to resolve package directory + exe path
        string directoryName = "persist";
        string? exeRel = null;
        try
        {
            var metaCache = Path.Combine(Paths.GetAppRoot(), "cache", "manifests");
            var metaClient = new PersistMetadataClient(_http, Log, metaCache);
            var cip = await metaClient.GetCipMetadataAsync("https://www.persist.online/launcher/cipmetadata.json", ct);

            var persist = cip.Packages.FirstOrDefault(p => p.Name.Equals("Persist", StringComparison.OrdinalIgnoreCase));
            if (persist != null)
            {
                if (!string.IsNullOrWhiteSpace(persist.DirectoryName))
                    directoryName = persist.DirectoryName;

                // Try to infer executable relative path if present in metadata
                // (If your server format differs, this stays null and we skip the exe check.)
                exeRel = persist.Executable;
            }
        }
        catch (Exception ex)
        {
            // Offline is fine for health; log and continue with fallbacks
            Log.Info($"Install health: cipmetadata unavailable (handled): {ex.Message}");
            items.Add(new(HealthLevel.Warning, "Online metadata", "Unavailable (offline?)"));
        }

        // 3) Folder structure checks
        var pkgRoot = Paths.GetPackageRoot(directoryName);
        var versionsRoot = Paths.GetVersionsRoot(directoryName);

        items.Add(Directory.Exists(pkgRoot)
            ? new(HealthLevel.Ok, "Package folder", pkgRoot)
            : new(HealthLevel.Warning, "Package folder", "Not created yet (first install?)"));

        // 4) current.txt / current version folder
        var ptr = Paths.GetCurrentPointerPath(directoryName);
        if (!File.Exists(ptr))
        {
            items.Add(new(HealthLevel.Warning, "Current version pointer", "Missing current.txt (not installed yet or incomplete update)."));
        }
        else
        {
            var currentVersion = (await File.ReadAllTextAsync(ptr, ct)).Trim();
            if (string.IsNullOrWhiteSpace(currentVersion))
            {
                items.Add(new(HealthLevel.Error, "Current version pointer", "current.txt is empty."));
            }
            else
            {
                var currentRoot = Paths.GetVersionInstallRoot(directoryName, currentVersion);
                if (!Directory.Exists(currentRoot))
                {
                    items.Add(new(HealthLevel.Error, "Current version folder", $"Missing: {currentRoot}"));
                }
                else
                {
                    items.Add(new(HealthLevel.Ok, "Current version folder", currentVersion));

                    // Optional: check main executable exists
                    if (!string.IsNullOrWhiteSpace(exeRel))
                    {
                        try
                        {
                            var exePath = PathPolicy.SafeJoinUnderRoot(currentRoot, exeRel);
                            if (File.Exists(exePath))
                                items.Add(new(HealthLevel.Ok, "Game executable", "Found"));
                            else
                                items.Add(new(HealthLevel.Error, "Game executable", "Missing (corrupt install)"));
                        }
                        catch (Exception ex)
                        {
                            items.Add(new(HealthLevel.Warning, "Game executable", $"Skipped: {ex.Message}"));
                        }
                    }
                }
            }
        }

        // 5) staging leftovers
        foreach (var i in StagingChecks(versionsRoot))
            items.Add(i);

        // 6) disk space (best-effort)
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Paths.GetAppRoot())!);
            var freeGb = drive.AvailableFreeSpace / (1024.0 * 1024 * 1024);
            if (freeGb < 5)
                items.Add(new(HealthLevel.Warning, "Disk space", $"Low: {freeGb:0.0} GB free"));
            else
                items.Add(new(HealthLevel.Ok, "Disk space", $"{freeGb:0.0} GB free"));
        }
        catch (Exception ex)
        {
            items.Add(new(HealthLevel.Warning, "Disk space", $"Unknown: {ex.Message}"));
        }

        Finalize(items);
    }

    private void Finalize(List<HealthCheckItem> items)
    {
        Checks.Clear();
        foreach (var i in items) Checks.Add(i);

        var worst = items.Select(i => i.Level).DefaultIfEmpty(HealthLevel.Ok).Max();
        Overall = worst;

        // Score: 100 - penalties
        var score = 100;
        score -= items.Count(i => i.Level == HealthLevel.Warning) * 10;
        score -= items.Count(i => i.Level == HealthLevel.Error) * 30;
        if (score < 0) score = 0;
        Score = score;

        Summary = worst switch
        {
            HealthLevel.Ok => "All good",
            HealthLevel.Warning => "Needs attention",
            HealthLevel.Error => "Problems detected",
            _ => "—"
        };

        Detail = string.Join(" • ", items.Where(i => i.Level != HealthLevel.Ok).Select(i => i.Title));
        if (string.IsNullOrWhiteSpace(Detail)) Detail = "OK";
    }

    private static IEnumerable<HealthCheckItem> StagingChecks(string versionsRoot)
    {
        var list = new List<HealthCheckItem>();
        try
        {
            if (!Directory.Exists(versionsRoot))
                return list;

            var staging = Directory.GetDirectories(versionsRoot, "*.staging", SearchOption.TopDirectoryOnly);
            if (staging.Length == 0)
            {
                list.Add(new(HealthLevel.Ok, "Staging folders", "None"));
                return list;
            }

            foreach (var s in staging)
                list.Add(new(HealthLevel.Warning, "Staging folder leftover", s));

            return list;
        }
        catch (Exception ex)
        {
            list.Add(new(HealthLevel.Warning, "Staging check failed", ex.Message));
            return list;
        }
    }
}
