using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.ServiceModel.Syndication;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using yRSS.Models;

namespace yRSS.Services
{
    public class FeedService
    {
        private readonly string DATA_FILE;
        private List<Feed> _feeds = new List<Feed>();
        private readonly HttpClient _httpClient;
        private readonly FeedDiscoveryService _discoveryService;
        private readonly ReadStatusService _readStatusService;
        private int _retentionDays = 30;

        public event Action<Feed, int>? NewArticlesFound;
        public event Action<int, int>? AllFeedsRefreshed; // totalArticles, totalFeeds

        public IReadOnlyList<Feed> Feeds => _feeds.AsReadOnly();

        public FeedService(FeedDiscoveryService discoveryService, ReadStatusService readStatusService)
        {
            _discoveryService = discoveryService;
            _readStatusService = readStatusService;
            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36");
            _httpClient.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.7");
            _httpClient.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
            _httpClient.DefaultRequestHeaders.Add("Cache-Control", "no-cache");
            _httpClient.DefaultRequestHeaders.Add("Pragma", "no-cache");

            // Ensure AppData directory exists
            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yRSS");
            Directory.CreateDirectory(appData);
            DATA_FILE = Path.Combine(appData, "feeds.json");

            Directory.CreateDirectory(Path.Combine(appData, "Cache", "Icons"));
        }

        public void SetRetentionDays(int days)
        {
            _retentionDays = days;
            CleanupOldArticles();
        }

        public async Task LoadFeedsAsync()
        {
            if (!File.Exists(DATA_FILE))
            {
                _feeds = new List<Feed>();
                return;
            }

            try
            {
                string json = await File.ReadAllTextAsync(DATA_FILE);
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
                };
                _feeds = JsonSerializer.Deserialize<List<Feed>>(json, options) ?? new List<Feed>();

                // Fix: Populate YouTube IDs and Sync Read Status
                foreach (var feed in _feeds)
                {
                    foreach (var article in feed.Articles)
                    {
                        if (string.IsNullOrEmpty(article.YouTubeVideoId))
                        {
                            article.YouTubeVideoId = ExtractYouTubeVideoId(article.Url);
                        }

                        // SYNC: Read history is the source of truth
                        if (_readStatusService.IsRead(article.Id) || _readStatusService.IsRead(NormalizeUrl(article.Url)))
                        {
                            article.IsRead = true;
                        }
                    }
                }

                CleanupOldArticles();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error loading feeds: {ex.Message}");
                _feeds = new List<Feed>();
            }
        }

