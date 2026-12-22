// WinDock - the apps the Launcher and Search show. Two sources, merged by name:
//   1. shell:AppsFolder, the same list as Start's "All apps": Store apps and desktop apps (the dock uses the same form).
//   2. the Start Menu shortcuts (.lnk) for all users and this user, used for anything the first source did not list.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace WinDock
{
    public class AppEntry
    {
        public string Name;     // shown under the icon
        public string Target;   // starting this starts the app: a shell:AppsFolder address or a shortcut file
        public DateTime Added;  // when the shortcut was made (Start Menu apps); MinValue when the shell does not say
    }

    public static class AppCatalog
    {
        static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(2);
        static List<AppEntry> cache = new List<AppEntry>();
        static DateTime scannedAt = DateTime.MinValue;
        static bool scanning;
        static readonly List<Action> waiting = new List<Action>();

        /// <summary>The last scan, A-Z. Shared by the Launcher and Search. Only read it on the UI thread.</summary>
        public static List<AppEntry> Cached { get { return cache; } }

        /// <summary>True once a scan has finished (an empty list after a scan means no apps were found).</summary>
        public static bool Loaded { get { return scannedAt != DateTime.MinValue; } }

        /// <summary>Rescans when the list is missing or older than two minutes. Call on the UI thread.
        /// `done` runs on the UI thread once Cached is up to date: at once when no scan is needed.</summary>
        public static void Refresh(Action done)
        {
            if (scanning) { if (done != null) waiting.Add(done); return; }
            if (Loaded && DateTime.Now - scannedAt < MaxAge) { if (done != null) done(); return; }
            scanning = true;
            if (done != null) waiting.Add(done);
            IconLoader.Request(Scan, list =>
            {
                cache = list;
                scannedAt = DateTime.Now;
                scanning = false;
                Action[] pending = waiting.ToArray();
                waiting.Clear();
                foreach (Action a in pending) a();
            });
        }

        /// <summary>All apps, A-Z, each name listed once. Uninstallers and readmes are left out.
        /// Reads the disk and the shell, so call it on the icon thread (an STA thread), not the UI thread.</summary>
        public static List<AppEntry> Scan()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<AppEntry>();
            foreach (AppEntry a in ScanAppsFolder()) Add(list, seen, a);
            foreach (AppEntry a in ScanStartMenu()) Add(list, seen, a);
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        static void Add(List<AppEntry> list, HashSet<string> seen, AppEntry a)
        {
            if (string.IsNullOrWhiteSpace(a.Name) || IsUninstaller(a.Name)) return;
            if (!seen.Add(a.Name)) return;
            list.Add(a);
        }

        /// <summary>The shell's "All apps" list, read through the Shell.Application automation object.</summary>
        static List<AppEntry> ScanAppsFolder()
        {
            var list = new List<AppEntry>();
            object shell = null, folder = null, items = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Shell.Application");
                if (t == null) return list;
                shell = Activator.CreateInstance(t);
                folder = t.InvokeMember("NameSpace", BindingFlags.InvokeMethod, null, shell, new object[] { "shell:AppsFolder" });
                if (folder == null) return list;
                items = folder.GetType().InvokeMember("Items", BindingFlags.InvokeMethod, null, folder, null);
                int count = (int)items.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, items, null);
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        object item = items.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, items, new object[] { i });
                        if (item == null) continue;
                        string name = item.GetType().InvokeMember("Name", BindingFlags.GetProperty, null, item, null) as string;
                        string path = item.GetType().InvokeMember("Path", BindingFlags.GetProperty, null, item, null) as string;
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path)) continue;
                        list.Add(new AppEntry { Name = name, Target = "shell:AppsFolder\\" + path });
                    }
                    catch (Exception ex) { Log.Write("app item " + i + ": " + ex.Message); }
                }
            }
            catch (Exception ex) { Log.Write("apps folder: " + ex.Message); }
            finally
            {
                ReleaseQuietly(items);
                ReleaseQuietly(folder);
                ReleaseQuietly(shell);
            }
            return list;
        }

        static void ReleaseQuietly(object com)
        {
            if (com != null && Marshal.IsComObject(com)) { try { Marshal.ReleaseComObject(com); } catch { } }
        }

        static List<AppEntry> ScanStartMenu()
        {
            var list = new List<AppEntry>();
            var roots = new List<string>
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs)
            };
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                try
                {
                    foreach (string lnk in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
                    {
                        DateTime added;
                        try { added = File.GetLastWriteTime(lnk); } catch (Exception) { added = DateTime.MinValue; }
                        list.Add(new AppEntry { Name = Path.GetFileNameWithoutExtension(lnk), Target = lnk, Added = added });
                    }
                }
                catch (Exception ex) { Log.Write("app scan: " + ex.Message); }
            }
            return list;
        }

        static bool IsUninstaller(string name)
        {
            string n = name.ToLowerInvariant();
            return n.StartsWith("uninstall") || n.EndsWith("uninstall") || n == "readme" || n.EndsWith(" readme");
        }

        // How often each app has been started from the Launcher or Search. Kept in %AppData%\WinDock\launch-counts.txt.
        static readonly Dictionary<string, int> counts = LoadCounts();
        static string CountsPath { get { return Path.Combine(Config.Dir, "launch-counts.txt"); } }

        static Dictionary<string, int> LoadCounts()
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(CountsPath)) return d;
                foreach (string line in File.ReadAllLines(CountsPath))
                {
                    int tab = line.LastIndexOf('\t'), n;
                    if (tab > 0 && int.TryParse(line.Substring(tab + 1), out n)) d[line.Substring(0, tab)] = n;
                }
            }
            catch (Exception ex) { Log.Write("launch counts: " + ex.Message); }
            return d;
        }

        /// <summary>How many times this app has been started from WinDock.</summary>
        public static int Uses(string target)
        {
            int n;
            return counts.TryGetValue(target, out n) ? n : 0;
        }

        /// <summary>Starts an app from the Launcher or Search and counts the start. Call on the UI thread.</summary>
        public static void Launch(AppEntry a)
        {
            int n;
            counts.TryGetValue(a.Target, out n);
            counts[a.Target] = n + 1;
            try
            {
                Directory.CreateDirectory(Config.Dir);
                var lines = new List<string>();
                foreach (var pair in counts) lines.Add(pair.Key + "\t" + pair.Value);
                File.WriteAllLines(CountsPath, lines.ToArray());
            }
            catch (Exception ex) { Log.Write("launch counts save: " + ex.Message); }
            OpenPath(a.Target);
        }

        /// <summary>Opens a file, folder, shortcut or ms-settings: address the way Explorer would.</summary>
        public static void OpenPath(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { Log.Write("open " + path + ": " + ex.Message); }
        }
    }
}
