// Live smoke checks only for this disposable hosted test branch. No production changes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace WinDock.Tests
{
    public static partial class Program
    {
        static bool HostedDesktop
        {
            get
            {
                return Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") == "github-hosted"
                    && Environment.GetEnvironmentVariable("RUNNER_OS") == "Windows"
                    && Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") == "Rhytam23/WinDock"
                    && Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") == "workflow_dispatch"
                    && Environment.GetEnvironmentVariable("GITHUB_REF") == "refs/heads/test/windows-ed0a86e-20270102";
            }
        }

        static void ExpectLive(bool success, string description)
        {
            Console.WriteLine("DESKTOP " + (success ? "PASS " : "FAIL ") + description);
            Check(success, description);
        }

        static bool Until(Func<bool> predicate, int ms = 8000)
        {
            var timer = Stopwatch.StartNew();
            do
            {
                if (predicate()) return true;
                Application.DoEvents();
                Thread.Sleep(80);
            } while (timer.ElapsedMilliseconds < ms);
            return predicate();
        }

        static List<IntPtr> WindowsOf(Process process, string title)
        {
            var result = new List<IntPtr>();
            if (process.HasExited) return result;
            Native.EnumWindows((h, l) =>
            {
                int pid;
                Native.GetWindowThreadProcessId(h, out pid);
                if (pid == process.Id && Native.IsWindowVisible(h) && (title == null || Native.WindowText(h) == title))
                    result.Add(h);
                return true;
            }, IntPtr.Zero);
            return result;
        }

        delegate bool ChildCallback(IntPtr hwnd, IntPtr data);
        [DllImport("user32.dll")]
        static extern bool EnumChildWindows(IntPtr parent, ChildCallback callback, IntPtr data);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
        static extern IntPtr ReadControl(IntPtr hwnd, int message, IntPtr count, System.Text.StringBuilder text, uint flags, uint timeout, out IntPtr result);

        static bool DisplaysFolder(Process files, string folder)
        {
            var windows = WindowsOf(files, "WinDock Files");
            if (windows.Count != 1) return false;
            bool found = false;
            EnumChildWindows(windows[0], (h, data) =>
            {
                var text = new System.Text.StringBuilder(512);
                IntPtr result;
                ReadControl(h, 0x000D, (IntPtr)text.Capacity, text, 2, 300, out result);
                found = text.ToString().Equals(Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase);
                return !found;
            }, IntPtr.Zero);
            return found;
        }

        static Rectangle BoundsOf(IntPtr handle)
        {
            RECT r;
            return Native.GetWindowRect(handle, out r) ? r.ToRectangle() : Rectangle.Empty;
        }

        static Process LaunchDesktop(string args)
        {
            return Process.Start(new ProcessStartInfo(Path.GetFullPath(@"bin\WinDock.exe"), args) { UseShellExecute = false });
        }

        static void EndChild(Process child)
        {
            if (child != null && !child.HasExited) { child.Kill(); child.WaitForExit(5000); }
        }

        static bool RunSwitch(string args)
        {
            using (var child = LaunchDesktop(args))
            {
                try { return child.WaitForExit(15000) && child.ExitCode == 0; }
                finally { EndChild(child); }
            }
        }

        static int AutoHide(IntPtr taskbar)
        {
            var data = new APPBARDATA { cbSize = Marshal.SizeOf(typeof(APPBARDATA)), hWnd = taskbar };
            return Native.SHAppBarMessage(Native.ABM_GETSTATE, ref data).ToInt32() & Native.ABS_AUTOHIDE;
        }

        static Rectangle WorkArea()
        {
            IntPtr monitor;
            return Native.PrimaryMonitor(out monitor).rcWork.ToRectangle();
        }

        static bool Marker(string name) { return File.Exists(Path.Combine(Config.Dir, name + ".txt")); }
        static bool NoMarkers() { return !Marker("taskbar-hidden") && !Marker("appbar-hwnd") && !Marker("appbar-top"); }

        // Only report measurements of the solid test surface. No screen images leave the VM.
        static int TestPixels(Rectangle region, Bitmap frame, Graphics graphics)
        {
            graphics.CopyFromScreen(region.Location, Point.Empty, region.Size);
            return ColorSamples(frame);
        }

        static int ColorSamples(Bitmap frame)
        {
            int pixels = 0;
            for (int y = 1; y < frame.Height; y += 10)
                for (int x = 1; x < frame.Width; x += 10)
                {
                    var pixel = frame.GetPixel(x, y);
                    if (pixel.R > 100 && pixel.B > 100 && pixel.G < 60) pixels++;
                }
            return pixels;
        }

        static void CheckMotion(Form sample, Rectangle area, bool reverse)
        {
            var target = new RectangleF(area.Right - 72, area.Bottom - 56, 40, 40);
            var counts = new List<int>();
            var drawn = new List<int>();
            using (var frame = new Bitmap(area.Width, area.Height))
            using (var g = Graphics.FromImage(frame))
            {
                int start = TestPixels(area, frame, g);
                if (reverse) Effects.Restore(sample.Handle, target, App.Cfg);
                else Effects.Minimize(sample.Handle, target, App.Cfg);
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 950)
                {
                    Application.DoEvents();
                    var effect = Application.OpenForms.OfType<LayeredForm>().FirstOrDefault();
                    if (effect != null && effect.Surface.Bitmap != null)
                        drawn.Add(ColorSamples(effect.Surface.Bitmap));
                    counts.Add(TestPixels(area, frame, g));
                    Thread.Sleep(5);
                }
                int finish = counts.Last();
                int full = Math.Max(start, finish);
                int middle = counts.Where(c => c > full * .1 && c < full * .9).Distinct().Count();
                string operation = reverse ? "restore" : "minimize";
                Console.WriteLine("DESKTOP genie " + operation + " pixel samples " + start + " to " + finish + ", intermediate sizes " + middle);
                Console.WriteLine("DESKTOP renderer " + operation + " pixel samples " + string.Join(",", drawn.Take(50)));
                Console.WriteLine("DESKTOP display " + operation + " pixel samples " + string.Join(",", counts.Take(50)));
                ExpectLive(drawn.Distinct().Count() >= 3, operation + " generates multiple render sizes");
                ExpectLive(full > 200 && (reverse ? finish > start * 4 : start > finish * 4), operation + " reaches expected visible size");
                ExpectLive(middle >= 2, operation + " shows intermediate animation frames");
                ExpectLive(Native.IsIconic(sample.Handle) != reverse, operation + " reaches expected native window state");
            }
        }

        static void Test_ZHostedMotion()
        {
            if (!HostedDesktop) return;
            App.Cfg = new Config();
            App.Cfg.Parse("minimize-effect = genie");
            Theme.Cfg = App.Cfg;
            PrepareDesktop();
            var area = new Rectangle(60, 60, 560, 400);
            using (var backdrop = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = area, BackColor = Color.Black })
            using (var sample = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(80, 80, 320, 200), BackColor = Color.Magenta })
            {
                backdrop.Show();
                sample.Show();
                FocusTestWindow(sample.Handle);
                sample.TopMost = false;
                sample.Refresh();
                Application.DoEvents();
                Thread.Sleep(200);
                CheckMotion(sample, area, false);
                CheckMotion(sample, area, true);
            }
        }

        static void Observe(string step, Process dock)
        {
            IntPtr fg = Native.GetForegroundWindow();
            int pid; Native.GetWindowThreadProcessId(fg, out pid);
            string name = "unknown";
            try { using (var p = Process.GetProcessById(pid)) name = p.ProcessName; } catch (ArgumentException) { }
            Console.WriteLine("DESKTOP " + step + " fg=" + name + " class=" + Native.ClassName(fg) +
                " rect=" + BoundsOf(fg) + " area=" + WorkArea() + " top=" + Marker("appbar-top") +
                " bottom=" + Marker("appbar-hwnd") + " visible docks=" + WindowsOf(dock, "WinDock Dock").Count);
        }

        static bool Rounded(IntPtr handle)
        {
            int value;
            return Native.DwmGetWindowAttribute(handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, out value, 4) == 0 && value == 2;
        }

        static void Test_ZHostedOverlays()
        {
            if (!HostedDesktop) return;
            App.Cfg = new Config();
            App.Cfg.Parse("launcher-blur = off\nwebsite-icons = off");
            Theme.Cfg = App.Cfg;
            using (var settings = new SettingsWindow(Pages.All()))
            using (var launcher = new LauncherWindow())
            using (var search = new SearchWindow())
            {
                IconLoader.Start();
                settings.Navigate("dock");
                settings.Show();
                settings.Refresh();
                ExpectLive(settings.Visible && Native.IsWindowVisible(settings.Handle), "Settings renders on the hosted desktop");
                ExpectLive(Rounded(settings.Handle), "DWM accepts rounded corners on Settings");
                launcher.Open();
                var query = launcher.Controls.OfType<TextBox>().Single();
                query.Text = "calculator";
                launcher.Refresh();
                ExpectLive(launcher.Visible && query.Visible && query.Text == "calculator", "Launcher opens and accepts filter text");
                Native.PostMessage(query.Handle, 0x100, (IntPtr)Keys.Escape, IntPtr.Zero);
                ExpectLive(Until(() => !launcher.Visible), "Launcher dismisses on Escape");
                launcher.Hide();
                search.Open();
                var box = search.Controls.OfType<TextBox>().Single();
                int emptyHeight = search.Height;
                box.Text = "dock";
                search.Refresh();
                ExpectLive(search.Visible && search.Height > emptyHeight, "Search expands to show matches");
                Native.PostMessage(box.Handle, 0x100, (IntPtr)Keys.Down, IntPtr.Zero);
                Native.PostMessage(box.Handle, 0x100, (IntPtr)Keys.Escape, IntPtr.Zero);
                ExpectLive(Until(() => !search.Visible), "Search handles Down and dismisses on Escape");
                search.Hide();
                QuickPanel.Open();
                var panel = Application.OpenForms.OfType<QuickPanel>().FirstOrDefault();
                ExpectLive(panel != null && panel.Visible && panel.Controls.Count > 0, "Quick Panel opens with controls");
                if (panel != null) panel.Close();
                Overview.Open();
                ExpectLive(Application.OpenForms.OfType<Overview>().Any(v => v.Visible), "Overview opens over Settings");
                Overview.Dismiss();
                Overview.Next();
                Overview.Previous();
                ExpectLive(Application.OpenForms.OfType<Overview>().Any(v => v.Visible), "window switcher opens and cycles");
                Overview.Dismiss();
                settings.Close();
            }
        }

        [DllImport("user32.dll", EntryPoint = "mouse_event")]
        static extern void MouseEvent(uint flags, uint x, uint y, uint data, UIntPtr info);

        static bool FocusTestWindow(IntPtr window)
        {
            if (Native.GetForegroundWindow() == window) return true;
            IntPtr fg = Native.GetForegroundWindow();
            int pid;
            Native.GetWindowThreadProcessId(fg, out pid);
            try
            {
                using (var front = Process.GetProcessById(pid))
                    if (front.ProcessName == "SearchHost") SendKeys.SendWait("{ESC}");
            }
            catch (ArgumentException) { }
            Native.SetWindowPos(window, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE);
            Apps.Activate(window);
            if (Until(() => Native.GetForegroundWindow() == window, 350)) return true;
            var bounds = BoundsOf(window);
            var pt = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            Cursor.Position = pt;
            Thread.Sleep(120);
            var actual = Native.CursorPos();
            var hit = Native.WindowFromPoint(new POINT(actual.X, actual.Y));
            if (Native.GetAncestor(hit, Native.GA_ROOT) == window)
            {
                MouseEvent(2, 0, 0, 0, UIntPtr.Zero);
                MouseEvent(4, 0, 0, 0, UIntPtr.Zero);
            }
            return Until(() => Native.GetForegroundWindow() == window, 2000);
        }

        static bool FullScreenHost(IntPtr h)
        {
            if (h == IntPtr.Zero || Native.ClassName(h) != "Windows.UI.Core.CoreWindow" ||
                !BoundsOf(h).Contains(Screen.PrimaryScreen.Bounds)) return false;
            int pid;
            Native.GetWindowThreadProcessId(h, out pid);
            try
            {
                using (var owner = Process.GetProcessById(pid))
                    return owner.ProcessName.Equals("WWAHost", StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
        }

        static void PrepareDesktop()
        {
            // The hosted image may start with a fullscreen Windows welcome screen.
            // Request a normal window close, without answering any setup prompts.
            var front = Native.GetForegroundWindow();
            if (!FullScreenHost(front)) return;
            Console.WriteLine("DESKTOP fullscreen host present, requesting close");
            Native.PostMessage(front, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            if (!Until(() => !FullScreenHost(Native.GetForegroundWindow()), 3000))
            {
                if (Native.GetForegroundWindow() == front && FullScreenHost(front))
                    Native.ShowWindowAsync(front, Native.SW_MINIMIZE);
                Until(() => !FullScreenHost(Native.GetForegroundWindow()), 3000);
            }
            Console.WriteLine("DESKTOP host still fullscreen=" + FullScreenHost(Native.GetForegroundWindow()));
        }

        static void Test_ZHostedDock()
        {
            if (!HostedDesktop) return;
            if (Process.GetProcessesByName("WinDock").Length != 0 || File.Exists(Config.FilePath) || !NoMarkers())
                throw new Exception("Expected a clean disposable GitHub runner");
            using (var build = Process.Start(new ProcessStartInfo("cmd.exe", @"/d /c scripts\build.bat") { UseShellExecute = false }))
                if (!build.WaitForExit(60000) || build.ExitCode != 0) throw new Exception("Could not build desktop app");
            PrepareDesktop();
            var shell = Native.FindWindow("Shell_TrayWnd", null);
            var before = WorkArea();
            var state = shell == IntPtr.Zero ? -1 : AutoHide(shell);
            Console.WriteLine("DESKTOP runner interactive=" + Environment.UserInteractive + " work area=" + before + " Explorer taskbar=" + (shell != IntPtr.Zero));
            if (shell == IntPtr.Zero) Console.WriteLine("DESKTOP SKIP Explorer visibility and real work-area reservations");
            try
            {
                using (var dock = LaunchDesktop(""))
                {
                    try
                    {
                        bool ready = Until(() => WindowsOf(dock, "WinDock Dock").Count == 1, 15000);
                        ExpectLive(ready, "real executable creates one visible dock");
                        if (!ready) throw new Exception("Dock window failed to appear");
                        ExpectLive(File.Exists(Config.FilePath), "default configuration created");
                        var rect = BoundsOf(WindowsOf(dock, "WinDock Dock").Single());
                        Console.WriteLine("DESKTOP dock bounds=" + rect);
                        ExpectLive(rect.Width > 0 && rect.Height > 0, "dock has nonempty bounds");
                        Thread.Sleep(1700);
                        Observe("after initialization", dock);
                        PrepareDesktop();
                        using (var sample = new Form { Text = "Desktop test window", StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(80, 80, 400, 250) })
                        {
                            sample.Show();
                            ExpectLive(FocusTestWindow(sample.Handle), "normal test window receives foreground focus");
                            Until(() => WindowsOf(dock, "WinDock Dock").Count == 1 && Marker("appbar-top"), 3000);
                            Observe("normal window", dock);
                            if (shell != IntPtr.Zero)
                            {
                                sample.WindowState = FormWindowState.Maximized;
                                ExpectLive(Until(() => Native.IsZoomed(sample.Handle) && Marker("appbar-top") && WindowsOf(dock, "WinDock Dock").Count == 1), "maximized app keeps the dock and menu bar");
                                sample.WindowState = FormWindowState.Normal;
                                sample.FormBorderStyle = FormBorderStyle.None;
                                sample.Bounds = Screen.PrimaryScreen.Bounds;
                                FocusTestWindow(sample.Handle);
                                ExpectLive(Until(() => Native.GetForegroundWindow() == sample.Handle && !Marker("appbar-top") && !Marker("appbar-hwnd") && WindowsOf(dock, "WinDock Dock").Count == 0), "borderless fullscreen app releases both edges");
                                Observe("fullscreen window", dock);
                                sample.Bounds = new Rectangle(80, 80, 400, 250);
                                ExpectLive(Until(() => Marker("appbar-top") && Marker("appbar-hwnd") && WindowsOf(dock, "WinDock Dock").Count == 1), "leaving fullscreen restores both edges");
                                Observe("after fullscreen", dock);
                            }
                        }
                        Observe("after closing sample", dock);
                        if (shell != IntPtr.Zero)
                        {
                            ExpectLive(Until(() => Marker("taskbar-hidden") && !Native.IsWindowVisible(shell)), "original taskbar hidden with recovery marker");
                            ExpectLive(Until(() => Marker("appbar-top") && Marker("appbar-hwnd") && WorkArea().Top > before.Top && WorkArea().Bottom < before.Bottom),
                                "top and bottom work area reservations active");
                        }
                        Observe("before second launch", dock);
                        ExpectLive(RunSwitch("") && Until(() => WindowsOf(dock, "WinDock Settings").Count == 1), "second launch opens Settings in original process");
                        Observe("after second launch", dock);
                        ExpectLive(Until(() => WindowsOf(dock, "WinDock Dock").Count == 1, 2500), "no duplicate dock");
                        foreach (var window in WindowsOf(dock, "WinDock Settings")) Native.PostMessage(window, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        ExpectLive(Until(() => WindowsOf(dock, "WinDock Settings").Count == 0) && !dock.HasExited, "closing Settings keeps dock running");
                        Observe("after closing Settings", dock);
                        var initial = File.ReadAllText(Config.FilePath);
                        Config.WriteText(Config.FilePath, initial + "\r\ndock-size = 80\r\nhide-taskbar = off\r\nmenu-bar = off\r\n");
                        ExpectLive(Until(() => WindowsOf(dock, "WinDock Dock").Any(h => BoundsOf(h).Height > rect.Height)), "live size change increases dock height");
                        if (shell != IntPtr.Zero)
                            ExpectLive(Until(() => !Marker("appbar-top") && !Marker("taskbar-hidden") && Native.IsWindowVisible(shell) && AutoHide(shell) == state), "live toggle restores taskbar and releases menu bar");
                        Observe("after resize", dock);
                        Config.WriteText(Config.FilePath, initial);
                        ExpectLive(Until(() => WindowsOf(dock, "WinDock Dock").Any(h => BoundsOf(h).Height == rect.Height)), "live size change reverses");
                        if (shell != IntPtr.Zero)
                            ExpectLive(Until(() => Marker("appbar-top") && Marker("taskbar-hidden") && !Native.IsWindowVisible(shell)), "menu bar and hiding re-enabled");
                        using (var files = LaunchDesktop("--files \"" + Path.GetFullPath("tests") + "\""))
                        {
                            try
                            {
                                ExpectLive(Until(() => WindowsOf(files, "WinDock Files").Count == 1), "Files opens in a separate process");
                                ExpectLive(Until(() => DisplaysFolder(files, "tests")), "first Files window displays requested directory");
                                ExpectLive(RunSwitch("--files \"" + Path.GetFullPath("src") + "\"") && Until(() => DisplaysFolder(files, "src")), "another folder replaces the displayed folder in the same Files window");
                                var first = WindowsOf(files, "WinDock Files").Single();
                                ExpectLive(Rounded(first), "DWM accepts rounded corners on Files");
                                if (FocusTestWindow(first))
                                {
                                    SendKeys.SendWait("^n");
                                    ExpectLive(Until(() => WindowsOf(files, "WinDock Files").Count == 2, 4000), "simulated Ctrl+N opens a second Files window");
                                    var next = WindowsOf(files, "WinDock Files").FirstOrDefault(h => h != first);
                                    if (next != IntPtr.Zero && FocusTestWindow(next))
                                    {
                                        SendKeys.SendWait("^w");
                                        ExpectLive(Until(() => WindowsOf(files, "WinDock Files").Count == 1, 4000), "simulated Ctrl+W closes only the active Files window");
                                    }
                                    else ExpectLive(false, "second Files window receives foreground focus");
                                }
                                else ExpectLive(false, "Files receives foreground focus");
                                foreach (var window in WindowsOf(files, "WinDock Files")) Native.PostMessage(window, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                                ExpectLive(files.WaitForExit(6000) && files.ExitCode == 0 && !dock.HasExited, "Files exits without closing the dock");
                            }
                            finally { EndChild(files); }
                        }
                        ExpectLive(RunSwitch("/quit") && dock.WaitForExit(6000) && dock.ExitCode == 0, "graceful quit with exit code zero");
                        Console.WriteLine("DESKTOP markers after normal exit: taskbar=" + Marker("taskbar-hidden") + " top=" + Marker("appbar-top") + " bottom=" + Marker("appbar-hwnd"));
                        ExpectLive(Until(NoMarkers, 1000), "graceful quit leaves no recovery markers");
                        if (shell != IntPtr.Zero) ExpectLive(Until(() => WorkArea() == before && AutoHide(shell) == state && Native.IsWindowVisible(shell)), "normal exit restores taskbar and work area");
                    }
                    finally { EndChild(dock); }
                }
                using (var crash = LaunchDesktop("/settings"))
                {
                    try
                    {
                        ExpectLive(Until(() => WindowsOf(crash, "WinDock Settings").Count == 1 && WindowsOf(crash, "WinDock Dock").Count == 1), "relaunch with /settings");
                    }
                    finally { EndChild(crash); }
                }
                if (shell != IntPtr.Zero) ExpectLive(Marker("taskbar-hidden"), "forced stop leaves a recovery marker");
                ExpectLive(RunSwitch("/restore") && Until(NoMarkers), "recovery command after forced stop");
                if (shell != IntPtr.Zero) ExpectLive(Until(() => WorkArea() == before && AutoHide(shell) == state && Native.IsWindowVisible(shell)), "crash recovery restores taskbar and work area");
                ExpectLive(RunSwitch("/restore"), "repeated restore succeeds");
            }
            finally
            {
                if (!NoMarkers()) RunSwitch("/restore");
                string log = Path.Combine(Config.Dir, "windock.log");
                var lines = File.Exists(log) ? File.ReadAllLines(log) : new string[0];
                foreach (var line in lines.Take(25)) Console.WriteLine("DESKTOP log " + line);
                ExpectLive(!lines.Any(l => l.Contains("error: ") || l.Contains("fatal: ") || l.Contains("startup or application loop:")), "no unhandled errors in application log");
            }
        }
    }
}
