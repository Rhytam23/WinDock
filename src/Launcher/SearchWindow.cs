// WinDock - Search (SPEC 5): a box in the middle of the screen. It finds apps first, then files from Desktop,
// Documents and Downloads, then settings pages. Arrow keys move, Enter opens, Esc closes.
// Files are listed by a background scan (local subfolders, capped), refreshed every few minutes.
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
            public string Title, Sub, Target;
            public bool File;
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
        int selected, first;
        bool userSelected;
        readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        int generation;
        Bitmap preview;
        string previewTarget;
        const int PreviewSize = 180;

        void Preview()
        {
            string path = selected < results.Count && results[selected].File ? results[selected].Target : null;
            if (path == previewTarget) return;
            previewTarget = path;
            if (preview != null) { preview.Dispose(); preview = null; }
            if (path == null || !Visible) { Fit(); return; }
            int request = generation;
            IconLoader.Request(() => Shell.GetImage(path, PreviewSize, false), image =>
            {
                if (request != generation || path != previewTarget || !Visible)
                {
                    if (image != null) image.Dispose();
                    return;
                }
                if (preview != null) preview.Dispose();
                preview = image;
                Fit();
                Invalidate();
            });
            Fit();
        }

        void Fit()
        {
            int rows = Math.Min(results.Count, MaxRows);
            var area = (Visible ? Screen.FromControl(this) : Screen.FromPoint(Cursor.Position)).WorkingArea;
            int h = BoxH + 14 + rows * RowH + (rows > 0 ? 8 : 20);
            if (preview != null && h + PreviewSize < area.Height - 24) h += PreviewSize;
            Bounds = new Rectangle(area.Left + (area.Width - PanelW) / 2,
                Math.Max(area.Top, Math.Min(area.Top + area.Height / 5, area.Bottom - h - 8)), PanelW, h);
        }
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
            box.TextChanged += (s, e) => { userSelected = false; Filter(); };
            box.KeyDown += (s, e) => BoxKey(e);
            box.MouseWheel += (s, e) => SelectResult(selected - Math.Sign(e.Delta));
            Controls.Add(box);

            VisibleChanged += (s, e) => { if (!Visible) ClearImages(); };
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
                if (Visible) Filter();
            });
        }

        void ScanFiles()
        {
            scanningFiles = true;
            System.Threading.Tasks.Task.Factory.StartNew<List<FileHit>>(ScanUserFiles).ContinueWith(task =>
            {
                scanningFiles = false;
                if (task.IsFaulted) { Log.Write("file scan: " + task.Exception.GetBaseException().Message); return; }
                filesScanned = DateTime.Now;
                files.Clear();
                files.AddRange(task.Result);
                if (Visible) Filter();
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        static List<FileHit> ScanUserFiles()
        {
            var list = new List<FileHit>();
            var roots = new[] {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.DoNotVerify),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify),
                UserFiles.Downloads()
            };
            foreach (string path in UserFiles.Scan(roots, MaxFiles))
                list.Add(new FileHit { Name = Path.GetFileName(path), Path = path, Folder = Path.GetDirectoryName(path) });
            return list;
        }

        internal static int FirstRow(int current, int index)
        {
            return Math.Max(0, Math.Min(index, Math.Max(current, index - MaxRows + 1)));
        }

        void SelectResult(int index)
        {
            userSelected = results.Count > 0;
            UpdateSelection(index);
        }

        void UpdateSelection(int index)
        {
            selected = Math.Max(0, Math.Min(results.Count - 1, index));
            first = Math.Min(FirstRow(first, selected), Math.Max(0, results.Count - MaxRows));
            if (images.Count > 96) ClearImages();
            for (int i = first; i < Math.Min(first + MaxRows, results.Count); i++)
            {
                string target = results[i].Target;
                if (target == null || images.ContainsKey(target)) continue;
                int request = generation;
                images[target] = null;
                IconLoader.Request(() => Shell.GetImage(target, 36, false), bmp =>
                {
                    if (request != generation) { if (bmp != null) bmp.Dispose(); return; }
                    images[target] = bmp;
                    Invalidate();
                });
            }
            Preview();
            Invalidate();
        }

        void ClearImages()
        {
            generation++;
            previewTarget = null;
            if (preview != null) { preview.Dispose(); preview = null; }
            foreach (var image in images.Values) if (image != null) image.Dispose();
            images.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { ClearImages(); titleFont.Dispose(); subFont.Dispose(); }
            base.Dispose(disposing);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            SelectResult(selected - Math.Sign(e.Delta));
        }

        void Filter()
        {
            // A completed scan can insert new rows above the user's keyboard selection.
            Result previous = userSelected && selected < results.Count ? results[selected] : null;
            results.Clear();
            string q = box.Text.Trim();
            if (q.Length > 0)
            {
                foreach (AppEntry a in Matcher.Rank(apps, x => x.Name, q))
                {
                    AppEntry app = a;
                    results.Add(new Result { Title = app.Name, Target = app.Target, Sub = "Application", Open = () => AppCatalog.OpenPath(app.Target) });
                }
                foreach (FileHit f in Matcher.Rank(files, x => x.Name, q))
                {
                    FileHit file = f;
                    results.Add(new Result { Title = file.Name, Target = file.Path, File = true, Sub = file.Folder, Open = () => AppCatalog.OpenPath(file.Path) });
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
            int next = previous == null ? -1 : results.FindIndex(r =>
                r.Target == previous.Target && r.Title == previous.Title && r.Sub == previous.Sub && r.File == previous.File);
            userSelected = next >= 0;
            if (!userSelected) first = 0;
            Fit();
            UpdateSelection(Math.Max(0, next));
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
                    SelectResult(selected + 1);
                    break;
                case Keys.Up:
                    SelectResult(selected - 1);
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
            if (preview != null && Height >= BoxH + rows * RowH + PreviewSize)
            {
                float ratio = Math.Min((PreviewSize - 12f) / preview.Width, (PreviewSize - 12f) / preview.Height);
                float w = preview.Width * ratio, h = preview.Height * ratio;
                g.DrawImage(preview, (Width - w) / 2, Height - PreviewSize + (PreviewSize - h) / 2, w, h);
            }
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
                if (first + i == selected) Theme.FillRounded(g, Color.FromArgb(64, 98, 180), rr, 8);
                Bitmap image;
                string target = results[first + i].Target;
                if (target != null && images.TryGetValue(target, out image) && image != null)
                    g.DrawImage(image, rr.X + 8, rr.Y + 5, 32, 32);
                rr.X += 38; rr.Width -= 38;
                Theme.DrawText(g, results[first + i].Title, titleFont, Color.White, new RectangleF(rr.X + 12, rr.Y + 3, rr.Width - 24, 22), StringAlignment.Near, StringAlignment.Center);
                Theme.DrawText(g, results[first + i].Sub, subFont, Color.FromArgb(170, 170, 180), new RectangleF(rr.X + 12, rr.Y + 23, rr.Width - 24, 16), StringAlignment.Near, StringAlignment.Center);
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
                if (rr.Contains(e.Location)) { Run(results[first + i]); return; }
            }
        }
    }
}
