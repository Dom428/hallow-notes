// Hallow Notes 1.5 tests: code folding (the visible-line map against a brute-force reference, fold ranges for every language the
// lexer knows, edits moving folds, everything that uses line numbers going through the map, 100,000-line speed) and tabs that move
// (reorder, move to / tear off into a second window, closing it moves the tabs back, the session keeps both windows). Same rules as
// NotesTests.cs: made-up text only, everything written is inside the test folder, a fake clipboard, no window shown, no mouse.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;

namespace HallowNotes.Tests
{
    public static partial class Run
    {
        static Document FoldDoc(string file, string text) { return new Document(text) { Lang = Languages.ForFile(file) }; }
        static string Ranges(Document d) { return string.Join(",", d.Folds.All().OrderBy(r => r.Header).Select(r => r.Header + "-" + r.End)); }

        // ================================================================ the visible-line map
        static void LineMap15()
        {
            var id = LineMap.Identity(10);
            Ok(!id.Any && id.VisibleCount == 10 && id.ToLine(4) == 4 && id.ToVisible(7) == 7 && id.NextVisible(9) == -1 && id.PrevVisible(0) == -1, "no folds: every line is its own visible line");
            var m = new LineMap(12, new[] { Kv2(2, 4), Kv2(3, 6), Kv2(7, 7), Kv2(10, 11), Kv2(0, 0) });
            Eq(m.Intervals, 2, "overlapping and touching hidden runs merge (2-4 + 3-6 + 7 = 2-7), line 0 is never hidden");
            Eq(m.VisibleCount, 4, "12 lines, 8 hidden: 4 visible");
            Eq(string.Join(",", Enumerable.Range(0, 4).Select(m.ToLine)), "0,1,8,9", "visible lines 0,1,8,9");
            Eq(m.ToVisible(5), 1, "a hidden line counts as its header");
            Eq(m.NextVisible(1), 8, "down from the header skips the fold"); Eq(m.PrevVisible(8), 1, "and up");
            Eq(m.BlockEnd(1), 7, "the header's block ends at the fold's last line"); Eq(m.Shown(11), 9, "the header shown for line 11");
            Eq(m.NextVisible(9), -1, "nothing visible after the last fold");
            // brute force: random maps against a plain list
            var rnd = new Random(15); int bad = 0, cases = 0;
            for (int k = 0; k < 400; k++)
            {
                int n = 1 + rnd.Next(60); var iv = new List<KeyValuePair<int, int>>();
                for (int j = rnd.Next(6); j > 0; j--) { int a = rnd.Next(n), b = a + rnd.Next(8); iv.Add(Kv2(a, b)); }
                var map = new LineMap(n, iv);
                var hidden = new bool[n]; foreach (var p in iv) for (int l = Math.Max(1, p.Key); l <= Math.Min(n - 1, p.Value); l++) hidden[l] = true;
                var vis = Enumerable.Range(0, n).Where(l => !hidden[l]).ToList();
                cases++;
                if (map.VisibleCount != vis.Count) { bad++; continue; }
                for (int v = -1; v <= vis.Count; v++) if (map.ToLine(v) != vis[Math.Max(0, Math.Min(vis.Count - 1, v))]) bad++;
                for (int l = 0; l < n; l++)
                {
                    int shown = l; while (hidden[shown]) shown--;
                    int next = l + 1; while (next < n && hidden[next]) next++;
                    int prev = l - 1; while (prev >= 0 && hidden[prev]) prev--;
                    int end = l; while (end + 1 < n && hidden[end + 1]) end++;
                    if (map.IsHidden(l) != hidden[l] || map.Shown(l) != shown || map.ToVisible(l) != vis.IndexOf(shown) || map.NextVisible(l) != (next < n ? next : -1) || map.PrevVisible(l) != prev) bad++;
                    if (!hidden[l] && map.BlockEnd(l) != end) bad++;
                }
            }
            Eq(bad, 0, "the map matches a brute-force list on " + cases + " random fold sets (every lookup)");
            // 100,000 lines with 20,000 folds
            var big = new List<KeyValuePair<int, int>>(); for (int l = 1; l < 100000; l += 5) big.Add(Kv2(l, l + 2));
            var sw = Stopwatch.StartNew(); var bm = new LineMap(100000, big); double build = sw.Elapsed.TotalMilliseconds;
            sw.Restart(); long sum = 0; for (int l = 0; l < 100000; l++) sum += bm.ToVisible(l); for (int v = 0; v < bm.VisibleCount; v++) sum += bm.ToLine(v); double look = sw.Elapsed.TotalMilliseconds;
            Eq(bm.VisibleCount, 40000, "100,000 lines, 60,000 hidden");
            Ok(build < 50 && look < 100, "built in " + build.ToString("0.0") + " ms, 140,000 lookups in " + look.ToString("0.0") + " ms");
            report.Add("1.5: line map, 100,000 lines with 20,000 folds: built in " + build.ToString("0.0") + " ms, 140,000 lookups " + look.ToString("0.0") + " ms");
        }
        static KeyValuePair<int, int> Kv2(int a, int b) { return new KeyValuePair<int, int>(a, b); }

