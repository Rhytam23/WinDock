using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace WinDock
{
    // Query the shell's accessible notification buttons only when the menu is requested.
    static class TrayMenu
    {
        class Entry
        {
            public string Name;
            public InvokePattern Invoke;
            public ExpandCollapsePattern Expand;
        }

        static List<Entry> Read()
        {
            var result = new List<Entry>();
            var taskbar = Native.FindWindow("Shell_TrayWnd", null);
            if (taskbar == IntPtr.Zero) return result;
            var root = AutomationElement.FromHandle(taskbar);
            var match = new OrCondition(new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalIconView"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NotifyIconView"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "TrayNotifyWnd"));
            foreach (AutomationElement item in root.FindAll(TreeScope.Descendants, match))
            {
                if (item.Current.ClassName == "TrayNotifyWnd")
                {
                    foreach (AutomationElement child in item.FindAll(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button))) Add(child, result);
                }
                else Add(item, result);
            }
            return result;
        }

        static void Add(AutomationElement item, List<Entry> entries)
        {
            string name = item.Current.Name;
            if (string.IsNullOrWhiteSpace(name) || entries.Any(e => e.Name == name)) return;
            object invoke, expand;
            item.TryGetCurrentPattern(InvokePattern.Pattern, out invoke);
            item.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out expand);
            if (invoke == null && expand == null) return;
            entries.Add(new Entry { Name = name, Invoke = invoke as InvokePattern, Expand = expand as ExpandCollapsePattern });
        }

        static async void Activate(Entry entry, bool expand)
        {
            try
            {
                await Task.Run(() =>
                {
                    if ((expand || entry.Invoke == null) && entry.Expand != null) entry.Expand.Expand();
                    else entry.Invoke.Invoke();
                });
            }
            catch (Exception ex) { Log.Write("tray action: " + ex.Message); }
        }

        public static async void Show(Point anchor)
        {
            var menu = Menus.Create();
            Menus.Item(menu.Items, "Reading tray…", null, false, false);
            Menus.ShowAt(menu, anchor, null);
            List<Entry> entries;
            try { entries = await Task.Run(() => Read()); }
            catch (Exception ex) { Log.Write("tray: " + ex.Message); entries = new List<Entry>(); }
            if (!menu.Visible) return;
            menu.Items.Clear();
            foreach (var entry in entries)
            {
                var current = entry;
                var button = Menus.Item(menu, current.Name.Replace("&", "&&"), () => Activate(current, false));
                if (current.Expand != null) button.MouseDown += (s, e) =>
                {
                    if (e.Button == MouseButtons.Right) { menu.Close(); Activate(current, true); }
                };
            }
            if (entries.Count == 0) Menus.Item(menu.Items, "No accessible tray actions", null, false, false);
            Menus.Sep(menu);
            Menus.Item(menu, "Tray settings…", () => Shellx.Open("ms-settings:taskbar"));
        }
    }
}
