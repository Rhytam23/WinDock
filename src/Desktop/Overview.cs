// Live window grid and keyboard switcher share one short-lived set of DWM thumbnails.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace WinDock
{
    sealed class Overview : Form
    {
        static Overview active;
        readonly List<AppWindow> windows;
        readonly List<IntPtr> thumbs = new List<IntPtr>();
        readonly List<Rectangle> cells = new List<Rectangle>();
        readonly List<Bitmap> icons = new List<Bitmap>();
        readonly bool switching;
        int selected, columns;

        public static void Reveal() { if (active == null) Open(); }
        public static void Open() { ShowGrid(false, false); }
        public static void Next() { ShowGrid(true, false); }
        public static void Previous() { ShowGrid(true, true); }
        public static void Finish() { if (active != null && active.switching) active.Choose(); }
        public static void Dismiss() { if (active != null) active.Close(); }

        static void ShowGrid(bool cycle, bool reverse)
        {
            if (active != null)
            {
                if (cycle && active.switching) active.MoveBy(reverse ? -1 : 1);
                else Dismiss();
                return;
            }
            var list = Apps.Enumerate();
            foreach (Form form in Application.OpenForms)
                if (form is SettingsWindow && form.Visible)
                    list.Add(new AppWindow { Hwnd = form.Handle, Title = "WinDock Settings" });
            if (list.Count == 0) return;
            var view = new Overview(list, cycle);
            active = view;
            view.Show();
            if (active != view || view.IsDisposed) return;
            Apps.Activate(view.Handle);
            if (cycle && active == view) view.MoveBy(reverse ? -1 : 1);
        }

        Overview(List<AppWindow> list, bool cycle)
        {
            windows = list;
            switching = cycle;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(24, 26, 33);
            ForeColor = Color.White;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            if (cycle) area.Inflate(-area.Width / 10, -area.Height / 5);
            Bounds = area;
            Deactivate += (s, e) => Close();
            FormClosed += (s, e) =>
            {
                active = null;
                foreach (var h in thumbs) if (h != IntPtr.Zero) Native.DwmUnregisterThumbnail(h);
                foreach (var image in icons) if (image != null) image.Dispose();
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (IsDisposed || active != this) return;
            int n = windows.Count;
            columns = Math.Min(n, (int)Math.Ceiling(Math.Sqrt(n * Width / (1.6 * Height))));
            int rows = (n + columns - 1) / columns;
            int w = (Width - 32) / columns, h = (Height - 48) / rows;
            for (int i = 0; i < n; i++)
            {
                var cell = new Rectangle(20 + i % columns * w, 36 + i / columns * h, Math.Max(1, w - 8), Math.Max(1, h - 8));
                cells.Add(cell);
                int index = i;
                icons.Add(null);
                var window = windows[i];
                if (window.ExePath != null)
                    IconLoader.Request(() => Shell.GetImage(window.ExePath, 24, true), image =>
                    {
                        if (IsDisposed) { if (image != null) image.Dispose(); return; }
                        icons[index] = image;
                        Invalidate();
                    });
                IntPtr thumb;
                if (Native.DwmRegisterThumbnail(Handle, window.Hwnd, out thumb) != 0) { thumbs.Add(IntPtr.Zero); continue; }
                thumbs.Add(thumb);
                SIZE size;
                if (Native.DwmQueryThumbnailSourceSize(thumb, out size) != 0 || size.cx <= 0 || size.cy <= 0 || cell.Height < 48) continue;
                double scale = Math.Min((cell.Width - 16.0) / size.cx, (cell.Height - 42.0) / size.cy);
                if (scale <= 0) continue;
                int tw = (int)(size.cx * scale), th = (int)(size.cy * scale);
                int x = cell.Left + (cell.Width - tw) / 2, y = cell.Top + (cell.Height - th + 24) / 2;
                var props = new DWM_THUMBNAIL_PROPERTIES {
                    dwFlags = Native.DWM_TNP_RECTDESTINATION | Native.DWM_TNP_VISIBLE,
                    rcDestination = new RECT(x, y, x + tw, y + th), fVisible = true
                };
                Native.DwmUpdateThumbnailProperties(thumb, ref props);
            }
            Invalidate();
        }

        void MoveBy(int delta)
        {
            selected = (selected + delta + windows.Count) % windows.Count;
            Invalidate();
        }

        void Choose()
        {
            IntPtr target = windows[selected].Hwnd;
            Close();
            if (Native.IsWindow(target)) Apps.Activate(target);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            switch (key)
            {
                case Keys.Enter: Choose(); return true;
                case Keys.Escape: Close(); return true;
                case Keys.Tab: case Keys.Right: MoveBy(1); return true;
                case Keys.Shift | Keys.Tab: case Keys.Left: MoveBy(-1); return true;
                case Keys.Up: MoveBy(-columns); return true;
                case Keys.Down: MoveBy(columns); return true;
            }
            return base.ProcessCmdKey(ref msg, key);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            selected = cells.FindIndex(r => r.Contains(e.Location));
            if (selected < 0) Close(); else Choose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.HighQuality(g);
            TextRenderer.DrawText(g, switching ? "Switch windows" : "Overview", Font, new Point(20, 10), ForeColor);
            for (int i = 0; i < cells.Count; i++)
            {
                var r = cells[i];
                Theme.FillRounded(g, i == selected ? Theme.Current.Accent : Color.FromArgb(49, 52, 62), r, 9);
                if (icons[i] != null) g.DrawImage(icons[i], r.X + 8, r.Y + 5, 20, 20);
                TextRenderer.DrawText(g, windows[i].Title, Font, new Rectangle(r.X + 34, r.Y + 4, Math.Max(1, r.Width - 40), 22),
                    ForeColor, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
