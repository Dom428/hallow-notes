// Hallow Notes 1.2 tests: the new languages and user-defined language files, bookmarks, compare + merge, saved macros, HTML encode /
// decode and more hashes, the Ctrl+D choice, the session keeping the horizontal scroll and bookmarks. Same rules as NotesTests.cs:
// made-up text only, everything written is inside the test folder, a fake clipboard, no window shown.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Input;

namespace HallowNotes.Tests
{
    public static partial class Run
    {
        // ================================================================ v1.2: languages
        static void Languages12()
        {
            L("Main.java", 0, "Lantern", TK.Comment); L("Main.java", 1, "package", TK.Keyword); L("Main.java", 2, "@FunctionalInterface", TK.Attr); L("Main.java", 4, "80", TK.Number);
            L("Main.java", 5, "String", TK.Type); L("Main.java", 5, "glow", TK.Function); L("Main.java", 7, "\"glowing ", TK.String); L("Main.java", 6, "block", TK.Comment);
            L("main.go", 1, "package", TK.Keyword); L("main.go", 2, "\"fmt\"", TK.String); L("main.go", 3, "func", TK.Keyword); L("main.go", 3, "int", TK.Type); L("main.go", 5, "line", TK.String); L("main.go", 3, "glow", TK.Function);
            L("lib.rs", 1, "#[derive", TK.Preproc); L("lib.rs", 2, "'a", TK.Attr); L("lib.rs", 2, "name", TK.Text); L("lib.rs", 2, "u8", TK.Type); L("lib.rs", 4, "'x'", TK.String); L("lib.rs", 5, "println!", TK.Preproc); L("lib.rs", 3, "fn", TK.Keyword);
            L("index.php", 0, "php", TK.Keyword); L("index.php", 2, "hash", TK.Comment); L("index.php", 3, "$level", TK.Variable); L("index.php", 4, "\"warm", TK.String); L("index.php", 5, "strlen", TK.Type); L("index.php", 3, "function", TK.Keyword);
            L("lamp.rb", 1, "class", TK.Keyword); L("lamp.rb", 3, "@level", TK.Attr); L("lamp.rb", 4, "\"warm", TK.String); L("lamp.rb", 7, "block", TK.Comment); L("lamp.rb", 4, "unless", TK.Keyword); L("lamp.rb", 9, "end", TK.Keyword);
            L("deploy.sh", 0, "#!/bin", TK.Comment); L("deploy.sh", 3, "if", TK.Keyword); L("deploy.sh", 3, "-z", TK.Attr); L("deploy.sh", 6, "$(ls", TK.Variable); L("deploy.sh", 7, "$#", TK.Variable); L("deploy.sh", 7, "$?", TK.Variable);
            L("deploy.sh", 6, "grep", TK.Type); L("deploy.sh", 2, "\"lantern", TK.String); L("deploy.sh", 7, "args", TK.Text);
            L("Cargo.toml", 0, "lantern", TK.Comment); L("Cargo.toml", 1, "[package]", TK.Section); L("Cargo.toml", 2, "name", TK.Key); L("Cargo.toml", 2, "\"lantern\"", TK.String); L("Cargo.toml", 3, "1", TK.Number);
            L("Cargo.toml", 5, "warm", TK.String); L("Cargo.toml", 7, "true", TK.Keyword); L("Cargo.toml", 8, "[dependencies]", TK.Section);
            L("Main.kt", 2, "fun", TK.Keyword); L("Main.kt", 1, "@JvmStatic", TK.Attr); L("Main.kt", 2, "Int", TK.Type); L("Main.kt", 4, "line", TK.String); L("Main.kt", 3, "val", TK.Keyword);
            L("App.swift", 1, "import", TK.Keyword); L("App.swift", 2, "#if", TK.Preproc); L("App.swift", 3, "@main", TK.Attr); L("App.swift", 4, "Int", TK.Type); L("App.swift", 4, "80", TK.Number); L("App.swift", 5, "\"warm\"", TK.String);
            L("main.dart", 1, "@override", TK.Attr); L("main.dart", 2, "Future", TK.Type); L("main.dart", 2, "async", TK.Keyword); L("main.dart", 4, "line", TK.String); L("main.dart", 5, "print", TK.Type);
            L("Dockerfile", 0, "lantern", TK.Comment); L("Dockerfile", 1, "FROM", TK.Keyword); L("Dockerfile", 1, "AS", TK.Keyword); L("Dockerfile", 3, "$LEVEL", TK.Variable); L("Dockerfile", 5, "\"warm\"", TK.String); L("Dockerfile", 6, "ENTRYPOINT", TK.Keyword);
            L("Makefile", 0, "lantern", TK.Comment); L("Makefile", 2, "$(BUILD)", TK.Variable); L("Makefile", 3, "ifeq", TK.Keyword); L("Makefile", 5, "endif", TK.Keyword); L("Makefile", 7, "$@", TK.Variable);
            L("tool.pl", 1, "use", TK.Keyword); L("tool.pl", 2, "$level", TK.Variable); L("tool.pl", 3, "sub", TK.Keyword); L("tool.pl", 5, "docs", TK.Comment); L("tool.pl", 7, "print", TK.Keyword);
            // file names and extensions
            Func<string, string> lang = f => Languages.ForFile(f).Name;
            Eq(lang(@"C:\src\Dockerfile"), "Dockerfile", "Dockerfile (no extension) is found by its name");
            Eq(lang("dockerfile.dev"), "Dockerfile", "dockerfile.dev too");
            Eq(lang("GNUmakefile"), "Makefile", "GNUmakefile is a Makefile");
            Eq(lang("x.toml"), "TOML", ".toml is TOML now (was INI)");
            Eq(lang("x.ini"), "INI", ".ini is still INI");
            Eq(lang(@"C:\home\.bashrc"), "Bash / shell", ".bashrc is shell");
            Eq(lang("Gemfile"), "Ruby", "Gemfile is Ruby");
            Eq(lang("a.KT"), "Kotlin", "extensions ignore case (Kotlin)");
            Eq(lang("readme"), "Plain text", "an unknown name is plain text");
            var names = new[] { "C#", "C/C++", "Java", "JavaScript / TypeScript", "Python", "PowerShell", "Bash / shell", "Go", "Rust", "PHP", "Ruby", "SQL", "XML / HTML", "CSS", "JSON", "YAML", "TOML", "INI", "Markdown", "Lua", "Kotlin", "Swift", "Batch", "Dockerfile" };
            Ok(names.All(n => Languages.ByName(n) != null), "every language in the 1.2 list is there (" + names.Length + " named + Dart, Makefile, Perl)");
            Ok(Languages.All.Count(l => l.Lexer != null && !l.User) >= 25, "25+ built-in languages (" + Languages.All.Count(l => l.Lexer != null && !l.User) + ")");
            Ok(Languages.All.Last() == Languages.Plain, "plain text stays last in the list");
        }

