// WinDock unit tests for the settings file parser (src/Config.cs). No test framework or packages are needed:
// every method whose name starts with Test_ is run, and the program exits with 1 if any check fails.
// Run from the repository root with scripts\test.bat.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using WinDock;

namespace WinDock.Tests
{
    public static partial class Program
    {
        static int passed, failed;
        static string current = "";

        static void Check(bool ok, string what)
        {
            if (ok) { passed++; return; }
            failed++;
            Console.WriteLine("FAIL " + current + ": " + what);
        }

        static void Equal<T>(T expected, T actual, string what)
        {
            bool same;
            var e = expected as System.Collections.IEnumerable;
            var a = actual as System.Collections.IEnumerable;
            if (e != null && a != null && !(expected is string))
                same = e.Cast<object>().SequenceEqual(a.Cast<object>());
            else
                same = Equals(expected, actual);
            if (!same) Console.WriteLine("  expected [" + Show(expected) + "] but got [" + Show(actual) + "]");
            Check(same, what);
        }

        static string Show(object o)
        {
            if (o == null) return "null";
            var list = o as System.Collections.IEnumerable;
            if (list != null && !(o is string))
                return "{" + string.Join(", ", list.Cast<object>().Select(x => x == null ? "null" : x.ToString()).ToArray()) + "}";
            return o.ToString();
        }

        [STAThread]
        public static int Main()
        {
            var tests = typeof(Program).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(m => m.Name.StartsWith("Test_"))
                .OrderBy(m => m.Name, StringComparer.Ordinal)
                .ToList();

            foreach (var t in tests)
            {
                current = t.Name;
                try { t.Invoke(null, null); }
                catch (TargetInvocationException ex)
                {
                    failed++;
                    Console.WriteLine("FAIL " + current + ": exception " + ex.InnerException.GetType().Name + ": " + ex.InnerException.Message);
                }
            }

            Console.WriteLine();
            Console.WriteLine(passed + " checks passed, " + failed + " failed, in " + tests.Count + " tests.");
            return failed == 0 ? 0 : 1;
        }

        static Config Parse(string text)
        {
            var c = new Config();
            c.Parse(text);
            return c;
        }

        // ---- settings ----

        static void Test_TaskbarState()
        {
            int state;
            foreach (var text in new[] { "", "garbage", "-1", "4", "99999999999" })
                Check(!Config.TryTaskbarState(text, out state), "reject invalid taskbar state " + text);
            for (int i = 0; i < 4; i++)
                Check(Config.TryTaskbarState(" " + i + "\r\n", out state) && state == i, "restore flags " + i);
        }

        static void Test_DuplicateSliderSetting()
        {
            var cfg = Parse("dock-size = 32\ndock-size = 64");
            cfg.SetIntQuiet("dock-size", 50);
            Equal(50, cfg.GetInt("dock-size", 48, 24, 128), "slider updates the effective value");
        }

        static void Test_SpacedKeysAreKept()
        {
            var c = Parse("windowbuttons exclude = chrome.exe\nwindowbuttons exclude = firefox.exe");
            Equal(new[] { "chrome.exe", "firefox.exe" }, c.GetAll("windowbuttons exclude").ToArray(), "repeatable key keeps every value in order");
        }

        static void Test_LastValueWins()
        {
            var c = Parse("dock size = 40\ndock size = 60");
            Equal("60", c.Get("dock size", null), "a repeated single key uses its last value");
        }

        static void Test_QuotedPins()
        {
            foreach (string label in new[] { null, "#1", "Work #2", "Two | Three", "A \"quote\" #3", "X = Y" })
            {
                var pin = new PinEntry(label, @"C:\Work\Tax #1.pdf", true);
                var saved = Parse("---\n" + pin.ToLine() + "  # comment").Pins.Single();
                Equal(label, saved.Label, "quoted label");
                Equal(pin.Target, saved.Target, "filename with a literal hash");
                Check(saved.RightSide, "quoted pin remains on the right");
            }
            Equal(@"C:\Work\Tax.pdf", Parse(@"C:\Work\Tax.pdf  # note").Pins.Single().Target, "legacy pin comment");
        }

        static void Test_CommentsAreIgnored()
        {
            var c = Parse("# a comment\n   # an indented comment\nhide-taskbar = off   # trailing comment");
            Equal("off", c.Get("hide-taskbar", null), "trailing comment is removed from the value");
            Equal(0, c.Pins.Count, "comment lines create no pins");
        }

        static void Test_HashInsideAddressSurvives()
        {
            var c = Parse("https://example.com/#top");
            Equal(1, c.Pins.Count, "a URL with # is still a pin");
            Equal("https://example.com/#top", c.Pins[0].Target, "the # in the URL is kept");
        }

        static void Test_UnknownLinesAreIgnored()
        {
            var c = Parse("this is not a setting\nhide-taskbar = off");
            Equal("off", c.Get("hide-taskbar", null), "a setting after an unknown line is still read");
            Equal(0, c.Pins.Count, "an unknown line is not a pin");
        }

