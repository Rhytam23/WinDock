// WinDock - entry point, single instance, command-line switches, safe quit (SPEC section 1).
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("WinDock")]
[assembly: System.Reflection.AssemblyProduct("WinDock")]
[assembly: System.Reflection.AssemblyDescription("A dock and desktop shell for Windows")]
[assembly: System.Reflection.AssemblyCopyright("MIT licence")]
[assembly: System.Reflection.AssemblyVersion("0.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.1.0.0")]

namespace WinDock
{
    public static class Program
    {
        public const string MutexName = "Local\\WinDock.SingleInstance";
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

        [STAThread]
        public static int Main(string[] args)
        {
            string sw = args.Length > 0 ? args[0].ToLowerInvariant().TrimStart('/', '-') : "";
            if (sw == "install" || sw == "uninstall" || sw == "restore" || sw == "quit") AttachConsole(-1);
            switch (sw)
            {
                case "restart":
                    // Wait for the old instance to finish restoring both work-area reservations.
                    int previous;
                    if (args.Length != 2 || !int.TryParse(args[1], out previous) || previous <= 0) return 1;
                    try
                    {
                        using (var process = Process.GetProcessById(previous))
                            if (!process.WaitForExit(10000)) return 1;
                    }
                    catch (ArgumentException) { } // already exited
                    break;
                case "files": return FilesWindow.Run(args.Length > 1 ? args[1] : null);
                case "restore":
                    if (!QuitRunning(8000)) return 1;
                    bool restored = Taskbar.Restore();
                    DockWindow.RemoveStaleAppBar();
                    return restored ? 0 : 1;
                case "quit":
                    return QuitRunning(8000) ? 0 : 1;
                case "install":
                    Application.EnableVisualStyles();
                    return Installer.Install(args);
                case "uninstall":
                    Application.EnableVisualStyles();
                    return Installer.Uninstall(args);
            }

            bool created;
            var mutex = new Mutex(true, MutexName, out created);
            if (!created)
            {
                // already running: show its Settings window instead of starting twice
                PostToRunning("WinDock.ShowSettings");
                return 0;
            }
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log.Write("error: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                {
                    Log.Write("fatal: " + e.ExceptionObject);
                    Taskbar.Restore();
                    DockWindow.RemoveStaleAppBar();
                };
                App.Run(sw == "settings");
            }
            catch (Exception ex)
            {
                Log.Write("startup or application loop: " + ex);
                App.Cleanup();
                MessageBox.Show("WinDock stopped unexpectedly. " + ex.Message + "\n\nIf the taskbar is missing, run WinDock.exe /restore.", "WinDock");
                return 1;
            }
            finally
            {
                App.Cleanup();
                Taskbar.Restore();
                mutex.ReleaseMutex();
                mutex.Dispose();
            }
            return 0;
        }

        /// <summary>Posts a WinDock message to the running copy's hidden message window (title "WinDock", process WinDock.exe).</summary>
        static void PostToRunning(string message)
        {
            int msg = Native.RegisterWindowMessage(message);
            int me = Process.GetCurrentProcess().Id;
            bool sent = false;
            Native.EnumWindows((h, l) =>
            {
                if (Native.WindowText(h) != "WinDock" || !Native.ClassName(h).StartsWith("WindowsForms10")) return true;
                int pid; Native.GetWindowThreadProcessId(h, out pid);
                if (pid == me) return true;
                try { if (!Process.GetProcessById(pid).ProcessName.Equals("WinDock", StringComparison.OrdinalIgnoreCase)) return true; } catch { return true; }
                Native.AllowSetForegroundWindow(pid); // so the running copy may bring its Settings window to the front
                Native.PostMessage(h, msg, IntPtr.Zero, IntPtr.Zero);
                sent = true;
                return true;
            }, IntPtr.Zero);
            if (!sent) Native.PostMessage(Native.HWND_BROADCAST, msg, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>Asks a running WinDock to quit and waits until it has (used by Install/Uninstall).</summary>
        public static bool QuitRunning(int timeoutMs)
        {
            Mutex m;
            if (!Mutex.TryOpenExisting(MutexName, out m)) return true;
            m.Dispose();
            PostToRunning("WinDock.Quit");
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                Thread.Sleep(150);
                if (!Mutex.TryOpenExisting(MutexName, out m)) return true;
                m.Dispose();
            }
            return false;
        }
    }

