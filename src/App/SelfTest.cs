using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KinetikNotes.Core;

namespace KinetikNotes
{
    /// <summary>
    /// "KinetikNotes.exe --self-test &lt;scratch folder&gt;": a developer check. Makes sample notes in the scratch folder,
    /// opens every kind of window, saves screenshots to &lt;scratch&gt;\shots, exercises editing and ticking, then quits
    /// with exit code 0 (or 1 and selftest.log on failure). It never touches your real notes or settings.
    /// </summary>
    static class SelfTest
    {
        static string root = "";
        static string LogPath => Path.Combine(root, "selftest.log");
        static string Shots => Path.Combine(root, "shots");

        public static void Prepare(string dir, string language = Loc.SystemDefault, string mode = "")
        {
            root = Path.GetFullPath(dir);
            var notes = Path.Combine(root, "notes");
            Directory.CreateDirectory(notes);
            Directory.CreateDirectory(Path.Combine(notes, "Teaching"));
            Directory.CreateDirectory(Shots);
            if (mode == "--resume") return; // Reopen the scratch folder as it was left, to verify that saved preferences survive a restart.
            bool hotkeys = mode == "--hotkeys";
            File.WriteAllText(Path.Combine(notes, "Week 50.md"), "---\ncolor: white\n---\n# Week 50 · Teaching\n\n- [x] Mark ICTPRG302 module 3\n- [ ] Upload DVC262 week 9 slides\n- [ ] Validation notes for BSBXT301\n  - [ ] Attach mapping sheet\n- [ ] Book room for Thursday #chisholm\n");
            File.WriteAllText(Path.Combine(notes, "Send invoice.md"), "---\ncolor: yellow\nbg: yellow\nremind: " + NoteDocument.FormatDateTime(DateTime.Now.AddMinutes(-2)) + "\nrepeat: weekly\n---\n# Send JMC invoice\n\nExport this week's timesheet, then email it to accounts.\n");
            File.WriteAllText(Path.Combine(notes, "Must have.md"), "---\ncolor: orange\nbg: orange\nfont: Georgia\ntags: [kinetik, dev]\n---\n# Must have\n\n- [x] Snap to edges + notes\n- [ ] **Markdown** + checklists\n- Paste `screenshots`\n- Tray + hotkeys\n");
            File.WriteAllText(Path.Combine(notes, "Teaching", "DVC262 feedback.md"), "---\ncolor: teal\nfont: Cascadia Mono\nattach: \"title:*Kinetik Notes*\"\nremind: " + NoteDocument.FormatDateTime(DateTime.Now.AddDays(2)) + "\n---\n# DVC262 wireframe feedback\n\n> Group B, common issues\n\n1. Nav labels don't match page titles\n2. Touch targets under 44 px\n3. No empty state for search\n\nSee [the brief](https://example.com) #jmc #feedback\n");
            File.WriteAllText(Path.Combine(notes, "Ideas.md"), "---\ncolor: indigo\nfont: Segoe Print\nontop: true\n---\n# 📋 Assessment due dates this term\n\n- Git sync\n- Local MCP server\n- Browser clipper\n\n```\ncode block\n```\n\n---\n\nPlain paragraph with *italic* and ~~struck~~ text.\n");
            var settings = new AppSettings { Folder = notes, Migrated2x = true, Subfolders = true, ShowHideHotkey = hotkeys, QuickNoteHotkey = true, LibraryHotkey = hotkeys, Language = Loc.NormalizePreference(language) };
            Json.Save(Path.Combine(root, "data", "settings.json"), settings);
            File.WriteAllText(LogPath, "self-test " + App.Version + " " + DateTime.Now.ToString("s") + "\n");
        }

        static void Log(string line) { try { File.AppendAllText(LogPath, line + "\n"); } catch (IOException) { } }

        public static void Fail(Exception ex)
        {
            Log("FAIL " + ex);
            Application.Current.Shutdown(1);
        }

