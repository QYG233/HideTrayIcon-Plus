using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using HideTrayIconPlus;

internal sealed class IsolatedTrayWindow : NativeWindow, IDisposable
{
    private const int NIM_ADD = 0;
    private const int NIM_SETVERSION = 4;
    private readonly uint taskbarCreated;
    private readonly Guid iconGuid = new Guid("5f2deee0-fead-4937-98aa-148a831a59d0");
    private NativeMethods.NOTIFYICONDATA data;

    public IsolatedTrayWindow()
    {
        CreateHandle(new CreateParams { Caption = "HideTrayIcon Plus isolated message-only test", ClassName = "Static", Parent = new IntPtr(-3) });
        taskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        data = new NativeMethods.NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf(typeof(NativeMethods.NOTIFYICONDATA)),
            hWnd = Handle,
            uID = 424242,
            uFlags = NativeMethods.NIF_GUID | NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP,
            uCallbackMessage = 0x8000 + 220,
            hIcon = SystemIcons.Information.Handle,
            szTip = "HideTrayIcon Plus v2.2 isolated test",
            szInfo = string.Empty,
            szInfoTitle = string.Empty,
            guidItem = iconGuid
        };
        Add();
    }

    private void Add()
    {
        NativeMethods.Shell_NotifyIcon(NIM_ADD, ref data);
        data.uTimeoutOrVersion = 4;
        NativeMethods.Shell_NotifyIcon(NIM_SETVERSION, ref data);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == taskbarCreated) Add();
        base.WndProc(ref message);
    }

    public void Dispose()
    {
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
        if (Handle != IntPtr.Zero) DestroyHandle();
    }
}

internal static class IsolatedTrayApp
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        using (new IsolatedTrayWindow()) Application.Run();
    }
}
