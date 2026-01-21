using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using yRSS.Services;
using yRSS.ViewModels;

namespace yRSS
{
    public partial class App : Application
    {
        private const string MutexName = "yRSS_SingleInstance_Mutex";
        private Mutex? _mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            _mutex = new Mutex(true, MutexName, out bool createdNew);

            if (!createdNew)
            {
                // Already running
                BringExistingInstanceToFront();
                Shutdown();
                return;
            }

            base.OnStartup(e);

            var settingsService = new SettingsService();
            settingsService.LoadSettings();

            var discoveryService = new FeedDiscoveryService();
            var fullTextService = new FullTextService();
            var feedService = new FeedService(discoveryService);
            feedService.SetRetentionDays(settingsService.Settings.RetentionDays);
            
            var opmlService = new OpmlService();
            var vm = new MainViewModel(feedService, opmlService, settingsService, fullTextService);

            var window = new MainWindow();
            window.DataContext = vm;
            
            // Hook up RequestShow
            vm.RequestShow += () => 
            {
                window.Show();
                window.WindowState = WindowState.Normal;
                window.Activate();
            };

            vm.RequestExit += () =>
            {
                window.ForceClose();
            };

            if (!settingsService.Settings.StartMinimized)
            {
                window.Show();
            }
            else
            {
                // To start minimized to tray in WPF:
                window.WindowState = WindowState.Minimized;
                window.Hide();
            }
        }

        private void BringExistingInstanceToFront()
        {
            Process current = Process.GetCurrentProcess();
            foreach (Process process in Process.GetProcessesByName(current.ProcessName))
            {
                if (process.Id != current.Id)
                {
                    IntPtr handle = process.MainWindowHandle;
                    if (handle != IntPtr.Zero)
                    {
                        SetForegroundWindow(handle);
                        
                        // If minimized, restore
                        ShowWindow(handle, SW_RESTORE);
                    }
                    break;
                }
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private const int SW_RESTORE = 9;
    }
}