        static void Check(bool ok, string what)
        {
            Log((ok ? "ok   " : "FAIL ") + what);
            if (!ok) throw new Exception("Self-test check failed: " + what);
        }

        public static async void Run(NoteManager mgr)
        {
            try
            {
                await Task.Delay(2500);
                Log("language at startup: " + Loc.Preference + " -> " + Loc.CurrentLanguage);
                var windows = mgr.OpenWindows.Where(w => w.IsVisible).ToList();
                Check(mgr.Notes.Count == 5, "5 notes loaded (" + mgr.Notes.Count + ")");
                Check(windows.Count >= 3, "note windows shown (" + windows.Count + ")");
                Check(mgr.IsDue("Send invoice.md"), "due reminder fired");
                var weekWin = mgr.WindowFor("Week 50.md")!;
                mgr.SetMeta("Week 50.md", "ontop", "true");
                await Task.Delay(200);
                Check(weekWin.Topmost && mgr.Get("Week 50.md")!.Doc.OnTop, "always on top turns on");
                mgr.SetMeta("Week 50.md", "ontop", null);
                await Task.Delay(200);
                Check(!weekWin.Topmost && !mgr.Get("Week 50.md")!.Doc.OnTop, "always on top turns off");
                Desktop(mgr, "01-desktop.png");

                mgr.ShowLibrary();
                await Task.Delay(1200);
                Shot(Application.Current.Windows.OfType<LibraryWindow>().First(), "02-library.png", "Bg");
                mgr.ShowLibrary(settingsPage: true);
                await Task.Delay(800);
                Shot(Application.Current.Windows.OfType<LibraryWindow>().First(), "03-settings.png", "Bg");

                mgr.QuickNote();
                await Task.Delay(800);
                var cap = Application.Current.Windows.OfType<QuickCaptureWindow>().First();
                Shot(cap, "04-quick-note.png", "Desktop");
                cap.Close();

                var rd = new ReminderDialog(mgr, "Week 50.md");
                rd.Show(); await Task.Delay(600);
                Shot(rd, "05-reminder.png", "Desktop");
                rd.Close();
                var ad = new AttachDialog(mgr, "Week 50.md");
                ad.Show(); await Task.Delay(600);
                Shot(ad, "06-attach.png", "Desktop");
                ad.Close();
                var toast = Application.Current.Windows.OfType<ReminderToast>().FirstOrDefault();
                Check(toast != null, "reminder pop-up open");
                Shot(toast!, "07-toast.png", "Desktop");

                // Tick a task through the window path and check the file.
                var week = mgr.Get("Week 50.md")!;
                var line = week.Doc.Lines.First(l => l.Kind == LineKind.Task && !l.Done).Source;
                Check(mgr.ToggleTask("Week 50.md", line), "tick a task");
                Check(File.ReadAllText(week.Path).Contains("- [x] Upload DVC262"), "tick written to the file");

                // Edit in place.
                var w = mgr.WindowFor("Must have.md")!;
                w.BeginEdit(false);
                await Task.Delay(600);
                Shot(w, "08-editing.png", "Desktop");
                w.EndEdit();

                // The right-click menu: a picture of it, then its commands through the real items. Keys are resolved in the current language.
                static void Pick(NoteWindow win, params string[] keys)
                {
                    System.Windows.Controls.ItemsControl at = win.BuildTextMenu();
                    foreach (var key in keys) at = at.Items.OfType<System.Windows.Controls.MenuItem>().First(i => (i.Header as string) == Loc.T(key));
                    at.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                }
                var newKey = mgr.NewNote("# Format test\n")!;
                var fw = mgr.WindowFor(newKey)!;
                string Saved() { fw.FlushEdits(); return File.ReadAllText(mgr.Get(newKey)!.Path); }
                await Task.Delay(400);
                var menu = fw.BuildTextMenu();
                menu.IsOpen = true;
                await Task.Delay(500);
                Check(fw.IsEditing, "opening the menu keeps the edit going");
                menu.UpdateLayout();
                var menuPicture = new DrawingVisual();
                using (var dc = menuPicture.RenderOpen()) dc.DrawRectangle(new VisualBrush(menu), null, new Rect(0, 0, menu.ActualWidth, menu.ActualHeight));
                Save(menuPicture, (int)menu.ActualWidth, (int)menu.ActualHeight, "08b-menu.png");
                menu.IsOpen = false;
                Pick(fw, "Menu.Checklist");
                Check(Saved().Contains("# Format test\n- [ ] "), "checklist starts under the title");
                Pick(fw, "Menu.ThisNote", "Menu.AlwaysOnTop");
                Pick(fw, "Menu.Insert", "Menu.Time");
                Check(Saved().Contains("ontop: true") && System.Text.RegularExpressions.Regex.IsMatch(Saved(), @"- \[ \] \d\d:\d\d"), "a note option changed mid-edit doesn't clash");
                fw.EndEdit();
                Pick(fw, "Menu.NumberedList");
                Pick(fw, "Menu.TextStyle", "Menu.Bold");
                Check(Saved().EndsWith("\n1. ****"), "reading: the list starts on a new line");
                fw.EndEdit();
                mgr.SaveBody(newKey, mgr.Get(newKey)!.Revision, "# Format test\n\n1. First\n2. Second **bold *both***\n\n- [ ] ==Highlighted== and ~~gone~~\n- Bullet\n");
                mgr.Reload(newKey);
                await Task.Delay(300);
                Shot(fw, "08c-formatted.png", "Desktop");
                // A right-click on the first line while reading: the menu opens, and its command acts on that line (the file has front matter above it).
                var firstLine = (UIElement)fw.ViewPanel.Children[0];
                firstLine.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Right) { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseUpEvent });
                await Task.Delay(400);
                var opened = System.Windows.Input.Mouse.Captured as System.Windows.Controls.ContextMenu;
                Check(opened != null, "right-click on the text opens the menu");
                opened!.IsOpen = false;
                Pick(fw, "Menu.Checklist");
                Check(Saved().Contains("\n- [ ] First\n2. Second"), "reading: the clicked line becomes a task");
                fw.EndEdit();
                Check(mgr.Notes.Count == 6, "no conflict copies made");
                mgr.Delete(newKey);

