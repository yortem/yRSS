using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace yRSS.Views
{
    public partial class AddFeedWindow : Window, INotifyPropertyChanged
    {
        private string _categoryColor = "#007ACC";
        public string FeedUrl { get; private set; } = string.Empty;
        public string Category { get; private set; } = "General";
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

        public AddFeedWindow(IEnumerable<string> existingCategories)
        {
            InitializeComponent();
            DataContext = this;
            UrlTextBox.Focus();
            CategoryComboBox.ItemsSource = existingCategories;
            ColorPickerControl.ItemsSource = PredefinedColors;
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