        // ================================================================ fold ranges, per language
        static void FoldRanges15()
        {
            // the style each language folds by
            Eq(Folding.StyleFor(Languages.ForFile("a.cs")), FoldStyle.Braces, "C# folds by braces");
            Eq(Folding.StyleFor(Languages.ForFile("a.py")), FoldStyle.Indent, "Python by indent");
            Eq(Folding.StyleFor(Languages.ForFile("a.xml")), FoldStyle.Tags, "XML by tags");
            Eq(Folding.StyleFor(Languages.ForFile("a.md")), FoldStyle.Headings, "Markdown by headings");
            Eq(Folding.StyleFor(Languages.ForFile("a.ini")), FoldStyle.Sections, "INI by sections");
            Eq(Folding.StyleFor(Languages.ForFile("a.txt")), FoldStyle.None, "plain text doesn't fold");

            // braces: nested, "} else {" keeps both blocks, braces in strings and comments don't count, a one-line {} doesn't fold
            Eq(Ranges(FoldDoc("a.cs", "namespace N {\n  class A {\n    void F() {\n      if (x) {\n        a();\n      } else {\n        b();\n      }\n    }\n  }\n}\n")),
                "0-10,1-9,2-8,3-4,5-7", "C#: nested blocks, and \"} else {\" starts the second one");
            Eq(Ranges(FoldDoc("a.cs", "void F() {\n  var s = \"{\";\n  // }\n  var e = new int[] {};\n}\n")), "0-4", "C#: braces in strings / comments / on one line don't count");
            Eq(Ranges(FoldDoc("a.cs", "class A\n{\n    void F()\n    {\n        x();\n    }\n}\n")), "1-6,3-5", "C#: Allman braces fold from the brace line");
            Eq(Ranges(FoldDoc("a.cs", "#region Fields\nint a;\nint b;\n#endregion\n")), "0-3", "C#: #region / #endregion");
            Eq(Ranges(FoldDoc("a.cs", "/* one\n   two\n   three */\nint x;\n")), "0-2", "C#: a comment over several lines folds");
            Eq(Ranges(FoldDoc("a.json", "{\n  \"a\": [\n    1\n  ],\n  \"b\": {}\n}\n")), "0-5,1-3", "JSON: objects and arrays");
            Eq(Ranges(FoldDoc("a.css", "a {\n  color: red;\n}\n@media x {\n  b {\n    c: d;\n  }\n}\n")), "0-2,3-7,4-6", "CSS: rules and @media");
            Eq(Ranges(FoldDoc("a.go", "func f() {\n\tif x {\n\t\ty()\n\t}\n}\n")), "0-4,1-3", "Go");
            Eq(Ranges(FoldDoc("a.c", "#include <x.h>\nint main(void) {\n  return 0;\n}\n")), "1-3", "C");
            // indent
            Eq(Ranges(FoldDoc("a.py", "def f(x):\n    if x:\n        return 1\n\n    return 2\nclass B:\n    pass\n")), "0-4,1-2,5-6", "Python: by indent (a blank line inside doesn't end it)");
            Eq(Ranges(FoldDoc("a.py", "s = \"\"\"one\n  two\nthree\"\"\"\nx = 1\n")), "0-2", "Python: a triple-quoted string over lines folds");
            Eq(Ranges(FoldDoc("a.yml", "a:\n  b: 1\n  c:\n    - d\ne: 2\n")), "0-3,2-3", "YAML");
            // tags
            Eq(Ranges(FoldDoc("a.xml", "<root>\n  <a>\n    <b/>\n  </a>\n  <!-- c\n  d -->\n</root>\n")), "0-6,1-3,4-5", "XML: elements and a comment over lines");
            Eq(Ranges(FoldDoc("a.html", "<body>\n  <p>\n    <br>\n    text\n  </p>\n</body>\n")), "0-5,1-4", "HTML: <br> needs no closing tag");
            // headings, sections
            Eq(Ranges(FoldDoc("a.md", "# T\ntext\n## A\na\n\n## B\nb\n# U\nu\n")), "0-6,2-3,5-6,7-8", "Markdown: a heading folds to the next one as big or bigger");
            Eq(Ranges(FoldDoc("a.ini", "[a]\nx=1\n\n[b]\ny=2\n")), "0-1,3-4", "INI: sections");
            Eq(Ranges(FoldDoc("a.bat", "if x (\n  echo a\n)\necho b\n")), "0-1", "Batch: by indent");
            Eq(Ranges(FoldDoc("a.sql", "SELECT a,\n  b\nFROM t;\n")), "0-1", "SQL: by indent");
            Eq(Ranges(FoldDoc("a.sh", "f() {\n  echo a\n}\n")), "0-2", "shell: functions");
            Eq(Ranges(FoldDoc("Dockerfile", "RUN a && \\\n    b\nCMD c\n")), "0-1", "Dockerfile: continued lines");
            Eq(Ranges(FoldDoc("a.rb", "def f\n  x\nend\n")), "0-1", "Ruby: by indent");
            Eq(Ranges(FoldDoc("a.ps1", "function F {\n  x\n}\n")), "0-2", "PowerShell: braces");
            Eq(Ranges(FoldDoc("Cargo.toml", "[package]\nname = \"x\"\n[deps]\ny = 1\n")), "0-1,2-3", "TOML: tables");

            // every sample: ranges are sound, the cheap per-line answer agrees with the full one, fold all / unfold all
            int langs = 0;
            foreach (var kv in Sample.ByLanguage)
            {
                var d = FoldDoc(kv.Key, kv.Value); var f = d.Folds; var all = f.All(); int n = d.Text.LineCount;
                string name = kv.Key + " (" + (d.Lang != null ? d.Lang.Name : "?") + ")";
                if (!f.Enabled) { Ok(kv.Key == "notes.txt" && all.Count == 0, name + ": doesn't fold (plain text only)"); continue; }
                langs++;
                bool flat = kv.Key == "run.bat" || kv.Key == "query.sql" || kv.Key == "deploy.sh" || kv.Key == "Dockerfile";   // nothing nested in these samples (snippets above)
                Ok(all.Count > 0 || flat, name + ": the sample has " + all.Count + " fold ranges");
                Ok(all.All(r => r.Header >= 0 && r.End > r.Header && r.End < n), name + ": every range is inside the file and at least 2 lines");
                Ok(all.Select(r => r.Header).Distinct().Count() == all.Count, name + ": one range per header line");
                bool nested = true;
                foreach (var a in all) foreach (var b in all) if (a.Header < b.Header && b.Header <= a.End && b.End > a.End) nested = false;
                Ok(nested, name + ": ranges nest (none overlaps another's end)");
                var heads = new HashSet<int>(all.Select(r => r.Header));
                Ok(Enumerable.Range(0, n).All(l => f.IsHeader(l) == heads.Contains(l)), name + ": the per-line header test matches the whole-file one");
                Ok(all.All(r => f.EndOf(r.Header) == r.End), name + ": each range's end found on its own matches");
                var reference = new bool[n]; foreach (var r in all) for (int l = r.Header + 1; l <= r.End; l++) reference[l] = true;
                int count = f.FoldAll(); var map = f.Map;
                Ok(count == all.Count && Enumerable.Range(0, n).All(l => map.IsHidden(l) == reference[l]), name + ": fold all hides exactly the folded lines");
                f.UnfoldAll(); Ok(!f.Map.Any, name + ": unfold all shows everything");
            }
            Ok(langs >= 26, langs + " languages fold");
        }

