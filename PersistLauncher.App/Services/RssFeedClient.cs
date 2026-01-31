using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;

namespace PersistLauncher.Services;

public sealed class RssFeedClient
{
    private readonly HttpTextCache _cache;
    private readonly FileLog _log;

    public RssFeedClient(HttpTextCache cache, FileLog log)
    {
        _cache = cache;
        _log = log;
    }

    public sealed record RssItem(string Title, string Link, DateTimeOffset PublishedUtc, string Excerpt);

    public async Task<List<RssItem>> GetLatestAsync(string feedUrl, int maxItems, CancellationToken ct)
    {
        var xml = await _cache.GetAsync(feedUrl, ttl: TimeSpan.FromMinutes(2), ct);

        var items = new List<RssItem>(maxItems);
        using var sr = new StringReader(xml);
        using var xr = XmlReader.Create(sr, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = true,
            IgnoreWhitespace = true
        });

        while (xr.Read())
        {
            if (xr.NodeType == XmlNodeType.Element && xr.Name.Equals("item", StringComparison.OrdinalIgnoreCase))
            {
                string? title = null, link = null, desc = null, pubDate = null;

                using var sub = xr.ReadSubtree();
                sub.Read();

                while (sub.Read())
                {
                    if (sub.NodeType != XmlNodeType.Element) continue;
                    switch (sub.Name)
                    {
                        case "title": title = sub.ReadElementContentAsString(); break;
                        case "link": link = sub.ReadElementContentAsString(); break;
                        case "description": desc = sub.ReadElementContentAsString(); break;
                        case "pubDate": pubDate = sub.ReadElementContentAsString(); break;
                    }
                }

                if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(link))
                {
                    var published = ParseRssDate(pubDate) ?? DateTimeOffset.UtcNow;
                    items.Add(new RssItem(
                        Title: DecodeBasicEntities(title),
                        Link: link.Trim(),
                        PublishedUtc: published.ToUniversalTime(),
                        Excerpt: MakeExcerpt(desc)
                    ));
                }

                if (items.Count >= maxItems) break;
            }
        }

        return items;
    }

    private static DateTimeOffset? ParseRssDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var dto))
            return dto;
        return null;
    }

    private static string MakeExcerpt(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var text = Regex.Replace(html, "<.*?>", " ");
        text = Regex.Replace(text, @"\s+", " ").Trim();
        if (text.Length > 140) text = text[..140].TrimEnd() + "…";
        return DecodeBasicEntities(text);
    }

    private static string DecodeBasicEntities(string s)
        => s.Replace("&amp;", "&").Replace("&quot;", "\"").Replace("&#39;", "'").Replace("&lt;", "<").Replace("&gt;", ">");
}
