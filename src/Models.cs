using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace HideTrayIconPlus
{
    public sealed class HiddenIcon
    {
        public string RegistryKey { get; set; }
        public string ExecutablePath { get; set; }
        public string ToolTip { get; set; }
        public uint Uid { get; set; }
        public string GuidText { get; set; }
        public bool HasGuid { get; set; }
        public int? OriginalPromoted { get; set; }

        public string Identity
        {
            get { return TrayIdentity.For(ExecutablePath, Uid, HasGuid ? GuidText : null); }
        }
    }

    public sealed class TrayItem
    {
        public string RegistryKey { get; set; }
        public string ExecutablePath { get; set; }
        public string ToolTip { get; set; }
        public uint Uid { get; set; }
        public Guid IconGuid { get; set; }
        public bool HasGuid { get; set; }
        public int? IsPromoted { get; set; }
        public bool IsRunning { get; set; }
        public bool IsHidden { get; set; }
        public int ShellState { get; set; }
        public IntPtr OwnerWindow { get; set; }
        public int ProcessId { get; set; }
        public Image IconImage { get; set; }

        public string Identity
        {
            get { return TrayIdentity.For(ExecutablePath, Uid, HasGuid ? IconGuid.ToString() : null); }
        }

        public string FileName
        {
            get
            {
                try { return Path.GetFileName(ExecutablePath ?? string.Empty); }
                catch { return ExecutablePath ?? string.Empty; }
            }
        }

        public string DisplayName
        {
            get
            {
                string tip = (ToolTip ?? string.Empty).Split('\r', '\n')[0].Trim();
                if (IsWindowsSecurity) return "Windows 安全中心";
                if (!string.IsNullOrWhiteSpace(tip)) return tip;
                return FileName;
            }
        }

        public string LocationText
        {
            get
            {
                if (IsHidden) return "已隐藏";
                if (IsPromoted == 1) return "任务栏常显";
                return "溢出菜单";
            }
        }

        public bool IsWindowsSecurity
        {
            get { return string.Equals(FileName, "SecurityHealthSystray.exe", StringComparison.OrdinalIgnoreCase); }
        }

        public HiddenIcon ToHiddenIcon()
        {
            return new HiddenIcon
            {
                RegistryKey = RegistryKey,
                ExecutablePath = ExecutablePath,
                ToolTip = ToolTip,
                Uid = Uid,
                GuidText = HasGuid ? IconGuid.ToString() : string.Empty,
                HasGuid = HasGuid,
                OriginalPromoted = IsPromoted
            };
        }

        public static TrayItem FromHidden(HiddenIcon hidden)
        {
            Guid guid;
            Guid.TryParse(hidden.GuidText, out guid);
            return new TrayItem
            {
                RegistryKey = hidden.RegistryKey,
                ExecutablePath = hidden.ExecutablePath,
                ToolTip = hidden.ToolTip,
                Uid = hidden.Uid,
                IconGuid = guid,
                HasGuid = hidden.HasGuid,
                IsPromoted = hidden.OriginalPromoted,
                IsHidden = true
            };
        }
    }

    public static class TrayIdentity
    {
        public static string For(string path, uint uid, string guid)
        {
            return (path ?? string.Empty).Trim().ToLowerInvariant() + "|" + uid + "|" +
                   (string.IsNullOrWhiteSpace(guid) ? string.Empty : Guid.Parse(guid).ToString("D"));
        }
    }

    public sealed class AppSettings
    {
        public bool AutoStart { get; set; }
        public bool StealthMode { get; set; }
        public bool StartInBackground { get; set; }
        public bool CloseToBackground { get; set; }
        public int HotkeyModifiers { get; set; }
        public int HotkeyKey { get; set; }
        public List<HiddenIcon> HiddenIcons { get; set; }

        public AppSettings()
        {
            CloseToBackground = true;
            HotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT;
            HotkeyKey = (int)System.Windows.Forms.Keys.H;
            HiddenIcons = new List<HiddenIcon>();
        }

        public HiddenIcon FindHidden(string identity)
        {
            return HiddenIcons.FirstOrDefault(x => string.Equals(x.Identity, identity, StringComparison.OrdinalIgnoreCase));
        }
    }
}
