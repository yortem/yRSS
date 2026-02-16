using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;
using yRSS.Helpers;
using yRSS.Models;
using yRSS.Services;

namespace yRSS.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private readonly FeedService _feedService;
        private readonly OpmlService _opmlService;
        private readonly SettingsService _settingsService;
        private readonly FullTextService _fullTextService;
        private readonly ReadStatusService _readStatusService;

        public SettingsService SettingsService => _settingsService;

        private Feed? _selectedFeed;
        private string? _selectedCategory;
        private bool _isAllFeedsSelected = true;
        private bool _isUnreadOnly;
        private Article? _selectedArticle;
        private string _statusMessage = "Ready";
        private string _searchText = string.Empty;
        private int _currentPostLimit = 20;
        private bool _isRefreshing;
        private const int PostsPerPage = 20;
        private System.Timers.Timer _timer;
        private System.Timers.Timer _countdownTimer;
        private DateTime _nextRefreshTime;
        private string _nextRefreshCountdown = "Calculating...";
        private bool _isUnreadEmpty;

        public event Action? RequestShow;
        public event Action? RequestExit;
        public event Action<string, string>? RequestNotification;

        public bool IsRefreshing
        {
            get => _isRefreshing;
            set => SetProperty(ref _isRefreshing, value);
        }

        public ObservableCollection<Feed> Feeds { get; private set; } = new ObservableCollection<Feed>();
        public ObservableCollection<Article> DisplayedArticles { get; private set; } = new ObservableCollection<Article>();

        public int TotalUnreadCount => Feeds.Sum(f => f.UnreadCount);

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value))
                {
                    _currentPostLimit = PostsPerPage;
                    UpdateDisplayedArticles();
                }
            }
        }

        public int CurrentPostLimit
        {
            get => _currentPostLimit;
            set
            {
                if (SetProperty(ref _currentPostLimit, value))
                {
                    UpdateDisplayedArticles();
                }
            }
        }

        private bool _hasMorePosts;
        public bool HasMorePosts
        {
            get => _hasMorePosts;
            set => SetProperty(ref _hasMorePosts, value);
        }

        private bool _isWebViewMode;
        public bool IsWebViewMode
        {
            get => _isWebViewMode;
            set
            {
                if (SetProperty(ref _isWebViewMode, value))
                {
                    OnPropertyChanged(nameof(SafeArticleUri));
                }
            }
        }

        private bool _isVideoPlaying;
        public bool IsVideoPlaying
        {
            get => _isVideoPlaying;
            set
            {
                if (SetProperty(ref _isVideoPlaying, value))
                {
                    OnPropertyChanged(nameof(SafeYouTubeUri));
                }
            }
        }
        public string NextRefreshCountdown
        {
            get => _nextRefreshCountdown;
            private set => SetProperty(ref _nextRefreshCountdown, value);
        }

        public bool IsUnreadEmpty
        {
            get => _isUnreadEmpty;
            private set => SetProperty(ref _isUnreadEmpty, value);
        }

        public FlowDirection CurrentFlowDirection => _settingsService.Settings.IsRTL ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        public bool IsAllFeedsSelected
        {
            get => _isAllFeedsSelected;
            set
            {
                if (SetProperty(ref _isAllFeedsSelected, value))
                {
                    if (value)
                    {
                        _selectedFeed = null;
                        _selectedCategory = null;
                        _isUnreadOnly = false;
                        _currentPostLimit = PostsPerPage;
                        OnPropertyChanged(nameof(SelectedFeed));
                        OnPropertyChanged(nameof(SelectedCategory));
                        OnPropertyChanged(nameof(IsUnreadOnly));

                        _settingsService.Settings.LastView = "All";
                        _settingsService.SaveSettings();
                    }
                    OnPropertyChanged(nameof(SelectedHeaderTitle));
                    UpdateDisplayedArticles();
                }
            }
        }

        public bool IsUnreadOnly
        {
            get => _isUnreadOnly;
            set
            {
                if (SetProperty(ref _isUnreadOnly, value))
                {
                    if (value)
                    {
                        _selectedFeed = null;
                        _selectedCategory = null;
                        _isAllFeedsSelected = false;
                        _currentPostLimit = PostsPerPage;
                        OnPropertyChanged(nameof(SelectedFeed));
                        OnPropertyChanged(nameof(SelectedCategory));
                        OnPropertyChanged(nameof(IsAllFeedsSelected));

                        _settingsService.Settings.LastView = "Unread";
                        _settingsService.SaveSettings();
                    }
                    OnPropertyChanged(nameof(SelectedHeaderTitle));
                    UpdateDisplayedArticles();
                }
            }
        }

        public Feed? SelectedFeed
        {
            get => _selectedFeed;
            set
            {
                if (SetProperty(ref _selectedFeed, value))
                {
                    if (value != null)
                    {
                        _selectedCategory = null;
                        _isAllFeedsSelected = false;
                        _isUnreadOnly = false;
                        _currentPostLimit = PostsPerPage;
                        OnPropertyChanged(nameof(SelectedCategory));
                        OnPropertyChanged(nameof(IsAllFeedsSelected));
                        OnPropertyChanged(nameof(IsUnreadOnly));

                        _settingsService.Settings.LastView = $"Feed:{value.Url}";
                        _settingsService.SaveSettings();
                    }
                    OnPropertyChanged(nameof(SelectedHeaderTitle));
                    UpdateDisplayedArticles();
                }
            }
        }

        public string? SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                if (SetProperty(ref _selectedCategory, value))
                {
                    if (value != null)
                    {
                        _selectedFeed = null;
                        _isAllFeedsSelected = false;
                        _isUnreadOnly = false;
                        OnPropertyChanged(nameof(SelectedFeed));
                        OnPropertyChanged(nameof(IsAllFeedsSelected));
                        OnPropertyChanged(nameof(IsUnreadOnly));

                        _settingsService.Settings.LastView = $"Category:{value}";
                        _settingsService.SaveSettings();
                    }
                    OnPropertyChanged(nameof(SelectedHeaderTitle));
                    UpdateDisplayedArticles();
                }
            }
        }

        public string SelectedHeaderTitle
        {
            get
            {
                if (IsAllFeedsSelected) return "ALL FEEDS";
                if (IsUnreadOnly) return "UNREAD";
                if (SelectedFeed != null) return SelectedFeed.Title;
                if (!string.IsNullOrEmpty(SelectedCategory)) return SelectedCategory.ToUpper();
                return "ALL POSTS";
            }
        }

        public Article? SelectedArticle
        {
            get => _selectedArticle;
            set
            {
                if (SetProperty(ref _selectedArticle, value))
                {
                    IsWebViewMode = false;
                    IsVideoPlaying = false;
                    OnPropertyChanged(nameof(SelectedArticleUrl));
                    OnPropertyChanged(nameof(SafeYouTubeUri));
                    OnPropertyChanged(nameof(SafeArticleUri));
                    if (value != null && !value.IsRead)
                    {
                        _ = MarkSelectedAsReadAsync(value);
                    }
                }
            }
        }

        private async Task MarkSelectedAsReadAsync(Article article)
        {
            article.IsRead = true;
            _readStatusService.MarkAsRead(article.Id);
            _readStatusService.MarkAsRead(article.Url.Trim().TrimEnd('/').ToLowerInvariant());

            var feed = Feeds.FirstOrDefault(f => f.Articles.Contains(article));
            feed?.NotifyUnreadCountChanged();
            OnPropertyChanged(nameof(TotalUnreadCount));
            await _feedService.SaveFeedsAsync();
        }

        public Uri SafeYouTubeUri => (IsVideoPlaying && SelectedArticle?.IsYouTube == true) ? (SelectedArticle.YouTubeEmbedUri ?? new Uri("about:blank")) : new Uri("about:blank");

        public Uri SafeArticleUri => (IsWebViewMode && SelectedArticle != null) ? new Uri(SelectedArticle.Url) : new Uri("about:blank");

        public string SelectedArticleUrl => SelectedArticle?.Url ?? "about:blank";

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public double SidebarWidth
        {
            get => _settingsService.Settings.SidebarWidth;
            set
            {
                if (_settingsService.Settings.SidebarWidth != value)
                {
                    _settingsService.Settings.SidebarWidth = value;
                    OnPropertyChanged();
                    _settingsService.SaveSettings();
                }
            }
        }

        public double PostListWidth
        {
            get => _settingsService.Settings.PostListWidth;
            set
            {
                if (_settingsService.Settings.PostListWidth != value)
                {
                    _settingsService.Settings.PostListWidth = value;
                    OnPropertyChanged();
                    _settingsService.SaveSettings();
                }
            }
        }

        public double ReaderFontSize
        {
            get => _settingsService.Settings.ReaderFontSize;
            set
            {
                if (_settingsService.Settings.ReaderFontSize != value)
                {
                    _settingsService.Settings.ReaderFontSize = value;
                    OnPropertyChanged();
                    _settingsService.SaveSettings();
                }
            }
        }

        public string ReaderFontFamily
        {
            get => _settingsService.Settings.ReaderFontFamily;
            set
            {
                if (_settingsService.Settings.ReaderFontFamily != value)
                {
                    _settingsService.Settings.ReaderFontFamily = value;
                    OnPropertyChanged();
                    _settingsService.SaveSettings();
                }
            }
        }

        public double GlobalFontSize
        {
            get => _settingsService.Settings.GlobalFontSize;
            set
            {
                if (_settingsService.Settings.GlobalFontSize != value)
                {
                    _settingsService.Settings.GlobalFontSize = value;
                    OnPropertyChanged();
                    _settingsService.SaveSettings();
                }
            }
        }

        public bool IsMaximized
        {
            get => _settingsService.Settings.IsMaximized;
            set
            {
                if (_settingsService.Settings.IsMaximized != value)
                {
                    _settingsService.Settings.IsMaximized = value;
                    OnPropertyChanged();
                    _settingsService.SaveSettings();
                }
            }
        }

        public ICommand ImportOpmlCommand { get; }
        public ICommand ExportOpmlCommand { get; }
        public ICommand RefreshFeedsCommand { get; }
        public ICommand OpenReaderCommand { get; }
        public ICommand ExitCommand { get; }
        public ICommand AddFeedCommand { get; }
        public ICommand EditFeedCommand { get; }
        public ICommand DeleteFeedCommand { get; }
        public ICommand MarkAllReadCommand { get; }
        public ICommand RefreshSelectedFeedCommand { get; }
        public ICommand OpenSettingsCommand { get; }
        public ICommand OpenInBrowserCommand { get; }
        public ICommand CopyUrlCommand { get; }
        public ICommand SelectCategoryCommand { get; }
        public ICommand RefreshCategoryCommand { get; }
        public ICommand IncreaseFontSizeCommand { get; }
        public ICommand DecreaseFontSizeCommand { get; }
        public ICommand SelectAllFeedsCommand { get; }
        public ICommand SelectUnreadCommand { get; }
        public ICommand LoadMoreCommand { get; }
        public ICommand ToggleReadStatusCommand { get; }
        public ICommand MarkAllDisplayedAsReadCommand { get; }
        public ICommand ToggleCategoryCommand { get; }
        public ICommand ToggleWebViewCommand { get; }
        public ICommand LoadVideoCommand { get; }

        public MainViewModel(FeedService feedService, OpmlService opmlService, SettingsService settingsService, FullTextService fullTextService, ReadStatusService readStatusService)
        {
            _feedService = feedService;
            _opmlService = opmlService;
            _settingsService = settingsService;
            _fullTextService = fullTextService;
            _readStatusService = readStatusService;

            _feedService.NewArticlesFound += OnNewArticlesFound;
            _feedService.AllFeedsRefreshed += OnAllFeedsRefreshed;

            ImportOpmlCommand = new RelayCommand(async _ => await ImportOpml());
            ExportOpmlCommand = new RelayCommand(async _ => await ExportOpml());
            RefreshFeedsCommand = new RelayCommand(async _ => await RefreshFeeds());
            OpenReaderCommand = new RelayCommand(_ => RequestShow?.Invoke());
            ExitCommand = new RelayCommand(_ => RequestExit?.Invoke());
            AddFeedCommand = new RelayCommand(async _ => await AddFeed());
            EditFeedCommand = new RelayCommand(f => EditFeed(f as Feed));
            DeleteFeedCommand = new RelayCommand(async f => await DeleteFeed(f as Feed));
            MarkAllReadCommand = new RelayCommand(async _ => await MarkAllRead());
            RefreshSelectedFeedCommand = new RelayCommand(async _ => await RefreshSelectedFeed());
            OpenSettingsCommand = new RelayCommand(_ => OpenSettings());
            OpenInBrowserCommand = new RelayCommand(_ => OpenInBrowser());
            CopyUrlCommand = new RelayCommand(_ => CopyUrl());
            SelectCategoryCommand = new RelayCommand(c => SelectedCategory = c as string);
            RefreshCategoryCommand = new RelayCommand(async c => await RefreshCategory(c as string));
            IncreaseFontSizeCommand = new RelayCommand(_ => ReaderFontSize += 1);
            DecreaseFontSizeCommand = new RelayCommand(_ => { if (ReaderFontSize > 8) ReaderFontSize -= 1; });
            SelectAllFeedsCommand = new RelayCommand(_ => IsAllFeedsSelected = true);
            SelectUnreadCommand = new RelayCommand(_ => IsUnreadOnly = true);
            LoadMoreCommand = new RelayCommand(_ => CurrentPostLimit += PostsPerPage);
            ToggleReadStatusCommand = new RelayCommand(a => ToggleReadStatus(a as Article));
            MarkAllDisplayedAsReadCommand = new RelayCommand(async _ => await MarkAllRead());
            ToggleCategoryCommand = new RelayCommand(c => ToggleCategory(c as string));
            ToggleWebViewCommand = new RelayCommand(_ => IsWebViewMode = !IsWebViewMode);
            LoadVideoCommand = new RelayCommand(_ => IsVideoPlaying = true);

            _timer = new System.Timers.Timer(_settingsService.Settings.RefreshIntervalMinutes * 60 * 1000);
            _timer.AutoReset = true;
            _timer.Elapsed += async (s, e) => await RefreshFeeds(true);
            _timer.Start();

            _nextRefreshTime = DateTime.Now.AddMinutes(_settingsService.Settings.RefreshIntervalMinutes);
            _countdownTimer = new System.Timers.Timer(1000);
            _countdownTimer.Elapsed += (s, e) => UpdateCountdown();
            _countdownTimer.Start();

            _ = LoadDataAsync();
        }

        private void UpdateCountdown()
        {
            var remaining = _nextRefreshTime - DateTime.Now;
            if (remaining.TotalSeconds <= 0)
            {
                NextRefreshCountdown = "Refreshing...";
            }
            else
            {
                NextRefreshCountdown = $"Next refresh in: {remaining.Minutes:D2}:{remaining.Seconds:D2}";
            }
        }

        public bool IsCategoryExpanded(string category)
        {
            return !_settingsService.Settings.CollapsedCategories.Contains(category);
        }

        private void ToggleCategory(string? category)
        {
            if (string.IsNullOrEmpty(category)) return;
            if (_settingsService.Settings.CollapsedCategories.Contains(category))
                _settingsService.Settings.CollapsedCategories.Remove(category);
            else
                _settingsService.Settings.CollapsedCategories.Add(category);

            _settingsService.SaveSettings();
            OnPropertyChanged(nameof(SettingsService)); // Trigger refresh for MultiBinding
        }

        private void OnNewArticlesFound(Feed feed, int count)
        {
            if (!_settingsService.Settings.EnableNotifications) return;
            Application.Current.Dispatcher.Invoke(() =>
            {
                RequestNotification?.Invoke("New Articles", $"{count} new articles in {feed.Title}");
            });
        }

        private void OnAllFeedsRefreshed(int totalArticles, int totalFeeds)
        {
            OnPropertyChanged(nameof(TotalUnreadCount));
            if (!_settingsService.Settings.EnableNotifications) return;
            Application.Current.Dispatcher.Invoke(() =>
            {
                RequestNotification?.Invoke("Refresh Complete", $"Found {totalArticles} new articles across {totalFeeds} feeds.");
            });
        }

        public async Task SaveDataAsync()
        {
            await _feedService.SaveFeedsAsync();
        }

        private async Task RefreshCategory(string? category)
        {
            if (string.IsNullOrEmpty(category)) return;
            IsRefreshing = true;
            StatusMessage = $"Refreshing category {category}...";
            var feedsToRefresh = Feeds.Where(f => f.Category == category).ToList();
            var tasks = feedsToRefresh.Select(f => _feedService.RefreshFeedAsync(f, false));
            var results = await Task.WhenAll(tasks);
            await _feedService.SaveFeedsAsync();

            int newCount = results.Sum();
            if (newCount > 0)
            {
                OnNewArticlesFound(new Feed { Title = $"Category: {category}" }, newCount);
            }

            UpdateDisplayedArticles();
            IsRefreshing = false;
            StatusMessage = $"Category {category} updated.";
        }

        private void UpdateDisplayedArticles()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var previouslySelected = SelectedArticle;
                DisplayedArticles.Clear();
                IEnumerable<Article> allArticles;

                if (IsAllFeedsSelected)
                {
                    allArticles = Feeds.SelectMany(f => f.Articles);
                }
                else if (IsUnreadOnly)
                {
                    allArticles = Feeds.SelectMany(f => f.Articles).Where(a => !a.IsRead);
                }
                else if (SelectedFeed != null)
                {
                    allArticles = SelectedFeed.Articles;
                }
                else if (!string.IsNullOrEmpty(SelectedCategory))
                {
                    allArticles = Feeds.Where(f => f.Category == SelectedCategory)
                                    .SelectMany(f => f.Articles);
                }
                else
                {
                    HasMorePosts = false;
                    return;
                }

                var sorted = allArticles.OrderByDescending(a => a.PublishDate).ToList();

                if (!string.IsNullOrWhiteSpace(SearchText))
                {
                    sorted = sorted.Where(a =>
                        a.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                        a.PlainTextContent.Contains(SearchText, StringComparison.OrdinalIgnoreCase)).ToList();
                }

                var paged = sorted.Take(CurrentPostLimit).ToList();

                HasMorePosts = sorted.Count > CurrentPostLimit;

                foreach (var article in paged)
                {
                    if (string.IsNullOrEmpty(article.FeedTitle))
                    {
                        var feed = Feeds.FirstOrDefault(f => f.Articles.Contains(article));
                        if (feed != null)
                        {
                            article.FeedTitle = feed.Title;
                            article.FeedIconPath = feed.IconPath;
                            article.CategoryColor = feed.CategoryColor;
                        }
                    }
                    else if (string.IsNullOrEmpty(article.CategoryColor))
                    {
                        var feed = Feeds.FirstOrDefault(f => f.Articles.Contains(article));
                        if (feed != null) article.CategoryColor = feed.CategoryColor;
                    }
                    DisplayedArticles.Add(article);
                }

                // Restore selection if possible, otherwise keep it null to avoid auto-marking as read
                if (previouslySelected != null && DisplayedArticles.Contains(previouslySelected))
                {
                    SelectedArticle = previouslySelected;
                }

                IsUnreadEmpty = IsUnreadOnly && DisplayedArticles.Count == 0;
            });
        }

        private async Task AddFeed()
        {
            var categories = Feeds.Select(f => f.Category).Distinct().OrderBy(c => c).ToList();
            var window = new Views.AddFeedWindow(categories);
            window.Owner = Application.Current.MainWindow;
            if (window.ShowDialog() == true)
            {
                string url = window.FeedUrl;
                string category = window.Category;
                string color = window.CategoryColor;
                if (!string.IsNullOrWhiteSpace(url))
                {
                    StatusMessage = "Adding feed...";
                    bool success = await _feedService.AddFeedFromUrlAsync(url, category, color);
                    if (success)
                    {
                        StatusMessage = "Feed added successfully.";
                        RefreshFeedsList();
                    }
                    else
                    {
                        StatusMessage = "Failed to add feed. Check URL.";
                        MessageBox.Show("Could not discover a valid RSS/Atom feed from the provided URL.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private async void EditFeed(Feed? feed)
        {
            if (feed == null) return;
            var categories = Feeds.Select(f => f.Category).Distinct().OrderBy(c => c).ToList();
            var window = new Views.EditFeedWindow(feed, categories);
            window.Owner = Application.Current.MainWindow;
            if (window.ShowDialog() == true)
            {
                feed.Title = window.FeedTitle;
                feed.Category = window.Category;
                feed.CategoryColor = window.CategoryColor;

                // Update CategoryColor for all articles in this feed
                foreach (var article in feed.Articles)
                {
                    article.CategoryColor = feed.CategoryColor;
                }

                await _feedService.SaveFeedsAsync();
                RefreshFeedsList();
                UpdateDisplayedArticles();
            }
        }

        private async Task MarkAllRead()
        {
            IEnumerable<Article> articlesToMark;

            if (IsAllFeedsSelected || IsUnreadOnly)
            {
                articlesToMark = Feeds.SelectMany(f => f.Articles).Where(a => !a.IsRead).ToList();
            }
            else if (SelectedFeed != null)
            {
                articlesToMark = SelectedFeed.Articles.Where(a => !a.IsRead).ToList();
            }
            else if (!string.IsNullOrEmpty(SelectedCategory))
            {
                articlesToMark = Feeds.Where(f => f.Category == SelectedCategory)
                                     .SelectMany(f => f.Articles)
                                     .Where(a => !a.IsRead).ToList();
            }
            else
            {
                return;
            }

            foreach (var article in articlesToMark)
            {
                article.IsRead = true;
                _readStatusService.MarkAsRead(article.Id);
                _readStatusService.MarkAsRead(article.Url.Trim().TrimEnd('/').ToLowerInvariant());
            }

            foreach (var feed in Feeds) feed.NotifyUnreadCountChanged();
            OnPropertyChanged(nameof(TotalUnreadCount));
            UpdateDisplayedArticles();
            await _feedService.SaveFeedsAsync();
        }

        private async Task RefreshSelectedFeed()
        {
            IsRefreshing = true;
            if (SelectedFeed != null)
            {
                StatusMessage = $"Refreshing {SelectedFeed.Title}...";
                await _feedService.RefreshFeedAsync(SelectedFeed);
            }
            else if (IsAllFeedsSelected)
            {
                await RefreshFeeds();
            }
            else if (!string.IsNullOrEmpty(SelectedCategory))
            {
                await RefreshCategory(SelectedCategory);
            }
            UpdateDisplayedArticles();
            IsRefreshing = false;
            StatusMessage = "Update complete.";
        }

        private async Task DeleteFeed(Feed? feed)
        {
            if (feed == null) return;
            var result = MessageBox.Show($"Are you sure you want to delete '{feed.Title}'?", "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                _feedService.RemoveFeed(feed);
                await _feedService.SaveFeedsAsync();
                RefreshFeedsList();
                if (SelectedFeed == feed) SelectedArticle = null; // Corrected to SelectedArticle
            }
        }

        private void RefreshFeedsList()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                Feeds.Clear();
                foreach (var feed in _feedService.Feeds)
                {
                    Feeds.Add(feed);
                }
                OnPropertyChanged(nameof(TotalUnreadCount));
                var view = CollectionViewSource.GetDefaultView(Feeds);
                view?.Refresh();
            });
        }

        private async Task LoadDataAsync()
        {
            StatusMessage = "Loading feeds...";
            await _feedService.LoadFeedsAsync();
            RefreshFeedsList();

            // Restore last view
            var lastView = _settingsService.Settings.LastView;
            if (lastView == "Unread")
            {
                IsUnreadOnly = true;
            }
            else if (lastView.StartsWith("Feed:"))
            {
                var url = lastView.Substring(5);
                SelectedFeed = Feeds.FirstOrDefault(f => f.Url == url);
            }
            else if (lastView.StartsWith("Category:"))
            {
                SelectedCategory = lastView.Substring(9);
            }
            else
            {
                IsAllFeedsSelected = true;
            }

            UpdateDisplayedArticles();
            StatusMessage = $"Loaded {Feeds.Count} feeds.";

            // Auto-refresh on launch (silent) - Await it so state is consistent
            await RefreshFeeds(true);
        }

        private void OpenInBrowser()
        {
            if (SelectedArticle != null && !string.IsNullOrEmpty(SelectedArticle.Url))
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = SelectedArticle.Url,
                        UseShellExecute = true
                    });
                }
                catch { }
            }
        }

        private void CopyUrl()
        {
            if (SelectedArticle != null && !string.IsNullOrEmpty(SelectedArticle.Url))
            {
                try
                {
                    Clipboard.SetText(SelectedArticle.Url);
                    StatusMessage = "URL copied to clipboard.";
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Clipboard error: {ex.Message}");
                }
            }
        }

        private void OpenSettings()
        {
            var window = new Views.SettingsWindow(_settingsService.Settings, CurrentFlowDirection);
            window.Owner = Application.Current.MainWindow;
            if (window.ShowDialog() == true)
            {
                var s = _settingsService.Settings;
                s.Language = window.UpdatedSettings.Language;
                s.IsRTL = window.UpdatedSettings.IsRTL;
                s.Theme = window.UpdatedSettings.Theme;
                s.ReaderFontFamily = window.UpdatedSettings.ReaderFontFamily;
                s.GlobalFontSize = window.UpdatedSettings.GlobalFontSize;
                s.RefreshIntervalMinutes = window.UpdatedSettings.RefreshIntervalMinutes;
                s.RetentionDays = window.UpdatedSettings.RetentionDays;
                s.EnableNotifications = window.UpdatedSettings.EnableNotifications;
                s.StartMinimized = window.UpdatedSettings.StartMinimized;

                _settingsService.SaveSettings();
                _timer.Interval = s.RefreshIntervalMinutes * 60 * 1000;
                _nextRefreshTime = DateTime.Now.AddMinutes(s.RefreshIntervalMinutes);
                _feedService.SetRetentionDays(s.RetentionDays);

                OnPropertyChanged(nameof(CurrentFlowDirection));
                OnPropertyChanged(nameof(ReaderFontFamily));
                OnPropertyChanged(nameof(GlobalFontSize));
                StatusMessage = "Settings updated.";
            }
        }

        private async Task ImportOpml()
        {
            var openFileDialog = new OpenFileDialog { Filter = "OPML Files (*.opml)|*.opml|XML Files (*.xml)|*.xml|All Files (*.*)|*.*" };
            if (openFileDialog.ShowDialog() == true)
            {
                StatusMessage = "Importing OPML...";
                var importedFeeds = await _opmlService.ImportOpmlAsync(openFileDialog.FileName);
                _feedService.AddFeeds(importedFeeds);
                await _feedService.SaveFeedsAsync();
                RefreshFeedsList();
                StatusMessage = $"Imported {importedFeeds.Count} feeds.";
            }
        }

        private async Task ExportOpml()
        {
            var saveFileDialog = new SaveFileDialog { Filter = "OPML Files (*.opml)|*.opml", FileName = "feeds_export.opml" };
            if (saveFileDialog.ShowDialog() == true)
            {
                StatusMessage = "Exporting OPML...";
                await _opmlService.ExportOpmlAsync(saveFileDialog.FileName, Feeds);
                StatusMessage = "Export complete.";
            }
        }

        public async Task RefreshFeeds(bool silent = false)
        {
            try
            {
                IsRefreshing = true;
                StatusMessage = "Refreshing feeds...";
                // We pass silent: false to RefreshAllFeedsAsync so that the summary notification 
                // is triggered even if this was a background (timer) refresh.
                await _feedService.RefreshAllFeedsAsync(false);
                _nextRefreshTime = DateTime.Now.AddMinutes(_settingsService.Settings.RefreshIntervalMinutes);
                UpdateDisplayedArticles();
                StatusMessage = "Feeds updated.";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Auto-refresh error: {ex.Message}");
                _nextRefreshTime = DateTime.Now.AddMinutes(_settingsService.Settings.RefreshIntervalMinutes);
                StatusMessage = "Refresh failed.";
            }
            finally
            {
                IsRefreshing = false;
            }
        }

        private async void ToggleReadStatus(Article? article)
        {
            if (article == null) return;
            article.IsRead = !article.IsRead;

            string normalizedUrl = article.Url.Trim().TrimEnd('/').ToLowerInvariant();
            if (article.IsRead)
            {
                _readStatusService.MarkAsRead(article.Id);
                _readStatusService.MarkAsRead(normalizedUrl);
            }
            else
            {
                _readStatusService.MarkAsUnread(article.Id);
                _readStatusService.MarkAsUnread(normalizedUrl);
            }

            var feed = Feeds.FirstOrDefault(f => f.Articles.Contains(article));
            feed?.NotifyUnreadCountChanged();
            OnPropertyChanged(nameof(TotalUnreadCount));

            await _feedService.SaveFeedsAsync();
            RefreshFeedsList();
        }
    }
}