        // ================================================================ v1.2: user-defined languages
        static void UserLanguageTests()
        {
            string err;
            var l = UserLanguages.Parse(UserLanguages.Example, out err);
            Ok(l != null && err == null && l.User && l.Name == "Lantern Script", "the example file is a valid language");
            Ok(l.Ext.Contains(".lan") && l.Ext.Contains(".lantern") && l.Names.Contains("lanternfile"), "its extensions and file names");
            Func<string, int, string, TK> kind = (text, line, what) =>
            {
                var lines = text.Split('\n'); int st = 0; List<Tok> toks = null;
                for (int i = 0; i <= line; i++) { toks = new List<Tok>(); st = l.Lexer.Lex(lines[i], st, toks); }
                int at = lines[line].IndexOf(what, StringComparison.Ordinal); if (at < 0) return (TK)255;
                foreach (var t in toks) if (at >= t.Start && at < t.Start + t.Len) return t.Kind;
                return TK.Text;
            };
            var code = "local x = 1 -- note\n--[[ block\nstill ]] if x then return \"s\" end\nlocal s = [[multi\nline]]\nprint($name, @deco, true)";
            Eq(kind(code, 0, "local"), TK.Keyword, "user keywords"); Eq(kind(code, 0, "note"), TK.Comment, "user line comment"); Eq(kind(code, 0, "1"), TK.Number, "numbers");
            Eq(kind(code, 2, "still"), TK.Comment, "user block comment over lines"); Eq(kind(code, 2, "if"), TK.Keyword, "and after it ends");
            Eq(kind(code, 2, "\"s\""), TK.String, "user strings"); Eq(kind(code, 4, "line"), TK.String, "user multi-line string");
            Eq(kind(code, 5, "$name"), TK.Variable, "$variables when asked"); Eq(kind(code, 5, "@deco"), TK.Attr, "@decorators when asked"); Eq(kind(code, 5, "true"), TK.Number, "constants");
            Ok(UserLanguages.Parse("extensions = .x", out err) == null && err.Contains("name"), "a file without a name is refused with the reason");
            Ok(UserLanguages.Parse("name = Nothing", out err) == null && err.Contains("extensions"), "a file without extensions is refused with the reason");
            var ci = UserLanguages.Parse("name = Shouty\nextensions = shout\ncase insensitive = yes\nkeywords = BEGIN END", out err);
            var toks2 = new List<Tok>(); ci.Lexer.Lex("begin x end", 0, toks2);
            Ok(ci.Ext[0] == ".shout" && toks2.Count(t => t.Kind == TK.Keyword) == 2, "an extension without a dot works; case-insensitive keywords");
            // the folder: loaded, takes over its extensions, broken files reported (not thrown)
            var dir = P("udl"); Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "lantern.lang"), UserLanguages.Example);
            File.WriteAllText(Path.Combine(dir, "broken.lang"), "this is not a language");
            File.WriteAllText(Path.Combine(dir, "mine.lang"), "name = My INI\nextensions = .ini\nline comment = //");
            int n = Languages.LoadUser(dir);
            Eq(n, 2, "two user languages loaded");
            Eq(Languages.UserErrors.Count, 1, "the broken file is reported");
            Eq(Languages.ForFile("glow.lan").Name, "Lantern Script", "a user extension opens with the user language");
            Eq(Languages.ForFile("Lanternfile").Name, "Lantern Script", "and a user file name");
            Eq(Languages.ForFile("a.ini").Name, "My INI", "a user language can take over a built-in extension");
            Ok(Languages.All.Last() == Languages.Plain && Languages.All.Count(x => x.User) == 2, "user languages sit before plain text");
            Eq(Languages.LoadUser(dir), 2, "loading again replaces them (no duplicates)");
            Eq(Languages.All.Count(x => x.User), 2, "still two");
            // the window: a new language file is made in the languages folder, and saving one there reloads
            Languages.LoadUser(null);
            Ok(Languages.All.Count(x => x.User) == 0 && Languages.ForFile("a.ini").Name == "INI", "unloading puts the built-in INI back");
            var w = new MainWindow(new NotesSettings(), false);
            var f = w.NewUserLanguage();
            Ok(f != null && Paths.InTestDir(f) && f.StartsWith(Languages.UserDir) && File.Exists(f), "New language file: an example in the languages folder (test folder)");
            Ok(w.Active.Doc.FilePath == f, "and it's open in a tab");
            var v = w.ActiveView; var tx = v.Document.Text;
            int ln = Enumerable.Range(0, tx.LineCount).First(i => tx.GetText(tx.LineStart(i), tx.LineLength(i)).StartsWith("name ="));
            v.Select(tx.LineStart(ln), tx.LineEnd(ln)); v.TypeText("name = Glow Lang");
            Ok(w.SaveTo(w.Active, f), "save it");
            Ok(Languages.ByName("Glow Lang") != null && Languages.ByName("Glow Lang").User, "saving a .lang in the folder loads it right away");
            var f2 = w.NewUserLanguage();
            Ok(f2 != f && File.Exists(f) && File.Exists(f2), "a second new file never overwrites the first");
            w.Quit();
            Languages.LoadUser(null);
        }

        // ================================================================ v1.2: bookmarks
        static void BookmarkTests()
        {
            var d = new Document("l0\nl1\nl2\nl3\nl4\nl5\n") { Eol = Eol.LF };
            Ok(d.ToggleBookmark(2) && d.ToggleBookmark(4), "two bookmarks");
            Ok(!d.ToggleBookmark(4) && d.Bookmarks.SequenceEqual(new[] { 2 }), "toggling again removes one");
            d.ToggleBookmark(4);
            d.Insert(0, "new\n");
            Ok(d.Bookmarks.SequenceEqual(new[] { 3, 5 }), "a line added above moves them down");
            d.Delete(d.Text.LineStart(1), d.Text.LineStart(2) - d.Text.LineStart(1));
            Ok(d.Bookmarks.SequenceEqual(new[] { 2, 4 }), "a line removed above moves them up");
            d.Insert(d.Text.LineStart(2), "\n");
            Ok(d.Bookmarks.SequenceEqual(new[] { 3, 5 }), "Enter at the start of a bookmarked line pushes the bookmark down with its text");
            Eq(d.Text.GetText(d.Text.LineStart(3), 2), "l2", "(it's still on l2)");
            d.Undo();
            Ok(d.Bookmarks.SequenceEqual(new[] { 2, 4 }), "undo moves it back");
            Eq(d.NextBookmark(2, true), 4, "next bookmark"); Eq(d.NextBookmark(4, true), 2, "next wraps around");
            Eq(d.NextBookmark(2, false), 4, "previous wraps around"); Eq(d.NextBookmark(3, false), 2, "previous");
            d.Delete(d.Text.LineStart(1), d.Text.LineStart(3) - d.Text.LineStart(1));
            Ok(d.Bookmarks.SequenceEqual(new[] { 1, 2 }), "a bookmarked line that's deleted lands on the line that took its place");
            d.SetBookmarks(new[] { 99, 1, 1, -3 });
            Ok(d.Bookmarks.SequenceEqual(new[] { 1 }), "out-of-range and duplicate lines are dropped");
            // the window: Ctrl+F2 / F2 / Shift+F2 / Ctrl+Shift+F2 (with undo), the jump list
            var w = new MainWindow(new NotesSettings(), false);
            var wd = new Document("alpha\nbeta\ngamma\ndelta\nepsilon\n") { Eol = Eol.LF }; w.AddTab(wd, true); var v = w.ActiveView;
            v.SetCaret(wd.Text.LineStart(1)); w.Command(Key.F2, true, false, false);
            v.SetCaret(wd.Text.LineStart(3)); w.Command(Key.F2, true, false, false);
            Ok(wd.Bookmarks.SequenceEqual(new[] { 1, 3 }), "Ctrl+F2 toggles a bookmark on the caret's line");
            v.SetCaret(0); w.Command(Key.F2, false, false, false); Eq(v.CaretLine, 1, "F2 jumps to the next bookmark");
            w.Command(Key.F2, false, false, false); Eq(v.CaretLine, 3, "and the next");
            w.Command(Key.F2, false, true, false); Eq(v.CaretLine, 1, "Shift+F2 goes back");
            var list = w.BookmarkList();
            Ok(list.Count == 2 && list[0] == "Line 2:  beta" && list[1] == "Line 4:  delta", "the jump list shows each bookmarked line with its text");
            w.Command(Key.F2, true, true, false);
            Ok(wd.Bookmarks.Count == 0 && w.InfoText != null && w.InfoText.Contains("Removed 2"), "Ctrl+Shift+F2 clears them and says how many");
            Ok(w.StatusJson().Contains("\"bookmarks\":0"), "status.json counts bookmarks (a number only)");
            w.Quit();
        }

        // ================================================================ v1.2: compare + merge
        static void MergeTests()
        {
            // ReplaceLines: middle, end, append, delete, with the document's line endings
            var d = new Document("a\r\nb\r\nc") { Eol = Eol.CRLF };
            DiffView.ReplaceLines(d, 1, 1, new[] { "B", "B2" }); Eq(d.Text.GetText(), "a\r\nB\r\nB2\r\nc", "replace a middle line (CRLF kept)");
            DiffView.ReplaceLines(d, 3, 1, new[] { "C" }); Eq(d.Text.GetText(), "a\r\nB\r\nB2\r\nC", "replace the last line");
            DiffView.ReplaceLines(d, 4, 0, new[] { "D" }); Eq(d.Text.GetText(), "a\r\nB\r\nB2\r\nC\r\nD", "append after the end");
            DiffView.ReplaceLines(d, 3, 2, new string[0]); Eq(d.Text.GetText(), "a\r\nB\r\nB2", "delete lines at the end (and the break before them)");
            DiffView.ReplaceLines(d, 0, 1, new string[0]); Eq(d.Text.GetText(), "B\r\nB2", "delete the first line");
            DiffView.ReplaceLines(d, 0, 0, new[] { "z" }); Eq(d.Text.GetText(), "z\r\nB\r\nB2", "insert at the top");
            // a compare tab between two open tabs
            var w = new MainWindow(new NotesSettings(), false);
            var left = new Document("one\ntwo\nthree\nfour\nfive\n") { Eol = Eol.LF, FilePath = P("left.txt") };
            var right = new Document("one\nTWO\nthree\nfive\nsix\n") { Eol = Eol.LF, FilePath = P("right.txt") };
            var lt = w.AddTab(left, false); var rt = w.AddTab(right, false);
            var ct = w.Compare(lt, rt); var dv = ct.Diff;
            Eq(dv.Result.Hunks, 3, "three differences");
            Ok(dv.ToLeftBtn.IsEnabled && dv.ToRightBtn.IsEnabled, "both sides can take a change");
            dv.Go(true); Eq(dv.CurrentRow, 1, "F8 goes to the first change");
            Ok(w.Command(Key.Right, false, false, true), "Alt+Right copies it");
            Eq(right.Text.GetText(), "one\ntwo\nthree\nfive\nsix\n", "the right tab got the left's line");
            Ok(right.IsDirty && !left.IsDirty, "only the right tab changed (unsaved)");
            Eq(dv.Result.Hunks, 2, "the compare is redone: two differences left");
            Ok(w.Command(Key.Z, true, false, false), "Ctrl+Z in the compare tab");
            Eq(right.Text.GetText(), "one\nTWO\nthree\nfive\nsix\n", "undoes the copy in the right tab");
            Eq(dv.Result.Hunks, 3, "and the compare shows it again");
            // "four" only on the left: copying it to the right inserts it; copying the gap to the left deletes it
            dv.Go(true);
            Eq(dv.Result.Rows[dv.CurrentRow].Kind, DiffKind.Removed, "the second change is a line only on the left");
            Eq(w.CopyChange(true), null, "copy it to the right");
            Eq(right.Text.GetText(), "one\nTWO\nthree\nfour\nfive\nsix\n", "inserted in the right place");
            dv.Go(true); Eq(w.CopyChange(false), null, "copy the last change to the left");
            Eq(left.Text.GetText(), "one\ntwo\nthree\nfour\nfive\nsix\n", "the left got the line that was only on the right");
            dv.Jump(1); w.CopyChange(false);
            Ok(dv.Result.Identical && left.Text.GetText() == right.Text.GetText(), "after copying everything across the two are identical");
            Ok(w.Active == ct && w.CopyChange(true) != null, "with no change under the caret nothing is copied");
            // edits made in the tabs show up when the compare tab is opened again
            w.Activate(lt); w.ActiveView.SetCaret(0); w.ActiveView.TypeText("zero\n");
            w.Activate(ct); Eq(dv.Result.Hunks, 1, "the compare refreshes after the tabs are edited");
            // a closed tab can't be merged into
            w.CloseTab(rt, false); w.Activate(ct); dv.Go(true);
            Ok(w.CopyChange(true) != null && left.Text.GetText().StartsWith("zero"), "copying into a closed tab is refused");
            // compare with the saved file: the saved side can't be changed, "yours" can (= revert a change)
            var f = P("disk.txt"); File.WriteAllText(f, "keep\nold line\nend\n");
            w.OpenFile(f, 0, 0, 0); var dt = w.Active; var dd = dt.Doc;
            w.ActiveView.SetCaret(dd.Text.LineStart(1)); w.ActiveView.Select(dd.Text.LineStart(1), dd.Text.LineEnd(1)); w.ActiveView.TypeText("new line");
            typeof(MainWindow).GetMethod("CompareWithDisk", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w, null);
            var ddv = w.Active.Diff;
            Ok(ddv != null && ddv.LeftDoc == null && !ddv.ToLeftBtn.IsEnabled && ddv.ToRightBtn.IsEnabled, "compare with the saved file: only your side takes changes");
            ddv.Go(true);
            Ok(w.CopyChange(false) != null && File.ReadAllText(f) == "keep\nold line\nend\n", "the saved file is never written");
            Eq(w.CopyChange(true), null, "copy the saved line into your tab");
            Eq(dd.Text.GetText(), "keep\nold line\nend\n", "= reverting that change");
            w.Quit();
            // random: copying every change one way makes the sides equal (200 cases)
            var rnd = new Random(12); bool allEqual = true, rightUntouched = true;
            for (int it = 0; it < 200 && allEqual; it++)
            {
                Func<string> gen = () => { var sb = new StringBuilder(); int n = rnd.Next(0, 12); for (int k = 0; k < n; k++) sb.Append("abcde"[rnd.Next(5)]).Append(k < n - 1 || rnd.Next(2) == 0 ? "\n" : ""); return sb.ToString(); };
                var a = new Document(gen()) { Eol = Eol.LF }; var b = new Document(gen()) { Eol = Eol.LF }; var bText = b.Text.GetText();
                var v2 = new DiffView("a.txt", a.Text.GetText(), a, "b.txt", bText, b, "", 13);
                for (int guard = 0; guard < 40 && !v2.Result.Identical; guard++)
                {
                    int k = v2.Result.Rows.FindIndex(r => r.Kind != DiffKind.Same); v2.Jump(k);
                    if (v2.CopyChange(false) != null) break;
                }
                if (a.Text.GetText() != b.Text.GetText()) allEqual = false;
                if (b.Text.GetText() != bText) rightUntouched = false;
            }
            Ok(allEqual, "random texts: copying every change to the left makes the left equal the right");
            Ok(rightUntouched, "and the right side is never touched");
        }

        // ================================================================ v1.2: saved macros
        static void SavedMacroTests()
        {
            var s = new NotesSettings();
            var w = new MainWindow(s, false);
            var d = new Document("apple\nbanana\ncherry\ndate\n") { Eol = Eol.LF }; w.AddTab(d, true); var v = w.ActiveView; v.SetCaret(0);
            Ok(!w.SaveMacroAs("Nothing", true), "nothing to save before a macro is recorded");
            w.ToggleRecord(); v.TypeText("- "); v.HandleKey(Key.Down, ModifierKeys.None); v.HandleKey(Key.Home, ModifierKeys.None); w.ToggleRecord();
            Ok(w.SaveMacroAs("Bullets", true), "save the macro as \"Bullets\"");
            Ok(!w.SaveMacroAs("bullets", false), "a taken name isn't replaced unless asked");
            var back = NotesSettings.Load();
            Ok(back.Macros.Count == 1 && back.Macros[0].Name == "Bullets" && back.Macros[0].Steps.Count == 3, "kept in settings.json (3 steps)");
            Ok(Paths.InTestDir(NotesSettings.FilePath), "(the test folder's settings.json)");
            var m = s.Macros[0];
            Eq(Macro.Describe(m, 6), "type \"- \", Down, Home", "a readable description for the list");
            Eq(w.PlaySaved(m, 2), 2, "play a saved macro 2 times");
            Eq(d.Text.GetText(), "- apple\n- banana\n- cherry\ndate\n", "it ran twice from the caret");
            int n = w.PlaySaved(m, -1);
            Eq(d.Text.GetText(), "- apple\n- banana\n- cherry\n- date\n", "play to the end of the file");
            Eq(n, 1, "and it stopped there");
            // load as the current macro, rename, delete
            w.Macro.Steps.Clear(); w.Macro.LoadFrom(m); Eq(w.Macro.Steps.Count, 3, "make a saved macro the current one");
            w.ToggleRecord(); v.TypeText("x"); w.ToggleRecord(); w.SaveMacroAs("Second", true);
            Ok(!w.RenameMacro(m, "second"), "rename to a taken name is refused");
            Ok(w.RenameMacro(m, "Bullet list") && NotesSettings.Load().Macros.Any(x => x.Name == "Bullet list"), "rename (saved)");
            w.DeleteMacro(m);
            Ok(s.Macros.Count == 1 && NotesSettings.Load().Macros.Count == 1, "delete (saved)");
            Ok(w.StatusJson().Contains("\"savedMacros\":1"), "status.json counts saved macros");
            // the Macros settings page builds with and without macros
            var sw = new SettingsWindow(w); sw.Go("macros"); Eq(sw.CurrentPage, "macros", "the Macros settings page");
            s.Macros.Clear(); sw.Go("macros"); Eq(sw.CurrentPage, "macros", "and with none saved");
            sw.Close();
            // an older settings.json (no Macros, no CtrlDNext) loads with safe defaults
            var old = P("old-settings.json"); File.WriteAllText(old, "{\"Look\":\"dark\",\"FontSize\":14,\"Recent\":[]}");
            var os = Json.Load<NotesSettings>(old); os.Fix();
            Ok(os != null && os.Macros != null && os.Macros.Count == 0 && !os.CtrlDNext && os.FontSize == 14, "a 1.1 settings.json loads (no macros, Ctrl+D duplicates)");
            var broken = P("broken-settings.json"); File.WriteAllText(broken, "{\"Macros\":[{\"Name\":\"x\",\"Steps\":null},{\"Name\":\"\"},null]}");
            var bs = Json.Load<NotesSettings>(broken); bs.Fix();
            Ok(bs.Macros.Count == 1 && bs.Macros[0].Steps != null, "odd macro entries are cleaned up");
            w.Quit();
        }

        // ================================================================ v1.2: small tools, Ctrl+D, session
        static void Tools12()
        {
            Eq(TextTools.HtmlEncode("<a href=\"x\">Tom & 'Jo'</a>"), "&lt;a href=&quot;x&quot;&gt;Tom &amp; &#39;Jo&#39;&lt;/a&gt;", "HTML encode");
            Eq(TextTools.HtmlDecode("&lt;p&gt;caf&eacute; &amp; &#x41;&#66;&quot;"), "<p>café & AB\"", "HTML decode (named and numeric entities)");
            Eq(TextTools.Hash("abc", "SHA-1"), "a9993e364706816aba3e25717850c26c9cd0d89d", "SHA-1 of abc");
            Ok(TextTools.Hash("abc", "SHA-512").StartsWith("ddaf35a193617aba") && TextTools.Hash("abc", "SHA-512").Length == 128, "SHA-512 of abc");
            Eq(TextTools.Hash("abc", "SHA-256"), "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "SHA-256 still the default");
            var w = new MainWindow(new NotesSettings(), false);
            var d = new Document("<b>") { Eol = Eol.LF }; w.AddTab(d, true); w.ActiveView.SelectAll();
            w.Transform(w.ActiveView, TextTools.HtmlEncode, false); Eq(d.Text.GetText(), "&lt;b&gt;", "HTML encode on the selection");
            w.ActiveView.SelectAll(); Eq(w.ShowHash("SHA-1"), TextTools.Hash("&lt;b&gt;", "SHA-1"), "hash of the selection (SHA-1)");
            w.Quit();
            // Ctrl+D: Notepad++ by default, VS Code when chosen
            var cd = new Document("cat dog cat dog cat\n") { Eol = Eol.LF }; var v = NewView(cd);
            EditorView.CtrlDNext = false;
            v.SetCaret(1); v.HandleKey(Key.D, ModifierKeys.Control);
            Eq(cd.Text.GetText(), "cat dog cat dog cat\ncat dog cat dog cat\n", "Ctrl+D duplicates the line (default, like 1.1)");
            v.Undo(); v.SetCaret(1);
            EditorView.CtrlDNext = true;
            v.HandleKey(Key.D, ModifierKeys.Control); v.HandleKey(Key.D, ModifierKeys.Control); v.HandleKey(Key.D, ModifierKeys.Control);
            Ok(v.Sels.Count == 3 && v.Sels.All(x => cd.Text.GetText(x.Start, x.End - x.Start) == "cat"), "with the setting on, Ctrl+D selects the word, then each next match");
            v.TypeText("cow");
            Eq(cd.Text.GetText(), "cow dog cow dog cow\n", "and typing goes to every caret");
            v.HandleKey(Key.Escape, ModifierKeys.None); v.HandleKey(Key.D, ModifierKeys.Control | ModifierKeys.Shift);
            Eq(cd.Text.LineCount, 3, "Ctrl+Shift+D duplicates then");
            EditorView.CtrlDNext = false;
            var sw = new MainWindow(new NotesSettings { CtrlDNext = true }, false);
            Ok(EditorView.CtrlDNext, "the setting is applied by the window"); sw.Quit();
            var sw2 = new MainWindow(new NotesSettings(), false); Ok(!EditorView.CtrlDNext, "and off again by default"); sw2.Quit();
        }
        static void Session12()
        {
            if (Directory.Exists(Paths.Backup)) foreach (var x in Directory.GetFiles(Paths.Backup)) if (Paths.InTestDir(x)) File.Delete(x);
            if (File.Exists(Paths.Session)) File.Delete(Paths.Session);
            var f = P("wide.txt"); File.WriteAllText(f, string.Join("\r\n", Enumerable.Range(0, 60).Select(i => "line " + i + " " + new string('x', 400))));
            var w = new MainWindow(new NotesSettings(), false);
            w.OpenFile(f, 30, 1, 0);
            var t = w.Active; var v = w.ActiveView;
            t.Doc.ToggleBookmark(5); t.Doc.ToggleBookmark(40);
            v.HOffset = 250; v.ScrollToLine(20, 0);
            var un = w.NewTab(); w.ActiveView.TypeText("unsaved\nwith a bookmark"); un.Doc.ToggleBookmark(1);
            w.BackupNow(true); w.Quit();
            var w2 = new MainWindow(new NotesSettings(), false); w2.RestoreSession();
            var r = w2.FindTab(Path.GetFullPath(f));
            Ok(r != null && r.Doc.Bookmarks.SequenceEqual(new[] { 5, 40 }), "bookmarks come back with the session");
            w2.Activate(r);
            Ok(Math.Abs(w2.ActiveView.HOffset - 250) < 0.5, "the horizontal scroll comes back (" + w2.ActiveView.HOffset + ")");
            Eq(w2.ActiveView.TopLine, 20, "the vertical scroll too");
            Eq(w2.ActiveView.CaretLine, 29, "and the caret");
            var ru = w2.Tabs.FirstOrDefault(x => x.Doc != null && x.Doc.FilePath == null);
            Ok(ru != null && ru.Doc.IsDirty && ru.Doc.Text.GetText() == "unsaved\r\nwith a bookmark" && ru.Doc.Bookmarks.SequenceEqual(new[] { 1 }), "an unsaved tab keeps its text (from the backup) and bookmark");
            Ok(!File.ReadAllText(Paths.Session).Contains("with a bookmark"), "session.json still holds no text");
            w2.CloseTab(ru, false); w2.Quit();
            // a 1.1 session (no ScrollX, no Bookmarks) restores fine
            File.WriteAllText(Paths.Session, "{\"Active\":0,\"Tabs\":[{\"Path\":\"" + Path.GetFullPath(f).Replace("\\", "\\\\") + "\",\"Caret\":5,\"Anchor\":5,\"Top\":0,\"TabSize\":4,\"InsertSpaces\":true}]}");
            var w3 = new MainWindow(new NotesSettings(), false); w3.RestoreSession();
            Ok(w3.FindTab(Path.GetFullPath(f)) != null && w3.FindTab(Path.GetFullPath(f)).Doc.Bookmarks.Count == 0, "a 1.1 session.json restores (no bookmarks)");
            w3.Quit();
            report.Add("Session 1.2: bookmarks, caret, vertical + horizontal scroll and unsaved text restored");
        }
    }
}
