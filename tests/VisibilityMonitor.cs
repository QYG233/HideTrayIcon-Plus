using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using HideTrayIconPlus;

internal static class VisibilityMonitor
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length < 3) throw new ArgumentException("Usage: VisibilityMonitor.exe <config-dir> <file-name> <milliseconds>");
        TrayManager manager = new TrayManager(new SettingsStore(Path.GetFullPath(args[0])));
        TrayItem item = manager.GetIcons(new AppSettings()).FirstOrDefault(x => string.Equals(x.FileName, args[1], StringComparison.OrdinalIgnoreCase));
        if (item == null || item.OwnerWindow == IntPtr.Zero) throw new Exception("Icon not found for monitoring");
        int duration = int.Parse(args[2]);
        Stopwatch elapsed = Stopwatch.StartNew();
        TimeSpan currentVisible = TimeSpan.Zero;
        TimeSpan maximumVisible = TimeSpan.Zero;
        TimeSpan last = elapsed.Elapsed;
        int visibleSamples = 0;
        int hiddenSamples = 0;
        int visibleTransitions = 0;
        bool wasVisible = false;
        while (elapsed.ElapsedMilliseconds < duration)
        {
            NativeMethods.NOTIFYICONIDENTIFIER identifier = NativeMethods.CreateIdentifier(item);
            NativeMethods.RECT rect;
            int state = NativeMethods.Shell_NotifyIconGetRect(ref identifier, out rect);
            TimeSpan now = elapsed.Elapsed;
            TimeSpan delta = now - last;
            last = now;
            bool visible = state == 0;
            if (visible)
            {
                visibleSamples++;
                currentVisible += delta;
                if (!wasVisible) visibleTransitions++;
            }
            else
            {
                hiddenSamples++;
                if (currentVisible > maximumVisible) maximumVisible = currentVisible;
                currentVisible = TimeSpan.Zero;
            }
            wasVisible = visible;
            Thread.Sleep(5);
        }
        if (currentVisible > maximumVisible) maximumVisible = currentVisible;
        Console.WriteLine("MAX_VISIBLE_MS=" + (long)maximumVisible.TotalMilliseconds);
        Console.WriteLine("VISIBLE_SAMPLES=" + visibleSamples);
        Console.WriteLine("HIDDEN_SAMPLES=" + hiddenSamples);
        Console.WriteLine("VISIBLE_TRANSITIONS=" + visibleTransitions);
        return maximumVisible.TotalMilliseconds <= 200 ? 0 : 2;
    }
}
