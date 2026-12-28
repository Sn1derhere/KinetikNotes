using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using KinetikNotes.Core;

namespace KinetikNotes
{
    /// <summary>The Settings page of the library window. Changes apply straight away.</summary>
    static class SettingsView
    {
        public static void Build(StackPanel panel, NoteManager mgr, Window owner)
        {
            panel.Children.Clear();
            // Work on a copy, then hand it to the manager so it can tell what changed.
            var s = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(mgr.Settings))!;
            void Apply(bool folderChanged = false)
            {
                mgr.ApplySettings(JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(s))!, folderChanged);
            }

            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            head.Children.Add(new TextBlock { Text = Loc.T("Settings.Heading").ToUpperInvariant(), Style = Ui.S("Condensed"), FontFamily = (FontFamily)Application.Current.FindResource("DisplayFont"), FontSize = 40, VerticalAlignment = VerticalAlignment.Bottom });
            panel.Children.Add(head);
            panel.Children.Add(new Border { Height = 4, Background = Ui.R("Ink"), Margin = new Thickness(0, 0, 0, 8) });

            // Notes folder
            Section(panel, "01", Loc.T("Settings.NotesFolder.Title"), Loc.T("Settings.NotesFolder.Desc"));
            var path = new TextBlock { Text = s.Folder, Style = Ui.S("Mono"), Foreground = Ui.R("Ink"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var folderRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var change = Ui.Button(Loc.T("Common.Change"), () =>
            {
                var f = App.AskForFolder(s.Folder);
                if (f == null || f == s.Folder) return;
                s.Folder = f; path.Text = f;
                Apply(true);
            });
            DockPanel.SetDock(change, Dock.Right);
            folderRow.Children.Add(change);
            folderRow.Children.Add(path);
            panel.Children.Add(folderRow);
            panel.Children.Add(Row(Ui.Check(Loc.T("Settings.NotesFolder.Subfolders"), s.Subfolders, v => { s.Subfolders = v; Apply(true); })));

            // Language
            Section(panel, "02", Loc.T("Settings.Language.Title"), Loc.T("Settings.Language.Desc"));
            var languages = Ui.Choices(new[]
            {
                (Loc.SystemDefault, Loc.T("Settings.Language.System")),
                (Loc.ChineseSimplified, Loc.T("Settings.Language.Chinese")),
                (Loc.English, Loc.T("Settings.Language.English")),
            }, s.Language, v => { s.Language = v; Apply(); });
            languages.Margin = new Thickness(0, 0, 0, 10);
            System.Windows.Automation.AutomationProperties.SetName(languages, Loc.T("Settings.Language.Title"));
            panel.Children.Add(languages);

            // Look
            Section(panel, "03", Loc.T("Settings.Look.Title"), Loc.T("Settings.Look.Desc"));
            panel.Children.Add(Ui.Mono(Loc.T("Settings.Look.Theme")));
            var themes = Ui.Choices(Themes.All.Select(t => (t.Name, Themes.Label(t.Name))), Themes.Get(s.Theme).Name, v => { s.Theme = v; Apply(); Build(panel, mgr, owner); });
            themes.Margin = new Thickness(0, 4, 0, 10);
            panel.Children.Add(themes);
            panel.Children.Add(Ui.Mono(Loc.T("Settings.Look.NewColour")));
            var colours = Ui.Choices(NoteDocument.Colours.Select(c => (c, Palette.Label(c))), s.DefaultColour, v => { s.DefaultColour = v; Apply(); });
            colours.Margin = new Thickness(0, 4, 0, 10);
            panel.Children.Add(colours);
            panel.Children.Add(SliderRow(Loc.T("Settings.Look.Opacity"), 30, 100, s.Opacity, Loc.T("Unit.Percent"), v => { s.Opacity = (int)v; Apply(); }));
            panel.Children.Add(SliderRow(Loc.T("Settings.Look.TextSize"), 11, 20, s.FontSize, Loc.T("Unit.Px"), v => { s.FontSize = v; Apply(); }));
            panel.Children.Add(Row(Ui.Check(Loc.T("Settings.Look.Shadows"), s.Shadows, v => { s.Shadows = v; Apply(); })));

            // Desktop
            Section(panel, "04", Loc.T("Settings.Desktop.Title"), Loc.T("Settings.Desktop.Desc"));
            panel.Children.Add(Row(Ui.Check(Loc.T("Settings.Desktop.Snap"), s.Snap, v => { s.Snap = v; Apply(); })));
            panel.Children.Add(SliderRow(Loc.T("Settings.Desktop.SnapDistance"), 4, 40, s.SnapDistance, Loc.T("Unit.Px"), v => { s.SnapDistance = (int)v; Apply(); }));
            panel.Children.Add(SliderRow(Loc.T("Settings.Desktop.SnapGap"), 0, 24, s.SnapGap, Loc.T("Unit.Px"), v => { s.SnapGap = (int)v; Apply(); }));
            panel.Children.Add(Row(Ui.Button(Loc.T("Settings.Desktop.ShowEvery"), mgr.ShowEveryNote)));

            // Keys
            Section(panel, "05", Loc.T("Settings.Keys.Title"), Loc.T("Settings.Keys.Desc"));
            panel.Children.Add(Row(Ui.Check(Loc.T("Settings.Keys.ShowHide"), s.ShowHideHotkey, v => { s.ShowHideHotkey = v; Apply(); })));
            panel.Children.Add(Row(Ui.Check(Loc.T("Settings.Keys.Quick"), s.QuickNoteHotkey, v => { s.QuickNoteHotkey = v; Apply(); })));
            panel.Children.Add(Row(Ui.Check(Loc.T("Settings.Keys.Library"), s.LibraryHotkey, v => { s.LibraryHotkey = v; Apply(); })));
            panel.Children.Add(Row(Ui.Check(Loc.T("Settings.Keys.StartWithWindows"), s.StartWithWindows, v => { s.StartWithWindows = v; Apply(); })));

            // Template
            Section(panel, "06", Loc.T("Settings.Template.Title"), Loc.T("Settings.Template.Desc"));
            var template = Ui.Text(s.Template, multiline: true);
            template.Height = 110;
            template.FontFamily = (FontFamily)Application.Current.FindResource("CodeFont");
            template.FontSize = 13;
            template.LostKeyboardFocus += (o, e) => { if (template.Text != s.Template) { s.Template = template.Text; Apply(); } };
            panel.Children.Add(template);

            // About
            Section(panel, "07", Loc.T("Settings.About.Title"), "");
            panel.Children.Add(new TextBlock { Text = Loc.T("Settings.About.Line", App.Version), Foreground = Ui.R("Ink2"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
            panel.Children.Add(new TextBlock { Text = Loc.T("Settings.About.Community"), Foreground = Ui.R("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
            var links = new WrapPanel();
            var gh = Ui.Button(Loc.T("Settings.About.GitHub"), () => NoteManager.Shell("https://github.com/WastedDesigner/KinetikNotes")); gh.Margin = new Thickness(0, 0, 8, 8);
            var fork = Ui.Button(Loc.T("Settings.About.Fork"), () => NoteManager.Shell("https://github.com/Sn1derhere/KinetikNotes")); fork.Margin = new Thickness(0, 0, 8, 8);
            var data = Ui.Button(Loc.T("Settings.About.SettingsFolder"), () => NoteManager.Shell(App.DataFolder)); data.Margin = new Thickness(0, 0, 8, 8);
            links.Children.Add(gh); links.Children.Add(fork); links.Children.Add(data);
            panel.Children.Add(links);
        }

        static void Section(StackPanel panel, string number, string title, string sub)
        {
            var g = new Grid { Margin = new Thickness(0, 28, 0, 10) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = number, Style = Ui.S("Mono"), Foreground = Ui.R("AccentText"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 0, 0) });
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), Style = Ui.S("Condensed"), FontSize = 20 });
            if (sub.Length > 0) sp.Children.Add(new TextBlock { Text = sub, Foreground = Ui.R("Muted"), FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            Grid.SetColumn(sp, 1);
            g.Children.Add(sp);
            panel.Children.Add(g);
            panel.Children.Add(new Border { Height = 1, Background = Ui.R("Line"), Margin = new Thickness(0, 0, 0, 8) });
        }

        static UIElement Row(UIElement child) => new Border { BorderBrush = Ui.R("Line"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 10, 0, 10), Child = child };

        static UIElement SliderRow(string label, double min, double max, double value, string unit, Action<double> set)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            g.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            var slider = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = 1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.R("AccentText") };
            System.Windows.Automation.AutomationProperties.SetName(slider, label);
            var shown = new TextBlock { Text = value + unit, Style = Ui.S("Mono"), Foreground = Ui.R("Ink"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            slider.ValueChanged += (o, e) => shown.Text = slider.Value + unit;
            // Apply when the drag ends, not on every pixel.
            slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((o, e) => set(slider.Value)));
            slider.PreviewMouseLeftButtonUp += (o, e) => set(slider.Value);
            slider.KeyUp += (o, e) => set(slider.Value);
            Grid.SetColumn(slider, 1); Grid.SetColumn(shown, 2);
            g.Children.Add(slider); g.Children.Add(shown);
            return Row(g);
        }
    }
}
