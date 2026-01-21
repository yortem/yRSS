using System.Collections.Generic;
using System.Windows;
using yRSS.Models;

namespace yRSS.Views
{
    public partial class EditFeedWindow : Window
    {
        public string FeedTitle { get; private set; } = string.Empty;
        public string Category { get; private set; } = string.Empty;
        public string CategoryColor { get; private set; } = "#007ACC";

        public EditFeedWindow(Feed feed, IEnumerable<string> existingCategories)
        {
            InitializeComponent();
            TitleTextBox.Text = feed.Title;
            UrlTextBox.Text = feed.Url;
            CategoryComboBox.ItemsSource = existingCategories;
            CategoryComboBox.Text = feed.Category;
            ColorTextBox.Text = feed.CategoryColor;
            TitleTextBox.Focus();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            FeedTitle = TitleTextBox.Text;
            Category = CategoryComboBox.Text;
            CategoryColor = ColorTextBox.Text;
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}