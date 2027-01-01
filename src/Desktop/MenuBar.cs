using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinDock
{
    sealed class MenuBar : Form
    {
        const int Callback = 0x8059;
        readonly Timer timer = new Timer { Interval = 1000 };
        readonly StatusPill pill = new StatusPill();
        readonly Dictionary<string, Rectangle> hits = new Dictionary<string, Rectangle>();
        readonly Dictionary<string, string> labels = new Dictionary<string, string>();
        bool registered, arranging;
        string appName = "Desktop";
        IntPtr front;
        long idle, total, bytes;
        DateTime sample;
        int cpu, ram;
        float scale = 1;
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [StructLayout(LayoutKind.Sequential)]
        struct Memory { public uint length, load; public ulong physical, available, page, freePage, address, freeAddress, extended; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory memory);

        public MenuBar()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            timer.Tick += (s, e) => RefreshBar();
            timer.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= (int)(Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW); return cp; }
        }

        public void ResetClipboard() { pill.ResetClipboard(); }
        public void RestartShell() { registered = false; RefreshBar(); }

        public void RefreshBar()
        {
            if (IsDisposed) return;
            bool full = Apps.ForegroundIsFullscreen();
            bool show = App.Cfg.GetBool("menu-bar", true) && !full;
            if (show != Visible || show != registered) Arrange(show);
            else if (show && Opacity != (Theme.Transparency ? 0.96 : 1.0)) Opacity = Theme.Transparency ? 0.96 : 1.0;
            if (show)
            {
                var h = Apps.ForegroundRoot();
                if (h != front)
                {
                    front = h;
                    var app = h != IntPtr.Zero && Apps.IsAppWindow(h) ? Apps.Describe(h) : null;
                    appName = app != null ? Apps.FriendlyName(app.ExePath) ?? app.Title : "Desktop";
                }
                Sample();
                Invalidate();
            }
            pill.RefreshStatus(full);
        }

        void Arrange(bool show)
        {
            if (arranging) return;
            arranging = true;
            try
            {
                var data = new APPBARDATA { hWnd = Handle, cbSize = Marshal.SizeOf(typeof(APPBARDATA)), uCallbackMessage = Callback };
                if (!show)
                {
                    if (registered) Native.SHAppBarMessage(Native.ABM_REMOVE, ref data);
                    registered = false;
                    DockWindow.SaveAppBarHandle(IntPtr.Zero, "appbar-top.txt");
                    Hide();
                    return;
                }
                bool newlyRegistered = !registered;
                if (!registered)
                {
                    registered = Native.SHAppBarMessage(Native.ABM_NEW, ref data) != IntPtr.Zero;
                    if (registered) DockWindow.SaveAppBarHandle(Handle, "appbar-top.txt");
                }
                IntPtr monitor;
                var area = Native.PrimaryMonitor(out monitor).rcMonitor;
                scale = Native.MonitorScale(monitor);
                int height = (int)(32 * scale);
                data.uEdge = 1; // ABE_TOP
                data.rc = new RECT(area.Left, area.Top, area.Right, area.Top + height);
                if (registered)
                {
                    Native.SHAppBarMessage(Native.ABM_QUERYPOS, ref data);
                    data.rc.Bottom = data.rc.Top + height;
                    if (newlyRegistered || data.rc.ToRectangle() != Bounds || !Visible) Native.SHAppBarMessage(Native.ABM_SETPOS, ref data);
                }
                Bounds = data.rc.ToRectangle();
                Opacity = Theme.Transparency ? 0.96 : 1.0;
                if (!Visible) Show();
            }
            finally { arranging = false; }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = (IntPtr)Native.MA_NOACTIVATE; return; }
            if (m.Msg == Callback && m.WParam.ToInt32() == Native.ABN_POSCHANGED && registered && Visible) Arrange(true);
            if (m.Msg == Native.WM_DISPLAYCHANGE && Visible) Arrange(true);
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                timer.Dispose();
                if (registered) Arrange(false);
                pill.Dispose();
            }
            base.Dispose(disposing);
        }

        void Sample()
        {
            labels["Time"] = DateTime.Now.ToString("ddd d MMM  HH:mm");
            int power = StatusPill.Percent();
            labels["Battery"] = power < 0 ? "" : power + "%";
            labels["Account"] = Environment.UserName;
            if (EnabledItem("CPU"))
            {
                long now, kernel, user;
                if (GetSystemTimes(out now, out kernel, out user))
                {
                    long delta = kernel + user - total;
                    if (total != 0 && delta > 0) cpu = (int)(100 - (now - idle) * 100 / delta);
                    total = kernel + user; idle = now;
                    labels["CPU"] = "CPU " + cpu + "%";
                }
            }
            if (EnabledItem("RAM"))
            {
                var memory = new Memory { length = (uint)Marshal.SizeOf(typeof(Memory)) };
                if (GlobalMemoryStatusEx(ref memory)) ram = (int)memory.load;
                labels["RAM"] = "RAM " + ram + "%";
            }
            if (EnabledItem("Network"))
            {
                try
                {
                    long current = 0;
                    foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                        if (nic.NetworkInterfaceType != NetworkInterfaceType.Loopback && nic.OperationalStatus == OperationalStatus.Up)
                        {
                            var stats = nic.GetIPStatistics();
                            current += stats.BytesReceived + stats.BytesSent;
                        }
                    var now = DateTime.UtcNow;
                    double elapsed = (now - sample).TotalSeconds;
                    labels["Network"] = Math.Max(0, (current - bytes) / Math.Max(0.1, elapsed) / 1024).ToString("0") + " KB/s";
                    sample = now; bytes = current;
                }
                catch (NetworkInformationException) { labels["Network"] = ""; }
            }
        }

        public static string Key(string item) { return "bar-" + item.ToLowerInvariant(); }
        public static bool EnabledItem(string name) { return App.Cfg.GetBool(Key(name), Array.IndexOf(BarItems.Names, name) < 5 || name == "Tray"); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var palette = Theme.Current;
            g.Clear(palette.SidebarBg);
            Theme.HighQuality(g);
            hits.Clear();
            using (var normal = Theme.MakeFont(13 * scale, FontStyle.Regular))
            using (var bold = Theme.MakeFont(13 * scale, FontStyle.Bold))
            {
                int x = (int)(8 * scale);
                hits["System"] = new Rectangle(x, 0, Height, Height);
                Glyphs.WinDockLogo(g, new RectangleF(x + 4, 4, Height - 8, Height - 8));
                x += Height;
                int middle = App.Cfg.GetBool("pill", true) ? Width / 2 - 54 : Width - 200;
                foreach (var key in new[] { "App", "File", "Edit", "View", "Window", "Help" })
                {
                    string text = key == "App" ? appName : key;
                    var font = key == "App" ? bold : normal;
                    int w = (int)Math.Min(148 * scale, Theme.Measure(g, text, font).Width + 18 * scale);
                    if (x + w > middle) break;
                    hits[key] = new Rectangle(x, 0, w, Height);
                    Theme.DrawText(g, text, font, palette.Text, hits[key], StringAlignment.Center, StringAlignment.Center);
                    x += w;
                }
                int right = Width - 6;
                foreach (string name in BarItems.Order(App.Cfg.Get("bar-order", "")))
                {
                    if (!EnabledItem(name)) continue;
                    string text;
                    if (!labels.TryGetValue(name, out text)) text = name;
                    if (text.Length == 0) continue;
                    int w = (int)(Theme.Measure(g, text, normal).Width + 14 * scale);
                    if (right - w < Math.Max(x, App.Cfg.GetBool("pill", true) ? Width / 2 + 54 : 0)) continue;
                    right -= w;
                    hits[name] = new Rectangle(right, 0, w, Height);
                    int load = name == "CPU" ? cpu : name == "RAM" ? ram : 0;
                    Color color = load > 90 ? Color.Red : load > 80 ? Color.DarkOrange : palette.Text;
                    Theme.DrawText(g, text, normal, color, hits[name], StringAlignment.Center, StringAlignment.Center);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { App.ShowSettings("menubar"); return; }
            string key = hits.FirstOrDefault(x => x.Value.Contains(e.Location)).Key;
            if (key == null) return;
            switch (key)
            {
                case "Tray": TrayMenu.Show(PointToScreen(new Point(hits[key].Left, Height))); return;
                case "Panel": QuickPanel.Open(); return;
                case "Search": App.OpenSearch(); return;
                case "Time": Shellx.Open("ms-settings:dateandtime"); return;
                case "Battery": App.ShowSettings("sys-power"); return;
                case "Account": Shellx.Open("ms-settings:yourinfo"); return;
                case "Alerts": Shellx.Open("ms-settings:notifications"); return;
                case "CPU": case "RAM": case "Network": Shellx.Open("taskmgr.exe"); return;
                case "App": App.ShowSettings(null); return;
                case "Sound": case "Wi-Fi": case "Bluetooth": case "Screenshot": case "Record": QuickPanel.InvokeTile(key); return;
            }
            var menu = Menus.Create();
            var h = Apps.ForegroundRoot();
            if (key == "System") SystemMenu(menu);
            else AppMenu(menu, key, h);
            Menus.ShowAt(menu, PointToScreen(new Point(hits[key].Left, Height)), null);
        }

        static void SystemMenu(ContextMenuStrip menu)
        {
            Menus.Item(menu, "About This PC", () => App.ShowSettings("sys-about"));
            Menus.Item(menu, "System Settings…", () => App.ShowSettings("general"));
            Menus.Item(menu, "Store…", () => Shellx.Open("ms-windows-store:"));
            Menus.Item(menu, "Recent Items…", () => Shellx.Open("shell:Recent"));
            Menus.Item(menu, "Force Quit…", () => Shellx.Open("taskmgr.exe"));
            Menus.Sep(menu);
            Menus.Item(menu, "Sleep", () => Application.SetSuspendState(PowerState.Suspend, false, false));
            Menus.Item(menu, "Restart…", () => Pages.Confirm("Restart your PC now?", "Restart", "/r /t 0"));
            Menus.Item(menu, "Shut Down…", () => Pages.Confirm("Shut down your PC now?", "Shut down", "/s /t 0"));
            Menus.Item(menu, "Lock Screen", () => Process.Start("rundll32.exe", "user32.dll,LockWorkStation"));
            Menus.Item(menu, "Log Out " + Environment.UserName + "…", () => Pages.Confirm("Log out now?", "Log out", "/l"));
        }

        void AppMenu(ContextMenuStrip menu, string key, IntPtr target)
        {
            bool ok = target != IntPtr.Zero && Apps.IsAppWindow(target);
            Action<string, string> command = (label, keys) => Menus.Item(menu.Items, label, () =>
            {
                BeginInvoke(new Action(() =>
                {
                    if (!Native.IsWindow(target)) return;
                    Apps.Activate(target);
                    if (Apps.ForegroundRoot() == target) SendKeys.Send(keys);
                }));
            }, ok, false);
            switch (key)
            {
                case "File":
                    command("New", "^n"); command("Open…", "^o"); command("Save", "^s");
                    Menus.Item(menu.Items, "Close Window", () => Apps.Close(target), ok, false); break;
                case "Edit":
                    command("Undo", "^z"); command("Redo", "^y"); Menus.Sep(menu);
                    command("Cut", "^x"); command("Copy", "^c"); command("Paste", "^v"); command("Select All", "^a"); break;
                case "View": command("Zoom In", "^{ADD}"); command("Zoom Out", "^{SUBTRACT}"); command("Actual Size", "^0"); break;
                case "Window":
                    Menus.Item(menu.Items, "Minimise", () => Native.ShowWindowAsync(target, Native.SW_MINIMIZE), ok, false);
                    Menus.Item(menu.Items, "Zoom", () => Native.ShowWindowAsync(target, Native.IsZoomed(target) ? Native.SW_RESTORE : Native.SW_MAXIMIZE), ok, false);
                    Menus.Item(menu.Items, "Bring All to Front", () =>
                    {
                        var app = Apps.Describe(target);
                        if (app != null) foreach (var w in Apps.Enumerate().Where(w => w.GroupKey == app.GroupKey).Reverse()) Apps.Activate(w.Hwnd);
                    }, ok, false);
                    Menus.Item(menu, "Overview", Overview.Open); break;
                case "Help": command("Application Help", "{F1}"); Menus.Item(menu, "Check for updates…", Tools.CheckUpdates); break;
            }
        }
    }
}
