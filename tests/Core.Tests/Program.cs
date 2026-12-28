using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using KinetikNotes.Core;

static class Program
{
    static int failed, passed;

    static void Check(bool ok, string name)
    {
        if (ok) passed++; else { failed++; Console.WriteLine("FAIL  " + name); }
    }

    static void Throws<T>(Action a, string name) where T : Exception
    {
        try { a(); Check(false, name); } catch (T) { Check(true, name); }
    }

    static int Main()
    {
        var root = Path.Combine(Path.GetTempPath(), "kinetik-notes-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Parsing();
            Edits();
            Format();
            Files(root);
            Store(root);
            ReminderMaths();
            Attaching();
            SnapMaths();
            Settings(root);
            Localization(root);
        }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } }
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    static void Parsing()
    {
        var text = "---\ntitle: Week 50\ncolor: Orange\npinned: true\ndue: 2026-12-11\nremind: 2026-12-11T14:30\nrepeat: weekly\nattach: title:*DVC262*|figma.exe\ntags:\n  - jmc\n  - marking\n---\n# Heading here\n\n- [x] Done task #done\n  - [ ] Nested task\n* bullet\n> quote\n![shot](assets/a.png)\n```\n- [ ] not a task #nottag\n```\nPlain **bold** [link](http://x) [[Wiki|Alias]]\n\n";
        var d = NoteDocument.Parse(text, "file");
        Check(d.Title == "Week 50", "front matter title wins");
        Check(d.Color == "orange", "colour is lower-cased");
        Check(d.Pinned, "pinned flag");
        Check(d.Due == new DateTime(2026, 12, 11), "due date");
        Check(d.Remind == new DateTime(2026, 12, 11, 14, 30, 0), "remind date and time");
        Check(d.Repeat == "weekly", "repeat");
        Check(d.Attach == "title:*DVC262*|figma.exe", "attach");
        Check(d.Tags.SetEquals(new[] { "jmc", "marking", "done" }), "YAML list tags plus inline tags, not tags in code");
        Check(d.Tasks == 2 && d.DoneTasks == 1, "tasks counted outside code fences");
        var nested = d.Lines.First(l => l.Kind == LineKind.Task && !l.Done);
        Check(nested.Indent == 1 && nested.Source == 15, "nested task indent and source line");
        Check(d.Lines.Any(l => l.Kind == LineKind.Image && l.Target == "assets/a.png"), "image line");
        Check(d.Lines.Any(l => l.Kind == LineKind.Code && l.Text.Contains("not a task")), "code line kept");
        Check(d.Plain.Contains("Plain bold link Alias"), "markdown stripped for search");
        Check(d.Lines.Last().Kind != LineKind.Blank, "trailing blanks trimmed");

        var bare = NoteDocument.Parse("Just text\n# Later heading", "my-file");
        Check(bare.Title == "Later heading", "first heading is the title");
        Check(NoteDocument.Parse("text only", "my-file").Title == "my-file", "file name is the fallback title");
        Check(NoteDocument.Parse("---\ntags: [a, \"b\", #c]\n---\nx", "f").Tags.SetEquals(new[] { "a", "b", "c" }), "inline tag list");
        Check(NoteDocument.Parse("---\ncolor: chartreuse\n---\n", "f").Color == null, "unknown colour ignored");
        Check(NoteDocument.Parse("a\r\n- [ ] b\r\n", "f").Lines[1].Text == "b", "CRLF handled");
    }

    static void Edits()
    {
        var t = "# A\n- [ ] one\n  - [x] two\n";
        var t2 = NoteDocument.ToggleTask(t, 1);
        Check(t2 == "# A\n- [x] one\n  - [x] two\n", "tick task");
        Check(NoteDocument.ToggleTask(t2, 2) == "# A\n- [x] one\n  - [ ] two\n", "untick nested task");
        Throws<NoteConflictException>(() => NoteDocument.ToggleTask(t, 0), "refuses to tick a non-task line");
        Check(NoteDocument.ToggleTask("- [ ] a\r\n", 0) == "- [x] a\r\n", "keeps CRLF");

        Check(NoteDocument.SetMeta("body", "color", "blue") == "---\ncolor: blue\n---\nbody", "adds front matter");
        var fm = "---\ncolor: blue\ntags:\n  - a\n---\nbody";
        Check(NoteDocument.SetMeta(fm, "color", "green") == "---\ncolor: green\ntags:\n  - a\n---\nbody", "replaces a key");
        Check(NoteDocument.SetMeta(fm, "tags", "[x]") == "---\ncolor: blue\ntags: [x]\n---\nbody", "replaces a YAML list key");
        Check(NoteDocument.SetMeta(fm, "ontop", "true") == "---\ncolor: blue\ntags:\n  - a\nontop: true\n---\nbody", "adds a key");
        Check(NoteDocument.SetMeta("---\ncolor: blue\n---\nbody", "color", null) == "body", "removing the last key removes the front matter");
        Check(NoteDocument.SetMeta("body", "color", null) == "body", "removing a missing key is a no-op");

        Check(NoteDocument.WithBody("---\na: 1\n---\nold", "new") == "---\na: 1\n---\nnew", "body replaced, front matter kept");
        Check(NoteDocument.WithBody("old", "new") == "new", "body replaced without front matter");

        var c = NoteDocument.FromCapture("Ask IT about room\n- [ ] email", "orange", new[] { "jmc" }, out var title);
        Check(title == "Ask IT about room", "capture title from first line");
        Check(c == "---\ncolor: orange\ntags: [jmc]\n---\n# Ask IT about room\n- [ ] email\n", "capture text");
        NoteDocument.FromCapture("# Already a heading", null, null, out var t3);
        Check(t3 == "Already a heading", "capture keeps an existing heading");
        Check(FileNames.Clean("a/b:c?*") == "abc" && FileNames.Clean("  ") == "Note", "file names cleaned");
    }

    static void Format()
    {
        static void Same(string[] got, string want, string name) => Check(string.Join("\n", got) == want, name + ": " + string.Join("|", got));
        static string[] L(string s) => s.Split('\n');
        Same(Formatting.ToggleList(L(""), ListKind.Task), "- [ ] ", "empty line becomes a task");
        Same(Formatting.ToggleList(L("# T\na\n\n  b"), ListKind.Task), "# T\n- [ ] a\n\n  - [ ] b", "lines become tasks, heading and blank stay");
        Same(Formatting.ToggleList(L("- [x] a\n- b"), ListKind.Task), "- [x] a\n- [ ] b", "a ticked task keeps its tick");
        Same(Formatting.ToggleList(L("- [x] a\n- [ ] b"), ListKind.Task), "a\nb", "tasks toggle off");
        Same(Formatting.ToggleList(L("- [ ] a\n1. b"), ListKind.Bullet), "- a\n- b", "other lists become bullets");
        Same(Formatting.ToggleList(L("a\n  x\n  y\n\nb"), ListKind.Number), "1. a\n  1. x\n  2. y\n\n2. b", "numbers count per level");
        Same(Formatting.Renumber(L("3. a\n3. b\n9) c")), "3. a\n4. b\n5) c", "renumber from the first number");
        Same(Formatting.SetHeading(L("- [ ] a"), 2), "## a", "heading replaces a list marker");
        Same(Formatting.SetHeading(L("> a\n# b"), 0), "a\nb", "plain text");
        Same(Formatting.ToggleQuote(Formatting.ToggleQuote(L("a\nb"))), "a\nb", "quote toggles");
        Same(Formatting.Indent(L("  - a\n- b"), true), "- a\n- b", "outdent");
        Same(Formatting.TickAll(L("- [ ] a\n```\n- [ ] code\n```"), true), "- [x] a\n```\n- [ ] code\n```", "tick all skips code");
        Same(Formatting.RemoveDone(L("# T\n- [x] a\n- [ ] b")), "# T\n- [ ] b", "remove ticked");
        Same(Formatting.Sort(L("1. pear\n   - x\n2. Apple\n3. fig")), "1. Apple\n2. fig\n3. pear\n   - x", "sort moves sub-items and renumbers");
        Check(Formatting.Continue("  - [x] a") == "  - [ ] " && Formatting.Continue("9. a") == "10. " && Formatting.Continue("- ") == "" && Formatting.Continue("- [ ] ") == "" && Formatting.Continue("a") == null, "Enter continues lists");
        foreach (var mark in new[] { "**", "*", "~~", "==", "`" })
            Check(Formatting.ToggleInline(Formatting.ToggleInline("- a b", mark), mark) == "- a b" && Formatting.ToggleInline("- a b ", mark) == "- " + mark + "a b" + mark + " ", "toggle " + mark);
        Check(Formatting.ToggleInline("**a**", "*") == "***a***" && Formatting.ToggleInline("***a***", "*") == "**a**" && Formatting.ToggleInline("***a***", "**") == "*a*", "bold and italic together");
        Check(Formatting.ToggleInline("**a** and **b**", "**") == "**a and b**", "bold over bold pieces");
        Check(Formatting.IsWrapped("x **", "** y", "**") && !Formatting.IsWrapped("x **", "** y", "*"), "marks around a selection");
        var numbered = NoteDocument.Parse("1. a ==b==\n- c", "f");
        Check(numbered.Lines[0].Marker == "1." && numbered.Lines[0].Text == "a ==b==" && numbered.Lines[1].Text == "c" && numbered.Plain == "a b\nc", "number kept, highlight stripped for search");
    }

    static void Files(string root)
    {
        var path = SafeFile.CreateNew(root, "Task note", "- [ ] A\n- [ ] B\n");
        var second = SafeFile.CreateNew(root, "Task note", "x");
        Check(Path.GetFileName(second) == "Task note 2.md", "CreateNew never overwrites");
        var rev = TextFile.Read(path).Revision;
        File.WriteAllText(path, "- [ ] inserted\n- [ ] A\n- [ ] B\n");
        Throws<NoteConflictException>(() => SafeFile.Update(path, rev, s => NoteDocument.ToggleTask(s, 1)), "stale revision is refused");
        Check(!File.ReadAllText(path).Contains("[x]"), "nothing ticked after a refused edit");
        rev = TextFile.Read(path).Revision;
        var newRev = SafeFile.Update(path, rev, s => NoteDocument.ToggleTask(s, 2));
        Check(File.ReadAllText(path).EndsWith("- [x] B\n"), "current revision ticks the right task");
        Check(newRev == TextFile.Read(path).Revision, "Update returns the new revision");
        Check(Directory.GetFiles(Path.Combine(root, SafeFile.RecoveryFolder), "*.bak").Length == 1, "previous version kept for recovery");

        var bom = Path.Combine(root, "bom.md");
        File.WriteAllBytes(bom, new byte[] { 0xEF, 0xBB, 0xBF }.Concat(System.Text.Encoding.UTF8.GetBytes("- [ ] é")).ToArray());
        SafeFile.Update(bom, null!, s => NoteDocument.ToggleTask(s, 0));
        var bytes = File.ReadAllBytes(bom);
        Check(bytes[0] == 0xEF && System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3) == "- [x] é", "keeps the UTF-8 BOM and text");

        var moved = SafeFile.MoveToRecovery(second);
        Check(!File.Exists(second) && File.Exists(moved), "delete moves to recovery");
    }

    static void Store(string root)
    {
        var dir = Path.Combine(root, "store");
        Directory.CreateDirectory(Path.Combine(dir, "Teaching"));
        Directory.CreateDirectory(Path.Combine(dir, "Templates"));
        Directory.CreateDirectory(Path.Combine(dir, ".obsidian"));
        File.WriteAllText(Path.Combine(dir, "a.md"), "# A");
        File.WriteAllText(Path.Combine(dir, "Teaching", "b.md"), "# B");
        File.WriteAllText(Path.Combine(dir, "Templates", "t.md"), "# T");
        File.WriteAllText(Path.Combine(dir, ".obsidian", "x.md"), "# X");
        File.WriteAllText(Path.Combine(dir, "readme.txt"), "no");
        using (var s = new NoteStore(dir, true))
        {
            var keys = s.LoadAll().Select(n => n.Key).OrderBy(k => k).ToArray();
            Check(keys.SequenceEqual(new[] { "a.md", "Teaching/b.md" }), "scans notes, skips templates and dot folders");
            Check(s.LoadAll().First(n => n.Key == "Teaching/b.md").Folder == "Teaching", "folder of a note");
            Check(s.IsNotePath(Path.Combine(dir, "Teaching", "c.md")) && !s.IsNotePath(Path.Combine(dir, "Templates", "c.md")), "watcher filter");
            Check(s.PathOf("Teaching/b.md") == Path.GetFullPath(Path.Combine(dir, "Teaching", "b.md")), "key round trip");
            Check(s.FolderNames().SequenceEqual(new[] { "Teaching" }), "folder list");
        }
        using (var s = new NoteStore(dir, false))
            Check(s.LoadAll().Select(n => n.Key).SequenceEqual(new[] { "a.md" }), "top folder only when subfolders are off");
    }

    static void ReminderMaths()
    {
        var now = new DateTime(2026, 12, 5, 10, 0, 0);
        Check(Reminders.Next(new DateTime(2026, 12, 4, 9, 0, 0), "daily", now) == new DateTime(2026, 12, 6, 9, 0, 0), "daily skips past now");
        Check(Reminders.Next(new DateTime(2026, 12, 5, 9, 0, 0), "weekly", now) == new DateTime(2026, 12, 12, 9, 0, 0), "weekly");
        Check(Reminders.Next(new DateTime(2026, 12, 4, 9, 0, 0), "weekdays", now) == new DateTime(2026, 12, 7, 9, 0, 0), "weekdays skip the weekend");
        Check(Reminders.Next(new DateTime(2026, 1, 31, 9, 0, 0), "monthly", new DateTime(2026, 2, 1)) == new DateTime(2026, 2, 28, 9, 0, 0), "monthly clamps to February");
        Check(Reminders.Next(new DateTime(2026, 1, 31, 9, 0, 0), "monthly", new DateTime(2026, 3, 1)) == new DateTime(2026, 3, 31, 9, 0, 0), "monthly returns to the 31st");
        Check(Reminders.Next(now, "", now) == null, "one-off has no next");
        Check(Reminders.NormaliseRepeat("Weekday") == "weekdays" && Reminders.NormaliseRepeat("fortnightly") == "", "repeat names");
        Check(Reminders.IsDue(now.AddMinutes(-1), now) && !Reminders.IsDue(now.AddMinutes(1), now), "due check");
        Check(Reminders.ParseQuick("Send invoice @14:30 please", now, out var c1) == now.Date.AddHours(14.5) && c1 == "Send invoice please", "quick @time today");
        Check(Reminders.ParseQuick("Call @9:00", now, out _) == now.Date.AddDays(1).AddHours(9), "quick @time already passed means tomorrow");
        Check(Reminders.ParseQuick("Call @tomorrow 9:15", now, out var c2) == now.Date.AddDays(1).AddHours(9.25) && c2 == "Call", "quick @tomorrow time");
        Check(Reminders.ParseQuick("@2026-12-11 x", now, out var c3) == new DateTime(2026, 12, 11, 9, 0, 0) && c3 == "x", "quick date defaults to 9:00");
        Check(Reminders.ParseQuick("email me@host.com", now, out var c4) == null && c4 == "email me@host.com", "email addresses ignored");
        Check(Reminders.ParseQuick("at @25:00", now, out _) == null, "bad time ignored");
    }

    static void Attaching()
    {
        Check(AttachRule.Matches("figma", "Figma", "anything"), "app name, any case");
        Check(AttachRule.Matches("app:Figma.exe", "figma", ""), "app: prefix and .exe");
        Check(AttachRule.Matches("title:*DVC262*", "chrome", "DVC262 wireframes - Google Chrome"), "title wildcard");
        Check(!AttachRule.Matches("title:*DVC262*", "chrome", "Inbox"), "title mismatch");
        Check(AttachRule.Matches("notepad|title:*Kinetik*", "code", "Kinetik — Visual Studio Code"), "several rules");
        Check(!AttachRule.Matches("", "x", "y"), "empty rule matches nothing");
        Check(AttachRule.Wildcard("abc", "a?c") && !AttachRule.Wildcard("a.c", "a\\c"), "wildcards escape regex characters");
    }

    static void SnapMaths()
    {
        var work = new Box(0, 0, 1920, 1040);
        var other = new Box(100, 100, 300, 200);
        var s = Snapping.Snap(new Box(408, 110, 300, 200), new[] { other }, work, 12, 0);
        Check(s.X == 400 && s.Y == 100, "snaps beside a note and lines up tops");
        var g = Snapping.Snap(new Box(412, 300, 300, 200), new[] { other }, work, 12, 8);
        Check(g.X == 408, "snap keeps the gap");
        var e = Snapping.Snap(new Box(6, 1035 - 200, 300, 200), new Box[0], work, 12);
        Check(e.X == 0 && e.Bottom == 1040, "snaps to screen edges");
        var far = Snapping.Snap(new Box(700, 700, 300, 200), new[] { other }, work, 12);
        Check(far.X == 700 && far.Y == 700, "no snap when far away");
        Check(Snapping.Touching(other, new Box(400, 150, 300, 200)) && !Snapping.Touching(other, new Box(420, 150, 300, 200)), "touching");
        var spot = Snapping.FreeSpot(new[] { new Box(24, 24, 300, 200) }, work, 300, 200);
        Check(!spot.Overlaps(new Box(24, 24, 300, 200), 8), "free spot avoids existing notes");
    }

    static void Settings(string root)
    {
        var path = Path.Combine(root, "cfg", "layout.json");
        var layout = new Layout();
        var p = layout.For("a.md", true);
        p.X = 10;
        p.Edge = "left";
        var q = layout.For("b.md", false);
        Json.Save(path, layout);
        var back = Json.LoadOrNew<Layout>(path);
        Check(back.Notes["a.md"].X == 10 && back.Notes["a.md"].Edge == "left" && back.Notes["b.md"].Edge == "" && double.IsNaN(back.Notes["b.md"].X) && back.Notes["b.md"].Number == 2 && back.NextNumber == 3, "layout round trip with NaN");
        Check(back.Notes.ContainsKey("A.MD"), "layout keys ignore case");
        back.Rename("a.md", "c.md");
        Check(back.Notes.ContainsKey("c.md") && !back.Notes.ContainsKey("a.md"), "rename keeps the place");
        File.WriteAllText(path, "{ broken");
        Check(Json.LoadOrNew<Layout>(path).Notes.Count == 0 && Directory.GetFiles(Path.GetDirectoryName(path)!, "*.unreadable-*").Length == 1, "unreadable file is kept aside");
        var sd = NoteDocument.Parse("---\ncolor: \"#12AB34\"\nbg: teal\nfont: Georgia\n---\n# T\n", "T");
        Check(sd.Color == "#12ab34" && sd.Bg == "teal" && sd.Font == "Georgia", "colour, background and font parse");
        Check(NoteDocument.Parse("---\ncolor: nope\nbg: nope\n---\nx", "T").Color == null, "bad colours ignored");
        var rc = NoteDocument.Parse(NoteDocument.SetColour("---\ncolor: green\nbg: lime\n---\nx", "red"), "T");
        Check(rc.Color == "red" && rc.Bg == "red", "a new colour replaces the background colour");
        Check(NoteDocument.SetColour("---\ncolor: green\nbg: lime\n---\nx", null) == "x", "plain clears colour and background");
        Check(NoteDocument.Parse(NoteDocument.SetColour("---\nbg: none\n---\nx", "red"), "T").Bg == "none", "no tint stays");
        Check(NoteDocument.SetColour("x", "red") == "---\ncolor: red\n---\nx", "a new colour alone adds no background");
        var st = new AppSettings { Theme = "Neon", SnapDistance = 500, DefaultColour = "nope" };
        st.Sanitize();
        Check(st.Theme == "Runner dark" && st.SnapDistance == 60 && st.DefaultColour == "white", "settings sanitised");
    }

    static string FindRepoRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "src", "Core", "Locales", "en-US.json"))) return dir.FullName;
                dir = dir.Parent;
            }
        }
        throw new DirectoryNotFoundException("Repository root with src/Core/Locales not found");
    }

    /// <summary>Reads a locale JSON file by hand so duplicate keys are caught (a dictionary would silently keep the last one).</summary>
    static Dictionary<string, string> ReadCatalog(string path, out List<string> duplicates)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        duplicates = new List<string>();
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (result.ContainsKey(prop.Name)) duplicates.Add(prop.Name);
            if (prop.Value.ValueKind != JsonValueKind.String) { duplicates.Add(prop.Name + " (not a string)"); continue; }
            result[prop.Name] = prop.Value.GetString() ?? "";
        }
        return result;
    }

    static void Localization(string root)
    {
        var repo = FindRepoRoot();
        var enFile = ReadCatalog(Path.Combine(repo, "src", "Core", "Locales", "en-US.json"), out var dupEn);
        var zhFile = ReadCatalog(Path.Combine(repo, "src", "Core", "Locales", "zh-CN.json"), out var dupZh);
        Check(dupEn.Count == 0 && dupZh.Count == 0, "locale files have no duplicate or non-string keys" + (dupEn.Count + dupZh.Count > 0 ? ": " + string.Join(", ", dupEn.Concat(dupZh)) : ""));
        Check(enFile.Count > 200, "English catalog has all UI strings (" + enFile.Count + ")");
        Check(enFile.Keys.ToHashSet().SetEquals(zhFile.Keys), "en-US and zh-CN have identical key sets");
        Check(enFile.Values.All(v => v.Length > 0) && zhFile.Values.All(v => v.Length > 0), "no empty translations");

        var placeholder = new Regex(@"\{(\d+)(?:[^}]*)\}");
        var placeholderMismatch = enFile.Keys.Where(k => zhFile.ContainsKey(k) &&
            !placeholder.Matches(enFile[k]).Select(m => m.Groups[1].Value).OrderBy(x => x).SequenceEqual(placeholder.Matches(zhFile[k]).Select(m => m.Groups[1].Value).OrderBy(x => x))).ToList();
        Check(placeholderMismatch.Count == 0, "placeholders match in every translation" + (placeholderMismatch.Count > 0 ? ": " + string.Join(", ", placeholderMismatch) : ""));

        // Values that are intentionally identical in both languages: symbols, format patterns, native language names and the copyright line.
        var sameAllowed = new HashSet<string> { "Unit.Percent", "Format.weekday", "Format.dayTime", "Settings.Language.Chinese", "Settings.Language.English", "Settings.About.Line", "Tray.Version" };
        var cjk = new Regex(@"[\u4e00-\u9fff]");
        var untranslated = enFile.Keys.Where(k => zhFile.ContainsKey(k) && (enFile[k] == zhFile[k] ? !sameAllowed.Contains(k) : !cjk.IsMatch(zhFile[k]))).ToList();
        Check(untranslated.Count == 0, "every translated zh-CN entry contains Chinese text" + (untranslated.Count > 0 ? ": " + string.Join(", ", untranslated) : ""));

        var dynamicKeys = new List<string>();
        dynamicKeys.AddRange(NoteDocument.Colours.Select(c => "Colour." + c));
        dynamicKeys.AddRange(new[] { "left", "right", "top", "bottom" }.Select(e => "Edge." + e));
        dynamicKeys.AddRange(new[] { "all", "desktop", "hidden", "ontop", "reminders", "attached", "pinned" }.Select(f => "Library.Filter." + f));
        dynamicKeys.AddRange(new[] { "once", "daily", "weekdays", "weekly", "monthly" }.Select(r => "Repeat." + r));
        dynamicKeys.AddRange(new[] { "Theme.RunnerDark", "Theme.RunnerLight", "Theme.RunnerCyan", "Theme.SignalDark", "Theme.SignalLight" });
        dynamicKeys.AddRange(new[] { "weekday", "shortDate", "weekdayDate", "fullDate", "dayTime", "shortDateTime" }.Select(f => "Format." + f));
        Check(dynamicKeys.All(k => enFile.ContainsKey(k) && zhFile.ContainsKey(k)), "dynamically built keys exist in both catalogs" + (dynamicKeys.Where(k => !enFile.ContainsKey(k) || !zhFile.ContainsKey(k)).Any() ? ": " + string.Join(", ", dynamicKeys.Where(k => !enFile.ContainsKey(k) || !zhFile.ContainsKey(k))) : ""));

        // Every literal key used in the source must exist; every catalog key must be used (directly, conditionally, or through a known dynamic family).
        var refs = new HashSet<string>(StringComparer.Ordinal);
        var rxLiteral = new Regex(@"Loc\.(?:T|TOr)\(\s*""([^""]+)""");
        var rxConditional = new Regex(@"Loc\.T\([^()]*?\?\s*""([^""]+)""\s*:\s*""([^""]+)""");
        var rxFormat = new Regex(@"Loc\.FormatDate\(\s*""([^""]+)""");
        foreach (var file in Directory.GetFiles(Path.Combine(repo, "src"), "*.cs", SearchOption.AllDirectories))
        {
            var code = File.ReadAllText(file);
            foreach (Match m in rxLiteral.Matches(code)) if (!m.Groups[1].Value.EndsWith(".", StringComparison.Ordinal)) refs.Add(m.Groups[1].Value);
            foreach (Match m in rxConditional.Matches(code)) { refs.Add(m.Groups[1].Value); refs.Add(m.Groups[2].Value); }
            foreach (Match m in rxFormat.Matches(code)) refs.Add("Format." + m.Groups[1].Value);
        }
        var missingRefs = refs.Where(k => !enFile.ContainsKey(k) || !zhFile.ContainsKey(k)).OrderBy(k => k).ToList();
        Check(missingRefs.Count == 0, "all source localization references exist" + (missingRefs.Count > 0 ? ": " + string.Join(", ", missingRefs) : ""));
        var dynamicSet = new HashSet<string>(dynamicKeys, StringComparer.Ordinal);
        var unusedKeys = enFile.Keys.Where(k => !refs.Contains(k) && !dynamicSet.Contains(k)).OrderBy(k => k).ToList();
        Check(unusedKeys.Count == 0, "no unused catalog keys" + (unusedKeys.Count > 0 ? ": " + string.Join(", ", unusedKeys) : ""));

        // The embedded catalogs (what the app actually uses) must match the JSON files.
        Loc.ResetForTests();
        Loc.Apply("en-US", CultureInfo.GetCultureInfo("en-US"));
        var enCat = Loc.Catalog("en-US");
        var zhCat = Loc.Catalog("zh-CN");
        Check(enCat != null && zhCat != null && enCat.Count == enFile.Count && zhCat.Count == zhFile.Count, "embedded catalogs loaded (" + (enCat?.Count ?? 0) + "/" + (zhCat?.Count ?? 0) + ")");
        Check(enCat != null && zhCat != null && enFile.All(kv => enCat.TryGetValue(kv.Key, out var v) && v == kv.Value) && zhFile.All(kv => zhCat.TryGetValue(kv.Key, out var v) && v == kv.Value), "embedded catalogs match the JSON files");

        // Preference normalisation and system-language detection.
        Check(Loc.NormalizePreference(null) == "system" && Loc.NormalizePreference("SYSTEM") == "system" && Loc.NormalizePreference("fr-FR") == "system", "unknown or empty preference follows system");
        Check(Loc.NormalizePreference("zh-cn") == "zh-CN" && Loc.NormalizePreference("zh-Hans") == "zh-CN" && Loc.NormalizePreference("en-us") == "en-US", "preferences normalised");
        Check(Loc.ResolveLanguage("system", CultureInfo.GetCultureInfo("zh-CN")) == "zh-CN", "system zh-CN resolves to Simplified Chinese");
        Check(Loc.ResolveLanguage("system", CultureInfo.GetCultureInfo("zh-SG")) == "zh-CN", "system zh-SG resolves to Simplified Chinese");
        Check(Loc.ResolveLanguage("system", CultureInfo.GetCultureInfo("zh-Hans")) == "zh-CN", "system zh-Hans resolves to Simplified Chinese");
        Check(Loc.ResolveLanguage("system", CultureInfo.GetCultureInfo("en-US")) == "en-US", "system en-US resolves to English");
        Check(Loc.ResolveLanguage("system", CultureInfo.GetCultureInfo("en-GB")) == "en-US", "system en-GB resolves to English");
        Check(Loc.ResolveLanguage("system", CultureInfo.GetCultureInfo("ja-JP")) == "en-US", "unsupported system language falls back to English");
        Check(Loc.ResolveLanguage("system", CultureInfo.GetCultureInfo("zh-TW")) == "en-US", "Traditional Chinese is not Simplified Chinese");
        Check(Loc.ResolveLanguage("system", CultureInfo.GetCultureInfo("zh-Hant")) == "en-US", "zh-Hant is not Simplified Chinese");
        Check(Loc.ResolveLanguage("zh-CN", CultureInfo.GetCultureInfo("en-US")) == "zh-CN" && Loc.ResolveLanguage("en-US", CultureInfo.GetCultureInfo("zh-CN")) == "en-US", "explicit choice overrides Windows");

        // Missing-translation fallback chain: preferred → English → key.
        var partial = new Dictionary<string, string> { ["Both"] = "中文", ["Blank"] = "" };
        var english = new Dictionary<string, string> { ["Both"] = "English", ["Blank"] = "English fallback", ["Only.En"] = "English only" };
        Check(Loc.Fallback("Both", partial, english) == "中文", "preferred catalog wins");
        Check(Loc.Fallback("Blank", partial, english) == "English fallback", "empty translation falls back to English");
        Check(Loc.Fallback("Only.En", partial, english) == "English only", "missing translation falls back to English");
        Check(Loc.Fallback("Missing", partial, english) == "Missing", "missing everywhere returns the key");
        Check(Loc.T("Definitely.Missing.Key") == "Definitely.Missing.Key", "T returns key when both catalogs lack it");

        // Live language switching: same language is silent, real changes raise Changed and update both cultures.
        int changes = 0; Action onChange = () => changes++;
        Loc.Changed += onChange;
        Loc.Apply("en-US", CultureInfo.GetCultureInfo("zh-CN"));
        Check(changes == 0 && Loc.CurrentLanguage == "en-US" && CultureInfo.CurrentUICulture.Name == "en-US", "re-applying the same language is silent");
        Loc.Apply("zh-CN");
        Check(changes == 1 && Loc.CurrentLanguage == "zh-CN" && Loc.Preference == "zh-CN" && CultureInfo.CurrentUICulture.Name == "zh-CN" && CultureInfo.CurrentCulture.Name == "zh-CN", "switching language raises Changed and updates cultures");
        Loc.Apply("zh-CN");
        Check(changes == 1, "same language again does not raise Changed");
        Loc.Apply("system", CultureInfo.GetCultureInfo("fr-FR"));
        Check(changes == 2 && Loc.Preference == "system" && Loc.CurrentLanguage == "en-US", "unsupported system language falls back live");
        Loc.Apply("system", CultureInfo.GetCultureInfo("zh-CN"));
        Check(changes == 3 && Loc.CurrentLanguage == "zh-CN", "system preference follows Simplified Chinese live");
        Loc.Changed -= onChange;

        // Localized output in English.
        var now = new DateTime(2026, 12, 5, 10, 0, 0); // Saturday
        Loc.Apply("en-US");
        Check(Loc.T("Common.Cancel") == "Cancel" && Loc.T("Note.FooterTasks", 2, 5) == "2 / 5 done", "English strings and formatting");
        Check(Reminders.Describe(new DateTime(2026, 12, 5, 14, 30, 0), now) == "Today 14:30", "English reminder today");
        Check(Reminders.Describe(new DateTime(2026, 12, 6, 9, 15, 0), now) == "Tomorrow 09:15", "English reminder tomorrow");
        Check(Reminders.Describe(new DateTime(2026, 12, 9, 9, 0, 0), now) == "Wed 09:00", "English reminder weekday: " + Reminders.Describe(new DateTime(2026, 12, 9, 9, 0, 0), now));
        Check(Reminders.Describe(new DateTime(2026, 12, 20, 14, 30, 0), now) == "20 Dec 14:30", "English reminder later date: " + Reminders.Describe(new DateTime(2026, 12, 20, 14, 30, 0), now));
        Check(AttachRule.Describe("title:*DVC262*|figma") == "windows titled “*DVC262*” or figma", "English attach description: " + AttachRule.Describe("title:*DVC262*|figma"));
        Check(Loc.FormatDate("shortDate", new DateTime(2026, 12, 11)) == "11 Dec" && Loc.FormatDate("weekdayDate", new DateTime(2026, 12, 11)) == "Fri 11 Dec" && Loc.FormatDate("fullDate", new DateTime(2026, 12, 11)) == "Fri 11 Dec 2026", "English date formats");
        NoteDocument.FromCapture("", null, null, out var emptyEn);
        Check(emptyEn.StartsWith("Note "), "empty capture title in English: " + emptyEn);

        // Localized output in Simplified Chinese.
        Loc.Apply("zh-CN");
        Check(Loc.T("Common.Cancel") == "取消" && Loc.T("Note.FooterTasks", 2, 5) == "已完成 2/5" && Loc.T("Note.FooterTasks", 0, 1) == "已完成 0/1", "Chinese strings and formatting");
        Check(Reminders.Describe(new DateTime(2026, 12, 5, 14, 30, 0), now) == "今天 14:30", "Chinese reminder today");
        Check(Reminders.Describe(new DateTime(2026, 12, 6, 9, 15, 0), now) == "明天 09:15", "Chinese reminder tomorrow");
        Check(Reminders.Describe(new DateTime(2026, 12, 9, 9, 0, 0), now) == "周三 09:00", "Chinese reminder weekday: " + Reminders.Describe(new DateTime(2026, 12, 9, 9, 0, 0), now));
        Check(Reminders.Describe(new DateTime(2026, 12, 20, 14, 30, 0), now) == "12月20日 14:30", "Chinese reminder later date: " + Reminders.Describe(new DateTime(2026, 12, 20, 14, 30, 0), now));
        Check(AttachRule.Describe("title:*DVC262*|figma") == "标题匹配“*DVC262*”的窗口 或 figma", "Chinese attach description: " + AttachRule.Describe("title:*DVC262*|figma"));
        Check(Loc.FormatDate("shortDate", new DateTime(2026, 12, 11)) == "12月11日" && Loc.FormatDate("weekdayDate", new DateTime(2026, 12, 11)) == "12月11日 周五" && Loc.FormatDate("fullDate", new DateTime(2026, 12, 11)) == "2026年12月11日 周五", "Chinese date formats");

        var parsedZh = Reminders.ParseQuick("交材料 @明天 9:15，别忘记", now, out var cleanZh);
        Check(parsedZh == now.Date.AddDays(1).AddHours(9.25) && cleanZh == "交材料，别忘记", "Chinese quick reminder @明天: " + cleanZh);
        Check(Reminders.ParseQuick("交材料 @明天", now, out var cleanZh2) == now.Date.AddDays(1).AddHours(9) && cleanZh2 == "交材料", "Chinese @明天 defaults to 9:00");
        Check(Reminders.ParseQuick("Call @14:30, please", now, out var cleanEn) == now.Date.AddHours(14.5) && cleanEn == "Call, please", "quick reminder before punctuation: " + cleanEn);
        Check(Reminders.ParseQuick("Send invoice @14:30 please", now, out var cleanKeep) == now.Date.AddHours(14.5) && cleanKeep == "Send invoice please", "quick reminder keeps word spacing");

        NoteDocument.FromCapture("   ", null, null, out var emptyZh);
        Check(emptyZh.StartsWith("便签 "), "empty quick note title localized: " + emptyZh);
        Check(FileNames.Clean("  ") == "便签", "empty filename fallback localized");
        try { NoteDocument.ToggleTask("# not a task", 0); Check(false, "Chinese task-changed message"); }
        catch (NoteConflictException ex) { Check(ex.Message == "待办项内容已变化，便签已刷新。", "Chinese task-changed message: " + ex.Message); }
        try { NoteDocument.ToggleTask("- [ ] a", 9); Check(false, "Chinese task-moved message"); }
        catch (NoteConflictException ex) { Check(ex.Message == "待办项位置已变化，便签已刷新。", "Chinese task-moved message: " + ex.Message); }

        // Settings: legacy files without "language" follow Windows; the preference round-trips with existing data.
        var legacyPath = Path.Combine(root, "legacy-settings.json");
        File.WriteAllText(legacyPath, "{ \"Folder\": \"C:\\\\notes\", \"Theme\": \"Signal light\", \"Opacity\": 80 }");
        var legacy = Json.LoadOrNew<AppSettings>(legacyPath);
        Check(legacy.Folder == "C:\\notes" && legacy.Theme == "Signal light" && legacy.Opacity == 80 && legacy.Language == "system", "legacy settings load as system language");
        legacy.Language = "zh-cn"; legacy.Sanitize();
        Check(legacy.Language == "zh-CN", "language preference normalised when sanitised");
        legacy.Language = "fr-FR"; legacy.Sanitize();
        Check(legacy.Language == "system", "unsupported stored preference follows system");
        legacy.Language = "zh-CN";
        var saved = Path.Combine(root, "settings-i18n.json");
        Json.Save(saved, legacy);
        var round = Json.LoadOrNew<AppSettings>(saved);
        Check(round.Language == "zh-CN" && round.Folder == "C:\\notes" && round.Theme == "Signal light" && round.Opacity == 80, "language preference round-trips with existing settings");

        // Leave the process in the default test language.
        Loc.Apply("en-US", CultureInfo.GetCultureInfo("en-US"));
    }
}
