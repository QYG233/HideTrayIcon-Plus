using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace HideTrayIconPlus
{
    internal static class WpfProgram
    {
        private const string MutexName = @"Local\HideTrayIconPlus.SingleInstance";
        private const string EventName = @"Local\HideTrayIconPlus.ShowWindow";

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            SetProcessDPIAware();
            bool ownsMutex;
            using (Mutex mutex = new Mutex(true, MutexName, out ownsMutex))
            {
                if (!ownsMutex)
                {
                    try
                    {
                        using (EventWaitHandle existing = EventWaitHandle.OpenExisting(EventName)) existing.Set();
                    }
                    catch { }
                    return;
                }

                SettingsStore store = new SettingsStore();
                AppSettings settings = store.Load();
                bool background = Array.Exists(args, x => string.Equals(x, "--background", StringComparison.OrdinalIgnoreCase));
                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName))
                {
                    ShellWindow window = new ShellWindow(store, settings, background);
                    Thread listener = new Thread(() =>
                    {
                        while (true)
                        {
                            showEvent.WaitOne();
                            try { window.ShowMain(); }
                            catch { return; }
                        }
                    });
                    listener.IsBackground = true;
                    listener.Start();

                    Application app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose, MainWindow = window };
                    app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
                    {
                        store.Log("界面异常：" + e.Exception);
                        MessageBox.Show(window, e.Exception.Message, "HideTrayIcon Plus", MessageBoxButton.OK, MessageBoxImage.Error);
                        e.Handled = true;
                    };
                    app.Run(window);
                }
            }
        }
    }
}
