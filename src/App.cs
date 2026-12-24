// Hallow Notes - a Notepad++-style text and code editor for Windows 11. Part of the Hallow family: one process (the first
// HallowNotes.exe) owns the window and answers the family pipe ("HallowFamily.Notes.<user>"); starting it again hands the files to
// that process. status.json (counts only), theme.json light / dark + accent, crash reports on this PC (paths scrubbed), updates from
// GitHub that ask first, --snap for developer screenshots. A normal window, no tray icon.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Hallow Notes")]
[assembly: AssemblyProduct("Hallow Notes")]
[assembly: AssemblyCompany("Hallow")]
[assembly: AssemblyDescription("A fast text and code editor: tabs, highlighting, multiple carets, find in files, compare")]
[assembly: AssemblyVersion("1.6.0.0")]
[assembly: AssemblyFileVersion("1.6.0.0")]

namespace HallowNotes
{
    public static class Program
    {
        public const string Version = "1.6";
        [STAThread]
        public static int Main(string[] args)
        {
            int ci = Array.IndexOf(args, "--cmd");
            if (ci >= 0) return Family.RunCmd(ci + 1 < args.Length ? string.Join(" ", args.Skip(ci + 1)) : "");
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Crash.Write(e.ExceptionObject as Exception, "app"); EmergencyBackup(); Environment.Exit(1); };
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) => { Crash.Write(e.Exception, "background task"); e.SetObserved(); };
            int si = Array.IndexOf(args, "--snap");
            if (si >= 0 && si + 1 < args.Length)
            {
                Snap.On = true; NotesSettings.Frozen = true;
                var sa = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Snaps.Only14 = args.Contains("--only14");   // v1.4: just the 1.4 pictures
                Snaps.Only15 = args.Contains("--only15");   // v1.5: just the 1.5 pictures
                Snaps.Only16 = args.Contains("--only16");   // v1.6: just the 1.6 pictures
                Snaps.All(sa, args[si + 1]); return 0;
            }
            var files = FileArgs(args);
            var s0 = NotesSettings.Load();
            Accent.Hex = Accent.Pick(s0.UseHallowAccent);
            Look.IsLight = Look.Resolve(s0.Look, Accent.FilePath);
            var leaf = Paths.TestMode ? ".Test" + (Paths.TestDir.ToLowerInvariant().GetHashCode() & 0x7FFFFFFF) : "";
            bool created;
            var mutex = new Mutex(true, @"Local\HallowNotes" + leaf, out created);
            if (!created)
            {
                // the running copy opens the files (if it's busy we keep asking for a few seconds)
                var lines = files.Count == 0 ? new List<string> { "open" } : files.Select(f => "open " + f).ToList();
                foreach (var line in lines)
                {
                    string r = null;
                    for (int i = 0; i < 12 && r == null; i++) { r = Family.Send("Notes", line, 5000); if (r == null) Thread.Sleep(250); }
                    if (r == null) return 2;
                }
                return 0;
            }
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; LoadTheme(app);
            app.DispatcherUnhandledException += (s, e) => { Crash.Write(e.Exception, "window"); EmergencyBackup(); e.Handled = true; Environment.Exit(1); };
            var w = new MainWindow(s0, false);
            w.Start(files);
            app.Run();
            GC.KeepAlive(mutex);
            return 0;
        }
        static void EmergencyBackup() { try { var w = MainWindow.Current; if (w != null) w.BackupNow(true); } catch { } }

        // the files on the command line: "a.txt", "a.txt:120", "a.txt:120:5", "-n120 a.txt" (Notepad++'s form)
        public static List<string> FileArgs(string[] args)
        {
            var res = new List<string>(); int nLine = 0;
            foreach (var a in args)
            {
                if (a.StartsWith("--")) continue;
                if (Regex.IsMatch(a, @"^-n\d+$")) { nLine = int.Parse(a.Substring(2)); continue; }
                if (a.StartsWith("-") && a.Length > 1 && !File.Exists(a)) continue;
                string path; int line, col; ParseFileArg(a.Trim('"'), out path, out line, out col);
                try { path = Path.GetFullPath(path); } catch { }
                if (line == 0 && nLine > 0) line = nLine;
                res.Add(line > 0 ? path + ":" + line + (col > 0 ? ":" + col : "") : path);
            }
            return res;
        }
        public static void ParseFileArg(string a, out string path, out int line, out int col)
        {
            path = a; line = 0; col = 0;
            if (string.IsNullOrEmpty(a) || File.Exists(a)) return;
            var m = Regex.Match(a, @"^(.+?):(\d+)(?::(\d+))?$");
            if (m.Success && m.Groups[1].Value.Length > 1)
            {
                path = m.Groups[1].Value; line = int.Parse(m.Groups[2].Value);
                if (m.Groups[3].Success) col = int.Parse(m.Groups[3].Value);
            }
        }

        public static void LoadTheme(Application app)
        {
            string xaml; using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("HallowNotes.Theme.xaml")) using (var r = new StreamReader(s)) xaml = r.ReadToEnd();
            xaml = xaml.Replace(";assembly=HallowNotes\"", ";assembly=" + Assembly.GetExecutingAssembly().GetName().Name + "\"");   // the tests' exe has its own name
            using (var m = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(Accent.Themed(xaml))))
            {
                var d = (ResourceDictionary)XamlReader.Load(m);
                var fill = (Color)ColorConverter.ConvertFromString(Accent.FillHex); var line = (Color)ColorConverter.ConvertFromString(Accent.TextHex);
                d["SelBg"] = Frozen(Color.FromArgb((byte)(Look.IsLight ? 0x38 : 0x40), fill.R, fill.G, fill.B));
                d["SelLine"] = Frozen(Color.FromArgb(0xB0, line.R, line.G, line.B));
                d["HoverBg"] = Frozen(Look.IsLight ? Color.FromArgb(0x0E, 0, 0, 0) : Color.FromArgb(0x10, 255, 255, 255));
                d["AccentText"] = Frozen(line);
                app.Resources.MergedDictionaries.Clear(); app.Resources.MergedDictionaries.Add(d);
            }
            EdColors.Build();
        }
        static SolidColorBrush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        static ImageSource icon;
        public static ImageSource AppIcon()
        {
            if (icon != null) return icon;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("HallowNotes.hallow.ico"))
            {
                if (s == null) return null;
                var d = new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                icon = d.Frames.OrderByDescending(f => f.PixelWidth).First(); icon.Freeze(); return icon;
            }
        }
        public static string ExePath { get { return Snap.On ? @"C:\Users\you\AppData\Local\Programs\Hallow Notes\HallowNotes.exe" : Assembly.GetExecutingAssembly().Location; } }
    }
}
