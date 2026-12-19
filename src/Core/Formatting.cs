using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace KinetikNotes.Core
{
    public enum ListKind { Task, Bullet, Number }

    /// <summary>The formatting commands of the note menu. Pure: lines (without line ends) in, lines out.</summary>
    public static class Formatting
    {
        // indent, marker ("-" or "3."), tick box, text
        static readonly Regex ItemRx = new Regex(@"^(\s*)([-*+]|\d{1,9}[.)])\s+(\[[ xX]\](?:\s+|$))?(.*)$");
        static readonly Regex HeadingRx = new Regex(@"^#{1,6}\s+");
        static readonly Regex PrefixRx = new Regex(@"^\s*(?:(?:[-*+]|\d{1,9}[.)])\s+(?:\[[ xX]\](?:\s+|$))?|#{1,6}\s+|>\s?)?");

        public static bool IsHeading(string line) => HeadingRx.IsMatch(line);
        public static bool IsItem(string line) => ItemRx.IsMatch(line);
        /// <summary>Length of the indent and the list, heading or quote marker before a line's text.</summary>
        public static int PrefixLength(string line) => PrefixRx.Match(line).Length;

        static ListKind? Kind(string line)
        {
            var m = ItemRx.Match(line);
            if (!m.Success) return null;
            if (char.IsDigit(m.Groups[2].Value[0])) return ListKind.Number;
            return m.Groups[3].Success ? ListKind.Task : ListKind.Bullet;
        }

        static bool IsList(string line, ListKind kind) => Kind(line) == kind;

        /// <summary>Makes the lines a list of this kind, or plain lines if they already are one. Headings stay; blank lines stay unless there is only one line.</summary>
        public static string[] ToggleList(string[] lines, ListKind kind)
        {
            bool Skip(string l) => IsHeading(l) || (lines.Length > 1 && l.Trim().Length == 0);
            bool off = lines.Any(l => !Skip(l)) && lines.All(l => Skip(l) || IsList(l, kind));
            var result = lines.Select(l =>
            {
                if (Skip(l)) return l;
                var m = ItemRx.Match(l);
                var indent = m.Success ? m.Groups[1].Value : Regex.Match(l, @"^\s*").Value;
                var text = m.Success ? m.Groups[4].Value : l.Substring(indent.Length);
                if (off) return indent + text;
                // A ticked task that is already a task keeps its tick.
                var marker = kind == ListKind.Number ? "1. " : kind == ListKind.Bullet ? "- " : m.Success && m.Groups[3].Success ? "- " + m.Groups[3].Value.Trim() + " " : "- [ ] ";
                return indent + marker + text;
            }).ToArray();
            return kind == ListKind.Number && !off ? Renumber(result) : result;
        }

        /// <summary>Numbers each numbered list 1, 2, 3… from its first number, level by level.</summary>
        public static string[] Renumber(string[] lines)
        {
            var next = new SortedDictionary<int, int>();
            return lines.Select(l =>
            {
                var m = ItemRx.Match(l);
                if (l.Trim().Length == 0) return l;
                int indent = m.Success ? m.Groups[1].Length : 0;
                foreach (var k in next.Keys.Where(k => !m.Success || k > indent).ToList()) next.Remove(k);
                if (!m.Success) return l;
                var marker = m.Groups[2].Value;
                if (!char.IsDigit(marker[0])) { next.Remove(indent); return l; }
                int n = next.TryGetValue(indent, out var v) ? v : int.Parse(marker.Substring(0, marker.Length - 1));
                next[indent] = n + 1;
                return m.Groups[1].Value + n + marker[marker.Length - 1] + l.Substring(m.Groups[2].Index + marker.Length);
            }).ToArray();
        }

        /// <summary>Level 1-3 makes headings, 0 removes headings, quotes and list markers.</summary>
        public static string[] SetHeading(string[] lines, int level) =>
            lines.Select(l => l.Trim().Length == 0 && lines.Length > 1 ? l : (level > 0 ? new string('#', level) + " " : "") + l.Substring(PrefixLength(l))).ToArray();

        public static string[] ToggleQuote(string[] lines)
        {
            bool off = lines.All(l => l.TrimStart().StartsWith(">"));
            return lines.Select(l => off ? Regex.Replace(l, @"^\s*>\s?", "") : "> " + l).ToArray();
        }

        public static string[] Indent(string[] lines, bool outdent) =>
            lines.Select(l => !outdent ? (l.Trim().Length == 0 ? l : "  " + l) : Regex.Replace(l, @"^(?:\t| {1,2})", "")).ToArray();

        static HashSet<int> TaskLines(string[] lines, bool doneOnly) => // skips code blocks
            NoteDocument.Parse(string.Join("\n", lines), "").Lines.Where(l => l.Kind == LineKind.Task && (l.Done || !doneOnly)).Select(l => l.Source).ToHashSet();

        public static string[] TickAll(string[] lines, bool done)
        {
            var tasks = TaskLines(lines, false);
            return lines.Select((l, i) => tasks.Contains(i) ? NoteDocument.TaskLineRx.Replace(l, "${1}" + (done ? "x" : " ") + "${3}") : l).ToArray();
        }

        public static string[] RemoveDone(string[] lines)
        {
            var done = TaskLines(lines, true);
            return lines.Where((l, i) => !done.Contains(i)).ToArray();
        }

        /// <summary>Sorts list items (or plain lines) by their text. Lines indented under an item move with it.</summary>
        public static string[] Sort(string[] lines)
        {
            static int Ws(string l) => l.Length - l.TrimStart().Length;
            var blocks = new List<List<string>>();
            int top = lines.Where(l => l.Trim().Length > 0).Select(Ws).DefaultIfEmpty(0).Min();
            foreach (var l in lines)
                if (blocks.Count == 0 || Ws(l) <= top) blocks.Add(new List<string> { l }); else blocks[blocks.Count - 1].Add(l);
            var sorted = blocks.OrderBy(b => b[0].Trim().Length == 0).ThenBy(b => NoteDocument.Strip(b[0].Substring(PrefixLength(b[0]))), StringComparer.CurrentCultureIgnoreCase).SelectMany(b => b).ToArray();
            // The list keeps the number it started with.
            var first = Regex.Match(lines.FirstOrDefault() ?? "", @"^\s*(\d{1,9})[.)]\s");
            if (first.Success) sorted[0] = Regex.Replace(sorted[0], @"^(\s*)\d{1,9}(?=[.)]\s)", "${1}" + first.Groups[1].Value);
            return Renumber(sorted);
        }

        /// <summary>What Enter adds after a list line ("- ", "- [ ] ", "4. "), "" to end the list at an empty item, or null if it isn't one.</summary>
        public static string? Continue(string line)
        {
            var m = ItemRx.Match(line);
            if (!m.Success) return null;
            if (m.Groups[4].Value.Length == 0) return "";
            var marker = m.Groups[2].Value;
            if (char.IsDigit(marker[0])) marker = (int.Parse(marker.Substring(0, marker.Length - 1)) + 1).ToString() + marker[marker.Length - 1];
            return m.Groups[1].Value + marker + " " + (m.Groups[3].Success ? "[ ] " : "");
        }

        /// <summary>Whether text starting with this run of characters is inside the mark: "***" is bold and italic, "**" is only bold.</summary>
        static bool Marked(string fromEdge, string mark)
        {
            if (mark[0] != '*') return fromEdge.StartsWith(mark, StringComparison.Ordinal);
            int run = fromEdge.TakeWhile(c => c == '*').Count();
            return mark.Length == 2 ? run >= 2 : run == 1 || run == 3;
        }

        static string Reverse(string s) { var a = s.ToCharArray(); Array.Reverse(a); return new string(a); }

        /// <summary>Whether the text on both sides of a selection already marks it.</summary>
        public static bool IsWrapped(string before, string after, string mark) => Marked(Reverse(before), mark) && Marked(after, mark);

        /// <summary>Puts a mark such as ** around the text of each line, or takes it off if every line has it.</summary>
        public static string ToggleInline(string text, string mark)
        {
            var lines = text.Split('\n');
            var markRx = new Regex(mark == "*" ? @"(?<!\*)\*(?!\*)" : Regex.Escape(mark));
            string Inner(string t) => t.Substring(mark.Length, t.Length - 2 * mark.Length);
            // "**a** and **b**" starts and ends with the mark but isn't one marked piece.
            bool Has(string t) => t.Length > 2 * mark.Length && Marked(t, mark) && Marked(Reverse(t), mark) && !markRx.IsMatch(Inner(t));
            (string Pre, string Text, string Post) Cut(string l)
            {
                int at = PrefixLength(l);
                var rest = l.Substring(at);
                var t = rest.TrimEnd();
                return (l.Substring(0, at), t, rest.Substring(t.Length));
            }
            var cut = lines.Select(Cut).ToList();
            bool off = cut.Where(c => c.Text.Length > 0).All(c => Has(c.Text));
            return string.Join("\n", cut.Select(c => c.Text.Length == 0 ? c.Pre + c.Post
                : c.Pre + (off ? Inner(c.Text) : mark + markRx.Replace(c.Text, "") + mark) + c.Post));
        }
    }
}
