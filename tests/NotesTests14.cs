// Hallow Notes 1.4 tests: more encodings (UTF-16 / UTF-32 with and without a BOM, the code pages, reopen with / convert to, detection
// unchanged), the bookmark tools (copy / cut / delete / paste over bookmarked lines, remove the others, invert, bookmark matches; one
// undo step that gives the bookmarks back) and printing - only the layout (tabs, wrapping, rows per page, pages, header text) and
// drawing pages in memory: nothing is ever sent to a printer and no print dialog is opened. Same rules as NotesTests.cs: made-up text
// only, everything written is inside the test folder, a fake clipboard, no window shown.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowNotes.Tests
{
    public static partial class Run
    {
        static string Txt(Document d) { return d.Text.GetText(); }
        static string Marks(Document d) { return string.Join(",", d.Bookmarks); }

        // ================================================================ v1.4: encodings
        static void Encodings14()
        {
            Ok(Encodings.All.All(Encodings.Available), "every encoding in the menus is built into .NET 4.8 here (" + Encodings.All.Length + ")");
            Eq(Encodings.All.Length, Encodings.All.Distinct().Count(), "no encoding is listed twice");
            Eq(Encodings.All.Select(Encodings.Name).Distinct().Count(), Encodings.All.Length, "every name is different");
            Ok(Encodings.All.All(e => Encodings.Parse(e.ToString(), Enc.Utf8) == e && Encodings.Parse(Encodings.Name(e), Enc.Utf8) == e), "each one reads back from its session name and its menu name");
            Ok(Encodings.Parse("Utf16LE", Enc.Utf8) == Enc.Utf16LE && Encodings.Parse("Win1252", Enc.Utf8) == Enc.Win1252 && Encodings.Parse("Utf8Bom", Enc.Utf8) == Enc.Utf8Bom, "sessions saved before 1.4 still read (the old names)");
            Eq((int)Enc.Win1252, 4, "the old values are unchanged");
            Eq(Encodings.Name(Enc.Win1251), "Windows-1251", "Windows code page names"); Eq(Encodings.Name(Enc.Iso8859_15), "ISO-8859-15", "ISO names");
            Eq(Encodings.CodePage(Enc.ShiftJis), 932, "Shift-JIS is code page 932"); Eq(Encodings.CodePage(Enc.Utf32BE), 12001, "UTF-32 BE is 12001");
            Ok(Encodings.All.All(e => Encodings.IsUnicode(e) == Encodings.Unicode.Contains(e)), "the Unicode ones are the top of the menu");
            Ok(Encodings.All.Where(e => !Encodings.IsUnicode(e)).All(e => Encodings.Groups.Count(g => g.Value.Contains(e)) == 1), "every code page is in one region");

            // Unicode: every variant round trips, has (or hasn't) its BOM, and is detected when it can be
            const string text = "Grüße, naïve café – “quotes” 漢字 😀\r\nline 2\r\n";
            foreach (var e in Encodings.Unicode)
            {
                var bytes = Encodings.ToBytes(text, e);
                var bom = Encodings.Bom(e);
                Ok(bom.Length == 0 || bytes.Take(bom.Length).SequenceEqual(bom), Encodings.Name(e) + ": " + (bom.Length > 0 ? "starts with its BOM" : "no BOM"));
                Eq(new PieceTable(Encodings.Decode(bytes, e).Buffer).GetText(), text, Encodings.Name(e) + " round trip (read as it)");
                var f = P("enc14-" + e + ".txt"); File.WriteAllBytes(f, bytes);
                bool detectable = e != Enc.Utf32LENoBom && e != Enc.Utf32BENoBom;
                var d = Document.Open(f, detectable ? (Enc?)null : e);
                Eq(d.Encoding, e, Encodings.Name(e) + (detectable ? " is detected" : " opens when asked for"));
                Ok(!d.Binary, Encodings.Name(e) + " isn't taken for a binary file");
                d.Insert(0, "x"); d.Delete(0, 1); d.Save(f);
                Ok(File.ReadAllBytes(f).SequenceEqual(bytes), "save " + Encodings.Name(e) + " is byte-identical");
            }
            // detection: UTF-32's BOM is sure; UTF-16 LE with a BOM followed by text isn't mistaken for it
            Eq(Encodings.Decode(new byte[] { 0xFF, 0xFE, 0x41, 0 }, null).Encoding, Enc.Utf16LE, "FF FE 41 00 = UTF-16 LE (not UTF-32)");
            Eq(Encodings.Decode(new byte[] { 0xFF, 0xFE, 0, 0, 0x41, 0, 0, 0 }, null).Encoding, Enc.Utf32LE, "FF FE 00 00 = UTF-32 LE");
            Eq(Encodings.Decode(new byte[] { 0, 0, 0xFE, 0xFF, 0, 0, 0, 0x41 }, null).Encoding, Enc.Utf32BE, "00 00 FE FF = UTF-32 BE");
            // a file with a BOM read as "... without BOM": the BOM isn't shown as a character and is kept
            var fb = P("enc14-bom.txt"); File.WriteAllBytes(fb, Encodings.ToBytes("hello", Enc.Utf16LE));
            var db = Document.Open(fb, Enc.Utf16LENoBom);
            Ok(db.Encoding == Enc.Utf16LE && Txt(db) == "hello", "reopened as UTF-16 LE without BOM: the BOM is skipped and kept (the file has one)");
            db.Reload(Enc.Utf8); Ok(Txt(db).IndexOf('\uFEFF') < 0, "and as UTF-8 the bytes are just read");
            var f8 = P("enc14-bom8.txt"); File.WriteAllBytes(f8, Encodings.ToBytes("hi", Enc.Utf8Bom));
            var d8 = Document.Open(f8, Enc.Utf8); Ok(d8.Encoding == Enc.Utf8Bom && Txt(d8) == "hi", "a UTF-8 BOM file reopened as UTF-8 keeps its BOM (no stray character)");

            // code pages: text written by .NET itself in that code page opens (when asked for), saves byte for byte and fits
            var samples = new Dictionary<Enc, string> {
                { Enc.Win1250, "Zażółć gęślą jaźń" }, { Enc.Iso8859_2, "Příliš žluťoučký kůň" }, { Enc.Win1251, "Привет, мир" }, { Enc.Koi8R, "Съешь же ещё этих булок" },
                { Enc.Koi8U, "Ґанок і їжак" }, { Enc.Iso8859_5, "Добрый день" }, { Enc.Dos866, "Здравствуй" }, { Enc.Win1253, "Καλημέρα κόσμε" }, { Enc.Iso8859_7, "Γειά σου" },
                { Enc.Win1254, "İstanbul ğüşöç" }, { Enc.Iso8859_9, "Ağaç şişe" }, { Enc.Win1255, "שלום עולם" }, { Enc.Iso8859_8, "שלום" }, { Enc.Win1256, "مرحبا بالعالم" },
                { Enc.Iso8859_6, "مرحبا" }, { Enc.Win1257, "Ąžuolas ėjo" }, { Enc.Iso8859_4, "Ąžuolas" }, { Enc.Iso8859_13, "Ąžuolas, ļoti" }, { Enc.Win874, "สวัสดีครับ" },
                { Enc.Win1258, "Ti\u00EA\u0301ng Vi\u00EA\u0323t, \u0111\u01B0\u01A1ng" }, { Enc.ShiftJis, "日本語のテキスト、カタカナ" }, { Enc.EucJp, "日本語のテキスト" }, { Enc.Gbk, "简体中文测试" }, { Enc.Gb18030, "中文 😀 漢字" },
                { Enc.Big5, "繁體中文測試" }, { Enc.Korean, "한국어 텍스트" }, { Enc.EucKr, "한국어" }, { Enc.Iso8859_1, "Café ñandú" }, { Enc.Iso8859_15, "Prix 5 €, œuvre" },
                { Enc.Dos850, "Ça coûte" }, { Enc.Dos437, "Größe ½ ░▒▓" }, { Enc.Iso8859_3, "Ħaġa ċara" }, { Enc.Win1252, "Café – €5" } };
            Ok(Encodings.All.Where(e => !Encodings.IsUnicode(e)).All(samples.ContainsKey), "every code page has a sample here");
            foreach (var kv in samples)
            {
                var e = kv.Key; var s = kv.Value + "\r\nline 2 ascii\r\n";
                var bytes = Encoding.GetEncoding(Encodings.CodePage(e)).GetBytes(s);
                Eq(Encoding.GetEncoding(Encodings.CodePage(e)).GetString(bytes), s, Encodings.Name(e) + ": the sample fits (checking the test itself)");
                Ok(Encodings.ToBytes(s, e).SequenceEqual(bytes), Encodings.Name(e) + ": written like .NET writes it");
                Ok(Encodings.CanHold(new PieceTable(s).Snapshot(), e), Encodings.Name(e) + " can hold its sample");
                var f = P("enc14-cp" + Encodings.CodePage(e) + ".txt"); File.WriteAllBytes(f, bytes);
                var d = Document.Open(f, e);
                Eq(Txt(d), s, "open as " + Encodings.Name(e));
                Eq(d.Encoding, e, Encodings.Name(e) + " is kept");
                d.Insert(0, "x"); d.Delete(0, 1); d.Save(f);
                Ok(File.ReadAllBytes(f).SequenceEqual(bytes), "save " + Encodings.Name(e) + " is byte-identical");
            }
            // detection stays as before: a code page file isn't guessed (only UTF-8 or Windows-1252)
            var fj = P("enc14-sjis.txt"); var sj = Encoding.GetEncoding(932).GetBytes("日本語のテキスト\r\n"); File.WriteAllBytes(fj, sj);
            var dj = Document.Open(fj, null);
            Eq(dj.Encoding, Enc.Win1252, "a Shift-JIS file opens as Windows-1252, like before (no guessing)");
            dj.Reload(Enc.ShiftJis); Eq(Txt(dj), "日本語のテキスト\r\n", "Reopen with encoding > Japanese > Shift-JIS shows it right");
            Eq(dj.Encoding, Enc.ShiftJis, "and the tab is Shift-JIS now"); Ok(!dj.IsDirty, "(reopening isn't an edit)");
            dj.Insert(dj.Text.Length, "追加"); dj.Save(fj);
            Ok(File.ReadAllBytes(fj).SequenceEqual(Encoding.GetEncoding(932).GetBytes("日本語のテキスト\r\n追加")), "an edit saves in Shift-JIS");
            Eq(Encodings.Decode(Encoding.GetEncoding(1251).GetBytes("Привет"), null).Encoding, Enc.Win1252, "Windows-1251 bytes are read as Windows-1252 until reopened");
            // what can't be held
            Ok(!Encodings.CanHold(new PieceTable("漢").Snapshot(), Enc.Win1251), "Windows-1251 can't hold CJK");
            Ok(!Encodings.CanHold(new PieceTable("café").Snapshot(), Enc.Koi8R), "KOI8-R can't hold é");
            Ok(!Encodings.CanHold(new PieceTable("ok 😀").Snapshot(), Enc.ShiftJis), "Shift-JIS can't hold an emoji");
            Ok(Encodings.CanHold(new PieceTable("ok 😀 Привет é").Snapshot(), Enc.Gb18030), "GB18030 holds everything");
            Ok(Encodings.CanHold(new PieceTable("ok 😀").Snapshot(), Enc.Utf32BENoBom), "Unicode holds everything");
            Ok(Encodings.ToBytes("ā", Enc.Win1251).SequenceEqual(new[] { (byte)'?' }), "a character that doesn't fit is written as ? (no 'best fit' guess)");
            // a big file in a code page: quick enough
            var big = new StringBuilder(); for (int i = 0; i < 100000; i++) big.Append("Строка номер ").Append(i).Append(" - текст\r\n");
            var fbig = P("enc14-big1251.txt"); File.WriteAllBytes(fbig, Encoding.GetEncoding(1251).GetBytes(big.ToString()));
            var sw = Stopwatch.StartNew(); var dbig = Document.Open(fbig, Enc.Win1251); var ms = sw.ElapsedMilliseconds;
            Ok(dbig.Text.LineCount == 100001 && ms < 3000, "a 3 MB Windows-1251 file opens (" + ms + " ms)");
            report.Add("1.4: open a 3 MB Windows-1251 file (100,000 lines): " + ms + " ms");

            // the window: Convert to (the text stays, the next save writes the new encoding; says when something won't fit)
            var w = new MainWindow(new NotesSettings(), false);
            var fc = P("enc14-convert.txt"); File.WriteAllBytes(fc, Encoding.UTF8.GetBytes("Привет"));
            var t = w.OpenFile(fc, 0, 0, 0); var dc = w.Active.Doc;
            var m = w.ConvertTo(dc, Enc.Win1251);
            Ok(m != null && m.Contains("Windows-1251") && dc.IsDirty && dc.Encoding == Enc.Win1251 && Txt(dc) == "Привет", "Convert to Windows-1251: same text, marked unsaved (" + m + ")");
            Ok(w.Save(w.Active, false), "saved");
            Ok(File.ReadAllBytes(fc).SequenceEqual(Encoding.GetEncoding(1251).GetBytes("Привет")), "the file is Windows-1251 now");
            Eq(w.EncodingText, "Windows-1251", "the status bar shows it");
            m = w.ConvertTo(dc, Enc.Iso8859_1);
            Ok(m != null && m.Contains("can't be stored"), "converting to an encoding that can't hold the text says so (" + m + ")");
            w.ConvertTo(dc, Enc.Utf16BENoBom); w.Save(w.Active, false);
            Ok(File.ReadAllBytes(fc).SequenceEqual(new UnicodeEncoding(true, false).GetBytes("Привет")), "converted to UTF-16 BE without BOM");
            w.ReloadTab(w.Active, Enc.Utf16BENoBom); Eq(Txt(dc), "Привет", "reopened with encoding UTF-16 BE");
            // the session keeps a code page
            w.ConvertTo(dc, Enc.Koi8R); w.Save(w.Active, false);
            Eq(Encodings.Parse(dc.Encoding.ToString(), Enc.Utf8), Enc.Koi8R, "the session name of KOI8-R reads back");
            // the menus: Unicode first, then a submenu per region; the current one is ticked (and its region)
            var menu = new MenuItem(); var picked = new List<Enc>();
            MainWindow.FillEncodings(menu, Enc.ShiftJis, x => picked.Add(x));
            var items = menu.Items.Cast<object>().ToList();
            Eq(items.Count, 6 + 1 + 1 + Encodings.Groups.Length, "the menu: 6 UTF-8 / UTF-16 ones, UTF-32 (a submenu of 4), a line, 14 regions");
            Eq(((MenuItem)items[6]).Items.Count, 4, "UTF-32 LE / BE with and without BOM");
            Eq((string)((MenuItem)items[0]).Header, "UTF-8", "UTF-8 first");
            Ok(items[7] is Separator, "then a line");
            var jp = items.OfType<MenuItem>().First(x => (string)x.Header == "Japanese");
            Ok(jp.IsChecked && items.OfType<MenuItem>().Count(x => x.IsChecked) == 1, "the region of the current encoding is ticked (only it)");
            var sjItem = jp.Items.OfType<MenuItem>().First(x => (string)x.Header == "Shift-JIS");
            Ok(sjItem.IsChecked, "and the encoding inside it");
            var cy = items.OfType<MenuItem>().First(x => (string)x.Header == "Cyrillic");
            cy.Items.OfType<MenuItem>().First(x => (string)x.Header == "KOI8-R").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Ok(picked.Count == 1 && picked[0] == Enc.Koi8R, "picking Cyrillic > KOI8-R picks it");
            w.Quit();
        }

        // ================================================================ v1.4: bookmark tools
        static void Bookmarks14()
        {
            Func<string, int[], Document> doc = (s, marks) => { var x = new Document(s) { Eol = s.Contains("\r\n") ? Eol.CRLF : Eol.LF }; x.SetBookmarks(marks); return x; };
            const string five = "a\nb\nc\nd\ne\n";
            var d = doc(five, new[] { 1, 3 });
            Eq(BookmarkTools.RealLines(d.Text), 5, "5 lines (the empty one after the last break doesn't count)");
            Eq(BookmarkTools.Copy(d), "b\nd\n", "copy: the bookmarked lines, each with its line break");
            Eq(BookmarkTools.Copy(doc("a\r\nb\r\nc", new[] { 0, 2 })), "a\r\nc\r\n", "the last line without a break gets the document's own");
            // delete bookmarked lines, then undo / redo (text and bookmarks)
            Eq(BookmarkTools.DeleteMarked(d, null), 2, "delete: two lines");
            Eq(Txt(d), "a\nc\ne\n", "the bookmarked lines are gone"); Eq(Marks(d), "", "and so are their bookmarks");
            d.Undo(); Eq(Txt(d), five, "Ctrl+Z puts the lines back"); Eq(Marks(d), "1,3", "with their bookmarks");
            d.Redo(); Eq(Txt(d), "a\nc\ne\n", "redo deletes them again"); Eq(Marks(d), "", "(no bookmarks)");
            Eq(d.UndoCount, 1, "one undo step");
            // remove lines that aren't bookmarked
            d = doc(five, new[] { 1, 3 });
            Eq(BookmarkTools.DeleteUnmarked(d, null), 3, "three lines without a bookmark");
            Eq(Txt(d), "b\nd\n", "only the bookmarked lines are left"); Eq(Marks(d), "0,1", "still bookmarked");
            d.Undo(); Ok(Txt(d) == five && Marks(d) == "1,3", "undo gives both back");
            // the last line (no break after it), everything, CRLF
            d = doc("a\nb\nc", new[] { 2 }); BookmarkTools.DeleteMarked(d, null); Eq(Txt(d), "a\nb", "deleting the last line takes the break before it");
            d = doc("a\nb\nc", new[] { 0, 1, 2 }); BookmarkTools.DeleteMarked(d, null); Eq(Txt(d), "", "deleting every line leaves nothing");
            d = doc("a\r\nb\r\nc", new[] { 1, 2 }); BookmarkTools.DeleteMarked(d, null); Eq(Txt(d), "a", "CRLF: the whole break goes");
            d = doc("a\r\nb\r\nc\r\n", new[] { 0 }); BookmarkTools.DeleteMarked(d, null); Eq(Txt(d), "b\r\nc\r\n", "the first line");
            d = doc("a\nb\nc\nd\n", new[] { 0, 2, 3 }); BookmarkTools.DeleteUnmarked(d, null); Eq(Txt(d), "a\nc\nd\n", "a bookmark below a removed line moves up with its line"); Eq(Marks(d), "0,1,2", "(0, 1, 2)");
            // paste over bookmarked lines
            d = doc(five, new[] { 1, 3 });
            Eq(BookmarkTools.PasteOver(d, "X\r\n", null), 2, "paste over two lines");
            Eq(Txt(d), "a\nX\nc\nX\ne\n", "each bookmarked line is the pasted text (its last break dropped)"); Eq(Marks(d), "1,3", "bookmarks stay");
            d.Undo(); Ok(Txt(d) == five && Marks(d) == "1,3", "undo");
            d = doc("a\r\nb\r\nc\r\nd\r\n", new[] { 0, 2 });
            BookmarkTools.PasteOver(d, "X\nY", null);
            Eq(Txt(d), "X\r\nY\r\nb\r\nX\r\nY\r\nd\r\n", "several pasted lines get the document's line breaks"); Eq(Marks(d), "0,3", "the bookmark is on the first pasted line");
            d.Undo(); Eq(Marks(d), "0,2", "undo puts the bookmarks back where they were");
            // invert
            d = doc(five, new[] { 1, 3 }); var old = BookmarkTools.Invert(d);
            Eq(Marks(d), "0,2,4", "invert: every other line (not the empty one after the last break)"); Eq(string.Join(",", old), "1,3", "and gives back the old ones");
            d = doc("x\ny", new int[0]); BookmarkTools.Invert(d); Eq(Marks(d), "0,1", "invert with none = all");
            // bookmark lines with matches
            d = doc("apple\nbanana\ncherry\navocado\nmango\n", new[] { 2 }); int hits;
            Eq(BookmarkTools.MarkMatches(d, new Regex("an"), out hits), 2, "two lines with \"an\" get a bookmark");
            Eq(hits, 3, "(three matches: banana has two)"); Eq(Marks(d), "1,2,4", "added to the one already there");
            Eq(BookmarkTools.MarkMatches(d, new Regex("an"), out hits), 0, "again: nothing new");
            Eq(BookmarkTools.MarkMatches(d, new Regex("zzz"), out hits), 0, "no match: nothing");
            // read-only and no bookmarks do nothing
            d = doc(five, new[] { 1 }); d.ReadOnly = true; Eq(BookmarkTools.DeleteMarked(d, null), 0, "a read-only tab isn't changed"); Eq(Txt(d), five, "(text kept)");
            d = doc(five, new int[0]); Eq(BookmarkTools.DeleteMarked(d, null), 0, "no bookmarks: nothing deleted");
            // big: 100,000 lines, every other one bookmarked (done as one edit)
            var sb = new StringBuilder(); for (int i = 0; i < 100000; i++) sb.Append("line ").Append(i).Append("\r\n");
            d = new Document(sb.ToString()) { Eol = Eol.CRLF }; d.SetBookmarks(Enumerable.Range(0, 50000).Select(i => i * 2));
            var sw = Stopwatch.StartNew(); BookmarkTools.DeleteUnmarked(d, null); var ms = sw.ElapsedMilliseconds;
            Ok(d.Text.LineCount == 50001 && d.Text.LineText(1) == "line 2" && d.Text.LineText(49999) == "line 99998" && d.Bookmarks.Count == 50000 && d.Bookmarks[49999] == 49999, "100,000 lines: the 50,000 unbookmarked ones removed (" + ms + " ms)");
            Ok(ms < 3000, "quickly");
            sw.Restart(); d.Undo(); Ok(d.Text.LineCount == 100001 && d.Bookmarks.Count == 50000 && d.Bookmarks[1] == 2, "and undone (" + sw.ElapsedMilliseconds + " ms)");
            report.Add("1.4: remove 50,000 unbookmarked lines of 100,000: " + ms + " ms");
            sw.Restart(); BookmarkTools.PasteOver(d, "pasted", null); ms = sw.ElapsedMilliseconds;
            Ok(d.Text.LineText(0) == "pasted" && d.Text.LineText(1) == "line 1" && d.Text.LineText(99998) == "pasted", "paste over 50,000 bookmarked lines (" + ms + " ms)");

            // the window: the Search > Bookmarks commands, the clipboard (a fake one), Ctrl+Z, the find panel's Bookmark button
            var w = new MainWindow(new NotesSettings(), false);
            var wd = new Document("alpha\nbeta\ngamma\ndelta\nepsilon\n") { Eol = Eol.LF }; w.AddTab(wd, true); var v = w.ActiveView;
            Ok(w.BookmarkTool("copy") == null, "no bookmarks: the tools say so and do nothing");
            wd.SetBookmarks(new[] { 1, 3 });
            EditorView.Board.SetText("");
            Ok(w.BookmarkTool("copy").StartsWith("Copied 2 lines"), "Copy bookmarked lines");
            Eq(EditorView.Board.GetText(), "beta\ndelta\n", "the clipboard has them");
            Ok(w.BookmarkTool("cut").StartsWith("Cut 2 lines"), "Cut bookmarked lines");
            Ok(Txt(wd) == "alpha\ngamma\nepsilon\n" && EditorView.Board.GetText() == "beta\ndelta\n", "cut = copied and removed");
            Ok(wd.IsDirty, "the tab is unsaved");
            v.Undo(); Ok(Txt(wd) == "alpha\nbeta\ngamma\ndelta\nepsilon\n" && Marks(wd) == "1,3", "Ctrl+Z in the editor puts them back, bookmarks too");
            EditorView.Board.SetText("NEW\n");
            w.BookmarkTool("paste"); Eq(Txt(wd), "alpha\nNEW\ngamma\nNEW\nepsilon\n", "Paste to (replace) bookmarked lines");
            v.Undo();
            w.BookmarkTool("invert"); Eq(Marks(wd), "0,2,4", "Invert bookmarks");
            Ok(w.InfoText != null && w.InfoText.Contains("inverted"), "says so, with Undo in the bar");
            w.BookmarkTool("unmarked"); Eq(Txt(wd), "alpha\ngamma\nepsilon\n", "Remove lines that aren't bookmarked");
            v.Undo(); w.BookmarkTool("delete"); Eq(Txt(wd), "beta\ndelta\n", "Delete bookmarked lines");
            v.Undo(); Eq(Txt(wd), "alpha\nbeta\ngamma\ndelta\nepsilon\n", "undo");
            wd.ClearBookmarks();
            w.ShowFind("find"); w.SetFindOptions("ta", false, false, false);
            var bm = w.BookmarkMatches();
            Ok(bm != null && bm.StartsWith("Bookmarked 2 lines"), "the find panel's Bookmark marks every line with a match (" + bm + ")");
            Eq(Marks(wd), "1,3", "beta and delta");
            Ok(w.StatusJson().Contains("\"bookmarks\":2"), "status.json counts them (a number only)");
            w.SetFindOptions("(", false, false, true); Ok(w.BookmarkMatches() == null, "a broken pattern marks nothing");
            w.HideFind();
            w.Quit();
        }

        // ================================================================ v1.4: printing (layout only - nothing is printed)
        static void Print14()
        {
            byte[] k;
            Eq(PrintLayout.Expand("a\tb", 4), "a   b", "a tab goes to the next stop");
            Eq(PrintLayout.Expand("\t\tx", 2), "    x", "two tabs at width 2");
            Eq(PrintLayout.Expand("abcd\tx", 4), "abcd    x", "a tab right on a stop is a full one");
            var ex = PrintLayout.Expand("a\tb", 4, new byte[] { 1, 2, 3 }, out k);
            Eq(string.Join("", k), "12223", "token colours follow the expanded tab (a, 3 spaces, b)");
            // wrapping
            Func<string, int, string> wrap = (s, c) => string.Join("|", PrintLayout.Wrap(s, c).Select(x => s.Substring(x[0], x[1])));
            Eq(wrap("short", 10), "short", "a short line is one row");
            Eq(wrap("", 10), "", "an empty line is one empty row"); Eq(PrintLayout.Wrap("", 10).Count, 1, "(one row)");
            Eq(wrap("hello world foo bar", 8), "hello |world |foo bar", "long lines break after a space");
            Eq(wrap("abcdefghij", 4), "abcd|efgh|ij", "a long word is cut at the edge");
            Eq(wrap("a bcdefghijkl", 6), "a bcde|fghijk|l", "a space too far back isn't used");
            Eq(PrintLayout.Wrap("abc😀def", 4)[0][1], 3, "a surrogate pair isn't split");
            // how much fits: Letter, 0.625 inch margins, 17 px lines, 7.8 px characters, a 30 px header, a 3-column gutter
            int cols, rows;
            PrintLayout.Fit(816, 1056, 60, 17, 7.8, 30, 3, out cols, out rows);
            Eq(cols, 86, "86 characters across ((816 - 120) / 7.8 = 89, minus the line numbers)"); Eq(rows, 53, "53 rows down ((1056 - 120 - 30) / 17)");
            PrintLayout.Fit(816, 1056, 60, 17, 7.8, 0, 0, out cols, out rows);
            Eq(cols, 89, "no line numbers: 89"); Eq(rows, 55, "no header: 55");
            PrintLayout.Fit(100, 100, 60, 17, 7.8, 0, 0, out cols, out rows); Ok(cols == 1 && rows == 1, "a tiny page still gets one row of one character");
            Eq(PrintLayout.GutterCols(9), 2, "line numbers up to 9: 2 columns"); Eq(PrintLayout.GutterCols(10), 3, "up to 99: 3"); Eq(PrintLayout.GutterCols(12345), 6, "12,345: 6");
            // pages
            var lines = Enumerable.Range(0, 120).Select(i => "line " + i).ToList();
            var pages = PrintLayout.Paginate(i => lines[i], lines.Count, 80, 50);
            Eq(pages.Count, 3, "120 lines at 50 rows a page = 3 pages");
            Eq(string.Join(",", pages.Select(p => p.Length)), "50,50,20", "50 + 50 + 20 rows");
            Ok(pages[1][0].Line == 50 && pages[1][0].First, "page 2 starts with line 51");
            var longLines = new List<string> { "x", new string('y', 25), "z" };
            pages = PrintLayout.Paginate(i => longLines[i], 3, 10, 2);
            Eq(string.Join(" / ", pages.Select(p => string.Join(",", p.Select(r => r.Line + ":" + r.Col + ":" + r.Len + (r.First ? "*" : ""))))), "0:0:1*,1:0:10* / 1:10:10,1:20:5 / 2:0:1*", "a wrapped line goes on to the next page (only its first row gets a number)");
            pages = PrintLayout.Paginate(i => "", 0, 80, 50);
            Ok(pages.Count == 1 && pages[0].Length == 0, "an empty document is one empty page");
            Eq(PrintLayout.PageText(0, 3), "Page 1 of 3", "the header says Page 1 of 3"); Eq(PrintLayout.PageText(11, 12), "Page 12 of 12", "and Page 12 of 12");
            Ok(PrintLayout.DefaultPage(true).Width < 800 && PrintLayout.DefaultPage(false).Width == 816, "A4 where metric, else Letter (until a printer is chosen)");

            // a job: the document's lines in the editor's font; switching the header / line numbers changes what fits
            var text = string.Join("\r\n", Enumerable.Range(0, 300).Select(i => "    public int Field" + i + " = " + i + ";   // a comment\tafter a tab")) + "\r\n";
            var d = new Document(text) { Eol = Eol.CRLF, FilePath = P("Print.cs"), Lang = Languages.ForFile("x.cs") };
            var letter = PrintLayout.DefaultPage(false);
            var job = new PrintJob(d, "Print.cs", "Consolas", 13, letter, true, true, true);
            Eq(job.Lines, 300, "300 lines (not the empty one after the last break)");
            Ok(job.Rows > 30 && job.Cols > 60, "a Letter page at 13 px: " + job.Rows + " rows of " + job.Cols + " characters");
            Eq(job.PageCount, (int)Math.Ceiling(300.0 / job.Rows), "pages = lines / rows (no line is long enough to wrap)");
            Eq(job.Gutter, 4, "line numbers up to 300: 4 columns");
            var noHead = new PrintJob(d, "Print.cs", "Consolas", 13, letter, false, false, false);
            Ok(noHead.Rows > job.Rows && noHead.Cols == job.Cols + job.Gutter, "without the header more rows fit, without line numbers more columns");
            var big = new PrintJob(d, "Print.cs", "Consolas", 26, letter, true, true, true);
            Ok(big.PageCount > job.PageCount, "a bigger font needs more pages (" + big.PageCount + ")");
            var pg = job.Paginator();
            Eq(pg.PageCount, job.PageCount, "the paginator (what the printer gets) has the same pages");
            var dp = pg.GetPage(0);
            Ok(Math.Abs(dp.Size.Width - 816) < 0.1 && dp.Visual != null, "a page is drawn at the paper's size (in memory only)");
            // drawn: dark text on white, colours from the light theme
            var bmp = new RenderTargetBitmap(816, 1056, 96, 96, PixelFormats.Pbgra32); bmp.Render(dp.Visual);
            var px = new byte[816 * 1056 * 4]; bmp.CopyPixels(px, 816 * 4, 0);
            int dark = 0, coloured = 0, white = 0;
            for (int i = 0; i < px.Length; i += 4)
            {
                int b = px[i], g = px[i + 1], r = px[i + 2];
                if (r > 245 && g > 245 && b > 245) white++;
                if (r + g + b < 200) dark++;
                if (Math.Abs(r - g) > 60 || Math.Abs(g - b) > 60) coloured++;
            }
            Ok(white > px.Length / 4 * 0.8, "the page is white paper");
            Ok(dark > 500, "with dark text on it");
            Ok(coloured > 200, "and token colours (keywords, numbers, comments)");
            var mono = new PrintJob(d, "Print.cs", "Consolas", 13, letter, true, true, false); var dp2 = mono.Paginator().GetPage(0);
            bmp = new RenderTargetBitmap(816, 1056, 96, 96, PixelFormats.Pbgra32); bmp.Render(dp2.Visual); bmp.CopyPixels(px, 816 * 4, 0);
            coloured = 0; for (int i = 0; i < px.Length; i += 4) { int b = px[i], g = px[i + 1], r = px[i + 2]; if (Math.Abs(r - g) > 60 || Math.Abs(g - b) > 60) coloured++; }
            Ok(coloured < 50, "Colours off: black (and grey) only");
            pg.PageSize = new Size(1056, 816);
            Ok(job.Cols > 100 && job.PageCount > (int)Math.Ceiling(300.0 / 53), "the printer's own paper size (landscape here) lays it out again");

            // the preview window (made, never shown), Ctrl+P, the switches - printing itself is refused in test mode
            var w = new MainWindow(new NotesSettings(), false);
            w.AddTab(d, true);
            Ok(w.Command(Key.P, true, false, false), "Ctrl+P opens the print preview");
            var pw = w.ShowPrint();
            Ok(pw != null && pw.Job.PageCount >= 2 && pw.Job.Title == "Print.cs", "the preview has the document's pages and name");
            pw.Go(1); Eq(pw.Page, 1, "next page"); pw.Go(99); Eq(pw.Page, pw.Job.PageCount - 1, "can't go past the last page"); pw.Go(-5); Eq(pw.Page, 0, "or before the first");
            int c0 = pw.Job.Cols; w.S.PrintLineNumbers = false; pw.Rebuild();
            Ok(pw.Job.Cols > c0, "turning line numbers off makes room");
            w.S.PrintLineNumbers = true; pw.Close();
            var empty = new MainWindow(new NotesSettings(), false);
            var ep = new PrintWindow(empty, new Document(""), "new 1"); Eq(ep.Job.PageCount, 1, "an empty tab prints one empty page");
            ep.Close(); empty.Quit();
            w.Quit();
        }
    }
}
