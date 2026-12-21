using System;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace HideTrayIconPlus
{
    internal static class WpfProgram
    {
        private const string DefaultMutexName = @"Local\HideTrayIconPlus.SingleInstance";
        private const string DefaultEventName = @"Local\HideTrayIconPlus.ShowWindow";

        private static string ArgumentValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    return args[i + 1];
                if (args[i].StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
                    return args[i].Substring(name.Length + 1);
            }
            return null;
        }

        private static string SafeInstanceId(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            if (value.Length > 64 || value.Any(c => !char.IsLetterOrDigit(c) && c != '-' && c != '_'))
                throw new ArgumentException("实例标识只能包含字母、数字、连字符和下划线，且不超过 64 个字符。");
            return value;
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            SetProcessDPIAware();
            string dataDirectory = ArgumentValue(args, "--data-dir");
            if (!string.IsNullOrWhiteSpace(dataDirectory)) dataDirectory = Path.GetFullPath(dataDirectory);
            string instanceId = SafeInstanceId(ArgumentValue(args, "--instance-id"));
            string mutexName = string.IsNullOrEmpty(instanceId) ? DefaultMutexName : @"Local\HideTrayIconPlus." + instanceId + ".SingleInstance";
            string eventName = string.IsNullOrEmpty(instanceId) ? DefaultEventName : @"Local\HideTrayIconPlus." + instanceId + ".ShowWindow";
            bool ownsMutex;
            using (Mutex mutex = new Mutex(true, mutexName, out ownsMutex))
            {
                if (!ownsMutex)
                {
                    try
                    {
                        using (EventWaitHandle existing = EventWaitHandle.OpenExisting(eventName)) existing.Set();
                    }
                    catch { }
                    return;
                }

                SettingsStore store = new SettingsStore(dataDirectory);
                AppSettings settings = store.Load();
                bool background = Array.Exists(args, x => string.Equals(x, "--background", StringComparison.OrdinalIgnoreCase));
                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName))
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
