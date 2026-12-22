// WinDock - the Launcher (SPEC 4): a full-screen grid of the apps in the Start Menu, with a filter box at the top.
// Built once and then hidden and shown again, so opening it is quick. Icons load on the background icon thread,
// for the tiles on screen as they are drawn. The desktop behind it is captured when it opens and drawn blurred.
// Built now: filter, Enter opens the first result, click an app, Esc or a click on empty space closes it,
// sort chips (A-Z, Recent, Most used), blurred background.
// Not built yet: categories, dragging apps to the dock, app folders, Store-app install dates.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinDock
{
    public class LauncherWindow : Form
    {
        const int TileW = 132, TileH = 128, IconPx = 64, TopY = 140;
        const int ChipW = 96, ChipH = 26, ChipY = 100, ChipGap = 8;
        const int EM_SETCUEBANNER = 0x1501;

        enum Sort { AZ = 0, Recent = 1, Most = 2 }
        static readonly string[] SortLabels = { "A-Z", "Recent", "Most used" };

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        readonly TextBox box = new TextBox();
        readonly Font labelFont = Theme.MakeFont(14f, FontStyle.Regular);
        readonly Font chipFont = Theme.MakeFont(13f, FontStyle.Regular);
        readonly List<AppEntry> shown = new List<AppEntry>();
        readonly List<RectangleF> tiles = new List<RectangleF>();
        readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        Bitmap backdrop;          // the desktop behind the Launcher, blurred; null if it could not be captured
        Sort sort = Sort.AZ;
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
            box.HandleCreated += (s, e) => SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, "Applications");
            Controls.Add(box);

            // clicking another window closes the Launcher
            Deactivate += (s, e) => { if (Visible) Hide(); };
        }

        /// <summary>Shows the Launcher over the screen the mouse is on.</summary>
        public void Open()
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).Bounds;
            if (!Visible) Capture(area);   // the desktop as it is now, taken before this window covers it
            Bounds = area;
            box.Text = "";
            Filter();
            AppCatalog.Refresh(Filter);    // rescans if the list is old; Filter runs again when the new list is in
            Show();
            Apps.Activate(Handle);
            box.Focus();
        }

        /// <summary>Copies the screen and blurs it cheaply: shrink it 16 times, then stretch it back up smoothly.</summary>
        void Capture(Rectangle area)
        {
            DisposeBackdrop();
            try
            {
                using (var full = new Bitmap(area.Width, area.Height))
                {
                    using (Graphics g = Graphics.FromImage(full)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                    int w = Math.Max(1, area.Width / 16), h = Math.Max(1, area.Height / 16);
                    using (var small = new Bitmap(w, h))
                    {
                        using (Graphics g = Graphics.FromImage(small))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            g.DrawImage(full, 0, 0, w, h);
                        }
                        backdrop = new Bitmap(area.Width, area.Height);
                        using (Graphics g = Graphics.FromImage(backdrop))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(small, 0, 0, area.Width, area.Height);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("launcher backdrop: " + ex.Message);
                DisposeBackdrop();
            }
        }

        void DisposeBackdrop()
        {
            if (backdrop != null) backdrop.Dispose();
            backdrop = null;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            box.SetBounds((ClientSize.Width - 460) / 2, 48, 460, 44);
            scroll = Math.Min(scroll, MaxScroll());
            Invalidate();
        }

        void Filter()
        {
            shown.Clear();
            shown.AddRange(Matcher.Rank(AppCatalog.Cached, a => a.Name, box.Text));
            // with a filter the order is by match (Matcher); without one, the chosen sort applies
            if (box.Text.Trim().Length == 0) SortShown();
            hover = -1;
            scroll = 0;
            Invalidate();
        }

        void SortShown()
        {
            if (sort == Sort.Recent)
                shown.Sort((a, b) =>
                {
                    int c = b.Added.CompareTo(a.Added);   // newest first; apps the shell gives no date sink to the end
                    return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
            else if (sort == Sort.Most)
                shown.Sort((a, b) =>
                {
                    int c = AppCatalog.Uses(b.Target).CompareTo(AppCatalog.Uses(a.Target));
                    return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
            // A-Z is already the order the catalog gives
        }

        /// <summary>Starts loading an icon once. The icon is drawn when it arrives.</summary>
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
            AppCatalog.Launch(a);
        }

        RectangleF ChipRect(int i)
        {
            int total = 3 * ChipW + 2 * ChipGap;
            int x = (ClientSize.Width - total) / 2 + i * (ChipW + ChipGap);
            return new RectangleF(x, ChipY, ChipW, ChipH);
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
            if (backdrop != null)
            {
                g.DrawImage(backdrop, 0, 0, ClientSize.Width, ClientSize.Height);
                using (var veil = new SolidBrush(Color.FromArgb(185, BackColor))) g.FillRectangle(veil, ClientRectangle);
            }
            else g.Clear(BackColor);

            for (int c = 0; c < SortLabels.Length; c++)
            {
                RectangleF cr = ChipRect(c);
                bool on = (int)sort == c;
                Theme.FillRounded(g, on ? Color.FromArgb(235, 235, 240) : Color.FromArgb(60, 60, 70), cr, 13);
                Theme.DrawText(g, SortLabels[c], chipFont, on ? Color.FromArgb(20, 20, 24) : Color.White, cr,
                    StringAlignment.Center, StringAlignment.Center);
            }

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

                RequestIcon(shown[i]);    // loads the icons of the tiles on screen, however many apps there are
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
                Theme.DrawText(g, AppCatalog.Loaded ? "No apps match" : "Loading apps...", labelFont, Color.FromArgb(150, 150, 160), empty, StringAlignment.Center, StringAlignment.Near);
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
            for (int c = 0; c < SortLabels.Length; c++)
            {
                if (!ChipRect(c).Contains(e.Location)) continue;
                if ((int)sort != c) { sort = (Sort)c; Filter(); }
                return;
            }
            int i = TileAt(e.Location);
            if (i >= 0 && i < shown.Count) Launch(shown[i]);
            else if (!box.Bounds.Contains(e.Location)) Hide();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Bitmap b in icons.Values) if (b != null) b.Dispose();
                icons.Clear();
                DisposeBackdrop();
                labelFont.Dispose();
                chipFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
