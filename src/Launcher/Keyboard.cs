// WinDock - keyboard shortcuts for the Launcher and Search (SPEC 4 and 5), using a low-level keyboard hook.
//   * Tapping the Windows key on its own opens the Launcher (not when the setting "winkey = start" is on).
//   * Win+Space opens Search. It is swallowed so Windows does not switch the keyboard language.
//   * Win+Shift+A opens the Launcher.
//   * Win+Tab opens Overview by default. Alt+Tab switching is opt-in.
// The hook callback only decides and posts work to the UI thread, so it stays fast (Windows removes slow hooks).
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinDock
{
    public static class Keyboard
    {
        /// <summary>False when the Windows key should open Start (setting winkey = start).</summary>
        public static bool TapOpensLauncher = true;

        const int WH_KEYBOARD_LL = 13;
        const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
        const uint LLKHF_INJECTED = 0x10;
        const uint KEYEVENTF_KEYUP = 0x2;
        const int VK_SHIFT = 0x10, VK_SPACE = 0x20, VK_A = 0x41, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
        const byte VK_NOOP = 0xE8; // a key nothing uses: pressing it while Win is held stops Start from opening

        [StructLayout(LayoutKind.Sequential)]
        struct KBDLLHOOKSTRUCT
        {
            public uint vkCode, scanCode, flags, time;
            public IntPtr dwExtraInfo;
        }

        delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc fn, IntPtr module, uint thread);
        [DllImport("user32.dll", SetLastError = true)] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        static IntPtr hook = IntPtr.Zero;
        static HookProc proc;                 // kept in a field so the garbage collector never frees it
        static Control host;                  // the UI thread's window: work is posted to it
        static Action openLauncher, openSearch;
        static bool winDown, otherKey, swallowedDuringWin;
        static bool switching, tabHeld;
        static int swallowedKey;              // a key we swallowed on key-down; its key-up is swallowed too

        /// <summary>Installs the hook. Call on the UI thread. The callbacks run on the UI thread.</summary>
        public static void Install(Control uiHost, Action launcher, Action search)
        {
            host = uiHost;
            openLauncher = launcher;
            openSearch = search;
            proc = Callback;
            hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, Marshal.GetHINSTANCE(typeof(Keyboard).Module), 0);
            if (hook == IntPtr.Zero) Log.Write("keyboard hook not installed: error " + Marshal.GetLastWin32Error());
        }

        public static void Uninstall()
        {
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }

        static IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code < 0) return CallNextHookEx(hook, code, wParam, lParam);
            try
            {
                var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                // our own injected keys (and other programs' injected keys) are not the user's keys
                if ((k.flags & LLKHF_INJECTED) != 0) return CallNextHookEx(hook, code, wParam, lParam);

                int msg = wParam.ToInt32();
                bool down = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
                bool up = msg == WM_KEYUP || msg == WM_SYSKEYUP;
                int vk = (int)k.vkCode;

                bool alt = (Native.GetAsyncKeyState(0x12) & 0x8000) != 0;
                bool ctrl = (Native.GetAsyncKeyState(0x11) & 0x8000) != 0;
                if (up && (vk == 0xA4 || vk == 0xA5) && switching)
                {
                    switching = false;
                    Post(Overview.Finish);
                }
                if (up && vk == 9 && tabHeld) { tabHeld = false; return (IntPtr)1; }
                if (down && vk == 9 && alt && !ctrl && !winDown && App.Cfg.GetBool("switcher", false))
                {
                    tabHeld = switching = true;
                    if (Shift()) Post(Overview.Previous); else Post(Overview.Next);
                    return (IntPtr)1;
                }
                // the key-up of a key we swallowed is swallowed too, even if Win was released first
                if (up && vk == swallowedKey) { swallowedKey = 0; return (IntPtr)1; }

                if (vk == VK_LWIN || vk == VK_RWIN)
                {
                    if (down && !winDown)
                    {
                        winDown = true;
                        otherKey = alt || ctrl || Shift();
                        swallowedDuringWin = false;
                    }
                    else if (up && winDown)
                    {
                        winDown = false;
                        bool tap = !otherKey;
                        if (swallowedDuringWin || (tap && TapOpensLauncher))
                        {
                            // Windows opens Start when Win is released with no other key seen. Press the unused key
                            // first so Start stays shut, then let the Win key-up through.
                            keybd_event(VK_NOOP, 0, 0, UIntPtr.Zero);
                            keybd_event(VK_NOOP, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                        }
                        if (tap && TapOpensLauncher) Post(openLauncher);
                    }
                    return CallNextHookEx(hook, code, wParam, lParam);
                }

                // Win+L and other secure-desktop changes can swallow the Win key-up. Trust the real key state, not our memory.
                if (winDown && !WinKeyHeld()) ResetWin();
                if (!winDown) return CallNextHookEx(hook, code, wParam, lParam);

                if (down)
                {
                    if (vk == swallowedKey) return (IntPtr)1; // auto-repeat of a swallowed key
                    otherKey = true;
                    if (alt || ctrl) return CallNextHookEx(hook, code, wParam, lParam);
                    if (vk == 9 && !Shift() && App.Cfg.GetBool("overview", true))
                    {
                        swallowedKey = vk; swallowedDuringWin = true;
                        Post(Overview.Open);
                        return (IntPtr)1;
                    }
                    if (vk == VK_SPACE && !Shift() && App.Cfg.GetBool("search-shortcut", true))
                    {
                        swallowedKey = vk; swallowedDuringWin = true;
                        Post(openSearch);
                        return (IntPtr)1;
                    }
                    if (vk == VK_A && Shift())
                    {
                        swallowedKey = vk; swallowedDuringWin = true;
                        Post(openLauncher);
                        return (IntPtr)1;
                    }
                }
                return CallNextHookEx(hook, code, wParam, lParam);
            }
            catch (Exception ex)
            {
                Log.Write("keyboard hook: " + ex.Message);
                return CallNextHookEx(hook, code, wParam, lParam);
            }
        }

        static bool Shift()
        {
            return (Native.GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
        }

        static bool WinKeyHeld()
        {
            return (Native.GetAsyncKeyState(VK_LWIN) & 0x8000) != 0 || (Native.GetAsyncKeyState(VK_RWIN) & 0x8000) != 0;
        }

        static void ResetWin()
        {
            winDown = false;
            otherKey = false;
            swallowedDuringWin = false;
        }

        /// <summary>Forgets any Windows-key state. Called when the session is locked or unlocked, when the key-ups may be lost.</summary>
        public static void Reset()
        {
            ResetWin();
            switching = tabHeld = false;
            swallowedKey = 0;
        }

        static void Post(Action work)
        {
            if (work == null || host == null) return;
            try { host.BeginInvoke(work); }
            catch (Exception ex) { Log.Write("keyboard post: " + ex.Message); }
        }
    }
}