    /// <summary>The running app: config, dock, Settings, tray icon and the hidden message window.</summary>
    public static class App
    {
        public static Config Cfg;
        public static DockWindow Dock;
        static SettingsWindow settings;
        static NotifyIcon tray;
        static MenuBar bar;
        public static void ApplyGestures() { if (messages != null) messages.ApplyGestures(); }
        public static void ApplyCaptions()
        {
            Captions.Clear();
            if (Cfg.GetBool("windowbuttons", false)) Captions.Sync(Apps.Enumerate());
        }
        public static void ApplyBar() { if (bar != null) bar.RefreshBar(); }
        static MessageWindow messages;
        static FileSystemWatcher watcher;
        static System.Windows.Forms.Timer reloadTimer;
        static bool quitting;

        public static string Version { get { return typeof(App).Assembly.GetName().Version.ToString(3); } }

        public static void Run(bool openSettings)
        {
            Cfg = Config.Load();
            Theme.Cfg = Cfg;
            messages = new MessageWindow();   // also installs the UI synchronisation context
            IconLoader.Start();
            ApplyTaskbar();

            Dock = new DockWindow(Cfg);
            Dock.Start();
            bar = new MenuBar();
            ApplyBar();
            Keyboard.TapOpensLauncher = Cfg.Get("winkey", "launcher") != "start";
            Keyboard.Install(messages, OpenLauncher, OpenSearch);
            ApplyGestures();

            tray = new NotifyIcon { Icon = Glyphs.MakeIcon(32), Text = "WinDock", Visible = true };
            var menu = Menus.Create();
            Menus.Item(menu, "WinDock Settings…", () => ShowSettings(null));
            Menus.Sep(menu);
            Menus.Item(menu, "Quit WinDock", Quit);
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowSettings(null); };

            WatchConfig();
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) => { if (e.Category == Microsoft.Win32.UserPreferenceCategory.General) ThemeChanged(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, e) => { if (Dock != null) Dock.ApplySettings(); };
            Microsoft.Win32.SystemEvents.SessionEnding += (s, e) => { Taskbar.Restore(); };
            Microsoft.Win32.SystemEvents.SessionSwitch += (s, e) => { Keyboard.Reset(); if (bar != null) bar.ResetClipboard(); };
            Application.ApplicationExit += (s, e) => Cleanup();
            if (openSettings) ShowSettings(null);
            Application.Run();
        }

        public static void ApplyTaskbar()
        {
            if (Cfg.GetBool("hide-taskbar", true)) Taskbar.Hide(); else Taskbar.Restore();
            if (Dock != null) Dock.ApplySettings();
        }

        public static void ThemeChanged()
        {
            Theme.Reset();
            if (Dock != null) { Dock.ReloadIcons(); Dock.Wake(); }
            if (settings != null && !settings.IsDisposed) settings.ThemeChanged();
        }

        public static void SettingsChanged()
        {
            if (Cfg != null) Keyboard.TapOpensLauncher = Cfg.Get("winkey", "launcher") != "start";
            if (settings != null && !settings.IsDisposed) settings.Rebuild();
        }

        public static void ShowSettings(string page)
        {
            if (settings == null || settings.IsDisposed)
            {
                settings = new SettingsWindow(Pages.All());
                settings.Navigate(page ?? "dock");
                settings.Show();
            }
            else if (page != null) settings.Navigate(page);
            if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal;
            settings.Activate();
            Apps.Activate(settings.Handle);
        }

        static LauncherWindow launcher;
        static SearchWindow search;

        /// <summary>Opens the Launcher (SPEC 4). It is created once and then shown and hidden.</summary>
        public static void OpenLauncher()
        {
            if (launcher == null || launcher.IsDisposed) launcher = new LauncherWindow();
            launcher.Open();
        }

        /// <summary>Opens Search (SPEC 5).</summary>
        public static void OpenSearch()
        {
            if (search == null || search.IsDisposed) search = new SearchWindow();
            search.Open();
        }

        public static void DismissOverlays()
        {
            Overview.Dismiss();
            if (launcher != null && launcher.Visible) launcher.Hide();
            if (search != null && search.Visible) search.Hide();
        }

        static void WatchConfig()
        {
            try
            {
                reloadTimer = new System.Windows.Forms.Timer { Interval = 400 };
                reloadTimer.Tick += (s, e) =>
                {
                    reloadTimer.Stop();
                    if (cleaned) return;
                    try
                    {
                        string text = File.ReadAllText(Config.FilePath, System.Text.Encoding.UTF8);
                        if (text == Cfg.LastSavedText) return;
                        bool hidden = Cfg.GetBool("hide-taskbar", true);
                        Cfg.Parse(text);
                        Cfg.LastSavedText = text;
                        Log.Write("config file changed: reloaded dock items");
                        if (hidden != Cfg.GetBool("hide-taskbar", true)) ApplyTaskbar();
                        else Dock.ApplySettings();
                        Dock.ReloadPins();
                        ApplyBar();
                        ApplyCaptions();
                        ApplyGestures();
                        SettingsChanged();
                    }
                    catch (Exception ex) { Log.Write("config reload: " + ex.Message); }
                };
                watcher = new FileSystemWatcher(Config.Dir, "windock.txt") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
                watcher.SynchronizingObject = messages;
                FileSystemEventHandler h = (s, e) =>
                {
                    if (cleaned) return;
                    reloadTimer.Stop();
                    reloadTimer.Start();
                };
                watcher.Changed += h; watcher.Created += h;
                watcher.Renamed += (s, e) => h(s, e);
                watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex) { Log.Write("watch config: " + ex.Message); }
        }

