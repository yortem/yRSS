using HtmlAgilityPack;
using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace yRSS.Services
{
    public class FeedDiscoveryService
    {
        private readonly HttpClient _httpClient;

        public FeedDiscoveryService()
        {
            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "yRSS/1.0");
        }

        public async Task<string?> DiscoverFeedUrlAsync(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;

            url = url.Trim();

            // 1. Check if it's a YouTube Channel/User/Playlist
            if (url.Contains("youtube.com") || url.Contains("youtu.be"))
            {
                var ytFeed = GetYouTubeFeedUrl(url);
                if (ytFeed != null) return ytFeed;
            }

            try
            {
                // 2. Try fetching the content
                var response = await _httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode) return null;

                var contentType = response.Content.Headers.ContentType?.MediaType;
                
                // If it's already an XML/RSS content type, return the URL itself
                if (contentType != null && (contentType.Contains("xml") || contentType.Contains("rss") || contentType.Contains("atom")))
                {
                    return url;
                }

                // 3. Parse content to check if it's already a feed or find links
                var content = await response.Content.ReadAsStringAsync();
                var trimmedContent = content.TrimStart();

                if (trimmedContent.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) || 
                    trimmedContent.StartsWith("<rss", StringComparison.OrdinalIgnoreCase) || 
                    trimmedContent.StartsWith("<feed", StringComparison.OrdinalIgnoreCase))
                {
                    return url;
                }

                var doc = new HtmlDocument();
                doc.LoadHtml(content);

                var feedLink = doc.DocumentNode.Descendants("link")
                    .FirstOrDefault(l => 
                        l.GetAttributeValue("rel", "").Contains("alternate") && 
                        (l.GetAttributeValue("type", "").Contains("rss") || l.GetAttributeValue("type", "").Contains("atom"))
                    );

                if (feedLink != null)
                {
                    var href = feedLink.GetAttributeValue("href", "");
                    if (Uri.IsWellFormedUriString(href, UriKind.Absolute))
                    {
                        return href;
                    }
                    else
                    {
                        // Handle relative URLs
                        var baseUri = new Uri(url);
                        var feedUri = new Uri(baseUri, href);
                        return feedUri.ToString();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error discovering feed: {ex.Message}");
            }

            return null;
        }

        private string? GetYouTubeFeedUrl(string url)
        {
            // Handle: https://www.youtube.com/channel/UC...
            if (url.Contains("/channel/"))
            {
                var parts = url.Split(new[] { "/channel/" }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 1)
                {
                    var id = parts[1].Split('?')[0].Split('/')[0];
                    return $"https://www.youtube.com/feeds/videos.xml?channel_id={id}";
                }
            }
            // Handle: https://www.youtube.com/user/username
            else if (url.Contains("/user/"))
            {
                 var parts = url.Split(new[] { "/user/" }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 1)
                {
                    var user = parts[1].Split('?')[0].Split('/')[0];
                    return $"https://www.youtube.com/feeds/videos.xml?user={user}";
                }
            }
            // Handle: https://www.youtube.com/playlist?list=...
            else if (url.Contains("list="))
            {
                 // Simple manual parsing
                 var uri = new Uri(url);
                 var query = uri.Query; // ?list=...
                 if (!string.IsNullOrEmpty(query))
                 {
                     var parts = query.TrimStart('?').Split('&');
                     foreach (var part in parts)
                     {
                         if (part.StartsWith("list=", StringComparison.OrdinalIgnoreCase))
                         {
                             var listId = part.Substring(5);
                             return $"https://www.youtube.com/feeds/videos.xml?playlist_id={listId}";
                         }
                     }
                 }
            }

            return null;
        }
    }
}
