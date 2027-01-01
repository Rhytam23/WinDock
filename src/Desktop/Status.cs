using System;
using System.Collections.Generic;
using System.Linq;

namespace WinDock
{
    // Record the lowest warning already emitted during this discharge.
    class BatteryWarnings
    {
        int last = 101;
        public int Update(bool charging, int percent)
        {
            if (charging) { last = 101; return 0; }
            if (percent < 0 || percent > 100) return 0;
            foreach (int limit in new[] { 5, 10, 20, 30 })
                if (percent <= limit && limit < last) return last = limit;
            return 0;
        }
    }

    static class BarItems
    {
        public static readonly string[] Names = { "Time", "Panel", "Search", "Battery", "Sound", "Wi-Fi", "Bluetooth", "Alerts",
            "Screenshot", "Record", "Account", "CPU", "RAM", "Network", "Tray" };
        public static List<string> Order(string order)
        {
            return (order ?? "").Split(',').Where(Names.Contains).Concat(Names).Distinct().ToList();
        }
        public static string Move(string order, string name, int index)
        {
            var items = Order(order);
            if (items.Remove(name)) items.Insert(Math.Max(0, Math.Min(index, items.Count)), name);
            return string.Join(",", items);
        }
    }
}
