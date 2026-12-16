using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class FlashingTrayForm : Form
{
    private readonly NotifyIcon icon;
    private readonly uint taskbarCreated;
    private readonly Timer timer;

    public FlashingTrayForm()
    {
        ShowInTaskbar = false;
        WindowState = FormWindowState.Minimized;
        FormBorderStyle = FormBorderStyle.None;
        taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        icon = new NotifyIcon { Icon = SystemIcons.Warning, Text = "TrayPlus Flashing Test Icon", Visible = true };
        timer = new Timer { Interval = 500 };
        timer.Tick += delegate { icon.Visible = false; icon.Visible = true; };
        timer.Start();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == taskbarCreated) { icon.Visible = false; icon.Visible = true; }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        timer.Stop();
        icon.Visible = false;
        icon.Dispose();
        base.OnFormClosing(e);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string value);
}

internal static class FlashingTrayApp
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new FlashingTrayForm());
    }
}