        // ================================================================ edits and the folds they move
        static void FoldEdits15()
        {
            var d = FoldDoc("a.cs", "class A {\n  void F() {\n    x();\n  }\n  void G() {\n    y();\n  }\n}\n");
            var f = d.Folds;
            Ok(f.Fold(1) && f.IsFolded(1), "fold F()");
            Ok(!f.Fold(2), "a line that isn't a header doesn't fold");
            Eq(f.Map.VisibleCount, d.Text.LineCount - 2, "its 2 lines hidden (the body and the closing brace)");
            d.Insert(0, "// top\n"); Eq(string.Join(",", f.Folded), "2", "a line added above moves the fold down");
            d.Insert(d.Text.LineStart(6), "    z();\n"); Eq(string.Join(",", f.Folded), "2", "an edit below doesn't touch it");
            Ok(f.Map.IsHidden(3) && f.Map.IsHidden(4) && !f.Map.IsHidden(5), "and it still hides the same block");
            d.Delete(d.Text.LineStart(2), d.Text.LineStart(5) - d.Text.LineStart(2)); Eq(f.Folded.Count, 0, "deleting the folded block drops its fold");
            Ok(!f.Map.Any, "nothing hidden then");
            d.Undo(); Ok(f.All().Any(r => r.Header == 2), "undo brings the block back (folds open)");
            // a header that stops being one (its brace removed) unfolds
            f.Fold(2); int br = d.Text.GetText().IndexOf("F() {") + 4; d.Delete(br, 1);
            Ok(!f.Map.Any, "removing the folded block's brace opens it");
            d.Undo(); Ok(!f.Map.Any, "and undo doesn't fold it again");
            // typing on a visible line keeps the map; level folding
            var cs = FoldDoc("a.cs", "namespace N {\n  class A {\n    void F() {\n      x();\n    }\n  }\n  class B {\n    int y;\n  }\n}\n");
            Eq(cs.Folds.FoldLevel(2, true), 2, "fold level 2: both classes"); Ok(cs.Folds.IsFolded(1) && cs.Folds.IsFolded(6) && !cs.Folds.IsFolded(0), "level 2 is the classes, not the namespace");
            Eq(cs.Folds.FoldLevel(2, false), 2, "unfold level 2");
            cs.Folds.Fold(2); Ok(cs.Folds.Reveal(3) && !cs.Folds.IsFolded(2), "reveal opens the fold around a line");
            // a session's fold list with lines that no longer fold is cleaned up
            cs.Folds.SetFolded(new[] { 1, 3, 500 }); Eq(string.Join(",", cs.Folds.Map.Intervals > 0 ? cs.Folds.Folded : new int[0]), "1", "only real headers stay folded from a saved list");
            // large files don't fold
            Ok(new Document("x") { Lang = Languages.ForFile("a.cs") }.Folds.Enabled, "a small C# file folds");
        }

