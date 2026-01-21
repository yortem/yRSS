using System.Windows;
using yRSS.Models;

namespace yRSS.Views
{
    public partial class SettingsWindow : Window
    {
        public AppSettings UpdatedSettings { get; private set; }

        public SettingsWindow(AppSettings currentSettings, FlowDirection currentFlowDirection)
        {
            InitializeComponent();
            this.FlowDirection = currentFlowDirection;
            
            // Set current values
            SetComboValue(LanguageCombo, currentSettings.Language);
            SetComboValue(ThemeCombo, currentSettings.Theme);
            SetComboValue(FontCombo, currentSettings.ReaderFontFamily);

            RtlCheckBox.IsChecked = currentSettings.IsRTL;
            StartMinimizedCheckBox.IsChecked = currentSettings.StartMinimized;
            NotificationsCheckBox.IsChecked = currentSettings.EnableNotifications;
            RefreshIntervalTextBox.Text = currentSettings.RefreshIntervalMinutes.ToString();
            RetentionTextBox.Text = currentSettings.RetentionDays.ToString();
            GlobalFontSizeTextBox.Text = currentSettings.GlobalFontSize.ToString();
            
            UpdatedSettings = new AppSettings
            {
                Language = currentSettings.Language,
                IsRTL = currentSettings.IsRTL,
                Theme = currentSettings.Theme,
                ReaderFontFamily = currentSettings.ReaderFontFamily,
                GlobalFontSize = currentSettings.GlobalFontSize,
                StartMinimized = currentSettings.StartMinimized,
                EnableNotifications = currentSettings.EnableNotifications,
                RefreshIntervalMinutes = currentSettings.RefreshIntervalMinutes,
                RetentionDays = currentSettings.RetentionDays
            };
        }

        private void SetComboValue(System.Windows.Controls.ComboBox combo, string value)
        {
            foreach (System.Windows.Controls.ComboBoxItem item in combo.Items)
            {
                if (item.Tag.ToString() == value)
                {
                    combo.SelectedItem = item;
                    break;
                }
            }
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            UpdatedSettings.Language = (LanguageCombo.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag.ToString() ?? "en";
            UpdatedSettings.Theme = (ThemeCombo.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag.ToString() ?? "Dark";
            UpdatedSettings.ReaderFontFamily = (FontCombo.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag.ToString() ?? "Open Sans";
            UpdatedSettings.IsRTL = RtlCheckBox.IsChecked ?? false;
            UpdatedSettings.StartMinimized = StartMinimizedCheckBox.IsChecked ?? false;
            UpdatedSettings.EnableNotifications = NotificationsCheckBox.IsChecked ?? true;

            if (int.TryParse(RefreshIntervalTextBox.Text, out int interval))
                UpdatedSettings.RefreshIntervalMinutes = interval;
            
            if (int.TryParse(RetentionTextBox.Text, out int retention))
                UpdatedSettings.RetentionDays = retention;

            if (double.TryParse(GlobalFontSizeTextBox.Text, out double globalSize))
                UpdatedSettings.GlobalFontSize = globalSize;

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