        public static void Quit()
        {
            if (quitting) return;
            quitting = true;
            Cleanup();
            Application.Exit();
        }

        public static void Restart()
        {
            var start = new ProcessStartInfo(Application.ExecutablePath, "/restart " + Process.GetCurrentProcess().Id);
            start.UseShellExecute = false;
            using (Process next = Process.Start(start)) { }
            Quit();
        }

        static bool cleaned;
        internal static void Cleanup()
        {
            if (cleaned) return;
            cleaned = true;
            // One failing optional component must not prevent taskbar recovery.
            Safely(() => { if (watcher != null) watcher.Dispose(); });
            Safely(() => { if (reloadTimer != null) reloadTimer.Dispose(); });
            Safely(Keyboard.Uninstall);
            Safely(() => { if (messages != null) messages.ReleaseGestures(); });
            Safely(Captions.Clear);
            Safely(() => { if (bar != null) { bar.Dispose(); bar = null; } });
            Safely(() => { if (Dock != null) Dock.Shutdown(); });
            Taskbar.Restore();
            Safely(() => { if (tray != null) { tray.Visible = false; tray.Dispose(); } });
            Safely(() => { if (settings != null && !settings.IsDisposed) settings.Close(); });
        }

        static void Safely(Action cleanup)
        {
            try { cleanup(); }
            catch (Exception ex) { Log.Write("shutdown: " + ex.Message); }
        }

        /// <summary>Hidden top-level window: receives "show settings" / "quit" from other copies and Explorer restarts.</summary>
        class MessageWindow : Form
        {
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            static extern bool UnregisterHotKey(IntPtr window, int id);
            bool gestureKeys;

            public void ApplyGestures()
            {
                if (!Cfg.GetBool("gesture-shortcuts", false)) { ReleaseGestures(); return; }
                if (gestureKeys) return;
                const uint modifiers = 0x4007; // no repeat, Ctrl + Alt + Shift
                if (RegisterHotKey(Handle, 41, modifiers, (uint)Keys.PageUp))
                {
                    if (RegisterHotKey(Handle, 42, modifiers, (uint)Keys.PageDown)) { gestureKeys = true; return; }
                    UnregisterHotKey(Handle, 41);
                }
                Log.Write("Gesture shortcuts are already in use.");
            }

            public void ReleaseGestures()
            {
                if (!gestureKeys || !IsHandleCreated) return;
                UnregisterHotKey(Handle, 41);
                UnregisterHotKey(Handle, 42);
                gestureKeys = false;
            }

            readonly int msgShow = Native.RegisterWindowMessage("WinDock.ShowSettings");
            readonly int msgQuit = Native.RegisterWindowMessage("WinDock.Quit");
            readonly int msgTaskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");

            public MessageWindow()
            {
                Text = "WinDock";
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Size = new System.Drawing.Size(1, 1);
                CreateHandle();
            }

            protected override CreateParams CreateParams
            {
                get { var cp = base.CreateParams; cp.ExStyle |= (int)Native.WS_EX_TOOLWINDOW; return cp; }
            }

            protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x312 && gestureKeys)
                {
                    if (m.WParam == (IntPtr)41) Overview.Reveal();
                    if (m.WParam == (IntPtr)42) Overview.Dismiss();
                    return;
                }
                if (m.Msg == msgShow && msgShow != 0) { ShowSettings(null); return; }
                if (m.Msg == msgQuit && msgQuit != 0) { Quit(); return; }
                if (!cleaned && m.Msg == msgTaskbarCreated && msgTaskbarCreated != 0)
                {
                    // Explorer restarted: hide its new taskbar again and re-reserve the dock's space
                    Log.Write("Explorer restarted");
                    if (Cfg.GetBool("hide-taskbar", true)) Taskbar.Hide();
                    else if (Taskbar.IsHiddenByUs) Taskbar.Restore();
                    if (bar != null) bar.RestartShell();
                    if (App.Dock != null) App.Dock.RestartShell();
                }
                if (m.Msg == Native.WM_ENDSESSION && m.WParam != IntPtr.Zero) Taskbar.Restore();
                base.WndProc(ref m);
            }
        }
    }
}
