// WinDock - the Launcher (SPEC 4): a full-screen grid of the apps in the Start Menu, with a filter box at the top.
// Built once and then hidden and shown again, so opening it is quick. Icons load on the background icon thread.
// Built now: filter, Enter opens the first result, click an app, Esc or a click on empty space closes it.
// Not built yet: categories, sort modes, dragging apps to the dock, app folders, Store apps, background blur.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace WinDock
{
    public class LauncherWindow : Form
    {
        const int TileW = 132, TileH = 128, IconPx = 64, TopY = 120, MaxIcons = 200;
        static readonly TimeSpan RescanAfter = TimeSpan.FromMinutes(2);

        readonly TextBox box = new TextBox();
        readonly Font labelFont = Theme.MakeFont(14f, FontStyle.Regular);
        readonly List<AppEntry> all = new List<AppEntry>();
        readonly List<AppEntry> shown = new List<AppEntry>();
        readonly List<RectangleF> tiles = new List<RectangleF>();
        readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        DateTime scannedAt = DateTime.MinValue;
        bool scanning;
        int hover = -1;
        int scroll;               // how far the grid is scrolled down, in pixels
        readonly RectangleF[] lights = WindowButtons.Rects(16, 14, 1);   // close and minimise dismiss it; zoom does nothing here
        bool lightsHot;

        public LauncherWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(20, 20, 24);
            ForeColor = Color.White;

            box.BorderStyle = BorderStyle.None;
            box.BackColor = Color.FromArgb(48, 48, 56);
            box.ForeColor = Color.White;
            box.Font = Theme.MakeFont(22f, FontStyle.Regular);
            box.TextAlign = HorizontalAlignment.Center;
            box.TextChanged += (s, e) => Filter();
            box.KeyDown += (s, e) => BoxKey(e);
            box.MouseWheel += (s, e) => ScrollBy(e.Delta / 2);   // the filter box has focus, so forward its wheel events
            Controls.Add(box);

            // clicking another window closes the Launcher
            Deactivate += (s, e) => { if (Visible) Hide(); };
        }

        /// <summary>Shows the Launcher over the screen the mouse is on.</summary>
        public void Open()
        {
            Bounds = Screen.FromPoint(Cursor.Position).Bounds;
            box.Text = "";
            Filter();
            Show();
            Apps.Activate(Handle);
            box.Focus();
            if (!scanning && DateTime.Now - scannedAt > RescanAfter) Rescan();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            box.SetBounds((ClientSize.Width - 460) / 2, 48, 460, 44);
            Invalidate();
        }

        void Rescan()
        {
            scanning = true;
            IconLoader.Request(AppCatalog.Scan, list =>
            {
                scanning = false;
                scannedAt = DateTime.Now;
                all.Clear();
                all.AddRange(list);
                Filter();
            });
        }

        void Filter()
        {
            shown.Clear();
            shown.AddRange(Matcher.Rank(all, a => a.Name, box.Text));
            hover = -1;
            scroll = 0;
            int requested = 0;
            foreach (AppEntry a in shown)
            {
                if (requested++ >= MaxIcons) break;
                RequestIcon(a);
            }
            Invalidate();
        }

        void RequestIcon(AppEntry a)
        {
            if (icons.ContainsKey(a.Target)) return;
            icons[a.Target] = null; // marks it as requested so it is asked for once
            string target = a.Target;
            IconLoader.Request(() => Shell.GetImage(target, IconPx, true), bmp =>
            {
                if (bmp == null) return;
                icons[target] = bmp;
                Invalidate();
            });
        }

        void BoxKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                Hide();
                e.Handled = true; e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                if (shown.Count > 0) Launch(shown[0]);
                e.Handled = true; e.SuppressKeyPress = true;
            }
        }

        void Launch(AppEntry a)
        {
            Hide();
            AppCatalog.OpenPath(a.Target);
        }

        int Columns() { return Math.Max(1, (ClientSize.Width - 80) / TileW); }

        int MaxScroll()
        {
            int rows = (shown.Count + Columns() - 1) / Columns();
            int content = TopY + rows * TileH + 20;
            return Math.Max(0, content - ClientSize.Height);
        }

        void ScrollBy(int delta)
        {
            int next = Math.Max(0, Math.Min(MaxScroll(), scroll - delta));
            if (next != scroll) { scroll = next; Invalidate(); }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollBy(e.Delta / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.HighQuality(g);
            g.Clear(BackColor);
            tiles.Clear();
            int cols = Columns();
            int left = (ClientSize.Width - cols * TileW) / 2;
            for (int i = 0; i < shown.Count; i++)
            {
                int c = i % cols, r = i / cols;
                var tile = new RectangleF(left + c * TileW, TopY + r * TileH - scroll, TileW, TileH);
                tiles.Add(tile);          // every tile is kept, so tiles[i] is shown[i]; off-screen ones are not drawn
                if (tile.Bottom < 0 || tile.Top > ClientSize.Height) continue;
                if (i == hover) Theme.FillRounded(g, Color.FromArgb(52, 52, 62), tile, 16);

                var ir = new RectangleF(tile.X + (TileW - IconPx) / 2f, tile.Y + 10, IconPx, IconPx);
                Bitmap bmp;
                if (icons.TryGetValue(shown[i].Target, out bmp) && bmp != null)
                    g.DrawImage(bmp, ir);
                else
                    Theme.FillRounded(g, Color.FromArgb(72, 72, 82), ir, 14);

                var lr = new RectangleF(tile.X + 4, tile.Y + 10 + IconPx + 10, TileW - 8, 40);
                Theme.DrawText(g, shown[i].Name, labelFont, Color.White, lr, StringAlignment.Center, StringAlignment.Near);
            }
            if (shown.Count == 0)
            {
                var empty = new RectangleF(0, TopY, ClientSize.Width, 30);
                Theme.DrawText(g, all.Count == 0 ? "Loading apps..." : "No apps match", labelFont, Color.FromArgb(150, 150, 160), empty, StringAlignment.Center, StringAlignment.Near);
            }
            // drawn last, so scrolled tiles never cover the buttons
            WindowButtons.Draw(g, lights, Form.ActiveForm == this, lightsHot, new[] { true, true, false }, 1);
        }

        int TileAt(Point p)
        {
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i].Contains(p.X, p.Y)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = TileAt(e.Location);
            if (h != hover) { hover = h; Invalidate(); }
            bool hot = WindowButtons.Hot(lights, e.Location);
            if (hot != lightsHot) { lightsHot = hot; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (lightsHot) { lightsHot = false; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int b = WindowButtons.HitTest(lights, e.Location);
            if (b == WindowButtons.Close || b == WindowButtons.Minimize) { Hide(); return; }
            if (b == WindowButtons.Zoom) return;
            int i = TileAt(e.Location);
            if (i >= 0 && i < shown.Count) Launch(shown[i]);
            else if (!box.Bounds.Contains(e.Location)) Hide();
        }
    }
}
