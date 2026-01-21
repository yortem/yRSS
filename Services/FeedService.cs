using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.ServiceModel.Syndication;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml;
using yRSS.Models;

namespace yRSS.Services
{
    public class FeedService
    {
        private const string DATA_FILE = "feeds.json";
        private List<Feed> _feeds = new List<Feed>();
        private readonly HttpClient _httpClient;
        private readonly FeedDiscoveryService _discoveryService;
        private int _retentionDays = 30;

        public event Action<Feed, int>? NewArticlesFound;

        public IReadOnlyList<Feed> Feeds => _feeds.AsReadOnly();

        public FeedService(FeedDiscoveryService discoveryService)
        {
            _discoveryService = discoveryService;
            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "yRSS/1.0");
            
            // Ensure cache directory exists
            Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Cache", "Icons"));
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
                _feeds = JsonSerializer.Deserialize<List<Feed>>(json) ?? new List<Feed>();
                
                // Fix: Populate YouTube IDs for existing articles
                foreach (var feed in _feeds)
                {
                    foreach (var article in feed.Articles)
                    {
                        if (string.IsNullOrEmpty(article.YouTubeVideoId))
                        {
                            article.YouTubeVideoId = ExtractYouTubeVideoId(article.Url);
                        }
                    }
                }

                CleanupOldArticles(); 
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading feeds: {ex.Message}");
                _feeds = new List<Feed>();
            }
        }

        public async Task<bool> AddFeedFromUrlAsync(string rawUrl, string category = "General")
        {
            string? feedUrl = await _discoveryService.DiscoverFeedUrlAsync(rawUrl);
            if (string.IsNullOrEmpty(feedUrl)) return false;
            
            if (_feeds.Any(f => f.Url == feedUrl)) return false; // Already exists

            var feed = new Feed { Url = feedUrl, Title = "New Feed", Category = category };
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

        public async Task SaveFeedsAsync()
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(_feeds, options);
                await File.WriteAllTextAsync(DATA_FILE, json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving feeds: {ex.Message}");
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

        public async Task RefreshAllFeedsAsync()
        {
            var tasks = _feeds.Select(RefreshFeedAsync);
            await Task.WhenAll(tasks);
            await SaveFeedsAsync();
        }

        public async Task RefreshFeedAsync(Feed feed)
        {
            try
            {
                using var response = await _httpClient.GetStreamAsync(feed.Url);
                using var xmlReader = XmlReader.Create(response);
                var syndicationFeed = SyndicationFeed.Load(xmlReader);

                if (syndicationFeed == null) return;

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

                int newCount = 0;
                foreach (var item in syndicationFeed.Items)
                {
                    string link = item.Links.FirstOrDefault()?.Uri?.ToString() ?? string.Empty;
                    if (string.IsNullOrEmpty(link)) continue;

                    var existing = feed.Articles.FirstOrDefault(a => a.Url == link);
                    if (existing == null)
                    {
                        DateTime pubDate = item.PublishDate.DateTime;
                        if (pubDate == DateTime.MinValue) pubDate = item.LastUpdatedTime.DateTime;
                        if (pubDate == DateTime.MinValue) pubDate = DateTime.Now;

                        var article = new Article
                        {
                            Title = item.Title?.Text ?? "No Title",
                            Url = link,
                            Summary = item.Summary?.Text ?? string.Empty,
                            PublishDate = pubDate,
                            Author = item.Authors.FirstOrDefault()?.Name ?? string.Empty,
                            IsRead = false,
                            FeedIconPath = feed.IconPath,
                            FeedTitle = feed.Title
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
                        newCount++;
                    }
                }

                if (newCount > 0 && feed.IsNotificationEnabled)
                {
                    NewArticlesFound?.Invoke(feed, newCount);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error fetching feed {feed.Url}: {ex.Message}");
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
                string iconUrl = $"https://{host}/favicon.ico";
                if (host.Contains("youtube.com"))
                {
                    iconUrl = "https://www.youtube.com/favicon.ico";
                }

                await DownloadFaviconAsync(feed, iconUrl);
            }
            catch {}
        }

        private async Task FetchFaviconFromSiteAsync(Feed feed, string siteUrl)
        {
            try
            {
                 var uri = new Uri(siteUrl);
                 string iconUrl = $"{uri.Scheme}://{uri.Host}/favicon.ico";
                 await DownloadFaviconAsync(feed, iconUrl);
            }
            catch {}
        }

        private async Task DownloadFaviconAsync(Feed feed, string iconUrl)
        {
            try
            {
                var uri = new Uri(iconUrl);
                string filename = $"{uri.Host}.ico"; 
                string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Cache", "Icons", filename);

                if (!File.Exists(localPath))
                {
                    var bytes = await _httpClient.GetByteArrayAsync(iconUrl);
                    if (bytes.Length > 0)
                    {
                        await File.WriteAllBytesAsync(localPath, bytes);
                        feed.IconPath = localPath;
                    }
                }
                else
                {
                    feed.IconPath = localPath;
                }
            }
            catch 
            { 
            }
        }


        private void CleanupOldArticles()
        {
            var cutoffDate = DateTime.Now.AddDays(-_retentionDays);
            foreach (var feed in _feeds)
            {
                feed.Articles.RemoveAll(a => a.PublishDate < cutoffDate);
            }
        }
    }
}