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
        private const string ShowEventName = "yRSS_ShowEvent";
        private Mutex? _mutex;
        private EventWaitHandle? _showEvent;

        protected override void OnStartup(StartupEventArgs e)
        {
            AppDomain.CurrentDomain.UnhandledException += (s, args) => LogFatalException(args.ExceptionObject as Exception);
            DispatcherUnhandledException += (s, args) => { LogFatalException(args.Exception); args.Handled = true; };
            TaskScheduler.UnobservedTaskException += (s, args) => { LogFatalException(args.Exception); args.SetObserved(); };

            _mutex = new Mutex(true, MutexName, out bool createdNew);

            if (!createdNew)
            {
                // Already running - signal the first instance
                try
                {
                    using (var showEvent = EventWaitHandle.OpenExisting(ShowEventName))
                    {
                        showEvent.Set();
                    }
                }
                catch { }
                Shutdown();
                return;
            }

            // First instance - create the event and start listening
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            ThreadPool.RegisterWaitForSingleObject(_showEvent, (state, timeout) =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (MainWindow is MainWindow mw)
                    {
                        mw.OnRequestShow();
                    }
                }));
            }, null, -1, false);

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
                }
            }
            