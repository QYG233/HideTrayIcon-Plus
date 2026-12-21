using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using HideTrayIconPlus;

internal static class SaveRollbackSmoke
{
    private static Process testProcess;
    private static ShellWindow window;
    private static TrayItem target;
    private static string output;
    private static readonly List<string> Checks = new List<string>();

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length < 2) throw new ArgumentException("Usage: SaveRollbackSmoke <test-app.exe> <output-directory>");
        output = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(output);
        string config = Path.Combine(output, "rollback-config");
        Directory.CreateDirectory(Path.Combine(config, "settings.json.tmp"));
        SettingsStore store = new SettingsStore(config);
        window = new ShellWindow(store, new AppSettings(), false);
        Application app = new Application { MainWindow = window, ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            Finish(1, e.Exception.ToString());
        };
        window.Loaded += async delegate { await Run(args[0]); };
        app.Run(window);
        return 0;
    }

    private static async Task Run(string executable)
    {
        try
        {
            testProcess = Process.Start(executable);
            for (int i = 0; i < 40 && target == null; i++)
            {
                await Task.Delay(250);
                target = new TrayManager(new SettingsStore(Path.Combine(output, "scan-config"))).Scan(new AppSettings()).Items.FirstOrDefault(x => x.HasGuid && x.IconGuid == new Guid("5f2deee0-fead-4937-98aa-148a831a59d0"));
            }
            if (target == null || !target.IsLocated) throw new InvalidOperationException("Synthetic icon not located");
            MethodInfo hide = typeof(ShellWindow).GetMethod("HideItems", BindingFlags.Instance | BindingFlags.NonPublic);
            await (Task)hide.Invoke(window, new object[] { new[] { target } });
            FieldInfo settingField = typeof(ShellWindow).GetField("settings", BindingFlags.Instance | BindingFlags.NonPublic);
            AppSettings settings = (AppSettings)settingField.GetValue(window);
            Check(target.ShellState == 0, "failed rule save rolls back the real test icon");
            Check(settings.HiddenIcons.Count == 0, "failed rule save leaves no in-memory hidden rule");
            FieldInfo statusField = typeof(ShellWindow).GetField("statusText", BindingFlags.Instance | BindingFlags.NonPublic);
            string status = ((System.Windows.Controls.TextBlock)statusField.GetValue(window)).Text;
            Check(status.Contains("已回滚 1 项") && status.Contains("0 项回滚失败"), "UI reports the rollback result without a false save success");
            File.WriteAllText(Path.Combine(output, "save-rollback.json"), new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                { "CapturedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") },
                { "TestProcessId", testProcess.Id },
                { "Checks", Checks },
                { "Scope", "Synthetic GUID icon and blocked isolated settings file only" }
            }), new UTF8Encoding(false));
            Finish(0, string.Join(Environment.NewLine, Checks));
        }
        catch (Exception ex) { Finish(1, ex.ToString()); }
    }

    private static void Check(bool condition, string text)
    {
        Checks.Add((condition ? "PASS: " : "FAIL: ") + text);
        if (!condition) throw new InvalidOperationException(text);
    }

    private static void Finish(int exitCode, string message)
    {
        try
        {
            if (target != null)
            {
                if (target.ShellState == 1) new TrayManager(new SettingsStore(Path.Combine(output, "cleanup-config"))).Show(target);
                NativeMethods.NOTIFYICONDATA data = NativeMethods.CreateDeleteData(target);
                NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
            }
            if (testProcess != null && !testProcess.HasExited) { testProcess.Kill(); testProcess.WaitForExit(3000); }
        }
        catch { }
        File.WriteAllText(Path.Combine(output, "save-rollback-result.txt"), message, Encoding.UTF8);
        Console.WriteLine(message);
        Environment.Exit(exitCode);
    }
}
