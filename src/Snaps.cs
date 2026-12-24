// Hallow Notes - "--snap <folder>": the main views drawn to PNGs in dark and light from made-up text only (nothing is read from or
// written to disk except the PNGs, no pipe, no settings, a fake clipboard): code with highlighting and dirty tabs, find / replace,
// find in files results, compare, split view, settings, and one picture per language (dark); v1.2: merge, bookmarks, saving a macro,
// the macros page and a user-defined language; v1.3: the word completion list; v1.4: the print preview, the encoding and bookmark
// menus, the find panel's Bookmark button ("--only14" makes just those); v1.5: "--only15"; v1.6: "--only16" (words marked inside
// changed rows, the word list with keywords and matches inside words).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowNotes
{
    public static class Snaps
    {
        const string Root = @"C:\Users\you\Projects\Lantern\";
        public static void All(Application app, string dir)
        {
            Directory.CreateDirectory(dir);
            EditorView.Board = new FakeClip();
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(app);
                var look = light ? "light" : "dark";
                if (Only14) { V14(dir, look); continue; }
                if (Only15) { V15(dir, look); continue; }
                if (Only16) { V16(dir, look); continue; }
                foreach (var wide in new[] { 1280, 900 })
                {
                    double h = wide == 1280 ? 800 : 620; var tag = look + "-" + wide;
                    var w = Seeded(false);
                    Save(w, Path.Combine(dir, "code-" + tag + ".png"), wide, h);
                    // find / replace with matches marked
                    w = Seeded(false);
                    w.ShowFind("replace"); w.SetFindOptions("lantern", false, true, false); w.SetReplace("Lamp");
                    var v = w.ActiveView; v.SetCaret(0); w.FindNext(true); w.FindNext(true);
                    Save(w, Path.Combine(dir, "find-" + tag + ".png"), wide, h);
                    // find in files results
                    w = Seeded(false);
                    w.ShowFind("files"); w.SetFindOptions("TODO", true, false, false);
                    w.ShowResults(FakeResults(), "TODO", Root, null);
                    Save(w, Path.Combine(dir, "find-in-files-" + tag + ".png"), wide, h);
                    // compare
                    w = Seeded(false);
                    var a = new Document(Sample.CsOld) { FilePath = Root + "Program.v1.cs" }; var b = new Document(Sample.Cs) { FilePath = Root + "Program.cs" };
                    w.Compare(w.AddTab(a, false), w.AddTab(b, false));
                    Save(w, Path.Combine(dir, "compare-" + tag + ".png"), wide, h);
                    // split view, whitespace shown, the "changed on disk" bar
                    w = Seeded(true);
                    w.S.ShowWhitespace = true; w.S.ShowEol = true; w.ApplySettings();
                    w.Activate(w.Tabs[1]); w.SetSplit(true); w.Ed2.View.ScrollToLine(14, 0);
                    w.ShowInfo("arrows-rotate", "notes.md changed on disk. Reload it?", new KeyValuePair<string, Action>("Reload", null), new KeyValuePair<string, Action>("Keep mine", null));
                    Save(w, Path.Combine(dir, "split-" + tag + ".png"), wide, h);
                }
                // v1.1: the narrowest window (menus fold into "More"), with find / replace open; go to line
                var nw = Seeded(false);
                nw.ShowFind("replace"); nw.SetFindOptions("lantern", false, true, false); nw.SetReplace("Lamp");
                Save(nw, Path.Combine(dir, "narrow-" + look + "-560.png"), 560, 520);
                nw = Seeded(false); nw.ShowGoTo();
                Save(nw, Path.Combine(dir, "goto-" + look + "-900.png"), 900, 620);
                // settings
                var sw0 = Seeded(false);
                sw0.S.Macros.Add(new SavedMacro { Name = "Bullet list", Steps = { new SavedStep { Text = "- " }, new SavedStep { Key = (int)System.Windows.Input.Key.Down }, new SavedStep { Key = (int)System.Windows.Input.Key.Home } } });
                sw0.S.Macros.Add(new SavedMacro { Name = "Wrap in quotes", Steps = { new SavedStep { Text = "\"" }, new SavedStep { Key = (int)System.Windows.Input.Key.End }, new SavedStep { Text = "\"," }, new SavedStep { Key = (int)System.Windows.Input.Key.Down }, new SavedStep { Key = (int)System.Windows.Input.Key.Home } } });
                foreach (var page in new[] { "general", "editor", "session", "macros", "assoc", "about" })
                {
                    var s = new SettingsWindow(sw0); s.Go(page);
                    Save(s, Path.Combine(dir, "settings-" + page + "-" + look + ".png"), 820, 620);
                }
                var sn = new SettingsWindow(sw0); sn.Go("editor");
                Save(sn, Path.Combine(dir, "settings-editor-" + look + "-640.png"), 640, 480);
                sn = new SettingsWindow(sw0); sn.Go("editor");
                Save(sn, Path.Combine(dir, "settings-editor-" + look + "-tall.png"), 820, 1080);   // v1.2: the whole page (Keys, user languages)
                sn = new SettingsWindow(sw0); sn.Go("macros");
                Save(sn, Path.Combine(dir, "settings-macros-" + look + "-640.png"), 640, 480);
                // v1.2: compare with a change copied across (toolbar: previous / next, copy to left / right, refresh), wide and narrow
                foreach (var wide in new[] { 1280, 560 })
                {
                    var cw = Seeded(false);
                    var a = new Document(Sample.CsOld) { FilePath = Root + "Program.v1.cs" }; var b = new Document(Sample.Cs) { FilePath = Root + "Program.cs" };
                    var ct = cw.Compare(cw.AddTab(a, false), cw.AddTab(b, false));
                    ct.Diff.Go(true); cw.CopyChange(false); ct.Diff.Go(true);
                    Save(cw, Path.Combine(dir, "merge-" + look + "-" + wide + ".png"), wide, wide == 1280 ? 800 : 520);
                }
                // v1.2: bookmarks in the gutter (with the jump list's text in the info bar) and saving a macro by name
                var bw = Seeded(false);
                var bv = bw.ActiveView;
                foreach (var ln in new[] { 4, 9, 16 }) { bv.SetCaret(bv.Document.Text.LineStart(ln)); bw.ToggleBookmark(); }
                bv.ScrollToLine(0, 0);
                bw.ShowInfo("bookmark", "Bookmarks:  " + string.Join("   ", bw.BookmarkList()), null);
                Save(bw, Path.Combine(dir, "bookmarks-" + look + "-900.png"), 900, 620);
                var mw = Seeded(false);
                mw.Macro.Steps.Add(new MacroStep { Text = "- " });
                mw.AskText("Save the macro as", "Bullet list", null);
                Save(mw, Path.Combine(dir, "macro-save-" + look + "-560.png"), 560, 520);
                // v1.3: word completion - "glo" typed on a new line: this file's words first, then the other tabs'
                foreach (var wide in new[] { 900, 560 })
                {
                    var cw = Seeded(false); var cv = cw.ActiveView; var cd = cv.Document;
                    cv.SetCaret(cd.Text.LineEnd(24)); cv.NewLine();
                    foreach (var ch in "glo") cv.TypeText(ch.ToString());
                    cv.SuggestMove(1);
                    Save(cw, Path.Combine(dir, "complete-" + look + "-" + wide + ".png"), wide, wide == 900 ? 620 : 520);
                }
                V14(dir, look);
                V15(dir, look);
                V16(dir, look);
            }
            if (Only14 || Only15 || Only16) { app.Shutdown(); return; }
            // one per language (dark)
            Look.IsLight = false; Program.LoadTheme(app);
            foreach (var kv in Sample.ByLanguage)
            {
                var w = new MainWindow(new NotesSettings(), true);
                var d = new Document(kv.Value) { FilePath = Root + kv.Key }; d.Lang = Languages.ForFile(kv.Key); d.Stamp();
                w.AddTab(d, true);
                var ext = Path.GetExtension(kv.Key).TrimStart('.'); if (ext == "") ext = kv.Key.ToLowerInvariant();   // Dockerfile, Makefile
                Save(w, Path.Combine(dir, "lang-" + ext + ".png"), 900, 520);
            }
            // v1.2: a user-defined language (made from the example file, in memory only)
            {
                string err; var ul = UserLanguages.Parse(UserLanguages.Example, out err);
                var w = new MainWindow(new NotesSettings(), true);
                var d = new Document("-- a made-up language from a .lang file\nlocal function glow(level)\n  if level > 50 and not dim then\n    return \"warm\" .. $name\n  end\n  --[[ a block\n       comment ]]\n  return [[multi\nline]], true, nil\nend\n@lantern glow(80)\n") { FilePath = Root + "glow.lan", Lang = ul };
                w.AddTab(d, true);
                Save(w, Path.Combine(dir, "lang-user.png"), 900, 520);
            }
            app.Shutdown();
        }

        // v1.4: "--snap <folder> --only14" makes just these
        public static bool Only14;
        static void V14(string dir, string look)
        {
            // the print preview (two pages of code, line numbers, header, colours), wide and narrow
            foreach (var wide in new[] { 900, 560 })
            {
                var w = Seeded(false);
                var d = new Document(Sample.Cs + Sample.Cs.Replace("Lantern", "Beacon").Replace("Lamp", "Light")) { FilePath = Root + "src\\Program.cs", Lang = Languages.ForFile("x.cs") };
                var pw = new PrintWindow(w, d, d.Name);
                Save(pw, Path.Combine(dir, "print-" + look + "-" + wide + ".png"), wide, wide == 900 ? 760 : 520);
                if (wide == 900) { w.S.PrintColour = false; w.S.PrintLineNumbers = false; pw = new PrintWindow(w, d, d.Name); pw.Go(1); Save(pw, Path.Combine(dir, "print-plain-" + look + "-900.png"), 900, 760); }
            }
            // the menus: Encoding (a Cyrillic file), Reopen with encoding / Convert to, one region, Search > Bookmarks
            var mw = Seeded(false); var md = mw.Active.Doc; md.Encoding = Enc.Win1251;
            SaveMenu(mw.EncodingItems(), mw, Path.Combine(dir, "menu-encoding-" + look + ".png"));
            var re = new MenuItem(); MainWindow.FillEncodings(re, Enc.Win1251, e => { });
            SaveMenu(Take(re), mw, Path.Combine(dir, "menu-reopen-" + look + ".png"));
            var cy = new MenuItem(); MainWindow.FillEncodings(cy, Enc.Win1251, e => { });
            var cyr = cy.Items.OfType<MenuItem>().First(x => (string)x.Header == "Cyrillic");
            SaveMenu(Take(cyr), mw, Path.Combine(dir, "menu-cyrillic-" + look + ".png"));
            var bv = mw.ActiveView;
            foreach (var ln in new[] { 9, 10, 19 }) { bv.SetCaret(md.Text.LineStart(ln)); mw.ToggleBookmark(); }
            var bm = new MenuItem(); mw.FillBookmarks(bm);
            SaveMenu(Take(bm), mw, Path.Combine(dir, "menu-bookmarks-" + look + ".png"));
            // the find panel's Bookmark button after marking every line with "lantern", wide and narrow
            foreach (var wide in new[] { 900, 560 })
            {
                var fw = Seeded(false);
                fw.ShowFind("find"); fw.SetFindOptions("lantern", false, false, false); fw.BookmarkMatches();
                fw.ActiveView.SetCaret(0); fw.ActiveView.ScrollToLine(0, 0);
                Save(fw, Path.Combine(dir, "bookmark-matches-" + look + "-" + wide + ".png"), wide, wide == 900 ? 620 : 520);
            }
        }
        // v1.5: "--snap <folder> --only15" makes just these: code folding (C#, Python, Markdown, HTML; wrapped; narrow; fold all; the
        // menu), a tab moved into a second window, the tab menu and the card that follows a tab dragged out of the window
        public static bool Only15;
        static void V15(string dir, string look)
        {
            foreach (var wide in new[] { 1280, 900 })
            {
                var w = Seeded(false); var d = w.Active.Doc;
                foreach (var ln in new[] { 17, 27, 38 }) d.Folds.Fold(ln);
                Save(w, Path.Combine(dir, "fold-cs-" + look + "-" + wide + ".png"), wide, wide == 1280 ? 800 : 620);
            }
            var aw = Seeded(false); aw.FoldCmd(aw.ActiveView, "all"); aw.ActiveView.SetCaret(0);
            Save(aw, Path.Combine(dir, "fold-all-" + look + "-900.png"), 900, 620);
            var lw = Seeded(false); lw.FoldCmd(lw.ActiveView, "fold3"); lw.ActiveView.SetCaret(lw.Active.Doc.Text.LineStart(9));
            Save(lw, Path.Combine(dir, "fold-level3-" + look + "-900.png"), 900, 620);
            foreach (var kv in new[] { "tool.py", "README.md", "page.html", "config.json", "lantern.ini" })
            {
                var w = Seeded(false);
                var d = new Document(Sample.ByLanguage[kv]) { FilePath = Root + kv, Lang = Languages.ForFile(kv) }; d.Stamp();
                var t = w.AddTab(d, true);
                var rs = d.Folds.All();
                foreach (var r in rs.Where(x => x.Depth == (kv == "README.md" ? 1 : kv == "page.html" ? 2 : 0)).Skip(kv == "tool.py" ? 1 : 0).Take(2)) d.Folds.Fold(r.Header);
                w.ActiveView.SetCaret(0);
                Save(w, Path.Combine(dir, "fold-" + Path.GetExtension(kv).TrimStart('.') + "-" + look + "-900.png"), 900, 560);
            }
            // wrapped long lines with a fold; the narrowest window
            var ww = Seeded(false); ww.S.WordWrap = true; ww.ApplySettings(); ww.Active.Doc.Folds.Fold(17); ww.Active.Doc.Folds.Fold(30);
            Save(ww, Path.Combine(dir, "fold-wrap-" + look + "-560.png"), 560, 520);
            var nw = Seeded(true); nw.Active.Doc.Folds.Fold(8);
            Save(nw, Path.Combine(dir, "fold-narrow-minimap-" + look + "-900.png"), 900, 620);
            // the menus
            var mw = Seeded(false);
            SaveMenu(Take(mw.FoldMenu()), mw, Path.Combine(dir, "menu-folding-" + look + ".png"));
            var cm = new ContextMenu(); mw.TabMenu(mw.Tabs[1], cm);
            var items = cm.Items.Cast<object>().ToList(); cm.Items.Clear();
            SaveMenu(items, mw, Path.Combine(dir, "menu-tab-" + look + ".png"));
            // a tab moved into a second window (both windows drawn), and the drag card
            var pw = Seeded(false);
            var w2 = pw.TearOff(pw.Tabs[1], null); pw.MoveTab(pw.Tabs[2], w2, 1);
            Save(pw, Path.Combine(dir, "window-main-" + look + "-900.png"), 900, 560);
            Save(w2, Path.Combine(dir, "window-second-" + look + "-900.png"), 900, 560);
            Save(w2, Path.Combine(dir, "window-second-" + look + "-560.png"), 560, 480);
            var card = pw.GhostCard("notes.md", TabDrag.Action(false, false, 3));
            var host = new Border { Background = pw.Background, Padding = new Thickness(28), Child = card };
            TextElement.SetFontFamily(host, pw.FontFamily); TextElement.SetFontSize(host, pw.FontSize);
            host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); var sz = host.DesiredSize; host.Arrange(new Rect(sz)); host.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(sz.Width), (int)Math.Ceiling(sz.Height), 96, 96, PixelFormats.Pbgra32); bmp.Render(host);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = File.Create(Path.Combine(dir, "tab-drag-card-" + look + ".png"))) enc.Save(f);
        }
        // v1.6: "--snap <folder> --only16" makes just these
        public static bool Only16;
        static void V16(string dir, string look)
        {
            // compare: words marked inside changed rows, a line too different for that, one only on each side; then copied across
            foreach (var wide in new[] { 1280, 900, 560 })
            {
                var w = Seeded(false);
                var ct = w.Compare(w.AddTab(new Document(Sample.WordsOld) { FilePath = Root + "Lamp.v1.cs" }, false), w.AddTab(new Document(Sample.WordsNew) { FilePath = Root + "Lamp.cs" }, false));
                Save(w, Path.Combine(dir, "words-" + look + "-" + wide + ".png"), wide, wide == 1280 ? 560 : 480);
                if (wide != 900) continue;
                w.CopyAll(true); Save(w, Path.Combine(dir, "copy-all-" + look + "-900.png"), 900, 480);
            }
            // the word list: letters inside a word, the language's keywords, a user language's keywords
            foreach (var kv in new[] { "gUN", "ret", "sta" })
            {
                var w = Seeded(false);
                var d = new Document(Sample.Names) { FilePath = Root + "Names.cs", Lang = Languages.ForFile("x.cs") }; d.Stamp(); w.AddTab(d, true);
                var v = w.ActiveView; v.SetCaret(d.Text.LineEnd(8)); v.NewLine();
                foreach (var ch in kv) v.TypeText(ch.ToString());
                Save(w, Path.Combine(dir, "complete-" + kv + "-" + look + "-900.png"), 900, 480);
            }
        }
        static List<object> Take(MenuItem m) { var l = m.Items.Cast<object>().ToList(); m.Items.Clear(); return l; }
        // a menu drawn open on the window's background: the items go in a menu item whose submenu (the popup's content, taken out of
        // the popup so no window is opened) is drawn inline
        static void SaveMenu(IEnumerable<object> items, Window like, string path)
        {
            var root = new MenuItem { Header = "menu" };
            foreach (var i in items) root.Items.Add(i ?? new Separator());
            var holder = new StackPanel(); holder.Children.Add(root);
            holder.Measure(new Size(400, 100)); holder.Arrange(new Rect(0, 0, 400, 100)); root.ApplyTemplate();
            var popup = (System.Windows.Controls.Primitives.Popup)root.Template.FindName("PART_Popup", root);
            var sub = popup.Child; popup.Child = null;
            var host = new Border { Background = like.Background, Padding = new Thickness(16), Child = sub };
            TextElement.SetForeground(host, like.Foreground); TextElement.SetFontFamily(host, like.FontFamily); TextElement.SetFontSize(host, like.FontSize);
            host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var sz = host.DesiredSize; host.Arrange(new Rect(sz)); host.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(sz.Width), (int)Math.Ceiling(sz.Height), 96, 96, PixelFormats.Pbgra32);
            bmp.Render(host);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = File.Create(path)) enc.Save(f);
            host.Child = null;
        }

        public static MainWindow Seeded(bool minimap)
        {
            var s = new NotesSettings { Minimap = !minimap };
            var w = new MainWindow(s, true);
            var cs = new Document(Sample.Cs) { FilePath = Root + "src\\Program.cs", Lang = Languages.ForFile("x.cs") };
            var md = new Document(Sample.Md) { FilePath = Root + "notes.md", Lang = Languages.ForFile("x.md"), Eol = Eol.LF };
            var js = new Document(Sample.Json) { FilePath = Root + "appsettings.json", Lang = Languages.ForFile("x.json") };
            var ps = new Document(Sample.Ps) { FilePath = Root + "build.ps1", Lang = Languages.ForFile("x.ps1") };
            var nw = new Document("Remember: lantern colours for the dark theme\r\n") { Untitled = 1 };
            foreach (var d in new[] { cs, md, js, ps, nw }) w.AddTab(d, false);
            cs.Insert(cs.Text.Length, "\r\n"); cs.Delete(cs.Text.Length - 2, 2); cs.Insert(0, ""); cs.MarkDirty();   // dirty dots
            js.MarkDirty(); nw.MarkDirty();
            w.Activate(w.Tabs[0]);
            var v = w.ActiveView;
            int p = cs.Text.LineStart(11) + 8; v.SetCaret(p); v.ScrollToLine(0, 0);
            return w;
        }
        static FifResult FakeResults()
        {
            var r = new FifResult { Files = 214, FilesWithHits = 4, Via = "Hallow Find index", Ms = 86 };
            Action<string, int, int, string> add = (f, l, c, t) => r.Hits.Add(new FifHit { File = Root + f, Line = l, Col = c, Len = 4, Text = t });
            add("src\\Program.cs", 18, 15, "            // TODO: let the user pick the glow colour");
            add("src\\Program.cs", 41, 11, "        // TODO: dim when the battery is low");
            add("src\\Render\\Glow.cs", 7, 7, "    // TODO: cache the brushes");
            add("src\\Render\\Glow.cs", 63, 19, "            return TODO_DEFAULT; // placeholder");
            add("docs\\notes.md", 3, 2, "- TODO write the README");
            add("build.ps1", 12, 2, "# TODO sign the exe");
            return r;
        }

        // lays the window out at the size asked, draws the editors right away (they normally draw on the next frame), saves a PNG
        public static void Save(Window win, string path, double width, double height)
        {
            var c = win.Content as UIElement; win.Content = null;
            var host = new Border { Background = win.Background, Child = c, Width = width, Height = height };
            TextElement.SetForeground(host, win.Foreground); TextElement.SetFontFamily(host, win.FontFamily); TextElement.SetFontSize(host, win.FontSize);
            host.Measure(new Size(width, height)); host.Arrange(new Rect(0, 0, width, height)); host.UpdateLayout();
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var ev in Find<EditorView>(host)) ev.RenderNow();
                foreach (var m in Find<Minimap>(host)) m.InvalidateVisual();
                host.UpdateLayout();
            }
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
            bmp.Render(host);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var f = File.Create(path)) enc.Save(f);
            host.Child = null; win.Content = c;
        }
        public static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
        {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var ch = VisualTreeHelper.GetChild(root, i);
                if (ch is T) yield return (T)ch;
                foreach (var x in Find<T>(ch)) yield return x;
            }
        }
    }

    // made-up sample text (snapshots and tests)
    public static class Sample
    {
        public const string Cs = "// Lantern - a tiny desk lamp controller\r\nusing System;\r\nusing System.Collections.Generic;\r\n\r\nnamespace Lantern\r\n{\r\n    /// <summary>One lamp on the desk.</summary>\r\n    public sealed class Lamp\r\n    {\r\n        public string Name { get; set; }\r\n        public int Brightness = 80;   // percent\r\n        readonly List<string> log = new List<string>();\r\n\r\n#if DEBUG\r\n        const bool Verbose = true;\r\n#endif\r\n        public void Glow(double hours)\r\n        {\r\n            // TODO: let the user pick the glow colour\r\n            var colour = hours > 2.5 ? \"warm amber\" : @\"cool\\white\";\r\n            for (int i = 0; i < 3; i++)\r\n            {\r\n                log.Add($\"{Name}: {colour} #{i}\");\r\n            }\r\n            Console.WriteLine(\"Lantern glowing at \" + Brightness + \"%\");\r\n        }\r\n\r\n        /* Dim the lantern slowly,\r\n           one step a second. */\r\n        public async System.Threading.Tasks.Task Dim(int to)\r\n        {\r\n            while (Brightness > to) { Brightness -= 5; await System.Threading.Tasks.Task.Delay(1000); }\r\n        }\r\n    }\r\n\r\n    static class Program\r\n    {\r\n        static void Main(string[] args)\r\n        {\r\n            var lamp = new Lamp { Name = \"Desk lantern\" };\r\n            lamp.Glow(args.Length > 0 ? double.Parse(args[0]) : 3.0);\r\n        }\r\n    }\r\n}\r\n";
        public static string CsOld { get { return Cs.Replace("        public int Brightness = 80;   // percent\r\n", "        public int Brightness = 60;\r\n").Replace("            // TODO: let the user pick the glow colour\r\n", "").Replace("        /* Dim the lantern slowly,\r\n           one step a second. */\r\n", "        // Dim the lantern\r\n").Replace("Desk lantern", "Lantern"); } }
        public const string WordsOld = "public sealed class Lamp\n{\n    public int Brightness = 60;\n    readonly List<string> log = new List<string>();\n\n    public string Describe(string user)\n    {\n        var name = users.Find(user);\n        // greet them\n        return \"Hello \" + name + \", the lamp is on\";\n    }\n    old = legacy.Import(path, mode);\n    int Watts() { return 5; }\n}\n";
        public const string WordsNew = "public sealed class Lamp\n{\n    public int Brightness = 80;   // percent\n    readonly List<Entry> log = new List<Entry>();\n\n    public string Describe(string userId)\n    {\n        var name = users.FindById(userId);\n        return \"Hello \" + name + \",  the lantern is on\";\n    }\n    [Obsolete] event Action Dimmed;\n    int Watts() { return 5; }\n    bool IsOn { get; set; }\n}\n";
        public const string Names = "class Names\n{\n    string getUserName(int id) { return users[id].displayName; }\n    string getUserNumber(int id) { return \"#\" + id; }\n    int retry_count = 3, max_retry_delay = 20;\n    bool isStarted; string state;\n    void Start()\n    {\n        var name = getUserName(1);\n        \n    }\n}\n";
        public const string Md = "# Lantern notes\n\nA **tiny** lamp controller with a *warm* glow.\n\n## To do\n\n- Write the `README`\n- Pick colours: [palette](https://example.com/palette)\n1. Measure power draw\n\n> Keep it simple.\n\n```powershell\n.\\build.ps1 -Tests\n```\n\nThe lantern glows amber after dark,\nand white during the day.\n\tA tab-indented line.\nTrailing spaces here   \n";
        public const string Json = "{\r\n  \"name\": \"lantern\",\r\n  \"version\": \"1.4.2\",\r\n  \"brightness\": 80,\r\n  \"night\": { \"from\": \"21:00\", \"to\": \"07:00\", \"warm\": true },\r\n  \"colours\": [\"#FFB060\", \"#FFFFFF\", null],\r\n  \"ratio\": 0.75e1\r\n}\r\n";
        public const string Ps = "# Build the lantern firmware\r\nparam([switch]$Tests, [string]$Out = \"bin\")\r\n$ErrorActionPreference = 'Stop'\r\n<# Multi-line\r\n   comment #>\r\nfunction Build-Lantern {\r\n    $files = Get-ChildItem -Path src -Filter *.cs -Recurse\r\n    if ($files.Count -eq 0 -and -not $Tests) { throw \"nothing to build\" }\r\n    Write-Host \"Building $($files.Count) files into $Out\"\r\n}\r\n$notes = @\"\r\nhere-string line\r\n\"@\r\nBuild-Lantern\r\n";
        public static readonly Dictionary<string, string> ByLanguage = new Dictionary<string, string> {
            { "Program.cs", Cs },
            { "app.ts", "import { Lamp } from './lamp';\n// a lantern in TypeScript\ninterface Glow { colour: string; level?: number }\nexport async function glow(l: Lamp, g: Glow): Promise<void> {\n  const msg = `glowing ${g.colour} at ${g.level ?? 80}%`;\n  /* block\n     comment */\n  if (l.on && g.level > 0.5) { console.log(msg, 'single', \"double\"); }\n  return undefined;\n}\n@Component({ selector: 'lamp' })\nclass View { private n = 0x1F; }\n" },
            { "config.json", Json },
            { "page.html", "<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n  <meta charset=\"utf-8\"/>\n  <!-- a comment\n       over two lines -->\n  <title>Lantern &amp; lamp</title>\n</head>\n<body class='main' data-x=\"1\">\n  <p id=\"intro\">Hello <b>lantern</b></p>\n  <![CDATA[ raw <text> ]]>\n</body>\n</html>\n" },
            { "site.css", "/* lantern styles */\n@media (max-width: 600px) {\n  body.dark > .lamp:hover, #main {\n    color: #FFB060;\n    margin: 0 auto 12px -4px;\n    background: url(\"glow.png\") no-repeat;\n    font-weight: bold !important;\n    width: calc(100% - 2em);\n  }\n}\n" },
            { "tool.py", "#!/usr/bin/env python3\n\"\"\"Lantern helper.\n\nMulti-line docstring.\"\"\"\nimport os\n\n@dataclass\nclass Lamp:\n    name: str = 'desk'\n    def glow(self, hours: float) -> str:\n        if hours > 2.5 and not self.off:\n            return f\"warm {hours:.1f}\"  # comment\n        return None\n\nprint(len([1, 2, 3]), 0x10, 3.14e-2)\n" },
            { "build.ps1", Ps },
            { "run.bat", "@echo off\r\nREM Lantern launcher\r\n:: another comment\r\nsetlocal enabledelayedexpansion\r\nset LEVEL=80\r\nif \"%1\"==\"\" goto :usage\r\nfor %%f in (*.txt) do echo %%f !LEVEL!\r\ncall lantern.exe /level %LEVEL% > nul\r\n:usage\r\necho Usage: run.bat level\r\nexit /b 1\r\n" },
            { "query.sql", "-- lanterns that glow\nSELECT l.name, COUNT(*) AS glows, MAX(g.level)\nFROM lamps l\nINNER JOIN glows g ON g.lamp_id = l.id\nWHERE l.colour = 'amber' AND g.level > 50 /* bright */\nGROUP BY l.name\nORDER BY glows DESC;\nCREATE TABLE lamps (id INT PRIMARY KEY, name NVARCHAR(40) NOT NULL);\n" },
            { "README.md", Md },
            { "lantern.ini", "; Lantern settings\n[display]\nbrightness = 80\ncolour=\"amber\"\nnight_mode = true\n\n# another comment\n[power]\nmax_watts = 4.5 ; inline comment\n" },
            { "deploy.yml", "# lantern deploy\n---\nname: Lantern build\non: [push]\njobs:\n  build:\n    runs-on: windows-latest\n    steps:\n      - name: \"Build\"\n        run: ./build.ps1 -Tests\n      - uses: actions/checkout@v4\n        with:\n          fetch-depth: 0\n          lfs: false\n    anchors: &defaults\n      retries: 3\n" },
            { "glow.lua", "-- lantern glow\nlocal Lamp = {}\n--[[ block\n     comment ]]\nfunction Lamp.glow(self, hours)\n  local s = [[multi\nline]]\n  if hours > 2.5 and not self.off then\n    print(\"warm\", 'amber', 0x1F)\n  end\n  return nil\nend\n" },
            { "lamp.c", "#include <stdio.h>\n#define LEVEL 80\n/* a lantern in C */\ntypedef struct { int level; const char *name; } lamp_t;\n\nstatic int glow(lamp_t *l, double hours) {\n    // comment\n    if (hours > 2.5 && l->level != 0) {\n        printf(\"glowing %s at %d%%\\n\", l->name, l->level);\n    }\n    return sizeof(lamp_t) + 0x10;\n}\n" },
            // v1.2
            { "Main.java", "// Lantern in Java\npackage lantern;\n@FunctionalInterface\npublic class Lamp {\n    private int level = 80;\n    String glow(String colour) {\n        /* block comment */\n        return \"glowing \" + colour + 0x1F;\n    }\n}\n" },
            { "main.go", "// lantern in Go\npackage main\nimport \"fmt\"\nfunc glow(level int) string {\n    raw := `multi\nline`\n    return fmt.Sprintf(\"%d %s\", level, raw)\n}\n" },
            { "lib.rs", "// lantern in Rust\n#[derive(Debug)]\nstruct Lamp<'a> { name: &'a str, level: u8 }\nfn glow(l: &Lamp) -> String {\n    let c = 'x';\n    println!(\"glow {}\", l.level);\n    format!(\"{}{}\", c, l.name)\n}\n" },
            { "index.php", "<?php\n// lantern page\n# hash comment\nfunction glow($level) {\n    $msg = \"warm $level\";\n    return strlen($msg) > 0 ? true : null;\n}\n" },
            { "lamp.rb", "# lantern in Ruby\nclass Lamp\n  def glow(hours)\n    @level = 80\n    puts \"warm #{hours}\" unless hours.nil?\n  end\n=begin\nblock comment\n=end\nend\n" },
            { "deploy.sh", "#!/bin/bash\n# deploy the lantern\nNAME=\"lantern $1\"\nif [ -z \"$NAME\" ]; then\n  echo \"usage: $0\" && exit 1\nfi\nfor f in $(ls *.txt); do grep -n lamp \"$f\"; done\necho $# args, status $?\n" },
            { "Cargo.toml", "# lantern crate\n[package]\nname = \"lantern\"\nversion = 1\ndescription = \"\"\"\nA warm lamp.\n\"\"\"\nedition = true\n[dependencies]\n" },
            { "Main.kt", "// lantern in Kotlin\n@JvmStatic\nfun glow(level: Int): String {\n    val text = \"\"\"multi\nline\"\"\"\n    return \"warm $level\" + text\n}\n" },
            { "App.swift", "// lantern in Swift\nimport SwiftUI\n#if DEBUG\n@main struct Lamp {\n    let level: Int = 80\n    func glow() -> String { return \"warm\" }\n}\n#endif\n" },
            { "main.dart", "// lantern in Dart\n@override\nFuture<void> glow(int level) async {\n  final s = '''multi\nline''';\n  print('warm $level $s');\n}\n" },
            { "Dockerfile", "# lantern image\nFROM alpine:3.20 AS base\nARG LEVEL=80\nENV LANTERN_LEVEL=$LEVEL\nCOPY ./bin /app\nRUN echo \"warm\" > /app/glow.txt\nENTRYPOINT [\"/app/lantern\"]\n" },
            { "Makefile", "# lantern build\nCC = gcc\nOUT := $(BUILD)/lantern\nifeq ($(OS),Windows_NT)\n  EXE = .exe\nendif\nall: main.o\n\t$(CC) -o $@ $^\n" },
            { "tool.pl", "#!/usr/bin/perl\nuse strict;\nmy $level = 80;\nsub glow { my ($h) = @_; return \"warm $h\"; }\n=pod\ndocs here\n=cut\nprint glow(2), \"\\n\";\n" },
            { "notes.txt", "Plain text has no colours.\nTabs\tand spaces   are kept.\n" },
        };
    }
}
