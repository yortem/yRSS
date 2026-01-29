using System;
using System.ComponentModel;
using System.Threading.Tasks;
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
            this.StateChanged += MainWindow_StateChanged;

            this.DataContextChanged += (s, e) =>
            {
                if (DataContext is ViewModels.MainViewModel vm)
                {
                    vm.RequestNotification -= OnRequestNotification;
                    vm.RequestNotification += OnRequestNotification;

                    vm.RequestShow -= OnRequestShow;
                    vm.RequestShow += OnRequestShow;

                    vm.RequestExit -= OnRequestExit;
                    vm.RequestExit += OnRequestExit;
                }
            };
        }

        private void OnRequestNotification(string title, string message) => MyNotifyIcon.ShowNotification(title, message);

        internal void OnRequestShow()
        {
            if (this.Visibility != Visibility.Visible)
            {
                this.Show();
            }

            if (this.WindowState == WindowState.Minimized)
            {
                if (DataContext is ViewModels.MainViewModel vm)
                    this.WindowState = vm.IsMaximized ? WindowState.Maximized : WindowState.Normal;
                else
                    this.WindowState = WindowState.Normal;
            }

            this.Activate();
            this.Focus();

            var top = this.Topmost;
            this.Topmost = true;
            this.Topmost = top;
        }

        private async void OnRequestExit() => await this.ForceClose();

        private void MainWindow_StateChanged(object? sender, EventArgs e)
        {
            if (DataContext is ViewModels.MainViewModel vm)
            {
                if (this.WindowState != WindowState.Minimized)
                {
                    vm.IsMaximized = (this.WindowState == WindowState.Maximized);
                }
            }
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is ViewModels.MainViewModel vm)
            {
                if (vm.IsMaximized)
                {
                    this.WindowState = WindowState.Maximized;
                }
            }

            try
            {
                await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"WebView2 Init Error: {ex.Message}");
            }
        }

        public async Task ForceClose()
        {
            if (DataContext is ViewModels.MainViewModel vm)
            {
                await vm.SaveDataAsync();
            }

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
