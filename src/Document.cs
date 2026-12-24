// Hallow Notes - one open document: the piece table, undo / redo (groups of edits with the carets before and after), the file it
// came from (encoding, line endings, what the disk had), its language and the lexer's per-line state (re-lexed incrementally).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HallowNotes
{
    public class EditOp { public int Pos; public string Removed, Inserted; }
    public class UndoGroup
    {
        public readonly List<EditOp> Ops = new List<EditOp>();
        public object SelBefore, SelAfter;
        public List<int> MarksBefore, MarksAfter;   // v1.4: bookmark tools put the bookmarks back on undo / redo
        public string Merge;   // typing / deleting keep adding to the same group until something else happens
        public DateTime Last;
    }

    public class Document
    {
        public readonly PieceTable Text;
        public string FilePath;
        public int Untitled;                     // "new 1", "new 2"...
        public Enc Encoding = Enc.Utf8;
        public Eol Eol = Eol.CRLF;
        public bool CrOnly;                      // a "\r"-only file: kept as "\n" inside, written back as "\r"
        public int TabSize = 4;
        public bool InsertSpaces = true;
        public Language Lang;
        public readonly LexCache Lex;
        public readonly Folding Folds;           // v1.5: code folding (the folded ranges and the visible-line map)
        public DateTime DiskTime; public long DiskSize;   // what the file had when we last read or wrote it
        public string BackupName;                // file name in the backup folder (unsaved tabs)
        public int BackedUpVersion = -1; public DateTime LastBackup;
        public bool ReadOnly;
        public bool Binary;
        public double LoadMs;
        public const int LargeChars = 20 * 1024 * 1024;   // past this: no highlighting, no wrap, no minimap (like Notepad++)

        readonly Stack<UndoGroup> undo = new Stack<UndoGroup>(), redo = new Stack<UndoGroup>();
        UndoGroup open; int openDepth;
        object savePoint = Clean;   // undo top when last saved (Clean = the empty stack)
        static readonly object Clean = new object(), Never = new object();
        public event Action<ChangeInfo> Changed;
        public event Action DirtyChanged;
        bool wasDirty;

        public Document() : this(new PieceTable()) { }
        public Document(string text) : this(new PieceTable(text)) { }
        public Document(PieceTable t)
        {
            Text = t; Lex = new LexCache(this); Folds = new Folding(this); Lang = Languages.Plain;
            Text.Changed += c => { Lex.OnChange(c); ShiftBookmarks(c); Folds.OnChange(c); var h = Changed; if (h != null) h(c); CheckDirty(); };
        }

        // ---- v1.2: bookmarks (line numbers, sorted; they move with the text when lines are added or removed above them)
        public readonly List<int> Bookmarks = new List<int>();
        public event Action BookmarksChanged;
        void BookmarksDone() { var h = BookmarksChanged; if (h != null) h(); }
        void ShiftBookmarks(ChangeInfo c)
        {
            if (Bookmarks.Count == 0 || (c.LinesInserted == 0 && c.LinesRemoved == 0)) return;
            // lines inserted at the very start of a line push that line (and its bookmark) down
            bool pushed = c.RemovedLen == 0 && c.Line < Text.LineCount && Text.LineStart(c.Line) == c.Pos;
            for (int i = 0; i < Bookmarks.Count; i++)
            {
                int b = Bookmarks[i];
                if (pushed && b == c.Line) { Bookmarks[i] = b + c.LinesInserted; continue; }
                if (b <= c.Line) continue;
                if (b <= c.Line + c.LinesRemoved) Bookmarks[i] = c.Line;   // its line was joined into the edited one
                else Bookmarks[i] = b + c.LinesInserted - c.LinesRemoved;
            }
            FixBookmarks();
        }
        void FixBookmarks()
        {
            int max = Text.LineCount - 1;
            var fixedList = Bookmarks.Where(b => b >= 0 && b <= max).Distinct().OrderBy(b => b).ToList();
            Bookmarks.Clear(); Bookmarks.AddRange(fixedList);
        }
        public bool HasBookmark(int line) { return Bookmarks.BinarySearch(line) >= 0; }
        public bool ToggleBookmark(int line)
        {
            if (line < 0 || line >= Text.LineCount) return false;
            int i = Bookmarks.BinarySearch(line);
            bool on = i < 0;
            if (on) Bookmarks.Insert(~i, line); else Bookmarks.RemoveAt(i);
            BookmarksDone();
            return on;
        }
        public void SetBookmarks(IEnumerable<int> lines) { Bookmarks.Clear(); if (lines != null) Bookmarks.AddRange(lines); FixBookmarks(); BookmarksDone(); }
        public void ClearBookmarks() { if (Bookmarks.Count == 0) return; Bookmarks.Clear(); BookmarksDone(); }
        // the next (or previous) bookmark after line, wrapping around; -1 when there are none
        public int NextBookmark(int line, bool forward)
        {
            if (Bookmarks.Count == 0) return -1;
            if (forward) { foreach (var b in Bookmarks) if (b > line) return b; return Bookmarks[0]; }
            for (int i = Bookmarks.Count - 1; i >= 0; i--) if (Bookmarks[i] < line) return Bookmarks[i];
            return Bookmarks[Bookmarks.Count - 1];
        }

        public string Name
        {
            get { return FilePath != null ? System.IO.Path.GetFileName(FilePath) : "new " + Math.Max(1, Untitled); }
        }
        // v1.3: the words in this document (for word completion), made the first time they're asked for
        WordIndex words;
        public WordIndex Words { get { if (words == null) words = new WordIndex(this); return words; } }
        public bool IsLarge { get { return Text.Length > LargeChars; } }
        public bool Highlight { get { return !IsLarge && Lang != null && Lang.Lexer != null; } }
        public string IndentUnit { get { return InsertSpaces ? new string(' ', TabSize) : "\t"; } }
        public string EolText { get { return CrOnly ? "\n" : Encodings.EolText(Eol); } }

        // ---- dirty
        object Top { get { return undo.Count == 0 ? Clean : undo.Peek(); } }
        public bool IsDirty { get { return Top != savePoint; } }
        public void MarkSaved() { if (undo.Count > 0) undo.Peek().Merge = null; savePoint = Top; CheckDirty(); }
        public void MarkDirty() { savePoint = Never; CheckDirty(); }
        void CheckDirty() { if (open != null) return; bool d = IsDirty; if (d != wasDirty) { wasDirty = d; var h = DirtyChanged; if (h != null) h(); } }

        // ---- edits
        public void BeginGroup(object selBefore, string merge)
        {
            if (openDepth++ > 0) return;
            var top = undo.Count > 0 ? undo.Peek() : null;
            if (merge != null && top != null && top.Merge == merge && redo.Count == 0 && (DateTime.UtcNow - top.Last).TotalSeconds < 4 && top != savePoint) open = top;
            else { open = new UndoGroup { SelBefore = selBefore, Merge = merge }; undo.Push(open); }
            redo.Clear();
        }
        public void EndGroup(object selAfter)
        {
            if (openDepth == 0 || --openDepth > 0) return;
            var g = open; open = null;
            if (g.Ops.Count == 0 && undo.Count > 0 && undo.Peek() == g) undo.Pop();
            else { g.SelAfter = selAfter; g.Last = DateTime.UtcNow; }
            CheckDirty();
        }
        // v1.4: the open group gives these bookmarks back when it's undone / redone
        public void GroupBookmarks(List<int> before, List<int> after) { if (open == null) return; open.MarksBefore = before; open.MarksAfter = after; }
        public void Seal() { if (undo.Count > 0) undo.Peek().Merge = null; }
        public void Replace(int pos, int len, string text)
        {
            if (ReadOnly) return;
            text = text ?? "";
            if (len == 0 && text.Length == 0) return;
            bool own = open == null; if (own) BeginGroup(null, null);
            var op = new EditOp { Pos = pos, Removed = len > 0 ? Text.GetText(pos, len) : "", Inserted = text };
            open.Ops.Add(op);
            Text.Replace(pos, len, text);
            if (own) EndGroup(null);
        }
        public void Insert(int pos, string text) { Replace(pos, 0, text); }
        public void Delete(int pos, int len) { Replace(pos, len, ""); }
        public void SetAllText(string text, object selBefore, object selAfter)
        {
            BeginGroup(selBefore, null); Replace(0, Text.Length, text); EndGroup(selAfter);
        }

        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }
        public int UndoCount { get { return undo.Count; } }
        // v1.6: the edit Ctrl+Z would undo now, to tell later whether it's still the last one (or still there at all)
        public object LastEdit { get { return Top; } }
        public bool HasEdit(object edit) { return undo.Contains(edit as UndoGroup); }
        // returns the carets to put back (or null)
        public object Undo()
        {
            if (undo.Count == 0 || open != null) return null;
            var g = undo.Pop();
            for (int i = g.Ops.Count - 1; i >= 0; i--) { var o = g.Ops[i]; Text.Replace(o.Pos, o.Inserted.Length, o.Removed); }
            if (g.MarksBefore != null) SetBookmarks(g.MarksBefore);
            g.Merge = null; redo.Push(g); CheckDirty();
            return g.SelBefore;
        }
        public object Redo()
        {
            if (redo.Count == 0 || open != null) return null;
            var g = redo.Pop();
            foreach (var o in g.Ops) Text.Replace(o.Pos, o.Removed.Length, o.Inserted);
            if (g.MarksAfter != null) SetBookmarks(g.MarksAfter);
            undo.Push(g); CheckDirty();
            return g.SelAfter;
        }
        public void ClearUndo() { undo.Clear(); redo.Clear(); savePoint = Clean; CheckDirty(); }

        // ---- files
        public static Document Open(string path, Enc? force)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var l = Encodings.Load(path, force);
            var d = new Document(new PieceTable(l.Buffer));
            d.FilePath = System.IO.Path.GetFullPath(path); d.Encoding = l.Encoding; d.Eol = l.Eol; d.CrOnly = l.CrOnly; d.Binary = l.Binary;
            d.Lang = Languages.ForFile(path);
            d.Stamp();
            d.LoadMs = sw.Elapsed.TotalMilliseconds;
            return d;
        }
        public void Stamp()
        {
            try { var fi = new FileInfo(FilePath); fi.Refresh(); DiskTime = fi.LastWriteTimeUtc; DiskSize = fi.Length; } catch { }
        }
        // true when the file on disk is not what we last read or wrote
        public bool ChangedOnDisk()
        {
            if (FilePath == null) return false;
            try
            {
                var fi = new FileInfo(FilePath); if (!fi.Exists) return false;
                return fi.LastWriteTimeUtc != DiskTime || fi.Length != DiskSize;
            }
            catch { return false; }
        }
        public bool MissingOnDisk() { return FilePath != null && !File.Exists(FilePath); }

        public void Reload(Enc? force)
        {
            var l = Encodings.Load(FilePath, force);
            Text.Reset(l.Buffer);
            Encoding = l.Encoding; Eol = l.Eol; CrOnly = l.CrOnly; Binary = l.Binary;
            undo.Clear(); redo.Clear(); savePoint = Clean;
            Lex.Reset(); Folds.Reset(); Stamp(); FixBookmarks();
            var h = Changed; if (h != null) h(new ChangeInfo { Pos = 0, InsertedLen = Text.Length, LinesInserted = Text.LineCount - 1 });
            wasDirty = true; CheckDirty();   // always tells the tab (it's clean now)
        }

        public void Save(string path)
        {
            path = System.IO.Path.GetFullPath(path);
            Paths.CheckWrite(path);
            var snap = Text.Snapshot();
            var dir = System.IO.Path.GetDirectoryName(path);
            var tmp = System.IO.Path.Combine(dir, "." + System.IO.Path.GetFileName(path) + ".hallow-tmp");
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                Encodings.Write(snap, f, Encoding, CrOnly);
            if (File.Exists(path))
            {
                var attr = File.GetAttributes(path);
                if ((attr & FileAttributes.ReadOnly) != 0) { File.Delete(tmp); throw new UnauthorizedAccessException("The file is read-only."); }
                try { File.Replace(tmp, path, null, true); }
                catch (IOException) { File.Copy(tmp, path, true); File.Delete(tmp); }   // a different volume or a file system without Replace
            }
            else File.Move(tmp, path);
            bool renamed = !string.Equals(FilePath, path, StringComparison.OrdinalIgnoreCase);
            FilePath = path;
            if (renamed && (Lang == null || Lang == Languages.Plain)) { Lang = Languages.ForFile(path); Lex.Reset(); }
            Stamp(); MarkSaved();
        }

        // leading tabs vs spaces in the first 2000 lines decide the indent of a file that was just opened
        public void DetectIndent(int defaultSize, bool defaultSpaces)
        {
            TabSize = defaultSize; InsertSpaces = defaultSpaces;
            int tabs = 0, spaces = 0; var widths = new int[9];
            int n = Math.Min(Text.LineCount, 2000);
            for (int i = 0; i < n; i++)
            {
                int s = Text.LineStart(i); char c = Text.CharAt(s);
                if (c == '\t') tabs++;
                else if (c == ' ')
                {
                    int k = 0; while (k < 16 && Text.CharAt(s + k) == ' ') k++;
                    if (Text.CharAt(s + k) == '\t' || s + k >= Text.Length) continue;
                    spaces++; if (k % 4 == 0) widths[4]++; else if (k % 2 == 0) widths[2]++;
                }
            }
            if (tabs == 0 && spaces == 0) return;
            InsertSpaces = spaces >= tabs;
            if (InsertSpaces) TabSize = widths[2] > widths[4] * 2 ? 2 : 4;
        }

        // rewrites every line break as the given one (one undo step)
        public void ConvertEol(Eol to, object sel)
        {
            if (CrOnly) { CrOnly = false; }
            var s = Text.GetText();
            var norm = s.Replace("\r\n", "\n").Replace('\r', '\n');
            string res = to == Eol.CRLF ? norm.Replace("\n", "\r\n") : to == Eol.CR ? norm.Replace('\n', '\r') : norm;
            Eol = to;
            if (to == Eol.CR) { CrOnly = true; res = norm; }
            if (res != s) SetAllText(res, sel, sel); else MarkDirty();
        }
    }
}
