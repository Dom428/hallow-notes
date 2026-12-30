// Hallow Notes - the window's commands: the menu bar and shortcuts, find / replace / find in files, go to line, the text tools,
// compare (v1.2: + copy changes across), macros (v1.2: + saved by name), bookmarks (v1.2), user-defined languages (v1.2), split view,
// language / encoding / line endings / indentation, the family pipe and status.json, updates.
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
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowNotes
{
    public class ResRow
    {
        public string File { get; set; }
        public int Line { get; set; }
        public int Col { get; set; }
        public int Len { get; set; }
        public string Display { get; set; }
        public FontWeight Weight { get; set; }
        public bool IsFile { get; set; }
    }

    public partial class MainWindow
    {
        // ================================================================ menu
        // v1.1: each top menu is made by a function, so a menu that doesn't fit the window's width can be made again inside "More"
        readonly List<Func<MenuItem>> menuMakers = new List<Func<MenuItem>>();
        Menu BuildMenu()
        {
            var m = new Menu { VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true };
            var row = new FrameworkElementFactory(typeof(StackPanel)); row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            m.ItemsPanel = new ItemsPanelTemplate(row);
            Func<string, MenuItem[], MenuItem> top = (h, items) => { var mi = new MenuItem { Header = h }; foreach (var i in items) { if (i == null) mi.Items.Add(new Separator()); else mi.Items.Add(i); } return mi; };
            menuMakers.Clear();
            menuMakers.Add(() => {
            var recent = new MenuItem { Header = "Recent files" };
            recent.SubmenuOpened += (o, e) => { if (e.OriginalSource != recent) return; FillRecent(recent); };
            recent.Items.Add(new MenuItem { Header = "(none)", IsEnabled = false });
            return top("_File", new[] {
                Item("New", () => NewTab(), false, "Ctrl+N"), Item("Open...", OpenDialog, false, "Ctrl+O"), recent, Item("Reopen closed tab", ReopenClosed, false, "Ctrl+Shift+T"), null,
                Item("Save", () => Save(Active, false), false, "Ctrl+S"), Item("Save as...", () => Save(Active, true), false, "Ctrl+Shift+S"), Item("Save all", SaveAll), null, Item("Print...", () => ShowPrint(), false, "Ctrl+P"), null,
                Item("Reload from disk", () => ReloadTab(Active, null)), Item("Close tab", () => { if (Active != null) CloseTab(Active, true); }, false, "Ctrl+W"), Item("Close all", () => { foreach (var t in Tabs.ToList()) if (!CloseTab(t, true)) break; }), null,
                Item("Exit", () => Close(), false, "Alt+F4") }); });
            Func<Action<EditorView>, Action> V = a => () => { if (Active != null && Active.Diff == null) a(ActiveView); };
            menuMakers.Add(() => {
            var sort = new MenuItem { Header = "Sort lines" };
            foreach (var x in new[] { Item("Ascending", V(v => SortLines(v, false, false, false))), Item("Descending", V(v => SortLines(v, true, false, false))), Item("Ascending, ignoring case", V(v => SortLines(v, false, true, false))), Item("Numbers (ascending)", V(v => SortLines(v, false, false, true))) }) sort.Items.Add(x);
            var caseMenu = new MenuItem { Header = "Convert case" };
            foreach (var x in new[] { Item("UPPER CASE", V(v => v.TransformSelections(s => s.ToUpperInvariant())), false, "Ctrl+Shift+U"), Item("lower case", V(v => v.TransformSelections(s => s.ToLowerInvariant())), false, "Ctrl+U"), Item("Title Case", V(v => v.TransformSelections(TextTools.TitleCase))) }) caseMenu.Items.Add(x);
            return top("_Edit", new[] {
                Item("Undo", V(v => v.Undo()), false, "Ctrl+Z"), Item("Redo", V(v => v.Redo()), false, "Ctrl+Y"), null,
                Item("Cut", V(v => v.Cut()), false, "Ctrl+X"), Item("Copy", V(v => v.Copy()), false, "Ctrl+C"), Item("Paste", V(v => v.Paste()), false, "Ctrl+V"), Item("Select all", V(v => v.SelectAll()), false, "Ctrl+A"), null,
                Item("Duplicate line", V(v => v.DuplicateLines()), false, S.CtrlDNext ? "Ctrl+Shift+D" : "Ctrl+D"), Item("Delete line", V(v => v.DeleteLines()), false, "Ctrl+L"), Item("Move line up", V(v => v.MoveLines(true)), false, "Ctrl+Shift+Up"), Item("Move line down", V(v => v.MoveLines(false)), false, "Ctrl+Shift+Down"),
                Item("Join lines", V(v => v.JoinLines()), false, "Ctrl+J"), Item("Toggle comment", V(v => v.ToggleComment()), false, "Ctrl+Q"), Item("Complete word", V(v => v.ShowSuggestions(true)), false, "Ctrl+Space"), null,
                caseMenu, sort, Item("Remove duplicate lines", V(v => Transform(v, s => TextTools.RemoveDuplicates(s, v.Document.EolText, false), true))), Item("Remove consecutive duplicate lines", V(v => Transform(v, s => TextTools.RemoveDuplicates(s, v.Document.EolText, true), true))),
                Item("Trim trailing spaces", V(v => Transform(v, TextTools.TrimTrailing, true))), null,
                Item("Add next occurrence", V(v => v.AddNextOccurrence()), false, S.CtrlDNext ? "Ctrl+D" : "Ctrl+Shift+D"), Item("Add caret above", V(v => v.HandleKey(Key.Up, ModifierKeys.Control | ModifierKeys.Alt)), false, "Ctrl+Alt+Up"), Item("Add caret below", V(v => v.HandleKey(Key.Down, ModifierKeys.Control | ModifierKeys.Alt)), false, "Ctrl+Alt+Down"),
                Item("Column selection: Alt+drag or Alt+Shift+arrows", null) }); });
            menuMakers.Add(() => {
            // v1.2: bookmarks, with a jump list of every bookmarked line
            var marks = new MenuItem { Header = "Bookmarks" };
            marks.SubmenuOpened += (o, e) => { if (e.OriginalSource == marks) FillBookmarks(marks); };
            FillBookmarks(marks);
            return top("_Search", new[] {
                Item("Find...", () => ShowFind("find"), false, "Ctrl+F"), Item("Replace...", () => ShowFind("replace"), false, "Ctrl+H"), Item("Find in files...", () => ShowFind("files"), false, "Ctrl+Shift+F"), null,
                Item("Find next", () => FindNext(true), false, "F3"), Item("Find previous", () => FindNext(false), false, "Shift+F3"), null,
                Item("Go to line...", ShowGoTo, false, "Ctrl+G"), Item("Go to matching bracket", V(v => v.HandleKey(Key.B, ModifierKeys.Control)), false, "Ctrl+B"), null,
                marks }); });
            menuMakers.Add(() => {
            var view = top("_View", new MenuItem[0]);
            view.SubmenuOpened += (o, e) => { if (e.OriginalSource == view) FillView(view); };
            FillView(view);
            return view; });
            menuMakers.Add(() => {
            var enc = top("En_coding", new MenuItem[0]);
            enc.SubmenuOpened += (o, e) => { if (e.OriginalSource != enc) return; enc.Items.Clear(); foreach (var i in EncodingItems()) { if (i == null) enc.Items.Add(new Separator()); else enc.Items.Add(i); } };
            enc.Items.Add(new MenuItem { Header = "..." });
            return enc; });
            menuMakers.Add(() => {
            var lang = top("_Language", new MenuItem[0]);
            lang.SubmenuOpened += (o, e) => { if (e.OriginalSource != lang) return; FillLanguages(lang); };
            lang.Items.Add(new MenuItem { Header = "..." });
            return lang; });
            menuMakers.Add(() => {
            var cmp = new MenuItem { Header = "Compare with" };
            cmp.SubmenuOpened += (o, e) =>
            {
                if (e.OriginalSource != cmp) return; cmp.Items.Clear();
                if (Active != null && Active.Doc != null && Active.Doc.FilePath != null && File.Exists(Active.Doc.FilePath)) cmp.Items.Add(Item("The saved file on disk", CompareWithDisk));
                foreach (var t in Tabs.Where(x => x != Active && x.Diff == null)) { var tt = t; cmp.Items.Add(Item(t.Doc.Name, () => Compare(Active, tt))); }
                if (cmp.Items.Count == 0) cmp.Items.Add(new MenuItem { Header = "Open another file first", IsEnabled = false });
            };
            cmp.Items.Add(new MenuItem { Header = "..." });
            var hashes = new MenuItem { Header = "Hash of the selection" };
            foreach (var hn in TextTools.HashNames) { var h = hn; hashes.Items.Add(Item(h, () => ShowHash(h))); }
            var codec = new MenuItem { Header = "Encode / decode" };
            foreach (var x in new[] { Item("Base64 encode", V(v => Transform(v, TextTools.Base64Encode, false))), Item("Base64 decode", V(v => Transform(v, TextTools.Base64Decode, false))), Item("URL encode", V(v => Transform(v, TextTools.UrlEncode, false))), Item("URL decode", V(v => Transform(v, TextTools.UrlDecode, false))),
                Item("HTML encode (< > & as entities)", V(v => Transform(v, TextTools.HtmlEncode, false))), Item("HTML decode", V(v => Transform(v, TextTools.HtmlDecode, false))) }) codec.Items.Add(x);
            return top("_Tools", new[] {
                Item("Format JSON", V(v => Transform(v, s => TextTools.JsonFormat(s, v.Document.IndentUnit, false).Replace("\n", v.Document.EolText), false)), false, "Ctrl+Alt+Shift+J"), Item("Minify JSON", V(v => Transform(v, s => TextTools.JsonFormat(s, "", true), false))),
                Item("Format XML", V(v => Transform(v, s => TextTools.XmlFormat(s, v.Document.IndentUnit, false).Replace("\n", v.Document.EolText), false))), Item("Minify XML", V(v => Transform(v, s => TextTools.XmlFormat(s, "", true), false))), null,
                codec, hashes, null, cmp,
                Item("Compare: copy the change to the right", () => CopyChange(true), false, "Alt+Right"), Item("Compare: copy the change to the left", () => CopyChange(false), false, "Alt+Left"),
                Item("Compare: copy all changes to the right", () => CopyAll(true), false, "Ctrl+Alt+Right"), Item("Compare: copy all changes to the left", () => CopyAll(false), false, "Ctrl+Alt+Left") }); });
            menuMakers.Add(() => {
            var mac = top("_Macro", new MenuItem[0]);
            mac.SubmenuOpened += (o, e) => { if (e.OriginalSource == mac) FillMacros(mac); };
            FillMacros(mac);
            return mac; });
            menuMakers.Add(() => top("_Settings", new[] { Item("Settings...", () => OpenSettings(null)), Item("Open text files with Hallow Notes (how to)", () => OpenSettings("assoc")) }));
            menuMakers.Add(() => top("_Help", new[] { Item("Keyboard shortcuts", ShowShortcuts, false, "F1"), Item("Check for updates", () => { CheckForUpdate(true); OpenSettings("about"); }), Item("About Hallow Notes", () => OpenSettings("about")) }));
            foreach (var make in menuMakers) m.Items.Add(make());
            return m;
        }
        // v1.2: after a setting that changes the shortcuts shown in the menus
        public void RemakeMenus()
        {
            if (menu == null) return;
            menu.Items.Clear(); foreach (var make in menuMakers) menu.Items.Add(make());
            FitMenu();
        }
        // the top menus that don't fit the window's width are hidden from the right (they're in "More" then)
        void FitMenu()
        {
            if (menu == null || menu.ActualWidth <= 0) return;
            double avail = menu.ActualWidth, used = 0; bool full = false;
            foreach (MenuItem mi in menu.Items)
            {
                mi.Visibility = Visibility.Visible;
                mi.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                used += mi.DesiredSize.Width;
                if (used > avail) full = true;
                mi.Visibility = full ? Visibility.Collapsed : Visibility.Visible;
            }
        }
        public List<string> FoldedMenus { get { return menu.Items.Cast<MenuItem>().Where(x => x.Visibility != Visibility.Visible).Select(x => ((string)x.Header).Replace("_", "")).ToList(); } }
        // "More" (the ... button): the menus that don't fit, then a few handy switches
        public MenuItem[] MoreItems()
        {
            var list = new List<MenuItem>();
            for (int i = 0; i < menu.Items.Count && i < menuMakers.Count; i++) if (((MenuItem)menu.Items[i]).Visibility != Visibility.Visible) list.Add(menuMakers[i]());
            if (list.Count > 0) list.Add(null);
            list.Add(Item("Find in files...", () => ShowFind("files"), false, "Ctrl+Shift+F"));
            list.Add(Item("Go to line...", ShowGoTo, false, "Ctrl+G"));
            list.Add(null);
            list.Add(Item("Split view", () => SetSplit(!Split), Split, "Ctrl+\\"));
            list.Add(Item("Word wrap", () => { S.WordWrap = !S.WordWrap; ApplySettings(); SaveSettingsSoon(); }, S.WordWrap, "Alt+Z"));
            list.Add(null);
            list.Add(Item("Keyboard shortcuts", ShowShortcuts, false, "F1"));
            return list.ToArray();
        }
        void FillRecent(MenuItem recent)
        {
            recent.Items.Clear();
            foreach (var p in S.Recent.Take(15)) { var pp = p; recent.Items.Add(Item(p, () => OpenFile(pp, 0, 0, 0))); }
            if (S.Recent.Count == 0) recent.Items.Add(new MenuItem { Header = "(none)", IsEnabled = false });
            else { recent.Items.Add(new Separator()); recent.Items.Add(Item("Clear the list", () => { S.Recent.Clear(); SaveSettingsSoon(); })); }
        }
        void FillView(MenuItem view)
        {
            view.Items.Clear();
            Action<string, bool, Action<bool>, string> sw = (h, on, set, g) => view.Items.Add(Item(h, () => { set(!on); ApplySettings(); SaveSettingsSoon(); }, on, g));
            sw("Word wrap", S.WordWrap, b => S.WordWrap = b, "Alt+Z");
            sw("Show spaces and tabs", S.ShowWhitespace, b => S.ShowWhitespace = b, null);
            sw("Show line endings", S.ShowEol, b => S.ShowEol = b, null);
            sw("Line numbers", S.LineNumbers, b => S.LineNumbers = b, null);
            sw("Highlight the current line", S.HighlightLine, b => S.HighlightLine = b, null);
            sw("Minimap", S.Minimap, b => S.Minimap = b, null);
            sw("Code folding", S.Folding, b => S.Folding = b, null);   // v1.5
            view.Items.Add(FoldMenu());
            view.Items.Add(new Separator());
            view.Items.Add(Item("Split view (same file, two panes)", () => SetSplit(!Split), Split, "Ctrl+\\"));
            view.Items.Add(new Separator());
            view.Items.Add(Item("Zoom in", () => SetZoom(S.Zoom + 0.1), false, "Ctrl++"));
            view.Items.Add(Item("Zoom out", () => SetZoom(S.Zoom - 0.1), false, "Ctrl+-"));
            view.Items.Add(Item("Reset zoom", () => SetZoom(1), false, "Ctrl+0"));
        }

        MenuItem[] IndentItems()
        {
            var d = Active != null ? Active.Doc : null; if (d == null) return new MenuItem[0];
            Action changed = () => { UpdateStatus(); foreach (var v in Views) v.Invalidate(); };
            return new[] {
                Item("Indent with spaces", () => { d.InsertSpaces = true; changed(); }, d.InsertSpaces), Item("Indent with tabs", () => { d.InsertSpaces = false; changed(); }, !d.InsertSpaces), null,
                Item("Width 2", () => { d.TabSize = 2; changed(); }, d.TabSize == 2), Item("Width 4", () => { d.TabSize = 4; changed(); }, d.TabSize == 4), Item("Width 8", () => { d.TabSize = 8; changed(); }, d.TabSize == 8), null,
                Item("Convert indentation to spaces", () => ConvertIndent(true)), Item("Convert indentation to tabs", () => ConvertIndent(false)) };
        }
        void ConvertIndent(bool toSpaces)
        {
            var d = Active.Doc; var v = ActiveView;
            var lines = TextTools.Lines(d.Text.GetText()); var sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                var l = lines[i]; bool cr = l.EndsWith("\r"); if (cr) l = l.Substring(0, l.Length - 1);
                int k = 0, col = 0; while (k < l.Length && (l[k] == ' ' || l[k] == '\t')) { col += l[k] == '\t' ? d.TabSize - col % d.TabSize : 1; k++; }
                var ind = toSpaces ? new string(' ', col) : new string('\t', col / d.TabSize) + new string(' ', col % d.TabSize);
                if (i > 0) sb.Append('\n'); sb.Append(ind).Append(l, k, l.Length - k); if (cr) sb.Append('\r');
            }
            var sel = v.SelSnapshot(); d.SetAllText(sb.ToString(), sel, sel); d.InsertSpaces = toSpaces; UpdateStatus();
        }
        public MenuItem[] EncodingItems()
        {
            var d = Active != null && Active.Diff == null ? Active.Doc : null;
            if (d == null) return new[] { new MenuItem { Header = "(no file)", IsEnabled = false } };
            var list = new List<MenuItem>();
            list.Add(new MenuItem { Header = "This file: " + Encodings.Name(d.Encoding) + ", " + Encodings.EolName(d.Eol), IsEnabled = false });
            list.Add(null);
            // v1.4: Unicode at the top, then the code pages by region
            var re = new MenuItem { Header = "Reopen with encoding (read the file again)", IsEnabled = d.FilePath != null && File.Exists(d.FilePath) };
            FillEncodings(re, d.Encoding, ee => { if (d.IsDirty && !SnapMode && MessageBox.Show(this, "Reopening drops your unsaved changes. Go ahead?", "Hallow Notes", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return; ReloadTab(Active, ee); });
            list.Add(re);
            var conv = new MenuItem { Header = "Convert to (when saved)" };
            FillEncodings(conv, d.Encoding, ee => ConvertTo(d, ee));
            list.Add(conv);
            list.Add(null);
            list.Add(Item("Line endings: Windows (CRLF)", () => ConvertEol(Eol.CRLF), d.Eol == Eol.CRLF));
            list.Add(Item("Line endings: Unix (LF)", () => ConvertEol(Eol.LF), d.Eol == Eol.LF));
            list.Add(Item("Line endings: old Mac (CR)", () => ConvertEol(Eol.CR), d.Eol == Eol.CR));
            return list.ToArray();
        }
        public static void FillEncodings(MenuItem m, Enc current, Action<Enc> pick)
        {
            m.Items.Clear();
            // UTF-32 (rare) in a submenu of its own, so the menu fits on a laptop screen
            var u32 = new MenuItem { Header = "UTF-32" };
            foreach (var e in Encodings.Unicode) { var ee = e; var it = Item(Encodings.Name(e), () => pick(ee), current == e); if (Encodings.CodePage(e) == 12000 || Encodings.CodePage(e) == 12001) { u32.Items.Add(it); if (current == e) u32.IsChecked = true; } else m.Items.Add(it); }
            m.Items.Add(u32);
            m.Items.Add(new Separator());
            foreach (var g in Encodings.Groups)
            {
                var sub = new MenuItem { Header = g.Key, IsChecked = g.Value.Contains(current) };
                foreach (var e in g.Value) { var ee = e; sub.Items.Add(Item(Encodings.Name(e), () => pick(ee), current == e)); }
                m.Items.Add(sub);
            }
        }
        // v1.4: "Convert to": the text stays, the next save writes it in the new encoding (says so when some characters won't fit)
        public string ConvertTo(Document d, Enc to)
        {
            if (d == null || d.Encoding == to) return null;
            d.Encoding = to; d.MarkDirty(); UpdateStatus(); SaveSessionSoon();
            var m = Encodings.CanHold(d.Text.Snapshot(), to) ? "Saving writes " + d.Name + " as " + Encodings.Name(to) : "Some characters can't be stored in " + Encodings.Name(to) + " - saving will ask first";
            Msg(m); return m;
        }
        public void ConvertEol(Eol to)
        {
            if (Active == null || Active.Diff != null) return;
            var v = ActiveView; var sel = v.SelSnapshot();
            Active.Doc.ConvertEol(to, sel); UpdateStatus(); foreach (var x in Views) x.Invalidate();
            Msg("Line endings are now " + Encodings.EolName(to));
        }
        public void SetLanguage(Language l)
        {
            if (Active == null || Active.Diff != null) return;
            Active.Doc.Lang = l; Active.Doc.Lex.Reset(); foreach (var v in Views) v.Invalidate(); UpdateStatus(); SaveSessionSoon();
        }

        // ================================================================ keys
        void OnPreviewKey(object o, KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            var mods = Keyboard.Modifiers;
            bool ctrl = (mods & ModifierKeys.Control) != 0, shift = (mods & ModifierKeys.Shift) != 0, alt = (mods & ModifierKeys.Alt) != 0;
            if (Command(key, ctrl, shift, alt)) e.Handled = true;
        }
        public bool Command(Key key, bool ctrl, bool shift, bool alt)
        {
            if (ctrl && !alt)
            {
                switch (key)
                {
                    case Key.N: if (!shift) { NewTab(); return true; } break;
                    case Key.O: if (!shift) { OpenDialog(); return true; } break;
                    case Key.S: Save(Active, shift); return true;
                    case Key.W: case Key.F4: if (Active != null) CloseTab(Active, true); return true;
                    case Key.Tab: NextTab(shift ? -1 : 1); return true;
                    case Key.PageDown: NextTab(1); return true;
                    case Key.PageUp: NextTab(-1); return true;
                    case Key.T: if (shift) { ReopenClosed(); return true; } break;
                    case Key.F: ShowFind(shift ? "files" : "find"); return true;
                    case Key.H: ShowFind("replace"); return true;
                    case Key.G: ShowGoTo(); return true;
                    case Key.R: if (shift) { ToggleRecord(); return true; } break;
                    case Key.P: if (shift) PlayMacro(1); else ShowPrint(); return true;   // v1.4: Ctrl+P prints (with a preview)
                    case Key.OemPlus: case Key.Add: SetZoom(S.Zoom + 0.1); return true;
                    case Key.OemMinus: case Key.Subtract: SetZoom(S.Zoom - 0.1); return true;
                    case Key.D0: case Key.NumPad0: SetZoom(1); return true;
                    case Key.Oem5: SetSplit(!Split); return true;   // Ctrl+\
                }
            }
            if (ctrl && alt && shift && key == Key.J && Active != null && Active.Diff == null) { var v = ActiveView; Transform(v, s => TextTools.JsonFormat(s, v.Document.IndentUnit, false).Replace("\n", v.Document.EolText), false); return true; }
            if (alt && !ctrl && !shift && key == Key.Z) { S.WordWrap = !S.WordWrap; ApplySettings(); SaveSettingsSoon(); Msg(S.WordWrap ? "Word wrap on" : "Word wrap off"); return true; }
            if (key == Key.F3 && !ctrl && !alt) { FindNext(!shift); return true; }
            if (key == Key.F1) { ShowShortcuts(); return true; }
            if (key == Key.F8 && Active != null && Active.Diff != null) { Active.Diff.Go(!shift); return true; }
            // v1.2: compare - Alt+Right / Alt+Left copy the change across, Ctrl+Z undoes the last copy
            if (Active != null && Active.Diff != null)
            {
                if (alt && !ctrl && !shift && (key == Key.Right || key == Key.Left)) { CopyChange(key == Key.Right); return true; }
                if (alt && ctrl && !shift && (key == Key.Right || key == Key.Left)) { CopyAll(key == Key.Right); return true; }   // v1.6
                if (ctrl && !alt && !shift && key == Key.Z && Active.Diff.MergeCount > 0 && !findPanel.IsKeyboardFocusWithin) { var err = Active.Diff.UndoMerge(); Msg(err ?? "Undid the last copy."); UpdateStatus(); return true; }
            }
            // v1.2: bookmarks (Notepad++'s keys)
            if (key == Key.F2 && !alt && Active != null && Active.Diff == null)
            {
                if (ctrl && shift) ClearBookmarks();
                else if (ctrl) ToggleBookmark();
                else NextBookmark(!shift);
                return true;
            }
            // v1.5: folding (Notepad++'s keys)
            if (Active != null && Active.Diff == null)
            {
                if (alt && !ctrl && key >= Key.D0 && key <= Key.D8)
                {
                    int n = key - Key.D0;
                    if (n == 0) FoldCmd(ActiveView, shift ? "none" : "all"); else FoldCmd(ActiveView, (shift ? "unfold" : "fold") + n);
                    return true;
                }
                if (ctrl && alt && key == Key.F) { FoldCmd(ActiveView, shift ? "unfold" : "fold"); return true; }
            }
            if (key == Key.Escape && !ctrl && !alt)
            {
                if (goTo != null && goTo.Visibility == Visibility.Visible) { goTo.Visibility = Visibility.Collapsed; ActiveView.Focus(); return true; }
                if (findPanel.Visibility == Visibility.Visible && findPanel.IsKeyboardFocusWithin) { HideFind(); return true; }
            }
            return false;
        }

        // ================================================================ find / replace / find in files
        Border findPanel, resultsPanel; TextBox findBox, replaceBox, folderBox, maskBox; ToggleButton caseBtn, wordBtn, regexBtn, inSelBtn; CheckBox subBtn;
        TextBlock findStatus, resultsHeader; FrameworkElement replaceRow, filesRow, findRowButtons, replaceButtons; ListBox resultsList; string findMode = "find";
        CancellationTokenSource fifStop; Button fifStopBtn; Border goTo; TextBox goToBox; TextBlock goToLabel; Action<int> goToNumber; Action<string> goToText;
        public readonly SearchOptions Find = new SearchOptions();

        static ToggleButton Chip(string text, string tip)
        {
            var b = new SwitchToggle { Content = text, ToolTip = tip, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(2, 0, 0, 0), MinWidth = 30, Focusable = false, FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.SemiBold };
            b.SetResourceReference(StyleProperty, "Pill"); return b;
        }
        TextBox Field(double width)
        {
            var t = new TextBox { Width = width, VerticalContentAlignment = VerticalAlignment.Center, FontFamily = new FontFamily(EditorView.DefaultFont()) };
            t.SetResourceReference(StyleProperty, "Field"); return t;
        }
        Border BuildFind()
        {
            // v1.1: calmer - quiet option chips, arrow buttons for previous / next, ghost buttons; "Find all" is the one accent button
            var grid = new Grid { Margin = new Thickness(10, 7, 2, 7) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (int i = 0; i < 3; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Func<string, TextBlock> label = s => { var t = new TextBlock { Text = s, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), FontSize = 12 }; t.SetResourceReference(TextBlock.ForegroundProperty, "Muted"); return t; };
            // row 0: find
            var l0 = label("Find"); grid.Children.Add(l0);
            var r0 = new DockPanel();
            findBox = Field(260); findBox.Width = double.NaN; findBox.MinWidth = 160;
            var opts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) };
            caseBtn = Chip("Aa", "Match case"); wordBtn = Chip("W", "Whole word"); regexBtn = Chip(".*", "Regular expression");
            opts.Children.Add(caseBtn); opts.Children.Add(wordBtn); opts.Children.Add(regexBtn);
            DockPanel.SetDock(opts, Dock.Right); r0.Children.Add(opts); r0.Children.Add(findBox);
            Grid.SetColumn(r0, 1); grid.Children.Add(r0);
            var b0 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
            findStatus = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 10, 0), FontSize = 12, MinWidth = 90 }; findStatus.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            b0.Children.Add(findStatus);
            var prev = Ui.Ghost("Previous", "Find previous (Shift+F3)", () => FindNext(false), true); var next = Ui.Ghost("Next", "Find next (F3)", () => FindNext(true), true);
            var count = Ui.Ghost("Count", "Count the matches", CountMatches);
            var markAll = Ui.Ghost("Bookmark", "Bookmark every line with a match", () => BookmarkMatches(), true);   // v1.4
            foreach (var b in new[] { prev, next, count, markAll }) { b.Margin = new Thickness(2, 0, 0, 0); b0.Children.Add(b); }
            findRowButtons = b0;
            var close = Ui.Ghost("Close", "Close (Esc)", HideFind, true); close.Margin = new Thickness(6, 0, 0, 0);
            b0.Children.Add(close);
            Grid.SetColumn(b0, 2); grid.Children.Add(b0);
            // row 1: replace
            var l1 = label("Replace"); Grid.SetRow(l1, 1);
            replaceBox = Field(260); replaceBox.Width = double.NaN; replaceBox.Margin = new Thickness(0, 6, 0, 0);
            Grid.SetRow(replaceBox, 1); Grid.SetColumn(replaceBox, 1);
            var b1 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 0, 0) };
            inSelBtn = Chip("In selection", "Replace all only inside the selection"); inSelBtn.FontFamily = new FontFamily("Segoe UI"); inSelBtn.FontWeight = FontWeights.Normal;
            var rep = Ui.Ghost("Replace", "Replace this match and find the next", ReplaceOne); var repAll = Ui.Ghost("Replace all", "Replace every match (one undo step)", () => ReplaceAll());
            b1.Children.Add(inSelBtn); foreach (var b in new[] { rep, repAll }) { b.Margin = new Thickness(2, 0, 0, 0); b1.Children.Add(b); }
            Grid.SetRow(b1, 1); Grid.SetColumn(b1, 2);
            grid.Children.Add(l1); grid.Children.Add(replaceBox); grid.Children.Add(b1);
            replaceRow = replaceBox; replaceButtons = b1;
            // row 2: find in files
            var l2 = label("In folder"); Grid.SetRow(l2, 2); l2.Tag = "files"; grid.Children.Add(l2);
            var r2 = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            folderBox = Field(260); folderBox.Width = double.NaN;
            maskBox = Field(120); maskBox.Margin = new Thickness(6, 0, 0, 0); maskBox.ToolTip = "Which files: *.cs;*.txt (empty or *.* = all)";
            var browse = Ui.Ghost("Open", "Choose the folder", BrowseFolder, true); browse.Margin = new Thickness(4, 0, 0, 0);
            DockPanel.SetDock(maskBox, Dock.Right); DockPanel.SetDock(browse, Dock.Right);
            r2.Children.Add(maskBox); r2.Children.Add(browse); r2.Children.Add(folderBox);
            Grid.SetRow(r2, 2); Grid.SetColumn(r2, 1); grid.Children.Add(r2);
            var b2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 0, 0) };
            subBtn = new SwitchBox { Content = "Subfolders", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }; subBtn.SetResourceReference(StyleProperty, "Switch");
            var all = Ui.Btn("Find all", "Search every file (Enter)", StartFindInFiles); all.Margin = new Thickness(4, 0, 0, 0);
            all.SetResourceReference(StyleProperty, "Accent");
            b2.Children.Add(subBtn); b2.Children.Add(all);
            Grid.SetRow(b2, 2); Grid.SetColumn(b2, 2); grid.Children.Add(b2);
            filesRow = r2;
            findPanel = new Border { Child = grid, Visibility = Visibility.Collapsed, CornerRadius = new CornerRadius(16), Margin = new Thickness(8, 4, 8, 0) };   // v1.7: a round card
            Res(findPanel, Border.BackgroundProperty, "Panel");
            folderBox.Text = S.LastFindFolder; maskBox.Text = S.LastFindMask;
            // live search while typing
            findBox.TextChanged += (o, e) => { ReadFind(); if (findMode != "files") Incremental(); };
            foreach (var c in new[] { caseBtn, wordBtn, regexBtn }) c.Click += (o, e) => { ReadFind(); if (findMode != "files") Incremental(); };
            findBox.PreviewKeyDown += (o, e) =>
            {
                if (e.Key == Key.Enter) { if (findMode == "files") StartFindInFiles(); else FindNext((Keyboard.Modifiers & ModifierKeys.Shift) == 0); e.Handled = true; }
            };
            replaceBox.PreviewKeyDown += (o, e) => { if (e.Key == Key.Enter) { ReplaceOne(); e.Handled = true; } };
            folderBox.PreviewKeyDown += (o, e) => { if (e.Key == Key.Enter) { StartFindInFiles(); e.Handled = true; } };
            maskBox.PreviewKeyDown += (o, e) => { if (e.Key == Key.Enter) { StartFindInFiles(); e.Handled = true; } };
            return findPanel;
        }
        void ReadFind()
        {
            Find.Query = findBox.Text; Find.Replacement = replaceBox.Text;
            Find.MatchCase = caseBtn.IsChecked == true; Find.WholeWord = wordBtn.IsChecked == true; Find.Regex = regexBtn.IsChecked == true; Find.InSelection = inSelBtn.IsChecked == true;
        }
        public void SetFindOptions(string query, bool matchCase, bool word, bool regex)
        {
            caseBtn.IsChecked = matchCase; wordBtn.IsChecked = word; regexBtn.IsChecked = regex; findBox.Text = query; ReadFind();
        }
        public void SetReplace(string r) { replaceBox.Text = r; ReadFind(); }
        public void ShowFind(string mode)
        {
            findMode = mode;
            bool rep = mode == "replace", files = mode == "files";
            foreach (UIElement c in ((Grid)findPanel.Child).Children)
            {
                int row = Grid.GetRow(c);
                if (row == 1) c.Visibility = rep ? Visibility.Visible : Visibility.Collapsed;
                if (row == 2) c.Visibility = files ? Visibility.Visible : Visibility.Collapsed;
            }
            findRowButtons.Visibility = Visibility.Visible;
            foreach (UIElement c in ((StackPanel)findRowButtons).Children) if (c is Button && !(((Button)c).Content as string == "Close")) c.Visibility = files ? Visibility.Collapsed : Visibility.Visible;
            findPanel.Visibility = Visibility.Visible;
            // the selection (one line) becomes the search
            if (Active != null && Active.Diff == null)
            {
                var v = ActiveView; var p = v.Primary;
                if (!p.Empty && p.End - p.Start < 300) { var t = v.Document.Text.GetText(p.Start, p.End - p.Start); if (t.IndexOf('\n') < 0) findBox.Text = t; }
                inSelBtn.IsChecked = rep && !p.Empty && v.Document.Text.LineOf(p.Start) != v.Document.Text.LineOf(p.End);
                if (files && string.IsNullOrEmpty(folderBox.Text) && v.Document.FilePath != null) folderBox.Text = Path.GetDirectoryName(v.Document.FilePath);
            }
            ReadFind();
            if (IsLoaded) { findBox.Focus(); findBox.SelectAll(); }
            ApplyFindHighlight();
        }
        public void HideFind() { findPanel.Visibility = Visibility.Collapsed; ApplyFindHighlight(); if (Active != null && Active.Diff == null) ActiveView.Focus(); }
        public bool FindVisible { get { return findPanel.Visibility == Visibility.Visible; } }
        void ApplyFindHighlight()
        {
            System.Text.RegularExpressions.Regex rx = null;
            if (findPanel != null && findPanel.Visibility == Visibility.Visible && !string.IsNullOrEmpty(Find.Query)) { try { rx = Search.Build(Find); } catch { rx = null; } }
            foreach (var h in new[] { Ed1, Ed2 }) { h.View.Highlight = rx; h.View.Invalidate(); }
        }
        int incStart = -1;
        void Incremental()
        {
            ApplyFindHighlight();
            if (Active == null || Active.Diff != null) return;
            var err = Search.Check(Find);
            if (err != null) { findStatus.Text = "Pattern error"; findStatus.ToolTip = err; return; }
            findStatus.ToolTip = null;
            if (string.IsNullOrEmpty(Find.Query)) { findStatus.Text = ""; return; }
            var v = ActiveView;
            if (incStart < 0 || !findBox.IsKeyboardFocused) incStart = v.Primary.Start;
            Hit h;
            if (Search.Next(v.Document.Text, Search.Build(Find), incStart, true, true, out h)) { v.Select(h.Pos, h.Pos + h.Len); ShowCount(v, h); }
            else findStatus.Text = "Not found";
        }
        void ShowCount(EditorView v, Hit cur)
        {
            if (v.Document.Text.Length > 32 * 1024 * 1024) { findStatus.Text = ""; return; }
            var all = Search.All(v.Document.Text, Search.Build(Find), 100000);
            int idx = all.FindIndex(x => x.Pos == cur.Pos);
            findStatus.Text = (idx >= 0 ? (idx + 1) + " of " : "") + all.Count.ToString("N0") + (all.Count >= 100000 ? "+" : "");
        }
        public bool FindNext(bool forward)
        {
            if (Active == null || Active.Diff != null) return false;
            ReadFind();
            if (string.IsNullOrEmpty(Find.Query)) { ShowFind("find"); return false; }
            System.Text.RegularExpressions.Regex rx;
            try { rx = Search.Build(Find); } catch (ArgumentException e) { findStatus.Text = "Pattern error"; findStatus.ToolTip = e.Message; return false; }
            var v = ActiveView; var p = v.Primary;
            Hit h; int from = forward ? (p.Empty ? p.Caret : p.End) : p.Start;
            if (forward && !p.Empty && p.Start == p.End) from++;
            bool ok = Search.Next(v.Document.Text, rx, from, forward, Find.Wrap, out h);
            if (ok && forward && h.Len == 0 && h.Pos == from) ok = Search.Next(v.Document.Text, rx, from + 1, true, Find.Wrap, out h);
            if (!ok) { findStatus.Text = "Not found"; Msg("\"" + Find.Query + "\" not found"); return false; }
            v.Select(h.Pos, h.Pos + h.Len);
            v.ShowLine(v.CaretLine); v.EnsureVisible(v.Caret);
            incStart = h.Pos;
            if (FindVisible) ShowCount(v, h);
            return true;
        }
        public void ReplaceOne()
        {
            if (Active == null || Active.Diff != null) return;
            ReadFind(); var rx = Search.Build(Find); if (rx == null) return;
            var v = ActiveView; var p = v.Primary; var d = v.Document;
            if (!p.Empty)
            {
                var sel = d.Text.GetText(p.Start, p.End - p.Start); var m = rx.Match(sel);
                if (m.Success && m.Index == 0 && m.Length == sel.Length)
                {
                    var rep = Search.Expand(rx, Find, sel);
                    v.ApplyEdits(new List<Edit> { new Edit(p.Start, p.End - p.Start, rep, -1) }, null, true);
                }
            }
            FindNext(true);
        }
        public int ReplaceAll()
        {
            if (Active == null || Active.Diff != null) return 0;
            ReadFind();
            System.Text.RegularExpressions.Regex rx;
            try { rx = Search.Build(Find); } catch (ArgumentException e) { findStatus.Text = "Pattern error"; findStatus.ToolTip = e.Message; return 0; }
            if (rx == null) return 0;
            var v = ActiveView; var d = v.Document; var p = v.Primary;
            int start = 0, end = d.Text.Length;
            if (Find.InSelection && !p.Empty) { start = p.Start; end = p.End; }
            var sw = Stopwatch.StartNew();
            int n = Search.ReplaceAll(d, rx, Find, start, end, v.SelSnapshot());
            findStatus.Text = n == 0 ? "Not found" : n.ToString("N0") + " replaced";
            Msg(n.ToString("N0") + " replaced in " + Math.Round(sw.Elapsed.TotalMilliseconds) + " ms");
            v.Invalidate();
            return n;
        }
        public void CountMatches()
        {
            if (Active == null || Active.Diff != null) return;
            ReadFind(); var rx = Search.Build(Find); if (rx == null) return;
            int n = Search.Count(ActiveView.Document.Text, rx);
            findStatus.Text = n.ToString("N0") + (n == 1 ? " match" : " matches");
        }
        void BrowseFolder()
        {
            if (SnapMode) return;
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Search in which folder?", SelectedPath = folderBox.Text })
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) folderBox.Text = dlg.SelectedPath;
        }

        Border BuildResults()
        {
            var dp = new DockPanel();
            var head = new DockPanel { Margin = new Thickness(16, 6, 10, 4) };
            resultsHeader = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis }; resultsHeader.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            var stop = fifStopBtn = Ui.Ghost("Stop", "Stop searching", () => { if (fifStop != null) fifStop.Cancel(); }); stop.Visibility = Visibility.Collapsed;
            var close = Ui.Ghost("Close", "Close the results", () => { if (fifStop != null) fifStop.Cancel(); resultsPanel.Visibility = Visibility.Collapsed; }, true);
            var bs = new StackPanel { Orientation = Orientation.Horizontal }; bs.Children.Add(stop); bs.Children.Add(close);
            DockPanel.SetDock(bs, Dock.Right); head.Children.Add(bs); head.Children.Add(resultsHeader);
            DockPanel.SetDock(head, Dock.Top); dp.Children.Add(head);
            resultsList = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, FontFamily = new FontFamily(EditorView.DefaultFont()), FontSize = 12 };
            resultsList.SetResourceReference(ForegroundProperty, "Text");
            VirtualizingPanel.SetIsVirtualizing(resultsList, true); VirtualizingPanel.SetVirtualizationMode(resultsList, VirtualizationMode.Recycling);
            ScrollViewer.SetHorizontalScrollBarVisibility(resultsList, ScrollBarVisibility.Disabled);
            var tb = new FrameworkElementFactory(typeof(TextBlock));
            tb.SetBinding(TextBlock.TextProperty, new Binding("Display")); tb.SetBinding(TextBlock.FontWeightProperty, new Binding("Weight"));
            tb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis); tb.SetValue(TextBlock.PaddingProperty, new Thickness(10, 3, 6, 3));
            resultsList.ItemTemplate = new DataTemplate { VisualTree = tb };
            var item = new Style(typeof(ListBoxItem));
            var tpl = new ControlTemplate(typeof(ListBoxItem));
            var bd = new FrameworkElementFactory(typeof(Border), "b"); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            tpl.VisualTree = bd;
            var selT = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true }; selT.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("SelBg"), "b")); tpl.Triggers.Add(selT);
            var hovT = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; hovT.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("HoverBg"), "b")); tpl.Triggers.Add(hovT);
            item.Setters.Add(new Setter(TemplateProperty, tpl)); item.Setters.Add(new Setter(FocusVisualStyleProperty, null));
            resultsList.ItemContainerStyle = item;
            resultsList.MouseDoubleClick += (o, e) => OpenResult();
            resultsList.KeyDown += (o, e) => { if (e.Key == Key.Enter) { OpenResult(); e.Handled = true; } };
            dp.Children.Add(resultsList);
            resultsList.Margin = new Thickness(6, 0, 6, 6);
            resultsPanel = new Border { Child = dp, Height = 220, Visibility = Visibility.Collapsed, CornerRadius = new CornerRadius(16), Margin = new Thickness(8, 4, 8, 0) };
            Res(resultsPanel, Border.BackgroundProperty, "Panel");
            return resultsPanel;
        }
        void OpenResult()
        {
            var r = resultsList.SelectedItem as ResRow; if (r == null) return;
            OpenFile(r.File, r.IsFile ? 0 : r.Line + 1, r.IsFile ? 0 : r.Col + 1, r.IsFile ? 0 : r.Len);
        }
        public void StartFindInFiles()
        {
            ReadFind();
            var folder = (folderBox.Text ?? "").Trim().Trim('"');
            if (string.IsNullOrEmpty(Find.Query)) { findStatus.Text = "Type what to find"; return; }
            if (!Directory.Exists(folder)) { findStatus.Text = "That folder doesn't exist"; return; }
            System.Text.RegularExpressions.Regex rx;
            try { rx = Search.Build(Find); } catch (ArgumentException e) { findStatus.Text = "Pattern error"; findStatus.ToolTip = e.Message; return; }
            S.LastFindFolder = folder; S.LastFindMask = maskBox.Text; SaveSettingsSoon();
            if (fifStop != null) fifStop.Cancel();
            var stop = fifStop = new CancellationTokenSource();
            resultsPanel.Visibility = Visibility.Visible; resultsList.ItemsSource = null; resultsHeader.Text = "Searching..."; fifStopBtn.Visibility = Visibility.Visible;
            FindInFilesRunning = true; WriteStatus(false);
            string mask = maskBox.Text; bool sub = subBtn.IsChecked == true; string q = Find.Query;
            new Thread(() =>
            {
                var r = FindInFiles.Run(folder, mask, sub, rx, stop.Token, p => ui.BeginInvoke(new Action(() => { if (!stop.IsCancellationRequested) resultsHeader.Text = "Searching... " + p.Files.ToString("N0") + " files, " + p.Hits.Count.ToString("N0") + " hits"; })));
                ui.BeginInvoke(new Action(() => ShowResults(r, q, folder, stop)));
            }) { IsBackground = true, Name = "find in files" }.Start();
        }
        public FifResult LastFif;
        public void ShowResults(FifResult r, string q, string folder, CancellationTokenSource stop)
        {
            if (stop != fifStop) return;
            FindInFilesRunning = false; WriteStatus(false); LastFif = r; resultsPanel.Visibility = Visibility.Visible; fifStopBtn.Visibility = Visibility.Collapsed;
            var rows = new List<ResRow>(); string last = null;
            foreach (var h in r.Hits)
            {
                if (h.File != last)
                {
                    last = h.File; int cnt = r.Hits.Count(x => x.File == h.File);
                    var rel = h.File.StartsWith(folder, StringComparison.OrdinalIgnoreCase) ? h.File.Substring(folder.TrimEnd('\\').Length).TrimStart('\\') : h.File;
                    rows.Add(new ResRow { File = h.File, Display = rel + "  (" + cnt + ")", Weight = FontWeights.SemiBold, IsFile = true });
                }
                rows.Add(new ResRow { File = h.File, Line = h.Line, Col = h.Col, Len = h.Len, Display = "    " + (h.Line + 1).ToString().PadLeft(6) + ":  " + h.Text.Trim(), Weight = FontWeights.Normal });
            }
            resultsList.ItemsSource = rows;
            resultsHeader.Text = "\"" + q + "\": " + r.Hits.Count.ToString("N0") + (r.Capped ? "+" : "") + " hits in " + r.FilesWithHits.ToString("N0") + " of " + r.Files.ToString("N0") + " files  ·  " + (r.Via == "folder" ? "walked the folder" : "files listed by Hallow Find's index") + "  ·  " + Math.Round(r.Ms) + " ms" + (r.Cancelled ? "  ·  stopped" : "") + (r.Error != null ? "  ·  " + Crash.NoPaths(r.Error) : "");
        }

        // ---- go to line (and other small number prompts)
        void EnsureGoTo()
        {
            if (goTo != null) return;
            goToLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) }; goToLabel.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            goToBox = Field(160);
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(goToLabel); sp.Children.Add(goToBox);
            // v1.1: a calm floating card (no frame), a little below the tabs
            goTo = new Border { Child = sp, Padding = new Thickness(16, 10, 12, 10), Margin = new Thickness(0, 10, 0, 0), CornerRadius = new CornerRadius(16), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };
            Res(goTo, Border.BackgroundProperty, "PanelHi");
            goTo.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, Opacity = 0.25, ShadowDepth = 2 };
            Grid.SetColumnSpan(goTo, 3); editorArea.Children.Add(goTo);
            goToBox.PreviewKeyDown += (o, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    var txt = goToBox.Text.Trim(); goTo.Visibility = Visibility.Collapsed;
                    if (goToText != null) { if (txt.Length > 0) goToText(txt); }
                    else if (goToNumber != null) { int n; if (int.TryParse(txt, out n)) goToNumber(n); }
                    else GoTo(txt);
                    if (Active != null && Active.Diff == null) ActiveView.Focus(); e.Handled = true;
                }
                else if (e.Key == Key.Escape) { goTo.Visibility = Visibility.Collapsed; ActiveView.Focus(); e.Handled = true; }
            };
            goToBox.LostKeyboardFocus += (o, e) => goTo.Visibility = Visibility.Collapsed;
        }
        public void ShowGoTo()
        {
            if (Active == null || Active.Diff != null) return;
            EnsureGoTo(); goToNumber = null; goToText = null; goToBox.Width = 160;
            goToLabel.Text = "Go to line (1 - " + Active.Doc.Text.LineCount.ToString("N0") + "), or line:column";
            goToBox.Text = (ActiveView.CaretLine + 1).ToString();
            goTo.Visibility = Visibility.Visible; if (IsLoaded) { goToBox.Focus(); goToBox.SelectAll(); }
        }
        void AskNumber(string label, Action<int> then)
        {
            EnsureGoTo(); goToNumber = then; goToText = null; goToBox.Width = 160; goToLabel.Text = label; goToBox.Text = "10";
            goTo.Visibility = Visibility.Visible; if (IsLoaded) { goToBox.Focus(); goToBox.SelectAll(); }
        }
        // v1.2: the same card asks for a short text (a macro's name)
        public void AskText(string label, string initial, Action<string> then)
        {
            EnsureGoTo(); goToNumber = null; goToText = then; goToBox.Width = 220; goToLabel.Text = label; goToBox.Text = initial ?? "";
            goTo.Visibility = Visibility.Visible; if (IsLoaded) { goToBox.Focus(); goToBox.SelectAll(); }
        }
        public bool AskVisible { get { return goTo != null && goTo.Visibility == Visibility.Visible; } }
        public string AskLabel { get { return goToLabel != null ? goToLabel.Text : null; } }
        public void GoTo(string txt)
        {
            var parts = txt.Split(new[] { ':', ',' }, StringSplitOptions.RemoveEmptyEntries); int ln, col = 1;
            if (parts.Length == 0 || !int.TryParse(parts[0].Trim(), out ln)) return;
            if (parts.Length > 1) int.TryParse(parts[1].Trim(), out col);
            var v = ActiveView; var t = v.Document.Text;
            ln = Math.Max(1, Math.Min(t.LineCount, ln));
            int p = t.LineStart(ln - 1) + Math.Min(Math.Max(0, col - 1), t.LineLength(ln - 1));
            v.SetCaret(p); v.ShowLine(ln - 1); v.EnsureVisible(p);
        }

        // ================================================================ tools
        // replace the selections (or the whole file) with f(text); for line tools a selection is widened to whole lines
        public void Transform(EditorView v, Func<string, string> f, bool lines)
        {
            try
            {
                if (lines && v.Sels.Count == 1 && !v.Primary.Empty)
                {
                    var t = v.Document.Text; int a = t.LineStart(t.LineOf(v.Primary.Start)); int bl = t.LineOf(v.Primary.End);
                    int b = v.Primary.End == t.LineStart(bl) && bl > 0 ? v.Primary.End : t.LineEndFull(bl);
                    v.Select(a, b);
                }
                v.TransformSelections(f);
                HideInfo();
            }
            catch (Exception e) { ShowInfo("triangle-exclamation", e is FormatException || e is System.Xml.XmlException ? e.Message : "That didn't work: " + e.Message, null); }
        }
        void SortLines(EditorView v, bool desc, bool ignoreCase, bool numeric) { Transform(v, s => TextTools.SortLines(s, v.Document.EolText, desc, ignoreCase, numeric), true); }
        public string ShowHash(string algo)
        {
            if (Active == null || Active.Diff != null) return null;
            var v = ActiveView; var txt = v.Sels.All(s => s.Empty) ? v.Document.Text.GetText() : v.SelectedText;
            var h = TextTools.Hash(txt, algo);
            ShowInfo("tag", algo + " of the " + (v.Sels.All(s => s.Empty) ? "whole text" : "selection") + " (UTF-8): " + h, new KeyValuePair<string, Action>("Copy", () => { EditorView.Board.SetText(h); Msg("Copied"); }));
            return h;
        }
        public Tab Compare(Tab a, Tab b)
        {
            if (a == null || b == null || a.Diff != null || b.Diff != null) return null;
            var dv = new DiffView(a.Doc.FilePath ?? a.Doc.Name, a.Doc.Text.GetText(), a.Doc, b.Doc.FilePath ?? b.Doc.Name, b.Doc.Text.GetText(), b.Doc, S.FontFamily, S.FontSize * S.Zoom);
            return AddDiffTab(dv);
        }
        public Tab AddDiffTab(DiffView dv)
        {
            var t = new Tab { Diff = dv };
            WireDiff(t);
            MakeHeader(t); Tabs.Add(t); tabStrip.Children.Add(t.Header); Activate(t);
            Msg("F8 / Shift+F8: next / previous difference  ·  Alt+Right / Alt+Left: copy the change across");
            return t;
        }
        // v1.2: merge - copies the change under the caret into the other side's open tab (one undo step there)
        public string CopyChange(bool toRight) { return CopyAcross(toRight, false); }
        public string CopyAll(bool toRight) { return CopyAcross(toRight, true); }   // v1.6: every change, one undo step
        string CopyAcross(bool toRight, bool all)
        {
            if (Active == null || Active.Diff == null) { Msg("Open a compare tab first (Tools > Compare with)."); return "no compare tab"; }
            var dv = Active.Diff; var target = toRight ? dv.RightDoc : dv.LeftDoc;
            if (target != null && !AllTabs.Any(t => t.Diff == null && t.Doc == target)) { Msg(target.Name + "'s tab was closed - open it again and compare to merge."); return "tab closed"; }
            int n = dv.Result.Hunks;
            var err = all ? dv.CopyAll(toRight) : dv.CopyChange(toRight);
            Msg(err ?? (all ? "Copied " + (n == 1 ? "the change" : "all " + n + " changes") + " to " : "Copied the change to ") + target.Name + " (not saved yet; Ctrl+Z here undoes it).");
            UpdateStatus();
            return err;
        }
        void CompareWithDisk()
        {
            var t = Active; if (t == null || t.Diff != null || t.Doc.FilePath == null) return;
            string disk;
            try { var l = Encodings.Load(t.Doc.FilePath, null); disk = new PieceTable(l.Buffer).GetText(); } catch (Exception e) { ShowInfo("triangle-exclamation", Crash.NoPaths(e.Message), null); return; }
            AddDiffTab(new DiffView(t.Doc.FilePath + " (saved)", disk, null, t.Doc.FilePath + " (yours)", t.Doc.Text.GetText(), t.Doc, S.FontFamily, S.FontSize * S.Zoom));
        }

        // ---- v1.2: bookmarks
        public bool ToggleBookmark()
        {
            if (Active == null || Active.Diff != null) return false;
            var v = ActiveView; bool on = v.Document.ToggleBookmark(v.CaretLine);
            foreach (var x in Views) x.Invalidate();
            Msg(on ? "Bookmarked line " + (v.CaretLine + 1) + " (F2 / Shift+F2 jump between bookmarks)" : "Bookmark removed");
            SaveSessionSoon(); WriteStatus(false);
            return on;
        }
        public void NextBookmark(bool forward)
        {
            if (Active == null || Active.Diff != null) return;
            var v = ActiveView; int ln = v.Document.NextBookmark(v.CaretLine, forward);
            if (ln < 0) { Msg("No bookmarks - Ctrl+F2 adds one."); return; }
            GoToLine(v, ln);
        }
        public void ClearBookmarks()
        {
            if (Active == null || Active.Diff != null) return;
            int n = Active.Doc.Bookmarks.Count; if (n == 0) return;
            var keep = new List<int>(Active.Doc.Bookmarks); var d = Active.Doc;
            d.ClearBookmarks(); foreach (var x in Views) x.Invalidate();
            ShowInfo("bookmark", "Removed " + n + (n == 1 ? " bookmark." : " bookmarks."), new KeyValuePair<string, Action>("Undo", () => { d.SetBookmarks(keep); foreach (var x in Views) x.Invalidate(); HideInfo(); SaveSessionSoon(); }));
            SaveSessionSoon(); WriteStatus(false);
        }
        // ---- v1.4: print (the preview window, whose Print button opens Windows' print dialog)
        public PrintWindow ShowPrint()
        {
            if (Active == null || Active.Diff != null) { Msg("Open a file to print it"); return null; }
            var pw = new PrintWindow(this, Active.Doc, Active.Doc.Name);
            if (SnapMode || Paths.TestMode) return pw;   // never shown by snapshots or tests
            pw.Owner = this; pw.Show();
            return pw;
        }
        // ---- v1.4: bookmark tools (copy / cut / delete / paste over the bookmarked lines, remove the others, invert, mark matches)
        static string LinesText(int n) { return n.ToString("N0") + (n == 1 ? " line" : " lines"); }
        public string BookmarkTool(string what)
        {
            if (Active == null || Active.Diff != null) return null;
            var v = ActiveView; var d = v.Document; var sel = v.SelSnapshot();
            int n = BookmarkTools.Marked(d).Count; string m = null;
            if (n == 0 && what != "invert") { Msg("No bookmarks - Ctrl+F2 adds one, or bookmark the lines with matches from the find panel."); return null; }
            switch (what)
            {
                case "copy": EditorView.Board.SetText(BookmarkTools.Copy(d)); m = "Copied " + LinesText(n) + " (the bookmarked ones)"; break;
                case "cut": EditorView.Board.SetText(BookmarkTools.Copy(d)); BookmarkTools.DeleteMarked(d, sel); m = "Cut " + LinesText(n) + " (Ctrl+Z puts them back)"; break;
                case "delete": BookmarkTools.DeleteMarked(d, sel); m = "Deleted " + LinesText(n) + " (Ctrl+Z puts them back)"; break;
                case "unmarked":
                    int k = BookmarkTools.DeleteUnmarked(d, sel);
                    m = k == 0 ? "Every line is bookmarked - nothing to remove" : "Removed " + LinesText(k) + " that weren't bookmarked (Ctrl+Z puts them back)"; break;
                case "paste":
                    var clip = EditorView.Board.GetText();
                    if (string.IsNullOrEmpty(clip)) { m = "Nothing to paste - the clipboard has no text"; break; }
                    BookmarkTools.PasteOver(d, clip, sel); m = "Pasted over " + LinesText(n) + " (Ctrl+Z undoes it)"; break;
                case "invert":
                    var old = BookmarkTools.Invert(d);
                    ShowInfo("bookmark", "Bookmarks inverted: " + LinesText(d.Bookmarks.Count) + " bookmarked now.", new KeyValuePair<string, Action>("Undo", () => { d.SetBookmarks(old); foreach (var x in Views) x.Invalidate(); HideInfo(); SaveSessionSoon(); }));
                    m = "Inverted the bookmarks"; break;
                default: return null;
            }
            foreach (var x in Views) x.Invalidate();
            Msg(m); UpdateStatus(); SaveSessionSoon(); WriteStatus(false);
            return m;
        }
        // the find panel's query: every line with a match gets a bookmark
        public string BookmarkMatches()
        {
            if (Active == null || Active.Diff != null) return null;
            if (findBox != null) ReadFind();
            if (string.IsNullOrEmpty(Find.Query)) { ShowFind("find"); Msg("Type what to look for, then Bookmark marks every line with it"); return null; }
            System.Text.RegularExpressions.Regex rx;
            try { rx = Search.Build(Find); } catch (ArgumentException e) { if (findStatus != null) { findStatus.Text = "Pattern error"; findStatus.ToolTip = e.Message; } return null; }
            var d = Active.Doc; var old = new List<int>(d.Bookmarks); int matches;
            int added = BookmarkTools.MarkMatches(d, rx, out matches);
            foreach (var x in Views) x.Invalidate();
            string m = matches == 0 ? "\"" + Find.Query + "\" not found" : "Bookmarked " + LinesText(added) + " with \"" + Find.Query + "\"" + (added == 0 ? " (they all had one)" : "") + " - F2 jumps between them";
            if (added > 0) ShowInfo("bookmark", m, new KeyValuePair<string, Action>("Undo", () => { d.SetBookmarks(old); foreach (var x in Views) x.Invalidate(); HideInfo(); SaveSessionSoon(); }));
            Msg(m); SaveSessionSoon(); WriteStatus(false);
            return m;
        }
        void GoToLine(EditorView v, int ln)
        {
            var t = v.Document.Text; ln = Math.Max(0, Math.Min(t.LineCount - 1, ln));
            v.SetCaret(t.LineStart(ln)); v.ShowLine(ln); v.EnsureVisible(v.Caret); v.Focus();
        }
        // the Bookmarks menu: the commands, then a jump list of every bookmarked line with its text
        public List<string> BookmarkList()
        {
            var res = new List<string>(); if (Active == null || Active.Diff != null) return res;
            var t = Active.Doc.Text;
            foreach (var b in Active.Doc.Bookmarks.Take(50))
            {
                var s = t.GetText(t.LineStart(b), Math.Min(t.LineEnd(b) - t.LineStart(b), 80)).Trim().Replace("\t", " ");
                res.Add("Line " + (b + 1) + ":  " + (s.Length == 0 ? "(empty line)" : s));
            }
            return res;
        }
        public void FillBookmarks(MenuItem m)
        {
            m.Items.Clear();
            m.Items.Add(Item("Toggle bookmark", () => ToggleBookmark(), false, "Ctrl+F2"));
            m.Items.Add(Item("Next bookmark", () => NextBookmark(true), false, "F2"));
            m.Items.Add(Item("Previous bookmark", () => NextBookmark(false), false, "Shift+F2"));
            m.Items.Add(Item("Clear all bookmarks", ClearBookmarks, false, "Ctrl+Shift+F2"));
            // v1.4: the bookmark tools
            m.Items.Add(new Separator());
            m.Items.Add(Item("Bookmark lines with matches (the find text)", () => BookmarkMatches()));
            m.Items.Add(Item("Invert bookmarks", () => BookmarkTool("invert")));
            m.Items.Add(new Separator());
            m.Items.Add(Item("Cut bookmarked lines", () => BookmarkTool("cut")));
            m.Items.Add(Item("Copy bookmarked lines", () => BookmarkTool("copy")));
            m.Items.Add(Item("Paste to (replace) bookmarked lines", () => BookmarkTool("paste")));
            m.Items.Add(Item("Delete bookmarked lines", () => BookmarkTool("delete")));
            m.Items.Add(Item("Remove lines that aren't bookmarked", () => BookmarkTool("unmarked")));
            var list = BookmarkList();
            m.Items.Add(new Separator());
            if (list.Count == 0) m.Items.Add(new MenuItem { Header = "No bookmarks in this tab", IsEnabled = false });
            var lines = Active != null && Active.Doc != null ? Active.Doc.Bookmarks.ToList() : new List<int>();
            for (int i = 0; i < list.Count; i++) { int ln = lines[i]; m.Items.Add(Item(list[i].Replace("_", "__"), () => { if (Active != null && Active.Diff == null) GoToLine(ActiveView, ln); })); }
        }

        // ---- v1.2: languages menu (built-in, user-defined, and the user language files)
        void FillLanguages(MenuItem lang)
        {
            lang.Items.Clear();
            foreach (var l in Languages.All) { var ll = l; lang.Items.Add(Item(l.Name + (l.User ? "  (user)" : ""), () => SetLanguage(ll), Active != null && Active.Doc != null && Active.Doc.Lang == l)); }
            lang.Items.Add(new Separator());
            var udl = new MenuItem { Header = "User-defined languages" };
            udl.Items.Add(Item("New language file...", () => NewUserLanguage()));
            udl.Items.Add(Item("Open the languages folder", OpenUserLanguageFolder));
            udl.Items.Add(Item("Reload language files", () => ReloadUserLanguages()));
            if (Languages.UserErrors.Count > 0) { udl.Items.Add(new Separator()); foreach (var e in Languages.UserErrors.Take(5)) udl.Items.Add(new MenuItem { Header = e.Replace("_", "__"), IsEnabled = false }); }
            lang.Items.Add(udl);
        }
        public int ReloadUserLanguages()
        {
            int n = Languages.LoadUser(Languages.UserDir);
            // tabs that used a user language get the new definition (or plain text when it's gone)
            foreach (var t in Tabs.Where(x => x.Diff == null))
                if (t.Doc.Lang != null && (t.Doc.Lang.User || t.Doc.Lang == Languages.Plain))
                {
                    var l = (t.Doc.Lang.User ? Languages.ByName(t.Doc.Lang.Name) : null) ?? Languages.ForFile(t.Doc.FilePath);
                    if (l != t.Doc.Lang) { t.Doc.Lang = l; t.Doc.Lex.Reset(); }
                }
            foreach (var v in Views) v.Invalidate(); UpdateStatus();
            Msg(n + (n == 1 ? " user language" : " user languages") + " loaded" + (Languages.UserErrors.Count > 0 ? " - " + Languages.UserErrors.Count + " file(s) couldn't be read (Language > User-defined languages)" : ""));
            return n;
        }
        // makes the languages folder and an example file (never overwrites one) and opens it in a tab
        public string NewUserLanguage()
        {
            if (SnapMode) return null;
            try
            {
                var dir = Languages.UserDir; Paths.CheckWrite(Path.Combine(dir, "x")); Directory.CreateDirectory(dir);
                var f = Path.Combine(dir, "example.lang"); int n = 2;
                while (File.Exists(f)) f = Path.Combine(dir, "example " + n++ + ".lang");
                Paths.AtomicWrite(f, Encoding.UTF8.GetBytes(UserLanguages.Example));
                OpenFile(f, 0, 0, 0);
                ShowInfo("code", "Edit the name, extensions and words, then save - the language is used right away. Each .lang file in this folder is one language.", null);
                return f;
            }
            catch (Exception e) { ShowInfo("triangle-exclamation", "Couldn't make the language file: " + Crash.NoPaths(e.Message), null); return null; }
        }
        void OpenUserLanguageFolder()
        {
            if (SnapMode || Paths.TestMode) return;
            try { Directory.CreateDirectory(Languages.UserDir); Process.Start("explorer.exe", "\"" + Languages.UserDir + "\""); } catch { }
        }

        // ---- v1.2: the Macro menu: record / play, then the saved macros (play once, N times, to the end; load; manage in Settings)
        void FillMacros(MenuItem m)
        {
            m.Items.Clear();
            Action<MenuItem> add = x => m.Items.Add(x);
            add(Item(Macro.Recording ? "Stop recording" : "Start recording", ToggleRecord, Macro.Recording, "Ctrl+Shift+R"));
            add(Item("Play", () => PlayMacro(1), false, "Ctrl+Shift+P"));
            add(Item("Play until the end of the file", () => PlayCurrentToEnd()));
            add(Item("Play several times...", () => AskNumber("Play the macro how many times?", n => PlayMacro(n))));
            m.Items.Add(new Separator());
            var save = Item("Save the current macro...", () => AskSaveMacro()); save.IsEnabled = Macro.Steps.Count > 0 && !Macro.Recording; add(save);
            if (S.Macros.Count > 0)
            {
                m.Items.Add(new Separator());
                foreach (var sm in S.Macros.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    var mm = sm; var sub = new MenuItem { Header = sm.Name.Replace("_", "__") };
                    sub.Items.Add(Item("Play", () => PlaySaved(mm, 1)));
                    sub.Items.Add(Item("Play several times...", () => AskNumber("Play \"" + mm.Name + "\" how many times?", n => PlaySaved(mm, n))));
                    sub.Items.Add(Item("Play until the end of the file", () => PlaySaved(mm, -1)));
                    sub.Items.Add(new Separator());
                    sub.Items.Add(Item("Make it the current macro (Ctrl+Shift+P)", () => { Macro.LoadFrom(mm); Msg("\"" + mm.Name + "\" is the current macro."); }));
                    add(sub);
                }
            }
            m.Items.Add(new Separator());
            add(Item("Manage saved macros...", () => OpenSettings("macros")));
        }
        void AskSaveMacro()
        {
            if (Macro.Steps.Count == 0 || Macro.Recording) { Msg("Record a macro first (Ctrl+Shift+R)."); return; }
            AskText("Save the macro as", "Macro " + (S.Macros.Count + 1), name =>
            {
                if (S.Macros.Any(x => string.Equals(x.Name, name.Trim(), StringComparison.CurrentCultureIgnoreCase)) && !SnapMode &&
                    MessageBox.Show(this, "A macro called \"" + name.Trim() + "\" is already saved. Replace it?", "Hallow Notes", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                SaveMacroAs(name, true);
            });
        }
        // keeps the current macro under a name (settings.json); false when the name is taken and replace is false
        public bool SaveMacroAs(string name, bool replace)
        {
            name = (name ?? "").Trim(); if (name.Length == 0 || Macro.Steps.Count == 0) return false;
            if (name.Length > 60) name = name.Substring(0, 60);
            int i = S.Macros.FindIndex(x => string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase));
            if (i >= 0 && !replace) return false;
            var sm = Macro.ToSaved(name);
            if (i >= 0) S.Macros[i] = sm; else S.Macros.Add(sm);
            S.Save(); WriteStatus(false);
            Msg("Saved the macro \"" + name + "\" (Macro menu).");
            return true;
        }
        public bool RenameMacro(SavedMacro m, string name)
        {
            name = (name ?? "").Trim(); if (m == null || name.Length == 0 || name == m.Name) return false;
            if (S.Macros.Any(x => x != m && string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase))) return false;
            m.Name = name.Length > 60 ? name.Substring(0, 60) : name; S.Save(); return true;
        }
        public void DeleteMacro(SavedMacro m) { if (m != null && S.Macros.Remove(m)) { S.Save(); WriteStatus(false); } }
        // times: N, or -1 = until the end of the file
        public int PlaySaved(SavedMacro m, int times)
        {
            if (m == null || Active == null || Active.Diff != null || Macro.Recording) return 0;
            var mac = Macro.From(m); if (mac.Steps.Count == 0) return 0;
            int n;
            if (times < 0) n = mac.PlayToEnd(ActiveView, 100000);
            else { n = Math.Max(1, Math.Min(100000, times)); mac.Play(ActiveView, n); }
            Msg("Played \"" + m.Name + "\" " + n + (n == 1 ? " time." : " times."));
            return n;
        }
        void PlayCurrentToEnd()
        {
            if (Active == null || Active.Diff != null || Macro.Recording) return;
            if (Macro.Steps.Count == 0) { Msg("No macro yet - Ctrl+Shift+R records one."); return; }
            int n = Macro.PlayToEnd(ActiveView, 100000); Msg("Played the macro " + n + " times.");
        }

        // ---- macros
        public void ToggleRecord()
        {
            if (Macro.Recording) { Macro.Stop(); Msg("Macro recorded: " + Macro.Steps.Count + " steps. Ctrl+Shift+P plays it."); }
            else { Macro.Start(); Msg("Recording a macro - type and use editing keys, then Ctrl+Shift+R to stop."); if (Active != null && Active.Diff == null) ActiveView.Focus(); }
            UpdateStatus(); WriteStatus(false);
        }
        public void PlayMacro(int times)
        {
            if (Active == null || Active.Diff != null || Macro.Recording) return;
            if (Macro.Steps.Count == 0) { Msg("No macro yet - Ctrl+Shift+R records one."); return; }
            Macro.Play(ActiveView, Math.Max(1, Math.Min(100000, times)));
        }

        // ---- split view: the same document in two panes
        public void SetSplit(bool on)
        {
            if (Split == on) return;
            Split = on;
            editorArea.ColumnDefinitions[1].Width = new GridLength(on ? 4 : 0);
            editorArea.ColumnDefinitions[2].Width = on ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            if (Active != null && Active.Diff == null)
            {
                Ed2.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                if (on) { Ed2.View.Document = Active.Doc; Ed2.View.LoadState(Ed1.View.SaveState()); ApplyView(Ed2.View); }
            }
            if (!on) focusedHost = Ed1;
            SaveSessionSoon(); WriteStatus(false);
        }

        void ShowShortcuts()
        {
            var text = "Files: Ctrl+N new, Ctrl+O open, Ctrl+S save, Ctrl+Shift+S save as, Ctrl+W close, Ctrl+Shift+T reopen, Ctrl+Tab next tab\n" +
                "Edit: Ctrl+D duplicate, Ctrl+L delete line, Ctrl+Shift+Up/Down move lines, Ctrl+J join, Ctrl+Q comment, Ctrl+U / Ctrl+Shift+U case, Ctrl+Space complete a word\n" +
                "Carets: Ctrl+click add, Alt+drag or Alt+Shift+arrows column, Ctrl+Alt+Up/Down add above/below, " + (S.CtrlDNext ? "Ctrl+D next occurrence (Ctrl+Shift+D duplicates)" : "Ctrl+Shift+D next occurrence") + ", Esc one caret\n" +
                "Search: Ctrl+F find, Ctrl+H replace, Ctrl+Shift+F find in files, F3 / Shift+F3, Ctrl+G go to line, Ctrl+B bracket  ·  Bookmarks: Ctrl+F2 toggle, F2 / Shift+F2 next / previous  ·  Ctrl+P print\n" +
                "Compare: F8 / Shift+F8 next / previous change, Alt+Right / Alt+Left copy it across (with Ctrl: every change), Ctrl+Z undo the copy\n" +
                "Folding: Ctrl+Alt+F fold / Ctrl+Alt+Shift+F unfold the block, Alt+0 / Alt+Shift+0 all, Alt+1..8 / Alt+Shift+1..8 a level  ·  Tabs: drag to reorder, drag out for a second window\n" +
                "View: Alt+Z wrap, Ctrl+\\ split, Ctrl+wheel or Ctrl++ / Ctrl+- zoom, Ctrl+0 reset  ·  Macro: Ctrl+Shift+R record, Ctrl+Shift+P play";
            ShowInfo("keyboard", text, null);
        }

        // ================================================================ settings window, updates
        SettingsWindow settings;
        public void OpenSettings(string page)
        {
            if (settings != null && settings.IsLoaded) { settings.Activate(); if (page != null) settings.Go(page); return; }
            settings = new SettingsWindow(this) { Owner = this };
            if (page != null) settings.Go(page);
            if (!SnapMode) settings.Show();
        }
        GhRelease pending; public string UpdateText;
        public void CheckForUpdate(bool manual)
        {
            if (Paths.TestMode || SnapMode) return;
            if (manual) UpdateText = "Checking GitHub for a newer Hallow Notes...";
            new Thread(() =>
            {
                var r = Updater.Latest();
                ui.BeginInvoke(new Action(() =>
                {
                    S.LastUpdateCheck = DateTime.Now.ToString("s"); S.Save();
                    if (r == null) { if (manual) UpdateText = "Couldn't reach GitHub - try again later."; }
                    else if (!Updater.IsNewer(r)) { if (manual) UpdateText = "You have the newest version (v" + Program.Version + ")."; }
                    else { pending = r; UpdateText = "Hallow Notes v" + Updater.Ver(r.Version) + " is available."; if (!manual) Msg(UpdateText + " Settings > About installs it."); }
                    if (settings != null && settings.IsLoaded) settings.Go("about");
                }));
            }) { IsBackground = true }.Start();
        }
        public bool HasUpdate { get { return pending != null; } }
        public void InstallUpdate()
        {
            if (pending == null) return;
            if (MessageBox.Show(this, "Install Hallow Notes v" + Updater.Ver(pending.Version) + " now?\n\nIt downloads from GitHub, checks the file, and reopens by itself with your tabs (unsaved ones too).", "Update Hallow Notes", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            BackupNow(true);
            var r = pending; UpdateText = "Updating...";
            new Thread(() => { var err = Updater.Install(r); ui.BeginInvoke(new Action(() => { UpdateText = err ?? "Installing - Hallow Notes reopens by itself."; if (settings != null && settings.IsLoaded) settings.Go("about"); })); }) { IsBackground = true }.Start();
        }

        // ================================================================ the family pipe
        bool OnUi(Action a) { var op = ui.BeginInvoke(a); return op.Wait(TimeSpan.FromSeconds(10)) == DispatcherOperationStatus.Completed; }
        static string Ok(Dictionary<string, object> d) { return "ok " + Family.Json(d); }
        public string Command(string line)
        {
            var l = (line ?? "").Trim(); if (l.Length == 0) return "error no command";
            int sp = l.IndexOf(' '); var cmd = (sp < 0 ? l : l.Substring(0, sp)).ToLowerInvariant(); var arg = sp < 0 ? "" : l.Substring(sp + 1).Trim().Trim('"');
            if (cmd == "ping") return Ok(new Dictionary<string, object> { { "app", "Notes" }, { "version", Program.Version }, { "look", Look.IsLight ? "light" : "dark" } });
            if (cmd == "status") { string json = null; return OnUi(() => json = StatusJson()) && json != null ? "ok " + json : "error busy"; }
            if (cmd == "open")
            {
                string err = null;
                if (!OnUi(() => { if (arg.Length > 0) err = OpenArg(arg); BringToFront(); })) return "error busy";
                return err == null ? "ok" : "error " + Crash.NoPaths(err);
            }
            if (cmd == "menu") { List<object> items = null; return OnUi(() => items = MenuItems()) ? Ok(new Dictionary<string, object> { { "app", "Notes" }, { "items", items } }) : "error busy"; }
            if (cmd == "invoke") { string err = null; if (!OnUi(() => err = Invoke(arg))) return "error busy"; return err == null ? "ok" : "error " + err; }
            if (cmd == "quit") { new Timer(_ => ui.BeginInvoke(new Action(Quit)), null, 300, Timeout.Infinite); return "ok"; }
            return "error unknown command";
        }
        public List<object> MenuItems()
        {
            Func<string, string, Dictionary<string, object>> it = (id, label) => new Dictionary<string, object> { { "id", id }, { "label", label } };
            return new List<object> { it("new-tab", "New tab"), it("open", "Open a file..."), it("find-in-files", "Find in files"), new Dictionary<string, object> { { "id", "-" } }, it("settings", "Settings") };
        }
        public string Invoke(string id)
        {
            switch (id)
            {
                case "new-tab": NewTab(); BringToFront(); return null;
                case "open": BringToFront(); Dispatcher.BeginInvoke(new Action(OpenDialog)); return null;
                case "find-in-files": BringToFront(); ShowFind("files"); return null;
                case "settings": BringToFront(); OpenSettings(null); return null;
            }
            return "unknown item";
        }
        void BringToFront()
        {
            if (SnapMode || Paths.TestMode) return;
            if (WindowState == System.Windows.WindowState.Minimized) WindowState = System.Windows.WindowState.Normal;
            Activate(); Topmost = true; Topmost = false;
            try { Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle); } catch { }
        }

        // ---- status.json: counts and states only - never a file name, folder, path or any text
        public string StatusJson()
        {
            if (Primary != null) return Primary.StatusJson();
            var tabs = AllTabs; var docs = tabs.Where(t => t.Diff == null).ToList();   // v1.5: every window
            return Family.Json(new Dictionary<string, object> {
                { "app", "Notes" }, { "version", Program.Version }, { "updated", Family.Time(DateTime.Now) }, { "running", !exiting },
                { "windows", 1 + Others.Count }, { "tabs", tabs.Count() }, { "unsavedTabs", docs.Count(t => t.Doc.IsDirty) }, { "untitledTabs", docs.Count(t => t.Doc.FilePath == null) },
                { "compareTabs", tabs.Count(t => t.Diff != null) }, { "foldedRanges", docs.Sum(t => t.Doc.Folds.Folded.Count) }, { "largeFiles", docs.Count(t => t.Doc.IsLarge) }, { "splitView", Split },
                { "macroRecording", Macro.Recording }, { "savedMacros", S.Macros.Count }, { "bookmarks", docs.Sum(t => t.Doc.Bookmarks.Count) }, { "userLanguages", Languages.All.Count(l => l.User) }, { "findInFilesRunning", FindInFilesRunning }, { "findIndex", File.Exists(Paths.FindIndex) },
                { "look", Look.IsLight ? "light" : "dark" }, { "lastCrash", Crash.Last().HasValue ? Family.Time(Crash.Last().Value) : null } });
        }
        public void WriteStatus(bool force)
        {
            if (SnapMode) return;
            if (Primary != null) { Primary.WriteStatus(force); return; }
            if (statusSoon == null) { statusSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; statusSoon.Tick += (o, e) => { statusSoon.Stop(); var json = StatusJson(); var key = Regex.Replace(json, "\"updated\":\"[^\"]*\"", ""); if (key == lastStatus) return; lastStatus = key; new Thread(() => Family.WriteStatus(json)) { IsBackground = true }.Start(); }; }
            if (force) lastStatus = null;
            statusSoon.Stop(); statusSoon.Start();
        }
        public void WriteStatusNow(bool running) { var j = StatusJson(); if (!running) j = j.Replace("\"running\":true", "\"running\":false"); Family.WriteStatus(j); }
    }
}