        private string NormalizeUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return string.Empty;
            try
            {
                // Simple normalization: trim, lowercase, remove trailing slash.
                // WE MUST PRESERVE the query string because many feeds use it for IDs (e.g. ?p=123)
                return url.Trim().TrimEnd('/').ToLowerInvariant();
            }
            catch { return url.Trim().ToLowerInvariant(); }
        }

        public async Task<bool> AddFeedFromUrlAsync(string rawUrl, string category = "General", string color = "#007ACC")
        {
            string? feedUrl = await _discoveryService.DiscoverFeedUrlAsync(rawUrl);
            if (string.IsNullOrEmpty(feedUrl)) return false;

            if (_feeds.Any(f => f.Url == feedUrl)) return false; // Already exists

            var feed = new Feed { Url = feedUrl, Title = "New Feed", Category = category, CategoryColor = color };
            await RefreshFeedAsync(feed); // Fetch metadata and articles

            // Try fetch favicon
            await FetchFaviconAsync(feed);

            _feeds.Add(feed);
            await SaveFeedsAsync();
            return true;
        }

        public void RemoveFeed(Feed feed)
        {
            _feeds.Remove(feed);
        }

        private readonly SemaphoreSlim _saveSemaphore = new SemaphoreSlim(1, 1);
        public async Task SaveFeedsAsync()
        {
            await _readStatusService.SaveAsync();
            await _saveSemaphore.WaitAsync();
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(_feeds, options);
                await File.WriteAllTextAsync(DATA_FILE, json);

                // Debug log unread count to console
                int totalUnread = _feeds.Sum(f => f.Articles.Count(a => !a.IsRead));
                System.Diagnostics.Debug.WriteLine($"[SAVE] Total Unread: {totalUnread}. File: {DATA_FILE}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error saving feeds: {ex.Message}");
            }
            finally
            {
                _saveSemaphore.Release();
            }
        }

        public void AddFeed(Feed feed)
        {
            if (!_feeds.Any(f => f.Url == feed.Url))
            {
                _feeds.Add(feed);
            }
        }

        public void AddFeeds(IEnumerable<Feed> feeds)
        {
            foreach (var feed in feeds)
            {
                if (!_feeds.Any(f => f.Url == feed.Url))
                {
                    _feeds.Add(feed);
                }
            }
        }

        public async Task RefreshAllFeedsAsync(bool silent = false)
        {
            var tasks = _feeds.ToList().Select(f => RefreshFeedAsync(f, false)).ToList();
            var results = await Task.WhenAll(tasks);
            await SaveFeedsAsync();

            int totalNewArticles = results.Sum();
            int feedsWithNewArticles = results.Count(c => c > 0);

            if (totalNewArticles > 0 && !silent)
            {
                AllFeedsRefreshed?.Invoke(totalNewArticles, feedsWithNewArticles);
            }
        }

        public async Task<int> RefreshFeedAsync(Feed feed, bool notifyIndividually = true)
        {
            try
            {
                using var response = await _httpClient.GetStreamAsync(feed.Url);
                using var xmlReader = XmlReader.Create(response);
                var syndicationFeed = SyndicationFeed.Load(xmlReader);

                if (syndicationFeed == null) return 0;

                if (feed.Title == "New Feed" || string.IsNullOrEmpty(feed.Title))
                    feed.Title = syndicationFeed.Title?.Text ?? "Unknown Feed";

                if (string.IsNullOrEmpty(feed.Description))
                    feed.Description = syndicationFeed.Description?.Text ?? "";

                feed.LastUpdated = DateTime.Now;

                // Try to find html link for favicon fetching later
                string? htmlLink = syndicationFeed.Links.FirstOrDefault(l => l.MediaType == null || l.MediaType.Contains("html"))?.Uri?.ToString();

                if (string.IsNullOrEmpty(feed.IconPath) && !string.IsNullOrEmpty(htmlLink))
                {
                    _ = FetchFaviconFromSiteAsync(feed, htmlLink);
                }

                // Optimization: Use HashSets for faster lookup
                var existingIds = new HashSet<string>(feed.Articles.Select(a => a.Id), StringComparer.Ordinal);
                var existingUrls = new HashSet<string>(feed.Articles.Select(a => NormalizeUrl(a.Url)), StringComparer.OrdinalIgnoreCase);

                int newCount = 0;
                foreach (var item in syndicationFeed.Items)
                {
                    string link = item.Links.FirstOrDefault()?.Uri?.ToString() ?? string.Empty;
                    if (string.IsNullOrEmpty(link)) continue;

                    string itemId = item.Id ?? link;
                    string normalizedLink = NormalizeUrl(link);
                    string normalizedId = NormalizeUrl(itemId);
                    string itemTitle = item.Title?.Text?.Trim() ?? "No Title";
                    DateTime pubDate = item.PublishDate.DateTime;
                    if (pubDate == DateTime.MinValue) pubDate = item.LastUpdatedTime.DateTime;
                    if (pubDate == DateTime.MinValue) pubDate = DateTime.Now;

                    // Faster check using HashSets
                    if (!existingIds.Contains(itemId) && !existingIds.Contains(normalizedId) && !existingUrls.Contains(normalizedLink))
                    {
                        bool isRead = _readStatusService.IsRead(itemId) || _readStatusService.IsRead(normalizedId) || _readStatusService.IsRead(normalizedLink);
                        
                        var article = new Article
                        {
                            Id = itemId,
                            Title = itemTitle,
                            Url = link,
                            Summary = item.Summary?.Text ?? string.Empty,
                            PublishDate = pubDate,
                            Author = item.Authors.FirstOrDefault()?.Name ?? string.Empty,
                            IsRead = isRead,
                            FeedIconPath = feed.IconPath,
                            FeedTitle = feed.Title,
                            CategoryColor = feed.CategoryColor
                        };

                        if (item.Content is TextSyndicationContent textContent)
                        {
                            article.Content = textContent.Text;
                        }

                        // Try to find image
                        article.ImageUrl = ExtractImageUrl(item);

                        // Detect YouTube
                        article.YouTubeVideoId = ExtractYouTubeVideoId(link);
                        if (string.IsNullOrEmpty(article.YouTubeVideoId))
                        {
                            // Try yt:videoId extension
                            var ytExt = item.ElementExtensions.FirstOrDefault(e => e.OuterName == "videoId" && e.OuterNamespace.Contains("youtube"));
                            if (ytExt != null) article.YouTubeVideoId = ytExt.GetReader().ReadElementContentAsString();
                        }

                        feed.Articles.Add(article);
                        existingIds.Add(itemId);
                        existingUrls.Add(normalizedLink);

                        // Only count as 'new' for notifications if it was NOT already read (even if it's new to this session's list)
                        if (!isRead)
                        {
                            newCount++;
                        }
                        
                        System.Diagnostics.Debug.WriteLine($"[NEW] Feed: {feed.Title}, Article: {itemTitle}, ID: {itemId}, Link: {link}, IsRead: {isRead}");
                    }
                    else
                    {
                        // Update existing article if found (though HashSets don't help with finding the specific object)
                        var existing = feed.Articles.FirstOrDefault(a =>
                            (!string.IsNullOrEmpty(a.Id) && (a.Id == itemId || NormalizeUrl(a.Id) == normalizedId)) ||
                            (NormalizeUrl(a.Url) == normalizedLink));

                        if (existing != null)
                        {
                            if (string.IsNullOrEmpty(existing.Id)) existing.Id = itemId;
                            if (existing.Url != link) existing.Url = link;
                            existing.Title = itemTitle;
                        }
                    }
                }

                if (newCount > 0 && feed.IsNotificationEnabled && notifyIndividually)
                {
                    NewArticlesFound?.Invoke(feed, newCount);
                }

                return newCount;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error fetching feed {feed.Url}: {ex.Message}");
                return 0;
            }
        }

        private string? ExtractYouTubeVideoId(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            try
            {
                if (url.Contains("youtube.com/watch?v="))
                {
                    int start = url.IndexOf("v=") + 2;
                    int end = url.IndexOf("&", start);
                    if (end == -1) end = url.Length;
                    return url.Substring(start, end - start);
                }
                if (url.Contains("youtu.be/"))
                {
                    return url.Split('/').Last().Split('?').First();
                }
            }
            catch { }
            return null;
        }

        private string? ExtractImageUrl(SyndicationItem item)
        {
            // 1. Check enclosures
            var imageLink = item.Links.FirstOrDefault(l => l.RelationshipType == "enclosure" && (l.MediaType?.StartsWith("image/") == true));
            if (imageLink != null) return imageLink.Uri.ToString();

            // 2. Check Media RSS extensions (media:content, media:thumbnail)
            var mediaExtension = item.ElementExtensions.FirstOrDefault(e => e.OuterNamespace == "http://search.yahoo.com/mrss/");
            if (mediaExtension != null)
            {
                var element = mediaExtension.GetReader();
                if (element.MoveToAttribute("url")) return element.Value;
            }

            // 3. Extract from Summary or Content HTML
            string html = "";
            if (item.Content is TextSyndicationContent textContent) html = textContent.Text;
            else if (item.Summary != null) html = item.Summary.Text;

            if (!string.IsNullOrEmpty(html))
            {
                try
                {
                    var doc = new HtmlAgilityPack.HtmlDocument();
                    doc.LoadHtml(html);
                    var img = doc.DocumentNode.Descendants("img").FirstOrDefault();
                    var src = img?.GetAttributeValue("src", "");
                    if (!string.IsNullOrEmpty(src) && Uri.IsWellFormedUriString(src, UriKind.Absolute))
                    {
                        return src;
                    }
                }
                catch { }
            }

            return null;
        }

        private async Task FetchFaviconAsync(Feed feed)
        {
            try
            {
                var uri = new Uri(feed.Url);
                string host = uri.Host;

                // Use Google S2 as the primary method - it's fast, reliable, and provides good quality
                await DownloadFaviconAsync(feed, $"https://www.google.com/s2/favicons?domain={host}&sz=128");
            }
            catch { }
        }

        private async Task FetchFaviconFromSiteAsync(Feed feed, string siteUrl)
        {
            try
            {
                // If we already have a valid icon, don't waste resources
                if (!string.IsNullOrEmpty(feed.IconPath) && File.Exists(feed.IconPath)) return;

                var uri = new Uri(siteUrl);
                string host = uri.Host;
                await DownloadFaviconAsync(feed, $"https://www.google.com/s2/favicons?domain={host}&sz=128");
            }
            catch { }
        }

        private async Task<bool> DownloadFaviconAsync(Feed feed, string iconUrl)
        {
            try
            {
                var uri = new Uri(iconUrl);
                string host = uri.Host;

                // Determine the actual domain we are targeting for the filename
                string targetDomain = host;
                if (iconUrl.Contains("google.com/s2"))
                {
                    // Extract domain from query string manually to avoid complex parsing
                    var query = uri.Query;
                    int start = query.IndexOf("domain=") + 7;
                    int end = query.IndexOf("&", start);
                    if (end == -1) end = query.Length;
                    targetDomain = query.Substring(start, end - start);
                }

                string filename = $"{targetDomain}.png";
                string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yRSS");
                string localPath = Path.Combine(appData, "Cache", "Icons", filename);

                // If already cached, just use it
                if (File.Exists(localPath))
                {
                    feed.IconPath = localPath;
                    return true;
                }

                var bytes = await _httpClient.GetByteArrayAsync(iconUrl);
                if (bytes != null && bytes.Length > 0)
                {
                    await File.WriteAllBytesAsync(localPath, bytes);
                    feed.IconPath = localPath;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }


        private void CleanupOldArticles()
        {
            if (_retentionDays <= 0) return;

            var cutoffDate = DateTime.Now.AddDays(-_retentionDays);
            foreach (var feed in _feeds)
            {
                // Only remove articles that are OLDER than retention AND are already READ.
                // This keeps your unread articles safe even if they are old.
                feed.Articles.RemoveAll(a => a.PublishDate < cutoffDate && a.IsRead);
            }
        }
    }
}