                mgr.SaveBody("Must have.md", mgr.Get("Must have.md")!.Revision, "# Must have\n\n- [x] Snap to edges + notes\n- [ ] **Markdown** + checklists\n- Paste `screenshots`\n- Tray + hotkeys\n- Drop in pictures and files\n");
                Check(File.ReadAllText(mgr.Get("Must have.md")!.Path).Contains("Drop in pictures") && File.ReadAllText(mgr.Get("Must have.md")!.Path).Contains("color: orange"), "save body keeps front matter");

                // Reminder completion moves a weekly reminder on a week.
                mgr.CompleteReminder("Send invoice.md");
                await Task.Delay(300);
                var next = mgr.Get("Send invoice.md")!.Doc.Remind;
                Check(next.HasValue && next.Value > DateTime.Now.AddDays(6), "weekly reminder moved on");
                Check(!mgr.IsDue("Send invoice.md"), "pop-up closed");

                // Quick capture with a reminder.
                mgr.SaveCapture("Ask IT about room 4.12 @tomorrow 9:15\n- [ ] email", "green", "Teaching", true);
                await Task.Delay(500);
                var captured = mgr.Notes.FirstOrDefault(n => n.Doc.Title == "Ask IT about room 4.12");
                Check(captured != null && captured.Folder == "Teaching" && captured.Doc.Remind == DateTime.Today.AddDays(1).AddHours(9.25), "quick note saved with reminder");

                await Task.Delay(800);
                Desktop(mgr, "09-desktop-after.png");

