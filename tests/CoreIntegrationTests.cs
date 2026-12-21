using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using HideTrayIconPlus;
using Microsoft.Win32;

internal static class CoreIntegrationTests
{
    private static int passed;
    private static void Assert(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: " + name);
        passed++;
        Console.WriteLine("PASS: " + name);
    }

    private static TrayItem Find(TrayManager manager, AppSettings settings, string fileName, bool hidden)
    {
        return manager.GetIcons(settings).FirstOrDefault(x => string.Equals(x.FileName, fileName, StringComparison.OrdinalIgnoreCase) && x.IsHidden == hidden);
    }

    public static int Main(string[] args)
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("HIDETRAYICONPLUS_VM_TESTS"), "I_UNDERSTAND_REAL_SYSTEM_CHANGES", StringComparison.Ordinal))
        {
            Console.WriteLine("REFUSED: 此旧版测试会修改真实 Run 启动项并隐藏／重启真实 Windows 安全中心图标。只能在一次性 Windows VM 中显式设置 HIDETRAYICONPLUS_VM_TESTS=I_UNDERSTAND_REAL_SYSTEM_CHANGES 后手动运行。普通验证请运行 build-tests.cmd 和 build-isolated-tests.cmd。");
            return 2;
        }
        string root = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "TrayPlusTests-" + Guid.NewGuid().ToString("N"));
        if (args.Length < 2) throw new Exception("TestTrayApp.exe path required");
        string testAppPath = args[1];
        string configDir = Path.Combine(root, "config");
        Directory.CreateDirectory(root);
        Process testProcess = null;
        object previousRun = null;
        try
        {
            SettingsStore store = new SettingsStore(configDir);
            AppSettings settings = store.Load();
            settings.StealthMode = true;
            settings.HotkeyKey = (int)System.Windows.Forms.Keys.J;
            store.Save(settings);
            AppSettings loaded = new SettingsStore(configDir).Load();
            Assert(loaded.StealthMode && loaded.HotkeyKey == (int)System.Windows.Forms.Keys.J, "settings round-trip");

            string resolved = TrayManager.ResolveKnownFolderPath(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\SecurityHealthSystray.exe");
            Assert(resolved.EndsWith(@"\System32\SecurityHealthSystray.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(resolved), "known-folder resolution");

            using (RegistryKey run = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                previousRun = run.GetValue("HideTrayIconPlus");
            AutoStartManager.Set(true, testAppPath);
            Assert(AutoStartManager.IsEnabled(), "auto-start enabled");
            AutoStartManager.Set(false, testAppPath);
            Assert(!AutoStartManager.IsEnabled(), "auto-start disabled");

            string shortcut = Path.Combine(root, "Recall.lnk");
            ShortcutManager.Create(testAppPath, shortcut);
            Assert(File.Exists(shortcut) && new FileInfo(shortcut).Length > 100, "recall shortcut creation");

            TrayManager manager = new TrayManager(store);
            TrayItem security = Find(manager, settings, "SecurityHealthSystray.exe", false);
            Assert(security != null && security.HasGuid && security.OwnerWindow != IntPtr.Zero, "locate live Windows Security icon");
            TrayOperationResult hideSecurity = manager.Hide(security);
            Assert(hideSecurity.Success, "hide Windows Security icon");
            settings.HiddenIcons.Add(security.ToHiddenIcon());
            store.Save(settings);
            Assert(Find(manager, settings, "SecurityHealthSystray.exe", false) == null, "Windows Security no longer active");
            Assert(Find(manager, settings, "SecurityHealthSystray.exe", true) != null, "Windows Security remains recoverable in hidden list");
            settings.HiddenIcons.Clear();
            store.Save(settings);
            TrayOperationResult showSecurity = manager.Show(security);
            Assert(showSecurity.Success, "restore Windows Security icon");

            testProcess = Process.Start(testAppPath);
            Thread.Sleep(2200);
            TrayItem sample = Find(manager, settings, "TestTrayApp.exe", false);
            Assert(sample != null && sample.OwnerWindow != IntPtr.Zero, "locate ordinary application tray icon");
            TrayOperationResult hideSample = manager.Hide(sample);
            Assert(hideSample.Success, "hide ordinary application tray icon");
            settings.HiddenIcons.Add(sample.ToHiddenIcon());
            store.Save(settings);
            manager.ApplyHidden(settings);
            Assert(Find(manager, settings, "TestTrayApp.exe", false) == null, "ordinary icon remains hidden after background pass");
            settings.HiddenIcons.Clear();
            store.Save(settings);
            TrayOperationResult showSample = manager.Show(sample);
            Assert(showSample.Success, "restore ordinary icon through TaskbarCreated");

            Console.WriteLine("ALL " + passed + " TESTS PASSED");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            return 1;
        }
        finally
        {
            try
            {
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (previousRun == null) run.DeleteValue("HideTrayIconPlus", false);
                    else run.SetValue("HideTrayIconPlus", previousRun);
                }
            }
            catch { }
            try { if (testProcess != null && !testProcess.HasExited) testProcess.Kill(); } catch { }
            try
            {
                TrayManager emergency = new TrayManager(new SettingsStore(configDir));
                AppSettings clean = new AppSettings();
                TrayItem security = emergency.GetIcons(clean).FirstOrDefault(x => x.IsWindowsSecurity);
                if (security == null)
                {
                    security = new TrayItem { ExecutablePath = @"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\SecurityHealthSystray.exe", HasGuid = true, IconGuid = new Guid("BA82E2DC-F405-47AD-B032-CF0FAA0E3933") };
                    emergency.Show(security);
                }
            }
            catch { }
        }
    }
}