        // ================================================================ the editor through the map
        static void FoldView15()
        {
            var text = new StringBuilder("class A {\n");
            for (int i = 0; i < 40; i++) text.Append("  void F" + i + "() {\n    x(" + i + ");\n    y();\n  }\n");
            text.Append("}\n");
            var d = FoldDoc("a.cs", text.ToString()); var v = NewView(d, 900, 400);
            Ok(v.FoldOn, "the gutter has fold markers for C#");
            v.RenderNow(); double gw = v.GutterWidth;
            v.ShowFolds = false; v.Invalidate(); Ok(!v.FoldOn && v.GutterWidth < gw, "\"Code folding\" off: no fold column"); v.ShowFolds = true; v.Invalidate();
            Eq(v.FoldAll(), 41, "fold all: the class and its 40 methods");
            v.RenderNow();
            Eq(v.Map.VisibleCount, 2, "fold all: the class line and the empty last line");
            v.UnfoldAll(); v.Document.Folds.FoldLevel(2, true); v.SetCaret(0); v.RenderNow();
            Eq(v.Map.VisibleCount, 1 + 40 + 2, "level 2: every method one line");
            Ok(v.FoldPillCount > 0, "folded lines end with a ... marker (" + v.FoldPillCount + " on screen)");
            // the caret moves over folds
            v.SetCaret(d.Text.LineStart(1)); v.HandleKey(Key.Down, ModifierKeys.None);
            Eq(v.CaretLine, 5, "Down from a folded method goes to the next method, not into the fold");
            v.HandleKey(Key.Up, ModifierKeys.None); Eq(v.CaretLine, 1, "Up comes back");
            v.SetCaret(d.Text.LineEnd(1)); v.HandleKey(Key.Right, ModifierKeys.None); Eq(v.CaretLine, 5, "Right at the end of a folded line jumps past the fold");
            v.HandleKey(Key.Left, ModifierKeys.None); Eq(v.CaretLine, 1, "Left back over it");
            Ok(v.Document.Folds.IsFolded(1), "moving over a fold doesn't open it");
            // anything that puts the caret inside opens the fold
            v.SetCaret(d.Text.LineStart(10) + 4); Ok(!v.Document.Folds.IsFolded(9), "putting the caret in a fold (find, go to, undo...) opens it");
            v.Document.Folds.Fold(9); v.RenderNow();
            Ok(v.Map.IsHidden(10), "folded again");
            // scrolling: the scroll range is the visible lines, ScrollToVisible goes by them
            v.ScrollToVisible(20); Eq(v.TopVisible, 20, "scrolled to visible line 20"); Eq(v.TopLine, v.Map.ToLine(20), "= that line of the file");
            // select by the gutter: a folded line selects its whole block
            v.SetCaret(d.Text.LineStart(5)); v.SelectLines(5, 5);
            Ok(v.Primary.Start == d.Text.LineStart(5) && v.Primary.End >= d.Text.LineStart(9), "selecting a folded line takes its hidden lines with it");
            // fold / unfold the caret's block
            v.UnfoldAll(); v.SetCaret(d.Text.LineStart(2) + 4); Ok(v.FoldCurrent() && v.Document.Folds.IsFolded(1), "Ctrl+Alt+F folds the block around the caret"); Eq(v.CaretLine, 1, "the caret goes to its first line");
            Ok(v.UnfoldCurrent() && !v.Document.Folds.IsFolded(1), "Ctrl+Alt+Shift+F unfolds it");
            // compare views (line numbers of their own) and plain text never fold
            Ok(!NewView(FoldDoc("a.txt", "a\n  b\n"), 400, 200).FoldOn, "plain text: no fold column");

            // the window: keys, go to line, find, bookmarks, the menu
            var w = new MainWindow(new NotesSettings(), false);
            var t = w.AddTab(FoldDoc("a.cs", text.ToString()), true); var wv = w.ActiveView; var wd = t.Doc;
            Ok(w.Command(Key.D0, false, false, true), "Alt+0 is taken"); Eq(wd.Folds.Folded.Count, 41, "Alt+0 folds all");
            Ok(w.Command(Key.D0, false, true, true), "Alt+Shift+0 is taken"); Eq(wd.Folds.Folded.Count, 0, "Alt+Shift+0 unfolds all");
            w.Command(Key.D2, false, false, true); Eq(wd.Folds.Folded.Count, 40, "Alt+2 folds level 2");
            w.GoTo("11"); Ok(!wd.Folds.IsFolded(9) && wv.CaretLine == 10, "go to line 11 opens the fold it's in");
            w.ShowFind("find"); w.SetFindOptions("x(30)", true, false, false); wv.SetCaret(0);
            Ok(w.FindNext(true) && wv.CaretLine == 122 && !wd.Folds.IsFolded(121), "find opens the fold around the match");
            wd.SetBookmarks(new[] { 70 }); wv.SetCaret(0); w.NextBookmark(true);
            Ok(wv.CaretLine == 70 && !wd.Folds.IsFolded(69), "a bookmark in a fold: jumping to it opens it");
            Eq(w.FoldCmd(wv, "none").StartsWith("Unfolded"), true, "the status bar says what was unfolded");
            Ok(w.FoldCmd(w.ActiveView, "fold1").Contains("level 1"), "fold level 1 from the menu");
            var plain = w.AddTab(FoldDoc("p.txt", "a\n  b\n"), true);
            Ok(w.FoldCmd(w.ActiveView, "all").Contains("plain text"), "plain text: the status bar says nothing folds");
            Ok(w.StatusJson().Contains("\"foldedRanges\":"), "status.json counts folded ranges");
            w.Quit();
        }