                // Pinning to screen edges: tucked away behind a tab, rolls out on demand, unpins where it shows.
                var pinned = mgr.WindowFor("Ideas.md")!;
                foreach (var where in NoteWindow.Edges)
                {
                    pinned.Dock(where);
                    await Task.Delay(500);
                    // The work area of the screen the note is on (not always the primary one).
                    var sw = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(pinned).Handle).WorkingArea;
                    var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(pinned);
                    var wa = new Rect(sw.X / dpi.DpiScaleX, sw.Y / dpi.DpiScaleY, sw.Width / dpi.DpiScaleX, sw.Height / dpi.DpiScaleY);
                    bool flush = where switch
                    {
                        "left" => Math.Abs(pinned.Left - wa.Left) < 2,
                        "right" => Math.Abs(pinned.Left + pinned.ActualWidth - wa.Right) < 2,
                        "top" => Math.Abs(pinned.Top - wa.Top) < 2,
                        _ => Math.Abs(pinned.Top + pinned.ActualHeight - wa.Bottom) < 2,
                    };
                    Check(pinned.IsDocked && !pinned.IsExpanded && pinned.Topmost && mgr.Place("Ideas.md").Edge == where && flush, "pinned to the " + where + " edge, tucked away and on top");
                    pinned.Expand(true);
                    await Task.Delay(400);
                    Check(pinned.IsExpanded, "rolls out from the " + where + " edge");
                    Shot(pinned, "10-pinned-" + where + ".png", "Desktop");
                }
                pinned.Undock();
                await Task.Delay(300);
                Check(!pinned.IsDocked && mgr.Place("Ideas.md").Edge == "", "unpinned");
                pinned.Dock("right");
                await Task.Delay(300);

                // Every theme: the desktop and the library.
                var lib = Application.Current.Windows.OfType<LibraryWindow>().First();
                lib.Select("Week 50.md");
                foreach (var theme in Themes.All)
                {
                    var st = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(System.Text.Json.JsonSerializer.Serialize(mgr.Settings))!;
                    st.Theme = theme.Name;
                    mgr.ApplySettings(st, false);
                    lib.Refresh();
                    await Task.Delay(700);
                    var slug = theme.Name.ToLowerInvariant().Replace(' ', '-');
                    Desktop(mgr, "theme-" + slug + "-desktop.png");
                    Shot(lib, "theme-" + slug + "-library.png", "Bg");
                }
                Check(Themes.Current.Name == "Signal light", "themes applied in turn");

                // Localization: manual switches through the real Settings buttons, live relabelling, persistence and screenshots.
                void Switch(string preference)
                {
                    var st = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(System.Text.Json.JsonSerializer.Serialize(mgr.Settings))!;
                    st.Language = preference;
                    mgr.ApplySettings(st, false);
                }
                lib.ShowSettings();
                await Task.Delay(500);
                ClickButton(lib.SettingsPanel, "English");
                await Task.Delay(600);
                Check(Loc.Preference == Loc.English && Loc.CurrentLanguage == Loc.English, "Settings button switches to English live");
                Check((string)lib.SettingsNav.Content == "Settings" && (lib.NewNoteButton.Content as string) == "+ New note" && lib.SearchHint.Text.StartsWith("Search notes"), "library relabelled in English");
                Check((mgr.WindowFor("Week 50.md")!.BuildTextMenu().Items.OfType<System.Windows.Controls.MenuItem>().First().Header as string) == "Edit", "note menu relabelled in English");
                Check((mgr.WindowFor("Week 50.md")!.TopButton.ToolTip as string) == "Always on top", "note tooltip relabelled in English");
                var trayEn = mgr.BuildTrayMenu();
                Check(trayEn.Items.OfType<System.Windows.Controls.MenuItem>().Any(i => (i.Header as string) == "Quit Kinetik Notes"), "tray menu in English");
                Shot(lib, "i18n-en-settings.png", "Bg");
                lib.SettingsPage.ScrollToEnd();
                await Task.Delay(300);
                Shot(lib, "i18n-en-settings-bottom.png", "Bg");
                Desktop(mgr, "i18n-en-desktop.png");
                lib.Select("Week 50.md");
                await Task.Delay(500);
                Shot(lib, "i18n-en-library.png", "Bg");

