using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using yRSS.Models;

namespace yRSS.Views
{
    public partial class EditFeedWindow : Window, INotifyPropertyChanged
    {
        private string _categoryColor = "#007ACC";
        public string FeedTitle { get; private set; } = string.Empty;
        public string Category { get; private set; } = string.Empty;
        public string CategoryColor 
        { 
            get => _categoryColor; 
            private set { _categoryColor = value; OnPropertyChanged(); } 
        }

        public List<string> PredefinedColors { get; } = new List<string>
        {
            "#00A0FF", "#007ACC", "#512BD4", "#6200EE", "#BB86FC",
            "#03DAC6", "#00C853", "#4CAF50", "#8BC34A", "#CDDC39",
            "#FFEB3B", "#FFC107", "#FF9800", "#FF5722", "#F44336",
            "#E91E63", "#9C27B0", "#673AB7", "#3F51B5", "#2196F3",
            "#00BCD4", "#009688", "#795548", "#9E9E9E", "#607D8B"
        };

        public EditFeedWindow(Feed feed, IEnumerable<string> existingCategories)
        {
            InitializeComponent();
            DataContext = this;
            TitleTextBox.Text = feed.Title;
            UrlTextBox.Text = feed.Url;
            CategoryComboBox.ItemsSource = existingCategories;
            CategoryComboBox.Text = feed.Category;
            CategoryColor = feed.CategoryColor;
            ColorPickerControl.ItemsSource = PredefinedColors;
            TitleTextBox.Focus();
        }

        private void ColorButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is string color)
            {
                CategoryColor = color;
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            FeedTitle = TitleTextBox.Text;
            Category = CategoryComboBox.Text;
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