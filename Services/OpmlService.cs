using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using yRSS.Models;

namespace yRSS.Services
{
    public class OpmlService
    {
        public async Task<List<Feed>> ImportOpmlAsync(string filePath)
        {
            return await Task.Run(() =>
            {
                var feeds = new List<Feed>();
                try
                {
                    if (!File.Exists(filePath))
                        return feeds;

                    var doc = XDocument.Load(filePath);
                    var body = doc.Root?.Element("body");
                    if (body == null)
                        return feeds;

                    foreach (var outline in body.Elements("outline"))
                    {
                        ProcessOutline(outline, "General", feeds);
                    }
                }
                catch (Exception ex)
                {
                    // In a real app, log this
                    Console.WriteLine($"Error importing OPML: {ex.Message}");
                }
                return feeds;
            });
        }

        private void ProcessOutline(XElement outline, string currentCategory, List<Feed> feeds)
        {
            string? type = outline.Attribute("type")?.Value;
            string? xmlUrl = outline.Attribute("xmlUrl")?.Value;

            if (string.Equals(type, "rss", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(xmlUrl))
            {
                // It's a feed
                if (string.IsNullOrEmpty(xmlUrl)) return; // Invalid feed without URL

                var feed = new Feed
                {
                    Title = outline.Attribute("title")?.Value ?? outline.Attribute("text")?.Value ?? "Unknown Feed",
                    Url = xmlUrl,
                    Category = currentCategory,
                    Description = outline.Attribute("description")?.Value ?? string.Empty
                };
                feeds.Add(feed);
            }
            else
            {
                // It might be a category (folder) containing other outlines
                string categoryName = outline.Attribute("text")?.Value ?? outline.Attribute("title")?.Value ?? currentCategory;
                
                if (outline.HasElements)
                {
                    foreach (var child in outline.Elements("outline"))
                    {
                        ProcessOutline(child, categoryName, feeds);
                    }
                }
            }
        }

        public async Task ExportOpmlAsync(string filePath, IEnumerable<Feed> feeds)
        {
            await Task.Run(() =>
            {
                try
                {
                    var doc = new XDocument(
                        new XDeclaration("1.0", "UTF-8", null),
                        new XElement("opml",
                            new XAttribute("version", "1.0"),
                            new XElement("head",
                                new XElement("title", "yRSS Feeds Export"),
                                new XElement("dateCreated", DateTime.Now.ToString("R"))
                            ),
                            new XElement("body")
                        )
                    );

                    var body = doc.Root!.Element("body")!;

                    // Group by category
                    var categories = feeds.GroupBy(f => f.Category ?? "General");

                    foreach (var categoryGroup in categories)
                    {
                        var categoryOutline = new XElement("outline",
                            new XAttribute("text", categoryGroup.Key),
                            new XAttribute("title", categoryGroup.Key)
                        );

                        foreach (var feed in categoryGroup)
                        {
                            var feedOutline = new XElement("outline",
                                new XAttribute("type", "rss"),
                                new XAttribute("text", feed.Title),
                                new XAttribute("title", feed.Title),
                                new XAttribute("xmlUrl", feed.Url),
                                new XAttribute("htmlUrl", feed.Url) // Best guess for htmlUrl if not stored separately
                            );
                            categoryOutline.Add(feedOutline);
                        }

                        body.Add(categoryOutline);
                    }

                    doc.Save(filePath);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error exporting OPML: {ex.Message}");
                    throw; // Re-throw to let ViewModel handle the error notification
                }
            });
        }
    }
}
