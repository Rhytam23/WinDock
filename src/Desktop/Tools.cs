using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace WinDock
{
    internal static class Tools
    {
        // Prefer the installed application from the shell. These are additional entry points.
        // Use the tool name as its stable key so adding a tool cannot redirect existing pins.
        static readonly string[,] links = {
            { "WinDock Settings", "windock:settings" }, { "System Settings", "ms-settings:" },
            { "Activity Monitor", "taskmgr.exe" }, { "Force Quit", "taskmgr.exe" },
            { "Calculator", "calc.exe" }, { "Text Editor", "notepad.exe" },
            { "Screenshot", "ms-screenclip:" }, { "Terminal", "wt.exe" },
            { "Backup", "ms-settings:backup" }, { "Files", "windock:files" },
            { "Overview", "windock:overview" }, { "Quick Panel", "windock:panel" },
            { "Image and PDF Viewer", "windock:viewer" }, { "Music and Video Player", "windock:media" },
            { "Calendar", "outlookcal:" }, { "Clock", "ms-clock:" }, { "Contacts", "ms-people:" },
            { "Reminders", "ms-todo:" }, { "Notes", "ms-stickynotes:" }
        };

        static string Key(int index) { return "windock:tool-" + links[index, 0].Replace(" ", "-").ToLowerInvariant(); }

        public static IEnumerable<AppEntry> Shortcuts()
        {
            for (int i = 0; i < links.GetLength(0); i++)
                yield return new AppEntry { Name = links[i, 0], Target = Key(i) };
        }

        public static bool Run(string target)
        {
            if (target == null || !target.StartsWith("windock:", StringComparison.OrdinalIgnoreCase)) return false;
            if (target.StartsWith("windock:tool-"))
                for (int i = 0; i < links.GetLength(0); i++)
                    if (target == Key(i)) { target = links[i, 1]; break; }
            switch (target)
            {
                case "windock:settings": App.ShowSettings(null); break;
                case "windock:overview": Overview.Open(); break;
                case "windock:panel": QuickPanel.Open(); break;
                case "windock:files": FilesWindow.Launch(null); break;
                case "windock:viewer":
                case "windock:media":
                    using (var dialog = new OpenFileDialog {
                        Filter = target == "windock:viewer" ? "Pictures and documents|*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.pdf;*.webp" :
                            "Music and video|*.mp3;*.wav;*.flac;*.m4a;*.mp4;*.mkv;*.mov;*.avi;*.webm" })
                        if (dialog.ShowDialog() == DialogResult.OK) Shellx.Open(dialog.FileName);
                    break;
                default:
                    if (target.StartsWith("windock:")) return true;
                    try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
                    catch (Exception ex) { MessageBox.Show(ex.Message, "WinDock"); }
                    break;
            }
            return true;
        }

        public static Version ReleaseVersion(string file)
        {
            var match = System.Text.RegularExpressions.Regex.Match(Path.GetFileName(file),
                @"^WinDock-(?:Setup-(\d+\.\d+\.\d+)\.exe|(\d+\.\d+\.\d+)-portable\.zip)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            Version version;
            return match.Success && Version.TryParse(match.Groups[1].Value + match.Groups[2].Value, out version) ? version : null;
        }

        public static void CompareRelease()
        {
            using (var file = new OpenFileDialog { Title = "Compare release versions", Filter = "WinDock releases|WinDock-Setup-*.exe;WinDock-*-portable.zip" })
            {
                if (file.ShowDialog() != DialogResult.OK) return;
                Version version = ReleaseVersion(file.FileName);
                string result = version == null ? "The filename does not contain a release version." :
                    "Installed " + App.Version + "   •   Selected " + version + Environment.NewLine +
                    (version > new Version(App.Version) ? "The selected version is newer." :
                        version < new Version(App.Version) ? "The installed version is newer." : "The versions match.");
                MessageBox.Show(result + Environment.NewLine + "Only the filename is compared. This does not verify the file.", "WinDock");
            }
        }

        public static void CheckUpdates()
        {
            if (MessageBox.Show("Installed version " + App.Version + ". Open the releases page in your browser to compare versions?",
                "Check for updates", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                Shellx.Open("https://github.com/Rhytam23/WinDock/releases/latest");
        }
    }
}
