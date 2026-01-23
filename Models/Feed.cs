using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Windows;

namespace yRSS.Models
{
    public class Article : INotifyPropertyChanged
    {
        private bool _isRead;
        private string _content = string.Empty;
        private string _summary = string.Empty;
        private string _title = string.Empty;

        [JsonPropertyName("Title")]
        public string Title
        {
            get => _title;
            set { _title = value; OnPropertyChanged(); }
        }

        [JsonPropertyName("Id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("Url")]
        public string Url { get; set; } = string.Empty;

        [JsonPropertyName("Summary")]
        public string Summary
        {
            get => _summary;
            set { _summary = value; OnPropertyChanged(); OnPropertyChanged(nameof(PlainTextContent)); ClearCachedPlainText(); }
        }

        [JsonPropertyName("Content")]
        public string Content
        {
            get => _content;
            set { _content = value; OnPropertyChanged(); OnPropertyChanged(nameof(PlainTextContent)); ClearCachedPlainText(); }
        }

        [JsonPropertyName("PublishDate")]
        public DateTime PublishDate { get; set; }

        [JsonPropertyName("FeedIconPath")]
        public string? FeedIconPath { get; set; }

        [JsonPropertyName("FeedTitle")]
        public string? FeedTitle { get; set; }

        [JsonPropertyName("CategoryColor")]
        public string? CategoryColor { get; set; }

        [JsonPropertyName("ImageUrl")]
        public string? ImageUrl { get; set; }

        [JsonPropertyName("YouTubeVideoId")]
        public string? YouTubeVideoId { get; set; }

        [JsonIgnore]
        public bool IsYouTube => !string.IsNullOrEmpty(YouTubeVideoId);
        [JsonIgnore]
        public Uri? YouTubeEmbedUri => IsYouTube ? new Uri($"https://www.youtube.com/embed/{YouTubeVideoId}") : null;

        private string? _cachedPlainText;

        [JsonIgnore]
        public string PlainTextContent
        {
            get
            {
                if (_cachedPlainText == null)
                {
                    _cachedPlainText = StripHtml(string.IsNullOrEmpty(Content) ? Summary : Content);
                }
                return _cachedPlainText;
            }
        }

        private void ClearCachedPlainText() => _cachedPlainText = null;

        [JsonPropertyName("IsRead")]
        public bool IsRead
        {
            get => _isRead;
            set
            {
                if (_isRead != value)
                {
                    _isRead = value;
                    OnPropertyChanged();
                }
            }
        }

        [JsonPropertyName("Author")]
        public string Author { get; set; } = string.Empty;

        [JsonIgnore]
        public FlowDirection FlowDirection => IsHebrew(Title) || IsHebrew(Content) || IsHebrew(Summary)
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;

        private bool IsHebrew(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            // Check for Hebrew characters (U+0590 to U+05FF)
            return text.Any(c => c >= 0x0590 && c <= 0x05FF);
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        private string StripHtml(string html)
        {
            if (string.IsNullOrWhiteSpace(html)) return string.Empty;
            try
            {
                var doc = new HtmlAgilityPack.HtmlDocument();
                doc.LoadHtml(html);
                return System.Net.WebUtility.HtmlDecode(doc.DocumentNode.InnerText);
            }
            catch { return html; }
        }
    }

    public class Feed : INotifyPropertyChanged
    {
        private string _title = string.Empty;
        private string _category = "General";
        private string _categoryColor = "#007ACC";
        private string? _iconPath;
        private bool _isNotificationEnabled = true;

        public string Title
        {
            get => _title;
            set { _title = value; OnPropertyChanged(); }
        }

        public string Url { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        public string Category
        {
            get => _category;
            set { _category = value; OnPropertyChanged(); }
        }

        public string CategoryColor
        {
            get => _categoryColor;
            set { _categoryColor = value; OnPropertyChanged(); }
        }

        public string? IconPath
        {
            get => _iconPath;
            set { _iconPath = value; OnPropertyChanged(); }
        }

        public DateTime LastUpdated { get; set; }

        public bool IsNotificationEnabled
        {
            get => _isNotificationEnabled;
            set { _isNotificationEnabled = value; OnPropertyChanged(); }
        }

        public List<Article> Articles { get; set; } = new List<Article>();

        [JsonIgnore]
        public int UnreadCount => Articles.Count(a => !a.IsRead);

        [JsonIgnore]
        public bool HasUnreadArticles => UnreadCount > 0;

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
            if (name == nameof(Articles)) OnPropertyChanged(nameof(UnreadCount));
        }

        public void NotifyUnreadCountChanged()
        {
            OnPropertyChanged(nameof(UnreadCount));
            OnPropertyChanged(nameof(HasUnreadArticles));
        }
    }
}
