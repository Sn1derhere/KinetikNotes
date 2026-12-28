using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using KinetikNotes.Core;
using Microsoft.Win32;

namespace KinetikNotes
{
    public partial class App : Application
    {
        public const string Version = "3.2.0-zhcn.1";
        static string? dataOverride;
        public static string DataFolder => dataOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KinetikNotes");
        public static bool SelfTesting { get; private set; }
        public static string SettingsPath => Path.Combine(DataFolder, "settings.json");
        public static string LayoutPath => Path.Combine(DataFolder, "layout.json");

        Mutex? single;
        EventWaitHandle? wake;
        public static NoteManager Manager { get; private set; } = null!;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            bool resumeSelfTest = false, hotkeySelfTest = false;
            if (e.Args.Length >= 2 && e.Args[0] == "--self-test")
            {
                // Developer check: runs a copy against a scratch folder, opens every window, saves screenshots, then quits.
                // Optional third argument picks the UI language (system, zh-CN or en-US), or "--resume" / "--hotkeys" for focused checks.
                SelfTesting = true;
                dataOverride = Path.Combine(e.Args[1], "data");
                var mode = e.Args.Length >= 3 ? e.Args[2] : "";
                resumeSelfTest = mode == "--resume";
                hotkeySelfTest = mode == "--hotkeys" || mode == "--hotkey-messages";
                SelfTest.Prepare(e.Args[1], resumeSelfTest || hotkeySelfTest ? Loc.ChineseSimplified : (mode.Length > 0 ? mode : Loc.SystemDefault), mode == "--hotkey-messages" ? "--hotkeys" : mode);
            }
            single = new Mutex(true, SelfTesting ? "KinetikNotes.v3.SelfTest" : "KinetikNotes.v3.Single", out bool first);
            if (!first)
            {
                // Already running: ask that copy to open its library, then leave.
                try { EventWaitHandle.OpenExisting("KinetikNotes.v3.Wake").Set(); } catch (WaitHandleCannotBeOpenedException) { }
                Shutdown();
                return;
            }
            DispatcherUnhandledException += (s, ex) =>
            {
                Log(ex.Exception);
                if (SelfTesting) { SelfTest.Fail(ex.Exception); ex.Handled = true; return; }
                var logPath = Path.Combine(DataFolder, "error.log");
                MessageBox.Show(Loc.T("App.UnexpectedError", ex.Exception.Message, logPath), "Kinetik Notes", MessageBoxButton.OK, MessageBoxImage.Warning);
                ex.Handled = true;
            };

            bool settingsExisted = File.Exists(SettingsPath);
            var settings = Json.LoadOrNew<AppSettings>(SettingsPath);
            if (!settings.Migrated2x && !SelfTesting) Migrate2x(settings);
            settings.Sanitize();
            Loc.Apply(settings.Language);
            // A brand-new settings file starts with a template in the user's language; existing settings are left alone.
            if (!settingsExisted && settings.Template == "# New note\n\n- [ ] ") settings.Template = Loc.T("Template.Default");
            Themes.Apply(settings.Theme);

            if (string.IsNullOrWhiteSpace(settings.Folder) || !Directory.Exists(settings.Folder))
            {
                var folder = AskForFolder(settings.Folder);
                if (folder == null) { Shutdown(); return; }
                settings.Folder = folder;
            }
            Json.Save(SettingsPath, settings);

            Manager = new NoteManager(settings);
            Manager.Start();

            if (SelfTesting) { if (resumeSelfTest) SelfTest.RunResume(Manager); else if (hotkeySelfTest) SelfTest.RunHotkeys(Manager, e.Args.Length >= 3 && e.Args[2] == "--hotkeys"); else SelfTest.Run(Manager); return; }
            var signal = new EventWaitHandle(false, EventResetMode.AutoReset, "KinetikNotes.v3.Wake");
            wake = signal;
            var waiter = new Thread(() =>
            {
                while (true)
                {
                    try { signal.WaitOne(); } catch (ObjectDisposedException) { return; }
                    Dispatcher.BeginInvoke(new Action(() => Manager.ShowLibrary()));
                }
            }) { IsBackground = true, Name = "Wake" };
            waiter.Start();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try { Manager?.Dispose(); } catch (Exception ex) { Log(ex); }
            wake?.Dispose();
            single?.Dispose();
            base.OnExit(e);
        }

        /// <summary>Picks up the notes folder and options from Kinetik Notes 2.x (HKCU\Software\KinetikNotes).</summary>
        static void Migrate2x(AppSettings s)
        {
            s.Migrated2x = true;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\KinetikNotes"))
                {
                    if (k == null) return;
                    if (string.IsNullOrEmpty(s.Folder) && k.GetValue("Folder") is string f && Directory.Exists(f)) s.Folder = f;
                    if (k.GetValue("Subfolders") is int sub) s.Subfolders = sub != 0;
                    if (k.GetValue("Hotkey") is int hk) s.ShowHideHotkey = hk != 0;
                    if (k.GetValue("QuickCapture") is int qc) s.QuickNoteHotkey = qc != 0;
                    if (k.GetValue("Template") is string t && t.Length > 0) s.Template = t;
                }
            }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static string? AskForFolder(string? current)
        {
            var d = new OpenFolderDialog { Title = Loc.T("App.ChooseFolderTitle"), Multiselect = false };
            if (!string.IsNullOrEmpty(current) && Directory.Exists(current)) d.InitialDirectory = current;
            if (d.ShowDialog() == true) return d.FolderName;
            if (!string.IsNullOrEmpty(current) && Directory.Exists(current)) return current;
            // First run and no folder picked: make one in Documents with a welcome note in the current language.
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Kinetik Notes");
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                SafeFile.CreateNew(folder, Loc.T("Welcome.FileName"), Loc.T("Welcome.Content"));
            }
            return folder;
        }

        public static void Log(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.AppendAllText(Path.Combine(DataFolder, "error.log"), DateTime.Now.ToString("s") + " " + Version + "\n" + ex + "\n\n");
            }
            catch (IOException) { }
        }
    }
}
