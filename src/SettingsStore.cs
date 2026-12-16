using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace HideTrayIconPlus
{
    public sealed class SettingsStore
    {
        private readonly string settingsPath;
        private readonly string logPath;

        public string DataDirectory { get; private set; }

        public SettingsStore() : this(null) { }

        public SettingsStore(string customDirectory)
        {
            DataDirectory = customDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HideTrayIcon Plus");
            Directory.CreateDirectory(DataDirectory);
            settingsPath = Path.Combine(DataDirectory, "settings.json");
            logPath = Path.Combine(DataDirectory, "app.log");
        }

        public AppSettings Load()
        {
            try
            {
                if (!File.Exists(settingsPath)) return new AppSettings();
                AppSettings settings = new JavaScriptSerializer().Deserialize<AppSettings>(File.ReadAllText(settingsPath, Encoding.UTF8));
                if (settings == null) return new AppSettings();
                if (settings.HiddenIcons == null) settings.HiddenIcons = new System.Collections.Generic.List<HiddenIcon>();
                return settings;
            }
            catch (Exception ex)
            {
                Log("设置读取失败：" + ex.Message);
                try
                {
                    if (File.Exists(settingsPath))
                        File.Copy(settingsPath, settingsPath + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
                }
                catch { }
                return new AppSettings();
            }
        }

        public void Save(AppSettings settings)
        {
            string temp = settingsPath + ".tmp";
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 4 * 1024 * 1024;
            File.WriteAllText(temp, serializer.Serialize(settings), new UTF8Encoding(false));
            if (File.Exists(settingsPath))
            {
                string backup = settingsPath + ".bak";
                File.Replace(temp, settingsPath, backup);
            }
            else File.Move(temp, settingsPath);
        }

        public void Log(string message)
        {
            try
            {
                if (File.Exists(logPath) && new FileInfo(logPath).Length > 1024 * 1024)
                    File.Move(logPath, logPath + ".old");
                File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + message + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }

    public static class AutoStartManager
    {
        private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "HideTrayIconPlus";

        public static void Set(bool enabled, string executablePath)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key == null) throw new InvalidOperationException("无法打开当前用户的启动项注册表。");
                if (enabled) key.SetValue(ValueName, "\"" + executablePath + "\" --background", RegistryValueKind.String);
                else key.DeleteValue(ValueName, false);
            }
        }

        public static bool IsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                return key != null && key.GetValue(ValueName) != null;
        }
    }

    public static class ShortcutManager
    {
        public static string Create(string executablePath, string shortcutPath)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("系统无法创建快捷方式。");
            dynamic shell = Activator.CreateInstance(shellType);
            try
            {
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = executablePath;
                shortcut.Arguments = "--show";
                shortcut.WorkingDirectory = Path.GetDirectoryName(executablePath);
                shortcut.IconLocation = executablePath + ",0";
                shortcut.Description = "唤回 HideTrayIcon Plus";
                shortcut.Save();
                return shortcutPath;
            }
            finally
            {
                if (System.Runtime.InteropServices.Marshal.IsComObject(shell))
                    System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
            }
        }

        public static string CreateDesktopShortcut(string executablePath)
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "HideTrayIcon Plus.lnk");
            return Create(executablePath, path);
        }
    }
}
