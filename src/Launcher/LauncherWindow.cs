// Launcher grid, local sorting, folders and drag to pin.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WinDock
{
    public class LauncherWindow : Form
    {
        const int TileW = 132, TileH = 128, IconPx = 64, TopY = 144;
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
        static readonly string[] categories = { "All", "Productivity", "Creativity", "Utilities", "Games", "Other" };
        readonly ComboBox category = new ComboBox(), order = new ComboBox();
        readonly Button back = new Button();
        string folder;
        AppEntry pressed;
        Point start;
        Bitmap backdrop;
        bool dragging, grouping;
        const int Foot = 60;

        internal static string Category(string name)
        {
            string n = name.ToLowerInvariant();
            if (new[] { "game", "xbox", "steam", "solitaire", "chess" }.Any(n.Contains)) return "Games";
            if (new[] { "paint", "draw", "designer", "photo", "video", "music", "image", "studio", "art" }.Any(n.Contains)) return "Creativity";
            if (new[] { "word", "office", "note", "mail", "calendar", "excel", "teams", "document", "writer", "editor" }.Any(n.Contains)) return "Productivity";
            if (new[] { "settings", "tool", "terminal", "calculator", "clock", "manager", "monitor", "backup", "panel" }.Any(n.Contains)) return "Utilities";
            return "Other";
        }

        void SetupFilters()
        {
            category.Items.AddRange(categories);
            order.Items.AddRange(new[] { "A–Z", "Most used", "Recently installed" });
            foreach (var picker in new[] { category, order })
            {
                picker.DropDownStyle = ComboBoxStyle.DropDownList;
                picker.SelectedIndex = 0;
                picker.SelectedIndexChanged += (s, e) => Filter();
                Controls.Add(picker);
            }
            order.SelectedIndexChanged += (s, e) =>
            {
                if (Visible) App.Cfg.SetInt("launcher-sort", order.SelectedIndex);
            };
            back.Text = "All apps";
            back.FlatStyle = FlatStyle.Flat;
            back.Click += (s, e) => { folder = null; Filter(); box.Focus(); };
            Controls.Add(back);
            VisibleChanged += (s, e) =>
            {
                if (Visible) return;
                pressed = null;
                dragging = false;
                Cursor = Cursors.Default;
                Capture = false;
                if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
            };
        }

        void CaptureBlur()
        {
            if (!Theme.Transparency || !App.Cfg.GetBool("launcher-blur", true) || Visible) return;
            try
            {
                using (var frame = new Bitmap(Width, Height))
                {
                    using (var g = Graphics.FromImage(frame)) g.CopyFromScreen(Location, Point.Empty, Size);
                    backdrop = new Bitmap(frame, Math.Max(1, Width / 18), Math.Max(1, Height / 18));
                }
            }
            catch (System.ComponentModel.Win32Exception) { }
        }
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
            SetupFilters();

            // clicking another window closes the Launcher
            Deactivate += (s, e) => { if (Visible && !grouping) Hide(); };
        }

        /// <summary>Shows the Launcher over the screen the mouse is on.</summary>
        public void Open()
        {
            Bounds = Screen.FromPoint(Cursor.Position).Bounds;
            CaptureBlur();
            folder = null;
            category.SelectedIndex = 0;
            order.SelectedIndex = App.Cfg.GetInt("launcher-sort", 0, 0, 2);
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
            int x = (ClientSize.Width - 460) / 2;
            box.SetBounds(x, 48, 460, 44);
            category.SetBounds(x, 98, 154, 28);
            order.SetBounds(x + 162, 98, 170, 28);
            back.SetBounds(x + 340, 96, 120, 26);
            Invalidate();
        }

        void Rescan()
        {
            scanning = true;
            IconLoader.Request(AppCatalog.Scan, list =>
            {
                scanning = false;
                scannedAt = DateTime.Now;
                var present = new HashSet<string>(list.Select(a => a.Target), StringComparer.OrdinalIgnoreCase);
                foreach (string target in icons.Keys.Where(key => !present.Contains(key)).ToList())
                {
                    if (icons[target] != null) icons[target].Dispose();
                    icons.Remove(target);
                }
                all.Clear();
                all.AddRange(list);
                Filter();
            });
        }

        void Filter()
        {
            shown.Clear();
            tiles.Clear();
            back.Visible = folder != null;
            var grouped = new HashSet<string>();
            foreach (var item in Matcher.Rank(all, a => a.Name, box.Text))
            {
                if (category.SelectedIndex > 0 && Category(item.Name) != category.Text) continue;
                item.Folder = DockState.Get("group:" + item.Target, null);
                int.TryParse(DockState.Get("uses:" + item.Target, "0"), out item.Uses);
                if (folder != null && item.Folder != folder) continue;
                if (folder == null && item.Folder != null && box.Text.Trim().Length == 0)
                {
                    if (grouped.Add(item.Folder)) shown.Add(new AppEntry { Name = item.Folder });
                }
                else shown.Add(item);
            }
            if (box.Text.Trim().Length == 0)
            {
                int mode = order.SelectedIndex;
                shown.Sort((a, b) => CompareApps(a, b, mode));
            }
            hover = -1;
            scroll = 0;
            Invalidate();
        }

        internal static int CompareApps(AppEntry a, AppEntry b, int mode)
        {
            int cmp = mode == 1 ? b.Uses.CompareTo(a.Uses) :
                mode == 2 ? b.Installed.CompareTo(a.Installed) : 0;
            return cmp != 0 ? cmp : StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
        }

        void RequestIcon(AppEntry a)
        {
            if (icons.ContainsKey(a.Target)) return;
            icons[a.Target] = null; // marks it as requested so it is asked for once
            string target = a.Target;
            IconLoader.Request(() => Shell.GetImage(target, IconPx, true), bmp =>
            {
                if (bmp == null) return;
                if (IsDisposed || !icons.ContainsKey(target)) { bmp.Dispose(); return; }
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
            if (a.Target == null) { folder = a.Name; Filter(); box.Focus(); return; }
            DockState.Set("uses:" + a.Target, (a.Uses + 1).ToString());
            Hide();
            AppCatalog.OpenPath(a.Target);
        }

        int Columns() { return Math.Max(1, (ClientSize.Width - 80) / TileW); }

        int MaxScroll()
        {
            int rows = (shown.Count + Columns() - 1) / Columns();
            int content = TopY + rows * TileH + Foot;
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
            if (backdrop != null)
            {
                g.DrawImage(backdrop, ClientRectangle);
                using (var shade = new SolidBrush(Color.FromArgb(176, BackColor))) g.FillRectangle(shade, ClientRectangle);
            }
            TextRenderer.DrawText(g, folder ?? "Applications", labelFont, new Rectangle(100, 9, Width - 200, 26), ForeColor, TextFormatFlags.HorizontalCenter);
            var footer = new Rectangle(Width / 2 - 140, Height - 50, 280, 40);
            Theme.FillRounded(g, dragging ? Theme.Current.Accent : Color.FromArgb(65, 66, 75), footer, 15);
            TextRenderer.DrawText(g, "Drop here to pin to Dock", labelFont, footer, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            g.SetClip(new Rectangle(0, TopY, Width, Math.Max(1, Height - TopY - Foot)));
            tiles.Clear();
            int cols = Columns();
            int left = (ClientSize.Width - cols * TileW) / 2;
            for (int i = 0; i < shown.Count; i++)
            {
                int c = i % cols, r = i / cols;
                var tile = new RectangleF(left + c * TileW, TopY + r * TileH - scroll, TileW, TileH);
                tiles.Add(tile);          // every tile is kept, so tiles[i] is shown[i]; off-screen ones are not drawn
                if (tile.Bottom < TopY || tile.Top > ClientSize.Height - Foot) continue;
                if (i == hover) Theme.FillRounded(g, Color.FromArgb(52, 52, 62), tile, 16);

                var ir = new RectangleF(tile.X + (TileW - IconPx) / 2f, tile.Y + 10, IconPx, IconPx);
                Bitmap bmp;
                if (shown[i].Target == null) Glyphs.Folder(g, ir, null, null);
                else if (icons.TryGetValue(shown[i].Target, out bmp) && bmp != null)
                    g.DrawImage(bmp, ir);
                else
                {
                    RequestIcon(shown[i]);
                    Theme.FillRounded(g, Color.FromArgb(72, 72, 82), ir, 14);
                }

                var lr = new RectangleF(tile.X + 4, tile.Y + 10 + IconPx + 10, TileW - 8, 40);
                Theme.DrawText(g, shown[i].Name, labelFont, Color.White, lr, StringAlignment.Center, StringAlignment.Near);
            }
            if (shown.Count == 0)
            {
                var empty = new RectangleF(0, TopY, ClientSize.Width, 30);
                Theme.DrawText(g, all.Count == 0 ? "Loading apps..." : "No apps match", labelFont, Color.FromArgb(150, 150, 160), empty, StringAlignment.Center, StringAlignment.Near);
            }
            g.ResetClip();
            // drawn last, so scrolled tiles never cover the buttons
            WindowButtons.Draw(g, lights, Form.ActiveForm == this, lightsHot, new[] { true, true, false }, 1);
        }

        int TileAt(Point p)
        {
            if (p.Y < TopY || p.Y > Height - Foot) return -1;
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i].Contains(p.X, p.Y)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pressed != null && pressed.Target != null && !dragging &&
                (Math.Abs(start.X - e.X) > 6 || Math.Abs(start.Y - e.Y) > 6))
            {
                dragging = true;
                Cursor = Cursors.Hand;
                Invalidate();
            }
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
            if (e.Button == MouseButtons.Right)
            {
                int index = TileAt(e.Location);
                if (index >= 0 && shown[index].Folder != null)
                {
                    DockState.Set("group:" + shown[index].Target, null);
                    folder = null;
                    Filter();
                }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            int b = WindowButtons.HitTest(lights, e.Location);
            if (b == WindowButtons.Close || b == WindowButtons.Minimize) { Hide(); return; }
            if (b == WindowButtons.Zoom) return;
            int i = TileAt(e.Location);
            if (i >= 0 && i < shown.Count) { pressed = shown[i]; start = e.Location; Capture = true; }
            else if (!box.Bounds.Contains(e.Location)) Hide();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var image in icons.Values) if (image != null) image.Dispose();
                icons.Clear();
                labelFont.Dispose();
                if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var item = pressed;
            pressed = null;
            Capture = false;
            Cursor = Cursors.Default;
            bool moved = dragging;
            dragging = false;
            Invalidate();
            if (item == null) return;
            int i = TileAt(e.Location);
            if (!moved) { if (i >= 0 && shown[i] == item) Launch(item); return; }
            if (App.Dock.ContainsDock(PointToScreen(e.Location)) || new Rectangle(Width / 2 - 140, Height - 50, 280, 40).Contains(e.Location))
            {
                if (!App.Cfg.Pins.Any(p => p.Target == item.Target)) App.Dock.AddPin(item.Target, item.Name);
                Hide();
            }
            else if (i >= 0 && shown[i] != item)
            {
                var dest = shown[i];
                string name = dest.Target == null ? dest.Name : dest.Folder;
                if (name == null)
                {
                    grouping = true;
                    try { name = InputDialog.Ask("New app folder", "Folder name", "Apps"); }
                    finally { grouping = false; }
                    if (string.IsNullOrWhiteSpace(name) || name.Contains("\t")) return;
                    DockState.Set("group:" + dest.Target, name);
                }
                DockState.Set("group:" + item.Target, name);
                Filter();
            }
        }
    }
}
