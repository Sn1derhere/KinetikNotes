using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using KinetikNotes.Core;

namespace KinetikNotes
{
    /// <summary>The right-click menu on a note's text: lists, text styles, things to insert. Picking one while reading starts editing at that line.</summary>
    public partial class NoteWindow
    {
        int clickedLine = -1; // index in the file of the line that was right-clicked while reading; -1 for none

        void InitFormat()
        {
            BodyHost.PreviewMouseRightButtonDown += (s, e) =>
            {
                // Like other editors: a right-click outside the selection moves the caret there first.
                if (!editing || editor == null || !(editor.GetPositionFromPoint(e.GetPosition(editor)) is { } p)) return;
                int at = editor.Document.GetOffset(p.Location);
                if (at < editor.SelectionStart || at > editor.SelectionStart + editor.SelectionLength) editor.Select(at, 0);
            };
            BodyHost.PreviewMouseRightButtonUp += (s, e) =>
            {
                clickedLine = -1;
                for (var d = e.OriginalSource as DependencyObject; d != null && d != ViewPanel; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
                    if (d is FrameworkElement { Tag: int line }) { clickedLine = line; break; }
                Activate();
                ShowTextMenu();
                e.Handled = true;
            };
        }

        void ShowTextMenu(bool atCaret = false)
        {
            var m = BuildTextMenu();
            if (atCaret) OpenMenu(m, BodyHost, System.Windows.Controls.Primitives.PlacementMode.Center); else OpenMenu(m);
        }

        internal ContextMenu BuildTextMenu()
        {
            var m = new ContextMenu();
            if (note.Doc.Locked) { AddNoteItems(m); return m; }
            static MenuItem Sub(string header, params Control[] items)
            {
                var s = new MenuItem { Header = header };
                foreach (var i in items) s.Items.Add(i);
                return s;
            }
            if (editing && editor != null)
            {
                bool sel = editor.SelectionLength > 0;
                m.Items.Add(Menus.Item(Loc.T("Menu.Undo"), () => editor.Undo(), "Ctrl+Z", enabled: editor.CanUndo));
                m.Items.Add(Menus.Item(Loc.T("Menu.Cut"), () => editor.Cut(), "Ctrl+X", enabled: sel));
                m.Items.Add(Menus.Item(Loc.T("Menu.Copy"), () => editor.Copy(), "Ctrl+C", enabled: sel));
                m.Items.Add(Menus.Item(Loc.T("Menu.Paste"), Paste, "Ctrl+V"));
                m.Items.Add(Menus.Item(Loc.T("Menu.SelectAll"), () => editor.SelectAll(), "Ctrl+A"));
            }
            else
            {
                m.Items.Add(Menus.Item(Loc.T("Menu.Edit"), () => EditHere(false), "Enter"));
                m.Items.Add(Menus.Item(Loc.T("Menu.CopyNoteText"), CopyText));
                m.Items.Add(Menus.Item(Loc.T("Menu.Paste"), () => { EditHere(); Paste(); }, "Ctrl+V"));
            }
            m.Items.Add(new Separator());
            m.Items.Add(Menus.Item(Loc.T("Menu.Checklist"), () => FormatList(ListKind.Task), "Ctrl+Shift+C"));
            m.Items.Add(Menus.Item(Loc.T("Menu.BulletedList"), () => FormatList(ListKind.Bullet), "Ctrl+Shift+L"));
            m.Items.Add(Menus.Item(Loc.T("Menu.NumberedList"), () => FormatList(ListKind.Number), "Ctrl+Shift+N"));
            m.Items.Add(Sub(Loc.T("Menu.ListTools"),
                Menus.Item(Loc.T("Menu.Indent"), () => FormatLines(l => Formatting.Indent(l, false)), "Ctrl+]"),
                Menus.Item(Loc.T("Menu.Outdent"), () => FormatLines(l => Formatting.Indent(l, true)), "Ctrl+["),
                Menus.Item(Loc.T("Menu.SortAZ"), SortList),
                new Separator(),
                Menus.Item(Loc.T("Menu.TickAll"), () => WholeNote(l => Formatting.TickAll(l, true))),
                Menus.Item(Loc.T("Menu.UntickAll"), () => WholeNote(l => Formatting.TickAll(l, false))),
                Menus.Item(Loc.T("Menu.RemoveTicked"), () => WholeNote(Formatting.RemoveDone))));
            m.Items.Add(new Separator());
            m.Items.Add(Sub(Loc.T("Menu.TextStyle"),
                Menus.Item(Loc.T("Menu.Bold"), () => FormatInline("**"), "Ctrl+B"),
                Menus.Item(Loc.T("Menu.Italic"), () => FormatInline("*"), "Ctrl+I"),
                Menus.Item(Loc.T("Menu.Strikethrough"), () => FormatInline("~~"), "Ctrl+Shift+X"),
                Menus.Item(Loc.T("Menu.Highlight"), () => FormatInline("=="), "Ctrl+Shift+H"),
                Menus.Item(Loc.T("Menu.Code"), () => FormatInline("`")),
                new Separator(),
                Menus.Item(Loc.T("Menu.LargeHeading"), () => FormatLines(l => Formatting.SetHeading(l, 1)), "Ctrl+1"),
                Menus.Item(Loc.T("Menu.MediumHeading"), () => FormatLines(l => Formatting.SetHeading(l, 2)), "Ctrl+2"),
                Menus.Item(Loc.T("Menu.SmallHeading"), () => FormatLines(l => Formatting.SetHeading(l, 3)), "Ctrl+3"),
                Menus.Item(Loc.T("Menu.Quote"), () => FormatLines(Formatting.ToggleQuote)),
                Menus.Item(Loc.T("Menu.PlainText"), () => FormatLines(l => Formatting.SetHeading(l, 0)), "Ctrl+0")));
            m.Items.Add(Sub(Loc.T("Menu.Insert"),
                Menus.Item(Loc.T("Menu.Date"), () => InsertText(Loc.FormatDate("fullDate", DateTime.Now))),
                Menus.Item(Loc.T("Menu.Time"), () => InsertText(DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture))),
                Menus.Item(Loc.T("Menu.DateTime"), () => InsertText(Loc.FormatDate("fullDate", DateTime.Now) + " " + DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture))),
                new Separator(),
                Menus.Item(Loc.T("Menu.Link"), InsertLink, "Ctrl+K"),
                Menus.Item(Loc.T("Menu.PictureOrFile"), () => { EditHere(false); AddFilesDialog(); }),
                Menus.Item(Loc.T("Menu.Divider"), InsertDivider)));
            m.Items.Add(new Separator());
            m.Items.Add(Menus.Item(Loc.T("Menu.NewNote"), () => mgr.NewNote()));
            var more = Sub(Loc.T("Menu.ThisNote"));
            AddNoteItems(more);
            m.Items.Add(more);
            return m;
        }

