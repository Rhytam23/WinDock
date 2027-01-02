using System.Linq;
using System.Drawing;

namespace WinDock.Tests
{
    public static partial class Program
    {
        static void Test_SettingsPlacement()
        {
            Size minimum;
            var normal = new Rectangle(0, 32, 1920, 960);
            Equal(new Rectangle(630, 192, 660, 640), SettingsWindow.FitToScreen(normal, 1, null, out minimum), "center on opening");
            var moved = new Rectangle(400, 90, 700, 610);
            Equal(moved, SettingsWindow.FitToScreen(normal, 1, moved, out minimum), "respect valid suggested position");
            foreach (var area in new[] { new Rectangle(1536, 72, 1366, 666), new Rectangle(-1920, 32, 1920, 980),
                new Rectangle(0, -1080, 1920, 966), new Rectangle(-1080, -400, 1080, 1820) })
            foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                var opening = SettingsWindow.FitToScreen(area, scale, null, out minimum);
                Check(area.Contains(opening), "opening within target display at " + scale);
                Check(minimum.Width <= opening.Width && minimum.Height <= opening.Height, "minimum size fits");
                var suggested = new Rectangle(area.Right - 120, area.Top - 90, 900, 840);
                var relocated = SettingsWindow.FitToScreen(area, scale, suggested, out minimum);
                Check(area.Contains(relocated), "DPI change keeps title bar and window on screen");
            }
        }

        static void Test_DesktopSettings()
        {
            App.Cfg = new Config();
            Theme.Cfg = App.Cfg;
            var pages = Pages.All();
            foreach (string id in new[] { "menubar", "launcher", "buttons", "dock", "general", "icons", "gestures" })
            {
                var sections = pages.Single(p => p.Id == id).Build();
                Check(sections.Count > 0, "page has content " + id);
                foreach (var picker in sections.SelectMany(s => s.Rows).OfType<PickerRow>())
                    Check(picker.Values.Contains(picker.Get()), "valid default for " + picker.Label);
            }
            Check(!App.Cfg.GetBool("windowbuttons", false), "external controls are opt-in");
            Check(!MenuBar.EnabledItem("CPU"), "optional readouts off by default");
            Check(MenuBar.EnabledItem("Time"), "clock visible by default");
        }

        static void Test_ManualReleaseComparison()
        {
            Equal(new System.Version(1, 10, 2), Tools.ReleaseVersion("WinDock-Setup-1.10.2.exe"), "setup version");
            Equal(new System.Version(0, 3, 2), Tools.ReleaseVersion("WinDock-0.3.2-portable.zip"), "portable version");
            Check(Tools.ReleaseVersion("other-1.2.3.zip") == null, "unknown release");
            Check(Tools.ReleaseVersion("WinDock-Setup-2.0.0.exe.exe") == null, "ignored suffix");
        }

        static void Test_ToolPinsRoundTrip()
        {
            var tools = Tools.Shortcuts().ToList();
            Equal(tools.Count, tools.Select(t => t.Target).Distinct().Count(), "tool IDs are unique");
            foreach (var tool in tools)
            {
                var pin = new PinEntry(tool.Name, tool.Target, false);
                Equal(tool.Target, Parse(pin.ToLine()).Pins.Single().Target, tool.Name + " can be pinned");
            }
        }

        static void Test_IdenticalPins()
        {
            var cfg = Parse("https://example.com\nhttps://example.com");
            using (var dock = new DockWindow(cfg))
            using (dock.Backdrop)
            {
                var get = typeof(DockWindow).GetMethod("ItemForPin",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var first = (DockItem)get.Invoke(dock, new object[] { cfg.Pins[0] });
                var second = (DockItem)get.Invoke(dock, new object[] { cfg.Pins[1] });
                Check(first != second && first.Pin != second.Pin, "identical pins have independent drag state");
                Check(first == get.Invoke(dock, new object[] { cfg.Pins[0] }), "reuse an existing pin");
                Check(!dock.IsHandleCreated, "dock stayed inactive");
            }
        }

        static void Test_OverlayConstruction()
        {
            App.Cfg = new Config();
            Theme.Cfg = App.Cfg;
            // No Show, app loop, OS hooks or taskbar changes.
            using (var launcher = new LauncherWindow())
            using (var search = new SearchWindow())
            using (var captions = new CaptionButtons())
            using (var files = new FilesWindow("src"))
            using (var media = new Media())
            {
                launcher.Size = new System.Drawing.Size(1280, 720);
                Check(!launcher.Visible && !search.Visible && !captions.Visible, "overlays start hidden");
                Check(media.Title == null, "inactive media session");
                Check(!files.Visible, "Files constructor does not start a desktop session");
                using (var canvas = new System.Drawing.Bitmap(1280, 720))
                {
                    launcher.DrawToBitmap(canvas, launcher.ClientRectangle);
                    search.DrawToBitmap(canvas, search.ClientRectangle);
                    files.DrawToBitmap(canvas, files.ClientRectangle);
                    Check(!files.Visible && !launcher.Visible && !search.Visible, "render without showing windows");
                }
            }
        }

        static void Test_LowBatteryWarnings()
        {
            var b = new BatteryWarnings();
            Equal(0, b.Update(false, 31), "above threshold");
            Equal(30, b.Update(false, 30), "first threshold");
            Equal(0, b.Update(false, 30), "no duplicate");
            Equal(20, b.Update(false, 19), "missed exact percentage");
            Equal(0, b.Update(false, 29), "no repeat on rebound");
            Equal(10, b.Update(false, 10), "urgent");
            Equal(5, b.Update(false, 4), "last threshold");
            Equal(0, b.Update(false, 0), "no repeats");
            Equal(0, b.Update(true, 4), "plugging in resets");
            Equal(5, b.Update(false, 4), "only the most urgent after unplugging");
            Equal(0, b.Update(false, -1), "ignore invalid data");
        }

        static void Test_BarOrder()
        {
            var items = BarItems.Order("Sound,Time,Sound,Unknown");
            Equal("Sound", items[0], "rightmost");
            Equal(BarItems.Names.Length, items.Count, "all supported items once");
            string order = BarItems.Move("Sound,Time", "CPU", 0);
            Equal("CPU", BarItems.Order(order)[0], "move readout");
            Equal("Sound", BarItems.Order(order)[1], "other items retain order");
            Equal("RAM", BarItems.Order(BarItems.Move(order, "RAM", 999)).Last(), "bounded position");
        }
    }
}
