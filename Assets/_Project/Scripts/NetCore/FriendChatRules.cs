using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>The conversation of two friends as the Friends page shows it: which lines are new, when the day is written between them, what the little number on the button says.</summary>
    public static class FriendChatRules
    {
        public const int MaxLength = 300;
        /// <summary>Seconds between two looks for new lines: quick while the friends are writing, slow when nothing happened for a while (every look is a small answer that the player pays data for).</summary>
        public static float NextLook(float quietFor) => quietFor < 30f ? 3f : quietFor < 120f ? 6f : 15f;

        public static string Badge(int unread) => unread <= 0 ? "" : unread > 9 ? "9+" : unread.ToString();

        /// <summary>PostgREST's answer for a function that this database does not have.</summary>
        public static bool ServerHasNone(string errorCode) => errorCode != null && errorCode.StartsWith("Could not find the function", StringComparison.Ordinal);

        /// <summary>The lines with an id that is not shown yet, in order. The answer to "after 12" may come twice when two looks overlap.</summary>
        public static List<T> Fresh<T>(IEnumerable<T> had, IEnumerable<T> got, Func<T, long> id)
        {
            long last = 0; if (had != null) foreach (var h in had) last = Math.Max(last, id(h));
            var l = new List<T>(); if (got != null) foreach (var g in got) if (id(g) > last) { l.Add(g); last = id(g); }
            return l;
        }

        /// <summary>"Today", "Yesterday" or "24 Dec" above the first line of a day; empty when the line is of the same day as the one before.</summary>
        public static string DayLine(DateTime? before, DateTime at, DateTime today)
        {
            if (before.HasValue && before.Value.Date == at.Date) return "";
            int d = (today.Date - at.Date).Days;
            return d <= 0 ? "Today" : d == 1 ? "Yesterday" : at.ToString(at.Year == today.Year ? "d MMM" : "d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