        /// <summary>Shortcuts for the menu's commands. Returns false for a key that isn't one.</summary>
        bool FormatKey(Key key, ModifierKeys mods)
        {
            if (mods == (ModifierKeys.Control | ModifierKeys.Shift))
                switch (key)
                {
                    case Key.C: FormatList(ListKind.Task); return true;
                    case Key.L: FormatList(ListKind.Bullet); return true;
                    case Key.N: FormatList(ListKind.Number); return true;
                    case Key.X: FormatInline("~~"); return true;
                    case Key.H: FormatInline("=="); return true;
                }
            else if (mods == ModifierKeys.Control)
                switch (key)
                {
                    case Key.B: FormatInline("**"); return true;
                    case Key.I: FormatInline("*"); return true;
                    case Key.K: InsertLink(); return true;
                    case Key.OemCloseBrackets: FormatLines(l => Formatting.Indent(l, false)); return true;
                    case Key.OemOpenBrackets: FormatLines(l => Formatting.Indent(l, true)); return true;
                    case Key.D0: case Key.D1: case Key.D2: case Key.D3: FormatLines(l => Formatting.SetHeading(l, key - Key.D0)); return true;
                }
            return false;
        }

        // ------------------------------------------------------------------ commands

        /// <summary>Starts editing (if not already) with the caret at the end of the line that was right-clicked, or on a new line if it was empty space.</summary>
        void EditHere(bool newLine = true)
        {
            if (editing) return;
            BeginEdit(false);
            if (!editing || editor == null) return;
            if (clickedLine < 0)
            {
                var doc = editor.Document;
                var end = doc.GetLineByNumber(doc.LineCount);
                if (newLine && doc.GetText(end).Trim().Length > 0) doc.Insert(doc.TextLength, TextUtilities.GetNewLineFromDocument(doc, doc.LineCount));
                editor.CaretOffset = doc.TextLength;
                return;
            }
            // The editor holds the body only; the file's front matter comes before it.
            int front = NoteDocument.WithBody(note.Text, "").Count(c => c == '\n');
            int line = clickedLine - front + 1;
            if (line >= 1 && line <= editor.Document.LineCount) editor.CaretOffset = editor.Document.GetLineByNumber(line).EndOffset;
            editor.ScrollToLine(Math.Clamp(line, 1, editor.Document.LineCount));
        }