                // Manual switch to Chinese through the Settings button (the panel is rebuilt in place).
                lib.ShowSettings();
                await Task.Delay(500);
                ClickButton(lib.SettingsPanel, "简体中文");
                await Task.Delay(600);
                Check(Loc.Preference == Loc.ChineseSimplified && Loc.CurrentLanguage == Loc.ChineseSimplified && CultureInfo.CurrentUICulture.Name == "zh-CN", "Settings button switches to Chinese live");
                Check((string)lib.SettingsNav.Content == "设置" && (lib.NewNoteButton.Content as string) == "+ 新建便签", "library relabelled in Chinese");
                Check(lib.SearchHint.Text.StartsWith("搜索"), "search hint relabelled in Chinese");
                Check((mgr.WindowFor("Week 50.md")!.TopButton.ToolTip as string) == "窗口置顶", "note tooltip relabelled in Chinese");
                Check(mgr.WindowFor("Week 50.md")!.FooterRight.Text.StartsWith("编辑于"), "note footer relabelled in Chinese");
                var trayZh = mgr.BuildTrayMenu();
                Check(trayZh.Items.OfType<System.Windows.Controls.MenuItem>().Any(i => (i.Header as string) == "退出 Kinetik Notes"), "tray menu in Chinese");
                Check(Json.LoadOrNew<AppSettings>(App.SettingsPath).Language == Loc.ChineseSimplified, "language preference persisted");
                Shot(lib, "i18n-zh-settings.png", "Bg");
                lib.SettingsPage.ScrollToEnd();
                await Task.Delay(300);
                Shot(lib, "i18n-zh-settings-bottom.png", "Bg");
                Desktop(mgr, "i18n-zh-desktop.png");

                // System default through the Settings button.
                ClickButton(lib.SettingsPanel, "跟随系统");
                await Task.Delay(500);
                Check(Loc.Preference == Loc.SystemDefault && Loc.CurrentLanguage == Loc.ResolveLanguage(Loc.SystemDefault), "Settings button follows Windows live");
                Check(Json.LoadOrNew<AppSettings>(App.SettingsPath).Language == Loc.SystemDefault, "system default preference persisted");
                // Back to Chinese for the remaining screenshots.
                ClickButton(lib.SettingsPanel, "简体中文");
                await Task.Delay(600);
                Check(Loc.Preference == Loc.ChineseSimplified && Loc.CurrentLanguage == Loc.ChineseSimplified, "Chinese selected again via Settings button");

                lib.Select("Week 50.md");
                await Task.Delay(600);
                Shot(lib, "i18n-zh-library.png", "Bg");

                // An open quick-note panel keeps its typed text and updates its labels when the language changes.
                mgr.QuickNote();
                await Task.Delay(500);
                var qi = Application.Current.Windows.OfType<QuickCaptureWindow>().First();
                qi.SetTextForTest("保留文本 @明天 9:15");
                Shot(qi, "i18n-zh-quick-note.png", "Desktop");
                Switch(Loc.English);
                await Task.Delay(400);
                Check(qi.TextForTest.Contains("保留文本") && qi.HeaderTitleForTest == "QUICK NOTE", "quick note relabels live and keeps text");
                Switch(Loc.ChineseSimplified);
                await Task.Delay(400);
                Check(qi.TextForTest.Contains("保留文本") && qi.HeaderTitleForTest == "快速新建便签", "quick note follows language back");
                qi.Close();
                await Task.Delay(300);

