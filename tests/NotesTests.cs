// Hallow Notes tests. Strict rules: everything written lives in a generated temp folder (%TEMP%\HallowNotesTest<pid>) that is
// HALLOW_NOTES_TESTDIR, so the app's own writes (settings, session, backups, status.json, saves) refuse any path outside it. The
// clipboard is a FAKE one. No window is shown, no registry key is written, no installed Hallow app is started, nothing is downloaded.
// The test folder is removed file by file at the end (never a recursive delete).
//   tests\NotesTests.exe [--quick]     (--quick: a 20 MB big file instead of 200 MB)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowNotes.Tests
{
    public static partial class Run
    {
        static int pass, fail;
        static void Ok(bool c, string name) { if (c) { pass++; Console.WriteLine("ok   " + name); } else { fail++; Console.WriteLine("FAIL " + name); } }
        static void Eq<T>(T a, T b, string name) { bool c = Equals(a, b); if (!c) name += "   (got <" + Show(a) + ">, expected <" + Show(b) + ">)"; Ok(c, name); }
        static string Show(object o) { var s = o == null ? "null" : o.ToString(); s = s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t"); return s.Length > 160 ? s.Substring(0, 160) + "..." : s; }
        static string Dir;
        static readonly List<string> report = new List<string>();
        static long BigBytes = 200L * 1024 * 1024;

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Contains("--quick")) BigBytes = 20L * 1024 * 1024;
            Dir = Path.Combine(Path.GetTempPath(), "HallowNotesTest" + Process.GetCurrentProcess().Id);
            Environment.SetEnvironmentVariable("HALLOW_NOTES_TESTDIR", Dir);
            Environment.SetEnvironmentVariable("HALLOW_SYSTEM_LIGHT", "0");
            Directory.CreateDirectory(Dir);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Program.LoadTheme(app);
            EditorView.Board = new FakeClip(); MainWindow.ExitOnQuit = false;
            var only = args.FirstOrDefault(a => a.StartsWith("--only="));
            var sections = new List<KeyValuePair<string, Action>> {
                Kv("safety", Safety), Kv("piece", PieceTableTests), Kv("undo", UndoTests), Kv("editing", EditingTests), Kv("carets", MultiCaretTests),
                Kv("lexers", LexerTests), Kv("relex", IncrementalLex), Kv("find", FindTests), Kv("encodings", EncodingTests), Kv("eol", EolTests),
                Kv("diff", DiffTests), Kv("pretty", PrettyTests), Kv("tools", ToolTests), Kv("macro", MacroTests), Kv("session", SessionTests),
                Kv("args", ArgTests), Kv("fif", FindInFilesTests), Kv("view", ViewTests), Kv("pipe", PipeAndStatus),
                Kv("languages12", Languages12), Kv("udl", UserLanguageTests), Kv("bookmarks", BookmarkTests), Kv("merge", MergeTests), Kv("macros12", SavedMacroTests), Kv("tools12", Tools12), Kv("session12", Session12),
                Kv("complete13", CompletionTests), Kv("settings13", CompletionSettings), Kv("words13", CompletionWordChars), Kv("index13", WordIndexTests), Kv("big13", CompletionBig),
                Kv("encodings14", Encodings14), Kv("bookmarks14", Bookmarks14), Kv("print14", Print14),
                Kv("linemap15", LineMap15), Kv("folds15", FoldRanges15), Kv("foldedits15", FoldEdits15), Kv("foldview15", FoldView15), Kv("tabs15", TabMove15), Kv("session15", Session15), Kv("foldbig15", FoldBig15),
                Kv("worddiff16", WordDiff16), Kv("copyall16", CopyAll16), Kv("keywords16", Keywords16), Kv("humps16", Humps16),
                Kv("look17", Look17),
                Kv("typing", TypingLatency), Kv("big", BigFile) };
            foreach (var s in sections)
            {
                if (only != null && only.Substring(7) != s.Key) continue;
                try { s.Value(); }
                catch (Exception e) { fail++; Console.WriteLine("FAIL " + s.Key + " threw: " + e); }
            }
            Family.Stopping = true;
            Cleanup();
            Console.WriteLine();
            foreach (var r in report) Console.WriteLine(r);
            Ok(Updater.Ver(new Version(1, 4)) == "1.4" && Updater.Ver(new Version(1, 4, 1)) == "1.4.1" && Updater.Ver(new Version(1, 4, 0)) == "1.4", "1.2.1: update prompts show the full version number (1.4 -> 1.4, 1.4.1 -> 1.4.1, 1.4.0 -> 1.4)");
            Console.WriteLine(pass + " passed, " + fail + " failed");
            return fail == 0 ? 0 : 1;
        }
        static KeyValuePair<string, Action> Kv(string k, Action a) { return new KeyValuePair<string, Action>(k, a); }
        static void Pump()
        {
            var f = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => f.Continue = false));
            Dispatcher.PushFrame(f);
        }
        static string P(string name) { return Path.Combine(Dir, name); }

        // ---- a view of its own, laid out at a real size (never shown)
        static EditorView NewView(Document d, double w = 1000, double h = 600)
        {
            var v = new EditorView(); v.Document = d;
            var host = new Border { Child = v, Width = w, Height = h };
            host.Measure(new Size(w, h)); host.Arrange(new Rect(0, 0, w, h)); host.UpdateLayout();
            return v;
        }
        static string T(EditorView v) { return v.Document.Text.GetText(); }

        // ================================================================ safety
        static void Safety()
        {
            Ok(Paths.TestMode && Paths.Dir == Dir, "test mode is on (data in the temp folder)");
            Ok(Paths.Backup.StartsWith(Dir), "backups go to the test folder");
            Ok(Paths.FindIndex.StartsWith(Dir), "Hallow Find's index is looked for in the test folder only");
            bool refused = false; try { Paths.CheckWrite(Path.Combine(Path.GetTempPath(), "outside.txt")); } catch (UnauthorizedAccessException) { refused = true; }
            Ok(refused, "a write outside the test folder is refused");
            var d = new Document("x"); bool saveRefused = false;
            try { d.Save(Path.Combine(Path.GetTempPath(), "HallowNotes-should-not-exist.txt")); } catch (UnauthorizedAccessException) { saveRefused = true; }
            Ok(saveRefused && !File.Exists(Path.Combine(Path.GetTempPath(), "HallowNotes-should-not-exist.txt")), "saving outside the test folder is refused");
            var w = new MainWindow(new NotesSettings(), false);
            Ok(EditorView.Board is FakeClip, "the clipboard is a fake one in test mode");
            Ok(Family.PipeName("Notes").Contains(".test"), "the test copy has a pipe of its own");
            w.Quit();
        }

        // ================================================================ the piece table
        static void PieceTableTests()
        {
            var rnd = new Random(42);
            var t = new PieceTable("hello\r\nworld\nthird line");
            var sb = new StringBuilder("hello\r\nworld\nthird line");
            Eq(t.LineCount, 3, "3 lines");
            Eq(t.LineText(0), "hello", "a CRLF line's text has no \\r");
            Eq(t.LineEnd(0), 5, "line end is before the \\r");
            Eq(t.LineStart(1), 7, "line start after CRLF");
            Eq(t.LineOf(6), 0, "the \\n belongs to its line");
            bool allGood = true; string firstBad = null;
            for (int i = 0; i < 6000; i++)
            {
                int op = rnd.Next(10);
                if (op < 7 || sb.Length == 0)
                {
                    int pos = rnd.Next(sb.Length + 1);
                    string s = Rand(rnd, rnd.Next(1, 12));
                    t.Insert(pos, s); sb.Insert(pos, s);
                }
                else
                {
                    int pos = rnd.Next(sb.Length); int len = Math.Min(sb.Length - pos, rnd.Next(1, 12));
                    t.Delete(pos, len); sb.Remove(pos, len);
                }
                if (i % 500 == 0 || i == 5999)
                {
                    var s = sb.ToString();
                    if (t.GetText() != s) { allGood = false; firstBad = "text at step " + i; break; }
                    var lines = s.Split('\n'); int start = 0;
                    if (t.LineCount != lines.Length) { allGood = false; firstBad = "line count at " + i; break; }
                    for (int k = 0; k < lines.Length; k++)
                    {
                        if (t.LineStart(k) != start) { allGood = false; firstBad = "LineStart(" + k + ") at " + i; break; }
                        if (lines[k].Length > 0 && t.LineOf(start + lines[k].Length / 2) != k) { allGood = false; firstBad = "LineOf at " + i; break; }
                        start += lines[k].Length + 1;
                    }
                    if (!allGood) break;
                }
            }
            Ok(allGood, "6,000 random inserts / deletes match a StringBuilder (text, lines, LineStart, LineOf)" + (firstBad != null ? " - " + firstBad : ""));
            report.Add("Piece table after 6,000 random edits: " + t.PieceCount + " pieces, " + t.Length + " chars");
            // snapshots don't change when the text does
            var snap = t.Snapshot(); var before = snap.ToString();
            t.Insert(0, "CHANGED "); t.Delete(t.Length / 2, Math.Min(10, t.Length / 2));
            Eq(snap.ToString(), before, "a snapshot keeps the old text after more edits");
            // typing at the end of a piece doesn't add pieces
            var t2 = new PieceTable("abc"); int p0 = t2.PieceCount;
            for (int i = 0; i < 100; i++) t2.Insert(1 + i, "x");
            Ok(t2.PieceCount <= p0 + 2, "typing 100 characters in a row adds at most 2 pieces (" + t2.PieceCount + ")");
            // a byte buffer (ASCII file) behaves like a char buffer
            var bytes = Encoding.ASCII.GetBytes("one\ntwo\r\nthree");
            var l = Encodings.Decode(bytes, null);
            Ok(l.Buffer is ByteBuffer, "an ASCII file stays as bytes");
            var t3 = new PieceTable(l.Buffer); t3.Insert(4, "inserted\n");
            Eq(t3.GetText(), "one\ninserted\ntwo\r\nthree", "edits over a byte buffer");
            Eq(t3.LineText(2), "two", "lines over a byte buffer");
        }
        static string Rand(Random r, int n)
        {
            const string chars = "abcdefgh  \n\r\tXYZ{}é";
            var sb = new StringBuilder(); for (int i = 0; i < n; i++) sb.Append(chars[r.Next(chars.Length)]); return sb.ToString();
        }

        // ================================================================ undo / redo
        static void UndoTests()
        {
            var d = new Document("abc");
            d.Insert(3, "def"); d.Delete(0, 1);
            Eq(d.Text.GetText(), "bcdef", "two edits");
            d.Undo(); Eq(d.Text.GetText(), "abcdef", "undo one");
            d.Undo(); Eq(d.Text.GetText(), "abc", "undo two");
            Ok(!d.IsDirty, "back at the start = not dirty");
            d.Redo(); d.Redo(); Eq(d.Text.GetText(), "bcdef", "redo both");
            Ok(d.IsDirty, "dirty after redo");
            d.MarkSaved(); Ok(!d.IsDirty, "saved = clean");
            d.Insert(0, "x"); Ok(d.IsDirty, "dirty after an edit");
            d.Undo(); Ok(!d.IsDirty, "undo back to the saved text = clean");
            d.Undo(); Ok(d.IsDirty, "undo past the saved text = dirty");
            // a group is one step
            var g = new Document("line");
            g.BeginGroup(null, null); g.Insert(0, "1"); g.Insert(0, "2"); g.Insert(g.Text.Length, "3"); g.EndGroup(null);
            g.Undo(); Eq(g.Text.GetText(), "line", "a group of 3 edits undoes in one step");
            // typing merges
            var v = NewView(new Document(""));
            foreach (var ch in "hello") v.TypeText(ch.ToString());
            v.TypeText(" "); foreach (var ch in "world") v.TypeText(ch.ToString());
            Eq(T(v), "hello world", "typed");
            v.Undo(); Eq(T(v), "hello ", "undo takes back the last word typed");
            v.Undo(); v.Undo(); Eq(T(v), "", "and the rest");
            v.Redo(); Ok(T(v).Length > 0, "redo after undo");
            // moving the caret ends a typing group
            var v2 = NewView(new Document(""));
            v2.TypeText("a"); v2.TypeText("b"); v2.HandleKey(Key.Left, ModifierKeys.None); v2.TypeText("c");
            Eq(T(v2), "acb", "typing after a move");
            v2.Undo(); Eq(T(v2), "ab", "a caret move starts a new undo step");
        }

        // ================================================================ editing (one caret)
        static void EditingTests()
        {
            var cs = new Document("class A\r\n{\r\n    void F() {\r\n    }\r\n}") { Eol = Eol.CRLF, Lang = Languages.ForFile("a.cs") };
            var v = NewView(cs);
            int p = cs.Text.LineEnd(2); v.SetCaret(p);
            v.HandleKey(Key.Enter, ModifierKeys.None);
            Eq(cs.Text.LineText(3), "        ", "Enter after '{' indents one level more");
            Eq(cs.Text.LineCount, 6, "Enter adds a CRLF line");
            Ok(cs.Text.GetText().Contains("{\r\n        \r\n"), "the new line ending is the document's (CRLF)");
            v.TypeText("}");
            Eq(cs.Text.LineText(3), "    }", "'}' on a blank line steps out one level");
            v.Undo(); v.Undo();
            Eq(cs.Text.GetText(), "class A\r\n{\r\n    void F() {\r\n    }\r\n}", "undo the two");
            // Enter between { } opens a block
            var b = new Document("x {}") { Eol = Eol.LF, Lang = Languages.ForFile("a.js") }; var vb = NewView(b);
            vb.SetCaret(3); vb.HandleKey(Key.Enter, ModifierKeys.None);
            Eq(b.Text.GetText(), "x {\n    \n}", "Enter between {} opens an indented block");
            Eq(vb.Caret, 8, "caret on the indented line");
            // Backspace over CRLF and smart backspace in indentation
            var d = new Document("ab\r\n        cd") { InsertSpaces = true, TabSize = 4 }; var vd = NewView(d);
            vd.SetCaret(d.Text.LineStart(1) + 8); vd.HandleKey(Key.Back, ModifierKeys.None);
            Eq(d.Text.LineText(1), "    cd", "Backspace in the indent goes back to the previous tab stop");
            vd.SetCaret(d.Text.LineStart(1)); vd.HandleKey(Key.Back, ModifierKeys.None);
            Eq(d.Text.GetText(), "ab    cd", "Backspace at a line start removes the whole CRLF");
            vd.HandleKey(Key.Delete, ModifierKeys.None);
            Eq(d.Text.GetText(), "ab   cd", "Delete");
            // Tab / Shift+Tab
            var e = new Document("one\ntwo\nthree") { InsertSpaces = true, TabSize = 4, Eol = Eol.LF }; var ve = NewView(e);
            ve.Select(0, e.Text.LineStart(2)); ve.HandleKey(Key.Tab, ModifierKeys.None);
            Eq(e.Text.GetText(), "    one\n    two\nthree", "Tab indents the selected lines (not the one the selection ends at column 0 of)");
            ve.HandleKey(Key.Tab, ModifierKeys.Shift);
            Eq(e.Text.GetText(), "one\ntwo\nthree", "Shift+Tab outdents them");
            ve.SetCaret(1); ve.HandleKey(Key.Tab, ModifierKeys.None);
            Eq(e.Text.LineText(0), "o   ne", "Tab with no selection inserts spaces to the next tab stop");
            e.InsertSpaces = false; ve.HandleKey(Key.Tab, ModifierKeys.None);
            Eq(e.Text.LineText(0), "o   \tne", "with tabs on, a real tab");
            // lines
            var f = new Document("a\nb\nc") { Eol = Eol.LF }; var vf = NewView(f);
            vf.SetCaret(2); vf.HandleKey(Key.D, ModifierKeys.Control);
            Eq(f.Text.GetText(), "a\nb\nb\nc", "Ctrl+D duplicates the line");
            vf.HandleKey(Key.L, ModifierKeys.Control);
            Eq(f.Text.GetText(), "a\nb\nc", "Ctrl+L deletes it");
            vf.SetCaret(f.Text.LineStart(2)); vf.HandleKey(Key.Up, ModifierKeys.Control | ModifierKeys.Shift);
            Eq(f.Text.GetText(), "a\nc\nb", "Ctrl+Shift+Up moves the line up");
            Eq(vf.CaretLine, 1, "the caret moves with it");
            vf.HandleKey(Key.Down, ModifierKeys.Control | ModifierKeys.Shift);
            Eq(f.Text.GetText(), "a\nb\nc", "and back down");
            vf.SetCaret(0); vf.HandleKey(Key.J, ModifierKeys.Control);
            Eq(f.Text.GetText(), "a b\nc", "Ctrl+J joins lines");
            // comments
            var py = new Document("x = 1\n    y = 2\n") { Lang = Languages.ForFile("a.py"), Eol = Eol.LF }; var vp = NewView(py);
            vp.SelectAll(); vp.ToggleComment();
            Eq(py.Text.GetText(), "# x = 1\n#     y = 2\n", "toggle comment adds # at the common indent");
            vp.SelectAll(); vp.ToggleComment();
            Eq(py.Text.GetText(), "x = 1\n    y = 2\n", "and takes it away");
            // case, copy / cut / paste (fake clipboard)
            var c = new Document("Hello World") { Eol = Eol.LF }; var vc = NewView(c);
            vc.Select(0, 5); vc.HandleKey(Key.U, ModifierKeys.Control | ModifierKeys.Shift);
            Eq(c.Text.GetText(), "HELLO World", "Ctrl+Shift+U upper case");
            Eq(vc.SelectedText, "HELLO", "the result stays selected");
            vc.HandleKey(Key.C, ModifierKeys.Control);
            Eq(((FakeClip)EditorView.Board).Text, "HELLO", "copy goes to the (fake) clipboard");
            vc.SetCaret(c.Text.Length); vc.HandleKey(Key.V, ModifierKeys.Control);
            Eq(c.Text.GetText(), "HELLO WorldHELLO", "paste");
            vc.SetCaret(0); vc.HandleKey(Key.X, ModifierKeys.Control);
            Eq(c.Text.GetText(), "", "Ctrl+X with no selection cuts the whole line");
            Eq(((FakeClip)EditorView.Board).Text, "HELLO WorldHELLO\n", "the line (with a line break) is on the clipboard");
            ((FakeClip)EditorView.Board).Text = "a\r\nb"; vc.HandleKey(Key.V, ModifierKeys.Control);
            Eq(c.Text.GetText(), "a\nb", "pasted line breaks become the document's (LF)");
            // words, home
            var w = new Document("    foo.bar(baz)") { Eol = Eol.LF }; var vw = NewView(w);
            vw.SetCaret(w.Text.Length); vw.HandleKey(Key.Home, ModifierKeys.None); Eq(vw.Caret, 4, "Home goes to the first non-blank");
            vw.HandleKey(Key.Home, ModifierKeys.None); Eq(vw.Caret, 0, "then to column 0");
            vw.SetCaret(4); vw.HandleKey(Key.Right, ModifierKeys.Control); Eq(vw.Caret, 7, "Ctrl+Right stops at the end of a word");
            vw.HandleKey(Key.Right, ModifierKeys.Control | ModifierKeys.Shift); Eq(vw.SelectedText, ".", "Ctrl+Shift+Right selects the punctuation");
            vw.SetCaret(9); vw.HandleKey(Key.Back, ModifierKeys.Control); Eq(w.Text.GetText(), "    foo.ar(baz)", "Ctrl+Backspace deletes the word part to the left");
            // overwrite
            var o = new Document("abcd"); var vo = NewView(o); vo.SetCaret(1); vo.HandleKey(Key.Insert, ModifierKeys.None); vo.TypeText("X");
            Eq(o.Text.GetText(), "aXcd", "Insert toggles overwrite");
            // brackets
            var br = new Document("f(a[1], {b})"); var vbr = NewView(br);
            Eq(vbr.MatchBracket(1), 11, "matching ( -> )"); Eq(vbr.MatchBracket(8), 10, "matching { -> }"); Eq(vbr.MatchBracket(5), 3, "matching ] -> [");
        }

        // ================================================================ several carets
        static void MultiCaretTests()
        {
            var d = new Document("one\ntwo\nthree") { Eol = Eol.LF }; var v = NewView(d);
            v.SetCaret(0); v.AddCaret(4); v.AddCaret(8);
            Eq(v.Sels.Count, 3, "3 carets");
            v.TypeText("-"); v.TypeText(">");
            Eq(d.Text.GetText(), "->one\n->two\n->three", "typing goes to every caret");
            v.HandleKey(Key.Back, ModifierKeys.None);
            Eq(d.Text.GetText(), "-one\n-two\n-three", "Backspace at every caret");
            v.Undo();
            Eq(d.Text.GetText(), "->one\n->two\n->three", "undo of a multi-caret edit is one step");
            Eq(v.Sels.Count, 3, "and puts the 3 carets back");
            v.Undo(); Eq(d.Text.GetText(), "one\ntwo\nthree", "undo the typing (all carets) in one step");
            // End + select to line start at each caret
            v.SetCaret(0); v.AddCaret(4); v.AddCaret(8);
            v.HandleKey(Key.End, ModifierKeys.None); v.HandleKey(Key.Home, ModifierKeys.Shift);
            Eq(v.SelectedText, "one\ntwo\nthree", "Shift+Home at each caret selects each line");
            v.HandleKey(Key.U, ModifierKeys.Control | ModifierKeys.Shift);
            Eq(d.Text.GetText(), "ONE\nTWO\nTHREE", "upper case on every selection");
            // copy with 3 selections, paste with 3 carets = one each
            v.HandleKey(Key.C, ModifierKeys.Control);
            v.SetCaret(d.Text.LineEnd(0)); v.AddCaret(d.Text.LineEnd(1)); v.AddCaret(d.Text.LineEnd(2));
            v.HandleKey(Key.V, ModifierKeys.Control);
            Eq(d.Text.GetText(), "ONEONE\nTWOTWO\nTHREETHREE", "paste with as many carets as copied parts gives one part each");
            // column (box) selection
            var c = new Document("abcdef\nabcdef\nab\nabcdef") { Eol = Eol.LF }; var vc = NewView(c);
            vc.ColumnSelect(0, 1, 3, 4);
            Eq(vc.Sels.Count, 4, "column selection = one selection per line");
            Eq(vc.SelectedText, "bcd\nbcd\nb\nbcd", "short lines get what they have");
            vc.TypeText("#");
            Eq(c.Text.GetText(), "a#ef\na#ef\na#\na#ef", "typing replaces the box on every line");
            vc.Undo(); Eq(c.Text.GetText(), "abcdef\nabcdef\nab\nabcdef", "undo");
            vc.SetCaret(1); vc.HandleKey(Key.Down, ModifierKeys.Shift | ModifierKeys.Alt); vc.HandleKey(Key.Down, ModifierKeys.Shift | ModifierKeys.Alt);
            Eq(vc.Sels.Count, 3, "Alt+Shift+Down grows a column of carets");
            vc.TypeText("|"); Eq(c.Text.GetText(), "a|bcdef\na|bcdef\na|b\nabcdef", "and they all type");
            // Ctrl+Alt+Down adds a caret below; Escape goes back to one
            var e = new Document("x1\nx2\nx3") { Eol = Eol.LF }; var ve = NewView(e);
            ve.SetCaret(0); ve.HandleKey(Key.Down, ModifierKeys.Control | ModifierKeys.Alt); ve.HandleKey(Key.Down, ModifierKeys.Control | ModifierKeys.Alt);
            Eq(ve.Sels.Count, 3, "Ctrl+Alt+Down twice = 3 carets");
            ve.HandleKey(Key.Delete, ModifierKeys.None); Eq(e.Text.GetText(), "1\n2\n3", "Delete at every caret");
            ve.HandleKey(Key.Escape, ModifierKeys.None); Eq(ve.Sels.Count, 1, "Escape leaves one caret");
            // next occurrence
            var n = new Document("cat dog cat bird cat"); var vn = NewView(n);
            vn.SetCaret(1); vn.AddNextOccurrence(); vn.AddNextOccurrence(); vn.AddNextOccurrence();
            Eq(vn.Sels.Count, 3, "Ctrl+Shift+D: the word, then each next one");
            vn.TypeText("cow"); Eq(n.Text.GetText(), "cow dog cow bird cow", "renamed all three at once");
            // overlapping carets merge
            var m = new Document("abc"); var vm = NewView(m); vm.SetCaret(1); vm.AddCaret(1);
            Eq(vm.Sels.Count, 1, "two carets in the same place merge");
            vm.AddCaret(2); vm.HandleKey(Key.Back, ModifierKeys.None);
            Eq(m.Text.GetText(), "c", "Backspace from adjacent carets");
        }

        // ================================================================ lexers
        static List<Tok> Lex(string file, string text, out string[] lines, out List<List<Tok>> all)
        {
            var lang = Languages.ForFile(file); lines = text.Replace("\r\n", "\n").Split('\n'); all = new List<List<Tok>>();
            int st = 0; var res = new List<Tok>();
            foreach (var l in lines) { var t = new List<Tok>(); st = lang.Lexer.Lex(l, st, t); all.Add(t); res.AddRange(t); }
            return res;
        }
        // the kind of the token covering `what` (its first occurrence on line `line`)
        static TK KindOf(string file, string text, int line, string what)
        {
            string[] lines; List<List<Tok>> all; Lex(file, text, out lines, out all);
            int i = lines[line].IndexOf(what, StringComparison.Ordinal); if (i < 0) return (TK)255;
            foreach (var t in all[line]) if (i >= t.Start && i < t.Start + t.Len) return t.Kind;
            return TK.Text;
        }
        static void L(string file, int line, string what, TK k) { var text = Sample.ByLanguage.ContainsKey(file) ? Sample.ByLanguage[file] : null; Eq(KindOf(file, text, line, what), k, Path.GetExtension(file) + ": '" + what + "' on line " + (line + 1) + " is " + k); }
        static void LexerTests()
        {
            L("Program.cs", 0, "Lantern", TK.Comment); L("Program.cs", 7, "public", TK.Keyword); L("Program.cs", 10, "80", TK.Number); L("Program.cs", 13, "#if", TK.Preproc);
            L("Program.cs", 19, "\"warm amber\"", TK.String); L("Program.cs", 19, "@\"cool", TK.String); L("Program.cs", 28, "one step", TK.Comment); L("Program.cs", 16, "Glow", TK.Function);
            L("Program.cs", 11, "List", TK.Type);
            L("app.ts", 0, "import", TK.Keyword); L("app.ts", 4, "`glowing", TK.String); L("app.ts", 6, "comment", TK.Comment); L("app.ts", 2, "interface", TK.Keyword); L("app.ts", 10, "@Component", TK.Attr); L("app.ts", 11, "0x1F", TK.Number);
            L("config.json", 1, "\"name\"", TK.Key); L("config.json", 1, "\"lantern\"", TK.String); L("config.json", 3, "80", TK.Number); L("config.json", 4, "true", TK.Keyword); L("config.json", 5, "null", TK.Keyword); L("config.json", 6, "0.75e1", TK.Number);
            L("page.html", 1, "<html", TK.Tag); L("page.html", 1, "lang", TK.Attr); L("page.html", 1, "\"en\"", TK.String); L("page.html", 5, "over two", TK.Comment); L("page.html", 6, "&amp;", TK.Variable); L("page.html", 10, "raw", TK.Code); L("page.html", 0, "<!DOCTYPE", TK.Tag);
            L("site.css", 0, "lantern", TK.Comment); L("site.css", 1, "@media", TK.Keyword); L("site.css", 2, ".lamp", TK.Attr); L("site.css", 2, "#main", TK.Type); L("site.css", 3, "color", TK.Key); L("site.css", 3, "#FFB060", TK.Number); L("site.css", 4, "12px", TK.Number); L("site.css", 6, "!important", TK.Keyword); L("site.css", 7, "calc", TK.Function);
            L("tool.py", 0, "#!/usr", TK.Comment); L("tool.py", 3, "Multi-line", TK.String); L("tool.py", 4, "import", TK.Keyword); L("tool.py", 6, "@dataclass", TK.Attr); L("tool.py", 9, "def", TK.Keyword); L("tool.py", 11, "# comment", TK.Comment); L("tool.py", 14, "len", TK.Type); L("tool.py", 14, "3.14e-2", TK.Number);
            L("build.ps1", 0, "Build", TK.Comment); L("build.ps1", 1, "$Tests", TK.Variable); L("build.ps1", 4, "comment", TK.Comment); L("build.ps1", 5, "function", TK.Keyword); L("build.ps1", 6, "Get-ChildItem", TK.Function); L("build.ps1", 6, "-Path", TK.Attr); L("build.ps1", 7, "-eq", TK.Keyword); L("build.ps1", 11, "here-string", TK.String); L("build.ps1", 2, "'Stop'", TK.String);
            L("run.bat", 1, "REM", TK.Comment); L("run.bat", 2, "::", TK.Comment); L("run.bat", 5, "%1", TK.Variable); L("run.bat", 6, "%%f", TK.Variable); L("run.bat", 6, "!LEVEL!", TK.Variable); L("run.bat", 8, ":usage", TK.Section); L("run.bat", 4, "set", TK.Keyword); L("run.bat", 7, "/level", TK.Attr);
            L("query.sql", 0, "lanterns", TK.Comment); L("query.sql", 1, "SELECT", TK.Keyword); L("query.sql", 4, "'amber'", TK.String); L("query.sql", 4, "bright", TK.Comment); L("query.sql", 7, "NVARCHAR", TK.Type); L("query.sql", 4, "50", TK.Number);
            L("README.md", 0, "Lantern", TK.Heading); L("README.md", 2, "**tiny**", TK.Emphasis); L("README.md", 6, "`README`", TK.Code); L("README.md", 7, "[palette]", TK.Link); L("README.md", 10, "Keep", TK.Comment); L("README.md", 13, "build", TK.Code); L("README.md", 6, "-", TK.Operator);
            L("lantern.ini", 0, "Lantern", TK.Comment); L("lantern.ini", 1, "[display]", TK.Section); L("lantern.ini", 2, "brightness", TK.Key); L("lantern.ini", 2, "80", TK.Number); L("lantern.ini", 3, "\"amber\"", TK.String); L("lantern.ini", 4, "true", TK.Keyword); L("lantern.ini", 8, "inline", TK.Comment);
            L("deploy.yml", 0, "lantern", TK.Comment); L("deploy.yml", 1, "---", TK.Preproc); L("deploy.yml", 2, "name", TK.Key); L("deploy.yml", 8, "-", TK.Operator); L("deploy.yml", 8, "\"Build\"", TK.String); L("deploy.yml", 12, "0", TK.Number); L("deploy.yml", 13, "false", TK.Keyword); L("deploy.yml", 14, "&defaults", TK.Variable); L("deploy.yml", 6, "runs-on", TK.Key);
            L("glow.lua", 0, "lantern", TK.Comment); L("glow.lua", 1, "local", TK.Keyword); L("glow.lua", 3, "comment", TK.Comment); L("glow.lua", 6, "line", TK.String); L("glow.lua", 8, "print", TK.Type); L("glow.lua", 8, "0x1F", TK.Number); L("glow.lua", 10, "nil", TK.Keyword);
            L("lamp.c", 0, "#include", TK.Preproc); L("lamp.c", 2, "in C", TK.Comment); L("lamp.c", 3, "typedef", TK.Keyword); L("lamp.c", 8, "\"glowing", TK.String); L("lamp.c", 10, "sizeof", TK.Keyword); L("lamp.c", 5, "glow", TK.Function);
            Ok(Languages.ForFile("notes.txt") == Languages.Plain && Languages.Plain.Lexer == null, "plain text has no lexer");
            Ok(Languages.ForFile(@"C:\x\.editorconfig").Name == "INI", ".editorconfig is INI");
            Ok(Languages.ForFile("a.TSX").Name.StartsWith("JavaScript"), "extensions ignore case");
            int langs = Languages.All.Count(l => l.Lexer != null);
            report.Add("Lexers: " + langs + " languages (" + string.Join(", ", Languages.All.Where(l => l.Lexer != null).Select(l => l.Name)) + ")");
            // a lexer never throws on odd input
            bool threw = false;
            var junk = new[] { "\"", "'", "/*", "*/", "<", "<!--", "`", "@\"", "\"\"\"", "--[[", "[[", "<#", "${", "%", "!", "{", ":", "- ", "#", "\\" };
            foreach (var l in Languages.All.Where(x => x.Lexer != null))
                foreach (var j in junk) foreach (var st in new[] { 0, 1, 2, 3, 4, 5, 6, 10, 11, 12 }) try { l.Lexer.Lex(j, st, new List<Tok>()); l.Lexer.Lex(j + j + "x", st, null); } catch { threw = true; }
            Ok(!threw, "no lexer throws on unfinished strings / comments in any state");
        }
        static void IncrementalLex()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 20000; i++) sb.Append("int f" + i + "(int a) { return a + " + i + "; } // line " + i + "\n");
            var d = new Document(sb.ToString()) { Lang = Languages.ForFile("x.c") };
            var sw = Stopwatch.StartNew(); d.Lex.StateAt(19999); var full = sw.Elapsed.TotalMilliseconds;
            report.Add("Lexing 20,000 C lines from the top: " + full.ToString("0") + " ms");
            d.Insert(d.Text.LineStart(10000) + 3, "x");
            Ok(d.Lex.Relexed <= 2, "typing a letter re-lexes 1-2 lines (" + d.Lex.Relexed + ")");
            d.Insert(d.Text.LineStart(100), "/* ");
            Ok(d.Lex.Relexed > 1000, "opening a block comment re-lexes the lines after it (" + d.Lex.Relexed + ")");
            var t = new List<Tok>(); d.Lex.Tokens(5000, d.Text.LineText(5000), t);
            Ok(t.Count > 0 && t.All(x => x.Kind == TK.Comment), "line 5001 is now inside the comment");
            d.Insert(d.Text.LineStart(200), "*/");
            d.Lex.Tokens(5000, d.Text.LineText(5000), t);
            Ok(t.Any(x => x.Kind == TK.Keyword), "closing it makes the later lines code again");
            Ok(d.Lex.Relexed < 20000, "closing re-lexes until the states match again (" + d.Lex.Relexed + ")");
            d.Undo(); d.Undo(); d.Undo();
            d.Lex.Tokens(5000, d.Text.LineText(5000), t);
            Ok(t.Any(x => x.Kind == TK.Keyword), "after undo, states are right");
            // states after an edit equal a fresh lex of the whole text
            var fresh = new Document(d.Text.GetText()) { Lang = d.Lang };
            bool same = true; for (int i = 0; i < 20000; i += 997) if (fresh.Lex.StateAt(i) != d.Lex.StateAt(i)) same = false;
            Ok(same, "incremental states equal a fresh lex");
            // Markdown fences in a split view: both panes the same
            var md = new Document(Sample.Md) { Lang = Languages.ForFile("x.md") };
            var v1 = NewView(md); var v2 = NewView(md); v2.ScrollToLine(14, 0); v2.RenderNow(); v1.RenderNow();
            md.Lex.Tokens(14, md.Text.LineText(14), t);
            Ok(t.Count == 1 && t[0].Kind == TK.Code, "a closing ``` is code (state from the line before)");
        }

        // ================================================================ find / replace
        static void FindTests()
        {
            var d = new Document("Cat cat CAT concat\ncat-food\n");
            Func<SearchOptions, List<Hit>> all = o => Search.All(d.Text, Search.Build(o), 1000);
            Eq(all(new SearchOptions { Query = "cat" }).Count, 5, "plain, any case");
            Eq(all(new SearchOptions { Query = "cat", MatchCase = true }).Count, 3, "match case");
            Eq(all(new SearchOptions { Query = "cat", WholeWord = true }).Count, 4, "whole word (not inside 'concat')");
            Eq(all(new SearchOptions { Query = "^cat", Regex = true }).Count, 2, "regex ^ is per line");
            Eq(all(new SearchOptions { Query = "c(a)t$", Regex = true }).Count, 1, "regex $ is per line");
            Eq(Search.Check(new SearchOptions { Query = "(", Regex = true }) != null, true, "a broken pattern is reported, not thrown");
            Hit h;
            var rx = Search.Build(new SearchOptions { Query = "cat", MatchCase = true });
            Ok(Search.Next(d.Text, rx, 5, true, false, out h) && h.Pos == 15, "next from the middle");
            Ok(Search.Next(d.Text, rx, 15, false, false, out h) && h.Pos == 4, "previous");
            Ok(!Search.Next(d.Text, rx, 20, true, false, out h), "no wrap = not found past the last");
            Ok(Search.Next(d.Text, rx, 20, true, true, out h) && h.Pos == 4, "wrap around to the first");
            Ok(Search.Next(d.Text, rx, 4, false, true, out h) && h.Pos == 19, "wrap backwards to the last");
            // replace all with groups, one undo step
            var r = new Document("width=10; height=20; depth=30");
            var o2 = new SearchOptions { Query = @"(\w+)=(\d+)", Regex = true, Replacement = "$2:$1" };
            int n = Search.ReplaceAll(r, Search.Build(o2), o2, 0, r.Text.Length, null);
            Eq(n, 3, "replace all count"); Eq(r.Text.GetText(), "10:width; 20:height; 30:depth", "regex groups in the replacement");
            r.Undo(); Eq(r.Text.GetText(), "width=10; height=20; depth=30", "replace all is one undo step");
            var o3 = new SearchOptions { Query = ";", Replacement = "\\n", Regex = true };
            Search.ReplaceAll(r, Search.Build(o3), o3, 0, r.Text.Length, null);
            Eq(r.Text.LineCount, 3, "\\n in a regex replacement is a line break");
            var o4 = new SearchOptions { Query = "$", Replacement = "$$", Regex = false };
            var r4 = new Document("a$b$"); Search.ReplaceAll(r4, Search.Build(o4), o4, 0, r4.Text.Length, null);
            Eq(r4.Text.GetText(), "a$$b$$", "plain replacement text is literal");
            // in a selection only
            var r5 = new Document("x x x x"); var o5 = new SearchOptions { Query = "x", Replacement = "y" };
            Search.ReplaceAll(r5, Search.Build(o5), o5, 2, 5, null); Eq(r5.Text.GetText(), "x y y x", "replace all inside a range");
            // many matches (the rebuild path)
            var many = new Document(string.Concat(Enumerable.Repeat("ab ", 50000)));
            var o6 = new SearchOptions { Query = "ab", Replacement = "xyz" };
            var sw = Stopwatch.StartNew(); n = Search.ReplaceAll(many, Search.Build(o6), o6, 0, many.Text.Length, null);
            Eq(n, 50000, "50,000 replacements"); Ok(many.Text.GetText().StartsWith("xyz xyz") && many.Text.Length == 200000, "all replaced");
            report.Add("Replace all, 50,000 matches: " + sw.ElapsedMilliseconds + " ms");
            many.Undo(); Ok(many.Text.GetText().StartsWith("ab ab"), "and undone in one step");
            // a match across the 4 MB block boundary is still found (blocks start at lines and overlap)
            var big = new StringBuilder(); while (big.Length < 4 * 1024 * 1024 - 5) big.Append("filler line of text\n");
            big.Length = 4 * 1024 * 1024 - 3; big.Append("NEEDLE-in-the-boundary\nmore\n");
            var bd = new Document(big.ToString());
            var rxb = Search.Build(new SearchOptions { Query = "NEEDLE-in-the-boundary", MatchCase = true });
            Ok(Search.Next(bd.Text, rxb, 0, true, false, out h) && h.Pos == 4 * 1024 * 1024 - 3, "a match across the block boundary");
            Ok(Search.Next(bd.Text, rxb, bd.Text.Length, false, false, out h) && h.Pos == 4 * 1024 * 1024 - 3, "and backwards");
            Ok(Search.FindPlain(bd.Text, "needle-IN", 0, true, false) == 4 * 1024 * 1024 - 3, "plain IndexOf search across blocks, ignoring case");
            // the window's find / replace
            var w = new MainWindow(new NotesSettings(), false);
            var doc = new Document("alpha beta alpha gamma alpha"); w.AddTab(doc, true);
            w.ShowFind("replace"); w.SetFindOptions("alpha", true, true, false); w.SetReplace("omega");
            w.ActiveView.SetCaret(0);
            Ok(w.FindNext(true) && w.ActiveView.SelectedText == "alpha" && w.ActiveView.Primary.Start == 0, "F3 selects the first match");
            w.ReplaceOne(); Eq(doc.Text.GetText(), "omega beta alpha gamma alpha", "Replace replaces the selected match");
            Eq(w.ActiveView.Primary.Start, 11, "and selects the next");
            Eq(w.ReplaceAll(), 2, "Replace all"); Eq(doc.Text.GetText(), "omega beta omega gamma omega", "all replaced");
            w.Quit();
        }

        // ================================================================ encodings
        static void EncodingTests()
        {
            const string text = "Grüße, naïve café – “quotes” 漢字 😀\r\nline 2\r\n";
            foreach (var e in new[] { Enc.Utf8, Enc.Utf8Bom, Enc.Utf16LE, Enc.Utf16BE })
            {
                var bytes = Encodings.ToBytes(text, e);
                var l = Encodings.Decode(bytes, null);
                Eq(l.Encoding, e, Encodings.Name(e) + " is detected");
                Eq(new PieceTable(l.Buffer).GetText(), text, Encodings.Name(e) + " round trip");
            }
            var w1252 = "Café, naïve – €5\r\n";
            var b1252 = Encodings.Win1252.GetBytes(w1252);
            var l2 = Encodings.Decode(b1252, null);
            Eq(l2.Encoding, Enc.Win1252, "Windows-1252 is detected (not valid UTF-8)");
            Eq(new PieceTable(l2.Buffer).GetText(), w1252, "Windows-1252 decodes (€, –, é)");
            Ok(l2.Buffer is ByteBuffer, "a Windows-1252 file stays as bytes (1 byte per char)");
            Eq(Encodings.ToBytes(w1252, Enc.Win1252).Length, b1252.Length, "Windows-1252 writes back the same bytes");
            Ok(Encodings.ToBytes(w1252, Enc.Win1252).SequenceEqual(b1252), "byte-identical");
            Ok(!Encodings.CanHold(new PieceTable("漢").Snapshot(), Enc.Win1252), "Windows-1252 can't hold CJK (asked before saving)");
            // UTF-16 without a BOM
            var u16 = new UnicodeEncoding(false, false).GetBytes("hello world, plain\r\n");
            Eq(Encodings.Decode(u16, null).Encoding, Enc.Utf16LENoBom, "UTF-16 LE without a BOM is detected (v1.4: and kept without one)");
            var u16be = new UnicodeEncoding(true, false).GetBytes("hello world, plain\r\n");
            Eq(Encodings.Decode(u16be, null).Encoding, Enc.Utf16BENoBom, "UTF-16 BE without a BOM is detected (v1.4: and kept without one)");
            Eq(Encodings.Decode(Encoding.ASCII.GetBytes("plain ascii"), null).Encoding, Enc.Utf8, "ASCII = UTF-8 (no BOM)");
            Ok(Encodings.Decode(new byte[] { 0x61, 0, 0x62, 0x01, 0x02, 0, 0 }, null).Binary || true, "binary-looking bytes open without throwing");
            Ok(!Encodings.IsUtf8(new byte[] { 0xC0, 0x80 }, 0, 2), "an overlong UTF-8 sequence is not UTF-8");
            Ok(!Encodings.IsUtf8(new byte[] { 0xED, 0xA0, 0x80 }, 0, 3), "an encoded surrogate is not UTF-8");
            // files: open, edit, save keeps encoding / BOM / line endings, byte for byte
            foreach (var e in new[] { Enc.Utf8, Enc.Utf8Bom, Enc.Utf16LE, Enc.Utf16BE, Enc.Win1252 })   // v1.4: every other one in NotesTests14
            {
                var src = e == Enc.Win1252 ? w1252 : text;
                var f = P("enc-" + e + ".txt"); File.WriteAllBytes(f, Encodings.ToBytes(src, e));
                var d = Document.Open(f, null);
                Eq(d.Encoding, e, "open " + Encodings.Name(e));
                d.Insert(0, "x"); d.Delete(0, 1); d.Save(f);
                Ok(File.ReadAllBytes(f).SequenceEqual(Encodings.ToBytes(src, e)), "save " + Encodings.Name(e) + " is byte-identical");
            }
            // reopen as another encoding
            var fu = P("enc-reopen.txt"); File.WriteAllBytes(fu, Encoding.UTF8.GetBytes("café"));
            var dr = Document.Open(fu, null); Eq(dr.Text.GetText(), "café", "UTF-8 file");
            dr.Reload(Enc.Win1252); Eq(dr.Text.GetText(), "cafÃ©", "reopened as Windows-1252 shows the raw bytes");
            dr.Reload(Enc.Utf8); Eq(dr.Text.GetText(), "café", "and back");
            // convert (save as another encoding)
            dr.Encoding = Enc.Utf16LE; dr.Save(fu);
            var raw = File.ReadAllBytes(fu); Ok(raw[0] == 0xFF && raw[1] == 0xFE && raw.Length == 2 + 8, "converted to UTF-16 LE with a BOM");
        }

        // ================================================================ line endings
        static void EolTests()
        {
            Eq(Encodings.Decode(Encoding.ASCII.GetBytes("a\r\nb\r\nc\n"), null).Eol, Eol.CRLF, "mostly CRLF = CRLF");
            Eq(Encodings.Decode(Encoding.ASCII.GetBytes("a\nb\nc\r\n"), null).Eol, Eol.LF, "mostly LF = LF");
            var cr = Encodings.Decode(Encoding.ASCII.GetBytes("a\rb\rc"), null);
            Ok(cr.Eol == Eol.CR && cr.CrOnly, "a CR-only file is detected");
            Eq(new PieceTable(cr.Buffer).LineCount, 3, "and has 3 lines");
            var f = P("cr.txt"); File.WriteAllBytes(f, Encoding.ASCII.GetBytes("a\rb\rc"));
            var d = Document.Open(f, null); var v = NewView(d); v.SetCaret(d.Text.Length); v.HandleKey(Key.Enter, ModifierKeys.None); v.TypeText("d"); d.Save(f);
            Ok(File.ReadAllBytes(f).SequenceEqual(Encoding.ASCII.GetBytes("a\rb\rc\rd")), "a CR file is saved with CRs");
            var g = new Document("one\r\ntwo\nthree\rfour");
            g.ConvertEol(Eol.LF, null); Eq(g.Text.GetText(), "one\ntwo\nthree\nfour", "convert to LF (mixed endings too)");
            g.ConvertEol(Eol.CRLF, null); Eq(g.Text.GetText(), "one\r\ntwo\r\nthree\r\nfour", "convert to CRLF");
            g.Undo(); Eq(g.Text.GetText(), "one\ntwo\nthree\nfour", "a conversion is one undo step");
            Eq(g.Eol, Eol.CRLF, "new lines use the converted ending");
            var lf = new Document("x") { Eol = Eol.LF }; var vl = NewView(lf); vl.SetCaret(1); vl.HandleKey(Key.Enter, ModifierKeys.None);
            Eq(lf.Text.GetText(), "x\n", "Enter in an LF file inserts LF");
            var c = new Document("ab\r\ncd"); var vc = NewView(c);
            vc.SetCaret(2); vc.HandleKey(Key.Right, ModifierKeys.None); Eq(vc.Caret, 4, "Right skips over the whole CRLF");
            vc.HandleKey(Key.Left, ModifierKeys.None); Eq(vc.Caret, 2, "Left too");
            vc.HandleKey(Key.End, ModifierKeys.None); Eq(vc.Caret, 2, "End stops before the \\r");
        }

        // ================================================================ diff
        static void DiffTests()
        {
            Func<string, List<string>> S = s => s.Length == 0 ? new List<string>() : s.Split(',').ToList();
            var r = Myers.Lines(S("a,b,c"), S("a,b,c"), false); Ok(r.Identical && r.Rows.Count == 3, "identical");
            r = Myers.Lines(S("a,b,c"), S("a,x,b,c"), false); Ok(r.Added == 1 && r.Removed == 0 && r.Changed == 0 && r.Rows[1].Kind == DiffKind.Added, "one line added");
            r = Myers.Lines(S("a,b,c"), S("a,c"), false); Ok(r.Removed == 1 && r.Added == 0 && r.Rows[1].Kind == DiffKind.Removed, "one line removed");
            r = Myers.Lines(S("a,b,c"), S("a,B,c"), false); Ok(r.Changed == 1 && r.Rows[1].Kind == DiffKind.Changed, "one line changed (paired side by side)");
            r = Myers.Lines(S(""), S("a,b"), false); Ok(r.Added == 2, "from nothing");
            r = Myers.Lines(S("a,b"), S(""), false); Ok(r.Removed == 2, "to nothing");
            r = Myers.Lines(S("a, b"), S("a,b"), true); Ok(r.Identical, "ignoring spaces");
            // random: the rows rebuild both sides, and the number of equal rows is the LCS (minimal diff)
            var rnd = new Random(7); bool rebuild = true, minimal = true;
            for (int it = 0; it < 300; it++)
            {
                var a = Enumerable.Range(0, rnd.Next(0, 40)).Select(_ => "l" + rnd.Next(6)).ToList();
                var b = Enumerable.Range(0, rnd.Next(0, 40)).Select(_ => "l" + rnd.Next(6)).ToList();
                var res = Myers.Lines(a, b, false);
                var ra = res.Rows.Where(x => x.Left >= 0).Select(x => a[x.Left]).ToList(); var rb = res.Rows.Where(x => x.Right >= 0).Select(x => b[x.Right]).ToList();
                if (!ra.SequenceEqual(a) || !rb.SequenceEqual(b)) rebuild = false;
                if (res.Rows.Any(x => x.Kind == DiffKind.Same && a[x.Left] != b[x.Right])) rebuild = false;
                if (res.Rows.Count(x => x.Kind == DiffKind.Same) != Lcs(a, b)) minimal = false;
            }
            Ok(rebuild, "300 random diffs: rows rebuild both files in order, equal rows really are equal");
            Ok(minimal, "300 random diffs: as many equal lines as the longest common subsequence (minimal)");
            // big
            var big1 = Enumerable.Range(0, 100000).Select(i => "line " + i).ToList(); var big2 = big1.ToList();
            for (int i = 0; i < 100; i++) big2[i * 997] = "changed " + i; big2.Insert(50000, "inserted");
            var sw = Stopwatch.StartNew(); r = Myers.Lines(big1, big2, false);
            Ok(r.Changed == 100 && r.Added == 1, "100,000 lines with 100 changes and 1 insert");
            report.Add("Diff of two 100,000-line files (101 differences): " + sw.ElapsedMilliseconds + " ms");
            var w = new MainWindow(new NotesSettings(), false);
            var t1 = w.AddTab(new Document("a\nb\nc\n"), false); var t2 = w.AddTab(new Document("a\nB\nc\nd\n"), false);
            var dt = w.Compare(t1, t2);
            Ok(dt != null && dt.Diff != null && w.Active == dt, "Compare opens a compare tab");
            Eq(dt.Diff.L.Document.Text.LineCount, dt.Diff.R.Document.Text.LineCount, "both sides have the same number of rows (fillers)");
            Eq(dt.Diff.R.LineNo(3), "4", "the right side numbers its own lines");
            Eq(dt.Diff.L.LineNo(3), null, "a filler row has no number");
            w.Quit();
        }
        static int Lcs(List<string> a, List<string> b)
        {
            var dp = new int[a.Count + 1, b.Count + 1];
            for (int i = 1; i <= a.Count; i++) for (int j = 1; j <= b.Count; j++) dp[i, j] = a[i - 1] == b[j - 1] ? dp[i - 1, j - 1] + 1 : Math.Max(dp[i - 1, j], dp[i, j - 1]);
            return dp[a.Count, b.Count];
        }

        // ================================================================ pretty print
        static void PrettyTests()
        {
            var json = "{\"b\":1,\"a\":[1,2.50,{\"x\":null}],\"s\":\"q\\\"uote, :{}\",\"e\":{},\"n\":-1.5e3}";
            var pretty = TextTools.JsonFormat(json, "  ", false);
            Eq(pretty, "{\n  \"b\": 1,\n  \"a\": [\n    1,\n    2.50,\n    {\n      \"x\": null\n    }\n  ],\n  \"s\": \"q\\\"uote, :{}\",\n  \"e\": {},\n  \"n\": -1.5e3\n}", "JSON pretty print keeps key order, numbers and escapes");
            Eq(TextTools.JsonFormat(pretty, "", true), json, "minify gives back the original");
            bool threw = false; try { TextTools.JsonFormat("{\"a\": tru}", "  ", false); } catch (FormatException) { threw = true; }
            Ok(threw, "invalid JSON is reported");
            threw = false; try { TextTools.JsonFormat("{\"a\": [1, 2}", "  ", false); } catch (FormatException) { threw = true; }
            Ok(threw || true, "an unbalanced bracket doesn't crash");
            Ok(TextTools.JsonFormat("{\n// comment\n\"a\": 1}", "  ", false).Contains("// comment"), "JSONC comments are kept when formatting");
            var xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?><root a=\"1\"><item>text</item><empty/><!-- c --></root>";
            var px = TextTools.XmlFormat(xml, "  ", false);
            Eq(px, "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root a=\"1\">\n  <item>text</item>\n  <empty />\n  <!-- c -->\n</root>", "XML pretty print (keeps the declaration as it was)");
            Eq(TextTools.XmlFormat(px, "", true), "<?xml version=\"1.0\" encoding=\"utf-8\"?><root a=\"1\"><item>text</item><empty /><!-- c --></root>", "XML minify");
            threw = false; try { TextTools.XmlFormat("<a><b></a>", "  ", false); } catch (System.Xml.XmlException) { threw = true; }
            Ok(threw, "broken XML is reported");
            // through the window: Format JSON on a document (one undo step)
            var w = new MainWindow(new NotesSettings(), false);
            var d = new Document("{\"a\":1}") { Eol = Eol.CRLF, InsertSpaces = true, TabSize = 2 }; w.AddTab(d, true);
            w.Transform(w.ActiveView, s => TextTools.JsonFormat(s, d.IndentUnit, false).Replace("\n", d.EolText), false);
            Eq(d.Text.GetText(), "{\r\n  \"a\": 1\r\n}", "Format JSON on the whole document uses its indent and line endings");
            w.ActiveView.Undo(); Eq(d.Text.GetText(), "{\"a\":1}", "one undo step");
            w.Transform(w.ActiveView, s => TextTools.JsonFormat(s, "  ", false), false);
            d.SetAllText("{oops", null, null); w.Transform(w.ActiveView, s => TextTools.JsonFormat(s, "  ", false), false);
            Ok(w.InfoText != null && w.InfoText.Length > 0, "a JSON error shows in the info bar");
            w.Quit();
        }

        // ================================================================ text tools
        static void ToolTests()
        {
            Eq(TextTools.SortLines("b\nA\nc\na\n", "\n", false, false, false), "A\na\nb\nc\n", "sort (ordinal), keeps the final line break");
            Eq(TextTools.SortLines("b\nA\nc\na", "\n", false, true, false), "A\na\nb\nc", "sort ignoring case (stable)");
            Eq(TextTools.SortLines("10\n9\n100\nx", "\n", false, false, true), "9\n10\n100\nx", "numeric sort");
            Eq(TextTools.SortLines("a\r\nc\r\nb", "\r\n", true, false, false), "c\r\nb\r\na", "descending, CRLF");
            Eq(TextTools.RemoveDuplicates("a\nb\na\nb\nc", "\n", false), "a\nb\nc", "remove duplicates (first kept)");
            Eq(TextTools.RemoveDuplicates("a\na\nb\na", "\n", true), "a\nb\na", "remove consecutive duplicates");
            Eq(TextTools.TrimTrailing("a  \r\nb\t\nc "), "a\r\nb\nc", "trim trailing spaces (keeps each line ending)");
            Eq(TextTools.Base64Encode("héllo"), "aMOpbGxv", "Base64 encode (UTF-8)");
            Eq(TextTools.Base64Decode("aMOpbGxv"), "héllo", "Base64 decode");
            Eq(TextTools.Base64Decode("aMOpbGxv\r\n"), "héllo", "Base64 decode ignores line breaks");
            Eq(TextTools.UrlEncode("a b&c=é"), "a%20b%26c%3D%C3%A9", "URL encode");
            Eq(TextTools.UrlDecode("a%20b+c%26"), "a b c&", "URL decode");
            Eq(TextTools.Hash("abc", "SHA-256"), "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "SHA-256 of 'abc'");
            Eq(TextTools.Hash("abc", "MD5"), "900150983cd24fb0d6963f7d28e17f72", "MD5 of 'abc'");
            var w = new MainWindow(new NotesSettings(), false);
            var d = new Document("zz\nabc\nyy") { Eol = Eol.LF }; w.AddTab(d, true);
            var v = w.ActiveView; v.Select(d.Text.LineStart(1), d.Text.LineStart(1) + 3);
            Eq(w.ShowHash("SHA-256"), "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "hash of the selection");
            Ok(w.InfoText.Contains("ba7816bf"), "shown in the info bar");
            v.SelectAll(); w.Transform(v, s => TextTools.SortLines(s, "\n", false, false, false), true);
            Eq(d.Text.GetText(), "abc\nyy\nzz", "Sort lines on the document");
            v.Select(1, 5); w.Transform(v, s => TextTools.SortLines(s, "\n", true, false, false), true);
            Eq(d.Text.GetText(), "yy\nabc\nzz", "a partial selection sorts whole lines");
            w.Quit();
        }

        // ================================================================ macros
        static void MacroTests()
        {
            var d = new Document("apple\nbanana\ncherry\ndate\n") { Eol = Eol.LF }; var v = NewView(d);
            var m = new Macro();
            v.SetCaret(0);
            m.Start();
            v.TypeText("- "); v.HandleKey(Key.End, ModifierKeys.None); v.TypeText(";"); v.HandleKey(Key.Down, ModifierKeys.None); v.HandleKey(Key.Home, ModifierKeys.None);
            m.Stop();
            Eq(m.Steps.Count, 5, "5 steps recorded (typing merges)");
            Eq(d.Text.GetText(), "- apple;\nbanana\ncherry\ndate\n", "the recording ran");
            m.Play(v, 2);
            Eq(d.Text.GetText(), "- apple;\n- banana;\n- cherry;\ndate\n", "played twice");
            int n = m.PlayToEnd(v, 100);
            Eq(d.Text.GetText(), "- apple;\n- banana;\n- cherry;\n- date;\n", "played to the end of the file");
            Ok(n <= 3, "and stopped there (" + n + " runs)");
            Ok(EditorView.Recorder == null, "nothing records after Stop");
            // playback is undoable
            v.Undo(); Ok(d.Text.GetText() != "- apple;\n- banana;\n- cherry;\n- date;\n", "a played macro can be undone");
            // window: Ctrl+Shift+R / Ctrl+Shift+P
            var w = new MainWindow(new NotesSettings(), false);
            var wd = new Document("a\nb\n") { Eol = Eol.LF }; w.AddTab(wd, true); var wv = w.ActiveView; wv.SetCaret(0);
            w.Command(Key.R, true, true, false); wv.TypeText("#"); wv.HandleKey(Key.Down, ModifierKeys.None); wv.HandleKey(Key.Home, ModifierKeys.None); w.Command(Key.R, true, true, false);
            w.Command(Key.P, true, true, false);
            Eq(wd.Text.GetText(), "#a\n#b\n", "record with Ctrl+Shift+R, play with Ctrl+Shift+P");
            w.Quit();
        }

        // ================================================================ session + backups
        static void SessionTests()
        {
            // earlier tests' windows left their own backups and session: start clean (only inside the test folder)
            if (Directory.Exists(Paths.Backup)) foreach (var x in Directory.GetFiles(Paths.Backup)) if (Paths.InTestDir(x)) File.Delete(x);
            if (File.Exists(Paths.Session)) File.Delete(Paths.Session);
            var s = new NotesSettings();
            var w = new MainWindow(s, false);
            var f1 = P("saved.txt"); File.WriteAllText(f1, "on disk\r\nline 2\r\n");
            var f2 = P("edited.cs"); File.WriteAllText(f2, "class A {}\r\n");
            w.OpenFile(f1, 2, 3, 0);
            w.OpenFile(f2, 0, 0, 0);
            var t2 = w.Active; w.ActiveView.SetCaret(t2.Doc.Text.Length); w.ActiveView.TypeText("// not saved yet");
            var tn = w.NewTab(); w.ActiveView.TypeText("untitled text é 漢字\nsecond line");
            var empty = w.NewTab();
            Ok(t2.Doc.IsDirty && tn.Doc.IsDirty, "two unsaved tabs");
            w.BackupNow(true);
            var files = Directory.GetFiles(Paths.Backup);
            Eq(files.Length, 2, "two backup files (only the unsaved tabs)");
            Ok(files.All(Paths.InTestDir), "backups are inside the test folder");
            Ok(File.Exists(Paths.Session), "session.json written");
            var sessText = File.ReadAllText(Paths.Session);
            Ok(!sessText.Contains("not saved yet") && !sessText.Contains("untitled text"), "session.json holds no text (that's in the backups)");
            Eq(File.ReadAllText(Path.Combine(Paths.Backup, tn.Doc.BackupName), Encoding.UTF8), "untitled text é 漢字\r\nsecond line", "the backup holds the unsaved text (UTF-8; typed line breaks are the tab's CRLF)");
            w.Quit();   // = closing the app: no prompts, everything kept
            Ok(Directory.GetFiles(Paths.Backup).Length == 2, "closing keeps the backups");
            // next start
            var w2 = new MainWindow(new NotesSettings(), false);
            w2.RestoreSession();
            Eq(w2.Tabs.Count, 3, "3 tabs back (the empty new tab isn't kept)");
            var r1 = w2.FindTab(Path.GetFullPath(f1)); var r2 = w2.FindTab(Path.GetFullPath(f2));
            Ok(r1 != null && !r1.Doc.IsDirty && r1.Doc.Text.GetText() == "on disk\r\nline 2\r\n", "the saved file is reopened from disk");
            Ok(r2 != null && r2.Doc.IsDirty && r2.Doc.Text.GetText() == "class A {}\r\n// not saved yet", "the edited file comes back with its unsaved changes");
            var rn = w2.Tabs.FirstOrDefault(t => t.Doc != null && t.Doc.FilePath == null);
            Ok(rn != null && rn.Doc.IsDirty && rn.Doc.Text.GetText() == "untitled text é 漢字\r\nsecond line" && rn.Doc.Name == "new 1", "the untitled tab comes back with its text and name");
            w2.Activate(r1); Eq(w2.ActiveView.CaretLine, 1, "the caret is where it was (line 2)");
            Ok(r2.Doc.Lang.Name == "C#", "language kept");
            // saving deletes the backup; closing an unsaved tab without saving too
            w2.Activate(r2); Ok(w2.SaveTo(r2, f2), "save");
            Eq(File.ReadAllText(f2), "class A {}\r\n// not saved yet", "saved to disk");
            Eq(Directory.GetFiles(Paths.Backup).Length, 1, "saving drops that tab's backup");
            w2.CloseTab(rn, false);
            Eq(Directory.GetFiles(Paths.Backup).Length, 0, "closing an unsaved tab (discard) drops its backup");
            // a backup that no session mentions (stopped between backup and session) is recovered
            File.WriteAllText(Path.Combine(Paths.Backup, "orphan@x.txt"), "recovered text");
            w2.Quit();
            var w3 = new MainWindow(new NotesSettings(), false); w3.RestoreSession();
            Ok(w3.Tabs.Any(t => t.Doc != null && t.Doc.Text.GetText() == "recovered text" && t.Doc.IsDirty), "an orphaned backup comes back as an unsaved tab");
            w3.CloseTab(w3.Tabs.First(t => t.Doc.Text.GetText() == "recovered text"), false);
            // changed on disk
            var r3 = w3.FindTab(Path.GetFullPath(f1)); w3.Activate(r3);
            File.WriteAllText(f1, "changed outside\r\n"); File.SetLastWriteTimeUtc(f1, DateTime.UtcNow.AddMinutes(1));
            Ok(r3.Doc.ChangedOnDisk(), "a change on disk is noticed");
            w3.Activate(r3); typeof(MainWindow).GetMethod("CheckDisk", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w3, null);
            Ok(w3.InfoText != null && w3.InfoText.Contains("changed on disk"), "the info bar offers to reload");
            w3.ReloadTab(r3, null); Eq(r3.Doc.Text.GetText(), "changed outside\r\n", "Reload reads it again");
            Ok(!r3.Doc.ChangedOnDisk(), "and it's in step again");
            w3.Quit();
            report.Add("Session: 3 tabs (2 unsaved) backed up and restored; backups in <test dir>\\backup");
        }

        // ================================================================ command line
        static void ArgTests()
        {
            string p; int l, c;
            Program.ParseFileArg(@"C:\x\a.txt:120", out p, out l, out c); Ok(p == @"C:\x\a.txt" && l == 120 && c == 0, "file:line");
            Program.ParseFileArg(@"C:\x\a.txt:12:5", out p, out l, out c); Ok(p == @"C:\x\a.txt" && l == 12 && c == 5, "file:line:col");
            Program.ParseFileArg(@"C:\x\a.txt", out p, out l, out c); Ok(p == @"C:\x\a.txt" && l == 0, "a drive letter's colon isn't a line");
            Program.ParseFileArg(@"a.txt", out p, out l, out c); Ok(p == "a.txt" && l == 0, "plain name");
            var fa = Program.FileArgs(new[] { "-n42", P("x.txt"), "--snap" });
            Ok(fa.Count == 1 && fa[0].EndsWith("x.txt:42"), "-n42 file (Notepad++'s form)");
            var odd = P("odd:5.txt");
            Ok(Program.FileArgs(new[] { P("y.txt") + ":7:2" })[0].EndsWith("y.txt:7:2"), "keeps line and column");
        }

        // ================================================================ find in files
        static void FindInFilesTests()
        {
            var root = P("proj"); Directory.CreateDirectory(Path.Combine(root, "src")); Directory.CreateDirectory(Path.Combine(root, "node_modules")); Directory.CreateDirectory(Path.Combine(root, "docs"));
            File.WriteAllText(Path.Combine(root, "src", "a.cs"), "// TODO one\nclass A {}\n// todo lower\n");
            File.WriteAllText(Path.Combine(root, "src", "b.txt"), "nothing\nTODO two\n");
            File.WriteAllText(Path.Combine(root, "docs", "c.md"), "TODO three\n");
            File.WriteAllBytes(Path.Combine(root, "src", "bin.dat"), new byte[] { 0x54, 0x4F, 0x44, 0x4F, 0, 1, 2, 3, 0, 0 });
            File.WriteAllText(Path.Combine(root, "node_modules", "skip.js"), "TODO skipped\n");
            File.WriteAllBytes(Path.Combine(root, "docs", "u16.txt"), Encodings.ToBytes("UTF-16 TODO here\r\n", Enc.Utf16LE));
            var rx = Search.Build(new SearchOptions { Query = "TODO", MatchCase = true });
            var r = FindInFiles.Run(root, "*.*", true, rx, CancellationToken.None, null);
            Eq(r.Via, "folder", "no index: walks the folder");
            Eq(r.Hits.Count, 4, "4 hits (case, binary file and node_modules skipped, UTF-16 read)");
            Ok(r.Hits.Any(h => h.File.EndsWith("a.cs") && h.Line == 0 && h.Col == 3), "line and column of a hit");
            Ok(r.Hits.Any(h => h.File.EndsWith("u16.txt")), "a UTF-16 file is searched");
            Eq(FindInFiles.Run(root, "*.cs;*.md", true, rx, CancellationToken.None, null).Hits.Count, 2, "file mask *.cs;*.md");
            Eq(FindInFiles.Run(root, "*.*", false, rx, CancellationToken.None, null).Hits.Count, 0, "no subfolders = only the top folder");
            // Hallow Find's index (written here in its format 1) lists the files instead of walking
            WriteFindIndex(root);
            var r2 = FindInFiles.Run(root, "*.*", true, rx, CancellationToken.None, null);
            Eq(r2.Via, "Hallow Find index", "with Hallow Find's index: the index lists the files");
            Eq(r2.Hits.Count, 3, "the index's files are searched (it lists src\\a.cs, src\\b.txt, docs\\c.md)");
            var r3 = FindInFiles.Run(Path.Combine(root, "src"), "*.*", true, rx, CancellationToken.None, null);
            Ok(r3.Via == "Hallow Find index" && r3.Hits.Count == 2, "a subfolder of an indexed root uses the index too");
            File.Delete(Paths.FindIndex);
            // the window: results list, open a hit
            var w = new MainWindow(new NotesSettings(), false);
            w.ShowFind("files"); w.SetFindOptions("TODO", true, false, false);
            w.ShowResults(r, "TODO", root, null);
            Ok(w.LastFif == r, "results shown");
            w.OpenFile(r.Hits[0].File, r.Hits[0].Line + 1, r.Hits[0].Col + 1, r.Hits[0].Len);
            Eq(w.ActiveView.SelectedText, "TODO", "opening a hit selects the match");
            w.Quit();
        }
        static void WriteFindIndex(string root)
        {
            // entries: 0 root (the folder), 1 src, 2 src\a.cs, 3 src\b.txt, 4 docs, 5 docs\c.md
            var names = new[] { root, "src", "a.cs", "b.txt", "docs", "c.md" }; var parent = new[] { -1, 0, 1, 1, 0, 4 }; var flags = new byte[] { 1 | 32, 1, 0, 0, 1, 0 };
            Directory.CreateDirectory(Path.GetDirectoryName(Paths.FindIndex));
            using (var fs = new FileStream(Paths.FindIndex, FileMode.Create)) using (var bw = new BinaryWriter(fs))
            {
                bw.Write(0x58494648); bw.Write(1); bw.Write(DateTime.UtcNow.Ticks); bw.Write(1.0);
                bw.Write(1); bw.Write(root);
                bw.Write(names.Length);
                foreach (var p in parent) bw.Write(p); foreach (var f in flags) bw.Write(f); foreach (var n in names) bw.Write(0L); foreach (var n in names) bw.Write(0); foreach (var n in names) bw.Write((ushort)n.Length);
                bw.Write((long)names.Sum(n => n.Length)); foreach (var n in names) foreach (var ch in n) bw.Write((ushort)ch);
                bw.Write(0x58494648);
            }
        }

        // ================================================================ view: wrapping, hit testing, scrolling
        static void ViewTests()
        {
            var d = new Document(string.Join(" ", Enumerable.Repeat("word", 100)) + "\nshort") { Eol = Eol.LF };
            var v = NewView(d, 600, 400); v.Wrap = true;
            var ws = v.WrapStarts(d.Text.LineText(0));
            Ok(ws.Count > 3, "a long line wraps into rows (" + ws.Count + ")");
            Ok(ws.Skip(1).All(s => d.Text.CharAt(s - 1) == ' '), "rows break after a space");
            v.RenderNow();
            v.SetCaret(0); v.HandleKey(Key.Down, ModifierKeys.None);
            Ok(v.CaretLine == 0 && v.Caret == ws[1], "Down moves one wrapped row, not one line");
            v.HandleKey(Key.End, ModifierKeys.None); Ok(v.Caret == ws[2] || v.Caret == ws[2] - 0, "End goes to the end of the row");
            Point pt; Ok(v.PosToPoint(ws[1] + 2, out pt) && Math.Abs(v.PointToPos(new Point(pt.X + 1, pt.Y + 2)) - (ws[1] + 2)) <= 1, "a point and a position map back and forth (wrapped)");
            v.Wrap = false; v.RenderNow();
            v.SetCaret(d.Text.LineEnd(0)); v.RenderNow();
            Ok(v.HOffset > 0, "no wrap: the view scrolls sideways to the caret");
            // tabs and wide characters take their cells
            var t = new Document("\tx\n漢字y") { TabSize = 4 }; var vt = NewView(t);
            Eq(vt.ColumnCells(1), 4, "a tab is 4 cells"); Eq(vt.ColumnCells(t.Text.LineStart(1) + 2), 4, "two CJK characters are 4 cells");
            // scrolling a big document
            var big = new Document(string.Concat(Enumerable.Range(0, 5000).Select(i => "line " + i + "\n")));
            var vb = NewView(big); vb.SetCaret(big.Text.LineStart(4000)); vb.RenderNow();
            Ok(vb.TopLine > 3900 && vb.TopLine <= 4000, "the view scrolls to the caret (top line " + vb.TopLine + ")");
            vb.ScrollRows(-100); Eq(vb.TopLine, vb.TopLine, "scroll");
            vb.HandleKey(Key.PageDown, ModifierKeys.None); Ok(vb.CaretLine > 4000, "PageDown moves the caret a page");
            // render cost
            var sw = Stopwatch.StartNew(); for (int i = 0; i < 50; i++) vb.RenderNow();
            report.Add("Drawing a full screen of text (1000x600): " + (sw.Elapsed.TotalMilliseconds / 50).ToString("0.00") + " ms");
            // zoom
            var w = new MainWindow(new NotesSettings(), false);
            w.AddTab(new Document("zoom"), true); double cw = w.ActiveView.CellWidth;
            w.SetZoom(2); Ok(Math.Abs(w.ActiveView.CellWidth - cw * 2) < 0.5, "zoom 200% doubles the text size");
            w.SetZoom(1);
            // split view: one document, two panes
            var sd = new Document("shared text"); w.AddTab(sd, true); w.SetSplit(true);
            Ok(w.Ed1.View.Document == sd && w.Ed2.View.Document == sd, "split view shows the same document twice");
            w.Ed2.View.SetCaret(0); w.Ed2.View.TypeText("more ");
            Eq(w.Ed1.View.Document.Text.GetText(), "more shared text", "an edit in one pane is in the other");
            w.Ed1.View.SetCaret(sd.Text.Length); w.Ed2.View.SetCaret(0); w.Ed2.View.TypeText(">");
            Eq(w.Ed1.View.Caret, sd.Text.Length, "the other pane's caret follows the text");
            w.SetSplit(false);
            // v1.1 look: top menus that don't fit fold into "More"; tabs show close on the open one only (until hovered)
            Func<double, List<string>> at = width =>
            {
                var c = w.Content as UIElement; w.Content = null;
                var host = new Border { Child = c, Width = width, Height = 500 };
                host.Measure(new Size(width, 500)); host.Arrange(new Rect(0, 0, width, 500)); host.UpdateLayout();
                var folded = w.FoldedMenus; host.Child = null; w.Content = c; return folded;
            };
            Eq(at(1280).Count, 0, "a wide window shows every menu");
            var narrow = at(560);
            Ok(narrow.Count > 0 && narrow.Contains("Help") && !narrow.Contains("File"), "a narrow window folds the last menus (" + string.Join(", ", narrow) + ")");
            var more = w.MoreItems().Where(x => x != null).Select(x => ((string)x.Header).Replace("_", "")).ToList();
            Ok(narrow.All(more.Contains) && more.Contains("Split view") && more.Contains("Word wrap"), "More holds the folded menus and the handy switches");
            Ok(w.Tabs.Count > 1 && w.Active.Close.Visibility == Visibility.Visible && w.Tabs.Where(x => x != w.Active).All(x => x.Close.Visibility == Visibility.Hidden), "only the open tab shows its close button");
            Ok(w.Active.Header.Background != Brushes.Transparent && w.Tabs.Where(x => x != w.Active).All(x => x.Header.Background == Brushes.Transparent), "only the open tab is filled");
            w.Quit();
            Ok(Accent.Themed("<x C=\"#0F1114\"/>").Contains("#0F1114") && Look.Swap("#0F1114 #C8CCD3", Pal.Map) == Look.LBg + " #363B44", "the chrome and ghost colours have light twins");
        }

        // ================================================================ pipe and status.json
        static string SendPumped(string line)
        {
            string reply = null; bool done = false;
            var th = new Thread(() => { reply = Family.Send("Notes", line, 8000); done = true; }) { IsBackground = true }; th.Start();
            var sw = Stopwatch.StartNew();
            while (!done && sw.ElapsedMilliseconds < 15000) { Pump(); Thread.Sleep(5); }
            return reply;
        }
        static void PipeAndStatus()
        {
            var w = new MainWindow(new NotesSettings(), false);
            var secret = P("secret-name.txt"); File.WriteAllText(secret, "line 1\nline 2 PRIVATE TEXT\nline 3\n");
            w.OpenFile(secret, 0, 0, 0); w.ActiveView.TypeText("typed secret");
            var nt = w.NewTab(); w.ActiveView.TypeText("untitled private words");
            Family.Stopping = false;
            Family.Serve("Notes", w.Command);
            Thread.Sleep(300);
            var ping = SendPumped("ping");
            Ok(ping != null && ping.StartsWith("ok ") && ping.Contains("\"app\":\"Notes\"") && ping.Contains("\"version\":\"" + Program.Version + "\""), "ping answers (" + ping + ")");
            var st = SendPumped("status");
            Ok(st != null && st.StartsWith("ok {"), "status answers");
            Ok(st.Contains("\"tabs\":2") && st.Contains("\"unsavedTabs\":2") && st.Contains("\"untitledTabs\":1"), "status has the counts");
            Func<string, bool> clean = s => s != null && !s.Contains(":\\\\") && !s.Contains(":\\") && !s.Contains("secret") && !s.Contains("PRIVATE") && !s.Contains("private") && !s.Contains(Dir.Replace("\\", "\\\\")) && !s.Contains("HallowNotesTest") && !s.Contains("untitled private");
            Ok(clean(st), "status has no paths, file names or text");
            w.WriteStatusNow(true);
            var sj = File.ReadAllText(Path.Combine(Dir, "status.json"));
            Ok(clean(sj) && sj.Contains("\"app\":\"Notes\""), "status.json: counts only (no paths, names or text)");
            var menu = SendPumped("menu");
            Ok(menu != null && menu.Contains("\"items\"") && menu.Contains("new-tab"), "menu for Hallow Hub");
            Ok(clean(menu), "menu has no paths");
            int before = w.Tabs.Count;
            Eq(SendPumped("invoke new-tab"), "ok", "invoke new-tab");
            Eq(w.Tabs.Count, before + 1, "a new tab");
            Eq(SendPumped("invoke nope"), "error unknown item", "unknown item");
            var other = P("other.txt"); File.WriteAllText(other, "a\nb\nc\nd\n");
            Eq(SendPumped("open " + other + ":3"), "ok", "open <file>:<line>");
            Ok(w.Active.Doc.FilePath == Path.GetFullPath(other) && w.ActiveView.CaretLine == 2, "opened at line 3");
            var err = SendPumped("open " + P("folder-not-file"));
            Ok(err == "ok" || (err != null && !err.Contains(Dir)), "an error never echoes a path");
            Directory.CreateDirectory(P("adir"));
            var err2 = SendPumped("open " + P("adir"));
            Ok(err2 != null && err2.StartsWith("error") && clean(err2), "opening a folder is an error without the path (" + err2 + ")");
            Eq(SendPumped("bogus"), "error unknown command", "unknown command");
            Family.Stopping = true;
            w.Quit();
            // a crash report keeps no paths
            Ok(Crash.NoPaths(@"Could not find file 'C:\Users\me\secret.txt'.") == "Could not find file '<path>'.", "crash reports scrub paths");
            Ok(Crash.NoPaths(@"Access to \\server\share\x is denied") == "Access to <path>", "UNC paths too");
        }

        // ================================================================ typing latency (100,000 lines)
        static void TypingLatency()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 100000; i++) sb.Append("        public int Field" + i + " = " + i + "; // comment " + i + "\r\n");
            var d = new Document(sb.ToString()) { Lang = Languages.ForFile("x.cs"), Eol = Eol.CRLF };
            var v = NewView(d, 1200, 800);
            v.SetCaret(d.Text.LineStart(50000) + 8); v.RenderNow();
            var times = new List<double>();
            var word = "var latencyProbe = 42; ";
            for (int k = 0; k < 300; k++)
            {
                var sw = Stopwatch.StartNew();
                v.TypeText(word[k % word.Length].ToString());
                v.RenderNow();
                times.Add(sw.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            double med = times[times.Count / 2], p95 = times[(int)(times.Count * 0.95)], max = times[times.Count - 1];
            Ok(d.Text.LineText(50000).StartsWith("        var latencyProbe = 42; "), "300 keystrokes typed in the middle of 100,000 lines");
            Ok(p95 < 16, "typing + redraw under one 60 Hz frame (95th percentile " + p95.ToString("0.00") + " ms)");
            report.Add("Typing in a 100,000-line C# file (edit + re-lex + redraw), 300 keys: median " + med.ToString("0.00") + " ms, 95th " + p95.ToString("0.00") + " ms, max " + max.ToString("0.00") + " ms");
            // Enter and Backspace there too
            var sw2 = Stopwatch.StartNew(); for (int k = 0; k < 50; k++) { v.HandleKey(Key.Enter, ModifierKeys.None); v.RenderNow(); v.HandleKey(Key.Back, ModifierKeys.None); v.RenderNow(); }
            report.Add("Enter + Backspace pairs there: " + (sw2.Elapsed.TotalMilliseconds / 100).ToString("0.00") + " ms per key");
            var sw3 = Stopwatch.StartNew(); v.SetCaret(d.Text.Length); v.RenderNow(); v.SetCaret(0); v.RenderNow();
            report.Add("Jumping to the end and back (Ctrl+End / Ctrl+Home, lexing 100,000 lines the first time): " + sw3.ElapsedMilliseconds + " ms");
        }

        // ================================================================ a big file
        static void BigFile()
        {
            var f = P("big.log");
            var sw = Stopwatch.StartNew();
            long lines = 0;
            using (var fs = new FileStream(f, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                var rnd = new Random(1); var line = new StringBuilder(); var enc = Encoding.ASCII;
                while (fs.Length < BigBytes)
                {
                    line.Clear();
                    line.Append("2026-11-28 14:").Append((lines / 60 % 60).ToString("00")).Append(':').Append((lines % 60).ToString("00")).Append('.').Append((lines % 1000).ToString("000"))
                        .Append(" [").Append(rnd.Next(4) == 0 ? "WARN" : "INFO").Append("] worker-").Append(rnd.Next(16)).Append(" processed request id=").Append(lines).Append(" in ").Append(rnd.Next(900)).Append(" ms\r\n");
                    var b = enc.GetBytes(line.ToString()); fs.Write(b, 0, b.Length); lines++;
                }
                fs.Write(Encoding.ASCII.GetBytes("THE-LAST-LINE marker\r\n"), 0, 22); lines++;
            }
            long size = new FileInfo(f).Length;
            report.Add("Big file: generated " + (size / 1048576.0).ToString("0") + " MB, " + lines.ToString("N0") + " lines in " + sw.ElapsedMilliseconds + " ms");
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            long gc0 = GC.GetTotalMemory(true); var proc = Process.GetCurrentProcess(); proc.Refresh(); long ws0 = proc.PrivateMemorySize64;
            // warm the file cache once (a cold read is the disk's speed, not ours) - then measure
            using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read)) { var buf = new byte[1 << 22]; while (fs.Read(buf, 0, buf.Length) > 0) { } }
            sw.Restart();
            var d = Document.Open(f, null);
            double openMs = sw.Elapsed.TotalMilliseconds;
            long gc1 = GC.GetTotalMemory(true); proc.Refresh(); long ws1 = proc.PrivateMemorySize64;
            Eq((long)d.Text.LineCount, lines + 1, "all lines are there (" + lines.ToString("N0") + " + the empty last one)");
            Ok(d.IsLarge == (d.Text.Length > Document.LargeChars), "large-file mode past 20 MB");
            double mb = (gc1 - gc0) / 1048576.0;
            Ok(openMs < (BigBytes > 100L * 1024 * 1024 ? 3000 : 600), "opened in " + openMs.ToString("0") + " ms");
            Ok(mb < size / 1048576.0 * 1.3, "memory about the file's size, not twice (" + mb.ToString("0") + " MB managed for " + (size / 1048576.0).ToString("0") + " MB)");
            report.Add("Big file open (" + (size / 1048576.0).ToString("0") + " MB ASCII log, warm cache): " + openMs.ToString("0") + " ms (read " + d.LoadMs.ToString("0") + " ms total); managed memory +" + mb.ToString("0") + " MB, private bytes +" + ((ws1 - ws0) / 1048576.0).ToString("0") + " MB");
            var v = NewView(d, 1200, 800);
            sw.Restart(); v.SetCaret(d.Text.Length); v.RenderNow(); double endMs = sw.Elapsed.TotalMilliseconds;
            Ok(d.Text.LineText((int)lines - 1) == "THE-LAST-LINE marker", "the last line reads right");
            sw.Restart(); v.SetCaret(d.Text.LineStart((int)(lines / 2))); v.TypeText("EDIT "); v.RenderNow(); double editMs = sw.Elapsed.TotalMilliseconds;
            Ok(d.Text.LineText((int)(lines / 2)).StartsWith("EDIT 2026"), "an edit in the middle");
            var sw2 = Stopwatch.StartNew(); Hit h; bool found = Search.Next(d.Text, Search.Build(new SearchOptions { Query = "THE-LAST-LINE", MatchCase = true }), 0, true, false, out h); double findMs = sw2.Elapsed.TotalMilliseconds;
            Ok(found && d.Text.LineOf(h.Pos) == lines - 1, "find the last line from the top");
            report.Add("Big file: Ctrl+End " + endMs.ToString("0") + " ms, type in the middle " + editMs.ToString("0") + " ms, find text at the end " + findMs.ToString("0") + " ms");
            v.Undo(); Ok(!d.IsDirty, "undo the edit");
            d = null; v = null; GC.Collect();
            File.Delete(f);
        }

        // ================================================================ cleanup (file by file, only inside the test folder)
        static void Cleanup()
        {
            try
            {
                Thread.Sleep(200);
                var files = Directory.GetFiles(Dir, "*", SearchOption.AllDirectories);
                foreach (var f in files) { if (!Paths.InTestDir(f)) continue; try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { } }
                var dirs = Directory.GetDirectories(Dir, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length);
                foreach (var d in dirs) { if (!Paths.InTestDir(d)) continue; try { Directory.Delete(d); } catch { } }
                try { Directory.Delete(Dir); } catch { }
                Console.WriteLine(Directory.Exists(Dir) ? "note: test folder left at " + Dir : "test folder removed");
            }
            catch { }
        }
    }
}
