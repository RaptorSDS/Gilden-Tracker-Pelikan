#if WINDOWS
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TURZX.ASCT.Gilden;

static class Tray
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "TURZX.ASCT.Gilden";

    public static void Run(Tracker tracker, Action openPage)
    {
        Application.EnableVisualStyles();
        using var menu = new ContextMenuStrip();
        _ = menu.Handle;   // created here so that the tracker's thread can hand messages over
        using Icon icon = DrawIcon();
        using var tray = new NotifyIcon { Icon = icon, Text = "Gilden-Tracker Pelikan " + AppInfo.Version, ContextMenuStrip = menu, Visible = true };
        menu.Items.Add("Anzeigen", null, (_, _) => openPage());
        var auto = new ToolStripMenuItem("Mit Windows starten") { Checked = Autostart() };
        auto.Click += (_, _) => { SetAutostart(!auto.Checked); auto.Checked = Autostart(); };
        menu.Items.Add(auto);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Version " + AppInfo.Version) { Enabled = false });
        menu.Items.Add("Neueste Version auf GitHub", null, (_, _) => OpenReleases());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Beenden", null, (_, _) => Application.Exit());
        tray.DoubleClick += (_, _) => openPage();
        tray.BalloonTipClicked += (_, _) => openPage();
        tracker.Notify += (title, text) =>
        {
            try { menu.BeginInvoke(() => tray.ShowBalloonTip(6000, title.Length == 0 ? "Auftrag erledigt" : title, text, ToolTipIcon.Info)); }
            catch (InvalidOperationException) { }   // closing
        };
        Application.Run();
        tray.Visible = false;
    }

    static void OpenReleases()
    {
        try { using var _ = Process.Start(new ProcessStartInfo(AppInfo.ReleasesUrl) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { }   // no browser registered
    }

    static bool Autostart()
    {
        using RegistryKey? k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(RunName) != null;
    }

    static void SetAutostart(bool on)
    {
        using RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) k.SetValue(RunName, $"\"{Environment.ProcessPath}\" --no-browser");
        else k.DeleteValue(RunName, false);
    }

    static Icon DrawIcon()
    {
        using var b = new Bitmap(32, 32);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var back = new SolidBrush(Color.FromArgb(18, 32, 44));
            using var bar = new SolidBrush(Color.FromArgb(240, 176, 64));
            g.FillEllipse(back, 0, 0, 31, 31);
            g.FillRectangle(bar, 8, 17, 4, 7);
            g.FillRectangle(bar, 14, 12, 4, 12);
            g.FillRectangle(bar, 20, 7, 4, 17);
        }
        return Icon.FromHandle(b.GetHicon());
    }
}
#endif
