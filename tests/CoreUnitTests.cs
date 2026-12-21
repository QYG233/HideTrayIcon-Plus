using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using HideTrayIconPlus;

internal static class CoreUnitTests
{
    private static int passed;

    private static void Assert(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: " + name);
        passed++;
        Console.WriteLine("PASS: " + name);
    }

    private static async Task TestLatestOnlyRunner()
    {
        LatestOnlyRunner runner = new LatestOnlyRunner();
        TaskCompletionSource<bool> firstStarted = new TaskCompletionSource<bool>();
        TaskCompletionSource<bool> releaseFirst = new TaskCompletionSource<bool>();
        Task<LatestOnlyResult<string>> first = runner.Run(async delegate
        {
            firstStarted.SetResult(true);
            await releaseFirst.Task;
            return "old";
        });
        await firstStarted.Task;
        Task<LatestOnlyResult<string>> second = runner.Run(() => Task.FromResult("new"));
        releaseFirst.SetResult(true);
        LatestOnlyResult<string> oldResult = await first;
        LatestOnlyResult<string> newResult = await second;
        Assert(!oldResult.IsCurrent && newResult.IsCurrent && newResult.Value == "new", "latest refresh wins and stale result is discarded");

        LatestOnlyRunner mergeRunner = new LatestOnlyRunner();
        TaskCompletionSource<bool> mergeStarted = new TaskCompletionSource<bool>();
        TaskCompletionSource<bool> mergeRelease = new TaskCompletionSource<bool>();
        int executions = 0;
        Task<LatestOnlyResult<int>> running = mergeRunner.Run(async delegate
        {
            executions++;
            mergeStarted.SetResult(true);
            await mergeRelease.Task;
            return executions;
        });
        await mergeStarted.Task;
        Task<LatestOnlyResult<int>> skipped = mergeRunner.Run(delegate { executions++; return Task.FromResult(executions); });
        Task<LatestOnlyResult<int>> latest = mergeRunner.Run(delegate { executions++; return Task.FromResult(executions); });
        mergeRelease.SetResult(true);
        await running;
        await skipped;
        LatestOnlyResult<int> latestResult = await latest;
        Assert(executions == 2 && latestResult.IsCurrent && latestResult.Value == 2, "intermediate refresh is coalesced without dropping trailing request");
    }

    public static int Main()
    {
        try
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string known = @"{F38BF404-1D43-42F2-9305-67DE0B28FC23}\explorer.exe";
            Assert(TrayIdentity.NormalizePath(known) == TrayIdentity.NormalizePath(Path.Combine(windows, "explorer.exe")), "known-folder and absolute paths share rule identity");
            Assert(TrayIdentity.For(known, 0, null) == TrayIdentity.For(Path.Combine(windows, ".", "explorer.exe"), 0, null), "path normalization removes relative segments");
            Guid firstGuid = Guid.NewGuid();
            Guid secondGuid = Guid.NewGuid();
            Assert(TrayIdentity.For("app.exe", 1, firstGuid.ToString()) == TrayIdentity.For("app.exe", 99, firstGuid.ToString()), "GUID rule identity ignores legacy UID");
            Assert(TrayIdentity.For("app.exe", 1, firstGuid.ToString()) != TrayIdentity.For("app.exe", 1, secondGuid.ToString()), "different GUIDs remain distinct");
            Assert(TrayIdentity.For("app.exe", 1, "not-a-guid") == TrayIdentity.For("app.exe", 1, null), "malformed GUID safely falls back to legacy identity");

            TrayItem guidItem = new TrayItem { ExecutablePath = "app.exe", HasGuid = true, IconGuid = firstGuid, Uid = 7, IsLocated = true, OwnerWindow = new IntPtr(10) };
            Assert(guidItem.LiveIdentity == "G|" + firstGuid.ToString("D"), "GUID live identity ignores window and UID");
            NativeMethods.NOTIFYICONIDENTIFIER identifier = NativeMethods.CreateIdentifier(guidItem);
            Assert(identifier.guidItem == firstGuid, "native identifier uses valid GUID");
            guidItem.UseGuidForShell = false;
            identifier = NativeMethods.CreateIdentifier(guidItem);
            Assert(identifier.guidItem == Guid.Empty, "validated legacy fallback clears GUID");
            Assert(guidItem.LiveIdentity == "L|A|7", "legacy live identity uses window handle and UID");
            TrayItem secondInstance = new TrayItem { ExecutablePath = "app.exe", Uid = 7, IsLocated = true, OwnerWindow = new IntPtr(11) };
            Assert(secondInstance.LiveIdentity != guidItem.LiveIdentity, "different legacy instances remain distinct");

            AppSettings settings = new AppSettings();
            settings.HiddenIcons.Add(new HiddenIcon { ExecutablePath = "app.exe", Uid = 1, ToolTip = "sample" });
            AppSettings snapshot = settings.Snapshot();
            snapshot.HiddenIcons[0].ToolTip = "changed";
            snapshot.HiddenIcons.Add(new HiddenIcon { ExecutablePath = "other.exe" });
            Assert(settings.HiddenIcons.Count == 1 && settings.HiddenIcons[0].ToolTip == "sample", "settings snapshot is deeply isolated");

            TestLatestOnlyRunner().GetAwaiter().GetResult();
            Console.WriteLine("ALL " + passed + " UNIT TESTS PASSED");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            return 1;
        }
    }
}
