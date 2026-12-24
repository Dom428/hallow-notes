// Hallow Notes 1.3 tests: word completion - matching and order, case, accepting (one undo step), closing, the setting, Ctrl+Space,
// words with digits / underscores, the word index kept up to date edit by edit (and on a background thread), a 5 MB document, the
// list drawn under (or above) the caret. Same rules as NotesTests.cs: made-up text only, everything written is inside the test
// folder, a fake clipboard, no window shown.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Input;

namespace HallowNotes.Tests
{
    public static partial class Run
    {
        static void Type(EditorView v, string s) { foreach (var c in s) v.TypeText(c.ToString()); }
        static string List(EditorView v) { return string.Join(",", v.Suggestions); }
        static EditorView WordView(string text, params Document[] others)
        {
            var d = new Document(text) { Eol = Eol.LF }; var v = NewView(d);
            var all = new List<Document> { d }; all.AddRange(others);
            v.OtherDocs = () => all;
            v.SetCaret(d.Text.Length);
            return v;
        }

        // ================================================================ v1.3: matching, order, case, accept, close
        static void CompletionTests()
        {
            EditorView.SuggestWords = true;
            Eq(Program.Version, "1.6", "the version is 1.6");
            var fv = (AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(typeof(Program).Assembly, typeof(AssemblyFileVersionAttribute));
            Eq(fv != null ? fv.Version : null, "1.6.0.0", "the file version is 1.6.0.0");
            const string Words = "applet applet applet apply apply Apple application\n";
            var other = new Document("appendix appendix appendix appendix apply apricot\n");
            // matching and order: this document's words first (most used first, then A-Z), then the other tabs' (most used first)
            var v = WordView(Words, other); var d = v.Document;
            Type(v, "ap"); Ok(!v.SuggestOpen, "two letters: no list yet");
            Type(v, "p"); Ok(v.SuggestOpen, "the third letter opens the list");
            Eq(List(v), "applet,apply,Apple,application,appendix", "this file's words by use (ties A-Z), then the other tab's; a word in both is listed once");
            Eq(v.SuggestIndex, 0, "the first one is chosen");
            Type(v, "l"); Eq(List(v), "applet,apply,Apple,application", "another letter narrows it (appendix is gone)");
            Type(v, "z"); Ok(!v.SuggestOpen, "no match: the list closes");
            // the word being typed isn't offered when it's only there once (the one being typed)
            var u = WordView("zap zap\n");
            Type(u, "uni"); Ok(!u.SuggestOpen, "a new word (only the one being typed) offers nothing");
            Type(u, "que "); u.NewLine(); Type(u, "uni");
            Eq(List(u), "unique", "once it's somewhere else it is offered (and not \"uni\")");
            // at most 10
            var many = WordView(string.Join(" ", Enumerable.Range(0, 15).Select(i => "word" + (char)('a' + i))) + "\n");
            Type(many, "wor"); Eq(many.Suggestions.Count, WordComplete.Max, "at most 10 words");
            // case: any case matches, each word keeps its own; accepting replaces what was typed
            v = WordView(Words, other); d = v.Document;
            Type(v, "APP"); Eq(List(v), "applet,apply,Apple,application,appendix", "the typed case doesn't matter");
            var mixed = WordView("Lantern lantern lantern LANTERN\n");
            Type(mixed, "lan"); Eq(List(mixed), "lantern,Lantern,LANTERN", "each case is its own word (lantern is used twice; then A-Z, lower case first)");
            Ok(v.HandleKey(Key.Tab, ModifierKeys.None), "Tab accepts");
            Eq(d.Text.GetText(), Words + "applet", "the typed \"APP\" is replaced by the word in its own case");
            Eq(v.Caret, d.Text.Length, "the caret is after the word");
            Ok(!v.SuggestOpen, "and the list is closed");
            v.Undo(); Eq(d.Text.GetText(), Words + "APP", "one undo puts the typed letters back");
            Eq(v.Caret, d.Text.Length, "with the caret after them");
            v.Redo(); Eq(d.Text.GetText(), Words + "applet", "redo");
            v.Undo(); v.Undo(); Eq(d.Text.GetText(), Words, "another undo removes the typing");
            // Down + Enter (and no line break), Up stops at the top
            v.SetCaret(d.Text.Length); Type(v, "app");
            v.HandleKey(Key.Down, ModifierKeys.None); v.HandleKey(Key.Down, ModifierKeys.None); Eq(v.SuggestIndex, 2, "Down moves through the list");
            v.HandleKey(Key.Up, ModifierKeys.None); Eq(v.SuggestIndex, 1, "Up moves back");
            v.HandleKey(Key.PageDown, ModifierKeys.None); Eq(v.SuggestIndex, 4, "Page Down goes to the last");
            v.HandleKey(Key.PageUp, ModifierKeys.None); v.HandleKey(Key.Up, ModifierKeys.None); Eq(v.SuggestIndex, 0, "and Page Up / Up stop at the first");
            v.HandleKey(Key.Down, ModifierKeys.None);
            Ok(v.HandleKey(Key.Enter, ModifierKeys.None), "Enter accepts");
            Eq(d.Text.GetText(), Words + "apply", "the chosen word (no line break)");
            // in the middle of a line: only the typed start is replaced
            var mid = WordView("glowing glowing\nx = ;\n"); var md = mid.Document;
            mid.SetCaret(md.Text.LineStart(1) + 4); Type(mid, "glo"); mid.AcceptSuggestion();
            Eq(md.Text.LineText(1), "x = glowing;", "accepting inside a line replaces just the typed start");
            // closing: Esc, a non-word key, moving, Backspace, a click elsewhere
            v.SetCaret(d.Text.Length); v.NewLine(); Type(v, "app"); Ok(v.SuggestOpen, "open again");
            Ok(v.HandleKey(Key.Escape, ModifierKeys.None), "Esc is taken by the list");
            Ok(!v.SuggestOpen && d.Text.GetText().EndsWith("\napp"), "Esc closes it and changes nothing");
            Ok(!v.HandleKey(Key.Escape, ModifierKeys.None), "the next Esc is the editor's again");
            Type(v, "l"); Ok(v.SuggestOpen, "typing a letter opens it again");
            Type(v, " "); Ok(!v.SuggestOpen && d.Text.GetText().EndsWith("appl "), "a space closes it (and is typed)");
            Type(v, "app"); Type(v, "."); Ok(!v.SuggestOpen, "so does punctuation");
            Type(v, "app"); v.HandleKey(Key.Left, ModifierKeys.None); Ok(!v.SuggestOpen, "moving the caret closes it");
            v.SetCaret(d.Text.Length); Type(v, " appl"); Ok(v.SuggestOpen, "open"); v.HandleKey(Key.Back, ModifierKeys.None); Ok(!v.SuggestOpen, "Backspace closes it");
            Type(v, "l"); Ok(v.SuggestOpen, "typing a letter after that opens it again"); v.HandleKey(Key.LeftShift, ModifierKeys.Shift); Ok(v.SuggestOpen, "pressing Shift (for a capital) keeps it open");
            v.SetCaret(0); Ok(!v.SuggestOpen, "a click / caret move elsewhere closes it");
            Type(v, "app"); v.Document.Insert(0, "x"); Ok(!v.SuggestOpen, "an edit from elsewhere (undo, the other pane) closes it");
            // several carets, a selection, read only: no list
            var mc = WordView("applet applet\n"); mc.AddCaret(0); Type(mc, "app"); Ok(!mc.SuggestOpen, "no list with several carets");
            mc.HandleKey(Key.Space, ModifierKeys.Control); Ok(!mc.SuggestOpen, "nor with Ctrl+Space");
            var ro = WordView("applet applet\napp"); ro.ReadOnly = true; ro.HandleKey(Key.Space, ModifierKeys.Control); Ok(!ro.SuggestOpen, "nor in a read-only view");
            // the list is drawn under the caret, or above it at the bottom
            var dv = WordView(Words, other); Type(dv, "app"); dv.RenderNow();
            System.Windows.Point cp; dv.PosToPoint(dv.Caret, out cp);
            Ok(!dv.SuggestRect.IsEmpty && dv.SuggestRect.Top >= cp.Y + dv.LineHeight && dv.SuggestRect.Height >= 5 * dv.LineHeight, "the list is drawn below the caret's line, one row per word (" + dv.SuggestRect + ")");
            var sb = new StringBuilder(); for (int i = 0; i < 60; i++) sb.Append("applet apply line " + i + "\n");
            var low = new Document(sb.ToString()) { Eol = Eol.LF }; var lv = NewView(low, 800, 300);
            lv.SetCaret(low.Text.LineEnd(15)); lv.RenderNow(); lv.NewLine(); Type(lv, "app"); lv.RenderNow();
            lv.PosToPoint(lv.Caret, out cp);
            Ok(!lv.SuggestRect.IsEmpty && lv.SuggestRect.Bottom <= cp.Y + 1 && lv.SuggestRect.Bottom <= 300, "near the bottom it opens above the line (" + lv.SuggestRect + ", caret y " + cp.Y + ")");
            lv.CloseSuggestions(); lv.RenderNow(); Ok(lv.SuggestRect.IsEmpty, "closed: nothing drawn");
        }

        // ================================================================ v1.3: the setting, Ctrl+Space, macros, the window
        static void CompletionSettings()
        {
            const string Words = "applet applet apply Apple\n";
            EditorView.SuggestWords = false;
            var v = WordView(Words); var d = v.Document;
            Type(v, "app"); Ok(!v.SuggestOpen, "\"Suggest words as I type\" off: no list while typing");
            Ok(v.HandleKey(Key.Space, ModifierKeys.Control), "Ctrl+Space is taken");
            Eq(List(v), "applet,Apple,apply", "Ctrl+Space still shows it");
            Type(v, "l"); Eq(List(v), "applet,Apple,apply", "and typing narrows it while it's open");
            v.HandleKey(Key.Escape, ModifierKeys.None);
            EditorView.SuggestWords = true;
            // Ctrl+Space with fewer than 3 letters, or none
            var s = WordView(Words); Type(s, "a"); Ok(!s.SuggestOpen, "one letter: no list by itself");
            s.HandleKey(Key.Space, ModifierKeys.Control); Eq(List(s), "applet,Apple,apply", "Ctrl+Space after one letter");
            Eq(s.Document.Text.GetText(), Words + "a", "(and types no space)");
            s.CloseSuggestions(); Type(s, " "); s.HandleKey(Key.Space, ModifierKeys.Control);
            Eq(List(s), "applet,Apple,apply", "Ctrl+Space after a space: every word, most used first");
            s.CloseSuggestions(); s.TypeText("4"); s.HandleKey(Key.Space, ModifierKeys.Control); Ok(!s.SuggestOpen, "after a digit (a number): nothing");
            // macros: no list while recording or playing (they replay keys exactly)
            var w = new MainWindow(new NotesSettings(), false);
            var md = new Document(Words) { Eol = Eol.LF }; w.AddTab(md, true); var mv = w.ActiveView; mv.SetCaret(md.Text.Length);
            w.ToggleRecord(); Type(mv, "app"); Ok(!mv.SuggestOpen, "no list while a macro records");
            mv.HandleKey(Key.Enter, ModifierKeys.None); w.ToggleRecord();
            int lines = md.Text.LineCount; w.PlayMacro(1);
            Ok(!mv.SuggestOpen && md.Text.LineCount == lines + 1 && md.Text.GetText().EndsWith("app\napp\n"), "playing it types the letters and the Enter (no word was taken)");
            // the window: words from every open tab (not compare tabs), the setting applied and kept
            var t2 = new Document("lanternfish lanternfish\n") { Eol = Eol.LF }; w.AddTab(t2, false);
            w.Activate(w.Tabs.First(t => t.Doc == md)); mv = w.ActiveView; mv.SetCaret(md.Text.Length);
            Type(mv, "lan"); Eq(List(mv), "lanternfish", "words come from the other open tabs too");
            Ok(w.OpenDocs().Count == w.Tabs.Count(t => t.Diff == null), "every editor tab (no compare tabs)");
            w.Quit();
            var off = new MainWindow(new NotesSettings { SuggestWords = false }, false);
            Ok(!EditorView.SuggestWords, "the setting is applied by the window"); off.Quit();
            var on = new MainWindow(new NotesSettings(), false); Ok(EditorView.SuggestWords, "and it's on by default"); on.Quit();
            var oldS = P("old13-settings.json"); System.IO.File.WriteAllText(oldS, "{\"Look\":\"dark\",\"Recent\":[]}");
            var os = Json.Load<NotesSettings>(oldS); Ok(os != null && os.SuggestWords, "a 1.2 settings.json loads with suggestions on");
            var s2 = new NotesSettings { SuggestWords = false }; Json.Save(P("s13.json"), s2);
            Ok(!Json.Load<NotesSettings>(P("s13.json")).SuggestWords, "turning it off is kept");
            var sww = new MainWindow(new NotesSettings(), false);
            var sw = new SettingsWindow(sww); sw.Go("editor"); Eq(sw.CurrentPage, "editor", "the Editor settings page (with the switch) builds"); sw.Close(); sww.Quit();
            EditorView.SuggestWords = true;
        }

        // ================================================================ v1.3: words with digits and underscores
        static void CompletionWordChars()
        {
            const string Text = "item_2 item_2 item_3 _private _private __init__ v2beta 2fast 2fast x9 café_au_lait\n";
            Func<string, string> after = p => { var v = WordView(Text); Type(v, p); return List(v); };
            Eq(after("ite"), "item_2,item_3", "words with digits and _ (item_2 used twice)");
            Eq(after("_pr"), "_private", "a word starting with _");
            Eq(after("__i"), "__init__", "__init__");
            Eq(after("v2b"), "v2beta", "a digit inside a word");
            Eq(after("caf"), "café_au_lait", "letters outside ASCII");
            var n = WordView(Text); Type(n, "2fa"); Ok(!n.SuggestOpen, "a number-like word (starts with a digit) isn't completed");
            var c = new Document(Text).Words.Counts;
            Ok(!c.ContainsKey("2fast") && !c.ContainsKey("x") && c.ContainsKey("x9") && c["item_2"] == 2, "the index: no words starting with a digit, 2+ characters");
            Ok(new Document(new string('a', 65) + " " + new string('b', 64)).Words.Counts.Keys.SequenceEqual(new[] { new string('b', 64) }), "words longer than 64 characters aren't kept");
            // the window around the caret keeps only whole words
            int keep = WordIndex.WindowChars; WordIndex.WindowChars = 8;
            try
            {
                var t = new PieceTable("abcdef ghij klmnop");
                var wnd = WordIndex.Window(t, 9);   // 8 characters each side of "gh|ij": "bcdef ghij klmno", cut words dropped
                Eq(string.Join(",", wnd.Keys.OrderBy(k => k)), "ghij", "the window leaves out words cut by its edges");
            }
            finally { WordIndex.WindowChars = keep; }
        }

        // ================================================================ v1.3: the index, edit by edit
        static void WordIndexTests()
        {
            Func<Dictionary<string, int>, string> show = dd => string.Join(" ", dd.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value));
            var d = new Document("alpha beta gamma\nbeta delta_1 epsilon\n") { Eol = Eol.LF };
            var wi = d.Words; Ok(wi.Counts != null && wi.Builds == 1, "a small document is counted at once");
            Eq(show(wi.Counts), "alpha=1 beta=2 delta_1=1 epsilon=1 gamma=1", "the counts");
            d.Insert(2, "X"); Eq(show(wi.Counts), "alXpha=1 beta=2 delta_1=1 epsilon=1 gamma=1", "an insert inside a word replaces it");
            d.Delete(2, 1); d.Delete(5, 1); Eq(show(wi.Counts), "alphabeta=1 beta=1 delta_1=1 epsilon=1 gamma=1", "deleting a space joins two words");
            d.Insert(5, " "); d.Undo(); d.Undo(); Eq(show(wi.Counts), "alpha=1 beta=2 delta_1=1 epsilon=1 gamma=1", "undo keeps it right");
            Eq(wi.Builds, 1, "edits never recount the document");
            // random edits (typing, deleting, pasting, undo, redo) against a fresh count each time
            var rnd = new Random(13); var r = new Document("") { Eol = Eol.LF }; var rw = r.Words; var rc = rw.Counts; bool same = true; int bad = -1;
            string alphabet = "ab_1 \nAé";
            for (int i = 0; i < 1500 && same; i++)
            {
                int op = rnd.Next(10), len = r.Text.Length;
                if (op < 5 || len == 0) { var sb = new StringBuilder(); int n = rnd.Next(1, 6); for (int k = 0; k < n; k++) sb.Append(alphabet[rnd.Next(alphabet.Length)]); r.Insert(rnd.Next(len + 1), sb.ToString()); }
                else if (op < 8) { int p = rnd.Next(len); r.Delete(p, Math.Min(len - p, rnd.Next(1, 5))); }
                else if (op == 8) r.Undo(); else r.Redo();
                if (show(rw.Counts) != show(new Document(r.Text.GetText()).Words.Counts)) { same = false; bad = i; }
            }
            Ok(same, "1,500 random edits: the kept counts always match a fresh count" + (same ? "" : " (wrong after edit " + bad + ")"));
            Eq(rw.Builds, 1, "(never recounted)");
            // a reload (the text replaced without an edit) is noticed and counted again
            var f = P("words13.txt"); System.IO.File.WriteAllText(f, "one two three");
            var fd = Document.Open(f, null); Ok(fd.Words.Counts.ContainsKey("two"), "an opened file");
            System.IO.File.WriteAllText(f, "four five"); fd.Reload(null);
            Ok(fd.Words.Counts.ContainsKey("four") && !fd.Words.Counts.ContainsKey("two"), "after a reload the words are the new file's");
            // the background count: edits made while it runs are kept too
            int keep = WordIndex.BackgroundChars; WordIndex.BackgroundChars = 1000;
            try
            {
                var sb2 = new StringBuilder(); for (int i = 0; i < 200000; i++) sb2.Append("word").Append(i % 700).Append(' ').Append(i % 3 == 0 ? "\n" : "");
                var bd = new Document(sb2.ToString()) { Eol = Eol.LF }; var bw = bd.Words;
                Ok(bw.Counts == null, "past the limit the count runs in the background (null meanwhile)");
                for (int i = 0; i < 200; i++) { int p = rnd.Next(bd.Text.Length); if (i % 2 == 0) bd.Insert(p, "zz" + i + " "); else bd.Delete(p, Math.Min(3, bd.Text.Length - p)); }
                Ok(bw.WaitReady(10000), "the background count finishes");
                var fresh = new Document(bd.Text.GetText()).Words; fresh.WaitReady(10000);
                Ok(bw.Counts.Count > 700 && show(bw.Counts) == show(fresh.Counts), "with the 200 edits made meanwhile (" + bw.Counts.Count + " words)");
            }
            finally { WordIndex.BackgroundChars = keep; }
        }

