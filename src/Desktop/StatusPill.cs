using System;
using System.Collections.Generic;
using System.Drawing;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinDock
{
    sealed class StatusPill : Form
    {
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        readonly Media media = new Media();
        readonly BatteryWarnings warnings = new BatteryWarnings();
        readonly List<string> recent = new List<string>();
        readonly List<string> clips = new List<string>();
        uint sequence = GetClipboardSequenceNumber();
        PowerLineStatus previous = PowerLineStatus.Unknown;
        DateTime until, urgentUntil;
        string message;
        bool expanded, copied;
        readonly Timer animation = new Timer { Interval = 16 };
        int targetWidth, targetHeight;

        public StatusPill()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.Black;
            ForeColor = Color.White;
            DoubleBuffered = true;
            Size = new Size(94, 26);
            animation.Tick += (s, e) => ResizeStep();
            MouseEnter += (s, e) => { expanded = true; LayoutPill(); };
            MouseLeave += (s, e) => { expanded = false; LayoutPill(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public static int Percent()
        {
            var power = SystemInformation.PowerStatus;
            if (power.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery) ||
                power.BatteryLifePercent > 1 || power.BatteryLifePercent < 0) return -1;
            return (int)Math.Round(100 * power.BatteryLifePercent);
        }

        static void Remember(List<string> history, string text)
        {
            history.Remove(text);
            history.Insert(0, text);
            if (history.Count > 5) history.RemoveAt(5);
        }

        public void Notify(string text, bool urgent)
        {
            Remember(recent, text);
            if (!urgent && DateTime.UtcNow < urgentUntil) return;
            copied = false;
            message = text;
            until = DateTime.UtcNow.AddSeconds(urgent ? 8 : 4);
            if (urgent) { urgentUntil = until; SystemSounds.Exclamation.Play(); }
        }

        public void ResetClipboard()
        {
            sequence = GetClipboardSequenceNumber();
            clips.Clear();
            if (copied) { message = null; until = DateTime.MinValue; copied = false; Invalidate(); }
        }

        public void RefreshStatus(bool fullscreen)
        {
            var line = SystemInformation.PowerStatus.PowerLineStatus;
            int percent = Percent();
            if (previous != PowerLineStatus.Unknown && previous != line && percent >= 0)
                Notify((line == PowerLineStatus.Online ? "Charging" : "On battery") + "   " + percent + "%", false);
            previous = line;
            if (line == PowerLineStatus.Online) warnings.Update(true, percent);
            if (line == PowerLineStatus.Offline && App.Cfg.GetBool("battery-warnings", true) &&
                warnings.Update(false, percent) != 0)
                Notify(percent + "%   Plug in your charger" + (percent <= 10 ? " now – your PC will sleep soon" : ""), true);
            if (line == PowerLineStatus.Online && DateTime.UtcNow < urgentUntil)
            {
                urgentUntil = DateTime.MinValue;
                Notify("Charging   " + percent + "%", false);
            }
            bool enabled = App.Cfg.GetBool("pill", true) && !fullscreen;
            if (enabled && App.Cfg.GetBool("pill-media", true)) media.Refresh(() =>
            {
                if (!string.IsNullOrEmpty(media.Title) && DateTime.UtcNow >= until)
                {
                    copied = false;
                    message = media.Title;
                    until = DateTime.UtcNow.AddSeconds(4);
                }
                Invalidate();
            });
            if (!enabled || !App.Cfg.GetBool("clipboard-preview", false)) ResetClipboard();
            else if (GetClipboardSequenceNumber() != sequence)
            {
                sequence = GetClipboardSequenceNumber();
                try
                {
                    if (Clipboard.ContainsText() && !Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing"))
                    {
                        string text = Clipboard.GetText();
                        if (text.Length > 0 && text.Length <= 4096)
                        {
                            Remember(clips, text);
                            if (DateTime.UtcNow >= until)
                            {
                                copied = true;
                                message = "Copied   " + Preview(text);
                                until = DateTime.UtcNow.AddSeconds(3);
                            }
                        }
                    }
                }
                catch (ExternalException) { }
            }
            if (!enabled && DateTime.UtcNow >= urgentUntil) { Hide(); expanded = false; animation.Stop(); return; }
            LayoutPill();
            if (!Visible) Show();
            Invalidate();
        }

        static string Preview(string text)
        {
            return text.Substring(0, Math.Min(48, text.Length)).Replace('\r', ' ').Replace('\n', ' ');
        }

        void LayoutPill()
        {
            bool banner = DateTime.UtcNow < until;
            targetWidth = expanded ? 410 : banner ? 380 : 96;
            targetHeight = expanded ? 148 + clips.Count * 23 : banner ? 42 : 26;
            Rectangle screen = Screen.PrimaryScreen.Bounds;
            if (targetWidth != Width || targetHeight != Height || !Visible ||
                Left != screen.Left + (screen.Width - Width) / 2 || Top != screen.Top + 3) ResizeStep();
        }

        void ResizeStep()
        {
            var screen = Screen.PrimaryScreen.Bounds;
            int w = Math.Abs(targetWidth - Width) < 4 ? targetWidth : Width + (targetWidth - Width) / 3;
            int h = Math.Abs(targetHeight - Height) < 4 ? targetHeight : Height + (targetHeight - Height) / 3;
            Bounds = new Rectangle(screen.Left + (screen.Width - w) / 2, screen.Top + 3, w, h);
            using (var path = Theme.Rounded(ClientRectangle, 13))
            {
                var old = Region; Region = new Region(path);
                if (old != null) old.Dispose();
            }
            animation.Enabled = w != targetWidth || h != targetHeight;
            Invalidate();
        }

        void Line(Graphics g, string text, int y)
        {
            TextRenderer.DrawText(g, text, Font, new Rectangle(8, y, Width - 16, 22), ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.HighQuality(g);
            if (!expanded)
            {
                Line(g, DateTime.UtcNow < until ? message : "•   •   •", Height / 2 - 11);
                return;
            }
            int level = Percent();
            Line(g, DateTime.Now.ToString("ddd d MMM   t") + (level < 0 ? "" : "     " + level + "%"), 8);
            if (level >= 0)
                using (var pen = new Pen(Color.MediumSpringGreen, 3)) g.DrawArc(pen, 14, 10, 18, 18, -90, level * 3.6f);
            Line(g, recent.Count == 0 ? "No recent alerts" : recent[0], 36);
            if (App.Cfg.GetBool("pill-media", true) && media.Title != null)
            {
                if (media.Artwork != null) g.DrawImage(media.Artwork, 12, 56, 26, 26);
                TextRenderer.DrawText(g, media.Title, Font, new Rectangle(44, 58, Math.Max(1, Width - 64), 22), Color.LightSkyBlue,
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            }
            else Line(g, recent.Count < 2 ? "" : recent[1], 58);
            string[] labels = { "Previous", "Play / pause", "Next", "Clear" };
            for (int i = 0; i < labels.Length; i++)
                TextRenderer.DrawText(g, labels[i], Font, new Rectangle(i * Width / 4, 88, Width / 4, 28), Color.LightSkyBlue,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            for (int i = 0; i < clips.Count; i++) Line(g, Preview(clips[i]), 125 + i * 23);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Y >= 88 && e.Y <= 116)
            {
                int action = e.X * 4 / Width;
                if (action == 3) { recent.Clear(); ResetClipboard(); LayoutPill(); Invalidate(); }
                else QuickPanel.InvokeTile(new[] { "Previous", "Play / pause", "Next" }[action]);
            }
            else if (e.Y >= 125 && (e.Y - 125) / 23 < clips.Count)
            {
                try { Clipboard.SetText(clips[(e.Y - 125) / 23]); } catch (ExternalException) { }
            }
            else Shellx.Open("ms-settings:notifications");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { animation.Dispose(); media.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