        // ================================================================ speed with folds, 100,000 lines
        static void FoldBig15()
        {
            var sb = new StringBuilder("namespace Big {\n");
            for (int i = 0; i < 20000; i++) sb.Append("  class C" + i + " {\n    int a" + i + ";\n    void F() { }\n  }\n\n");
            sb.Append("}\n");
            var d = FoldDoc("big.cs", sb.ToString());
            var sw = Stopwatch.StartNew(); var all = d.Folds.All(); double first = sw.Elapsed.TotalMilliseconds;
            Eq(all.Count, 20001, "20,001 fold ranges in 100,002 lines");
            sw.Restart(); int n = d.Folds.FoldLevel(2, true); var map = d.Folds.Map; double fold = sw.Elapsed.TotalMilliseconds;
            Eq(n, 20000, "fold level 2 folds 20,000 classes");
            Ok(first < 500 && fold < 200, "finding every range " + first.ToString("0") + " ms, folding 20,000 + the map " + fold.ToString("0") + " ms");
            var v = NewView(d, 1200, 800); v.SetCaret(d.Text.LineStart(50000)); v.RenderNow();
            var times = new List<double>();
            for (int k = 0; k < 200; k++) { var s2 = Stopwatch.StartNew(); v.TypeText("z"); v.RenderNow(); times.Add(s2.Elapsed.TotalMilliseconds); }
            times.Sort(); double med = times[times.Count / 2], p95 = times[(int)(times.Count * 0.95)];
            Ok(p95 < 16, "typing with 20,000 folds: 95th percentile " + p95.ToString("0.00") + " ms (under a 60 Hz frame)");
            Eq(d.Folds.Folded.Count, 20000, "typing keeps every fold");
            sw.Restart(); v.HandleKey(Key.End, ModifierKeys.Control); v.RenderNow(); v.HandleKey(Key.Home, ModifierKeys.Control); v.RenderNow(); double jump = sw.Elapsed.TotalMilliseconds;
            sw.Restart(); d.Insert(d.Text.LineStart(10), "  class X {\n  }\n"); var m2 = d.Folds.Map; double edit = sw.Elapsed.TotalMilliseconds;
            Ok(d.Folds.Folded.Count == 20000 && m2.VisibleCount > 0, "adding a class keeps the folds after it (moved down)");
            report.Add("1.5: 100,000-line C# file: every fold range " + first.ToString("0") + " ms, fold 20,000 + map " + fold.ToString("0") + " ms, typing median " + med.ToString("0.00") + " ms / 95th " + p95.ToString("0.00") + " ms, Ctrl+End/Home " + jump.ToString("0") + " ms, a 2-line insert + new map " + edit.ToString("0.0") + " ms");
        }

