// WinDock - Search (SPEC 5): a box in the middle of the screen. It finds apps first, then files from Desktop,
// Documents and Downloads, then settings pages. Arrow keys move, Enter opens, Esc closes.
// Files are listed by a background scan (top level of those folders only, capped), refreshed every few minutes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace WinDock
{
    public class SearchWindow : Form
    {
        const int PanelW = 620, TopStrip = 30, BoxH = 74, RowH = 46, MaxRows = 8, MaxFiles = 3000;
        static readonly TimeSpan RescanAfter = TimeSpan.FromMinutes(5);

        class Result
        {
            public string Title, Sub;
            public Action Open;
        }

        class FileHit
        {
            public string Name, Path, Folder;
        }

        readonly TextBox box = new TextBox();
        readonly Font titleFont = Theme.MakeFont(16f, FontStyle.Regular);
        readonly Font subFont = Theme.MakeFont(12f, FontStyle.Regular);
        readonly List<AppEntry> apps = new List<AppEntry>();
        readonly List<FileHit> files = new List<FileHit>();
        readonly List<Result> results = new List<Result>();
        List<SettingsPage> pages;
        DateTime appsScanned = DateTime.MinValue, filesScanned = DateTime.MinValue;
        bool scanningApps, scanningFiles;
        int selected;
        readonly RectangleF[] lights = WindowButtons.Rects(14, 9, 1);   // close and minimise dismiss it; zoom does nothing here
        bool lightsHot;

        public SearchWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(36, 36, 42);
            ForeColor = Color.White;

            box.BorderStyle = BorderStyle.None;
            box.BackColor = BackColor;
            box.ForeColor = Color.White;
            box.Font = Theme.MakeFont(22f, FontStyle.Regular);
            box.SetBounds(20, TopStrip + 6, PanelW - 40, 36);
            box.TextChanged += (s, e) => Filter();
            box.KeyDown += (s, e) => BoxKey(e);
            Controls.Add(box);

            Deactivate += (s, e) => { if (Visible) Hide(); };
        }

        /// <summary>Shows Search in the upper middle of the screen the mouse is on.</summary>
        public void Open()
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).Bounds;
            Location = new Point(area.Left + (area.Width - PanelW) / 2, area.Top + area.Height / 5);
            box.Text = "";
            if (pages == null) pages = Pages.All();   // built once: the settings page list does not change
            if (!scanningApps && DateTime.Now - appsScanned > TimeSpan.FromMinutes(2)) ScanApps();
            if (!scanningFiles && DateTime.Now - filesScanned > RescanAfter) ScanFiles();
            Filter();
            Show();
            Apps.Activate(Handle);
            box.Focus();
        }

        void ScanApps()
        {
            scanningApps = true;
            IconLoader.Request(AppCatalog.Scan, list =>
            {
                scanningApps = false;
                appsScanned = DateTime.Now;
                apps.Clear();
                apps.AddRange(list);
                Filter();
            });
        }

        void ScanFiles()
        {
            scanningFiles = true;
            IconLoader.Request(ScanUserFiles, list =>
            {
                scanningFiles = false;
                filesScanned = DateTime.Now;
                files.Clear();
                files.AddRange(list);
                Filter();
            });
        }

        static List<FileHit> ScanUserFiles()
        {
            var list = new List<FileHit>();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] folders =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Path.Combine(home, "Documents"),
                Path.Combine(home, "Downloads")
            };
            foreach (string dir in folders)
            {
                if (!Directory.Exists(dir)) continue;
                string folderName = Path.GetFileName(dir.TrimEnd('\\'));
                try
                {
                    foreach (string p in Directory.EnumerateFileSystemEntries(dir))
                    {
                        string name = Path.GetFileName(p);
                        if (name.StartsWith(".", StringComparison.Ordinal) || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                        list.Add(new FileHit { Name = name, Path = p, Folder = folderName });
                        if (list.Count >= MaxFiles) return list;
                    }
                }
                catch (Exception ex) { Log.Write("file scan " + dir + ": " + ex.Message); }
            }
            return list;
        }

        void Filter()
        {
            results.Clear();
            selected = 0;
            string q = box.Text.Trim();
            if (q.Length > 0)
            {
                foreach (AppEntry a in Matcher.Rank(apps, x => x.Name, q))
                {
                    AppEntry app = a;
                    results.Add(new Result { Title = app.Name, Sub = "Application", Open = () => AppCatalog.OpenPath(app.Target) });
                }
                foreach (FileHit f in Matcher.Rank(files, x => x.Name, q))
                {
                    FileHit file = f;
                    results.Add(new Result { Title = file.Name, Sub = file.Folder, Open = () => AppCatalog.OpenPath(file.Path) });
                }
                if (pages != null)
                {
                    foreach (SettingsPage p in Matcher.Rank(pages, x => x.Title, q))
                    {
                        SettingsPage page = p;
                        results.Add(new Result
                        {
                            Title = page.Title,
                            Sub = "Settings",
                            Open = () => { if (page.OpensUri != null) AppCatalog.OpenPath(page.OpensUri); else App.ShowSettings(page.Id); }
                        });
                    }
                }
            }
            int rows = Math.Min(results.Count, MaxRows);
            Size = new Size(PanelW, BoxH + 14 + rows * RowH + (rows > 0 ? 8 : 0));
            Invalidate();
        }

        void BoxKey(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Escape:
                    Hide();
                    break;
                case Keys.Enter:
                    if (results.Count > 0) Run(results[selected]);
                    break;
                case Keys.Down:
                    if (selected < Math.Min(results.Count, MaxRows) - 1) { selected++; Invalidate(); }
                    break;
                case Keys.Up:
                    if (selected > 0) { selected--; Invalidate(); }
                    break;
                default:
                    return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        void Run(Result r)
        {
            Hide();
            r.Open();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.HighQuality(g);
            g.Clear(BackColor);
            WindowButtons.Draw(g, lights, Form.ActiveForm == this, lightsHot, new[] { true, true, false }, 1);
            int rows = Math.Min(results.Count, MaxRows);
            if (rows == 0)
            {
                if (box.Text.Trim().Length == 0)
                    Theme.DrawText(g, "Type to search apps, files and settings", subFont, Color.FromArgb(150, 150, 160),
                        new RectangleF(20, BoxH + 2, PanelW - 40, 24), StringAlignment.Near, StringAlignment.Center);
                else
                    Theme.DrawText(g, "No results", subFont, Color.FromArgb(150, 150, 160),
                        new RectangleF(20, BoxH + 2, PanelW - 40, 24), StringAlignment.Near, StringAlignment.Center);
                return;
            }
            for (int i = 0; i < rows; i++)
            {
                var rr = new RectangleF(8, BoxH + 8 + i * RowH, PanelW - 16, RowH - 4);
                if (i == selected) Theme.FillRounded(g, Color.FromArgb(64, 98, 180), rr, 8);
                Theme.DrawText(g, results[i].Title, titleFont, Color.White, new RectangleF(rr.X + 12, rr.Y + 3, rr.Width - 24, 22), StringAlignment.Near, StringAlignment.Center);
                Theme.DrawText(g, results[i].Sub, subFont, Color.FromArgb(170, 170, 180), new RectangleF(rr.X + 12, rr.Y + 23, rr.Width - 24, 16), StringAlignment.Near, StringAlignment.Center);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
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
            int rows = Math.Min(results.Count, MaxRows);
            for (int i = 0; i < rows; i++)
            {
                var rr = new RectangleF(8, BoxH + 8 + i * RowH, PanelW - 16, RowH - 4);
                if (rr.Contains(e.Location)) { Run(results[i]); return; }
            }
        }
    }
}
