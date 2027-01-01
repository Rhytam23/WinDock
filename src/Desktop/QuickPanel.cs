using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace WinDock
{
    sealed class QuickPanel : Form
    {
        static QuickPanel active;
        static readonly string[] tiles = { "Wi-Fi", "Bluetooth", "Focus", "Night light", "Airplane mode", "Battery saver", "Dark mode",
            "Play / pause", "Previous", "Next", "Screenshot", "Record", "Project", "Cast", "Sound", "Display" };
        static readonly string[] destinations = { "ms-settings:network-wifi", "ms-settings:bluetooth", "ms-settings:notifications",
            "ms-settings:nightlight", "ms-settings:network-airplanemode", "ms-settings:batterysaver", "ms-settings:colors",
            null, null, null, "ms-screenclip:", null, null, null, "ms-settings:sound", "ms-settings:display" };
        readonly FlowLayoutPanel grid = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), AutoScroll = true };
        readonly List<string> layout;
        bool editing;
        int layoutVersion;
        int? pendingBrightness;
        bool settingBrightness;

        public static void Open()
        {
            if (active != null) { active.Close(); return; }
            var view = new QuickPanel();
            active = view;
            view.Show();
            if (!view.IsDisposed) Apps.Activate(view.Handle);
        }

        QuickPanel()
        {
            Text = "Quick Panel";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Theme.Current.WindowBg;
            ForeColor = Theme.Current.Text;
            TopMost = true;
            var area = Screen.PrimaryScreen.WorkingArea;
            Bounds = new Rectangle(area.Right - 392, area.Top + 8, 384, Math.Min(526, area.Height - 16));
            Controls.Add(grid);
            layout = DockState.Get("quick-tiles", string.Join("|", tiles)).Split('|').Where(tiles.Contains).Distinct().ToList();
            Build();
            Deactivate += (s, e) => { if (!editing) Close(); };
            FormClosed += (s, e) => active = null;
            Native.SetDwmInt(Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 2);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        Button Tile(string name, int width, Action action)
        {
            var button = new Button { Text = name, Width = width, Height = 44, FlatStyle = FlatStyle.Flat, BackColor = Theme.Current.CardBg };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (s, e) => action();
            grid.Controls.Add(button);
            return button;
        }

        void Build()
        {
            layoutVersion++;
            grid.SuspendLayout();
            while (grid.Controls.Count > 0) grid.Controls[0].Dispose();
            Tile(editing ? "Done" : "Edit tiles", 216, () => { editing = !editing; Build(); });
            Tile("Close", 105, Close);
            foreach (string tile in layout)
            {
                string name = tile;
                bool wide = DockState.Get("wide:" + name, "0") == "1";
                Tile(name, wide ? 216 : 105, () =>
                {
                    if (editing) { Edit(name); return; }
                    Close();
                    InvokeTile(name);
                });
            }
            if (editing)
            {
                foreach (string name in tiles.Except(layout))
                {
                    string tile = name;
                    Tile("+ " + name, 105, () => { layout.Add(tile); Save(); });
                }
            }
            else
            {
                LoadDevices(layoutVersion);
            }
            grid.ResumeLayout();
        }

        // Slow or unavailable device drivers must not block the desktop keyboard hook.
        async void LoadDevices(int version)
        {
            try
            {
                int volume = await Task.Run(() => Audio.Level(null));
                if (IsDisposed || version != layoutVersion) return;
                Slider("Volume", volume, value => Audio.Level(value));
            }
            catch (Exception ex) { Log.Write("volume: " + ex.Message); }
            try
            {
                int brightness = await Task.Run(() => ReadBrightness());
                if (IsDisposed || version != layoutVersion || brightness < 0) return;
                Slider("Brightness", brightness, QueueBrightness);
            }
            catch (ManagementException) { } // no brightness provider on many displays
            catch (Exception ex) { Log.Write("brightness: " + ex.Message); }
        }

        static int ReadBrightness()
        {
            using (var query = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightness"))
            using (var monitors = query.Get())
                foreach (ManagementObject monitor in monitors)
                    return Convert.ToInt32(monitor["CurrentBrightness"]);
            return -1;
        }

        async void QueueBrightness(int value)
        {
            pendingBrightness = value;
            if (settingBrightness) return;
            settingBrightness = true;
            try
            {
                while (pendingBrightness.HasValue)
                {
                    int next = pendingBrightness.Value;
                    pendingBrightness = null;
                    await Task.Run(() => SetBrightness(next));
                }
            }
            catch (Exception ex) { Log.Write("brightness: " + ex.Message); }
            finally { settingBrightness = false; }
        }

        void Slider(string name, int value, Action<int> change)
        {
            grid.Controls.Add(new Label { Text = name, Width = 88, Height = 35, TextAlign = ContentAlignment.MiddleLeft });
            var slider = new TrackBar { AccessibleName = name, Minimum = 0, Maximum = 100, Value = Math.Min(100, Math.Max(0, value)),
                TickStyle = TickStyle.None, Width = 232 };
            slider.Scroll += (s, e) =>
            {
                try { change(slider.Value); }
                catch (Exception ex) { slider.Enabled = false; Log.Write(name + ": " + ex.Message); }
            };
            grid.Controls.Add(slider);
        }

        static void SetBrightness(int value)
        {
            using (var query = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
            using (var monitors = query.Get())
                foreach (ManagementObject monitor in monitors) monitor.InvokeMethod("WmiSetBrightness", new object[] { 0u, (byte)value });
        }

        void Save()
        {
            DockState.Set("quick-tiles", string.Join("|", layout));
            Build();
        }

        void Edit(string name)
        {
            int i = layout.IndexOf(name);
            var menu = Menus.Create();
            Menus.Item(menu.Items, "Move earlier", () => { layout.RemoveAt(i); layout.Insert(i - 1, name); Save(); }, i > 0, false);
            Menus.Item(menu.Items, "Move later", () => { layout.RemoveAt(i); layout.Insert(i + 1, name); Save(); }, i < layout.Count - 1, false);
            Menus.Item(menu, "Toggle width", () => { string k = "wide:" + name; DockState.Set(k, DockState.Get(k, "0") == "0" ? "1" : "0"); Build(); });
            Menus.Item(menu, "Remove", () => { layout.Remove(name); Save(); });
            menu.Show(Cursor.Position);
        }

        [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        public static void InvokeTile(string name)
        {
            int i = Array.IndexOf(tiles, name);
            if (i < 0) return;
            if (destinations[i] != null) { Shellx.Open(destinations[i]); return; }
            byte[] keys;
            switch (name)
            {
                case "Play / pause": keys = new byte[] { 0xB3 }; break;
                case "Previous": keys = new byte[] { 0xB1 }; break;
                case "Next": keys = new byte[] { 0xB0 }; break;
                case "Record": keys = new byte[] { 0x5B, 0x12, 0x52 }; break;
                case "Project": keys = new byte[] { 0x5B, 0x50 }; break;
                default: keys = new byte[] { 0x5B, 0x4B }; break;
            }
            foreach (byte key in keys) keybd_event(key, 0, 0, UIntPtr.Zero);
            for (int k = keys.Length - 1; k >= 0; k--) keybd_event(keys[k], 0, 2, UIntPtr.Zero);
        }
    }

    // Core Audio, default multimedia render endpoint. Only the used prefix of each vtable is declared.
    static class Audio
    {
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Enumerator
        {
            void EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
            void GetDefaultAudioEndpoint(int flow, int role, out Device device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device { void Activate(ref Guid iid, int context, IntPtr args, out Endpoint endpoint); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Endpoint
        {
            void RegisterControlChangeNotify(IntPtr notify);
            void UnregisterControlChangeNotify(IntPtr notify);
            void GetChannelCount(out uint count);
            void SetMasterVolumeLevel(float value, IntPtr context);
            void SetMasterVolumeLevelScalar(float value, IntPtr context);
            void GetMasterVolumeLevel(out float value);
            void GetMasterVolumeLevelScalar(out float value);
        }

        public static int Level(int? set)
        {
            var service = (Enumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
            Device device = null;
            Endpoint volume = null;
            try
            {
                service.GetDefaultAudioEndpoint(0, 1, out device);
                Guid iid = typeof(Endpoint).GUID;
                device.Activate(ref iid, 23, IntPtr.Zero, out volume);
                if (set.HasValue) volume.SetMasterVolumeLevelScalar(set.Value / 100f, IntPtr.Zero);
                float current;
                volume.GetMasterVolumeLevelScalar(out current);
                return (int)Math.Round(100 * current);
            }
            finally
            {
                if (volume != null) Marshal.ReleaseComObject(volume);
                if (device != null) Marshal.ReleaseComObject(device);
                Marshal.ReleaseComObject(service);
            }
        }
    }
}
