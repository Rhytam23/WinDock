// WinDock - the apps the Launcher and Search show. Sources merged by name, with built-in tools as fallbacks:
//   1. shell:AppsFolder, the same list as Start's "All apps": Store apps and desktop apps (the dock uses the same form).
//   2. the Start Menu shortcuts (.lnk) for all users and this user, used for anything the first source did not list.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace WinDock
{
    public class AppEntry
    {
        public string Name;     // shown under the icon
        public DateTime Installed;
        public string Folder;
        public int Uses;
        public string Target;   // starting this starts the app: a shell:AppsFolder address or a shortcut file
    }

    public static class AppCatalog
    {
        /// <summary>All apps, A-Z, each name listed once. Uninstallers and readmes are left out.
        /// Reads the disk and the shell, so call it on the icon thread (an STA thread), not the UI thread.</summary>
        public static List<AppEntry> Scan()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<AppEntry>();
            foreach (AppEntry a in ScanAppsFolder()) Add(list, seen, a);
            foreach (AppEntry a in ScanStartMenu())
            {
                if (seen.Contains(a.Name))
                {
                    var existing = list.Find(x => string.Equals(x.Name, a.Name, StringComparison.OrdinalIgnoreCase));
                    if (existing != null && existing.Installed < a.Installed) existing.Installed = a.Installed;
                }
                else Add(list, seen, a);
            }
            foreach (AppEntry a in Tools.Shortcuts()) Add(list, seen, a);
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
                    object item = null;
                    try
                    {
                        item = items.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, items, new object[] { i });
                        if (item == null) continue;
                        string name = item.GetType().InvokeMember("Name", BindingFlags.GetProperty, null, item, null) as string;
                        string path = item.GetType().InvokeMember("Path", BindingFlags.GetProperty, null, item, null) as string;
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path)) continue;
                        DateTime installed = DateTime.MinValue;
                        try
                        {
                            object date = item.GetType().InvokeMember("ExtendedProperty", BindingFlags.InvokeMethod, null, item, new object[] { "System.DateInstalled" });
                            if (date is DateTime) installed = (DateTime)date;
                        }
                        catch (MissingMethodException) { }
                        catch (COMException) { }
                        catch (TargetInvocationException) { }
                        list.Add(new AppEntry { Name = name, Installed = installed, Target = "shell:AppsFolder\\" + path });
                    }
                    catch (Exception ex) { Log.Write("app item " + i + ": " + ex.Message); }
                    finally { ReleaseQuietly(item); }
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
                        list.Add(new AppEntry { Name = Path.GetFileNameWithoutExtension(lnk), Installed = File.GetCreationTime(lnk), Target = lnk });
                }
                catch (Exception ex) { Log.Write("app scan: " + ex.Message); }
            }
            return list;
        }

        static bool IsUninstaller(string name)
        {
            string n = name.ToLowerInvariant();
            return n.StartsWith("uninstall") || n.EndsWith("uninstall") || n.Contains("readme");
        }

        /// <summary>Opens a file, folder, shortcut or ms-settings: address the way Explorer would.</summary>
        public static void OpenPath(string path)
        {
            if (!Tools.Run(path)) Shellx.Open(path);
        }
    }
}
