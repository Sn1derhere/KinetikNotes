using System;
using KinetikNotes.Core;

namespace KinetikNotes
{
    /// <summary>Display helpers that turn stable stored values (colour names, repeat rules, edge names) into localized labels.</summary>
    static class UiText
    {
        public static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>Repeat rule ("daily", "weekly"…) as shown inline (lower case in English) or in a choices row (capitalized).</summary>
        public static string Repeat(string? value, bool menu = false)
        {
            var v = (value ?? "").Trim().ToLowerInvariant();
            if (v.Length == 0) v = "once";
            var text = Loc.TOr("Repeat." + v, v);
            return menu ? Capitalize(text) : text;
        }

        /// <summary>Screen edge ("left", "right", "top", "bottom") as shown in a sentence or a menu.</summary>
        public static string Edge(string? value, bool menu = false)
        {
            var v = (value ?? "").Trim().ToLowerInvariant();
            var text = Loc.TOr("Edge." + v, v);
            return menu ? Capitalize(text) : text;
        }
    }
}