                var rdz = new ReminderDialog(mgr, "Week 50.md");
                rdz.Show(); await Task.Delay(500);
                Shot(rdz, "i18n-zh-reminder.png", "Desktop");
                rdz.Close();
                var adz = new AttachDialog(mgr, "Week 50.md");
                adz.Show(); await Task.Delay(500);
                Shot(adz, "i18n-zh-attach.png", "Desktop");
                adz.Close();
                await Task.Delay(200);

                // Leave the scratch copy in Chinese; a second run with "--resume" verifies the preference survives a restart.
                Check(Json.LoadOrNew<AppSettings>(App.SettingsPath).Language == Loc.ChineseSimplified, "scratch settings left in Chinese for the restart check");
                Log("PASS");
                Application.Current.Shutdown(0);
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>
        /// "--self-test &lt;scratch&gt; --hotkeys": registers all three global hotkeys, injects the real key combinations
        /// through Windows and checks each one acts. Needs an interactive desktop and no other Kinetik Notes instance
        /// holding the same combinations. "--hotkey-messages" sends the same WM_HOTKEY messages directly instead.
        /// </summary>
        public static async void RunHotkeys(NoteManager mgr, bool realKeys)
        {
            try
            {
                await Task.Delay(2500);
                Log("hotkey test (" + (realKeys ? "real key injection" : "WM_HOTKEY messages") + "): " + Loc.Preference + " -> " + Loc.CurrentLanguage + ", hwnd=" + mgr.HotkeyWindowHandle + ", registered=" + mgr.RegisteredHotkeys);
                if (realKeys)
                {
                    Check(mgr.RegisteredHotkeys == 3 && mgr.HotkeyRegistered(NoteManager.TestHotkeyShowHide) && mgr.HotkeyRegistered(NoteManager.TestHotkeyQuick) && mgr.HotkeyRegistered(NoteManager.TestHotkeyLibrary), "three global hotkeys registered (" + mgr.RegisteredHotkeys + ")");
                }
                void ShowHide() { if (realKeys) Native.SendCtrlAlt(0x4E); else mgr.SimulateHotkeyMessageForTest(NoteManager.TestHotkeyShowHide); }
                void LibraryKey() { if (realKeys) Native.SendCtrlAlt(0x4C); else mgr.SimulateHotkeyMessageForTest(NoteManager.TestHotkeyLibrary); }
                void QuickKey() { if (realKeys) Native.SendCtrlAlt(0x20); else mgr.SimulateHotkeyMessageForTest(NoteManager.TestHotkeyQuick); }
                Check(mgr.AnyNoteVisible && !mgr.AllNotesHidden, "notes start visible");
                ShowHide();
                await Task.Delay(800);
                // A note whose reminder is due stays on screen by design, so check ordinary notes plus the hidden flag.
                Check(mgr.AllNotesHidden && !mgr.IsShown("Week 50.md") && !mgr.IsShown("Must have.md"), "show/hide hotkey hides ordinary notes");
                ShowHide();
                await Task.Delay(800);
                Check(!mgr.AllNotesHidden && mgr.IsShown("Week 50.md") && mgr.IsShown("Must have.md"), "show/hide hotkey shows the notes again");
                LibraryKey();
                await Task.Delay(1000);
                var lib = Application.Current.Windows.OfType<LibraryWindow>().FirstOrDefault();
                Check(lib != null && lib.IsVisible, "library hotkey opens the library");
                if (lib != null) Shot(lib, "hotkeys-library-zh.png", "Bg");
                QuickKey();
                await Task.Delay(1000);
                var quick = Application.Current.Windows.OfType<QuickCaptureWindow>().FirstOrDefault();
                Check(quick != null && quick.IsVisible, "quick-note hotkey opens quick note");
                if (quick != null) { Shot(quick, "hotkeys-quick-note-zh.png", "Desktop"); quick.Close(); }
                await Task.Delay(300);
                ShowHide(); // hide again at the end
                await Task.Delay(800);
                Check(mgr.AllNotesHidden && !mgr.IsShown("Week 50.md") && !mgr.IsShown("Must have.md"), "show/hide hotkey hides ordinary notes again at the end");
                Log("PASS hotkeys");
                Application.Current.Shutdown(0);
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>"--self-test &lt;scratch&gt; --resume": a fresh process reopens the scratch data left by a normal self-test.</summary>
        public static async void RunResume(NoteManager mgr)
        {
            try
            {
                await Task.Delay(1800);
                Log("resume startup: " + Loc.Preference + " -> " + Loc.CurrentLanguage);
                Check(Loc.Preference == Loc.ChineseSimplified && Loc.CurrentLanguage == Loc.ChineseSimplified && CultureInfo.CurrentUICulture.Name == "zh-CN", "saved Chinese preference applied after restart");
                Check(Json.LoadOrNew<AppSettings>(App.SettingsPath).Language == Loc.ChineseSimplified, "saved settings still hold zh-CN after restart");
                Check(Loc.T("Library.Settings") == "设置" && Loc.T("Note.AlwaysOnTop") == "窗口置顶", "Chinese catalog active after restart");
                mgr.ShowLibrary();
                await Task.Delay(900);
                var lib = Application.Current.Windows.OfType<LibraryWindow>().First();
                Check((lib.SettingsNav.Content as string) == "设置" && lib.SearchHint.Text.StartsWith("搜索") && (lib.NewNoteButton.Content as string) == "+ 新建便签", "library opens in Chinese after restart");
                Shot(lib, "restart-zh-library.png", "Bg");
                mgr.ShowLibrary(settingsPage: true);
                await Task.Delay(700);
                Shot(lib, "restart-zh-settings.png", "Bg");
                Log("PASS restart");
                Application.Current.Shutdown(0);
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>Clicks the first visible button whose content is the given label (used to exercise the real Settings language buttons).</summary>
        static void ClickButton(DependencyObject root, string text)
        {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is System.Windows.Controls.Button b && (b.Content as string) == text)
                {
                    b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    return;
                }
                try { ClickButton(child, text); return; }
                catch (InvalidOperationException) { }
            }
            throw new InvalidOperationException("Button not found: " + text);
        }

        static void Desktop(NoteManager mgr, string name)
        {
            var ws = mgr.OpenWindows.Where(w => w.IsVisible).ToList();
            if (ws.Count == 0) return;
            double right = ws.Max(w => w.Left + w.ActualWidth) + 40, bottom = ws.Max(w => w.Top + w.ActualHeight) + 40;
            double left = Math.Min(0, ws.Min(w => w.Left)), top = Math.Min(0, ws.Min(w => w.Top));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle((Brush)Application.Current.FindResource("Desktop"), null, new Rect(0, 0, right - left, bottom - top));
                foreach (var w in ws.OrderBy(w => w.Topmost))
                {
                    var fe = (FrameworkElement)w.Content;
                    dc.PushOpacity(w.Opacity);
                    dc.DrawRectangle(new VisualBrush(fe), null, new Rect(w.Left - left, w.Top - top, fe.ActualWidth, fe.ActualHeight));
                    dc.Pop();
                }
            }
            Save(dv, (int)(right - left), (int)(bottom - top), name);
        }

        static void Shot(Window w, string name, string bg)
        {
            w.UpdateLayout();
            var fe = (FrameworkElement)w.Content;
            int width = (int)Math.Ceiling(fe.ActualWidth), height = (int)Math.Ceiling(fe.ActualHeight);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle((Brush)Application.Current.FindResource(bg), null, new Rect(0, 0, width, height));
                dc.DrawRectangle(new VisualBrush(fe), null, new Rect(0, 0, width, height));
            }
            Save(dv, width, height, name);
        }

        static void Save(Visual v, int width, int height, string name)
        {
            if (width <= 0 || height <= 0) { Log("skip " + name + " (empty)"); return; }
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(Path.Combine(Shots, name))) enc.Save(fs);
            Log("shot " + name + " " + width + "x" + height);
        }
    }
}
