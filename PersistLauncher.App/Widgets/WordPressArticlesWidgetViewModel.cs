using CommunityToolkit.Mvvm.Input;
using PersistLauncher.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace PersistLauncher.Widgets;

public sealed partial class WordPressArticlesWidgetViewModel : WidgetViewModelBase
{
    private readonly RssFeedClient _rss;

    public override string Id => "wp_articles";
    public override string Title => "Latest Articles";
    public override int Order => 10;

    protected override TimeSpan RefreshInterval => TimeSpan.FromMinutes(3);

    private const string FeedUrl = "https://www.persist.online/blog/feed/";

    public ObservableCollection<ArticleVm> Articles { get; } = new();

    public WordPressArticlesWidgetViewModel(FileLog log, RssFeedClient rss) : base(log)
    {
        _rss = rss;
    }

    protected override async Task RefreshCoreAsync(CancellationToken ct)
    {
        var items = await _rss.GetLatestAsync(FeedUrl, maxItems: 6, ct);

        App.Current.Dispatcher.Invoke(() =>
        {
            Articles.Clear();
            foreach (var i in items)
            {
                Articles.Add(new ArticleVm(i.Title, i.PublishedUtc.ToLocalTime().ToString("yyyy-MM-dd"), i.Excerpt, i.Link));
            }
        });
    }

    [RelayCommand]
    private void OpenArticle(ArticleVm? a)
    {
        if (a is null || string.IsNullOrWhiteSpace(a.Link)) return;

        try { Process.Start(new ProcessStartInfo { FileName = a.Link, UseShellExecute = true }); }
        catch (Exception ex) { Log.Error("Failed to open article link (handled)", ex); }
    }

    public sealed record ArticleVm(string Title, string Date, string Excerpt, string Link);
}
