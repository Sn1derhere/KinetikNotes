using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
using KinetikNotes.Core;
using Forms = System.Windows.Forms;

namespace KinetikNotes
{
    /// <summary>One note on the desktop: a borderless card that snaps, rolls up, edits in place and shows reminders.</summary>
    public partial class NoteWindow : Window
    {
        public const double Inset = 10;
        public const double Inset2 = 20;
        public const double MinCardWidth = 200;

        readonly NoteManager mgr;
        NoteFile note;
        TextEditor? editor;
        bool editing, dirty, closingForGood, changedElsewhere;
        string editRevision = "";
        readonly DispatcherTimer autosave;

        // dragging
        bool dragging;
        Point dragStartMouse, dragStartPos;
        double lastLeft, lastTop;

        public bool IsEditing => editing;
        string NoteKey => note.Key;

        public NoteWindow(NoteManager manager, NoteFile n)
        {
            InitializeComponent();
            mgr = manager;
            note = n;
            Loc.Changed += OnLanguageChanged;
            Closed += (s, e) => Loc.Changed -= OnLanguageChanged;
            autosave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            autosave.Tick += (s, e) => { autosave.Stop(); Save(); };
            InitDock();
            InitFormat();
            SourceInitialized += (s, e) => Native.MakeToolWindow(this);
            Activated += (s, e) => { BracketTopLeft.Visibility = BracketBottomRight.Visibility = Visibility.Visible; };
            Deactivated += (s, e) =>
            {
                BracketTopLeft.Visibility = BracketBottomRight.Visibility = Visibility.Hidden;
                if (editing) EndEdit();
                if (note.Doc.Attach.Length > 0) Dispatcher.BeginInvoke(new Action(() => mgr.UpdateVisibility(NoteKey)), DispatcherPriority.Background);
            };
            Header.MouseLeftButtonDown += Header_Down;
            Header.MouseMove += Header_Move;
            Header.MouseLeftButtonUp += Header_Up;
            Header.MouseRightButtonUp += (s, e) => { ShowMenu(); e.Handled = true; };
            ViewScroll.MouseDoubleClick += (s, e) => { if (!note.Doc.Locked && e.ChangedButton == MouseButton.Left) BeginEdit(false); };
            PreviewKeyDown += OnKey;
            ApplyLanguage();
            Render();
        }

