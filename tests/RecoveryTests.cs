using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace WinDock.Tests
{
    public static partial class Program
    {
        static void InScratch(Action<string> test)
        {
            string root = Path.GetFullPath("obj");
            string dir = Path.Combine(root, "test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try { test(dir); }
            finally
            {
                if (Path.GetDirectoryName(dir) == root && (File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0)
                    Directory.Delete(dir, true);
            }
        }

        static void Test_WebsiteIcons()
        {
            Equal("example.com", SiteIcons.Host("https://ExAmple.com/test"), "website hostname");
            Check(SiteIcons.Host("file:///C:/file.txt") == null, "only website schemes");
            Check(SiteIcons.Host("https://name:secret@example.com/") == null, "no credentials in pins");
            using (var data = new MemoryStream(new byte[1024 * 1024 + 1]))
                Check(SiteIcons.ReadIcon(data, false) == null, "reject oversized download");
            foreach (int width in new[] { 7, 64, 1025 })
            using (var source = new System.Drawing.Bitmap(width, 64))
            using (var data = new MemoryStream())
            {
                source.Save(data, System.Drawing.Imaging.ImageFormat.Png);
                data.Position = 0;
                using (var icon = SiteIcons.ReadIcon(data, false))
                    Check((icon != null) == (width == 64), "check decoded width " + width);
            }
        }

        static void Test_ValidFileNames()
        {
            foreach (var name in new[] { "", "   ", "CON", "nul.txt", "AUX", "COM1.bin", @"..\a", "a:", "file.", "test " })
                Check(!FilesWindow.ValidName(name), "reject invalid file name " + name);
            foreach (var name in new[] { "Café.txt", "文档", "COM10", "name.with.dots" })
                Check(FilesWindow.ValidName(name), "accept file name " + name);
        }

        static void Test_TaskbarRecoveryMarker()
        {
            InScratch(dir =>
            {
                string path = Path.Combine(dir, "taskbar-hidden.txt");
                Check(!Taskbar.ReadOriginal(path, null).HasValue, "nothing to recover");
                File.WriteAllText(path, "2");
                Equal(2, Taskbar.ReadOriginal(path, null).Value, "recover after a crash");
                File.WriteAllText(path, "broken");
                Equal(1, Taskbar.ReadOriginal(path, 1).Value, "current session still has the original flags");
                bool rejected = false;
                try { Taskbar.ReadOriginal(path, null); }
                catch (InvalidDataException) { rejected = true; }
                Check(rejected && File.Exists(path), "reject damaged recovery marker instead of claiming success");
            });
        }

        static void Test_InstallShortcutOwnership()
        {
            InScratch(dir =>
            {
                string path = Path.Combine(dir, "WinDock.lnk");
                string target = Path.Combine(dir, "WinDock.exe");
                File.WriteAllText(target, "test");
                Shell.CreateLink(path, target, null, "test");
                Check(Installer.OwnsShortcut(path, target), "recognise installed shortcut");
                Check(!Installer.OwnsShortcut(path, target + ".other"), "preserve unrelated shortcut");
                Shell.CreateLink(path, target, "/files", "custom shortcut");
                Check(!Installer.OwnsShortcut(path, target), "preserve customised shortcut");
                File.WriteAllText(path, "unrecognised file");
                Check(!Installer.OwnsShortcut(path, target), "preserve unrecognised file");
            });
        }

        static void Test_InstallAndRemoveFiles()
        {
            InScratch(dir =>
            {
                string target = Path.Combine(dir, "WinDock.exe"), source = Path.Combine(dir, "update.bin");
                File.WriteAllText(source, "one");
                Installer.InstallBinary(source, target);
                Equal("one", File.ReadAllText(target), "first install");
                File.WriteAllText(source, "two");
                Installer.InstallBinary(source, target);
                Equal("two", File.ReadAllText(target), "upgrade");
                try { Installer.InstallBinary(Path.Combine(dir, "missing"), target); }
                catch (FileNotFoundException) { }
                Equal("two", File.ReadAllText(target), "failed upgrade preserves executable");
                Installer.RemoveBinary(dir);
                Check(!File.Exists(target), "uninstall removes application");
                Equal("two", File.ReadAllText(source), "uninstall protects unrelated files");
                string empty = Directory.CreateDirectory(Path.Combine(dir, "install")).FullName;
                Installer.InstallBinary(source, Path.Combine(empty, "WinDock.exe"));
                Installer.RemoveBinary(empty);
                Check(!Directory.Exists(empty), "owned empty directory removed");
            });
        }

        static void Test_BackupOnlySettings()
        {
            InScratch(dir =>
            {
                string config = Path.Combine(dir, "windock.txt"), state = Path.Combine(dir, "dockstate.txt");
                string zip = Path.Combine(dir, "backup.zip");
                Config.WriteText(config, "dock-size = 52");
                Config.WriteText(state, "folder\tphotos");
                foreach (string name in new[] { "taskbar-hidden.txt", "appbar-hwnd.txt", "appbar-top.txt", "notes.txt" })
                    Config.WriteText(Path.Combine(dir, name), "original");
                SettingsArchive.Backup(dir, zip);
                using (var archive = ZipFile.OpenRead(zip))
                    Equal(new[] { "windock.txt", "dockstate.txt" }, archive.Entries.Select(e => e.FullName).ToArray(), "archive allowlist");
                using (var archive = ZipFile.Open(zip, ZipArchiveMode.Update))
                {
                    archive.CreateEntry("taskbar-hidden.txt");
                    archive.CreateEntry("notes.txt");
                    archive.CreateEntry("../windock.txt");
                }
                Config.WriteText(config, "changed");
                Config.WriteText(state, "changed");
                SettingsArchive.Restore(dir, zip);
                Equal("dock-size = 52", File.ReadAllText(config), "configuration restored");
                Equal("folder\tphotos", File.ReadAllText(state), "state restored");
                Equal("original", File.ReadAllText(Path.Combine(dir, "taskbar-hidden.txt")), "leave recovery state alone");
                Equal("original", File.ReadAllText(Path.Combine(dir, "notes.txt")), "leave unrelated data alone");
            });
        }

        static void Test_RestoreChecksumsBeforeWriting()
        {
            InScratch(dir =>
            {
                string config = Path.Combine(dir, "windock.txt"), state = Path.Combine(dir, "dockstate.txt");
                string zip = Path.Combine(dir, "backup.zip");
                Config.WriteText(config, "dock-size = 91");
                Config.WriteText(state, "folder\tphotos");
                SettingsArchive.Backup(dir, zip);
                byte[] bytes = File.ReadAllBytes(zip);
                // Corrupt only the last entry's central CRC. Both strings still decode as UTF-8.
                int last = System.Text.Encoding.ASCII.GetString(bytes).LastIndexOf("PK\u0001\u0002", StringComparison.Ordinal);
                Check(last > 0, "found second central directory header");
                bytes[last + 16] ^= 1;
                File.WriteAllBytes(zip, bytes);
                Config.WriteText(config, "dock-size = 60");
                Config.WriteText(state, "current");
                bool rejected = false;
                try { SettingsArchive.Restore(dir, zip); }
                catch (InvalidDataException) { rejected = true; }
                Check(rejected, "checksum mismatch rejected");
                Equal("dock-size = 60", File.ReadAllText(config), "config unchanged");
                Equal("current", File.ReadAllText(state), "state unchanged");
            });
        }

        static void Test_RestoreRollsBack()
        {
            InScratch(dir =>
            {
                string config = Path.Combine(dir, "windock.txt"), state = Path.Combine(dir, "dockstate.txt");
                string zip = Path.Combine(dir, "backup.zip");
                Config.WriteText(config, "archive");
                Config.WriteText(state, "archive");
                SettingsArchive.Backup(dir, zip);
                Config.WriteText(config, "current");
                Config.WriteText(state, "current");
                bool failed = false;
                using (File.Open(state, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    try { SettingsArchive.Restore(dir, zip); }
                    catch (IOException) { failed = true; }
                    catch (UnauthorizedAccessException) { failed = true; }
                }
                Check(failed, "failed to replace locked state");
                Equal("current", File.ReadAllText(config), "first file rolled back");
                Equal("current", File.ReadAllText(state), "second file unchanged");
                Equal(3, Directory.GetFiles(dir).Length, "no temp files left");
                using (var archive = ZipFile.Open(zip, ZipArchiveMode.Update)) archive.CreateEntry("WINDOCK.TXT");
                failed = false;
                try { SettingsArchive.Restore(dir, zip); }
                catch (InvalidDataException) { failed = true; }
                Check(failed, "ambiguous archive rejected");
                Equal("current", File.ReadAllText(config), "rejected archive leaves current settings");
            });
        }

        static void Test_FailedBackupKeepsPreviousFile()
        {
            InScratch(dir =>
            {
                string zip = Path.Combine(dir, "backup.zip");
                File.WriteAllText(zip, "old backup");
                bool failed = false;
                try { SettingsArchive.Backup(dir, zip); }
                catch (FileNotFoundException) { failed = true; }
                Check(failed, "missing settings detected");
                Equal("old backup", File.ReadAllText(zip), "previous backup preserved");
                Equal(1, Directory.GetFiles(dir).Length, "no incomplete backup");
            });
        }
    }
}
