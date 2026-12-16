using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class TestTrayForm : Form
{
    private readonly NotifyIcon icon;
    private readonly uint taskbarCreated;

    public TestTrayForm()
    {
        ShowInTaskbar = false;
        WindowState = FormWindowState.Minimized;
        FormBorderStyle = FormBorderStyle.None;
        taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        icon = new NotifyIcon
        {
            Icon = SystemIcons.Information,
            Text = "TrayPlus Integration Test Icon",
            Visible = true
        };
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == taskbarCreated) { icon.Visible = false; icon.Visible = true; }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        icon.Visible = false;
        icon.Dispose();
        base.OnFormClosing(e);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string value);
}

internal static class TestTrayApp
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new TestTrayForm());
    }
}