        void OnLanguageChanged()
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(OnLanguageChanged)); return; }
            ApplyLanguage();
            Render();
        }

        /// <summary>Updates the window's own labels and tooltips; content is refreshed by Render/RefreshChrome.</summary>
        void ApplyLanguage()
        {
            Title = Loc.T("Note.WindowTitle");
            TopButton.ToolTip = Loc.T("Note.AlwaysOnTop"); AutomationProperties.SetName(TopButton, Loc.T("Note.AlwaysOnTop"));
            MenuButton.ToolTip = Loc.T("Note.NoteOptions"); AutomationProperties.SetName(MenuButton, Loc.T("Note.NoteOptions"));
            HideButton.ToolTip = Loc.T("Note.HideTooltip"); AutomationProperties.SetName(HideButton, Loc.T("Note.HideAutomation"));
            Grip.ToolTip = Loc.T("Note.ResizeTooltip");
            Snooze10Button.Content = Loc.T("Note.Snooze10Button"); Snooze10Button.ToolTip = Loc.T("Note.Snooze10Tooltip");
            SnoozeTomorrowButton.Content = Loc.T("Note.SnoozeTomorrowButton"); SnoozeTomorrowButton.ToolTip = Loc.T("Note.SnoozeTomorrowTooltip");
            DoneButton.Content = Loc.T("Note.Done");
            DockTab.ToolTip = Loc.T("Note.DockTabTooltip");
        }

        public Box CardBox
        {
            get
            {
                double w = (ActualWidth > 0 ? ActualWidth : Width) - Inset2;
                double h = (ActualHeight > 0 ? ActualHeight : (double.IsNaN(Height) ? 200 : Height)) - Inset2;
                return new Box(Left + Inset, Top + Inset, Math.Max(0, w), Math.Max(0, h));
            }
        }

        // ------------------------------------------------------------------ showing the note

        public void Refresh(NoteFile n)
        {
            bool same = n.Revision == note.Revision;
            note = n;
            if (editing)
            {
                if (n.Revision != editRevision && !same)
                {
                    changedElsewhere = true;
                    ShowBanner(Loc.T("Note.ChangedElsewhere"));
                }
                RefreshChrome();
                return;
            }
            if (!same) Render(); else RefreshChrome();
        }

        void Render()
        {
            RefreshChrome();
            if (editing) return;
            ViewPanel.Children.Clear();
            foreach (var el in MarkdownView.Build(this, note, mgr.Settings.FontSize, line => mgr.ToggleTask(NoteKey, line), note.Doc.Locked))
                ViewPanel.Children.Add(el);
            if (ViewPanel.Children.Count == 0)
                ViewPanel.Children.Add(new TextBlock { Text = Loc.T("Note.Empty"), Foreground = (Brush)FindResource("Muted"), FontSize = 13 });
        }

        /// <summary>After a theme or text-size change: redraw everything.</summary>
        public void Restyle()
        {
            if (editing && editor != null)
            {
                editor.FontSize = mgr.Settings.FontSize;
            }
            Render();
        }

        void ApplyEditorStyle()
        {
            if (editor == null) return;
            editor.Background = Palette.Fill(note.Doc, "Well");
            editor.TextArea.Caret.CaretBrush = (Brush)FindResource("Ink");
            editor.TextArea.SelectionBrush = (Brush)FindResource("Selection");
            editor.SyntaxHighlighting = MarkdownHighlighting.For(this);
            var face = NoteStyle.Family(note.Doc.Font);
            if (face != null) editor.FontFamily = face; else editor.SetResourceReference(Control.FontFamilyProperty, "BodyFont");
        }

        public void RefreshChrome()
        {
            var d = note.Doc;
            var place = mgr.Place(NoteKey);
            bool due = mgr.IsDue(NoteKey);
            IndexText.Text = "N°" + place.Number.ToString("00");
            TitleText.Text = d.Title.ToUpperInvariant();
            Palette.Scope(Resources, d);
            ColourRule.Background = Palette.Brush(d.Color);
            Card.Background = Palette.Fill(d, "Panel");
            var face = NoteStyle.Family(d.Font);
            if (face != null) FontFamily = face; else SetResourceReference(FontFamilyProperty, "BodyFont");
            ApplyEditorStyle();
            Opacity = mgr.Settings.Opacity / 100.0;
            Shadow.Opacity = mgr.Settings.Shadows ? (Themes.Current.Light ? 0.18 : 0.45) : 0;

            var onAccent = (Brush)FindResource("OnAccent");
            Header.Background = due ? (Brush)FindResource("Accent") : Brushes.Transparent;
            TitleText.Foreground = due ? onAccent : (Brush)FindResource("Ink");
            IndexText.Foreground = due ? onAccent : (Brush)FindResource("Muted");
            BellIcon.Visibility = due ? Visibility.Visible : Visibility.Collapsed;
            foreach (var b in new[] { TopButton, RollButton, MenuButton, HideButton }) b.Foreground = due ? onAccent : (Brush)FindResource("Muted");
            if (!due && d.OnTop) TopButton.Foreground = (Brush)FindResource("AccentText");
            var dueTime = d.Remind?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "";
            DueText.Text = d.Repeat.Length > 0 ? Loc.T("DueNow.AtRepeat", dueTime, UiText.Repeat(d.Repeat)) : Loc.T("DueNow.At", dueTime);
            DueBar.Visibility = due && !place.Rolled ? Visibility.Visible : Visibility.Collapsed;

            AttachStrip.Visibility = d.Attach.Length > 0 && !place.Rolled ? Visibility.Visible : Visibility.Collapsed;
            AttachText.Text = Loc.T("Note.AttachedTo", AttachRule.Describe(d.Attach));

            var body = place.Rolled ? Visibility.Collapsed : Visibility.Visible;
            BodyHost.Visibility = body;
            Footer.Visibility = body;
            Grip.Visibility = body == Visibility.Visible && !d.Locked ? Visibility.Visible : Visibility.Collapsed;
            RollIcon.RenderTransform = place.Rolled ? new RotateTransform(180, 7, 4) : Transform.Identity;
            var rollText = place.Rolled ? Loc.T("Note.Unroll") : Loc.T("Note.RollUp");
            RollButton.ToolTip = rollText; AutomationProperties.SetName(RollButton, rollText);
            Header.Cursor = d.Locked ? Cursors.Arrow : Cursors.SizeAll;

            FooterLeft.Text = d.Tasks > 0 ? Loc.T("Note.FooterTasks", d.DoneTasks, d.Tasks) : d.Tags.Count > 0 ? string.Join("  ", d.Tags.Take(3).Select(t => "#" + t)) : (note.Folder.Length > 0 ? note.Folder : "");
            string right;
            if (d.Locked) right = Loc.T("Note.FooterLocked");
            else if (d.Remind.HasValue && !due)
            {
                var described = Reminders.Describe(d.Remind.Value, DateTime.Now);
                right = d.Repeat.Length > 0 ? Loc.T("Note.FooterRemindRepeat", described, UiText.Repeat(d.Repeat)) : Loc.T("Note.FooterRemind", described);
            }
            else if (d.Due.HasValue) right = Loc.T("Note.FooterDue", Loc.FormatDate("weekdayDate", d.Due.Value));
            else right = Loc.T("Note.FooterEdited", Friendly(note.Modified));
            if (mgr.GroupSize(NoteKey) > 1) right = Loc.T("Note.FooterGroup", right);
            FooterRight.Text = right;
            Topmost = d.OnTop || d.Attach.Length > 0 || due || IsDocked;
            if (IsDocked) RollButton.Visibility = Visibility.Collapsed;
            RefreshDockTab();
        }

        static string Friendly(DateTime t)
        {
            var now = DateTime.Now;
            if (t.Date == now.Date) return t.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (t.Date == now.Date.AddDays(-1)) return Loc.T("Time.YesterdayLower");
            if (t > now.AddDays(-6)) return Loc.FormatDate("weekday", t);
            return Loc.FormatDate("shortDate", t);
        }

        void ShowBanner(string? text)
        {
            Banner.Visibility = text == null ? Visibility.Collapsed : Visibility.Visible;
            BannerText.Text = text ?? "";
        }

        public void Flash()
        {
            var anim = new System.Windows.Media.Animation.DoubleAnimation(0.3, 1, TimeSpan.FromMilliseconds(350)) { AutoReverse = false };
            Card.BeginAnimation(OpacityProperty, anim);
        }

        // ------------------------------------------------------------------ editing

        public void BeginEdit(bool selectAll)
        {
            if (editing || note.Doc.Locked) return;
            if (editor == null)
            {
                editor = new TextEditor
                {
                    FontSize = mgr.Settings.FontSize,
                    WordWrap = true,
                    ShowLineNumbers = false,
                    Padding = new Thickness(12, 10, 12, 10),
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    MinHeight = 120,
                };
                editor.Options.EnableHyperlinks = false;
                editor.Options.EnableEmailHyperlinks = false;
                editor.Options.ConvertTabsToSpaces = true;
                editor.Options.IndentationSize = 2;
                editor.SetResourceReference(Control.BackgroundProperty, "Well");
                editor.SetResourceReference(Control.ForegroundProperty, "Ink");
                editor.SetResourceReference(Control.FontFamilyProperty, "BodyFont");
                editor.TextArea.SelectionForeground = null;
                editor.TextArea.SelectionBorder = null;
                editor.TextChanged += (s, e) => { if (editing) { dirty = true; autosave.Stop(); autosave.Start(); } };
                editor.TextArea.PreviewKeyDown += Editor_Key;
                EditorHost.Content = editor;
            }
            editor.FontSize = mgr.Settings.FontSize;
            ApplyEditorStyle();
            editRevision = note.Revision;
            changedElsewhere = false;
            editor.Text = note.Doc.Body;
            dirty = false;
            editing = true;
            ViewScroll.Visibility = Visibility.Collapsed;
            EditorHost.Visibility = Visibility.Visible;
            Activate();
            editor.Focus();
            if (selectAll) editor.SelectAll(); else editor.CaretOffset = editor.Document.TextLength;
        }

        public void EndEdit()
        {
            if (!editing) return;
            autosave.Stop();
            Save();
            editing = false;
            changedElsewhere = false;
            ShowBanner(null);
            EditorHost.Visibility = Visibility.Collapsed;
            ViewScroll.Visibility = Visibility.Visible;
            mgr.Reload(NoteKey);
            Render();
            mgr.UpdateVisibility(NoteKey);
        }

        /// <summary>The note's options were changed here while it is being edited: later saves build on that.</summary>
        public void Rebase(string revision) { if (editing) editRevision = revision; }

        public void FlushEdits() { if (editing) { autosave.Stop(); Save(); } }

        void Save()
        {
            if (!editing || !dirty || editor == null) return;
            var body = editor.Text;
            if (changedElsewhere)
            {
                mgr.SaveConflictCopy(NoteKey, body);
                editRevision = note.Revision; changedElsewhere = false; dirty = false;
                editor.Text = note.Doc.Body; dirty = false;
                ShowBanner(null);
                return;
            }
            try
            {
                editRevision = mgr.SaveBody(NoteKey, editRevision, body);
                dirty = false;
            }
            catch (NoteConflictException)
            {
                mgr.SaveConflictCopy(NoteKey, body);
                dirty = false;
                mgr.Reload(NoteKey);
                editRevision = note.Revision;
            }
            catch (IOException ex) { ShowBanner(Loc.T("Note.CouldNotSave", ex.Message)); }
            catch (UnauthorizedAccessException ex) { ShowBanner(Loc.T("Note.CouldNotSave", ex.Message)); }
        }

        void Editor_Key(object sender, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (e.Key == Key.Escape) { EndEdit(); e.Handled = true; }
            else if (FormatKey(e.Key, Keyboard.Modifiers)) e.Handled = true;
            else if (ctrl && e.Key == Key.S) { autosave.Stop(); Save(); e.Handled = true; }
            else if (ctrl && e.Key == Key.V && editor != null && ClipboardHasAttachment())
            {
                PasteAttachment();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && editor != null)
            {
                // Continue a list: "- [ ] " after a task, "- " after a bullet, "4. " after "3."; an empty item ends the list.
                var line = editor.Document.GetLineByOffset(editor.CaretOffset);
                var next = Formatting.Continue(editor.Document.GetText(line));
                if (next != null && editor.CaretOffset == line.EndOffset)
                {
                    if (next.Length == 0) { editor.Document.Replace(line.Offset, line.Length, ""); e.Handled = true; return; }
                    using (editor.Document.RunUpdate())
                    {
                        editor.Document.Insert(editor.CaretOffset, "\n" + next);
                        RenumberBelow(line.LineNumber + 1);
                    }
                    e.Handled = true;
                }
            }
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Apps || (e.Key == Key.System && e.SystemKey == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift))
            {
                clickedLine = -1;
                ShowTextMenu(atCaret: true);
                e.Handled = true;
                return;
            }
            if (editing) return;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            clickedLine = -1;
            if ((e.Key == Key.Enter || e.Key == Key.F2) && !note.Doc.Locked) { BeginEdit(false); e.Handled = true; }
            else if (ctrl && e.Key == Key.V && !note.Doc.Locked && ClipboardHasAttachment())
            {
                PasteAttachment();
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.V && !note.Doc.Locked) { EditHere(); Paste(); e.Handled = true; }
            else if (!note.Doc.Locked && FormatKey(e.Key, Keyboard.Modifiers)) e.Handled = true;
            else if (e.Key == Key.Escape) { mgr.SetVisible(NoteKey, false); e.Handled = true; }
        }

        // ------------------------------------------------------------------ pictures and files

        static readonly string[] PictureTypes = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico" };

        // A picture on the clipboard counts only when there's no text with it (copying cells from a sheet gives both: paste the text then).
        static bool ClipboardHasAttachment()
        {
            try { return Clipboard.ContainsFileDropList() || (Clipboard.ContainsImage() && !Clipboard.ContainsText()); }
            catch (System.Runtime.InteropServices.COMException) { return false; }
        }

        void PasteAttachment()
        {
            try
            {
                if (Clipboard.ContainsFileDropList()) AddFiles(Clipboard.GetFileDropList().Cast<string>());
                else if (Clipboard.GetImage() is BitmapSource img) AddPicture(img);
            }
            catch (System.Runtime.InteropServices.COMException) { }
        }

        /// <summary>Puts Markdown into the note: at the caret while editing, else at the end.</summary>
        void InsertMarkdown(string md)
        {
            if (editing && editor != null) editor.Document.Insert(editor.CaretOffset, "\n" + md + "\n");
            else mgr.Edit(NoteKey, t => t.TrimEnd('\r', '\n') + "\n\n" + md + "\n");
        }

        string AssetsDir()
        {
            var assets = Path.Combine(mgr.Root, "assets");
            Directory.CreateDirectory(assets);
            return assets;
        }

        string Link(string file, bool picture)
        {
            var rel = Path.GetRelativePath(Path.GetDirectoryName(note.Path)!, file).Replace('\\', '/');
            var enc = string.Join("/", rel.Split('/').Select(Uri.EscapeDataString));
            return picture ? "![](" + enc + ")" : "[" + Path.GetFileName(file).Replace("[", "").Replace("]", "") + "](" + enc + ")";
        }

        /// <summary>Copies the pictures and files into the notes' assets folder and links them from the note.</summary>
        public void AddFiles(IEnumerable<string> paths)
        {
            if (note.Doc.Locked) return;
            var md = new System.Text.StringBuilder();
            try
            {
                foreach (var src in paths)
                {
                    if (!File.Exists(src)) continue; // folders are skipped
                    var dir = AssetsDir();
                    var name = FileNames.Clean(Path.GetFileNameWithoutExtension(src)).Replace(' ', '-');
                    var ext = Path.GetExtension(src);
                    var dest = Path.Combine(dir, name + ext);
                    for (int i = 2; File.Exists(dest); i++) dest = Path.Combine(dir, name + "-" + i + ext);
                    File.Copy(src, dest);
                    if (md.Length > 0) md.Append('\n');
                    md.Append(Link(dest, PictureTypes.Contains(ext.ToLowerInvariant())));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { mgr.Notify(Loc.T("Note.CouldNotAddFile", ex.Message)); }
            if (md.Length > 0) InsertMarkdown(md.ToString());
        }

        public void AddPicture(BitmapSource img)
        {
            if (note.Doc.Locked) return;
            try
            {
                var stem = FileNames.Clean(NoteDocument.StemOf(note.Path)).Replace(' ', '-');
                var file = Path.Combine(AssetsDir(), stem + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff") + ".png");
                using (var fs = new FileStream(file, FileMode.CreateNew))
                {
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(img));
                    enc.Save(fs);
                }
                InsertMarkdown(Link(file, true));
            }
            catch (IOException ex) { mgr.Notify(Loc.T("Note.CouldNotAddPicture", ex.Message)); }
        }

        void AddFilesDialog()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = Loc.T("Note.AddFilesDialogTitle") };
            int caret = editing && editor != null ? editor.CaretOffset : -1;
            if (dlg.ShowDialog(this) != true) return;
            // The dialog took the focus, which ended the edit: go back to where the caret was.
            if (caret >= 0) { BeginEdit(false); if (editing) editor!.CaretOffset = Math.Min(caret, editor.Document.TextLength); }
            AddFiles(dlg.FileNames);
        }

        void Card_DragOver(object sender, DragEventArgs e)
        {
            bool ok = !note.Doc.Locked && (e.Data.GetDataPresent(DataFormats.FileDrop) || (e.Data.GetDataPresent(DataFormats.Bitmap) && !e.Data.GetDataPresent(DataFormats.UnicodeText)));
            e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
            if (ok) e.Handled = true;
        }

        void Card_Drop(object sender, DragEventArgs e)
        {
            if (note.Doc.Locked) return;
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files) { AddFiles(files); e.Handled = true; }
            else if (e.Data.GetDataPresent(DataFormats.Bitmap) && !e.Data.GetDataPresent(DataFormats.UnicodeText) && e.Data.GetData(DataFormats.Bitmap) is BitmapSource img) { AddPicture(img); e.Handled = true; }
        }

        // ------------------------------------------------------------------ moving and resizing

        Point CursorDip()
        {
            var p = Forms.Control.MousePosition;
            var dpi = VisualTreeHelper.GetDpi(this);
            return new Point(p.X / dpi.DpiScaleX, p.Y / dpi.DpiScaleY);
        }

        Box WorkArea()
        {
            var p = Forms.Control.MousePosition;
            var wa = Forms.Screen.FromPoint(p).WorkingArea;
            var dpi = VisualTreeHelper.GetDpi(this);
            return new Box(wa.X / dpi.DpiScaleX, wa.Y / dpi.DpiScaleY, wa.Width / dpi.DpiScaleX, wa.Height / dpi.DpiScaleY);
        }

        void Header_Down(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject src && FindParent<Button>(src) != null) return;
            if (e.ClickCount == 2) { if (!IsDocked) RollButton_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
            Activate();
            if (note.Doc.Locked) return;
            dragging = true;
            dragStartMouse = CursorDip();
            dragStartPos = new Point(Left, Top);
            lastLeft = Left; lastTop = Top;
            Header.CaptureMouse();
            e.Handled = true;
        }

        void Header_Move(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            var now = CursorDip();
            if (IsDocked)
            {
                // Pulling a pinned note away from its edge unpins it.
                if (Math.Abs(now.X - dragStartMouse.X) + Math.Abs(now.Y - dragStartMouse.Y) < 8) return;
                Undock();
                dragStartMouse = now;
                dragStartPos = new Point(Left, Top);
                lastLeft = Left; lastTop = Top;
                return;
            }
            TrackDropEdge();
            double left = dragStartPos.X + (now.X - dragStartMouse.X);
            double top = dragStartPos.Y + (now.Y - dragStartMouse.Y);
            if (mgr.Settings.Snap && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
            {
                var c = CardBox;
                var snapped = Snapping.Snap(new Box(left + Inset, top + Inset, c.W, c.H), mgr.CardBoxes(NoteKey), WorkArea(), mgr.Settings.SnapDistance, mgr.Settings.SnapGap);
                left = snapped.X - Inset; top = snapped.Y - Inset;
            }
            Left = left; Top = top;
            mgr.WindowMoved(NoteKey, this, left - lastLeft, top - lastTop, false);
            lastLeft = left; lastTop = top;
        }

        void Header_Up(object sender, MouseButtonEventArgs e)
        {
            if (!dragging) return;
            dragging = false;
            Header.ReleaseMouseCapture();
            if (!IsDocked && DropOnEdge()) return;
            mgr.WindowMoved(NoteKey, this, 0, 0, true);
        }

        bool manualHeight;
        void Grip_DragDelta(object sender, DragDeltaEventArgs e)
        {
            Width = Math.Max(MinCardWidth + Inset2, Width + e.HorizontalChange);
            if (Math.Abs(e.VerticalChange) > 0.5)
            {
                if (SizeToContent != SizeToContent.Manual) { var h = ActualHeight; SizeToContent = SizeToContent.Manual; Height = h; }
                Height = Math.Max(110, Height + e.VerticalChange);
                manualHeight = true;
            }
        }

        void Grip_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            mgr.WindowResized(NoteKey, this, manualHeight || SizeToContent == SizeToContent.Manual);
        }

        static T? FindParent<T>(DependencyObject d) where T : DependencyObject
        {
            while (d != null && !(d is T)) d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            return d as T;
        }

        // ------------------------------------------------------------------ buttons and menu

        void TopButton_Click(object sender, RoutedEventArgs e) => mgr.SetMeta(NoteKey, "ontop", note.Doc.OnTop ? null : "true");

        void RollButton_Click(object sender, RoutedEventArgs e)
        {
            if (IsDocked) return;
            var place = mgr.Place(NoteKey);
            if (editing) EndEdit();
            place.Rolled = !place.Rolled;
            if (place.Rolled) SizeToContent = SizeToContent.Height;
            else if (place.H > 0) { SizeToContent = SizeToContent.Manual; Height = place.H + Inset2; }
            RefreshChrome();
            mgr.SaveLayoutSoon();
        }

        void MenuButton_Click(object sender, RoutedEventArgs e) => ShowMenu(MenuButton);

        void HideButton_Click(object sender, RoutedEventArgs e)
        {
            if (editing) EndEdit();
            mgr.SetVisible(NoteKey, false);
        }

        void Snooze10_Click(object sender, RoutedEventArgs e) => mgr.Snooze(NoteKey, DateTime.Now.AddMinutes(10));
        void SnoozeTomorrow_Click(object sender, RoutedEventArgs e) => mgr.Snooze(NoteKey, DateTime.Today.AddDays(1).AddHours(9));
        void DoneReminder_Click(object sender, RoutedEventArgs e) => mgr.CompleteReminder(NoteKey);

        void ShowMenu(UIElement? target = null)
        {
            var m = new ContextMenu();
            m.Items.Add(Menus.Item(Loc.T("Menu.Edit"), () => BeginEdit(false), "Enter", enabled: !note.Doc.Locked));
            AddNoteItems(m);
            if (target != null) OpenMenu(m, target, PlacementMode.Bottom); else OpenMenu(m);
        }

        /// <summary>The options of the note as a whole: under the title's menu, and "This note" in the text's menu.</summary>
        void AddNoteItems(ItemsControl m)
        {
            var d = note.Doc;
            NoteStyle.AddTo(m, mgr, NoteKey, d);
            m.Items.Add(Menus.Item(Loc.T("Menu.AddPictureOrFile"), AddFilesDialog, "Ctrl+V", enabled: !d.Locked));
            m.Items.Add(Menus.Item(Loc.T("Menu.AlwaysOnTop"), () => mgr.SetMeta(NoteKey, "ontop", d.OnTop ? null : "true"), isChecked: d.OnTop));
            m.Items.Add(Menus.Item(Loc.T("Menu.Lock"), () => mgr.SetMeta(NoteKey, "locked", d.Locked ? null : "true"), isChecked: d.Locked));
            m.Items.Add(new Separator());
            m.Items.Add(Menus.Item(d.Remind.HasValue ? Loc.T("Menu.Reminder", Reminders.Describe(d.Remind.Value, DateTime.Now)) : Loc.T("Menu.RemindMe"), () => new ReminderDialog(mgr, NoteKey) { Owner = this }.ShowDialog()));
            m.Items.Add(Menus.Item(d.Attach.Length > 0 ? Loc.T("Menu.AttachedChange") : Loc.T("Menu.AttachTo"), () => new AttachDialog(mgr, NoteKey) { Owner = this }.ShowDialog()));
            if (d.Attach.Length > 0) m.Items.Add(Menus.Item(Loc.T("Menu.Detach"), () => mgr.Attach(NoteKey, null)));
            m.Items.Add(EdgeMenu());
            if (mgr.GroupSize(NoteKey) > 1) m.Items.Add(Menus.Item(Loc.T("Menu.Ungroup"), () => mgr.Ungroup(NoteKey)));
            else m.Items.Add(Menus.Item(Loc.T("Menu.GroupTouching"), () => mgr.GroupTouching(NoteKey)));
            m.Items.Add(new Separator());
            m.Items.Add(Menus.Item(Loc.T("Menu.ShowInLibrary"), () => mgr.ShowLibrary(NoteKey)));
            m.Items.Add(Menus.Item(Loc.T("Menu.OpenInDefaultEditor"), () => mgr.OpenExternally(NoteKey)));
            m.Items.Add(Menus.Item(Loc.T("Menu.ShowInExplorer"), () => mgr.ShowInExplorer(NoteKey)));
            m.Items.Add(Menus.Item(Loc.T("Menu.CopyText"), CopyText));
            m.Items.Add(Menus.Item(Loc.T("Menu.Duplicate"), () => mgr.Duplicate(NoteKey)));
            m.Items.Add(new Separator());
            m.Items.Add(Menus.Item(Loc.T("Menu.HideFromDesktop"), () => mgr.SetVisible(NoteKey, false), "Esc"));
            m.Items.Add(Menus.Item(Loc.T("Menu.DeleteNote"), () =>
            {
                if (MessageBox.Show(this, Loc.T("Menu.DeleteConfirm", d.Title), "Kinetik Notes", MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK)
                    mgr.Delete(NoteKey);
            }));
        }

        void OpenMenu(ContextMenu m, UIElement? target = null, PlacementMode mode = PlacementMode.MousePoint)
        {
            m.Opened += (s, e) => menuOpen = true;
            m.Closed += (s, e) => { menuOpen = false; ScheduleCollapse(); };
            m.PlacementTarget = target;
            m.Placement = mode;
            m.IsOpen = true;
        }

        // ------------------------------------------------------------------ closing

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!closingForGood)
            {
                // Alt+F4 hides the note; it stays in the library.
                e.Cancel = true;
                if (editing) EndEdit();
                mgr.SetVisible(NoteKey, false);
            }
            base.OnClosing(e);
        }

        public void CloseForGood()
        {
            FlushEdits();
            closingForGood = true;
            autosave.Stop();
            Close();
        }
    }
}
