using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using HtmlAgilityPack;

namespace yRSS.Services
{
    public class FullTextService
    {
        private readonly HttpClient _httpClient;

        public FullTextService()
        {
            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36");
            _httpClient.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.7");
            _httpClient.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        }

        public async Task<string?> GetFullTextAsync(string url)
        {
            try
            {
                var html = await _httpClient.GetStringAsync(url);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);

                // 1. Remove noise
                var noiseTags = new[] { "script", "style", "nav", "footer", "header", "aside", "iframe", "noscript", "ads" };
                foreach (var tag in noiseTags)
                {
                    var nodes = doc.DocumentNode.Descendants(tag).ToList();
                    foreach (var n in nodes) n.Remove();
                }

                // 2. Try common content containers
                var contentSelectors = new[] { "article", ".post-content", ".entry-content", ".content", "main", "#content", "#main" };
                foreach (var selector in contentSelectors)
                {
                    HtmlNode? node = null;
                    if (selector.StartsWith(".")) 
                        node = doc.DocumentNode.SelectSingleNode($"//*[contains(@class, '{selector.Substring(1)}')]");
                    else if (selector.StartsWith("#"))
                        node = doc.DocumentNode.SelectSingleNode($"//*[@id='{selector.Substring(1)}']");
                    else
                        node = doc.DocumentNode.Descendants(selector).FirstOrDefault();

                    if (node != null && node.InnerText.Length > 200)
                    {
                        return ProcessNode(node);
                    }
                }

                // 3. Fallback: find the div/p with the most text
                var body = doc.DocumentNode.SelectSingleNode("//body");
                if (body != null)
                {
                    var bestNode = body.Descendants()
                        .Where(n => n.Name == "div" || n.Name == "section" || n.Name == "p")
                        .OrderByDescending(n => n.InnerText.Length)
                        .FirstOrDefault();

                    if (bestNode != null)
                    {
                        return ProcessNode(bestNode);
                    }
                }

                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error extracting full text: {ex.Message}");
                return null;
            }
        }

        private string ProcessNode(HtmlNode node)
        {
            // Inject newlines for block elements to preserve structure
            foreach (var n in node.DescendantsAndSelf())
            {
                if (n.Name == "p" || n.Name == "br" || n.Name == "div" || n.Name == "h1" || n.Name == "h2" || n.Name == "h3")
                {
                    n.ParentNode.InsertBefore(HtmlNode.CreateNode("\n\n"), n);
                }
            }
            return CleanText(node.InnerText);
        }

        private string CleanText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            
            var cleaned = System.Net.WebUtility.HtmlDecode(text);
            // Replace excessive newlines but keep single/double ones
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\n\s*\n", "\n\n");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"[ \t]+", " ");
            
            return cleaned.Trim();
        }
    }
}
