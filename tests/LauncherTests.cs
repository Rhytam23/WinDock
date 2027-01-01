// WinDock unit tests for the Launcher and Search ranking (src/Launcher/Matcher.cs). Run by scripts\test.bat.
// Adds to the Program class in ConfigTests.cs; every method whose name starts with Test_ is run.
using System;
using System.Collections.Generic;
using System.Reflection;
using WinDock;

namespace WinDock.Tests
{
    public static partial class Program
    {
        static void Test_SearchRetainsKeyboardSelection()
        {
            App.Cfg = new Config();
            Theme.Cfg = App.Cfg;
            using (var form = new SearchWindow())
            {
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                var type = form.GetType();
                var pages = new List<SettingsPage> {
                    new SettingsPage { Title = "Beta" }, new SettingsPage { Title = "Better" }
                };
                type.GetField("pages", flags).SetValue(form, pages);
                var box = (System.Windows.Forms.TextBox)type.GetField("box", flags).GetValue(form);
                var selection = type.GetField("selected", flags);
                box.Text = "be";
                type.GetMethod("SelectResult", flags).Invoke(form, new object[] { 1 });
                pages.Add(new SettingsPage { Title = "Before" });
                type.GetMethod("Filter", flags).Invoke(form, null);
                Equal(2, (int)selection.GetValue(form), "same selection when an earlier result arrives");
                for (int i = 0; i < 12; i++) pages.Add(new SettingsPage { Title = "Be" + i });
                type.GetMethod("Filter", flags).Invoke(form, null);
                Equal(14, (int)selection.GetValue(form), "selection follows a large insertion");
                pages.RemoveRange(3, 12);
                type.GetMethod("Filter", flags).Invoke(form, null);
                Equal(0, (int)type.GetField("first", flags).GetValue(form), "all visible rows fit after a shorter refresh");
                box.Text = "bet";
                Equal(0, (int)selection.GetValue(form), "new query resets selection");
            }
        }

        static void Test_ResultScrolling()
        {
            Equal(0, SearchWindow.FirstRow(0, 7), "last visible item");
            Equal(1, SearchWindow.FirstRow(0, 8), "ninth item");
            Equal(13, SearchWindow.FirstRow(0, 20), "jump ahead");
            Equal(2, SearchWindow.FirstRow(10, 2), "scroll backwards");
        }

        static void Test_LauncherViews()
        {
            Equal("Games", LauncherWindow.Category("Chess"), "game");
            Equal("Utilities", LauncherWindow.Category("Calculator"), "utility");
            Equal("Productivity", LauncherWindow.Category("Notes"), "productivity");
            Equal("Creativity", LauncherWindow.Category("Paint"), "drawing");
            Equal("Other", LauncherWindow.Category("Unclassified"), "fallback");
            var a = new AppEntry { Name = "A" };
            var b = new AppEntry { Name = "B", Uses = 4, Installed = new System.DateTime(2026, 1, 1) };
            Check(LauncherWindow.CompareApps(a, b, 0) < 0, "alphabetical order");
            Check(LauncherWindow.CompareApps(a, b, 1) > 0, "most used first");
            Check(LauncherWindow.CompareApps(a, b, 2) > 0, "known installation dates first");
        }

        static void Test_SearchVisibility()
        {
            Check(!UserFiles.LocalRoot(@"\\server\share"), "skip network paths without probing them");
            Check(!UserFiles.LocalRoot("//server/share"), "skip alternate network paths");
            Check(!UserFiles.Visible(".private", 0), "ignore dot entries");
            Check(!UserFiles.Visible("system", System.IO.FileAttributes.System), "ignore system files");
            Check(!UserFiles.Visible("hidden", System.IO.FileAttributes.Hidden), "ignore hidden files");
            Check(UserFiles.Visible("folder", System.IO.FileAttributes.Directory), "show ordinary folders");
            var scan = UserFiles.Scan(new[] { "src" }, 500);
            Check(scan.Contains(System.IO.Path.GetFullPath(@"src\Launcher\Matcher.cs")), "scan subfolders");
            Equal(2, UserFiles.Scan(new[] { "src", "tests" }, 1).Count, "each root has its own cap");
        }

        static void Test_TypingNoteFindsNotepadFirst()
        {
            var apps = new List<string> { "Calculator", "Notes", "Microsoft Edge", "Notepad" };
            var r = Matcher.Rank(apps, s => s, "note");
            Equal("Notepad", r[0], "note puts Notepad first");
            Equal(2, r.Count, "only the two note apps match");
        }

        static void Test_PrefixBeatsWordStartBeatsInsideWord()
        {
            var names = new List<string> { "Xnotex", "Sticky Notes", "Notes", "Microsoft Note" };
            var r = Matcher.Rank(names, s => s, "note");
            Equal(new List<string> { "Notes", "Microsoft Note", "Sticky Notes", "Xnotex" }, r, "prefix, then word start, then inside a word");
        }

        static void Test_MatchingIgnoresCase()
        {
            var names = new List<string> { "Notepad" };
            Equal(1, Matcher.Rank(names, s => s, "NoTe").Count, "query case is ignored");
            Equal(1, Matcher.Rank(new List<string> { "NOTEPAD" }, s => s, "note").Count, "name case is ignored");
        }

        static void Test_EmptyQueryListsEverythingAZ()
        {
            var names = new List<string> { "b", "A", "c" };
            Equal(new List<string> { "A", "b", "c" }, Matcher.Rank(names, s => s, ""), "empty query returns all, A-Z");
            Equal(new List<string> { "A", "b", "c" }, Matcher.Rank(names, s => s, "   "), "blank query behaves like empty");
        }

        static void Test_NoMatchGivesEmptyList()
        {
            var names = new List<string> { "Calculator", "Paint" };
            Equal(0, Matcher.Rank(names, s => s, "zzz").Count, "no match returns nothing");
        }

        static void Test_WordStartsAfterSeparators()
        {
            Equal(1, Matcher.Score("Visual Studio", "stud"), "a word after a space starts a word");
            Equal(1, Matcher.Score("Visual-Studio", "stud"), "a word after a dash starts a word");
            Equal(1, Matcher.Score("Paint (Beta)", "beta"), "a word inside brackets starts a word");
            Equal(2, Matcher.Score("Notepad", "pad"), "inside a word ranks lower");
            Equal(-1, Matcher.Score("Notepad", "ntp"), "letters that are not a substring do not match");
        }

        static void Test_NullNamesDoNotCrash()
        {
            var items = new List<string> { null, "Notes" };
            Equal(1, Matcher.Rank(items, s => s, "note").Count, "a null name is skipped and the rest still match");
        }
    }
}
