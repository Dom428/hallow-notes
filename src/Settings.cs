// Hallow Notes settings: %APPDATA%\HallowNotes\settings.json (look, editor choices, recent files), session.json (the open tabs),
// status.json (counts only), crashes\. Unsaved text is kept in %LOCALAPPDATA%\HallowNotes\backup (one file per unsaved tab, like
// Notepad++), so closing the app never loses it. Nothing here is ever sent anywhere.
// Developer tests: HALLOW_NOTES_TESTDIR = the data folder (backups go to <test dir>\backup); then there is no update check, the
// pipe and mutex are the test copy's own, and the app never writes anywhere else.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace HallowNotes
{
    public static class Paths
    {
        static string Env(string n) { var v = Environment.GetEnvironmentVariable(n); return string.IsNullOrWhiteSpace(v) ? null : v.Trim(); }
        public static string TestDir { get { return Env("HALLOW_NOTES_TESTDIR"); } }
        public static bool TestMode { get { return TestDir != null; } }
        public static string Dir { get { return TestDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HallowNotes"); } }
        public static string Backup { get { return TestMode ? Path.Combine(TestDir, "backup") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HallowNotes", "backup"); } }
        public static string Session { get { return Path.Combine(Dir, "session.json"); } }
        // Hallow Find's index (read only): %LOCALAPPDATA%\HallowFind\index.bin; tests: <test dir>\HallowFind\index.bin
        public static string FindIndex
        {
            get
            {
                if (TestMode) return Path.Combine(TestDir, "HallowFind", "index.bin");
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HallowFind", "index.bin");
            }
        }
        // true when path is the test folder or inside it (test mode writes nowhere else)
        public static bool InTestDir(string path)
        {
            if (!TestMode || string.IsNullOrEmpty(path)) return false;
            try
            {
                var t = Path.GetFullPath(TestDir).TrimEnd('\\') + "\\"; var p = Path.GetFullPath(path).TrimEnd('\\') + "\\";
                return p.StartsWith(t, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
        // every write the app makes goes through this: in test mode, anything outside the test folder is refused
        public static void CheckWrite(string path)
        {
            if (TestMode && !InTestDir(path)) throw new UnauthorizedAccessException("Test mode: refusing to write outside the test folder");
        }
        public static void AtomicWrite(string path, byte[] data)
        {
            CheckWrite(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, data);
            for (int i = 0; ; i++)
            {
                try { if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path); break; }
                catch { if (i >= 5) throw; System.Threading.Thread.Sleep(40); }
            }
        }
    }

    public static class Json
    {
        public static T Load<T>(string path) where T : class
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(f);
            }
            catch { return null; }
        }
        public static byte[] Bytes<T>(T o)
        {
            using (var ms = new MemoryStream()) { new DataContractJsonSerializer(typeof(T)).WriteObject(ms, o); return ms.ToArray(); }
        }
        public static void Save<T>(string path, T o) { Paths.AtomicWrite(path, Bytes(o)); }
    }

    [DataContract]
    public class NotesSettings
    {
        public static bool Frozen;   // --snap: never saved
        [DataMember] public string Look = "follow";
        [DataMember] public bool UseHallowAccent = true;
        [DataMember] public string FontFamily = "";       // "" = Cascadia Mono when installed, else Consolas
        [DataMember] public double FontSize = 13;
        [DataMember] public int TabSize = 4;
        [DataMember] public bool InsertSpaces = true;
        [DataMember] public bool DetectIndent = true;
        [DataMember] public bool WordWrap;
        [DataMember] public bool ShowWhitespace;
        [DataMember] public bool ShowEol;
        [DataMember] public bool LineNumbers = true;
        [DataMember] public bool HighlightLine = true;
        [DataMember] public bool Minimap;
        [DataMember] public bool RestoreSession = true;
        [DataMember] public int BackupSeconds = 7;
        [DataMember] public bool CheckUpdates = true;
        [DataMember] public string LastUpdateCheck = "";
        [DataMember] public string NewEol = "CRLF";
        [DataMember] public string NewEncoding = "UTF-8";
        [DataMember] public List<string> Recent = new List<string>();
        [DataMember] public string LastFindFolder = "";
        [DataMember] public string LastFindMask = "*.*";
        [DataMember] public string LastCrashShown = "";
        [DataMember] public double Zoom = 1.0;
        [DataMember] public List<SavedMacro> Macros = new List<SavedMacro>();   // v1.2: named macros
        [DataMember] public bool CtrlDNext;                                     // v1.2: Ctrl+D selects the next match (VS Code) instead of duplicating
        [DataMember] public bool SuggestWords = true;                           // v1.3: the word list pops up after 3 letters (Ctrl+Space either way)
        [DataMember] public bool PrintLineNumbers = true, PrintHeader = true, PrintColour = true;   // v1.4: printing
        [DataMember] public bool Folding = true;                                // v1.5: code folding (fold markers in the gutter)
        [OnDeserializing] void D(StreamingContext c) { Folding = true; SuggestWords = true; PrintLineNumbers = true; PrintHeader = true; PrintColour = true; Look = "follow"; UseHallowAccent = true; FontFamily = ""; FontSize = 13; TabSize = 4; InsertSpaces = true; DetectIndent = true; LineNumbers = true; HighlightLine = true; RestoreSession = true; BackupSeconds = 7; CheckUpdates = true; NewEol = "CRLF"; NewEncoding = "UTF-8"; Recent = new List<string>(); LastFindMask = "*.*"; Zoom = 1.0; Macros = new List<SavedMacro>(); }

        public static string FilePath { get { return Path.Combine(Paths.Dir, "settings.json"); } }
        public static NotesSettings Load() { var s = Json.Load<NotesSettings>(FilePath) ?? new NotesSettings(); s.Fix(); return s; }
        public void Fix()
        {
            if (Recent == null) Recent = new List<string>();
            if (Macros == null) Macros = new List<SavedMacro>();
            Macros.RemoveAll(m => m == null || string.IsNullOrWhiteSpace(m.Name));
            foreach (var m in Macros) if (m.Steps == null) m.Steps = new List<SavedStep>();
            Look = HallowNotes.Look.Normalize(Look);
            if (FontSize < 6 || FontSize > 48) FontSize = 13;
            if (TabSize < 1 || TabSize > 16) TabSize = 4;
            if (BackupSeconds < 2 || BackupSeconds > 600) BackupSeconds = 7;
            if (Zoom < 0.5 || Zoom > 4) Zoom = 1.0;
            if (NewEol != "LF" && NewEol != "CRLF") NewEol = "CRLF";
        }
        public void Save() { if (Frozen) return; try { Json.Save(FilePath, this); } catch { } }
        public void AddRecent(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            Recent.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            Recent.Insert(0, path);
            if (Recent.Count > 15) Recent.RemoveRange(15, Recent.Count - 15);
        }
    }

    // v1.2: a named macro kept in settings.json (what was typed and which editing keys were pressed)
    [DataContract]
    public class SavedMacro
    {
        [DataMember] public string Name;
        [DataMember] public List<SavedStep> Steps = new List<SavedStep>();
        [DataMember] public string Saved = "";
        [OnDeserializing] void D(StreamingContext c) { Steps = new List<SavedStep>(); Saved = ""; }
    }
    [DataContract]
    public class SavedStep
    {
        [DataMember] public string Text;   // typed text, or null for a key
        [DataMember] public int Key, Mods;
    }

    // one tab in session.json (the text of an unsaved tab is in the backup folder, never in this file)
    [DataContract]
    public class TabSession
    {
        [DataMember] public string Path;          // null = an untitled tab
        [DataMember] public string Backup;        // file name in the backup folder when the tab had unsaved changes
        [DataMember] public int Untitled;
        [DataMember] public string Encoding, Eol, Lang;
        [DataMember] public int Caret, Anchor, Top;
        [DataMember] public int TabSize;
        [DataMember] public bool InsertSpaces, Dirty;
        [DataMember] public long DiskTicks, DiskSize;   // what the file on disk was when the tab last read or saved it
        [DataMember] public double ScrollX;             // v1.2: horizontal scroll
        [DataMember] public List<int> Bookmarks;        // v1.2: bookmarked lines (null in older sessions)
        [DataMember] public List<int> Folds;            // v1.5: folded lines (the first line of each folded range; null = none)
        [DataMember] public int Window;                 // v1.5: 1 = the tab was in the second window
    }
    [DataContract]
    public class SessionData
    {
        [DataMember] public List<TabSession> Tabs = new List<TabSession>();
        [DataMember] public int Active;
        [DataMember] public double Left = double.NaN, Top = double.NaN, Width = 1180, Height = 760;
        [DataMember] public bool Maximized, Split;
        [DataMember] public double[] Window2;   // v1.5: the second window (left, top, width, height), null when there was none
        [OnDeserializing] void D(StreamingContext c) { Tabs = new List<TabSession>(); Left = Top = double.NaN; Width = 1180; Height = 760; }
        public static SessionData Load() { return Json.Load<SessionData>(Paths.Session); }
        public void Save() { if (NotesSettings.Frozen) return; Json.Save(Paths.Session, this); }
    }
}
