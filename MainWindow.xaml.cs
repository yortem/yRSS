using System;
using System.ComponentModel;
using System.Windows;

namespace yRSS
{
    public partial class MainWindow : Window
    {
        private bool _canClose = false;

        public MainWindow()
        {
            InitializeComponent();
            this.Closing += MainWindow_Closing;
            this.Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is ViewModels.MainViewModel vm)
            {
                vm.RequestNotification += (title, message) =>
                {
                    MyNotifyIcon.ShowNotification(title, message);
                };
            }

            try
            {
                // We don't have direct names for the WebViews in XAML because they are in templates/grids,
                // but we can initialize the environment globally.
                await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"WebView2 Init Error: {ex.Message}");
            }
        }

        public void ForceClose()
        {
            _canClose = true;
            Application.Current.Shutdown();
        }

        private void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (!_canClose)
            {
                e.Cancel = true;
                this.Hide();
            }
        }
    }
}