        string LineText(int n) => editor!.Document.GetText(editor.Document.GetLineByNumber(n));

        /// <summary>After a new item goes into a numbered list, the items under it count on from it.</summary>
        void RenumberBelow(int line)
        {
            int last = line;
            while (last < editor!.Document.LineCount && Formatting.IsItem(LineText(last + 1))) last++;
            if (last == line) return;
            int caret = editor.CaretOffset;
            Rewrite(line, last, Formatting.Renumber);
            editor.Select(caret, 0);
        }

        void CopyText() { try { Clipboard.SetText(note.Doc.Body); } catch (System.Runtime.InteropServices.COMException) { } }

        void Paste() { if (ClipboardHasAttachment()) PasteAttachment(); else editor?.Paste(); }

        (int First, int Last) SelectedLines()
        {
            var doc = editor!.Document;
            int start = editor.SelectionStart, end = start + editor.SelectionLength;
            var a = doc.GetLineByOffset(start);
            var b = doc.GetLineByOffset(end);
            if (b.LineNumber > a.LineNumber && end == b.Offset) b = b.PreviousLine; // nothing of the last line is selected
            return (a.LineNumber, b.LineNumber);
        }

        /// <summary>Rewrites whole lines as one undo step. Several lines stay selected; after one line the caret goes to its end.</summary>
        void Rewrite(int first, int last, Func<string[], string[]> change)
        {
            var doc = editor!.Document;
            var a = doc.GetLineByNumber(first);
            var b = doc.GetLineByNumber(last);
            var old = Enumerable.Range(first, last - first + 1).Select(LineText).ToArray();
            var now = change(old);
            if (now.SequenceEqual(old)) return;
            int start = a.Offset;
            var text = string.Join(TextUtilities.GetNewLineFromDocument(doc, first), now);
            doc.Replace(start, b.EndOffset - start, text);
            if (last > first) editor.Select(start, text.Length); else editor.CaretOffset = start + text.Length;
        }

        void FormatLines(Func<string[], string[]> change)
        {
            EditHere();
            if (!editing) return;
            var (first, last) = SelectedLines();
            Rewrite(first, last, change);
        }

        void WholeNote(Func<string[], string[]> change)
        {
            EditHere(false);
            if (!editing) return;
            Rewrite(1, editor!.Document.LineCount, change);
            editor.Select(editor.Document.TextLength, 0);
        }

        void FormatList(ListKind kind)
        {
            EditHere();
            if (!editing) return;
            var doc = editor!.Document;
            var (first, last) = SelectedLines();
            var line = doc.GetLineByNumber(last);
            if (Enumerable.Range(first, last - first + 1).Select(LineText).All(l => l.Trim().Length == 0 || Formatting.IsHeading(l)))
            {
                // Only headings and blank lines, such as a new note with its title selected: use the last line.
                first = last;
                editor.Select(line.EndOffset, 0);
            }
            if (first == last && Formatting.IsHeading(LineText(last)))
            {
                // The list starts under a heading.
                var nl = TextUtilities.GetNewLineFromDocument(doc, last);
                doc.Insert(line.EndOffset, nl);
                first = last = last + 1;
            }
            var above = first > 1 ? LineText(first - 1) : "";
            Rewrite(first, last, l =>
            {
                var list = Formatting.ToggleList(l, kind);
                // A numbered list right above carries on.
                return kind == ListKind.Number && list[0] != l[0] && Formatting.IsItem(list[0]) ? Formatting.Renumber(list.Prepend(above).ToArray()).Skip(1).ToArray() : list;
            });
            editor.ScrollToLine(last);
        }

