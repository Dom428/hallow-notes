// Hallow Notes - the editor control: a FrameworkElement that draws only the visible lines (GlyphRuns from the monospace font's glyph
// map, one run per colour), with its own carets, selections, input, wrapping and scrolling. WPF's TextBox / RichTextBox are not used
// (too slow for big files). Several carets are first-class: every edit is applied to every selection, in one undo step.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowNotes
{
    public class Sel
    {
        public int Anchor, Caret; public double WantX = -1;
        public Sel(int a, int c) { Anchor = a; Caret = c; }
        public int Start { get { return Math.Min(Anchor, Caret); } }
        public int End { get { return Math.Max(Anchor, Caret); } }
        public bool Empty { get { return Anchor == Caret; } }
        public Sel Copy() { return new Sel(Anchor, Caret) { WantX = WantX }; }
    }
    public struct Edit
    {
        public int Pos, Len; public string Text; public int CaretOff;   // CaretOff: where the caret ends, from Pos, after the insert (-1 = after the text)
        public Edit(int pos, int len, string text, int caretOff) { Pos = pos; Len = len; Text = text ?? ""; CaretOff = caretOff; }
    }
    public class ViewState { public List<Sel> Sels; public int Top, TopSub; public double H; }

    // the clipboard, behind an interface so tests never touch the real one
    public interface IClip { string GetText(); void SetText(string s); }
    public class RealClip : IClip
    {
        public string GetText() { for (int i = 0; i < 5; i++) { try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { System.Threading.Thread.Sleep(30); } } return null; }
        public void SetText(string s) { if (string.IsNullOrEmpty(s)) return; for (int i = 0; i < 5; i++) { try { Clipboard.SetDataObject(s, true); return; } catch { System.Threading.Thread.Sleep(30); } } }
    }
    public class FakeClip : IClip { public string Text; public string GetText() { return Text; } public void SetText(string s) { Text = s; } }

    public class MacroStep
    {
        public string Text; public Key Key; public ModifierKeys Mods;
        public override string ToString() { return Text != null ? "type " + Text : Mods + "+" + Key; }
    }

    // the colours (dark / light, from the accent)
    public static class EdColors
    {
        public static Brush Bg, Text, Gutter, GutterText, GutterCur, CurLine, Sel, SelBlur, Caret, Ws, Bracket, Find, FindCur, Added, Removed, Changed, Filler, Ruler, Bookmark, ChangedWord, ChangedLine;
        public static Brush Pop, PopBorder, PopShadow, PopSel;   // v1.3: the word list
        public static Brush[] Tok = new Brush[32];
        // the light theme's token colours (v1.4: printing uses them whatever the look)
        public static readonly string[] LightTok = { "#16181C", "#7A3EC8", "#0B6E80", "#2F7D32", "#9A5700", "#7D768C", "#A0306E", "#5A5468", "#2457C5", "#B4232C", "#9A5700", "#B0480E", "#2457C5", "#C04A1E", "#7A3EC8", "#8F5B00", "#2457C5", "#2F7D32", "#5A5468" };
        static Brush F(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
        static Brush F(byte a, Color c) { var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B)); b.Freeze(); return b; }
        public static void Build()
        {
            bool l = Look.IsLight;
            var acc = (Color)ColorConverter.ConvertFromString(Accent.TextHex);
            Bg = F(l ? "#FFFFFF" : "#0F1114"); Text = F(l ? "#16181C" : "#ECEEF1");
            Gutter = F(l ? "#FFFFFF" : "#0F1114"); GutterText = F(l ? "#6B717C" : "#7C838E"); GutterCur = F(l ? "#16181C" : "#C8CCD3");
            CurLine = F(l ? (byte)0x0C : (byte)0x10, l ? Colors.Black : Colors.White);
            Sel = F(l ? (byte)0x45 : (byte)0x55, acc); SelBlur = F(l ? (byte)0x22 : (byte)0x2E, acc);
            Caret = F(Accent.TextHex); Bookmark = F(Accent.TextHex); Ws = F(l ? "#C4C8CE" : "#484C53"); Ruler = F(l ? "#ECEEF0" : "#202327");
            Bracket = F(l ? (byte)0x30 : (byte)0x40, l ? Colors.Black : Colors.White);
            Find = F(l ? "#55F2C14E" : "#55F2C14E"); FindCur = F(l ? "#AAF2C14E" : "#99F2C14E");
            Pop = F(l ? "#FFFFFF" : "#202327"); PopBorder = F(l ? "#DBDEE2" : "#373B42"); PopShadow = F(l ? "#18000000" : "#50000000"); PopSel = F(l ? (byte)0x2E : (byte)0x40, acc);
            Added = F(l ? "#2E1E8E4F" : "#336ED28C"); Removed = F(l ? "#2EC2333F" : "#33E05A64"); Changed = F(l ? "#2E7A5CC0" : "#33A98BE0"); Filler = F(l ? "#EFF1F4" : "#1B1E22");
            ChangedWord = F(l ? "#2E7A5CC0" : "#34A98BE0"); ChangedLine = F(l ? "#7A5CC0" : "#C4ACF2");   // v1.6: on top of Changed; the line under the words
            string[] dark = { "#ECEEF1", "#C69CF4", "#7FD6E8", "#A5D98A", "#F2C46D", "#7C7591", "#E8A0C8", "#B8B2C6", "#82AAFF", "#F28B82", "#F2C46D", "#FFB38A", "#82AAFF", "#FF9E7A", "#C69CF4", "#E6C07B", "#82AAFF", "#A5D98A", "#B8B2C6" };
            string[] light = LightTok;
            var src = l ? light : dark;
            for (int i = 0; i < src.Length; i++) Tok[i] = F(src[i]);
        }
    }

    public class EditorView : FrameworkElement
    {
        public static IClip Board = new RealClip();   // the clipboard (a fake one in tests and snapshots)
        public static Action<MacroStep> Recorder;   // set while a macro records
        public static bool CtrlDNext;                // v1.2: Ctrl+D = next occurrence, Ctrl+Shift+D = duplicate (setting; off = Notepad++'s keys)
        static List<string> lastCopyParts; static string lastCopyJoined;

        Document doc;
        public List<Sel> Sels = new List<Sel> { new Sel(0, 0) };
        readonly DrawingVisual textLayer = new DrawingVisual(), caretLayer = new DrawingVisual(), popupLayer = new DrawingVisual();
        readonly VisualCollection kids;
        readonly DispatcherTimer blink = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(530) };
        GlyphTypeface gt; Typeface tf; double fontSize = 13, cellW = 7, lineH = 17, baseline = 13; string fontName = "";
        public double Zoom = 1;
        int topLine, topSub; double hOff; double widest;
        public bool Wrap, ShowWs, ShowEol, LineNumbers = true, HighlightLine = true, ReadOnly, Overwrite;
        public bool ShowFolds = true;      // v1.5: code folding (the setting; never in compare views, which set LineNo)
        public ScrollBar VBar, HBar;
        public Regex Highlight;            // "mark all" for the find box
        public Func<int, Brush> LineBack;  // diff colours
        public Func<int, string> LineNo;   // diff: real line numbers (null text = no number)
        public Func<int, IList<DiffSpan>> LineWords;   // v1.6, diff: the parts of a line that differ (null = none marked)
        public Func<int, string> LineMark;             // v1.6, diff: + - ~ at the gutter's left edge, so colour isn't the only sign
        public event Action CaretMoved, Scrolled, ZoomRequested, Rendered;
        public event Action<ContextMenuEventArgs> MenuRequested;
        public int ZoomDelta;
        int bracketA = -1, bracketB = -1;
        bool applying, pendingRender;
        readonly List<Row> rows = new List<Row>();
        readonly List<Tok> toks = new List<Tok>();
        int rectAnchorLine = -1, rectAnchorCol; bool rectMode;
        public int RenderCount; public double LastRenderMs;

        class Row { public int Line, Sub, Start, End, LineStart; public string Text; public bool Last; }
        readonly List<KeyValuePair<Rect, int>> foldPills = new List<KeyValuePair<Rect, int>>();   // v1.5: the "..." of folded lines on screen
        public int FoldPillCount { get { return foldPills.Count; } }

        public EditorView()
        {
            kids = new VisualCollection(this) { textLayer, caretLayer, popupLayer };
            Focusable = true; FocusVisualStyle = null; ClipToBounds = true; Cursor = Cursors.IBeam;
            KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
            KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.None);
            InputMethod.SetIsInputMethodEnabled(this, true);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            RenderOptions.SetClearTypeHint(textLayer, ClearTypeHint.Enabled);
            blink.Tick += (s, e) => { caretLayer.Opacity = caretLayer.Opacity > 0 ? 0 : 1; };
            SetFont("", 13);
            SizeChanged += (s, e) => Invalidate();
            IsKeyboardFocusedChanged += (s, e) => { if (IsKeyboardFocused) { caretLayer.Opacity = 1; blink.Start(); } else { blink.Stop(); caretLayer.Opacity = 0; suggest = null; } Invalidate(); };
            Unloaded += (s, e) => blink.Stop();
            Loaded += (s, e) => { if (IsKeyboardFocused) blink.Start(); };
            Document = new Document();
        }
        protected override int VisualChildrenCount { get { return kids.Count; } }
        protected override Visual GetVisualChild(int i) { return kids[i]; }

        // ---- font
        public static string DefaultFont()
        {
            foreach (var f in Fonts.SystemFontFamilies) if (f.Source == "Cascadia Mono") return "Cascadia Mono";
            return "Consolas";
        }
        public void SetFont(string family, double size)
        {
            fontName = string.IsNullOrEmpty(family) ? DefaultFont() : family;
            fontSize = Math.Max(5, Math.Min(72, size * Zoom));
            tf = new Typeface(new FontFamily(fontName), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            if (!tf.TryGetGlyphTypeface(out gt)) { tf = new Typeface("Consolas"); tf.TryGetGlyphTypeface(out gt); }
            ushort g; gt.CharacterToGlyphMap.TryGetValue('M', out g);
            cellW = gt.AdvanceWidths[g] * fontSize;
            lineH = Math.Ceiling(gt.Height * fontSize * 1.18);
            baseline = Math.Round(gt.Baseline * fontSize + (lineH - gt.Height * fontSize) / 2);
            Invalidate();
        }
        public double CellWidth { get { return cellW; } }
        public double LineHeight { get { return lineH; } }
        public double FontPx { get { return fontSize; } }

        // ---- the document
        public Document Document
        {
            get { return doc; }
            set
            {
                if (doc != null) { doc.Changed -= OnDocChanged; doc.Folds.Changed -= OnFoldsChanged; }
                doc = value ?? new Document();
                doc.Changed += OnDocChanged; doc.Folds.Changed += OnFoldsChanged;
                Sels = new List<Sel> { new Sel(0, 0) }; topLine = topSub = 0; hOff = 0; widest = 0; rectMode = false; suggest = null;
                Invalidate(); FireCaret();
            }
        }
        public void Detach() { if (doc != null) { doc.Changed -= OnDocChanged; doc.Folds.Changed -= OnFoldsChanged; } }
        public ViewState SaveState() { return new ViewState { Sels = Sels.Select(s => s.Copy()).ToList(), Top = topLine, TopSub = topSub, H = hOff }; }
        public void LoadState(ViewState v)
        {
            if (v == null) return;
            Sels = v.Sels.Select(s => s.Copy()).ToList(); Clamp();
            topLine = Math.Min(v.Top, doc.Text.LineCount - 1); topSub = v.TopSub; hOff = v.H; Invalidate(); FireCaret();
        }
        void OnDocChanged(ChangeInfo c)
        {
            if (!applying)
            {
                // an edit from somewhere else (the other split pane, undo, reload, replace all): carets follow the text
                foreach (var s in Sels) { s.Anchor = MapThrough(s.Anchor, c); s.Caret = MapThrough(s.Caret, c); }
                Clamp(); suggest = null;
            }
            if (topLine >= doc.Text.LineCount) { topLine = Math.Max(0, doc.Text.LineCount - 1); topSub = 0; }
            Invalidate();
        }
        static int MapThrough(int p, ChangeInfo c)
        {
            if (p <= c.Pos) return p;
            if (p < c.Pos + c.RemovedLen) return c.Pos + c.InsertedLen;
            return p - c.RemovedLen + c.InsertedLen;
        }
        void Clamp()
        {
            int len = doc.Text.Length;
            foreach (var s in Sels) { s.Anchor = Math.Max(0, Math.Min(len, s.Anchor)); s.Caret = Math.Max(0, Math.Min(len, s.Caret)); }
            if (Sels.Count == 0) Sels.Add(new Sel(0, 0));
        }
        public Sel Primary { get { return Sels[Sels.Count - 1]; } }
        public int Caret { get { return Primary.Caret; } }
        public int CaretLine { get { return doc.Text.LineOf(Caret); } }
        public int CaretCol { get { int ls = doc.Text.LineStart(CaretLine); return Caret - ls; } }
        public int TopLine { get { return topLine; } }

        // ---- v1.5: code folding. Every walk over lines goes through Map (logical line <-> screen line)
        public bool FoldOn { get { return ShowFolds && LineNo == null && doc.Folds.Enabled; } }
        LineMap idMap;
        public LineMap Map
        {
            get
            {
                if (FoldOn) return doc.Folds.Map;
                if (idMap == null || idMap.LineCount != Math.Max(1, doc.Text.LineCount)) idMap = LineMap.Identity(doc.Text.LineCount);
                return idMap;
            }
        }
        public int TopVisible { get { return Map.ToVisible(topLine); } }
        public void ScrollToVisible(int visible) { ScrollToLine(Map.ToLine(Math.Max(0, visible)), 0); }
        // scrolls so the line is a third of the way down (go to line, find, bookmarks)
        public void ShowLine(int line) { ScrollToVisible(Map.ToVisible(Math.Max(0, Math.Min(doc.Text.LineCount - 1, line))) - VisibleRows / 3); }
        void OnFoldsChanged()
        {
            // a caret that a fold now hides goes to the end of the fold's header line
            if (FoldOn)
            {
                var m = Map; bool moved = false;
                foreach (var s in Sels)
                {
                    int ln = doc.Text.LineOf(s.Caret); if (!m.IsHidden(ln)) continue;
                    int p = doc.Text.LineEnd(m.Shown(ln)); s.Caret = p; s.WantX = -1;
                    if (m.IsHidden(doc.Text.LineOf(s.Anchor)) || s.Anchor > p) s.Anchor = p;
                    moved = true;
                }
                if (moved) { Normalize(); FindBracket(); FireCaret(); }
                if (m.IsHidden(topLine)) { topLine = m.Shown(topLine); topSub = 0; }
            }
            Invalidate(); var h = Scrolled; if (h != null) h();
        }
        public bool ToggleFold(int line) { return FoldOn && doc.Folds.Toggle(line); }
        // Ctrl+Alt+F: the innermost open range around the caret; again folds the next one out
        public bool FoldCurrent()
        {
            if (!FoldOn) return false;
            int ln = CaretLine; FoldRange? best = null;
            foreach (var r in doc.Folds.All()) if (r.Header <= ln && ln <= r.End && !doc.Folds.IsFolded(r.Header) && (best == null || r.Header > best.Value.Header)) best = r;
            if (best == null) return false;
            return doc.Folds.Fold(best.Value.Header);
        }
        // Ctrl+Alt+Shift+F: the fold on the caret's line
        public bool UnfoldCurrent() { return FoldOn && doc.Folds.Unfold(CaretLine); }
        public int FoldAll() { return FoldOn ? doc.Folds.FoldAll() : 0; }
        public int UnfoldAll() { return FoldOn ? doc.Folds.UnfoldAll() : 0; }
        public int FoldLevel(int level, bool fold) { return FoldOn ? doc.Folds.FoldLevel(level, fold) : 0; }
        // a position a fold hides, moved to the nearest visible place in the direction of travel (Left / Right / word moves)
        int SkipHidden(int np, int from)
        {
            if (!FoldOn) return np;
            var m = Map; int ln = doc.Text.LineOf(np); if (!m.IsHidden(ln)) return np;
            int hdr = m.Shown(ln);
            if (np > from) { int nl = m.NextVisible(hdr); return nl >= 0 ? doc.Text.LineStart(nl) : doc.Text.LineEnd(hdr); }
            return doc.Text.LineEnd(hdr);
        }
        // the end of a line, or of the fold it heads when that's folded (selecting a folded line takes the whole block)
        int LineEndBlock(int line) { return doc.Text.LineEndFull(FoldOn ? Map.BlockEnd(line) : line); }

        // ---- carets and selections
        public object SelSnapshot() { return Sels.Select(s => new[] { s.Anchor, s.Caret }).ToArray(); }
        void RestoreSel(object o)
        {
            var a = o as int[][]; if (a == null) return;
            Sels = a.Select(p => new Sel(p[0], p[1])).ToList(); Clamp(); Normalize();
        }
        // sorted by position, overlapping ones merged; the primary stays last
        void Normalize()
        {
            if (Sels.Count <= 1) return;
            var prim = Primary;
            var sorted = Sels.OrderBy(s => s.Start).ToList();
            var res = new List<Sel>();
            foreach (var s in sorted)
            {
                var last = res.Count > 0 ? res[res.Count - 1] : null;
                if (last != null && (s.Start < last.End || (s.Start == last.End && (s.Empty || last.Empty) && s.Start == last.Start) || (s.Empty && last.Empty && s.Caret == last.Caret)))
                {
                    int st = Math.Min(last.Start, s.Start), en = Math.Max(last.End, s.End);
                    bool fwd = last.Caret >= last.Anchor;
                    last.Anchor = fwd ? st : en; last.Caret = fwd ? en : st;
                    if (s == prim) prim = last;
                    continue;
                }
                res.Add(s);
            }
            res.Remove(prim); res.Add(prim);
            Sels = res;
        }
        List<Sel> Ordered() { return Sels.OrderBy(s => s.Start).ToList(); }
        public void SetCaret(int pos) { pos = Math.Max(0, Math.Min(doc.Text.Length, pos)); Sels = new List<Sel> { new Sel(pos, pos) }; rectMode = false; AfterMove(true); }
        public void Select(int anchor, int caret) { Sels = new List<Sel> { new Sel(anchor, caret) }; Clamp(); rectMode = false; AfterMove(true); }
        public void AddCaret(int pos) { Sels.Add(new Sel(pos, pos)); Clamp(); Normalize(); AfterMove(true); }
        public void AddSelection(int anchor, int caret) { Sels.Add(new Sel(anchor, caret)); Clamp(); Normalize(); AfterMove(true); }
        public void SelectAll() { Select(0, doc.Text.Length); }
        // v1.5: what a click in the line-number gutter selects (a folded line takes its hidden lines with it)
        public void SelectLines(int from, int to) { Select(doc.Text.LineStart(from), LineEndBlock(Math.Max(from, to))); }
        public string SelectedText
        {
            get { return string.Join(doc.EolText, Ordered().Where(s => !s.Empty).Select(s => doc.Text.GetText(s.Start, s.End - s.Start))); }
        }
        void AfterMove(bool scroll)
        {
            doc.Seal(); suggest = null;
            FindBracket();
            if (scroll) EnsureVisible(Caret);
            caretLayer.Opacity = 1; blink.Stop(); if (IsKeyboardFocused) blink.Start();
            Invalidate(); FireCaret();
        }
        void FireCaret() { var h = CaretMoved; if (h != null) h(); }

        // column (box) selection: one selection per line from (line1, col1) to (line2, col2), cells counted with tabs
        public void ColumnSelect(int line1, int col1, int line2, int col2)
        {
            rectMode = true; rectAnchorLine = line1; rectAnchorCol = col1;
            var list = new List<Sel>();
            int a = Math.Min(line1, line2), b = Math.Max(line1, line2);
            var map = Map;
            for (int ln = a; ln <= b; ln++)
            {
                if (map.IsHidden(ln) && ln != line1 && ln != line2) continue;   // v1.5: not inside folded lines
                var t = doc.Text.LineText(ln); int ls = doc.Text.LineStart(ln);
                list.Add(new Sel(ls + IdxAtCell(t, 0, col1), ls + IdxAtCell(t, 0, col2)));
            }
            if (line2 < line1) list.Reverse();
            Sels = list; AfterMove(false); EnsureVisible(Caret);
        }

        // ---- cells: tabs to the next stop, CJK and emoji two cells wide
        static bool IsWide(char c) { return (c >= 0x1100 && c <= 0x115F) || (c >= 0x2E80 && c <= 0xA4CF) || (c >= 0xAC00 && c <= 0xD7A3) || (c >= 0xF900 && c <= 0xFAFF) || (c >= 0xFE30 && c <= 0xFE4F) || (c >= 0xFF00 && c <= 0xFF60) || (c >= 0xFFE0 && c <= 0xFFE6); }
        int CellW(char c, int col)
        {
            if (c == '\t') return doc.TabSize - (col % doc.TabSize);
            if (char.IsLowSurrogate(c)) return 0;
            if (char.IsHighSurrogate(c) || IsWide(c)) return 2;
            return 1;
        }
        int Cells(string t, int from, int to)
        {
            int col = 0; to = Math.Min(to, t.Length);
            for (int i = from; i < to; i++) col += CellW(t[i], col);
            return col;
        }
        int IdxAtCell(string t, int from, int cell)
        {
            int col = 0, i = from;
            while (i < t.Length)
            {
                int w = CellW(t[i], col);
                if (col + w / 2.0 > cell && w > 0) break;
                if (col >= cell) break;
                col += w; i++;
            }
            if (i < t.Length && char.IsLowSurrogate(t[i])) i++;
            return i;
        }
        public int ColumnCells(int pos) { int ln = doc.Text.LineOf(pos); int ls = doc.Text.LineStart(ln); return Cells(LineTextCapped(ln), 0, pos - ls); }
        const int MaxLineChars = 1000000;   // a single line past this is shown cut (editing still works)
        string LineTextCapped(int ln)
        {
            int s = doc.Text.LineStart(ln), e = doc.Text.LineEnd(ln);
            return doc.Text.GetText(s, Math.Min(e - s, MaxLineChars));
        }

        // ---- wrapping
        double TextLeft { get { return GutterWidth + 6; } }
        double TextWidth { get { return Math.Max(cellW * 4, ActualWidth - TextLeft - 4); } }
        public double GutterWidth { get { return NumbersWidth + FoldWidth; } }
        double NumbersWidth
        {
            get
            {
                if (!LineNumbers) return 8;
                int digits = Math.Max(3, (doc.Text.LineCount).ToString(CultureInfo.InvariantCulture).Length);
                return Math.Ceiling((digits + 2) * cellW);
            }
        }
        // v1.5: the fold markers' column, right of the line numbers
        double FoldWidth { get { return FoldOn ? Math.Ceiling(Math.Max(12, cellW * 1.8)) : 0; } }
        int WrapCols { get { return Math.Max(8, (int)(TextWidth / cellW) - 1); } }
        bool Wrapping { get { return Wrap && !doc.IsLarge; } }
        public List<int> WrapStarts(string t)
        {
            var res = new List<int> { 0 };
            if (!Wrapping || t.Length == 0) return res;
            int cols = WrapCols, start = 0, col = 0, brk = -1;
            for (int i = 0; i < t.Length; i++)
            {
                int w = CellW(t[i], col);
                if (col + w > cols && i > start)
                {
                    int b = brk > start ? brk : i;
                    if (char.IsLowSurrogate(t[b])) b--;
                    res.Add(b); start = b; col = 0; brk = -1; i = b - 1; continue;
                }
                col += w;
                if (t[i] == ' ' || t[i] == '\t' || t[i] == '-' || t[i] == ',' ) brk = i + 1;
            }
            return res;
        }
        int SubCount(int line) { return Wrapping ? WrapStarts(LineTextCapped(line)).Count : 1; }

        // ---- scrolling
        public int VisibleRows { get { return Math.Max(1, (int)(ActualHeight / lineH)); } }
        public void ScrollToLine(int line, int sub)
        {
            topLine = Math.Max(0, Math.Min(doc.Text.LineCount - 1, line)); topSub = Math.Max(0, sub);
            int shown = Map.Shown(topLine); if (shown != topLine) { topLine = shown; topSub = 0; }   // v1.5: never a folded line
            if (topSub > 0 && topSub >= SubCount(topLine)) topSub = 0;
            Invalidate(); var h = Scrolled; if (h != null) h();
        }
        public void ScrollRows(int n)
        {
            var m = Map;
            if (!Wrapping) { ScrollToLine(m.ToLine(m.ToVisible(topLine) + n), 0); return; }
            int line = topLine, sub = topSub;
            while (n > 0) { int c = SubCount(line); if (sub + 1 < c) sub++; else { int nl = m.NextVisible(line); if (nl < 0) break; line = nl; sub = 0; } n--; }
            while (n < 0) { if (sub > 0) sub--; else { int pl = m.PrevVisible(line); if (pl < 0) break; line = pl; sub = SubCount(line) - 1; } n++; }
            ScrollToLine(line, sub);
        }
        public double HOffset { get { return hOff; } set { hOff = Math.Max(0, value); Invalidate(); } }
        public void EnsureVisible(int pos)
        {
            // v1.5: a place inside folded lines opens those folds first (go to line, find, bookmarks, undo...)
            if (FoldOn) doc.Folds.Reveal(doc.Text.LineOf(pos));
            var m = Map;
            if (ActualHeight <= 0) { topLine = m.ToLine(Math.Max(0, m.ToVisible(doc.Text.LineOf(pos)) - 3)); topSub = 0; return; }
            int ln = doc.Text.LineOf(pos); int ls = doc.Text.LineStart(ln);
            var t = LineTextCapped(ln); var ws = WrapStarts(t);
            int sub = 0; for (int k = 1; k < ws.Count; k++) if (pos - ls >= ws[k]) sub = k;
            int vis = VisibleRows;
            if (m.IsHidden(topLine)) { topLine = m.Shown(topLine); topSub = 0; }
            if (ln < topLine || (ln == topLine && sub < topSub)) { topLine = ln; topSub = sub; }
            else
            {
                // rows from the top to the caret's row
                int count = 0, line = topLine, s = topSub; bool found = false;
                while (count < vis + 2)
                {
                    if (line == ln && s == sub) { found = true; break; }
                    int c = line == ln ? ws.Count : SubCount(line);
                    if (s + 1 < c) s++; else { line = m.NextVisible(line); s = 0; if (line < 0) break; }
                    count++;
                }
                if (!found || count >= vis - 1)
                {
                    // put it on the last fully visible row
                    line = ln; s = sub; int back = Math.Max(0, vis - 2);
                    while (back > 0) { if (s > 0) s--; else { int pl = m.PrevVisible(line); if (pl < 0) break; line = pl; s = SubCount(line) - 1; } back--; }
                    topLine = line; topSub = s;
                }
            }
            if (!Wrapping)
            {
                double x = Cells(t, 0, pos - ls) * cellW;
                if (x < hOff) hOff = Math.Max(0, x - cellW * 8);
                else if (x > hOff + TextWidth - cellW * 2) hOff = x - TextWidth + cellW * 8;
            }
            else hOff = 0;
            Invalidate(); var h = Scrolled; if (h != null) h();
        }

        // ---- rendering
        public void Invalidate()
        {
            if (pendingRender) return;
            pendingRender = true;
            Dispatcher.BeginInvoke(new Action(() => { if (pendingRender) RenderNow(); }), DispatcherPriority.Render);
        }
        void UpdateBars()
        {
            if (VBar != null)
            {
                var m = Map; int vc = m.VisibleCount;   // v1.5: screen lines (folded ones don't count)
                int max = Math.Max(0, vc - 1);
                VBar.Minimum = 0; VBar.Maximum = max; VBar.ViewportSize = VisibleRows; VBar.LargeChange = Math.Max(1, VisibleRows - 1); VBar.SmallChange = 1;
                VBar.Value = m.ToVisible(topLine);
                VBar.Visibility = vc > VisibleRows - 1 || topLine > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            if (HBar != null)
            {
                double over = widest - TextWidth + cellW * 4;
                bool show = !Wrapping && (over > 0 || hOff > 0);
                HBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                if (show) { HBar.Minimum = 0; HBar.Maximum = Math.Max(hOff, over); HBar.ViewportSize = TextWidth; HBar.LargeChange = TextWidth * 0.8; HBar.SmallChange = cellW * 4; HBar.Value = hOff; }
            }
        }

        GlyphRun Run(List<ushort> glyphs, List<double> adv, double x, double y, float ppd)
        {
            return new GlyphRun(gt, 0, false, fontSize, ppd, glyphs.ToArray(), new Point(x, y), adv.ToArray(), null, null, null, null, null, null);
        }

        public void RenderNow()
        {
            pendingRender = false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (EdColors.Bg == null) EdColors.Build();
            double W = ActualWidth, H = ActualHeight;
            if (double.IsNaN(W) || W <= 0) W = Width > 0 ? Width : 800;
            if (double.IsNaN(H) || H <= 0) H = Height > 0 ? Height : 600;
            float ppd = 1f; try { ppd = (float)VisualTreeHelper.GetDpi(this).PixelsPerDip; } catch { }
            BuildRows(H);
            double gw = GutterWidth, left = gw + 6;
            int caretLine = CaretLine;
            var ordered = Ordered();
            using (var dc = textLayer.RenderOpen())
            {
                dc.DrawRectangle(EdColors.Bg, null, new Rect(0, 0, W, H));
                dc.PushClip(new RectangleGeometry(new Rect(gw, 0, Math.Max(0, W - gw), H)));
                for (int r = 0; r < rows.Count; r++)
                {
                    var row = rows[r]; double y = r * lineH;
                    if (LineBack != null) { var lb = LineBack(row.Line); if (lb != null) dc.DrawRectangle(lb, null, new Rect(gw, y, W - gw, lineH)); }
                    if (LineWords != null)
                    {
                        // v1.6: the words that differ - a stronger tint and a line under them
                        var ws = LineWords(row.Line); int at = row.Start; double cx = left - hOff; int col = 0;
                        if (ws != null)
                            foreach (var sp in ws)
                            {
                                int a = Math.Max(sp.Start, row.Start), b = Math.Min(sp.End, row.End); if (b <= a) continue;
                                while (at < a) col += CellW(row.Text[at++], col);
                                double x1 = cx + col * cellW; if (x1 > W) break;
                                while (at < b) col += CellW(row.Text[at++], col);
                                double x2 = cx + col * cellW; if (x2 < gw) continue;
                                dc.DrawRectangle(EdColors.ChangedWord, null, new Rect(x1, y, x2 - x1, lineH));
                                dc.DrawRectangle(EdColors.ChangedLine, null, new Rect(x1, y + lineH - 2, x2 - x1, 2));
                            }
                    }
                    if (HighlightLine && row.Line == caretLine && Sels.Count == 1 && Primary.Empty && LineBack == null) dc.DrawRectangle(EdColors.CurLine, null, new Rect(gw, y, W - gw, lineH));
                    // selections
                    int rs = row.LineStart + row.Start, re = row.LineStart + row.End;
                    foreach (var s in ordered)
                    {
                        if (s.Empty || s.End < rs || s.Start > re) continue;
                        int a = Math.Max(s.Start, rs), b = Math.Min(s.End, re);
                        double x1 = left + Cells(row.Text, row.Start, a - row.LineStart) * cellW - hOff;
                        double x2 = left + Cells(row.Text, row.Start, b - row.LineStart) * cellW - hOff;
                        if (row.Last && s.End > re) x2 += cellW * 0.6;   // the line break is selected too
                        if (x2 > x1) dc.DrawRectangle(IsKeyboardFocusWithin || Snap.On ? EdColors.Sel : EdColors.SelBlur, null, new Rect(x1, y, x2 - x1, lineH));
                    }
                    // find matches
                    if (Highlight != null && row.Text.Length > 0)
                    {
                        try
                        {
                            foreach (Match m in Highlight.Matches(row.Text))
                            {
                                if (m.Length == 0) break;
                                if (m.Index + m.Length <= row.Start || m.Index >= row.End) continue;
                                int a = Math.Max(m.Index, row.Start), b = Math.Min(m.Index + m.Length, row.End);
                                double x1 = left + Cells(row.Text, row.Start, a) * cellW - hOff, x2 = left + Cells(row.Text, row.Start, b) * cellW - hOff;
                                bool cur = Primary.Start == row.LineStart + m.Index && Primary.End == row.LineStart + m.Index + m.Length;
                                dc.DrawRectangle(cur ? EdColors.FindCur : EdColors.Find, null, new Rect(x1, y + 1, x2 - x1, lineH - 2));
                            }
                        }
                        catch { }
                    }
                    // the matching bracket
                    foreach (var bp in new[] { bracketA, bracketB })
                        if (bp >= rs && bp < re)
                        {
                            double x = left + Cells(row.Text, row.Start, bp - row.LineStart) * cellW - hOff;
                            dc.DrawRectangle(EdColors.Bracket, new Pen(EdColors.GutterText, 1), new Rect(x + 0.5, y + 1.5, cellW - 1, lineH - 3));
                        }
                    DrawText(dc, row, y, left, W, ppd);
                }
                dc.Pop();
                // gutter
                dc.DrawRectangle(EdColors.Gutter, null, new Rect(0, 0, gw, H));
                double nw = NumbersWidth;
                if (LineNumbers)
                    for (int r = 0; r < rows.Count; r++)
                    {
                        var row = rows[r]; if (row.Sub != 0) continue;
                        string num = LineNo != null ? LineNo(row.Line) : (row.Line + 1).ToString(CultureInfo.InvariantCulture);
                        if (string.IsNullOrEmpty(num)) continue;
                        double x = nw - cellW * (num.Length + 1);
                        DrawPlain(dc, num, x, r * lineH + baseline, row.Line == caretLine && LineNo == null ? EdColors.GutterCur : EdColors.GutterText, ppd);
                    }
                if (LineMark != null)
                    for (int r = 0; r < rows.Count; r++)
                    {
                        var mk = rows[r].Sub == 0 ? LineMark(rows[r].Line) : null;
                        if (mk != null) DrawPlain(dc, mk, Math.Round(cellW * 0.4), r * lineH + baseline, EdColors.GutterCur, ppd);
                    }
                // v1.2: bookmarks - a small accent pill at the gutter's left edge
                if (doc.Bookmarks.Count > 0 && LineNo == null)
                    for (int r = 0; r < rows.Count; r++)
                        if (rows[r].Sub == 0 && doc.HasBookmark(rows[r].Line))
                            dc.DrawRoundedRectangle(EdColors.Bookmark, null, new Rect(2, r * lineH + 2, 4, Math.Max(4, lineH - 4)), 2, 2);
                // v1.5: fold markers - a quiet chevron (down = open, right = folded) on every line that starts a fold
                if (FoldOn)
                {
                    double fw = FoldWidth, cx = Math.Round(nw + fw / 2 - 1) + 0.5, a = Math.Max(2.5, Math.Min(4, lineH * 0.2));
                    var open = new Pen(EdColors.GutterText, 1.3); var shut = new Pen(EdColors.GutterCur, 1.5);
                    open.Freeze(); shut.Freeze();
                    for (int r = 0; r < rows.Count; r++)
                    {
                        var row = rows[r]; if (row.Sub != 0 || !doc.Folds.IsHeader(row.Line)) continue;
                        double cy = Math.Round(r * lineH + lineH / 2) + 0.5;
                        var g = new StreamGeometry();
                        using (var ctx = g.Open())
                        {
                            if (doc.Folds.IsFolded(row.Line)) { ctx.BeginFigure(new Point(cx - a / 2, cy - a), false, false); ctx.LineTo(new Point(cx + a / 2, cy), true, true); ctx.LineTo(new Point(cx - a / 2, cy + a), true, true); }
                            else { ctx.BeginFigure(new Point(cx - a, cy - a / 2), false, false); ctx.LineTo(new Point(cx, cy + a / 2), true, true); ctx.LineTo(new Point(cx + a, cy - a / 2), true, true); }
                        }
                        g.Freeze();
                        dc.DrawGeometry(null, doc.Folds.IsFolded(row.Line) ? shut : open, g);
                    }
                }
            }
            RenderCarets();
            RenderPopup();
            UpdateBars();
            RenderCount++; LastRenderMs = sw.Elapsed.TotalMilliseconds;
            var rh = Rendered; if (rh != null) rh();
        }

        void BuildRows(double H)
        {
            rows.Clear(); foldPills.Clear();
            int need = (int)Math.Ceiling(H / lineH) + 1;
            var m = Map;
            if (m.IsHidden(topLine)) { topLine = m.Shown(topLine); topSub = 0; }
            int line = topLine, sub = topSub, lc = doc.Text.LineCount;
            while (rows.Count < need && line >= 0 && line < lc)
            {
                var t = LineTextCapped(line); int ls = doc.Text.LineStart(line);
                var ws = WrapStarts(t);
                for (int k = sub; k < ws.Count && rows.Count < need; k++)
                {
                    int st = ws[k], en = k + 1 < ws.Count ? ws[k + 1] : t.Length;
                    rows.Add(new Row { Line = line, Sub = k, Start = st, End = en, LineStart = ls, Text = t, Last = k == ws.Count - 1 });
                }
                line = m.NextVisible(line); sub = 0;
            }
            foreach (var r in rows) { double w = Cells(r.Text, r.Start, r.End) * cellW; if (w > widest) widest = w; }
        }

        void DrawPlain(DrawingContext dc, string s, double x, double baselineY, Brush b, float ppd)
        {
            var g = new List<ushort>(); var a = new List<double>();
            foreach (var ch in s) { ushort gi; gt.CharacterToGlyphMap.TryGetValue(ch, out gi); g.Add(gi); a.Add(cellW); }
            if (g.Count > 0) dc.DrawGlyphRun(b, Run(g, a, x, baselineY, ppd));
        }

        byte[] kindBuf = new byte[256];
        void DrawText(DrawingContext dc, Row row, double y, double left, double W, float ppd)
        {
            var t = row.Text;
            int n = t.Length;
            if (kindBuf.Length < n + 1) kindBuf = new byte[Math.Max(n + 1, kindBuf.Length * 2)];
            Array.Clear(kindBuf, 0, n + 1);
            if (doc.Highlight)
            {
                doc.Lex.Tokens(row.Line, t, toks);
                foreach (var tk in toks) for (int i = tk.Start; i < tk.Start + tk.Len && i < n; i++) kindBuf[i] = (byte)tk.Kind;
            }
            // v1.6: a comment's quiet grey is too faint on the marked words of a compare: those letters use the operators' colour
            var marked = LineWords != null ? LineWords(row.Line) : null;
            if (marked != null) foreach (var sp in marked) for (int i = sp.Start; i < sp.End && i < n; i++) if (kindBuf[i] == (byte)TK.Comment) kindBuf[i] = (byte)TK.Operator;
            var glyphs = new List<ushort>(128); var adv = new List<double>(128);
            int col = 0; double runX = 0; int runKind = -1;
            double baseY = y + baseline;
            double minX = hOff - cellW * 2, maxX = hOff + W;
            Action flush = () =>
            {
                if (glyphs.Count > 0) { dc.DrawGlyphRun(EdColors.Tok[runKind < 0 ? 0 : runKind] ?? EdColors.Text, Run(glyphs, adv, left + runX - hOff, baseY, ppd)); glyphs.Clear(); adv.Clear(); }
            };
            for (int i = row.Start; i < row.End; i++)
            {
                char c = t[i]; int w = CellW(c, col); double x = col * cellW;
                if (x > maxX) break;
                bool visible = x + w * cellW >= minX;
                if (c == '\t' || c == ' ')
                {
                    if (ShowWs && visible)
                    {
                        flush(); runKind = -1;
                        double cx = left + x - hOff;
                        if (c == ' ') dc.DrawEllipse(EdColors.Ws, null, new Point(cx + cellW / 2, y + lineH / 2), 1.2, 1.2);
                        else { var p = new Pen(EdColors.Ws, 1); double my = y + lineH / 2; dc.DrawLine(p, new Point(cx + 2, my), new Point(cx + w * cellW - 3, my)); dc.DrawLine(p, new Point(cx + w * cellW - 6, my - 3), new Point(cx + w * cellW - 3, my)); dc.DrawLine(p, new Point(cx + w * cellW - 6, my + 3), new Point(cx + w * cellW - 3, my)); }
                    }
                    else if (c == '\t') { flush(); runKind = -1; }
                    else if (visible) { ushort sg; if (gt.CharacterToGlyphMap.TryGetValue(' ', out sg)) { if (glyphs.Count == 0) runX = x; glyphs.Add(sg); adv.Add(cellW); } }
                    col += w; continue;
                }
                if (!visible) { col += w; continue; }
                int kind = kindBuf[i];
                ushort gi;
                bool mapped = w == 1 && c >= ' ' && gt.CharacterToGlyphMap.TryGetValue(c, out gi);
                if (!mapped)
                {
                    flush(); runKind = -1;
                    if (w > 0)
                    {
                        string s = char.IsHighSurrogate(c) && i + 1 < n ? t.Substring(i, 2) : c < ' ' ? ((char)(0x2400 + c)).ToString() : c.ToString();
                        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, fontSize * (c < ' ' ? 0.8 : 1), c < ' ' ? EdColors.Ws : EdColors.Tok[kind] ?? EdColors.Text, ppd);
                        double ox = Math.Max(0, (w * cellW - ft.Width) / 2);
                        dc.DrawText(ft, new Point(left + x - hOff + ox, y + (lineH - ft.Height) / 2));
                    }
                    col += w; continue;
                }
                gt.CharacterToGlyphMap.TryGetValue(c, out gi);
                if (kind != runKind) { flush(); runKind = kind; }
                if (glyphs.Count == 0) runX = x;
                glyphs.Add(gi); adv.Add(cellW);
                col += w;
            }
            flush();
            // v1.5: a folded line ends with a quiet "..." (a click opens it)
            if (row.Last && FoldOn && doc.Folds.IsFolded(row.Line) && Map.IsHidden(row.Line + 1))
            {
                double x = left + Cells(t, row.Start, row.End) * cellW - hOff + Math.Round(cellW * 0.8);
                var ft = new FormattedText("...", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, fontSize * 0.9, EdColors.GutterCur, ppd);
                var pill = new Rect(Math.Round(x) + 0.5, Math.Round(y + 2) + 0.5, Math.Ceiling(ft.WidthIncludingTrailingWhitespace + cellW), lineH - 5);
                dc.DrawRoundedRectangle(EdColors.Ruler, new Pen(EdColors.Ws, 1), pill, 4, 4);
                dc.DrawText(ft, new Point(pill.X + (pill.Width - ft.WidthIncludingTrailingWhitespace) / 2, y + (lineH - ft.Height) / 2 - 1));
                foldPills.Add(new KeyValuePair<Rect, int>(pill, row.Line));
                return;   // no line-end mark on a folded line (the end shown is the fold's)
            }
            if (ShowEol && row.Last && row.Line < doc.Text.LineCount - 1)
            {
                int le = row.LineStart + t.Length;
                string mark = doc.CrOnly ? "CR" : doc.Text.CharAt(le) == '\r' ? "CRLF" : "LF";
                double x = left + col * cellW - hOff + 3;
                var ft = new FormattedText(mark, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), fontSize * 0.62, EdColors.Ws, ppd);
                dc.DrawRoundedRectangle(null, new Pen(EdColors.Ws, 1), new Rect(x, y + 3, ft.Width + 6, lineH - 6), 2, 2);
                dc.DrawText(ft, new Point(x + 3, y + (lineH - ft.Height) / 2));
            }
        }

        void RenderCarets()
        {
            using (var dc = caretLayer.RenderOpen())
            {
                if (ReadOnly && !IsKeyboardFocused) return;
                double left = TextLeft;
                dc.PushClip(new RectangleGeometry(new Rect(GutterWidth, 0, Math.Max(0, ActualWidth - GutterWidth), Math.Max(0, ActualHeight))));
                foreach (var s in Sels)
                {
                    Point p; if (!PosToPoint(s.Caret, out p)) continue;
                    if (Overwrite) dc.DrawRectangle(EdColors.Caret, null, new Rect(p.X, p.Y + lineH - 3, cellW, 2));
                    else dc.DrawRectangle(EdColors.Caret, null, new Rect(Math.Round(p.X) - 1, p.Y + 1, 2, lineH - 2));
                }
                dc.Pop();
            }
        }

        // where a position is drawn (top-left of its cell); false = not on screen
        public bool PosToPoint(int pos, out Point p)
        {
            p = new Point();
            int ln = doc.Text.LineOf(pos);
            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r]; if (row.Line != ln) continue;
                int off = pos - row.LineStart;
                if (off < row.Start || (off > row.End) || (off == row.End && !row.Last)) continue;
                p = new Point(TextLeft + Cells(row.Text, row.Start, off) * cellW - hOff, r * lineH);
                return true;
            }
            return false;
        }
        // the position at a point (clamped to the text)
        public int PointToPos(Point pt) { int ln, col; return PointToPos(pt, out ln, out col); }
        public int PointToPos(Point pt, out int line, out int cell)
        {
            if (rows.Count == 0) BuildRows(Math.Max(ActualHeight, lineH));
            int r = (int)Math.Floor(pt.Y / lineH);
            cell = (int)Math.Round((pt.X - TextLeft + hOff) / cellW); if (cell < 0) cell = 0;
            if (rows.Count == 0) { line = 0; return 0; }
            var m = Map;   // v1.5: rows above / below the screen count screen lines
            if (r < 0)
            {
                int l0 = m.ToLine(Math.Max(0, m.ToVisible(topLine) + r)); line = l0;
                var t0 = LineTextCapped(l0); return doc.Text.LineStart(l0) + IdxAtCell(t0, 0, cell);
            }
            if (r >= rows.Count)
            {
                var lastRow = rows[rows.Count - 1];
                int extra = r - rows.Count + 1;
                int l1 = lastRow.Last ? m.ToLine(m.ToVisible(lastRow.Line) + extra) : lastRow.Line; line = l1;
                if (l1 == lastRow.Line && !lastRow.Last) { return lastRow.LineStart + IdxInRow(lastRow, cell); }
                var t1 = LineTextCapped(l1); return doc.Text.LineStart(l1) + IdxAtCell(t1, 0, cell);
            }
            var row = rows[r]; line = row.Line;
            return row.LineStart + IdxInRow(row, cell);
        }
        int IdxInRow(Row row, int cell)
        {
            int col = 0, i = row.Start;
            while (i < row.End)
            {
                int w = CellW(row.Text[i], col);
                if (col + w / 2.0 >= cell + 0.5 && w > 0) break;
                col += w; i++;
            }
            if (i == row.End && !row.Last && i > row.Start) i = row.End;   // a wrapped row ends where the next starts
            if (i < row.Text.Length && char.IsLowSurrogate(row.Text[i])) i++;
            return i;
        }

        // ---- brackets
        void FindBracket()
        {
            bracketA = bracketB = -1;
            if (Sels.Count != 1 || doc.Text.Length > 64 * 1024 * 1024) return;
            int p = Caret;
            foreach (var at in new[] { p - 1, p })
            {
                if (at < 0 || at >= doc.Text.Length) continue;
                char c = doc.Text.CharAt(at);
                int i = "([{".IndexOf(c), j = ")]}".IndexOf(c);
                if (i < 0 && j < 0) continue;
                int m = MatchBracket(at);
                if (m >= 0) { bracketA = at; bracketB = m; return; }
            }
        }
        public int MatchBracket(int at)
        {
            char c = doc.Text.CharAt(at);
            int i = "([{".IndexOf(c), j = ")]}".IndexOf(c);
            if (i >= 0)
            {
                char close = ")]}"[i]; int depth = 0, limit = Math.Min(doc.Text.Length, at + 2000000);
                int k = at;
                foreach (var ch in doc.Text.Chars(at)) { if (k >= limit) break; if (ch == c) depth++; else if (ch == close && --depth == 0) return k; k++; }
            }
            else if (j >= 0)
            {
                char open = "([{"[j]; int depth = 0;
                // backwards in blocks
                int pos = at; var buf = new char[8192];
                while (pos >= 0 && at - pos < 2000000)
                {
                    int from = Math.Max(0, pos - buf.Length + 1), len = pos - from + 1;
                    doc.Text.CopyTo(from, buf, 0, len);
                    for (int k = len - 1; k >= 0; k--) { char ch = buf[k]; if (ch == c) depth++; else if (ch == open && --depth == 0) return from + k; }
                    pos = from - 1;
                }
            }
            return -1;
        }
        public int BracketPartner { get { return bracketA == Caret || bracketA == Caret - 1 ? bracketB : -1; } }

        // ================================================================ edits
        public void ApplyEdits(List<Edit> edits, string merge, bool caretsFromEdits)
        {
            if (ReadOnly || doc.ReadOnly) return;
            // ascending, without overlaps
            var order = Enumerable.Range(0, edits.Count).OrderBy(i => edits[i].Pos).ToList();
            var es = order.Select(i => edits[i]).ToList();
            for (int k = 1; k < es.Count; k++)
            {
                var prev = es[k - 1]; var e = es[k];
                if (e.Pos < prev.Pos + prev.Len) { int cut = prev.Pos + prev.Len - e.Pos; e.Len = Math.Max(0, e.Len - cut); e.Pos = prev.Pos + prev.Len; es[k] = e; }
            }
            if (es.All(e => e.Len == 0 && e.Text.Length == 0) && !caretsFromEdits) return;
            var before = SelSnapshot();
            List<int[]> oldSel = Sels.Select(s => new[] { s.Anchor, s.Caret }).ToList();
            applying = true;
            try
            {
                doc.BeginGroup(before, merge);
                for (int k = es.Count - 1; k >= 0; k--) { var e = es[k]; if (e.Len > 0 || e.Text.Length > 0) doc.Replace(e.Pos, e.Len, e.Text); }
                if (caretsFromEdits)
                {
                    var carets = new int[es.Count]; int delta = 0;
                    for (int k = 0; k < es.Count; k++) { var e = es[k]; carets[k] = e.Pos + delta + (e.CaretOff < 0 ? e.Text.Length : e.CaretOff); delta += e.Text.Length - e.Len; }
                    Sels = carets.Select(c => new Sel(c, c)).ToList();
                }
                else
                {
                    Func<int, int> map = p =>
                    {
                        int d = 0;
                        foreach (var e in es)
                        {
                            if (e.Pos + e.Len < p || (e.Len > 0 && e.Pos + e.Len == p)) d += e.Text.Length - e.Len;   // all before p
                            else if (e.Len == 0 && e.Pos == p) d += e.Text.Length;                                   // inserted right at p: p moves past it
                            else if (e.Pos < p) { d += e.Pos - p; break; }                                          // p was deleted: it lands where the edit was
                            else break;
                        }
                        return p + d;
                    };
                    Sels = oldSel.Select(s => new Sel(map(s[0]), map(s[1]))).ToList();
                }
                Clamp(); Normalize();
                doc.EndGroup(SelSnapshot());
            }
            finally { applying = false; }
            rectMode = false;
            FindBracket(); EnsureVisible(Caret); caretLayer.Opacity = 1; Invalidate(); FireCaret();
        }
        Edit ReplaceSel(Sel s, string text) { return new Edit(s.Start, s.End - s.Start, text, -1); }

        public void TypeText(string text)
        {
            if (string.IsNullOrEmpty(text) || ReadOnly) return;
            if (Recorder != null) Recorder(new MacroStep { Text = text });
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            if (text == "\n") { suggest = null; NewLine(); return; }
            var edits = new List<Edit>();
            foreach (var s in Ordered())
            {
                if (Overwrite && s.Empty && text.Length == 1)
                {
                    int ln = doc.Text.LineOf(s.Caret);
                    int len = s.Caret < doc.Text.LineEnd(ln) ? 1 : 0;
                    edits.Add(new Edit(s.Caret, len, text, -1)); continue;
                }
                // "}" on a line of only spaces: one level out
                if (text == "}" && s.Empty && doc.Lang != null && doc.Lang.Block != null && doc.Lang.Block[0] == "/*")
                {
                    int ln = doc.Text.LineOf(s.Caret); int ls = doc.Text.LineStart(ln);
                    var before = doc.Text.GetText(ls, s.Caret - ls);
                    if (before.Length > 0 && before.Trim().Length == 0)
                    {
                        var unit = doc.IndentUnit; string ind = before;
                        if (ind.EndsWith(unit)) ind = ind.Substring(0, ind.Length - unit.Length); else if (ind.EndsWith("\t")) ind = ind.Substring(0, ind.Length - 1);
                        edits.Add(new Edit(ls, s.Caret - ls, ind + "}", -1)); continue;
                    }
                }
                edits.Add(ReplaceSel(s, text.Replace("\n", doc.EolText)));
            }
            bool word = text.Length == 1 && !char.IsWhiteSpace(text[0]);
            ApplyEdits(edits, word ? "type" : null, true);
            // v1.3: a letter / digit / _ opens (or narrows) the word list; anything else closes it
            bool open = suggest != null;
            if (text.Length == 1 && WordIndex.IsWordChar(text[0]) && (SuggestWords || open)) ShowSuggestions(open, open && suggestAsked);
            else CloseSuggestions();
        }

        public void NewLine()
        {
            var edits = new List<Edit>();
            foreach (var s in Ordered())
            {
                int ln = doc.Text.LineOf(s.Start); int ls = doc.Text.LineStart(ln);
                var lineText = doc.Text.GetText(ls, doc.Text.LineEnd(ln) - ls);
                int col = s.Start - ls;
                int k = 0; while (k < lineText.Length && k < col && (lineText[k] == ' ' || lineText[k] == '\t')) k++;
                string indent = lineText.Substring(0, k);
                var beforeTrim = lineText.Substring(0, Math.Min(col, lineText.Length)).TrimEnd();
                char last = beforeTrim.Length > 0 ? beforeTrim[beforeTrim.Length - 1] : '\0';
                bool open = last == '{' || last == '[' || last == '(' || (last == ':' && doc.Lang != null && doc.Lang.IndentAfterColon);
                int endSel = s.End; int afterPos = endSel;
                // drop the spaces right after the caret (they'd be in front of the new line)
                while (afterPos < doc.Text.Length && afterPos < doc.Text.LineEnd(doc.Text.LineOf(endSel)) && doc.Text.CharAt(afterPos) == ' ' && s.Empty) afterPos++;
                char next = doc.Text.CharAt(afterPos);
                bool closeNext = open && ((last == '{' && next == '}') || (last == '[' && next == ']') || (last == '(' && next == ')'));
                string eol = doc.EolText;
                if (closeNext) { var first = eol + indent + doc.IndentUnit; edits.Add(new Edit(s.Start, afterPos - s.Start, first + eol + indent, first.Length)); }
                else edits.Add(new Edit(s.Start, afterPos - s.Start, eol + indent + (open ? doc.IndentUnit : ""), -1));
            }
            ApplyEdits(edits, null, true);
        }

        public void Backspace(bool word)
        {
            var edits = new List<Edit>();
            foreach (var s in Ordered())
            {
                if (!s.Empty) { edits.Add(ReplaceSel(s, "")); continue; }
                int p = s.Caret; if (p == 0) { edits.Add(new Edit(0, 0, "", 0)); continue; }
                int from;
                if (word) from = WordLeft(p);
                else
                {
                    from = p - 1;
                    char c = doc.Text.CharAt(from);
                    if (c == '\n' && from > 0 && doc.Text.CharAt(from - 1) == '\r') from--;
                    else if (char.IsLowSurrogate(c) && from > 0) from--;
                    else if (c == ' ' && doc.InsertSpaces)
                    {
                        // in the indent: back to the previous tab stop
                        int ln = doc.Text.LineOf(p); int ls = doc.Text.LineStart(ln);
                        var pre = doc.Text.GetText(ls, p - ls);
                        if (pre.Trim().Length == 0 && pre.IndexOf('\t') < 0 && pre.Length > 0)
                        {
                            int back = pre.Length % doc.TabSize; if (back == 0) back = doc.TabSize;
                            from = p - Math.Min(back, pre.Length);
                        }
                    }
                }
                edits.Add(new Edit(from, p - from, "", 0));
            }
            ApplyEdits(edits, word ? null : "del", true);
        }
        public void DeleteForward(bool word)
        {
            var edits = new List<Edit>();
            foreach (var s in Ordered())
            {
                if (!s.Empty) { edits.Add(ReplaceSel(s, "")); continue; }
                int p = s.Caret; int len = doc.Text.Length; if (p >= len) { edits.Add(new Edit(p, 0, "", 0)); continue; }
                int to;
                if (word) to = WordRight(p);
                else
                {
                    to = p + 1; char c = doc.Text.CharAt(p);
                    if (c == '\r' && doc.Text.CharAt(p + 1) == '\n') to++;
                    else if (char.IsHighSurrogate(c)) to++;
                }
                edits.Add(new Edit(p, Math.Min(len, to) - p, "", 0));
            }
            ApplyEdits(edits, word ? null : "fwd", true);
        }

        // lines touched by the selections (a selection ending at column 0 doesn't take that line)
        public List<int> SelectedLines()
        {
            var set = new SortedSet<int>();
            foreach (var s in Sels)
            {
                int a = doc.Text.LineOf(s.Start), b = doc.Text.LineOf(s.End);
                if (b > a && s.End == doc.Text.LineStart(b)) b--;
                for (int l = a; l <= b; l++) set.Add(l);
            }
            return set.ToList();
        }
        public void Indent(bool outdent)
        {
            bool multi = Sels.Any(s => doc.Text.LineOf(s.Start) != doc.Text.LineOf(s.End));
            if (!outdent && !multi)
            {
                var edits = new List<Edit>();
                foreach (var s in Ordered())
                {
                    string ins = "\t";
                    if (doc.InsertSpaces) { int col = ColumnCells(s.Start); ins = new string(' ', doc.TabSize - col % doc.TabSize); }
                    edits.Add(ReplaceSel(s, ins));
                }
                ApplyEdits(edits, null, true); return;
            }
            var list = new List<Edit>();
            foreach (var ln in SelectedLines())
            {
                int ls = doc.Text.LineStart(ln);
                if (!outdent) { if (doc.Text.LineLength(ln) > 0) list.Add(new Edit(ls, 0, doc.IndentUnit, 0)); continue; }
                var t = doc.Text.LineText(ln); int k = 0, col = 0;
                while (k < t.Length && col < doc.TabSize) { if (t[k] == ' ') { col++; k++; } else if (t[k] == '\t') { k++; break; } else break; }
                if (k > 0) list.Add(new Edit(ls, k, "", 0));
            }
            ApplyEdits(list, null, false);
        }

        // ---- clipboard
        public void Copy() { CopySel(false); }
        public void Cut() { CopySel(true); }
        void CopySel(bool cut)
        {
            var ord = Ordered();
            List<string> parts;
            bool wholeLine = ord.All(s => s.Empty);
            if (wholeLine) parts = ord.Select(s => { int ln = doc.Text.LineOf(s.Caret); int a = doc.Text.LineStart(ln), b = doc.Text.LineEndFull(ln); var t = doc.Text.GetText(a, b - a); return t.EndsWith("\n") ? t : t + doc.EolText; }).ToList();
            else parts = ord.Where(s => !s.Empty).Select(s => doc.Text.GetText(s.Start, s.End - s.Start)).ToList();
            var joined = wholeLine ? string.Concat(parts) : string.Join(doc.EolText, parts);
            if (joined.Length == 0) return;
            lastCopyParts = parts; lastCopyJoined = joined;
            Board.SetText(joined);
            if (!cut) return;
            if (wholeLine)
            {
                var edits = ord.Select(s => { int ln = doc.Text.LineOf(s.Caret); int a = doc.Text.LineStart(ln), b = doc.Text.LineEndFull(ln); return new Edit(a, b - a, "", 0); }).ToList();
                ApplyEdits(edits, null, true);
            }
            else ApplyEdits(ord.Select(s => ReplaceSel(s, "")).ToList(), null, true);
        }
        public void Paste()
        {
            var text = Board.GetText(); if (string.IsNullOrEmpty(text)) return;
            var ord = Ordered();
            List<string> parts = null;
            if (ord.Count > 1)
            {
                if (text == lastCopyJoined && lastCopyParts != null && lastCopyParts.Count == ord.Count) parts = lastCopyParts;
                else { var lines = text.Replace("\r\n", "\n").Split('\n'); if (lines.Length == ord.Count) parts = lines.ToList(); else if (lines.Length == ord.Count + 1 && lines[lines.Length - 1] == "") parts = lines.Take(ord.Count).ToList(); }
            }
            var edits = new List<Edit>();
            for (int i = 0; i < ord.Count; i++)
            {
                var t = parts != null ? parts[i] : text;
                t = NormalizeEol(t);
                edits.Add(ReplaceSel(ord[i], t));
            }
            ApplyEdits(edits, null, true);
        }
        public string NormalizeEol(string t)
        {
            var n = t.Replace("\r\n", "\n").Replace('\r', '\n');
            return doc.EolText == "\n" ? n : n.Replace("\n", doc.EolText);
        }

        public void Undo() { var s = doc.Undo(); if (s != null) { RestoreSel(s); AfterMove(true); } else Invalidate(); }
        public void Redo() { var s = doc.Redo(); if (s != null) { RestoreSel(s); AfterMove(true); } else Invalidate(); }

        // ---- line operations
        public void DuplicateLines()
        {
            var edits = new List<Edit>();
            foreach (var s in Ordered())
            {
                if (!s.Empty) { var t = doc.Text.GetText(s.Start, s.End - s.Start); edits.Add(new Edit(s.End, 0, t, 0)); continue; }
                int ln = doc.Text.LineOf(s.Caret); int a = doc.Text.LineStart(ln), e = doc.Text.LineEndFull(ln);
                var txt = doc.Text.GetText(a, e - a);
                if (!txt.EndsWith("\n")) edits.Add(new Edit(doc.Text.LineEnd(ln), 0, doc.EolText + doc.Text.GetText(a, doc.Text.LineEnd(ln) - a), 0));
                else edits.Add(new Edit(e, 0, txt, 0));
            }
            ApplyEdits(edits, null, false);
        }
        public void DeleteLines()
        {
            var lines = SelectedLines(); if (lines.Count == 0) return;
            var edits = new List<Edit>();
            // contiguous ranges
            int i = 0;
            while (i < lines.Count)
            {
                int j = i; while (j + 1 < lines.Count && lines[j + 1] == lines[j] + 1) j++;
                int a = doc.Text.LineStart(lines[i]), b = doc.Text.LineEndFull(lines[j]);
                if (b == doc.Text.Length && a > 0 && lines[j] == doc.Text.LineCount - 1) { a = doc.Text.LineEnd(lines[i] - 1); }
                edits.Add(new Edit(a, b - a, "", 0));
                i = j + 1;
            }
            ApplyEdits(edits, null, true);
        }
        public void MoveLines(bool up)
        {
            var lines = SelectedLines(); if (lines.Count == 0) return;
            int a = lines[0], b = lines[lines.Count - 1];
            if (up && a == 0) return; if (!up && b >= doc.Text.LineCount - 1) return;
            var t = doc.Text; string eol = doc.EolText;
            int other = up ? a - 1 : b + 1;
            string block = t.GetText(t.LineStart(a), t.LineEnd(b) - t.LineStart(a));
            string otherText = t.LineText(other);
            int from = t.LineStart(Math.Min(a, other)), to = t.LineEnd(Math.Max(b, other));
            string res = up ? block + eol + otherText : otherText + eol + block;
            int shift = up ? -(t.LineStart(a) - t.LineStart(other)) : (otherText.Length + eol.Length);
            var keep = Sels.Select(s => new[] { s.Anchor + shift, s.Caret + shift }).ToList();
            var before = SelSnapshot();
            applying = true;
            try { doc.BeginGroup(before, null); doc.Replace(from, to - from, res); Sels = keep.Select(p => new Sel(p[0], p[1])).ToList(); Clamp(); doc.EndGroup(SelSnapshot()); }
            finally { applying = false; }
            AfterMove(true);
        }
        public void JoinLines()
        {
            var lines = SelectedLines(); if (lines.Count == 0) return;
            if (lines.Count == 1) lines.Add(lines[0] + 1);
            var edits = new List<Edit>();
            for (int k = lines[0]; k < lines[lines.Count - 1] && k < doc.Text.LineCount - 1; k++)
            {
                int e = doc.Text.LineEnd(k), nextStart = doc.Text.LineStart(k + 1);
                int p = nextStart; while (p < doc.Text.Length && (doc.Text.CharAt(p) == ' ' || doc.Text.CharAt(p) == '\t')) p++;
                edits.Add(new Edit(e, p - e, " ", 0));
            }
            ApplyEdits(edits, null, false);
        }
        public void ToggleComment()
        {
            var lang = doc.Lang; if (lang == null) return;
            var lines = SelectedLines();
            if (lang.LineComment == null)
            {
                if (lang.Block == null) return;
                // block comment around the selection (or the line)
                var s = Primary; int a = s.Empty ? doc.Text.LineStart(CaretLine) : s.Start, b = s.Empty ? doc.Text.LineEnd(CaretLine) : s.End;
                var txt = doc.Text.GetText(a, b - a);
                if (txt.StartsWith(lang.Block[0]) && txt.EndsWith(lang.Block[1])) ApplyEdits(new List<Edit> { new Edit(a, b - a, txt.Substring(lang.Block[0].Length, txt.Length - lang.Block[0].Length - lang.Block[1].Length).Trim(' '), -1) }, null, true);
                else ApplyEdits(new List<Edit> { new Edit(a, b - a, lang.Block[0] + " " + txt + " " + lang.Block[1], -1) }, null, true);
                return;
            }
            var mark = lang.LineComment;
            var nonEmpty = lines.Where(l => doc.Text.LineText(l).Trim().Length > 0).ToList();
            if (nonEmpty.Count == 0) return;
            bool all = nonEmpty.All(l => doc.Text.LineText(l).TrimStart().StartsWith(mark.TrimEnd(), StringComparison.OrdinalIgnoreCase));
            int minIndent = nonEmpty.Min(l => { var t = doc.Text.LineText(l); return t.Length - t.TrimStart().Length; });
            var edits = new List<Edit>();
            foreach (var l in nonEmpty)
            {
                var t = doc.Text.LineText(l); int ls = doc.Text.LineStart(l); int ind = t.Length - t.TrimStart().Length;
                if (all)
                {
                    var m = mark.TrimEnd(); int len = m.Length; if (ind + len < t.Length && t[ind + len] == ' ') len++;
                    edits.Add(new Edit(ls + ind, len, "", 0));
                }
                else edits.Add(new Edit(ls + minIndent, 0, mark.EndsWith(" ") ? mark : mark + " ", 0));
            }
            ApplyEdits(edits, null, false);
        }
        // replaces each selection (or, with none, the whole text) with f(text) - case changes, encode / decode, sort...
        public void TransformSelections(Func<string, string> f)
        {
            var ord = Ordered();
            if (ord.All(s => s.Empty)) { var all = doc.Text.GetText(); var res = f(all); if (res != null && res != all) { var sel = SelSnapshot(); doc.SetAllText(res, sel, sel); Clamp(); AfterMove(true); } return; }
            var edits = new List<Edit>();
            foreach (var s in ord) { if (s.Empty) continue; var t = doc.Text.GetText(s.Start, s.End - s.Start); var r = f(t); if (r != null && r != t) edits.Add(new Edit(s.Start, s.End - s.Start, r, -1)); }
            if (edits.Count == 0) return;
            var keepSel = edits.Count == ord.Count(s => !s.Empty);
            ApplyEdits(edits, null, true);
            if (keepSel)
            {
                // keep the results selected
                int delta = 0; var list = new List<Sel>();
                foreach (var e in edits.OrderBy(x => x.Pos)) { list.Add(new Sel(e.Pos + delta, e.Pos + delta + e.Text.Length)); delta += e.Text.Length - e.Len; }
                Sels = list; Normalize(); AfterMove(false);
            }
        }

        // ---- movement
        static int Cls(char c) { return char.IsLetterOrDigit(c) || c == '_' ? 1 : char.IsWhiteSpace(c) ? 0 : 2; }
        public int WordLeft(int p)
        {
            if (p <= 0) return 0;
            int ls = doc.Text.LineStart(doc.Text.LineOf(p));
            if (p == ls) { int q = p - 1; if (q > 0 && doc.Text.CharAt(q) == '\n' && doc.Text.CharAt(q - 1) == '\r') q--; return q; }
            while (p > ls && (doc.Text.CharAt(p - 1) == ' ' || doc.Text.CharAt(p - 1) == '\t')) p--;
            if (p == ls) return p;
            int k = Cls(doc.Text.CharAt(p - 1));
            while (p > ls && Cls(doc.Text.CharAt(p - 1)) == k && doc.Text.CharAt(p - 1) != '\n') p--;
            return p;
        }
        public int WordRight(int p)
        {
            int len = doc.Text.Length; if (p >= len) return len;
            int ln = doc.Text.LineOf(p); int le = doc.Text.LineEnd(ln);
            if (p >= le) return doc.Text.LineEndFull(ln);
            int k = Cls(doc.Text.CharAt(p));
            while (p < le && Cls(doc.Text.CharAt(p)) == k) p++;
            while (p < le && (doc.Text.CharAt(p) == ' ' || doc.Text.CharAt(p) == '\t')) p++;
            return p;
        }
        public void WordAt(int p, out int a, out int b)
        {
            int ln = doc.Text.LineOf(p); int ls = doc.Text.LineStart(ln); var t = doc.Text.LineText(ln); int i = p - ls;
            if (t.Length == 0) { a = b = p; return; }
            if (i >= t.Length) i = t.Length - 1;
            int k = Cls(t[i]); if (k == 0 && i > 0 && Cls(t[i - 1]) == 1) { i--; k = 1; }
            int s = i, e = i; while (s > 0 && Cls(t[s - 1]) == k) s--; while (e < t.Length && Cls(t[e]) == k) e++;
            a = ls + s; b = ls + e;
        }
        int Left1(int p)
        {
            if (p <= 0) return 0;
            int q = p - 1; char c = doc.Text.CharAt(q);
            if (c == '\n' && q > 0 && doc.Text.CharAt(q - 1) == '\r') q--;
            else if (char.IsLowSurrogate(c) && q > 0) q--;
            return q;
        }
        int Right1(int p)
        {
            int len = doc.Text.Length; if (p >= len) return len;
            char c = doc.Text.CharAt(p);
            if (c == '\r' && doc.Text.CharAt(p + 1) == '\n') return p + 2;
            if (char.IsHighSurrogate(c)) return Math.Min(len, p + 2);
            return p + 1;
        }
        // the visual row (line, wrap starts, sub) of a position and its x in cells
        void RowOf(int pos, out int line, out List<int> ws, out int sub, out string text)
        {
            line = doc.Text.LineOf(pos); text = LineTextCapped(line); ws = WrapStarts(text);
            int off = pos - doc.Text.LineStart(line); sub = 0;
            for (int k = 1; k < ws.Count; k++) if (off >= ws[k]) sub = k;
        }
        int Vertical(Sel s, int dir)
        {
            int line, sub; List<int> ws; string t; RowOf(s.Caret, out line, out ws, out sub, out t);
            int ls = doc.Text.LineStart(line);
            double x = s.WantX >= 0 ? s.WantX : Cells(t, ws[sub], s.Caret - ls);
            s.WantX = x;
            int tl = line, tsub = sub + dir; string tt = t; List<int> tws = ws;
            var m = Map;   // v1.5: up / down step over folded lines
            if (tsub < 0) { int pl = m.PrevVisible(line); if (pl < 0) return 0; tl = pl; tt = LineTextCapped(tl); tws = WrapStarts(tt); tsub = tws.Count - 1; }
            else if (tsub >= ws.Count) { int nl = m.NextVisible(line); if (nl < 0) return doc.Text.LineEnd(line); tl = nl; tt = LineTextCapped(tl); tws = WrapStarts(tt); tsub = 0; }
            int st = tws[tsub], en = tsub + 1 < tws.Count ? tws[tsub + 1] : tt.Length;
            var row = new Row { Text = tt, Start = st, End = en, Last = tsub == tws.Count - 1 };
            int idx = IdxInRow(row, (int)Math.Round(x));
            if (!row.Last && idx >= en) idx = Math.Max(st, en - 1);
            return doc.Text.LineStart(tl) + idx;
        }
        void Move(Func<Sel, int> f, bool extend, bool keepWant)
        {
            foreach (var s in Sels)
            {
                int np = f(s);
                if (!keepWant) s.WantX = -1;
                if (extend) s.Caret = np; else { s.Anchor = np; s.Caret = np; }
            }
            Normalize(); rectMode = false; AfterMove(true);
        }
        int HomeOf(int p)
        {
            int line, sub; List<int> ws; string t; RowOf(p, out line, out ws, out sub, out t);
            int ls = doc.Text.LineStart(line);
            if (sub > 0) return ls + ws[sub];
            int k = 0; while (k < t.Length && (t[k] == ' ' || t[k] == '\t')) k++;
            return p - ls == k ? ls : ls + k;   // smart home: the first non-blank, then column 0
        }
        int EndOf(int p)
        {
            int line, sub; List<int> ws; string t; RowOf(p, out line, out ws, out sub, out t);
            int ls = doc.Text.LineStart(line);
            if (sub + 1 < ws.Count) return ls + ws[sub + 1] - 0;
            return doc.Text.LineEnd(line);
        }

        // ================================================================ input
        protected override void OnTextInput(TextCompositionEventArgs e)
        {
            base.OnTextInput(e);
            if (e.Handled || ReadOnly) return;
            var t = e.Text; if (string.IsNullOrEmpty(t)) return;
            if (t.Length == 1 && (t[0] < ' ' && t[0] != '\t' || t[0] == 127)) return;   // control characters come as keys
            if (t == "\t") return;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && (Keyboard.Modifiers & ModifierKeys.Alt) == 0) return;
            TypeText(t); e.Handled = true;
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled) return;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.ImeProcessed) return;
            if (HandleKey(key, Keyboard.Modifiers)) e.Handled = true;
        }
        // every editing key goes through here (a recorded macro plays its keys back through it too)
        public bool HandleKey(Key key, ModifierKeys mods)
        {
            bool ctrl = (mods & ModifierKeys.Control) != 0, shift = (mods & ModifierKeys.Shift) != 0, alt = (mods & ModifierKeys.Alt) != 0;
            bool handled = true; bool record = true;
            int page = Math.Max(1, VisibleRows - 1);
            // v1.3: the word list takes Up / Down / Page Up / Page Down, Tab / Enter (accept) and Esc while it's open
            if (suggest != null && (Recorder != null || Playing)) CloseSuggestions();
            if (suggest != null && !ctrl && !alt)
            {
                switch (key)
                {
                    case Key.Up: SuggestMove(-1); return true;
                    case Key.Down: SuggestMove(1); return true;
                    case Key.PageUp: SuggestMove(-WordComplete.Max); return true;
                    case Key.PageDown: SuggestMove(WordComplete.Max); return true;
                    case Key.Tab: if (!shift) { AcceptSuggestion(); return true; } break;
                    case Key.Enter:
                        if (shift) break;
                        // v1.6: a match only inside a word, with nothing picked: Enter is a new line as usual (Tab takes the word)
                        if (!suggestAsked && !suggestPicked && !suggest[suggestSel].StartsWith(suggestTyped, StringComparison.OrdinalIgnoreCase)) { CloseSuggestions(); break; }
                        AcceptSuggestion(); return true;
                    case Key.Escape: CloseSuggestions(); return true;
                }
            }
            if (alt && shift && !ctrl && (key == Key.Up || key == Key.Down || key == Key.Left || key == Key.Right))
            {
                // grow a column selection
                if (!rectMode) { rectAnchorLine = doc.Text.LineOf(Primary.Anchor); rectAnchorCol = ColumnCells(Primary.Anchor); }
                int cl = doc.Text.LineOf(Primary.Caret), cc = ColumnCells(Primary.Caret);
                if (key == Key.Up) cl = Math.Max(0, Map.PrevVisible(cl)); else if (key == Key.Down) { int nl = Map.NextVisible(cl); if (nl >= 0) cl = nl; } else if (key == Key.Left) cc = Math.Max(0, cc - 1); else cc++;
                ColumnSelect(rectAnchorLine, rectAnchorCol, cl, cc);
                if (Recorder != null) Recorder(new MacroStep { Key = key, Mods = mods });
                return true;
            }
            switch (key)
            {
                case Key.Left:
                    if (ctrl) Move(s => SkipHidden(WordLeft(s.Caret), s.Caret), shift, false);
                    else Move(s => !shift && !s.Empty ? s.Start : SkipHidden(Left1(s.Caret), s.Caret), shift, false);
                    break;
                case Key.Right:
                    if (ctrl) Move(s => SkipHidden(WordRight(s.Caret), s.Caret), shift, false);
                    else Move(s => !shift && !s.Empty ? s.End : SkipHidden(Right1(s.Caret), s.Caret), shift, false);
                    break;
                case Key.Up:
                    if (ctrl && alt) { AddCaretVertical(-1); break; }
                    if (ctrl && shift) { MoveLines(true); break; }
                    if (ctrl) { ScrollRows(-1); record = false; break; }
                    Move(s => Vertical(s, -1), shift, true); break;
                case Key.Down:
                    if (ctrl && alt) { AddCaretVertical(1); break; }
                    if (ctrl && shift) { MoveLines(false); break; }
                    if (ctrl) { ScrollRows(1); record = false; break; }
                    Move(s => Vertical(s, 1), shift, true); break;
                case Key.Home: Move(s => ctrl ? 0 : HomeOf(s.Caret), shift, false); break;
                case Key.End: Move(s => ctrl ? doc.Text.Length : EndOf(s.Caret), shift, false); break;
                case Key.PageUp: { int n = page; ScrollRows(-n); Move(s => { int p = s.Caret; for (int i = 0; i < n; i++) p = Vertical(new Sel(p, p) { WantX = s.WantX >= 0 ? s.WantX : -1 }, -1); return p; }, shift, true); break; }
                case Key.PageDown: { int n = page; ScrollRows(n); Move(s => { int p = s.Caret; for (int i = 0; i < n; i++) p = Vertical(new Sel(p, p) { WantX = s.WantX >= 0 ? s.WantX : -1 }, 1); return p; }, shift, true); break; }
                case Key.Back: if (ReadOnly) return false; Backspace(ctrl); break;
                case Key.Delete:
                    if (ReadOnly) return false;
                    if (shift && !ctrl) { Cut(); break; }
                    DeleteForward(ctrl); break;
                case Key.Enter: if (ReadOnly || alt) return false; if (ctrl) { handled = false; break; } NewLine(); break;
                case Key.Tab: if (ReadOnly || ctrl) return false; Indent(shift); break;
                case Key.Insert:
                    if (ctrl) { Copy(); break; }
                    if (shift) { Paste(); break; }
                    Overwrite = !Overwrite; Invalidate(); FireCaret(); break;
                case Key.Escape:
                    if (Sels.Count > 1 || rectMode) { var p = Primary; Sels = new List<Sel> { new Sel(p.Caret, p.Caret) }; rectMode = false; AfterMove(false); }
                    else if (!Primary.Empty) { Primary.Anchor = Primary.Caret; AfterMove(false); }
                    else handled = false;
                    break;
                default:
                    handled = false;
                    if (ctrl && !alt)
                    {
                        handled = true;
                        switch (key)
                        {
                            case Key.A: SelectAll(); break;
                            case Key.C: Copy(); break;
                            case Key.X: if (ReadOnly) return false; Cut(); break;
                            case Key.V: if (ReadOnly) return false; Paste(); break;
                            case Key.Z: if (shift) Redo(); else Undo(); break;
                            case Key.Y: Redo(); break;
                            // v1.2: with "Ctrl+D selects the next match" on, Ctrl+D and Ctrl+Shift+D swap (VS Code style)
                            case Key.D: if (shift != CtrlDNext) AddNextOccurrence(); else DuplicateLines(); break;
                            case Key.L: if (ReadOnly) return false; if (shift || true) DeleteLines(); break;
                            case Key.J: JoinLines(); break;
                            case Key.U: TransformSelections(s => shift ? s.ToUpperInvariant() : s.ToLowerInvariant()); break;
                            case Key.Q: case Key.OemQuestion: case Key.Divide: ToggleComment(); break;
                            case Key.B: case Key.OemCloseBrackets:
                                { int m = BracketPartner; if (m >= 0) Move(s => shift ? m + 1 : m, shift, false); break; }
                            case Key.Space: if (shift) { handled = false; break; } record = false; ShowSuggestions(true); break;   // v1.3: the word list on demand
                            default: handled = false; break;
                        }
                    }
                    break;
            }
            if (handled && record && Recorder != null && !(ctrl && (key == Key.C || key == Key.A && false))) Recorder(new MacroStep { Key = key, Mods = mods });
            if (handled && suggest != null && !(ctrl && key == Key.Space)) CloseSuggestions();   // any other editing / moving key closes the list
            return handled;
        }

        // ================================================================ v1.3: word completion
        public static bool SuggestWords = true;   // setting "Suggest words as I type" (Ctrl+Space works either way)
        public static bool Playing;               // a macro is playing: no list (macros replay their keys exactly)
        public const int SuggestAfter = 3;        // letters typed before the list pops up by itself
        public Func<IEnumerable<Document>> OtherDocs;   // the open documents (the window sets it); words from these come after this one's
        bool suggestAsked, suggestPicked; string suggestTyped = "";   // v1.6: opened by Ctrl+Space; a word was picked with the arrows
        List<string> suggest; int suggestSel, suggestFrom; Rect suggestRect = Rect.Empty; double suggestItemH = 1;
        public bool SuggestOpen { get { return suggest != null; } }
        public IList<string> Suggestions { get { return suggest != null ? suggest.AsReadOnly() : new List<string>().AsReadOnly(); } }
        public int SuggestIndex { get { return suggest != null ? suggestSel : -1; } }
        public Rect SuggestRect { get { return suggestRect; } }
        public double LastSuggestMs;
        // opens the list for the word before the caret (onDemand: Ctrl+Space - any length, even none); false when there's nothing to offer
        public bool ShowSuggestions(bool onDemand) { return ShowSuggestions(onDemand, onDemand); }
        // asked: it was opened with Ctrl+Space (typing on in an open list keeps that)
        bool ShowSuggestions(bool onDemand, bool asked)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                suggest = null;
                if (ReadOnly || doc.ReadOnly || Recorder != null || Playing || Sels.Count != 1 || !Primary.Empty) { Invalidate(); return false; }
                int caret = Caret, line = doc.Text.LineOf(caret), ls = doc.Text.LineStart(line), le = doc.Text.LineEnd(line);
                int a = caret; while (a > ls && caret - a <= WordIndex.MaxLen && WordIndex.IsWordChar(doc.Text.CharAt(a - 1))) a--;
                int b = caret; while (b < le && b - a <= WordIndex.MaxLen && WordIndex.IsWordChar(doc.Text.CharAt(b))) b++;
                if (caret - a > WordIndex.MaxLen || (!onDemand && caret - a < SuggestAfter)) { Invalidate(); return false; }
                string prefix = doc.Text.GetText(a, caret - a);
                if (prefix.Length > 0 && char.IsDigit(prefix[0])) { Invalidate(); return false; }   // a number
                var list = WordComplete.Suggest(doc, caret, OtherDocs != null ? OtherDocs() : null, prefix, doc.Text.GetText(a, b - a), asked);
                if (list.Count > 0) { suggest = list; suggestSel = 0; suggestFrom = a; suggestTyped = prefix; suggestAsked = asked; suggestPicked = false; }
                Invalidate();
                return suggest != null;
            }
            finally { LastSuggestMs = sw.Elapsed.TotalMilliseconds; }
        }
        public void CloseSuggestions() { if (suggest == null) return; suggest = null; Invalidate(); }
        public void SuggestMove(int by)
        {
            if (suggest == null) return;
            suggestPicked = true;
            suggestSel = Math.Max(0, Math.Min(suggest.Count - 1, suggestSel + by));
            RenderPopup();
        }
        // replaces the typed start of the word with the chosen word (its own case), in one undo step
        public bool AcceptSuggestion()
        {
            if (suggest == null) return false;
            var w = suggest[suggestSel]; int from = suggestFrom, caret = Caret;
            suggest = null;
            if (from > caret || Sels.Count != 1) { Invalidate(); return false; }
            doc.Seal();
            ApplyEdits(new List<Edit> { new Edit(from, caret - from, w, -1) }, null, true);
            doc.Seal();
            Invalidate();
            return true;
        }
        void RenderPopup()
        {
            using (var dc = popupLayer.RenderOpen())
            {
                suggestRect = Rect.Empty;
                if (suggest == null || EdColors.Pop == null) return;
                Point p; if (!PosToPoint(suggestFrom, out p)) return;
                double W = ActualWidth, H = ActualHeight;
                if (double.IsNaN(W) || W <= 0) W = Width > 0 ? Width : 800;
                if (double.IsNaN(H) || H <= 0) H = Height > 0 ? Height : 600;
                float ppd = 1f; try { ppd = (float)VisualTreeHelper.GetDpi(this).PixelsPerDip; } catch { }
                double itemH = Math.Ceiling(lineH * 1.3), padX = Math.Round(cellW * 1.4), padY = 4;
                int cells = 0; foreach (var s in suggest) cells = Math.Max(cells, Cells(s, 0, s.Length));
                double w = Math.Max(cellW * 14, cells * cellW + padX * 2), h = suggest.Count * itemH + padY * 2;
                double x = p.X - padX, y = p.Y + lineH + 2;
                if (y + h > H && p.Y - h - 2 >= 0) y = p.Y - h - 2;   // no room below: above the line
                if (x + w > W - 4) x = W - 4 - w;
                if (x < GutterWidth + 2) x = GutterWidth + 2;
                x = Math.Round(x) + 0.5; y = Math.Round(y) + 0.5;
                var r = new Rect(x, y, w, h); suggestRect = r; suggestItemH = itemH;
                dc.DrawRoundedRectangle(EdColors.PopShadow, null, new Rect(x - 1, y + 1, w + 2, h + 3), 11, 11);
                dc.DrawRoundedRectangle(EdColors.Pop, new Pen(EdColors.PopBorder, 1), r, 10, 10);
                var match = new WordComplete.Matcher(suggestTyped, suggestAsked);
                for (int i = 0; i < suggest.Count; i++)
                {
                    double iy = y + padY + i * itemH;
                    if (i == suggestSel) dc.DrawRoundedRectangle(EdColors.PopSel, null, new Rect(x + 4, iy, w - 8, itemH), 7, 7);
                    var s = suggest[i]; var on = new bool[s.Length]; match.Rank(s, on);
                    double by = Math.Round(iy + (itemH - lineH) / 2 + baseline);
                    for (int k = 0, e; k < s.Length; k = e)   // the letters that were typed, in the accent
                    {
                        for (e = k + 1; e < s.Length && on[e] == on[k]; ) e++;
                        DrawPlain(dc, s.Substring(k, e - k), x + padX + Cells(s, 0, k) * cellW, by, on[k] ? EdColors.Caret : EdColors.Text, ppd);
                    }
                }
            }
        }
        void AddCaretVertical(int dir)
        {
            var p = Primary; int np = Vertical(p.Copy(), dir);
            if (np == p.Caret) return;
            Sels.Add(new Sel(np, np)); Normalize(); AfterMove(true);
        }
        // selects the next place the selected text (or the word at the caret) appears, keeping the others
        public void AddNextOccurrence()
        {
            var p = Primary;
            if (p.Empty) { int a, b; WordAt(p.Caret, out a, out b); if (b > a) { p.Anchor = a; p.Caret = b; AfterMove(true); } return; }
            var needle = doc.Text.GetText(p.Start, p.End - p.Start);
            int from = Sels.Max(s => s.End);
            int hit = Search.FindPlain(doc.Text, needle, from, true, true);
            if (hit < 0) hit = Search.FindPlain(doc.Text, needle, 0, true, true);
            if (hit < 0 || Sels.Any(s => s.Start == hit)) return;
            Sels.Add(new Sel(hit, hit + needle.Length)); Normalize(); AfterMove(true);
        }

        // ---- mouse
        bool dragging, dragRect, dragWord, dragLine, dragGutter; int dragOrigin, dragOriginEnd; Sel dragSel;
        DispatcherTimer autoScroll; Point lastMouse;
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Focus(); e.Handled = true;
            var pt = e.GetPosition(this); lastMouse = pt;
            if (suggest != null && suggestRect.Contains(pt))   // v1.3: a click on the word list picks that word
            {
                int i = (int)((pt.Y - suggestRect.Top - 4) / suggestItemH);
                if (i >= 0 && i < suggest.Count) { suggestSel = i; AcceptSuggestion(); }
                return;
            }
            int line, cell; int pos = PointToPos(pt, out line, out cell);
            var mods = Keyboard.Modifiers;
            bool ctrl = (mods & ModifierKeys.Control) != 0, shift = (mods & ModifierKeys.Shift) != 0, alt = (mods & ModifierKeys.Alt) != 0;
            dragRect = dragWord = dragLine = dragGutter = false;
            // v1.5: the fold markers' column folds / unfolds; the "..." after a folded line opens it
            if (FoldOn && pt.X >= NumbersWidth && pt.X < GutterWidth && !shift && !alt)
            {
                int r = (int)Math.Floor(pt.Y / lineH);
                if (r >= 0 && r < rows.Count && doc.Folds.IsHeader(rows[r].Line)) { ToggleFold(rows[r].Line); return; }
            }
            foreach (var fp in foldPills) if (fp.Key.Contains(pt)) { doc.Folds.Unfold(fp.Value); return; }
            if (pt.X < GutterWidth)
            {
                int a = doc.Text.LineStart(line), b = LineEndBlock(line);
                if (shift) { Primary.Caret = b; Normalize(); } else Sels = new List<Sel> { new Sel(a, b) };
                dragGutter = true; dragOrigin = a; dragOriginEnd = b; dragSel = Primary;
            }
            else if (alt)
            {
                dragRect = true; rectAnchorLine = line; rectAnchorCol = cell;
                ColumnSelect(line, cell, line, cell);
            }
            else if (e.ClickCount == 2)
            {
                int a, b; WordAt(pos, out a, out b);
                if (ctrl) Sels.Add(new Sel(a, b)); else Sels = new List<Sel> { new Sel(a, b) };
                dragWord = true; dragOrigin = a; dragOriginEnd = b; dragSel = Primary;
            }
            else if (e.ClickCount >= 3)
            {
                int a = doc.Text.LineStart(line), b = LineEndBlock(line);
                Sels = new List<Sel> { new Sel(a, b) }; dragLine = true; dragOrigin = a; dragOriginEnd = b; dragSel = Primary;
            }
            else if (ctrl) { Sels.Add(new Sel(pos, pos)); dragSel = Primary; dragOrigin = pos; }
            else if (shift) { Primary.Caret = pos; Sels = new List<Sel> { Primary }; dragSel = Primary; dragOrigin = Primary.Anchor; }
            else { Sels = new List<Sel> { new Sel(pos, pos) }; dragSel = Primary; dragOrigin = pos; }
            if (!dragRect) rectMode = false;
            Normalize();
            dragging = true; CaptureMouse();
            AfterMove(false);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var pt = e.GetPosition(this);
            Cursor = pt.X < GutterWidth ? Cursors.Arrow : Cursors.IBeam;
            if (!dragging || e.LeftButton != MouseButtonState.Pressed) return;
            lastMouse = pt; DragTo(pt);
            bool outside = pt.Y < 0 || pt.Y > ActualHeight;
            if (outside && autoScroll == null)
            {
                autoScroll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                autoScroll.Tick += (s, a) => { if (!dragging) { autoScroll.Stop(); autoScroll = null; return; } ScrollRows(lastMouse.Y < 0 ? -2 : 2); DragTo(lastMouse); };
                autoScroll.Start();
            }
            else if (!outside && autoScroll != null) { autoScroll.Stop(); autoScroll = null; }
        }
        void DragTo(Point pt)
        {
            int line, cell; int pos = PointToPos(pt, out line, out cell);
            if (dragRect) { ColumnSelect(rectAnchorLine, rectAnchorCol, line, cell); return; }
            if (dragSel == null) return;
            if (dragWord) { int a, b; WordAt(pos, out a, out b); if (pos < dragOrigin) { dragSel.Anchor = dragOriginEnd; dragSel.Caret = a; } else { dragSel.Anchor = dragOrigin; dragSel.Caret = Math.Max(b, dragOriginEnd); } }
            else if (dragLine || dragGutter) { int a = doc.Text.LineStart(line), b = LineEndBlock(line); if (a < dragOrigin) { dragSel.Anchor = dragOriginEnd; dragSel.Caret = a; } else { dragSel.Anchor = dragOrigin; dragSel.Caret = b; } }
            else dragSel.Caret = pos;
            EnsureVisible(dragSel.Caret); Invalidate(); FireCaret();
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (!dragging) return;
            dragging = false; ReleaseMouseCapture();
            if (autoScroll != null) { autoScroll.Stop(); autoScroll = null; }
            Normalize(); AfterMove(false);
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) { ZoomDelta = e.Delta > 0 ? 1 : -1; var z = ZoomRequested; if (z != null) z(); e.Handled = true; return; }
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) { if (!Wrapping) { hOff = Math.Max(0, Math.Min(Math.Max(0, widest - TextWidth + cellW * 4), hOff - e.Delta / 120.0 * cellW * 8)); Invalidate(); } e.Handled = true; return; }
            ScrollRows(-(e.Delta / 120) * 3 + (e.Delta % 120 != 0 ? (e.Delta < 0 ? 1 : -1) : 0));
            e.Handled = true;
        }
        protected override void OnContextMenuOpening(ContextMenuEventArgs e)
        {
            var h = MenuRequested; if (h != null) h(e);
            base.OnContextMenuOpening(e);
        }
        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi) { base.OnDpiChanged(oldDpi, newDpi); Invalidate(); }
        protected override Size MeasureOverride(Size s) { return new Size(double.IsInfinity(s.Width) ? 400 : s.Width, double.IsInfinity(s.Height) ? 300 : s.Height); }
    }
}
