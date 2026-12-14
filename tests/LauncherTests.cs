// WinDock unit tests for the Launcher and Search ranking (src/Launcher/Matcher.cs). Run by scripts\test.bat.
// Adds to the Program class in ConfigTests.cs; every method whose name starts with Test_ is run.
using System;
using System.Collections.Generic;
using WinDock;

namespace WinDock.Tests
{
    public static partial class Program
    {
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