        static void Test_EmptyInputGivesNothing()
        {
            var a = Parse("");
            var b = Parse("   \n\n  \n");
            Equal(0, a.Pins.Count + b.Pins.Count, "no pins from empty or blank input");
            Equal(0, a.GetAll("anything").Count + b.GetAll("anything").Count, "no values from empty or blank input");
        }

        static void Test_WindowsLineEndingsAreHandled()
        {
            var c = Parse("a = 1\r\nb = 2\r\nNotepad | C:\\Windows\\notepad.exe\r\n");
            Equal("1", c.Get("a", null), "first setting with CRLF endings");
            Equal("2", c.Get("b", null), "second setting with CRLF endings");
            Equal(1, c.Pins.Count, "pin with CRLF endings");
        }

        static void Test_IntIsClampedAndFallsBack()
        {
            Equal(100, Parse("dock size = 999").GetInt("dock size", 50, 20, 100), "value above the maximum is clamped");
            Equal(20, Parse("dock size = 5").GetInt("dock size", 50, 20, 100), "value below the minimum is clamped");
            Equal(50, Parse("dock size = abc").GetInt("dock size", 50, 20, 100), "text that is not a number gives the default");
            Equal(50, Parse("").GetInt("dock size", 50, 20, 100), "missing key gives the default");
        }

        static void Test_BooleanWords()
        {
            foreach (string word in new[] { "on", "yes", "true", "1", "ON" })
                Equal(true, Parse("x = " + word).GetBool("x", false), "'" + word + "' means on");
            foreach (string word in new[] { "off", "no", "false", "0" })
                Equal(false, Parse("x = " + word).GetBool("x", true), "'" + word + "' means off");
            Equal(true, Parse("").GetBool("x", true), "missing key gives the default");
        }

        // ---- pins ----

        static void Test_PinWithLabel()
        {
            var c = Parse("Notepad | C:\\Windows\\notepad.exe");
            Equal("Notepad", c.Pins[0].Label, "label before the bar");
            Equal("C:\\Windows\\notepad.exe", c.Pins[0].Target, "target after the bar");
            Equal(false, c.Pins[0].IsWebsite, "a file is not a website");
        }

        static void Test_PinWithoutLabel()
        {
            var c = Parse("C:\\Users\\me\\Documents");
            Equal(null, c.Pins[0].Label, "no label when there is no bar");
            Equal("C:\\Users\\me\\Documents", c.Pins[0].Target, "the whole line is the target");
        }

        static void Test_WebsitePin()
        {
            var c = Parse("Docs | https://example.com");
            Equal(true, c.Pins[0].IsWebsite, "https address is a website");
            Equal("https://example.com", c.Pins[0].Target, "website target");
        }

        static void Test_ShellAndUriTargets()
        {
            var c = Parse("ms-settings:display\nshell:Downloads\nmailto:someone@example.com");
            Equal(3, c.Pins.Count, "settings page, shell folder and mailto are all pins");
        }

        static void Test_DividerMovesPinsToRightSide()
        {
            var c = Parse("A | C:\\a.exe\n---\nB | C:\\b.exe");
            Equal(false, c.Pins[0].RightSide, "pin before the divider is on the left");
            Equal(true, c.Pins[1].RightSide, "pin after the divider is on the right");
        }

        static void Test_PinLineRoundTrip()
        {
            var first = new PinEntry("Notepad", "C:\\Windows\\notepad.exe", false);
            var again = Parse(first.ToLine()).Pins[0];
            Equal(first.Label, again.Label, "label survives ToLine and Parse");
            Equal(first.Target, again.Target, "target survives ToLine and Parse");
        }

        static void Test_PinLineWithoutLabel()
        {
            var pin = new PinEntry(null, "https://example.com", false);
            Equal("https://example.com", pin.ToLine(), "a pin without a label is written as its target");
        }

        // ---- the documented example must stay valid ----

        static void Test_SpecExampleParses()
        {
            string spec = File.ReadAllText("SPEC.md");
            int section = spec.IndexOf("## 13. Configuration file", StringComparison.Ordinal);
            Check(section >= 0, "SPEC.md has section 13");
            int open = spec.IndexOf("```", section, StringComparison.Ordinal);
            int close = spec.IndexOf("```", open + 3, StringComparison.Ordinal);
            Check(open >= 0 && close > open, "section 13 has an example block");
            string example = spec.Substring(open + 3, close - open - 3);
            example = example.Substring(example.IndexOf('\n') + 1);

            var c = Parse(example);
            Equal(4, c.Pins.Count, "the example has four dock items (file, folder, website, settings page)");
            Equal(0, c.Pins.Count(p => p.RightSide), "no items after the divider in the example");
            Equal(new[] { "chrome.exe" }, c.GetAll("windowbuttons exclude").ToArray(), "example exclusion is read");
            Equal(new[] { "claude.exe" }, c.GetAll("titlerow remove").ToArray(), "example title row removal is read");
            Equal("Win+Space", c.Get("hotkey-search", null), "example hotkey is read");
        }
    }
}
