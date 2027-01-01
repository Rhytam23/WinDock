using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace WinDock
{
    internal static class UserFiles
    {
        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

        public static string Downloads()
        {
            Guid id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            IntPtr path;
            const uint DontVerify = 0x4000;
            int result = SHGetKnownFolderPath(ref id, DontVerify, IntPtr.Zero, out path);
            try
            {
                if (result == 0 && path != IntPtr.Zero) return Marshal.PtrToStringUni(path);
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
            finally { Marshal.FreeCoTaskMem(path); }
        }

        public static bool Visible(string name, FileAttributes attributes)
        {
            return !name.StartsWith(".", StringComparison.Ordinal) &&
                !name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) &&
                (attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0;
        }

        internal static bool LocalRoot(string root)
        {
            if (string.IsNullOrWhiteSpace(root) || root.StartsWith(@"\\") || root.StartsWith("//")) return false;
            try
            {
                var type = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))).DriveType;
                return type == DriveType.Fixed || type == DriveType.Removable || type == DriveType.Ram;
            }
            catch (ArgumentException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // Breadth first, no junction traversal. Limit each root independently.
        public static List<string> Scan(IEnumerable<string> roots, int limit)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                if (!LocalRoot(root) || !Directory.Exists(root)) continue;
                var pending = new Queue<string>();
                pending.Enqueue(root);
                int count = 0;
                while (pending.Count > 0 && count < limit)
                {
                    string dir = pending.Dequeue();
                    try
                    {
                        foreach (var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                        {
                            if (!Visible(entry.Name, entry.Attributes) || (entry.Attributes & FileAttributes.Offline) != 0 ||
                                !seen.Add(entry.FullName)) continue;
                            result.Add(entry.FullName);
                            if (++count >= limit) break;
                            if ((entry.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == FileAttributes.Directory)
                                pending.Enqueue(entry.FullName);
                        }
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            return result;
        }
    }
}