        void SortList()
        {
            EditHere();
            if (!editing) return;
            var doc = editor!.Document;
            var (first, last) = SelectedLines();
            if (first == last)
            {
                // Nothing selected: the list around the caret.
                bool Item(int n) => Formatting.IsItem(LineText(n));
                if (!Item(first)) return;
                while (first > 1 && Item(first - 1)) first--;
                while (last < doc.LineCount && Item(last + 1)) last++;
            }
            Rewrite(first, last, Formatting.Sort);
        }

        void FormatInline(string mark)
        {
            bool reading = !editing;
            EditHere();
            if (!editing) return;
            var doc = editor!.Document;
            int start = editor.SelectionStart, length = editor.SelectionLength;
            if (length == 0 && reading && clickedLine >= 0)
            {
                // Picked while reading: style the line that was clicked.
                var line = doc.GetLineByOffset(editor.CaretOffset);
                start = line.Offset + Formatting.PrefixLength(doc.GetText(line));
                length = line.EndOffset - start;
            }
            if (length == 0)
            {
                doc.Insert(start, mark + mark);
                editor.CaretOffset = start + mark.Length;
                return;
            }
            var l1 = doc.GetLineByOffset(start);
            var l2 = doc.GetLineByOffset(start + length);
            if (Formatting.IsWrapped(doc.GetText(l1.Offset, start - l1.Offset), doc.GetText(start + length, l2.EndOffset - start - length), mark)
                && l1 == l2) { start -= mark.Length; length += 2 * mark.Length; }
            var text = Formatting.ToggleInline(doc.GetText(start, length), mark);
            doc.Replace(start, length, text);
            editor.Select(start, text.Length);
        }

        void InsertText(string text)
        {
            EditHere();
            if (!editing) return;
            if (!editor!.TextArea.Selection.IsEmpty) editor.SelectedText = "";
            int at = editor.CaretOffset;
            // Picked while reading, the caret is at a line's end: keep a space before it.
            if (at > 0 && !char.IsWhiteSpace(editor.Document.GetCharAt(at - 1)) && at == editor.Document.GetLineByOffset(at).EndOffset) text = " " + text;
            editor.Document.Insert(at, text);
            editor.CaretOffset = at + text.Length;
        }

        void InsertLink()
        {
            EditHere();
            if (!editing) return;
            string url = "https://";
            try
            {
                var clip = Clipboard.ContainsText() ? Clipboard.GetText().Trim() : "";
                if (Uri.TryCreate(clip, UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https") && !clip.Any(char.IsWhiteSpace)) url = clip.Replace(")", "%29");
            }
            catch (System.Runtime.InteropServices.COMException) { }
            bool named = editor!.SelectionLength > 0 && !editor.SelectedText.Contains('\n');
            var label = named ? editor.SelectedText : Loc.T("Menu.LinkDefaultLabel");
            int at = editor.SelectionStart;
            editor.Document.Replace(at, named ? editor.SelectionLength : 0, "[" + label + "](" + url + ")");
            // Select what is left to type: the name if there was none, else the address.
            if (named) editor.Select(at + label.Length + 3, url.Length); else editor.Select(at + 1, label.Length);
        }

        void InsertDivider()
        {
            EditHere();
            if (!editing) return;
            var doc = editor!.Document;
            var line = doc.GetLineByOffset(editor.CaretOffset);
            var nl = TextUtilities.GetNewLineFromDocument(doc, line.LineNumber);
            // The blank line matters: "---" right under text makes that text a heading.
            var text = nl + nl + "---" + nl;
            int at = line.EndOffset;
            doc.Insert(at, text);
            editor.CaretOffset = at + text.Length;
        }
    }
}
