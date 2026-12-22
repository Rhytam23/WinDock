// WinDock - Search (SPEC 5): a box in the middle of the screen. It finds apps first, then files from Desktop,
// Documents and Downloads, then settings pages. Arrow keys move, Enter opens, Esc closes. Rows show their icons.
// Files are listed by a background scan (those folders and their subfolders, three levels down, capped per folder),
// refreshed every few minutes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace WinDock
{
    public class SearchWindow : Form
    {
        const int PanelW = 620, TopStrip = 30, BoxH = 74, RowH = 46, MaxRows = 8, MaxFilesPerFolder = 1000, MaxDepth = 3;
        const int HintH = 26;     // room for the hint or "No results" line when there are no rows
        const int IconPx = 28, IconLeft = 12, TextLeftWithIcon = 50, TextLeft = 12;
        static readonly TimeSpan RescanAfter = TimeSpan.FromMinutes(5);

        class Result
        {
            public string Title, Sub;
            public string IconTarget;   // what to draw as the icon; null for settings pages
            public Action Open;
        }

        class FileHit
        {
            public string Name, Path, Folder;   // Folder: where it is, e.g. "Documents > Projects"
        }

        class DirToList                       // a folder still to be listed, with how deep it is below its top folder
        {
            public string Path, Label;
            public int Depth;
        }

        readonly TextBox box = new TextBox();
        readonly Font titleFont = Theme.MakeFont(16f, FontStyle.Regular);
        readonly Font subFont = Theme.MakeFont(12f, FontStyle.Regular);
        readonly List<FileHit> files = new List<FileHit>();
        readonly List<Result> results = new List<Result>();
        readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        List<SettingsPage> pages;
        DateTime filesScanned = DateTime.MinValue;
        bool scanningFiles;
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
            if (!scanningFiles && DateTime.Now - filesScanned > RescanAfter) ScanFiles();
            Filter();
            AppCatalog.Refresh(Filter);   // the app list is shared with the Launcher; Filter runs again if it was rescanned
            Show();
            Apps.Activate(Handle);
            box.Focus();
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

        /// <summary>Lists the files and folders in Desktop, Documents and Downloads, breadth first, down to MaxDepth
        /// levels below each. Each of the three folders gets its own cap, so a full Desktop cannot hide Downloads.</summary>
        static List<FileHit> ScanUserFiles()
        {
            var list = new List<FileHit>();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] roots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Path.Combine(home, "Documents"),
                Path.Combine(home, "Downloads")
            };
            foreach (string root in roots)
            {
                if (!Directory.Exists(root)) continue;
                int taken = 0;
                var todo = new Queue<DirToList>();
                todo.Enqueue(new DirToList { Path = root, Label = Path.GetFileName(root.TrimEnd('\\')), Depth = 0 });
                while (todo.Count > 0 && taken < MaxFilesPerFolder)
                {
                    DirToList dir = todo.Dequeue();
                    try
                    {
                        foreach (string p in Directory.EnumerateFileSystemEntries(dir.Path))
                        {
                            string name = Path.GetFileName(p);
                            if (name.StartsWith(".", StringComparison.Ordinal) || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                            list.Add(new FileHit { Name = name, Path = p, Folder = dir.Label });
                            if (++taken >= MaxFilesPerFolder) break;
                            if (dir.Depth < MaxDepth && IsRealFolder(p))
                                todo.Enqueue(new DirToList { Path = p, Label = dir.Label + " > " + name, Depth = dir.Depth + 1 });
                        }
                    }
                    catch (Exception ex) { Log.Write("file scan " + dir.Path + ": " + ex.Message); }
                }
            }
            return list;
        }

        /// <summary>A folder, not a link to one: links are not followed, so a loop cannot trap the scan.</summary>
        static bool IsRealFolder(string p)
        {
            try
            {
                FileAttributes a = File.GetAttributes(p);
                return (a & FileAttributes.Directory) != 0 && (a & FileAttributes.ReparsePoint) == 0;
            }
            catch (Exception) { return false; }
        }

        void Filter()
        {
            results.Clear();
            selected = 0;
            string q = box.Text.Trim();
            if (q.Length > 0)
            {
                foreach (AppEntry a in Matcher.Rank(AppCatalog.Cached, x => x.Name, q))
                {
                    AppEntry app = a;
                    results.Add(new Result { Title = app.Name, Sub = "Application", IconTarget = app.Target, Open = () => AppCatalog.Launch(app) });
                }
                foreach (FileHit f in Matcher.Rank(files, x => x.Name, q))
                {
                    FileHit file = f;
                    results.Add(new Result { Title = file.Name, Sub = file.Folder, IconTarget = file.Path, Open = () => AppCatalog.OpenPath(file.Path) });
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
            int bodyH = rows > 0 ? rows * RowH + 8 : HintH;
            Size = new Size(PanelW, BoxH + 14 + bodyH);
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

        /// <summary>Starts loading a row's icon once. It is drawn when it arrives.</summary>
        void RequestIcon(string target)
        {
            if (icons.ContainsKey(target)) return;
            icons[target] = null;
            IconLoader.Request(() => Shell.GetImage(target, 32, true), bmp =>
            {
                if (bmp == null) return;
                icons[target] = bmp;
                Invalidate();
            });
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
                var hint = new RectangleF(20, BoxH + 14, PanelW - 40, HintH);   // inside the window, below the box
                if (box.Text.Trim().Length == 0)
                    Theme.DrawText(g, "Type to search apps, files and settings", subFont, Color.FromArgb(150, 150, 160),
                        hint, StringAlignment.Near, StringAlignment.Center);
                else
                    Theme.DrawText(g, "No results", subFont, Color.FromArgb(150, 150, 160),
                        hint, StringAlignment.Near, StringAlignment.Center);
                return;
            }
            for (int i = 0; i < rows; i++)
            {
                var rr = new RectangleF(8, BoxH + 8 + i * RowH, PanelW - 16, RowH - 4);
                if (i == selected) Theme.FillRounded(g, Color.FromArgb(64, 98, 180), rr, 8);

                float textLeft = rr.X + TextLeft;
                string target = results[i].IconTarget;
                if (target != null)
                {
                    RequestIcon(target);
                    Bitmap bmp;
                    if (icons.TryGetValue(target, out bmp) && bmp != null)
                        g.DrawImage(bmp, rr.X + IconLeft, rr.Y + (rr.Height - IconPx) / 2f, IconPx, IconPx);
                    textLeft = rr.X + TextLeftWithIcon;
                }
                float textW = rr.Right - textLeft - 12;
                Theme.DrawText(g, results[i].Title, titleFont, Color.White, new RectangleF(textLeft, rr.Y + 3, textW, 22), StringAlignment.Near, StringAlignment.Center);
                Theme.DrawText(g, results[i].Sub, subFont, Color.FromArgb(170, 170, 180), new RectangleF(textLeft, rr.Y + 23, textW, 16), StringAlignment.Near, StringAlignment.Center);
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

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                titleFont.Dispose();
                subFont.Dispose();
                foreach (Bitmap b in icons.Values) if (b != null) b.Dispose();
                icons.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
