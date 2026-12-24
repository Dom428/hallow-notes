// Hallow Notes 1.6 tests: the words marked inside changed rows of a compare (tokens, joining, the whole-line fallback, speed), "All
// to left / right" as one undo step that writes no file, Ctrl+Z in the compare tab never undoing later typing, keywords in the word
// list (user languages and any-case languages too) and matches inside words. Same rules as NotesTests.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowNotes.Tests
{
    public static partial class Run
    {
        // the marked parts in [brackets]
        static string Marked(string s, List<DiffSpan> spans)
        {
            var sb = new StringBuilder(); int at = 0;
            foreach (var x in spans) { sb.Append(s, at, x.Start - at).Append('[').Append(s, x.Start, x.Len).Append(']'); at = x.End; }
            return sb.Append(s, at, s.Length - at).ToString();
        }
        static string WordRow(string a, string b) { var r = WordDiff.Row(a, b); return r == null ? "whole" : Marked(a, r.Left) + " | " + Marked(b, r.Right); }

        // ================================================================ v1.6: words inside changed rows
        static void WordDiff16()
        {
            Eq(WordRow("int x = 60;", "int x = 80;"), "int x = [60]; | int x = [80];", "one word differs: only that word is marked");
            Eq(WordRow("find(user)", "find(userId, 2)"), "find([user]) | find([userId, 2])", "a changed word and added ones, joined into one mark");
            Eq(WordRow("a b c", "a c"), "a [b ]c | a c", "a removed word: nothing marked on the other side");
            Eq(WordRow("the red fox runs", "the old dog runs"), "the [red fox] runs | the [old dog] runs", "the space between two changed words is marked with them");
            Eq(WordRow("x = 1;  y", "x = 1; y"), "x = 1;[  ]y | x = 1;[ ]y", "a difference in spaces only is marked");
            Eq(WordRow("\tcall()", "    call()"), "[\t]call() | [    ]call()", "tab against spaces");
            Eq(WordRow("end ", "end"), "end[ ] | end", "a space at the end of a line");
            Eq(WordRow("say \U0001F600 now", "say \U0001F601 now"), "say [\U0001F600] now | say [\U0001F601] now", "an emoji is never cut in half");
            Eq(WordRow("caf\u00e9 bar", "cafe bar"), "[caf\u00e9] bar | [cafe] bar", "letters outside ASCII belong to the word");
            // the whole line
            Eq(WordRow("old = legacy.Import(path);", "[Obsolete] event Action Dimmed;"), "whole", "very different lines: the whole line");
            Eq(WordRow("", "something"), "whole", "against an empty line: the whole line");
            Eq(WordRow(null, "x"), "whole", "no line at all doesn't crash");
            Eq(WordRow("", ""), " | ", "two empty lines: nothing marked");
            var lng = new string('a', WordDiff.MaxChars); Eq(WordRow(lng + " b", lng + " c"), "whole", "a very long line: the whole line");
            var many = string.Join(",", Enumerable.Range(0, WordDiff.MaxTokens)); Eq(WordRow(many, many + "!"), "whole", "very many small parts: the whole line");
            // random: without the marked parts the two sides are the same (spaces aside), marks are in order and inside the line
            var rnd = new Random(16); bool same = true, ordered = true, some = false; string[] bits = { "foo", "bar", "x1", " ", "  ", "(", ")", ".", "\t", "_a" };
            for (int i = 0; i < 2000; i++)
            {
                Func<string> gen = () => string.Concat(Enumerable.Range(0, rnd.Next(12)).Select(_ => bits[rnd.Next(bits.Length)]));
                string a = gen(), b = gen(); var r = WordDiff.Row(a, b); if (r == null) continue; some = true;
                Func<string, List<DiffSpan>, string> rest = (s, sp) => { for (int k = sp.Count - 1; k >= 0; k--) s = s.Remove(sp[k].Start, sp[k].Len); return s.Replace(" ", "").Replace("\t", ""); };
                foreach (var kv in new[] { new KeyValuePair<string, List<DiffSpan>>(a, r.Left), new KeyValuePair<string, List<DiffSpan>>(b, r.Right) })
                { int at = -1; foreach (var x in kv.Value) { if (x.Len <= 0 || x.Start <= at || x.End > kv.Key.Length) ordered = false; at = x.End; } }
                if (ordered && rest(a, r.Left) != rest(b, r.Right)) same = false;
            }
            Ok(some && ordered, "2,000 random pairs: marks are in order, apart, and inside the line");
            Ok(same, "and what isn't marked is the same on both sides");
            // a screenful of the most expensive rows allowed
            var ta = string.Join(" ", Enumerable.Range(0, 200).Select(i => i % 2 == 0 ? "k" + i : "a" + i)); var tb = string.Join(" ", Enumerable.Range(0, 200).Select(i => i % 2 == 0 ? "k" + i : "b" + i));
            Ok(WordDiff.Row(ta, tb) != null, "(just inside the limits)");
            var sw = Stopwatch.StartNew(); for (int i = 0; i < 50; i++) WordDiff.Row(ta, tb); double ms = sw.Elapsed.TotalMilliseconds;
            Ok(ms < 400, "50 rows at the limit: " + ms.ToString("0") + " ms");
            report.Add("1.6: word marks for a screenful (50) of the longest rows still compared by word: " + ms.ToString("0.0") + " ms");
        }

        // ================================================================ v1.6: the compare view and copy all
        static void CopyAll16()
        {
            var w = new MainWindow(new NotesSettings(), false);
            string lf = P("left16.txt"), rf = P("right16.txt");
            const string LText = "one\ntwo = 2;\nthree\nfour\nfive\n", RText = "one\r\ntwo = 3;\r\nthree\r\nfive\r\nsix\r\nseven";
            File.WriteAllText(lf, LText); File.WriteAllText(rf, RText);
            w.OpenFile(lf, 0, 0, 0); var lt = w.Active; w.OpenFile(rf, 0, 0, 0); var rt = w.Active;
            var left = lt.Doc; var right = rt.Doc;
            right.SetBookmarks(new List<int> { 1, 2, 3, 5 });
            var ct = w.Compare(lt, rt); var dv = ct.Diff;
            // what is drawn: marks and signs
            var ws = dv.WordsOf(1); Ok(ws != null && Marked("two = 2;", ws.Left) == "two = [2];" && Marked("two = 3;", ws.Right) == "two = [3];", "the changed row knows its words");
            Ok(dv.WordsOf(0) == null && dv.WordsOf(3) == null && dv.WordsOf(-1) == null && dv.WordsOf(9999) == null, "other rows (and rows that aren't there) have none");
            Ok(dv.L.LineWords(1).Count == 1 && dv.R.LineWords(1).Count == 1 && dv.L.LineWords(0) == null, "each side draws its own");
            Eq(dv.MarkOf(1, true) + dv.MarkOf(1, false) + dv.MarkOf(3, true) + (dv.MarkOf(3, false) ?? "."), "~~-.", "the gutter has a sign too: ~ changed, - only on the left");
            Eq((dv.MarkOf(5, true) ?? ".") + dv.MarkOf(6, false) + (dv.MarkOf(0, true) ?? "."), "~+.", "+ only on the right, nothing on equal rows");
            // to the right: one undo step, no file written
            int undo = right.UndoCount;
            Ok(dv.AllLeftBtn.IsEnabled && dv.AllRightBtn.IsEnabled, "both buttons are on");
            Ok(w.Command(Key.Right, true, false, true), "Ctrl+Alt+Right copies every change to the right");
            Eq(right.Text.GetText(), "one\r\ntwo = 2;\r\nthree\r\nfour\r\nfive\r\n", "the right has the left's lines, with its own line endings");
            Ok(dv.Result.Identical && left.Text.GetText() == LText && !left.IsDirty, "the sides are the same, the left is untouched");
            Eq(right.UndoCount, undo + 1, "one undo step");
            Ok(right.IsDirty && File.ReadAllText(rf) == RText && File.ReadAllText(lf) == LText, "no file was written: the tab is just unsaved");
            Ok(string.Join(",", right.Bookmarks) == "1,2,4", "bookmarks stay with their lines (the one on a line that went is gone)");
            Ok(w.CopyAll(true) != null && w.CopyAll(false) != null && right.UndoCount == undo + 1, "nothing left to copy: it says so and changes nothing");
            Ok(w.Command(Key.Z, true, false, false) && right.Text.GetText() == RText && !right.IsDirty && string.Join(",", right.Bookmarks) == "1,2,3,5", "one Ctrl+Z in the compare tab puts all of it back");
            Eq(dv.Result.Hunks, 3, "and the differences show again");
            w.CopyAll(false); Eq(left.Text.GetText(), RText.Replace("\r\n", "\n"), "to the left");
            Ok(File.ReadAllText(lf) == LText, "(not saved either)");
            // typing in the tab after the copy isn't lost to a Ctrl+Z in the compare tab
            w.Activate(lt); w.ActiveView.SetCaret(0); w.ActiveView.TypeText("mine "); w.Activate(ct);
            w.Command(Key.Z, true, false, false); Ok(left.Text.GetText().StartsWith("mine one"), "Ctrl+Z in the compare tab leaves later typing alone");
            left.Undo(); w.Command(Key.Z, true, false, false); Eq(left.Text.GetText(), LText, "with the typing undone in its tab, the copy can be undone here");
            w.CopyAll(false); left.Undo(); left.Insert(0, "new "); Ok(dv.UndoMerge() != null && left.Text.GetText().StartsWith("new one"), "a copy already undone in its tab is forgotten, not the newer edit");
            left.Undo(); dv.Refresh();
            // sides that can't be changed
            right.ReadOnly = true; Ok(w.CopyAll(true) != null && right.Text.GetText() == RText, "a read-only document isn't changed"); right.ReadOnly = false;
            var fixedSide = new DiffView("a (saved)", "a\nb", null, "a (yours)", "a\nc", new Document("a\nc") { Eol = Eol.LF }, "", 13);
            Ok(!fixedSide.AllLeftBtn.IsEnabled && fixedSide.AllRightBtn.IsEnabled && fixedSide.CopyAll(false) != null && fixedSide.LeftText == "a\nb", "the saved file's side is refused");
            w.CloseTab(rt, false); w.Activate(ct); var keep = right.Text.GetText();
            Ok(w.CopyAll(true) != null && right.Text.GetText() == keep, "a closed tab is refused");
            w.Quit();
            // random, both ways, mixed endings: equal lines after it, exactly the old text after one undo
            var rnd = new Random(61); bool equal = true, one = true, back = true;
            for (int it = 0; it < 400; it++)
            {
                Func<string> gen = () => { var sb = new StringBuilder(); int n = rnd.Next(0, 14); for (int k = 0; k < n; k++) sb.Append("abcd "[rnd.Next(5)]).Append(k < n - 1 || rnd.Next(2) == 0 ? (rnd.Next(4) == 0 ? "\r\n" : "\n") : ""); return sb.ToString(); };
                var a = new Document(gen()) { Eol = Eol.LF }; var b = new Document(gen()) { Eol = Eol.LF }; bool toRight = it % 2 == 0;
                var v = new DiffView("a.txt", a.Text.GetText(), a, "b.txt", b.Text.GetText(), b, "", 13); if (v.Result.Identical) continue;
                var target = toRight ? b : a; var was = target.Text.GetText();
                if (v.CopyAll(toRight) != null || !v.Result.Identical || !Myers.SplitLines(a.Text.GetText()).SequenceEqual(Myers.SplitLines(b.Text.GetText()))) equal = false;
                if (target.UndoCount != 1) one = false;
                v.UndoMerge(); if (target.Text.GetText() != was || target.IsDirty) back = false;
            }
            Ok(equal, "400 random pairs: the sides are equal after copying all"); Ok(one, "always one undo step"); Ok(back, "and one undo gives exactly the old text");
            // very many changes
            var big1 = new Document(string.Join("\n", Enumerable.Range(0, 60000).Select(i => "value " + i))) { Eol = Eol.LF, Lang = Languages.ForFile("x.cs") };
            var big2 = new Document(string.Join("\n", Enumerable.Range(0, 60000).Select(i => "value " + (i % 6 == 0 ? "changed " : "") + i))) { Eol = Eol.LF, Lang = Languages.ForFile("x.cs") };
            var bv = new DiffView("a.cs", big1.Text.GetText(), big1, "b.cs", big2.Text.GetText(), big2, "", 13); int hunks = bv.Result.Hunks;
            var sw = Stopwatch.StartNew(); bv.CopyAll(true); double ms = sw.Elapsed.TotalMilliseconds;
            Ok(hunks == 10000 && bv.Result.Identical && big2.UndoCount == 1, "10,000 changes at once");
            Ok(ms < 5000, "in " + ms.ToString("0") + " ms"); report.Add("1.6: copy all, 10,000 changes in 60,000 lines (with the new compare): " + ms.ToString("0") + " ms");
            // the marks read in dark and light: text at least 4.5:1 on a marked word, the line under it 3:1
            bool light = Look.IsLight;
            try
            {
                foreach (var l in new[] { false, true })
                {
                    Look.IsLight = l; EdColors.Build();
                    var row = Over(((SolidColorBrush)EdColors.Bg).Color, EdColors.Changed); var word = Over(row, EdColors.ChangedWord);
                    double t = Look.Contrast(Look.H(((SolidColorBrush)EdColors.Text).Color), Look.H(word)), c = Look.Contrast(Look.H(((SolidColorBrush)EdColors.Tok[(int)TK.Operator]).Color), Look.H(word)), u = Look.Contrast(Look.H(((SolidColorBrush)EdColors.ChangedLine).Color), Look.H(row));
                    Ok(t >= 4.5 && c >= 4.5 && u >= 3, (l ? "light" : "dark") + ": text " + t.ToString("0.0") + ":1, comments " + c.ToString("0.0") + ":1 on a marked word, the line under it " + u.ToString("0.0") + ":1");
                }
            }
            finally { Look.IsLight = light; EdColors.Build(); }
        }
        static Color Over(Color b, Brush top)
        {
            var o = ((SolidColorBrush)top).Color; double a = o.A / 255.0; Func<byte, byte, byte> mix = (x, y) => (byte)Math.Round(x * (1 - a) + y * a);
            return Color.FromRgb(mix(b.R, o.R), mix(b.G, o.G), mix(b.B, o.B));
        }

        // ================================================================ v1.6: keywords in the word list
        static EditorView LangView(string text, Language l, params Document[] others) { var v = WordView(text, others); v.Document.Lang = l; v.Document.Lex.Reset(); return v; }
        static void Keywords16()
        {
            EditorView.SuggestWords = true; var cs = Languages.ForFile("x.cs");
            var other = new Document("retired retired\n");
            var v = LangView("retry retry returned\n", cs, other); Type(v, "ret");
            Eq(List(v), "retry,returned,return,retired", "this file's words first, then the language's keyword, then the other tabs' words");
            v = LangView("return return retry\n", cs); Type(v, "ret"); Eq(List(v), "return,retry", "a keyword the file already has is listed once");
            v = LangView("nothing\n", Languages.Plain); Type(v, "ret"); Ok(!v.SuggestOpen, "plain text has no keywords");
            v = LangView("nothing\n", null); Type(v, "ret"); Ok(!v.SuggestOpen, "no language at all doesn't crash");
            v = LangView("nothing\n", cs); Type(v, "pub"); Ok(v.HandleKey(Key.Tab, ModifierKeys.None) && v.Document.Text.GetText() == "nothing\npublic", "Tab puts the keyword in");
            v.Undo(); Eq(v.Document.Text.GetText(), "nothing\npub", "one undo step");
            // a whole keyword typed: no list in the way of Enter / the arrows, but longer words from the file still show
            v = LangView("nothing\n", cs); Type(v, "for"); Ok(!v.SuggestOpen, "\"for\" typed: no list (foreach comes back with the next letter)");
            Type(v, "e"); Eq(List(v), "foreach", "\"fore\": foreach");
            v = LangView("getItem getItem\n", cs); Type(v, "get"); Eq(List(v), "getItem", "\"get\" (a keyword too) still offers the file's getItem");
            v = LangView("nothing\n", cs); Type(v, "for"); v.HandleKey(Key.Space, ModifierKeys.Control); Eq(List(v), "foreach", "Ctrl+Space offers it (and not \"for\" itself)");
            // languages where case doesn't matter: the case that's being typed, and not next to the file's own spelling
            var sql = Languages.ForFile("x.sql");
            v = LangView("nothing\n", sql); Type(v, "SEL"); Eq(List(v), "SELECT", "SQL: SEL offers SELECT");
            v = LangView("nothing\n", sql); Type(v, "sel"); Eq(List(v), "select", "sel offers select");
            v = LangView("SELECT 1; SELECT 2;\n", sql); Type(v, "sel"); Eq(List(v), "SELECT", "SELECT in the file already: not select as well");
            v = LangView("nothing\n", sql); Type(v, "FROM"); Ok(!v.SuggestOpen, "FROM typed: a whole keyword, whatever its case");
            // each language's list
            Ok(Languages.ForFile("x.ps1").Words.Contains("function") && !Languages.ForFile("x.ps1").Words.Any(x => x.StartsWith("-") || x.StartsWith("$")), "PowerShell: keywords, but no -eq or $true (not words)");
            Ok(Languages.ForFile("x.bat").Words.Contains("errorlevel") && Languages.ForFile("x.css").Words.Contains("inherit"), "Batch and CSS have theirs");
            Ok(Languages.All.All(l => l.Words.Count == l.Words.Distinct(l.AnyCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal).Count()), "no language lists a word twice");
            // a user-defined language
            string err; var ul = UserLanguages.Parse("name = Glow\nextensions = .glow\nkeywords = whenever otherwise end-glow x -odd\ntypes = Lumen\nconstants = whitish\n", out err);
            v = LangView("nothing\n", ul); Type(v, "whe"); Eq(List(v), "whenever", "a user language's keywords");
            Eq(string.Join(",", ul.Words), "whenever,otherwise,end-glow,Lumen,whitish", "with its types and constants, as they were written (not \"x\" or \"-odd\")");
            var ui = UserLanguages.Parse("name = Glow\nextensions = .glow\ncase insensitive = yes\nkeywords = WhenEver\n", out err);
            v = LangView("nothing\n", ui); Type(v, "whe"); Eq(List(v), "WhenEver", "any-case user language: the spelling from its file");
            Eq(UserLanguages.Parse("name = Bare\nextensions = .b\n", out err).Words.Count, 0, "a user language without keywords");
            Ok(new Language { Name = "None" }.Words.Count == 0, "a language without a highlighter");
            // still at most 10, never twice
            var all = LangView("nothing\n", cs); all.HandleKey(Key.Space, ModifierKeys.Control); Ok(all.Suggestions.Count == WordComplete.Max && all.Suggestions.Distinct().Count() == WordComplete.Max && all.Suggestions[0] == "nothing", "Ctrl+Space with nothing typed: at most 10, the file's first");
        }

        // ================================================================ v1.6: matches inside words
        static int RankOf(string typed, string word, bool asked = false) { return new WordComplete.Matcher(typed, asked).Rank(word); }
        static void Humps16()
        {
            Eq(RankOf("get", "getUserName"), 1, "the start of the word");
            Eq(RankOf("user", "getUserName"), 2, "the start of a hump"); Eq(RankOf("usern", "getUserName"), 2, "over the next hump");
            Eq(RankOf("ser", "getUserName"), 0, "not in the middle of a hump");
            Eq(RankOf("gUN", "getUserName"), 3, "gUN = getUserName"); Eq(RankOf("geUsNa", "getUserName"), 3, "a few letters of each");
            Eq(RankOf("gN", "getUserName"), 3, "a hump may be skipped"); Eq(RankOf("gNU", "getUserName"), 0, "but not the order"); Eq(RankOf("gUX", "getUserName"), 0, "every letter must be there");
            Eq(RankOf("GUN", "getUserName"), 3, "all capitals too"); Eq(RankOf("gUN", "gunner"), 1, "(any case at the start, as before)");
            Eq(RankOf("gUN", "go_under_now"), 3, "snake_case parts"); Eq(RankOf("gUs", "go_runs"), 0, "a capital only stands for the start of a part");
            Eq(RankOf("delay", "max_retry_delay"), 2, "a snake_case part"); Eq(RankOf("m_d", "max_retry_delay"), 3, "m_d"); Eq(RankOf("retry_d", "max_retry_delay"), 2, "over the _");
            Eq(RankOf("Par", "XMLParser"), 2, "XML|Parser"); Eq(RankOf("ML", "XMLParser"), 0, "not inside XML"); Eq(RankOf("XP", "XMLParser"), 3, "XP"); Eq(RankOf("beta", "v2beta"), 2, "after a digit");
            Eq(RankOf("gun", "getUserName"), 0, "small letters aren't tried as initials while typing"); Eq(RankOf("gun", "getUserName", true), 3, "but are with Ctrl+Space");
            Eq(RankOf("u", "getUserName", true), 0, "one letter only matches the start"); Eq(RankOf("", "getUserName"), 1, "nothing typed: every word");
            Eq(RankOf("___", "max_retry"), 0, "only underscores: the start or nothing"); Eq(RankOf("getUserNames", "getUserName"), 0, "longer than the word");
            var on = new bool[11]; new WordComplete.Matcher("gUsN", false).Rank("getUserName", on); Eq(string.Concat("getUserName".Where((c, i) => on[i])), "gUsN", "the matched letters are known (for the accent colour)");
            var sw = Stopwatch.StartNew(); int r = 0; for (int i = 0; i < 200; i++) r += RankOf("aAaAaAaAaAaAaAaAaAab", string.Concat(Enumerable.Repeat("aA", 31)), true);
            Ok(r == 0 && sw.ElapsedMilliseconds < 200, "a word made to be slow gives up (" + sw.ElapsedMilliseconds + " ms for 200)");
            // in the editor
            var v = WordView("getUserName getUserNumber getUserNumber userName user_name setUp\n"); var d = v.Document; int start = d.Text.Length;
            Type(v, "gUN"); Eq(List(v), "getUserNumber,getUserName", "gUN in the editor, most used first");
            v.RenderNow(); Ok(!v.SuggestRect.IsEmpty, "drawn"); v.HandleKey(Key.Tab, ModifierKeys.None); Eq(d.Text.LineText(1), "getUserNumber", "Tab replaces the letters with the word");
            v.Undo(); Eq(d.Text.LineText(1), "gUN", "one undo step");
            v = WordView("getUserName getUserName getUserName userName\n"); Type(v, "user"); Eq(List(v), "userName,getUserName", "words that start with it come before words with it inside, however often they're used");
            // Enter on a match only inside a word is still a new line, unless it was picked
            v = WordView("testUnit\n"); d = v.Document; Type(v, "unit"); Eq(List(v), "testUnit", "a match inside, offered");
            v.HandleKey(Key.Enter, ModifierKeys.None); Ok(!v.SuggestOpen && d.Text.GetText() == "testUnit\nunit\n", "Enter: a new line, the typed word stays");
            Type(v, "unit"); v.HandleKey(Key.Down, ModifierKeys.None); v.HandleKey(Key.Enter, ModifierKeys.None); Eq(d.Text.LineText(2), "testUnit", "picked with an arrow, Enter takes it");
            v = WordView("testUnit\n"); d = v.Document; Type(v, "uni"); v.HandleKey(Key.Space, ModifierKeys.Control); v.HandleKey(Key.Enter, ModifierKeys.None); Eq(d.Text.LineText(1), "testUnit", "opened with Ctrl+Space, Enter takes it");
            // speed: a file with very many different words
            var sb = new StringBuilder(); for (int i = 0; i < 60000; i++) sb.Append("loadItem").Append((char)('A' + i % 26)).Append("Value").Append(i).Append(i % 8 == 7 ? "\n" : " ");
            var bd = new Document(sb.ToString()) { Eol = Eol.LF, Lang = Languages.ForFile("x.cs") }; bd.Words.WaitReady(20000); var bw = NewView(bd); bw.SetCaret(bd.Text.Length); bw.NewLine();
            double worst = 0; foreach (var ch in "lIQV5") { Type(bw, ch.ToString()); worst = Math.Max(worst, bw.LastSuggestMs); }
            Ok(bw.Suggestions.Count > 0 && bw.Suggestions.All(x => x.StartsWith("loadItemQValue5")), "60,000 different words: lIQV5 finds loadItemQValue5... (" + bw.Suggestions.FirstOrDefault() + ")");
            Ok(worst < 60, "worst lookup " + worst.ToString("0.0") + " ms"); report.Add("1.6: matching inside 60,000 different words: worst " + worst.ToString("0.0") + " ms per key");
        }
    }
}
