using System;
using System.Diagnostics;
using System.IO;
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
            AppDomain.CurrentDomain.UnhandledException += (s, args) => LogFatalException(args.ExceptionObject as Exception);
            DispatcherUnhandledException += (s, args) => { LogFatalException(args.Exception); args.Handled = true; };
            TaskScheduler.UnobservedTaskException += (s, args) => { LogFatalException(args.Exception); args.SetObserved(); };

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

            var readStatusService = new ReadStatusService();
            var discoveryService = new FeedDiscoveryService();
            var fullTextService = new FullTextService();
            var feedService = new FeedService(discoveryService, readStatusService);
            feedService.SetRetentionDays(settingsService.Settings.RetentionDays);
            
            var opmlService = new OpmlService();
            var vm = new MainViewModel(feedService, opmlService, settingsService, fullTextService, readStatusService);

            var window = new MainWindow();
            window.DataContext = vm;

            if (settingsService.Settings.StartMinimized)
            {
                window.Hide();
            }
            else
            {
                window.Show();
            }
        }

        private void LogFatalException(Exception? ex)
        {
            if (ex == null) return;
            try
            {
                string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yRSS");
                Directory.CreateDirectory(appData);
                string logFile = Path.Combine(appData, "error.log");
                File.AppendAllText(logFile, $"{DateTime.Now}: {ex}\n\n");
            }
            catch { }
            MessageBox.Show($"A critical error occurred: {ex.Message}\n\nCheck %LOCALAPPDATA%\\yRSS\\error.log for details.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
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