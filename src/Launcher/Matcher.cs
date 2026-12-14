// WinDock - ranks the items the Launcher and Search show for what the user typed. No WinForms here, so the
// ranking can be unit tested (tests\LauncherTests.cs).
using System;
using System.Collections.Generic;

namespace WinDock
{
    public static class Matcher
    {
        /// <summary>
        /// Items whose name matches the query, best first. An empty query returns every item, A-Z.
        /// Ranking: the name starts with the query (best), a later word starts with it, or the query appears inside a
        /// word. Equal ranks sort A-Z. Case is ignored.
        /// </summary>
        public static List<T> Rank<T>(IEnumerable<T> items, Func<T, string> name, string query)
        {
            string q = (query ?? "").Trim().ToLowerInvariant();
            var hits = new List<Hit<T>>();
            foreach (T item in items)
            {
                string n = name(item) ?? "";
                int rank = Score(n, q);
                if (rank >= 0) hits.Add(new Hit<T> { Item = item, Rank = rank, Name = n });
            }
            hits.Sort((a, b) =>
            {
                if (a.Rank != b.Rank) return a.Rank.CompareTo(b.Rank);
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            var result = new List<T>(hits.Count);
            foreach (var h in hits) result.Add(h.Item);
            return result;
        }

        /// <summary>-1 when the name does not match; 0 when it starts with the query; 1 when a word starts with it;
        /// 2 when it appears inside a word. An empty query matches everything with rank 0.</summary>
        public static int Score(string name, string query)
        {
            string q = (query ?? "").ToLowerInvariant();
            if (q.Length == 0) return 0;
            string n = (name ?? "").ToLowerInvariant();
            if (n.StartsWith(q, StringComparison.Ordinal)) return 0;
            for (int i = 1; i < n.Length; i++)
            {
                if (IsSeparator(n[i - 1]) && i + q.Length <= n.Length && string.CompareOrdinal(n, i, q, 0, q.Length) == 0)
                    return 1;
            }
            if (n.IndexOf(q, StringComparison.Ordinal) >= 0) return 2;
            return -1;
        }

        static bool IsSeparator(char c)
        {
            return c == ' ' || c == '-' || c == '_' || c == '.' || c == '(' || c == '[' || c == '&' || c == '\'';
        }

        class Hit<T>
        {
            public T Item;
            public int Rank;
            public string Name;
        }
    }
}
