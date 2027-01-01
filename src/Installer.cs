// WinDock - per-user install / uninstall (SPEC section 1). No admin rights, nothing outside the user's profile.
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WinDock
{
    public static class Installer
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\WinDock";

        public static string InstallDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinDock"); } }
        public static string InstalledExe { get { return Path.Combine(InstallDir, "WinDock.exe"); } }
        static string ShortcutPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "WinDock.lnk"); } }

        public static bool StartsAtLogin()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("WinDock") != null;
        }

        public static void SetStartAtLogin(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on)
                {
                    string exe = File.Exists(InstalledExe) ? InstalledExe : Application.ExecutablePath;
                    k.SetValue("WinDock", "\"" + exe + "\"");
                }
                else if (k.GetValue("WinDock") != null) k.DeleteValue("WinDock");
            }
        }

        /// <summary>WinDock.exe /install [noautostart] : copy to %LOCALAPPDATA%\WinDock, Start Menu shortcut, autostart, start.</summary>
        public static int Install(string[] args)
        {
            bool autostart = !HasArg(args, "noautostart");
            try
            {
                Console.WriteLine("Installing WinDock for " + Environment.UserName + "...");
                ValidateTarget();
                if (Directory.Exists(ShortcutPath) || (File.Exists(ShortcutPath) && !OwnsShortcut(ShortcutPath, InstalledExe)))
                    throw new IOException("A different shortcut already exists at " + ShortcutPath + ". Rename it and try again.");
                StopForSetup();
                Directory.CreateDirectory(InstallDir);
                InstallBinary(Application.ExecutablePath, InstalledExe);
                Console.WriteLine("  copied to " + InstalledExe);
                Directory.CreateDirectory(Path.GetDirectoryName(ShortcutPath));
                Shell.CreateLink(ShortcutPath, InstalledExe, null, "WinDock - a dock and desktop shell for Windows");
                Console.WriteLine("  Start Menu shortcut created");
                SetStartAtLogin(autostart);
                Console.WriteLine(autostart ? "  WinDock will start when you sign in" : "  WinDock will not start at sign-in");
                RegisterUninstall();
                Console.WriteLine("  added to Settings > Apps > Installed apps");
                if (!HasArg(args, "nostart"))
                {
                    Process.Start(new ProcessStartInfo(InstalledExe) { UseShellExecute = true, WorkingDirectory = InstallDir });
                    Console.WriteLine("  WinDock started.");
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Install failed: " + ex.Message);
                Log.Write("install: " + ex);
                return 1;
            }
        }

        internal static bool OwnsShortcut(string path, string target)
        {
            if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return false;
            var link = Shell.ResolveLink(path);
            return link != null && string.Equals(link.Path, target, StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrEmpty(link.Arguments);
        }

        static void ValidateTarget()
        {
            if (Directory.Exists(InstallDir) && (File.GetAttributes(InstallDir) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The install folder is a link. Choose a normal folder before continuing.");
            if (File.Exists(InstalledExe) && ((File.GetAttributes(InstalledExe) & FileAttributes.ReparsePoint) != 0 ||
                FileVersionInfo.GetVersionInfo(InstalledExe).ProductName != "WinDock"))
                throw new IOException("A different file already exists at " + InstalledExe);
        }

        static void StopForSetup()
        {
            FilesWindow.CloseForSetup();
            if (!Program.QuitRunning(8000))
                throw new IOException("WinDock is still running. Quit it and try again.");
        }

        internal static void InstallBinary(string source, string target)
        {
            if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) return;
            string stage = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(source, stage);
                if (!File.Exists(target)) { File.Move(stage, target); return; }
                for (int attempt = 0; ; attempt++)
                {
                    try { File.Replace(stage, target, null); return; }
                    catch (IOException) { if (attempt >= 20) throw; System.Threading.Thread.Sleep(250); }
                }
            }
            finally { if (File.Exists(stage)) File.Delete(stage); }
        }

        internal static void RemoveBinary(string directory)
        {
            File.Delete(Path.Combine(directory, "WinDock.exe"));
            if (Directory.Exists(directory) && Directory.GetFileSystemEntries(directory).Length == 0)
                Directory.Delete(directory, false);
        }

        static void UninstallBinary()
        {
            if (!File.Exists(InstalledExe)) return;
            if (!string.Equals(Application.ExecutablePath, InstalledExe, StringComparison.OrdinalIgnoreCase))
            {
                RemoveBinary(InstallDir);
                return;
            }
            // This process owns the running image. Rename it first so delayed cleanup cannot
            // accidentally delete a subsequent install. Only remove the directory if empty.
            string pending = Path.Combine(InstallDir, "removing-" + Guid.NewGuid().ToString("N") + ".tmp");
            File.Move(InstalledExe, pending);
            try
            {
                const string cleanup = @"-NoProfile -NonInteractive -Command ""$ErrorActionPreference='Stop'; " +
                    @"Wait-Process -Id $env:WINDOCK_PARENT -ErrorAction SilentlyContinue; " +
                    @"[IO.File]::Delete($env:WINDOCK_PENDING); " +
                    @"$dir=[IO.Path]::GetDirectoryName($env:WINDOCK_PENDING); " +
                    @"if ([IO.Directory]::GetFileSystemEntries($dir).Length -eq 0) { [IO.Directory]::Delete($dir,$false) }""";
                var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), cleanup)
                {
                    CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = Environment.SystemDirectory
                };
                start.EnvironmentVariables["WINDOCK_PENDING"] = pending;
                start.EnvironmentVariables["WINDOCK_PARENT"] = Process.GetCurrentProcess().Id.ToString();
                using (Process child = Process.Start(start)) { }
            }
            catch { File.Move(pending, InstalledExe); throw; }
        }

        static bool HasArg(string[] args, string name)
        {
            foreach (var a in args) if (a.TrimStart('/', '-').Equals(name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The entry in Settings > Apps > Installed apps (per user, no admin). Its Uninstall button runs
        /// "WinDock.exe /uninstall /ui".</summary>
        static void RegisterUninstall()
        {
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "WinDock");
                k.SetValue("DisplayVersion", App.Version);
                k.SetValue("Publisher", "WinDock (open source, MIT)");
                k.SetValue("DisplayIcon", InstalledExe);
                k.SetValue("InstallLocation", InstallDir);
                k.SetValue("UninstallString", "\"" + InstalledExe + "\" /uninstall /ui");
                k.SetValue("QuietUninstallString", "\"" + InstalledExe + "\" /uninstall");
                k.SetValue("URLInfoAbout", "https://github.com/Rhytam23/WinDock");
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                try { k.SetValue("EstimatedSize", (int)Math.Max(1, new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord); } catch { }
            }
        }

        /// <summary>WinDock.exe /uninstall [/ui] : stop WinDock, give back the taskbar, remove autostart, the shortcut,
        /// the Installed-apps entry and the install folder (after this exe has exited). Settings in %APPDATA%\WinDock
        /// are kept. With /ui (used by Settings > Apps) it asks first and says when it is done.</summary>
        public static int Uninstall(string[] args)
        {
            bool ui = HasArg(args, "ui");
            if (ui && MessageBox.Show("Remove WinDock from this PC?\n\nThe Windows taskbar comes back. Your dock settings are kept in %APPDATA%\\WinDock.",
                    "Uninstall WinDock", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return 1;
            try
            {
                ValidateTarget();
                StopForSetup();
                bool restored = Taskbar.Restore();
                DockWindow.RemoveStaleAppBar();
                if (!restored) throw new IOException("The taskbar could not be restored. Restart the desktop shell and retry.");
                bool removeShortcut = OwnsShortcut(ShortcutPath, InstalledExe);
                UninstallBinary();
                SetStartAtLogin(false);
                if (removeShortcut) File.Delete(ShortcutPath);
                Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
                Console.WriteLine("WinDock stopped. Settings and unrelated files were kept.");
                if (ui) MessageBox.Show("WinDock has been removed.", "Uninstall WinDock", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Uninstall problem: " + ex.Message);
                if (ui) MessageBox.Show("WinDock could not be removed completely:\n" + ex.Message, "Uninstall WinDock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
        }
    }
}
