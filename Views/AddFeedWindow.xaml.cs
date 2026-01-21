using System.Collections.Generic;
using System.Windows;

namespace yRSS.Views
{
    public partial class AddFeedWindow : Window
    {
        public string FeedUrl { get; private set; } = string.Empty;
        public string Category { get; private set; } = "General";

        public AddFeedWindow(IEnumerable<string> existingCategories)
        {
            InitializeComponent();
            UrlTextBox.Focus();
            CategoryComboBox.ItemsSource = existingCategories;
        }

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            FeedUrl = UrlTextBox.Text;
            Category = string.IsNullOrWhiteSpace(CategoryComboBox.Text) ? "General" : CategoryComboBox.Text;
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