        // ================================================================ v1.3: a 5 MB document
        static void CompletionBig()
        {
            var sb = new StringBuilder(5 * 1024 * 1024 + 200);
            int i = 0;
            while (sb.Length < 5 * 1024 * 1024) { sb.Append("        var itemName").Append(i % 5000).Append(" = computeValue_").Append(i % 300).Append("(record").Append(i).Append(", \"text\");\r\n"); i++; }
            var d = new Document(sb.ToString()) { Lang = Languages.ForFile("x.cs"), Eol = Eol.CRLF };
            var v = NewView(d, 1200, 800);
            v.OtherDocs = () => new[] { d };
            v.SetCaret(d.Text.LineEnd(i / 2)); v.RenderNow(); v.NewLine();
            var sw = Stopwatch.StartNew();
            Type(v, "com"); double first = v.LastSuggestMs; v.RenderNow(); double firstKey = sw.Elapsed.TotalMilliseconds;
            Ok(v.SuggestOpen && v.Suggestions.Count == 10 && v.Suggestions.All(x => x.StartsWith("computeValue_")), "5 MB: the list opens (" + v.Suggestions.FirstOrDefault() + "...)");
            Ok(first < 60, "the first lookup reads only around the caret while the file is counted (" + first.ToString("0.0") + " ms)");
            Ok(d.Words.WaitReady(20000), "the background count of 5 MB finishes (" + d.Words.BuildMs.ToString("0") + " ms)");
            var times = new List<double>();
            foreach (var ch in "puteValue_1") { Type(v, ch.ToString()); times.Add(v.LastSuggestMs); v.RenderNow(); }
            times.Sort(); double worst = times[times.Count - 1];
            Ok(v.SuggestOpen && v.Suggestions.All(x => x.StartsWith("computeValue_1")), "typing on narrows it (" + v.Suggestions.FirstOrDefault() + "...)");
            Ok(worst < 40, "lookups with the whole file counted stay quick (worst " + worst.ToString("0.0") + " ms)");
            Eq(d.Words.Builds, 1, "typing never recounts the file");
            v.AcceptSuggestion();
            Ok(d.Text.LineText(d.Text.LineOf(v.Caret)).Trim().StartsWith("computeValue_1") && !v.SuggestOpen, "accept in the 5 MB file");
            report.Add("Word completion, 5 MB file (" + d.Words.Counts.Count.ToString("N0") + " different words): first lookup " + first.ToString("0.0") + " ms (128K around the caret, first key + redraw " + firstKey.ToString("0") + " ms), background count " + d.Words.BuildMs.ToString("0") + " ms, then lookups " + times[0].ToString("0.0") + "-" + worst.ToString("0.0") + " ms per key");
        }
    }
}
