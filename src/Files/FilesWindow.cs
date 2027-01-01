// Files runs in a separate process. Opening more folders reuses that process.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace WinDock
{
    sealed class FilesWindow : Form
    {
        const string Caption = "WinDock Files";
        readonly ListView list = new ListView { Dock = DockStyle.Fill, FullRowSelect = true, HideSelection = false, View = View.Details };
        readonly TextBox filter = new TextBox { Width = 164, AccessibleName = "Filter folder" };
        readonly Label title = new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        readonly Stack<string> back = new Stack<string>(), forward = new Stack<string>();
        readonly List<FileSystemInfo> items = new List<FileSystemInfo>();
        readonly RectangleF[] lights = WindowButtons.Rects(14, 15, 1);
        readonly ImageList icons = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(56, 56) };
        readonly ImageList small = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(20, 20) };
        string folder;
        int column, generation;
        bool reverse;

        [StructLayout(LayoutKind.Sequential)]
        struct CopyData { public IntPtr Tag; public int Length; public IntPtr Data; }
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
        static extern IntPtr SendPath(IntPtr h, int msg, IntPtr w, ref CopyData data, uint flags, uint timeout, out IntPtr answer);

        public static void CloseForSetup()
        {
            // Wait for the installed Files process to release the executable before replacing it.
            var closing = new HashSet<int>();
            Native.EnumWindows((h, data) =>
            {
                if (Native.WindowText(h) != Caption) return true;
                int pid;
                Native.GetWindowThreadProcessId(h, out pid);
                try
                {
                    using (var process = Process.GetProcessById(pid))
                        if (string.Equals(process.MainModule.FileName, Installer.InstalledExe, StringComparison.OrdinalIgnoreCase))
                            { closing.Add(pid); Apps.Close(h); }
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
                return true;
            }, IntPtr.Zero);
            foreach (int pid in closing)
            {
                try
                {
                    using (var process = Process.GetProcessById(pid))
                        if (!process.WaitForExit(8000)) throw new IOException("Files is still active. Finish file operations and try again.");
                }
                catch (ArgumentException) { } // already exited
            }
        }

        public static void Launch(string path)
        {
            Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--files" +
                (string.IsNullOrEmpty(path) ? "" : " \"" + path.TrimEnd('\\') + "\\\\\"")) { UseShellExecute = false });
        }

        public static int Run(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            try { path = Path.GetFullPath(path); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Caption); return 1; }
            if (!Directory.Exists(path)) { MessageBox.Show("The folder could not be opened.", Caption); return 1; }
            bool first;
            using (var mutex = new Mutex(false, @"Local\WinDock.Files", out first))
            {
                if (!first)
                {
                    IntPtr h = IntPtr.Zero;
                    for (int i = 0; i < 30 && h == IntPtr.Zero; i++)
                    {
                        h = Native.FindWindow(null, Caption);
                        if (h == IntPtr.Zero) Thread.Sleep(60);
                    }
                    if (h == IntPtr.Zero) return 1;
                    int pid; Native.GetWindowThreadProcessId(h, out pid);
                    using (var other = Process.GetProcessById(pid))
                        if (!other.ProcessName.Equals("WinDock", StringComparison.OrdinalIgnoreCase)) return 1;
                    Native.AllowSetForegroundWindow(pid);
                    var data = new CopyData { Tag = (IntPtr)1, Data = Marshal.StringToHGlobalUni(path), Length = (path.Length + 1) * 2 };
                    IntPtr answer;
                    try { return SendPath(h, 0x4A, IntPtr.Zero, ref data, 2, 3000, out answer) == IntPtr.Zero ? 1 : 0; }
                    finally { Marshal.FreeHGlobal(data.Data); }
                }
                Application.EnableVisualStyles();
                Theme.Cfg = Config.Load();
                var firstWindow = new FilesWindow(path);
                IconLoader.Start();
                firstWindow.Show();
                Application.Run();
                return 0;
            }
        }

        internal FilesWindow(string path)
        {
            Text = Caption;
            FormBorderStyle = FormBorderStyle.None;
            MinimumSize = new Size(680, 360);
            Size = new Size(920, 610);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            var p = Theme.Current;
            BackColor = p.WindowBg; ForeColor = p.Text;
            list.BackColor = p.CardBg; list.ForeColor = p.Text; list.BorderStyle = BorderStyle.None;
            list.Columns.Add("Name", 300); list.Columns.Add("Date modified", 162);
            list.Columns.Add("Size", 110); list.Columns.Add("Kind", 110);
            // Materialise both native lists before adding images that are disposed by the loader.
            if (icons.Handle == IntPtr.Zero || small.Handle == IntPtr.Zero) throw new InvalidOperationException("Image lists could not be created.");
            list.SmallImageList = small; list.LargeImageList = icons;
            list.ColumnClick += (s, e) => { reverse = column == e.Column && !reverse; column = e.Column; RenderList(); };
            list.ItemActivate += (s, e) => OpenItem();
            list.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) ContextActions(e.Location); };
            var sidebar = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 164, AutoScroll = true, BackColor = p.SidebarBg,
                FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(6, 12, 0, 0) };
            AddPlace(sidebar, "Home", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            AddPlace(sidebar, "Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            AddPlace(sidebar, "Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            AddPlace(sidebar, "Downloads", UserFiles.Downloads());
            AddPlace(sidebar, "Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            AddPlace(sidebar, "Music", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
            AddPlace(sidebar, "Videos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
            foreach (var drive in Directory.GetLogicalDrives()) AddPlace(sidebar, drive, drive);
            Controls.Add(list); Controls.Add(sidebar);
            Padding = new Padding(5, 46, 5, 5);
            AddButton("‹", 84, () => History(back, forward));
            AddButton("›", 122, () => History(forward, back));
            AddButton("↑", 160, Up);
            AddButton("View", 198, () => list.View = list.View == View.Details ? View.LargeIcon : View.Details);
            title.SetBounds(246, 9, Width - 450, 27); title.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            filter.Location = new Point(Width - 182, 12); filter.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            filter.TextChanged += (s, e) => RenderList();
            Controls.Add(title); Controls.Add(filter);
            MouseMove += (s, e) => Invalidate(new Rectangle(0, 0, 80, 44));
            MouseLeave += (s, e) => Invalidate();
            MouseDown += (s, e) =>
            {
                switch (WindowButtons.HitTest(lights, e.Location))
                {
                    case 0: Close(); break;
                    case 1: WindowState = FormWindowState.Minimized; break;
                    case 2: WindowState = WindowState == FormWindowState.Normal ? FormWindowState.Maximized : FormWindowState.Normal; break;
                }
            };
            Disposed += (s, e) => { icons.Dispose(); small.Dispose(); };
            FormClosed += (s, e) =>
            {
                if (Application.OpenForms.OfType<FilesWindow>().Count(x => x != this) == 0) Application.ExitThread();
            };
            Shown += (s, e) => { Native.SetDwmInt(Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 2); Navigate(path, true); };
        }

        void AddPlace(Control parent, string name, string path)
        {
            var b = new Button { Text = name, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, Width = 132, Height = 29 };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (s, e) => Navigate(path, true);
            parent.Controls.Add(b);
        }

        void AddButton(string text, int left, Action click)
        {
            var b = new Button { Text = text, Bounds = new Rectangle(left, 9, 38, 27), FlatStyle = FlatStyle.Flat };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (s, e) => click();
            Controls.Add(b);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x4A && m.LParam != IntPtr.Zero)
            {
                var data = (CopyData)Marshal.PtrToStructure(m.LParam, typeof(CopyData));
                if (data.Tag == (IntPtr)1 && data.Length >= 4 && data.Length <= 65536 && data.Data != IntPtr.Zero)
                {
                    string path = Marshal.PtrToStringUni(data.Data, data.Length / 2 - 1);
                    BeginInvoke(new Action(() => { Navigate(path, true); Apps.Activate(Handle); }));
                    m.Result = (IntPtr)1;
                }
                return;
            }
            base.WndProc(ref m);
            if (m.Msg != Native.WM_NCHITTEST || (int)m.Result != Native.HTCLIENT) return;
            Point pt = PointToClient(Cursor.Position);
            if (pt.X > Width - 7 && pt.Y > Height - 7) m.Result = (IntPtr)Native.HTBOTTOMRIGHT;
            else if (pt.Y < 45 && pt.X >= 80) m.Result = (IntPtr)Native.HTCAPTION;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.HighQuality(e.Graphics);
            WindowButtons.Draw(e.Graphics, lights, ActiveForm == this, WindowButtons.Hot(lights, PointToClient(Cursor.Position)), new[] { true, true, true }, 1);
        }

        void History(Stack<string> from, Stack<string> to)
        {
            if (from.Count == 0 || folder == null) return;
            string previous = folder;
            if (Navigate(from.Peek(), false)) { from.Pop(); to.Push(previous); }
        }

        void Up()
        {
            if (folder == null) return;
            var parent = Directory.GetParent(folder);
            if (parent != null) Navigate(parent.FullName, true);
        }

        bool Navigate(string path, bool remember)
        {
            try
            {
                var dir = new DirectoryInfo(path);
                var next = dir.EnumerateFileSystemInfos().Where(x => UserFiles.Visible(x.Name, x.Attributes)).ToList();
                if (remember && folder != null && folder != dir.FullName) { back.Push(folder); forward.Clear(); }
                folder = dir.FullName;
                title.Text = folder;
                items.Clear(); items.AddRange(next);
                if (filter.Text.Length > 0) filter.Clear(); else RenderList();
                list.Focus();
                return true;
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, Caption); return false; }
        }

        static long LengthOf(FileSystemInfo x) { return x is FileInfo ? ((FileInfo)x).Length : -1; }
        static string Kind(FileSystemInfo x) { return x is DirectoryInfo ? "Folder" : x.Extension.TrimStart('.').ToUpperInvariant(); }

        void RenderList()
        {
            int request = ++generation;
            list.BeginUpdate();
            try
            {
                list.Items.Clear(); icons.Images.Clear(); small.Images.Clear();
                var visible = items.Where(x => x.Name.IndexOf(filter.Text, StringComparison.OrdinalIgnoreCase) >= 0);
                IEnumerable<FileSystemInfo> ordered = column == 1 ? visible.OrderBy(x => x.LastWriteTime) :
                    column == 2 ? visible.OrderBy(LengthOf) : column == 3 ? visible.OrderBy(Kind) : visible.OrderBy(x => x.Name);
                foreach (var x in reverse ? ordered.Reverse() : ordered)
                {
                    var row = new ListViewItem(new[] { x.Name, x.LastWriteTime.ToString("g"),
                        x is FileInfo ? LengthOf(x).ToString("N0") : "", Kind(x) }) { Tag = x };
                    list.Items.Add(row);
                }
            }
            finally { list.EndUpdate(); }
            LoadIcon(request, 0);
        }

        void LoadIcon(int request, int index)
        {
            if (IsDisposed || generation != request || index >= list.Items.Count || index >= 512) return;
            var row = list.Items[index];
            string path = ((FileSystemInfo)row.Tag).FullName;
            IconLoader.Request(() => Shell.GetImage(path, 56, false), image =>
            {
                using (image)
                {
                    if (IsDisposed || request != generation) return;
                    if (image != null)
                    {
                        icons.Images.Add(image); small.Images.Add(image);
                        row.ImageIndex = icons.Images.Count - 1;
                    }
                }
                LoadIcon(request, index + 1);
            });
        }

        FileSystemInfo Selected { get { return list.SelectedItems.Count == 0 ? null : (FileSystemInfo)list.SelectedItems[0].Tag; } }

        void OpenItem()
        {
            var entry = Selected;
            if (entry is DirectoryInfo) Navigate(entry.FullName, true);
            else if (entry != null) Shellx.Open(entry.FullName);
        }

        void ChangeName(bool create)
        {
            var entry = Selected;
            if (folder == null || (!create && entry == null)) return;
            string name = InputDialog.Ask(create ? "New folder" : "Rename", "Name", create ? "New folder" : entry.Name);
            if (name == null) return;
            if (!ValidName(name)) { MessageBox.Show("Choose a valid file or folder name.", Caption); return; }
            try
            {
                string path = Path.Combine(folder, name);
                if (create && Directory.Exists(path)) throw new IOException("A folder with this name already exists.");
                if (create) Directory.CreateDirectory(path);
                else if (entry is DirectoryInfo) Directory.Move(entry.FullName, path);
                else File.Move(entry.FullName, path);
                Navigate(folder, false);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, Caption); }
        }

        string[] Selection()
        {
            return list.SelectedItems.Cast<ListViewItem>().Select(x => ((FileSystemInfo)x.Tag).FullName).ToArray();
        }

        internal static bool ValidName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.EndsWith(".") || name.EndsWith(" ")) return false;
            string stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
            return !System.Text.RegularExpressions.Regex.IsMatch(stem, @"^(CON|PRN|NUL|AUX|COM[1-9]|LPT[1-9])$");
        }

        static void WithClipboard(Action operation)
        {
            try { operation(); }
            catch (ExternalException) { MessageBox.Show("The clipboard is busy. Try again.", Caption); }
        }

        void Copy(bool cut)
        {
            var files = new StringCollection();
            files.AddRange(Selection());
            if (files.Count == 0) return;
            var data = new DataObject();
            data.SetFileDropList(files);
            data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(cut ? 2 : 1)));
            WithClipboard(() => Clipboard.SetDataObject(data, true));
        }

        void Paste() { WithClipboard(PasteFiles); }

        void PasteFiles()
        {
            if (folder == null || !Clipboard.ContainsFileDropList()) return;
            var effect = Clipboard.GetData("Preferred DropEffect") as MemoryStream;
            bool move = effect != null && effect.Length >= 4 && BitConverter.ToInt32(effect.ToArray(), 0) == 2;
            var paths = Clipboard.GetFileDropList().Cast<string>().ToArray();
            if (paths.Length == 0) return;
            Shellx.CopyOrMove(paths, folder, Handle, move);
            Navigate(folder, false);
        }

        void Trash()
        {
            var paths = Selection();
            if (paths.Length == 0) return;
            Shellx.Recycle(paths, Handle);
            Navigate(folder, false);
        }

        void ContextActions(Point point)
        {
            var menu = Menus.Create();
            var row = list.GetItemAt(point.X, point.Y);
            if (row != null)
            {
                if (!row.Selected) { list.SelectedItems.Clear(); row.Selected = true; }
                string path = ((FileSystemInfo)row.Tag).FullName;
                Menus.Item(menu, "Open", OpenItem);
                Menus.Item(menu, "Copy Path", () => WithClipboard(() => Clipboard.SetText(path)));
                Menus.Item(menu, "Show in Explorer", () => Shellx.ShowInExplorer(path));
                Menus.Item(menu, "Rename", () => ChangeName(false));
                Menus.Item(menu, "Move to Trash", Trash);
            }
            else
            {
                Menus.Item(menu, "Paste", Paste);
                Menus.Item(menu, "New Folder", () => ChangeName(true));
                Menus.Item(menu, "Open in Explorer", () => Shellx.Open(folder));
            }
            menu.Show(list, point);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (folder == null && key != (Keys.Control | Keys.W)) return base.ProcessCmdKey(ref msg, key);
            if (filter.Focused && key != Keys.Escape && key != Keys.Enter && key != (Keys.Control | Keys.W))
                return base.ProcessCmdKey(ref msg, key);
            switch (key)
            {
                case Keys.Enter: if (filter.Focused) list.Focus(); else OpenItem(); break;
                case Keys.Escape: filter.Clear(); list.Focus(); break;
                case Keys.F2: ChangeName(false); break;
                case Keys.Delete: Trash(); break;
                case Keys.Control | Keys.Shift | Keys.N: ChangeName(true); break;
                case Keys.Control | Keys.C: Copy(false); break;
                case Keys.Control | Keys.X: Copy(true); break;
                case Keys.Control | Keys.V: Paste(); break;
                case Keys.Back: case Keys.Alt | Keys.Left: History(back, forward); break;
                case Keys.Alt | Keys.Right: History(forward, back); break;
                case Keys.Alt | Keys.Up: Up(); break;
                case Keys.Control | Keys.N: new FilesWindow(folder).Show(); break;
                case Keys.Control | Keys.W: Close(); break;
                case Keys.Control | Keys.D1: list.View = View.LargeIcon; break;
                case Keys.Control | Keys.D2: list.View = View.Details; break;
                case Keys.Control | Keys.F: filter.Focus(); filter.SelectAll(); break;
                case Keys.F5: Navigate(folder, false); break;
                default: return base.ProcessCmdKey(ref msg, key);
            }
            return true;
        }
    }
}
