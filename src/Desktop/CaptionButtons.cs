using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinDock
{
    // Reuse the dock's window enumeration. Only the overlays change position or z-order.
    static class Captions
    {
        static readonly Dictionary<IntPtr, CaptionButtons> overlays = new Dictionary<IntPtr, CaptionButtons>();
        static readonly Timer follow = new Timer { Interval = 80 };
        static Captions()
        {
            follow.Tick += (s, e) =>
            {
                foreach (var item in overlays.Values.ToArray()) item.Follow();
            };
        }

        public static void Clear()
        {
            follow.Stop();
            foreach (var overlay in overlays.Values) overlay.Dispose();
            overlays.Clear();
        }

        public static void Sync(List<AppWindow> windows)
        {
            if (!App.Cfg.GetBool("windowbuttons", false)) return;
            var keep = new HashSet<IntPtr>();
            foreach (var app in windows)
            {
                if (app.Minimized || app.ExePath == null) continue;
                IntPtr h = app.Hwnd;
                if (!overlays.ContainsKey(h))
                {
                    CaptionButtons overlay = CaptionButtons.CreateFor(app);
                    if (overlay == null) continue;
                    overlays.Add(h, overlay);
                }
                keep.Add(h);
            }
            foreach (var h in overlays.Keys.Where(h => !keep.Contains(h)).ToList())
            {
                overlays[h].Dispose();
                overlays.Remove(h);
            }
            follow.Enabled = overlays.Count != 0;
        }
    }

    sealed class CaptionButtons : Form
    {
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token, int type, out int value, int size, out int returned);
        readonly bool[] enabled = new bool[3];
        RectangleF[] circles;
        IntPtr target;
        int targetPid;
        float scale;
        bool hot, row, active;
        string caption;

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= (int)(Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW); return cp; }
        }

        public CaptionButtons()
        {
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;
            MouseEnter += (s, e) => { hot = true; Invalidate(); };
            MouseLeave += (s, e) => { hot = false; Invalidate(); };
        }

        static bool StandardUser(int pid)
        {
            IntPtr process = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (process == IntPtr.Zero) return false;
            try
            {
                IntPtr token;
                if (!OpenProcessToken(process, 8, out token)) return false;
                try
                {
                    int elevated, size;
                    return GetTokenInformation(token, 20, out elevated, 4, out size) && elevated == 0;
                }
                finally { Native.CloseHandle(token); }
            }
            finally { Native.CloseHandle(process); }
        }

        static bool Excluded(string key, string exe)
        {
            return App.Cfg.GetAll(key).Any(x => x.Equals(exe, StringComparison.OrdinalIgnoreCase));
        }

        public static CaptionButtons CreateFor(AppWindow app)
        {
            int pid;
            Native.GetWindowThreadProcessId(app.Hwnd, out pid);
            if (!StandardUser(pid) || (pid != app.Pid && !StandardUser(app.Pid))) return null;
            string exe = Path.GetFileName(app.ExePath);
            if (Excluded("windowbuttons exclude", exe)) return null;
            return new CaptionButtons {
                target = app.Hwnd, targetPid = pid,
                row = App.Cfg.GetBool("titlerow", true) && !Excluded("titlerow remove", exe)
            };
        }

        public void Follow()
        {
            if (IsDisposed) return;
            IntPtr h = target;
            int pid;
            Native.GetWindowThreadProcessId(h, out pid);
            long style = Native.GetStyle(h);
            if (pid != targetPid || Native.IsIconic(h) || !Native.IsWindowVisible(h) || Native.IsCloaked(h) ||
                (style & Native.WS_CAPTION) != Native.WS_CAPTION || (style & Native.WS_SYSMENU) == 0 ||
                (Native.GetExStyle(h) & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST)) != 0 ||
                Native.ClassName(h) == "#32770" || Native.GetWindow(h, Native.GW_OWNER) != IntPtr.Zero)
            { Hide(); return; }
            var frame = Native.FrameBounds(h).ToRectangle();
            var screen = Screen.FromHandle(h);
            if (frame.Width < 200 || (!Native.IsZoomed(h) && frame.Contains(screen.Bounds))) { Hide(); return; }
            bool changed = !Visible || active != (Native.GetForegroundWindow() == h);
            active = Native.GetForegroundWindow() == h;
            float dpi = Math.Max(1, Native.GetDpiForWindow(h) / 96f);
            int height = (int)(30 * dpi);
            bool above = row && frame.Top - height >= screen.WorkingArea.Top;
            var area = new Rectangle(frame.X, above ? frame.Y - height : frame.Y, above ? frame.Width : (int)(80 * dpi), height);
            if (changed || area != Bounds || dpi != scale)
            {
                scale = dpi;
                circles = WindowButtons.Rects(13 * dpi, 9 * dpi, dpi);
                using (var path = new GraphicsPath())
                {
                    if (above) path.AddRectangle(new Rectangle(Point.Empty, area.Size));
                    else foreach (var circle in circles) path.AddEllipse(circle);
                    var old = Region; Region = new Region(path);
                    if (old != null) old.Dispose();
                }
                Bounds = area;
            }
            enabled[0] = true;
            enabled[1] = (style & Native.WS_MINIMIZEBOX) != 0;
            enabled[2] = (style & Native.WS_MAXIMIZEBOX) != 0;
            string text = above ? Native.WindowText(h) : "";
            if (caption != text || changed) { caption = text; Invalidate(); }
            // Insert immediately before the target, below every window above it.
            IntPtr previous = Native.GetWindow(h, 3); // GW_HWNDPREV
            if (!Visible || previous != Handle)
            {
                if (previous != IntPtr.Zero && (Native.GetExStyle(previous) & Native.WS_EX_TOPMOST) != 0)
                    previous = Native.HWND_TOP;
                if (!Visible) Show();
                if (previous != Handle)
                    Native.SetWindowPos(Handle, previous, 0, 0, 0, 0, Native.SWP_NOACTIVATE | Native.SWP_NOMOVE | Native.SWP_NOSIZE);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = (IntPtr)Native.MA_NOACTIVATE; return; }
            if (m.Msg == Native.WM_NCHITTEST && circles != null && WindowButtons.HitTest(circles, PointToClient(Cursor.Position)) < 0)
            { m.Result = (IntPtr)Native.HTTRANSPARENT; return; }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (circles == null) return;
            var p = Theme.Current;
            e.Graphics.Clear(p.SidebarBg);
            Theme.HighQuality(e.Graphics);
            WindowButtons.Draw(e.Graphics, circles, active, hot, enabled, scale);
            if (Width > 180 * scale && !string.IsNullOrEmpty(caption))
                Theme.DrawText(e.Graphics, caption, Font, p.Text, new RectangleF(85 * scale, 0, Width - 170 * scale, Height),
                    StringAlignment.Center, StringAlignment.Center);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int pid;
            Native.GetWindowThreadProcessId(target, out pid);
            if (e.Button != MouseButtons.Left || targetPid != pid || Native.IsIconic(target)) return;
            int index = WindowButtons.HitTest(circles, e.Location);
            if (index < 0 || !enabled[index]) return;
            if (index == WindowButtons.Close) Apps.Close(target);
            else Native.ShowWindowAsync(target, index == WindowButtons.Minimize ? Native.SW_MINIMIZE :
                Native.IsZoomed(target) ? Native.SW_RESTORE : Native.SW_MAXIMIZE);
        }
    }
}
