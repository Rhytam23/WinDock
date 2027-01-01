// WinDock - hiding and restoring the Windows taskbar (SPEC 2.6, 0.6).
// The original state is written to a file before anything changes, so `/restore` can undo it after a crash.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace WinDock
{
    public static class Taskbar
    {
        static string StateFile { get { return Path.Combine(Config.Dir, "taskbar-hidden.txt"); } }
        public static bool IsHiddenByUs { get; private set; }
        static int? originalState;

        static IntPtr Primary() { return Native.FindWindow("Shell_TrayWnd", null); }

        static List<IntPtr> AllTaskbars()
        {
            var list = new List<IntPtr>();
            IntPtr p = Primary();
            if (p != IntPtr.Zero) list.Add(p);
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) list.Add(h);
            return list;
        }

        static int GetState()
        {
            var abd = new APPBARDATA(); abd.cbSize = Marshal.SizeOf(abd); abd.hWnd = Primary();
            return Native.SHAppBarMessage(Native.ABM_GETSTATE, ref abd).ToInt32();
        }

        static void SetState(int state)
        {
            var abd = new APPBARDATA(); abd.cbSize = Marshal.SizeOf(abd); abd.hWnd = Primary();
            abd.lParam = new IntPtr(state);
            Native.SHAppBarMessage(Native.ABM_SETSTATE, ref abd);
        }

        /// <summary>Hide the taskbar: switch it to auto-hide (so the work area is the whole screen) and hide its windows.</summary>
        public static void Hide()
        {
            try
            {
                if (Primary() == IntPtr.Zero) return;
                if (!IsHiddenByUs)
                {
                    int original;
                    if (!File.Exists(StateFile) || !Config.TryTaskbarState(File.ReadAllText(StateFile), out original))
                    {
                        original = GetState();
                        Directory.CreateDirectory(Config.Dir);
                        Config.WriteText(StateFile, original.ToString());
                    }
                    originalState = original;
                    IsHiddenByUs = true;
                }
                // Explorer can restart while the saved original still belongs to this session.
                if ((GetState() & Native.ABS_AUTOHIDE) == 0) SetState(Native.ABS_AUTOHIDE | Native.ABS_ALWAYSONTOP);
                foreach (var h in AllTaskbars())
                    if (Native.IsWindowVisible(h)) Native.ShowWindow(h, Native.SW_HIDE);
            }
            catch (Exception ex) { Log.Write("taskbar hide: " + ex.Message); }
        }

        /// <summary>Called periodically: Explorer sometimes shows the taskbar again (Start menu, Explorer restart).</summary>
        public static void KeepHidden()
        {
            if (!IsHiddenByUs) return;
            foreach (var h in AllTaskbars())
                if (Native.IsWindowVisible(h)) Native.ShowWindow(h, Native.SW_HIDE);
        }

        internal static int? ReadOriginal(string path, int? saved)
        {
            if (saved.HasValue || !File.Exists(path)) return saved;
            int state;
            if (!Config.TryTaskbarState(File.ReadAllText(path), out state))
                throw new InvalidDataException("Invalid taskbar recovery file: " + path);
            return state;
        }

        /// <summary>Put the taskbar back exactly as it was. Safe to call any number of times, also from /restore.</summary>
        public static bool Restore()
        {
            bool ok = true;
            if (Primary() == IntPtr.Zero) return !IsHiddenByUs && !File.Exists(StateFile);
            try
            {
                int? original = ReadOriginal(StateFile, originalState);
                if (original.HasValue)
                {
                    SetState(original.Value);
                    // Explorer controls the other flags. Only auto-hide is changed by WinDock.
                    ok = Primary() != IntPtr.Zero &&
                        (GetState() & Native.ABS_AUTOHIDE) == (original.Value & Native.ABS_AUTOHIDE);
                }
            }
            catch (Exception ex) { ok = false; Log.Write("taskbar state: " + ex.Message); }
            try
            {
                // Even failure to read the saved settings must not leave a hidden shell.
                IsHiddenByUs = false;
                foreach (var h in AllTaskbars()) Native.ShowWindow(h, Native.SW_SHOWNA);
                if (ok && File.Exists(StateFile)) File.Delete(StateFile);
                if (ok) originalState = null;
            }
            catch (Exception ex) { ok = false; Log.Write("taskbar restore: " + ex.Message); }
            return ok;
        }
    }
}