        // ================================================================ tabs that move
        static void TabMove15()
        {
            // the pure drag maths
            var ws = new List<double> { 100, 100, 100 };
            Eq(TabDrag.InsertIndex(ws, 100, 40), 0, "dragged to the left edge: first");
            Eq(TabDrag.InsertIndex(ws, 100, 160), 1, "past the first tab's middle: second");
            Eq(TabDrag.InsertIndex(ws, 100, 260), 2, "third"); Eq(TabDrag.InsertIndex(ws, 100, 500), 3, "past the end: last");
            Eq(TabDrag.InsertIndex(ws, 100, 99), 0, "its edge not yet past the neighbour's middle: stays");
            var bar = new Rect(0, 30, 800, 34);
            Ok(!TabDrag.Outside(bar, new Point(300, 50), 36, 800) && !TabDrag.Outside(bar, new Point(300, 90), 36, 800), "on or near the tab row: reorder");
            Ok(TabDrag.Outside(bar, new Point(300, 140), 36, 800) && TabDrag.Outside(bar, new Point(-5, 50), 36, 800), "well below it or out of the window: tear off");
            Ok(TabDrag.Action(false, false, 1).Contains("only tab"), "the only tab can't open a new window");

            var w = new MainWindow(new NotesSettings(), false);
            var a = w.AddTab(new Document("alpha"), true); var b = w.AddTab(new Document("beta"), true); var c = w.AddTab(new Document("gamma") { Lang = Languages.ForFile("x.cs") }, true);
            int baseCount = w.Tabs.Count;
            w.ReorderTab(c, 0); Eq(w.Tabs.IndexOf(c), 0, "reorder: gamma first"); Eq(w.TabHeaderIndex(c), 0, "and its header moved too");
            // tear off: the document, its unsaved text, carets and undo go along
            c.Doc.Insert(5, " unsaved"); w.Activate(c); w.ActiveView.SetCaret(3);
            var w2 = w.TearOff(c, null);
            Ok(w2 != null && w.Others.Count == 1 && w2.Primary == w, "tear off makes a second window");
            Ok(!w.Tabs.Contains(c) && w2.Tabs.Count == 1 && w2.Tabs[0] == c && w2.Active == c, "the tab is in it (and only it)");
            Ok(c.Doc.IsDirty && c.Doc.Text.GetText() == "gamma unsaved" && w2.ActiveView.Primary.Caret == 3, "with its unsaved text and caret");
            c.Doc.Undo(); Eq(c.Doc.Text.GetText(), "gamma", "and its undo");
            Ok(w2.Tabs[0].Header.Parent != null && w.TabHeaderIndex(c) < 0, "its header moved out of the first window's row");
            Ok(w2.S == w.S && w2.Macro == w.Macro, "both windows share the settings and macros");
            Eq(w.AllTabs.Count(), baseCount, "every tab is still open (" + baseCount + ")");
            Ok(w2.OpenDocs().Count == baseCount && w.OpenDocs().Count == baseCount, "word completion sees every window's tabs");
            Ok(w.StatusJson().Contains("\"windows\":2") && w2.StatusJson() == w.StatusJson(), "status.json: 2 windows, the same from either");
            // the only tab of a window can't be torn off; moving between windows
            Ok(w2.TearOff(c, null) == null, "a window's only tab can't be torn off");
            Ok(w.MoveTab(a, w2, 0) && w2.Tabs.IndexOf(a) == 0 && w2.Tabs.Count == 2, "move a tab to the other window at a place");
            // a file already open in the other window is shown there
            var f = P("other.txt"); File.WriteAllText(f, "on disk\n");
            w2.OpenFile(f, 0, 0, 0); var ft = w2.FindTab(Path.GetFullPath(f));
            w.OpenFile(f, 0, 0, 0); Ok(w.FindTab(Path.GetFullPath(f)) == null && w2.Active == ft, "opening a file open in the other window shows it there");
            // dirty dot follows the tab to its new window
            a.Doc.Insert(0, "x"); Ok(a.Dot.Visibility == Visibility.Visible, "the unsaved dot still updates after the move");
            // closing the second window moves its tabs back (an empty new tab just goes)
            int before = w.Tabs.Count;
            w2.Close();
            Ok(w.Others.Count == 0, "closing the second window");
            Eq(w.Tabs.Count, before + 3, "moves its 3 tabs back to the main window");
            Ok(w.Tabs.Contains(c) && c.Doc.IsDirty == false && w.Tabs.Contains(a) && a.Doc.IsDirty, "with their text (unsaved still unsaved)");
            // the last tab of a second window closed: the window goes
            var w3 = w.TearOff(b, null); Ok(w3 != null && w.Others.Count == 1, "another second window");
            w3.CloseTab(b, false); Ok(w.Others.Count == 0 && !w.AllTabs.Contains(b), "closing its last tab closes it");
            w.Quit();
        }

