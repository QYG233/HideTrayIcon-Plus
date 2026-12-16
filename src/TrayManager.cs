using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace HideTrayIconPlus
{
    public sealed class TrayOperationResult
    {
        public bool Success { get; private set; }
        public string Message { get; private set; }

        public TrayOperationResult(bool success, string message)
        {
            Success = success;
            Message = message;
        }
    }

    public sealed class TrayManager
    {
        private const string NotifyKey = @"Control Panel\NotifyIconSettings";
        private readonly SettingsStore store;
        private readonly Dictionary<string, SuppressionState> suppressions = new Dictionary<string, SuppressionState>(StringComparer.OrdinalIgnoreCase);

        private sealed class SuppressionState
        {
            public TrayItem Item { get; set; }
            public DateTime NextDiscovery { get; set; }
        }

        public TrayManager(SettingsStore settingsStore)
        {
            store = settingsStore;
        }

        private sealed class ScanContext
        {
            public Dictionary<string, List<Process>> Processes { get; set; }
            public Dictionary<int, List<IntPtr>> Windows { get; set; }
        }

        public List<TrayItem> GetIcons(AppSettings settings)
        {
            ScanContext context = CreateScanContext();
            Dictionary<string, TrayItem> result = new Dictionary<string, TrayItem>(StringComparer.OrdinalIgnoreCase);
            string ownPath = Process.GetCurrentProcess().MainModule.FileName;

            using (RegistryKey root = Registry.CurrentUser.OpenSubKey(NotifyKey, false))
            {
                if (root != null)
                {
                    foreach (string subKeyName in root.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey key = root.OpenSubKey(subKeyName, false))
                            {
                                if (key == null) continue;
                                TrayItem item = ReadItem(key, subKeyName);
                                if (string.IsNullOrWhiteSpace(item.ExecutablePath)) continue;
                                if (string.Equals(NormalizePath(item.ExecutablePath), NormalizePath(ownPath), StringComparison.OrdinalIgnoreCase)) continue;
                                HiddenIcon hidden = settings.FindHidden(item.Identity);
                                item.IsHidden = hidden != null;
                                item.IsRunning = HasProcess(item, context);
                                if (!item.IsHidden && TryLocate(item, context))
                                {
                                    if (item.ShellState == 1) item.IsHidden = true;
                                    AddIconImage(item);
                                    result[item.Identity] = item;
                                }
                            }
                        }
                        catch (Exception ex) { store.Log("读取托盘项失败：" + ex.Message); }
                    }
                }
            }

            foreach (HiddenIcon hidden in settings.HiddenIcons)
            {
                if (!result.ContainsKey(hidden.Identity))
                {
                    TrayItem item = TrayItem.FromHidden(hidden);
                    item.IsRunning = HasProcess(item, context);
                    AddIconImage(item);
                    result[item.Identity] = item;
                }
            }

            DisposeContext(context);
            return result.Values.OrderByDescending(x => x.IsRunning)
                .ThenBy(x => x.IsHidden)
                .ThenBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static TrayItem ReadItem(RegistryKey key, string keyName)
        {
            TrayItem item = new TrayItem
            {
                RegistryKey = keyName,
                ExecutablePath = Convert.ToString(key.GetValue("ExecutablePath", string.Empty)),
                ToolTip = Convert.ToString(key.GetValue("InitialTooltip", string.Empty)),
                Uid = ReadUInt(key.GetValue("UID")),
                IsPromoted = ReadNullableInt(key.GetValue("IsPromoted"))
            };
            object guidValue = key.GetValue("IconGuid");
            byte[] guidBytes = guidValue as byte[];
            if (guidBytes != null && guidBytes.Length == 16)
            {
                item.IconGuid = new Guid(guidBytes);
                item.HasGuid = true;
            }
            else if (guidValue != null)
            {
                Guid guid;
                if (Guid.TryParse(Convert.ToString(guidValue), out guid))
                {
                    item.IconGuid = guid;
                    item.HasGuid = true;
                }
            }
            return item;
        }

        private static uint ReadUInt(object value)
        {
            if (value == null) return 0;
            try { return Convert.ToUInt32(value); }
            catch { return 0; }
        }

        private static int? ReadNullableInt(object value)
        {
            if (value == null) return null;
            try { return Convert.ToInt32(value); }
            catch { return null; }
        }

        private static ScanContext CreateScanContext()
        {
            ScanContext context = new ScanContext
            {
                Processes = new Dictionary<string, List<Process>>(StringComparer.OrdinalIgnoreCase),
                Windows = new Dictionary<int, List<IntPtr>>()
            };
            foreach (Process process in Process.GetProcesses())
            {
                List<Process> list;
                if (!context.Processes.TryGetValue(process.ProcessName, out list))
                {
                    list = new List<Process>();
                    context.Processes[process.ProcessName] = list;
                }
                list.Add(process);
            }
            NativeMethods.EnumWindows((hWnd, lParam) =>
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                AddWindow(context, (int)pid, hWnd);
                return true;
            }, IntPtr.Zero);
            return context;
        }

        private static void AddWindow(ScanContext context, int pid, IntPtr hWnd)
        {
            List<IntPtr> windows;
            if (!context.Windows.TryGetValue(pid, out windows))
            {
                windows = new List<IntPtr>();
                context.Windows[pid] = windows;
            }
            if (!windows.Contains(hWnd)) windows.Add(hWnd);
        }

        private static void DisposeContext(ScanContext context)
        {
            foreach (List<Process> processes in context.Processes.Values)
                foreach (Process process in processes)
                    try { process.Dispose(); } catch { }
        }

        private static string ProcessStem(string path)
        {
            try { return Path.GetFileNameWithoutExtension(path ?? string.Empty); }
            catch { return string.Empty; }
        }

        private static List<Process> MatchingProcesses(TrayItem item, ScanContext context)
        {
            List<Process> result;
            context.Processes.TryGetValue(ProcessStem(item.ExecutablePath), out result);
            return result ?? new List<Process>();
        }

        private static bool HasProcess(TrayItem item, ScanContext context)
        {
            return MatchingProcesses(item, context).Count > 0;
        }

        private static List<IntPtr> CandidateWindows(TrayItem item, ScanContext context)
        {
            List<IntPtr> result = new List<IntPtr>();
            foreach (Process process in MatchingProcesses(item, context))
            {
                List<IntPtr> windows;
                if (context.Windows.TryGetValue(process.Id, out windows)) result.AddRange(windows);
                try
                {
                    foreach (ProcessThread thread in process.Threads)
                    {
                        NativeMethods.EnumThreadWindows((uint)thread.Id, (hWnd, lParam) =>
                        {
                            if (!result.Contains(hWnd)) result.Add(hWnd);
                            AddWindow(context, process.Id, hWnd);
                            return true;
                        }, IntPtr.Zero);
                    }
                }
                catch { }
            }
            if (item.IsWindowsSecurity)
            {
                result = result.OrderByDescending(h =>
                {
                    var name = new System.Text.StringBuilder(128);
                    NativeMethods.GetClassName(h, name, name.Capacity);
                    return name.ToString() == "SecHealth Window Class";
                }).ToList();
            }
            return result;
        }

        private static bool UpdateShellState(TrayItem item)
        {
            item.ShellState = -1;
            if (item.OwnerWindow == IntPtr.Zero) return false;
            NativeMethods.NOTIFYICONIDENTIFIER identifier = NativeMethods.CreateIdentifier(item);
            NativeMethods.RECT rect;
            item.ShellState = NativeMethods.Shell_NotifyIconGetRect(ref identifier, out rect);
            return item.ShellState >= 0;
        }

        private static bool TryLocate(TrayItem item, ScanContext context)
        {
            if (UpdateShellState(item)) return true;
            item.OwnerWindow = IntPtr.Zero;
            item.ProcessId = 0;
            foreach (Process process in MatchingProcesses(item, context))
            {
                List<IntPtr> allWindows = CandidateWindows(item, context);
                foreach (IntPtr hWnd in allWindows)
                {
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                    if (pid != process.Id) continue;
                    item.OwnerWindow = hWnd;
                    if (UpdateShellState(item))
                    {
                        item.ProcessId = (int)pid;
                        item.IsRunning = true;
                        return true;
                    }
                }
            }
            item.OwnerWindow = IntPtr.Zero;
            return false;
        }

        public TrayOperationResult Hide(TrayItem item)
        {
            ScanContext context = CreateScanContext();
            try
            {
                if (!TryLocate(item, context))
                    return new TrayOperationResult(false, "没有找到托盘图标；应用可能尚未运行。");
                if (item.ShellState == 1)
                    return new TrayOperationResult(true, "“" + item.DisplayName + "”已经处于隐藏状态。");
                NativeMethods.NOTIFYICONDATA data = NativeMethods.CreateStateData(item, true);
                bool modified = NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
                Thread.Sleep(60);
                UpdateShellState(item);
                if (modified && item.ShellState == 1)
                {
                    store.Log("已通过系统隐藏状态隐藏：" + item.DisplayName + " (" + item.FileName + ")");
                    return new TrayOperationResult(true, "已隐藏“" + item.DisplayName + "”，不会删除图标。");
                }
                return new TrayOperationResult(false, "Windows 未能保持该图标的隐藏状态；后台记忆会继续尝试。");
            }
            catch (Exception ex)
            {
                store.Log("隐藏失败：" + ex);
                return new TrayOperationResult(false, "隐藏失败：" + ex.Message);
            }
            finally { DisposeContext(context); }
        }

        public TrayOperationResult Show(TrayItem item)
        {
            try
            {
                ScanContext locatedContext = CreateScanContext();
                try
                {
                    if (TryLocate(item, locatedContext))
                    {
                        NativeMethods.NOTIFYICONDATA data = NativeMethods.CreateStateData(item, false);
                        bool modified = NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
                        Thread.Sleep(60);
                        UpdateShellState(item);
                        if (modified && item.ShellState == 0)
                            return new TrayOperationResult(true, "已直接恢复“" + item.DisplayName + "”。");
                    }
                }
                finally { DisposeContext(locatedContext); }

                if (item.IsWindowsSecurity)
                {
                    foreach (Process process in Process.GetProcessesByName("SecurityHealthSystray"))
                    {
                        try { process.Kill(); process.WaitForExit(3000); }
                        catch (Exception ex) { store.Log("重启安全中心图标失败：" + ex.Message); }
                    }
                    Thread.Sleep(350);
                    string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                        "System32", "SecurityHealthSystray.exe");
                    Process.Start(exe);
                }
                else BroadcastTaskbarCreated();
                Thread.Sleep(1100);
                ScanContext context = CreateScanContext();
                try
                {
                    bool restored = TryLocate(item, context) && item.ShellState == 0;
                    return new TrayOperationResult(restored,
                        restored ? "已恢复“" + item.DisplayName + "”。"
                                 : "已通知应用重建图标。如果它仍未出现，请重启该应用；设置已解除隐藏。 ");
                }
                finally { DisposeContext(context); }
            }
            catch (Exception ex)
            {
                store.Log("恢复失败：" + ex);
                return new TrayOperationResult(false, "恢复失败：" + ex.Message);
            }
        }

        public static void BroadcastTaskbarCreated()
        {
            uint message = NativeMethods.RegisterWindowMessage("TaskbarCreated");
            IntPtr result;
            NativeMethods.SendMessageTimeout(new IntPtr(NativeMethods.HWND_BROADCAST), message,
                IntPtr.Zero, IntPtr.Zero, NativeMethods.SMTO_ABORTIFHUNG, 1500, out result);
        }

        public void ApplyHidden(AppSettings settings)
        {
            List<HiddenIcon> hiddenIcons = settings.HiddenIcons.ToList();
            HashSet<string> activeRules = new HashSet<string>(hiddenIcons.Select(x => x.Identity), StringComparer.OrdinalIgnoreCase);
            foreach (string key in suppressions.Keys.Where(x => !activeRules.Contains(x)).ToList()) suppressions.Remove(key);
            if (hiddenIcons.Count == 0) return;

            ScanContext context = null;
            try
            {
                foreach (HiddenIcon hidden in hiddenIcons)
                {
                    try
                    {
                        SuppressionState suppression;
                        if (!suppressions.TryGetValue(hidden.Identity, out suppression))
                        {
                            suppression = new SuppressionState { Item = TrayItem.FromHidden(hidden), NextDiscovery = DateTime.MinValue };
                            suppressions.Add(hidden.Identity, suppression);
                        }
                        TrayItem item = suppression.Item;
                        bool located = item.OwnerWindow != IntPtr.Zero && UpdateShellState(item);
                        if (!located)
                        {
                            if (DateTime.UtcNow < suppression.NextDiscovery) continue;
                            if (context == null) context = CreateScanContext();
                            located = TryLocate(item, context);
                            suppression.NextDiscovery = DateTime.UtcNow.AddSeconds(1);
                        }
                        if (located && item.ShellState == 0)
                        {
                            NativeMethods.NOTIFYICONDATA data = NativeMethods.CreateStateData(item, true);
                            NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
                        }
                    }
                    catch (Exception ex) { store.Log("后台应用隐藏规则失败：" + ex.Message); }
                }
            }
            finally { if (context != null) DisposeContext(context); }
        }

        public TrayOperationResult SetPromoted(TrayItem item, bool promoted)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(NotifyKey + @"\" + item.RegistryKey, true))
                {
                    if (key == null) return new TrayOperationResult(false, "找不到该图标的系统配置。");
                    key.SetValue("IsPromoted", promoted ? 1 : 0, RegistryValueKind.DWord);
                }
                item.IsPromoted = promoted ? 1 : 0;
                return new TrayOperationResult(true, promoted ? "已固定到任务栏。" : "已移至溢出菜单。");
            }
            catch (Exception ex) { return new TrayOperationResult(false, "设置失败：" + ex.Message); }
        }

        public static string ResolveKnownFolderPath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return rawPath;
            string expanded = Environment.ExpandEnvironmentVariables(rawPath);
            if (expanded[0] != '{') return expanded;
            int end = expanded.IndexOf('}');
            if (end < 0) return expanded;
            Guid folderId;
            if (!Guid.TryParse(expanded.Substring(0, end + 1), out folderId)) return expanded;
            IntPtr nativePath;
            int hr = NativeMethods.SHGetKnownFolderPath(ref folderId, 0, IntPtr.Zero, out nativePath);
            if (hr != 0 || nativePath == IntPtr.Zero) return expanded;
            try
            {
                string folder = Marshal.PtrToStringUni(nativePath);
                return folder + expanded.Substring(end + 1);
            }
            finally { Marshal.FreeCoTaskMem(nativePath); }
        }

        private static string NormalizePath(string path)
        {
            try { return Path.GetFullPath(ResolveKnownFolderPath(path)).TrimEnd('\\'); }
            catch { return ResolveKnownFolderPath(path); }
        }

        private static void AddIconImage(TrayItem item)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(NotifyKey + @"\" + item.RegistryKey, false))
                {
                    byte[] bytes = key == null ? null : key.GetValue("IconSnapshot") as byte[];
                    if (bytes != null && bytes.Length > 8)
                    {
                        using (MemoryStream stream = new MemoryStream(bytes))
                        using (Image image = Image.FromStream(stream))
                            item.IconImage = new Bitmap(image);
                        return;
                    }
                }
                string path = ResolveKnownFolderPath(item.ExecutablePath);
                if (File.Exists(path))
                {
                    using (Icon icon = Icon.ExtractAssociatedIcon(path))
                        if (icon != null) item.IconImage = icon.ToBitmap();
                }
            }
            catch { }
        }
    }
}
