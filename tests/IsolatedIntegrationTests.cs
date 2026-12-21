using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using HideTrayIconPlus;

internal static class CandidateIntegration
{
    private static readonly List<string> Checks = new List<string>();

    private static void Check(bool condition, string name)
    {
        string result = (condition ? "PASS: " : "FAIL: ") + name;
        Checks.Add(result);
        Console.WriteLine(result);
        if (!condition) throw new InvalidOperationException(result);
    }

    public static int Main(string[] args)
    {
        if (args.Length < 2) throw new ArgumentException("Usage: CandidateIntegration <test-app.exe> <output-directory>");
        string output = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(output);
        SettingsStore store = new SettingsStore(Path.Combine(output, "isolated-config"));
        AppSettings settings = new AppSettings();
        TrayManager manager = new TrayManager(store);
        Process process = null;
        TrayItem located = null;
        try
        {
            process = Process.Start(new ProcessStartInfo { FileName = Path.GetFullPath(args[0]), WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(args[0])) });
            Check(process != null && process.Id > 0, "isolated test process started with a known PID");
            for (int attempt = 0; attempt < 40 && located == null; attempt++)
            {
                Thread.Sleep(250);
                located = manager.Scan(settings).Items.FirstOrDefault(x => x.FileName.Equals("IsolatedTrayApp.exe", StringComparison.OrdinalIgnoreCase) && x.HasGuid && x.IconGuid == new Guid("5f2deee0-fead-4937-98aa-148a831a59d0"));
            }
            Check(located != null && located.IsLocated, "message-only GUID icon is discovered and located");
            Check(located != null && located.OwnerWindow == IntPtr.Zero, "GUID discovery does not require an owner window");
            Check(manager.Hide(located).Success, "native hide succeeds for the isolated icon");
            Check(located.ShellState == 1, "shell confirms hidden state");
            settings.HiddenIcons.Add(located.ToHiddenIcon());
            store.Save(settings);
            for (int i = 0; i < 20; i++)
            {
                manager.ApplyHidden(settings.Snapshot());
                Thread.Sleep(25);
            }
            Check(located.ShellState == 1, "repeated rule application keeps the icon hidden");

            TrayManager.BroadcastTaskbarCreated();
            Thread.Sleep(900);
            for (int i = 0; i < 10; i++)
            {
                manager.ApplyHidden(settings.Snapshot());
                Thread.Sleep(30);
            }
            TrayItem afterRestart = manager.Scan(settings).Items.First(x => x.HasGuid && x.IconGuid == located.IconGuid);
            Check(afterRestart.IsLocated && afterRestart.ShellState == 1, "TaskbarCreated recovery reapplies the isolated rule");

            settings.HiddenIcons.Clear();
            store.Save(settings);
            Check(manager.Show(located).Success, "native restore succeeds after removing the rule");
            manager.ApplyHidden(settings.Snapshot());
            Thread.Sleep(200);
            TrayItem restored = manager.Scan(settings).Items.First(x => x.HasGuid && x.IconGuid == located.IconGuid);
            Check(restored.IsLocated && restored.ShellState == 0, "restored icon is not hidden again by a stale rule");
            Check(store.Load().HiddenIcons.Count == 0, "restoration is persisted in the isolated settings file");
            string report = Path.Combine(output, "isolated-integration.json");
            File.WriteAllText(report, new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                { "CapturedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") },
                { "TestProcessId", process.Id },
                { "Checks", Checks },
                { "ProductionAppSettingsRead", false },
                { "ProductionProcessModified", false },
                { "Scope", "Synthetic message-only GUID tray icon only" }
            }), new UTF8Encoding(false));
            Console.WriteLine("ALL " + Checks.Count + " ISOLATED TRAY INTEGRATION CHECKS PASSED");
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(output, "isolated-integration-failure.txt"), ex.ToString(), Encoding.UTF8);
            Console.WriteLine(ex);
            return 1;
        }
        finally
        {
            settings.HiddenIcons.Clear();
            try { store.Save(settings); } catch { }
            if (located != null)
            {
                try
                {
                    if (located.IsHidden || located.ShellState == 1) manager.Show(located);
                    NativeMethods.NOTIFYICONDATA data = NativeMethods.CreateDeleteData(located);
                    NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
                }
                catch { }
            }
            if (process != null)
            {
                try { if (!process.HasExited) { process.Kill(); process.WaitForExit(3000); } }
                catch { }
                process.Dispose();
            }
        }
    }
}