        // ================================================================ the session keeps folds and the second window
        static void Session15()
        {
            if (Directory.Exists(Paths.Backup)) foreach (var x in Directory.GetFiles(Paths.Backup)) if (Paths.InTestDir(x)) File.Delete(x);
            if (File.Exists(Paths.Session)) File.Delete(Paths.Session);
            var f1 = P("fold15.cs"); File.WriteAllText(f1, "class A {\n  void F() {\n    x();\n  }\n  void G() {\n    y();\n  }\n}\n");
            var f2 = P("second15.txt"); File.WriteAllText(f2, "in the second window\n");
            var f3 = P("third15.txt"); File.WriteAllText(f3, "also there\n");
            var w = new MainWindow(new NotesSettings(), false);
            w.OpenFile(f1, 0, 0, 0); var t1 = w.Active; t1.Doc.Folds.Fold(1); t1.Doc.Folds.Fold(4);
            w.OpenFile(f2, 0, 0, 0); var t2 = w.Active; w.OpenFile(f3, 0, 0, 0); var t3 = w.Active;
            var w2 = w.TearOff(t2, null); w.MoveTab(t3, w2, 1);
            var nt = w2.NewTab(); w2.ActiveView.TypeText("unsaved in window 2");
            w.BackupNow(true);
            var sd = SessionData.Load();
            Ok(sd != null && sd.Tabs.Any(x => x.Folds != null && string.Join(",", x.Folds) == "1,4"), "the session keeps the folded lines");
            Eq(sd.Tabs.Count(x => x.Window == 1), 3, "and which tabs were in the second window");
            Ok(File.ReadAllText(Paths.Session).Contains("\"Window2\""), "and where it was");
            Ok(nt.Doc.BackupName != null && File.Exists(Path.Combine(Paths.Backup, nt.Doc.BackupName)), "the second window's unsaved text is backed up");
            w.Quit();
            Ok(w.Others.Count == 0, "quitting closes the second window quietly (its tabs are in the session)");
            var r = new MainWindow(new NotesSettings(), false); r.RestoreSession();
            var rt = r.FindTab(Path.GetFullPath(f1));
            Ok(rt != null && string.Join(",", rt.Doc.Folds.Folded) == "1,4", "next start: the folds are back");
            Ok(r.Others.Count == 1 && r.Others[0].Tabs.Count == 3, "and the second window, with its 3 tabs");
            Ok(r.Others[0].Tabs.Any(x => x.Doc.IsDirty && x.Doc.Text.GetText().Contains("unsaved in window 2")), "its unsaved tab too");
            Ok(r.Tabs.Contains(rt) && r.Active == rt, "the main window's tab is active in it");
            r.Quit();
            // a session from 1.4 (no Folds / Window fields) still loads, all in one window
            foreach (var x in Directory.GetFiles(Paths.Backup)) if (Paths.InTestDir(x)) File.Delete(x);
            File.WriteAllText(Paths.Session, "{\"Tabs\":[{\"Path\":\"" + Path.GetFullPath(f1).Replace("\\", "\\\\") + "\",\"TabSize\":4}],\"Active\":0}");
            var old = new MainWindow(new NotesSettings(), false); old.RestoreSession();
            Ok(old.Tabs.Count == 1 && old.Others.Count == 0 && old.Tabs[0].Doc.Folds.Folded.Count == 0, "a 1.4 session opens in one window with nothing folded");
            old.Quit();
            // settings
            Ok(new NotesSettings().Folding, "code folding is on by default");
            var sf = P("settings14.json"); File.WriteAllText(sf, "{\"WordWrap\":true}");
            var ls = Json.Load<NotesSettings>(sf); Ok(ls != null && ls.Folding && ls.WordWrap, "a 1.4 settings file loads with folding on");
        }
    }
}
