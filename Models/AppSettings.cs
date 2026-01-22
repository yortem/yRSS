namespace yRSS.Models
{
    public class AppSettings
    {
        public string Language { get; set; } = "en";
        public bool IsRTL { get; set; } = true;
        public int RefreshIntervalMinutes { get; set; } = 30;
        public int RetentionDays { get; set; } = 30;
        public bool EnableNotifications { get; set; } = true;
        public bool StartMinimized { get; set; } = false;
        public string Theme { get; set; } = "Dark";
        public double SidebarWidth { get; set; } = 260;
        public double PostListWidth { get; set; } = 400;
        public double ReaderFontSize { get; set; } = 18;
        public string ReaderFontFamily { get; set; } = "Open Sans";
        public double GlobalFontSize { get; set; } = 14;
        public bool IsMaximized { get; set; } = false;
        public string LastView { get; set; } = "All";
        public List<string> CollapsedCategories { get; set; } = new List<string>();
    }
}
