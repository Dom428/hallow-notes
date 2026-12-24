// Hallow Notes - compare two texts line by line: Myers' O(ND) diff in linear space (the "middle snake" split), then the two sides
// lined up with blank filler rows so equal lines sit next to each other, and a side-by-side view of two read-only editors that
// scroll together; v1.2: copy a change to the other side (merge) into the open documents; v1.6: the words that differ inside a
// changed row (WordDiff), + - ~ marks, and copying every change at once.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace HallowNotes
{
    public enum DiffKind { Same, Removed, Added, Changed }
    public class DiffRow { public int Left = -1, Right = -1; public DiffKind Kind; }
    public class DiffResult
    {
        public List<DiffRow> Rows = new List<DiffRow>();
        public int Added, Removed, Changed, Hunks;
        public bool Identical { get { return Added == 0 && Removed == 0 && Changed == 0; } }
    }

    public static class Myers
    {
        // matchA[i] = the line of b that line i of a is paired with (-1 = not in b)
        public static int[] Match(int[] a, int[] b)
        {
            var m = new int[a.Length]; for (int i = 0; i < m.Length; i++) m[i] = -1;
            int max = a.Length + b.Length + 2;
            var vf = new int[2 * max + 2]; var vb = new int[2 * max + 2];
            Rec(a, 0, a.Length, b, 0, b.Length, m, vf, vb, 0);
            return m;
        }
        static void Rec(int[] a, int aLo, int aHi, int[] b, int bLo, int bHi, int[] m, int[] vf, int[] vb, int depth)
        {
            while (aLo < aHi && bLo < bHi && a[aLo] == b[bLo]) { m[aLo] = bLo; aLo++; bLo++; }
            while (aLo < aHi && bLo < bHi && a[aHi - 1] == b[bHi - 1]) { aHi--; bHi--; m[aHi] = bHi; }
            if (aLo == aHi || bLo == bHi) return;
            int x0, y0, x1, y1;
            if (depth > 200 || !Snake(a, aLo, aHi, b, bLo, bHi, vf, vb, out x0, out y0, out x1, out y1)) return;   // give up pairing (shown as changed)
            for (int k = 0; k < x1 - x0; k++) m[aLo + x0 + k] = bLo + y0 + k;
            if (x0 == 0 && y0 == 0 && x1 == aHi - aLo && y1 == bHi - bLo) return;
            Rec(a, aLo, aLo + x0, b, bLo, bLo + y0, m, vf, vb, depth + 1);
            Rec(a, aLo + x1, aHi, b, bLo + y1, bHi, m, vf, vb, depth + 1);
        }
        // the middle snake of the edit graph of a[aLo..aHi) x b[bLo..bHi): (x0,y0)-(x1,y1), relative
        static bool Snake(int[] a, int aLo, int aHi, int[] b, int bLo, int bHi, int[] vf, int[] vb, out int x0, out int y0, out int x1, out int y1)
        {
            int N = aHi - aLo, M = bHi - bLo, delta = N - M; bool odd = (delta & 1) != 0;
            int dmax = (N + M + 1) / 2, off = dmax + 1;
            for (int i = 0; i <= 2 * dmax + 2 && i < vf.Length; i++) { vf[i] = 0; vb[i] = 0; }
            for (int d = 0; d <= dmax; d++)
            {
                for (int k = -d; k <= d; k += 2)
                {
                    int x = (k == -d || (k != d && vf[off + k - 1] < vf[off + k + 1])) ? vf[off + k + 1] : vf[off + k - 1] + 1;
                    int y = x - k; int sx = x, sy = y;
                    while (x < N && y < M && a[aLo + x] == b[bLo + y]) { x++; y++; }
                    vf[off + k] = x;
                    int kb = delta - k;
                    if (odd && kb >= -(d - 1) && kb <= d - 1 && vf[off + k] + vb[off + kb] >= N) { x0 = sx; y0 = sy; x1 = x; y1 = y; return true; }
                }
                for (int k = -d; k <= d; k += 2)
                {
                    int x = (k == -d || (k != d && vb[off + k - 1] < vb[off + k + 1])) ? vb[off + k + 1] : vb[off + k - 1] + 1;
                    int y = x - k; int sx = x, sy = y;
                    while (x < N && y < M && a[aHi - 1 - x] == b[bHi - 1 - y]) { x++; y++; }
                    vb[off + k] = x;
                    int kf = delta - k;
                    if (!odd && kf >= -d && kf <= d && vf[off + kf] + vb[off + k] >= N) { x0 = N - x; y0 = M - y; x1 = N - sx; y1 = M - sy; return true; }
                }
            }
            x0 = y0 = x1 = y1 = 0; return false;
        }

        public static DiffResult Lines(IList<string> left, IList<string> right, bool ignoreSpace)
        {
            var ids = new Dictionary<string, int>();
            Func<string, int> id = s => { var k = ignoreSpace ? string.Join(" ", s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)) : s; int v; if (!ids.TryGetValue(k, out v)) { v = ids.Count; ids[k] = v; } return v; };
            var a = left.Select(id).ToArray(); var b = right.Select(id).ToArray();
            var m = Match(a, b);
            var r = new DiffResult();
            int i = 0, j = 0;
            while (i < a.Length || j < b.Length)
            {
                if (i < a.Length && m[i] == j && j < b.Length) { r.Rows.Add(new DiffRow { Left = i, Right = j, Kind = DiffKind.Same }); i++; j++; continue; }
                // a hunk: lines of a with no partner, lines of b before the next pairing
                int i2 = i; while (i2 < a.Length && m[i2] < 0) i2++;
                int j2 = i2 < a.Length ? m[i2] : b.Length;
                if (j2 < j) j2 = j;
                int ra = i2 - i, rb = j2 - j, pair = Math.Min(ra, rb);
                if (ra == 0 && rb == 0) { i++; j++; continue; }   // never (safety)
                r.Hunks++;
                for (int k = 0; k < pair; k++) r.Rows.Add(new DiffRow { Left = i + k, Right = j + k, Kind = DiffKind.Changed });
                for (int k = pair; k < ra; k++) r.Rows.Add(new DiffRow { Left = i + k, Kind = DiffKind.Removed });
                for (int k = pair; k < rb; k++) r.Rows.Add(new DiffRow { Right = j + k, Kind = DiffKind.Added });
                r.Changed += pair; r.Removed += ra - pair; r.Added += rb - pair;
                i = i2; j = j2;
            }
            return r;
        }
        public static List<string> SplitLines(string s)
        {
            var res = new List<string>(); int st = 0;
            for (int i = 0; i < s.Length; i++) if (s[i] == '\n') { res.Add(s.Substring(st, i - st).TrimEnd('\r')); st = i + 1; }
            res.Add(s.Substring(st).TrimEnd('\r'));
            return res;
        }
    }

    // the side-by-side view; v1.2: a quiet toolbar (previous / next change, copy the change to the other side, refresh) and merging
    // into the open documents it compares (each copy is one undo step in that document; Ctrl+Z here undoes the last copy)
    public class DiffView : Grid
    {
        public readonly EditorView L = new EditorView { ReadOnly = true }, R = new EditorView { ReadOnly = true };
        public DiffResult Result { get; private set; }
        public readonly string LeftName, RightName;
        public readonly Document LeftDoc, RightDoc;   // v1.2: the open documents compared (null = a fixed text, like the saved file on disk)
        readonly string leftFixed, rightFixed;
        List<string> ll, rl; int leftVer = -1, rightVer = -1;
        class Copy { public Document Doc; public object Edit; }
        readonly Stack<Copy> merged = new Stack<Copy>();
        readonly Dictionary<int, WordSpans> words = new Dictionary<int, WordSpans>();   // v1.6: per changed row, made when it's drawn
        readonly ScrollBar vbar = new ScrollBar { Orientation = Orientation.Vertical };
        bool syncing; int curRow;
        public readonly TextBlock Summary = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(6, 0, 10, 0) };
        public Button ToLeftBtn, ToRightBtn, AllLeftBtn, AllRightBtn;
        public event Action Changed;   // after a copy or a refresh (the window updates its status bar)

        public DiffView(string leftName, string leftText, string rightName, string rightText, string fontFamily, double fontSize)
            : this(leftName, leftText, null, rightName, rightText, null, fontFamily, fontSize) { }
        public DiffView(string leftName, string leftText, Document leftDoc, string rightName, string rightText, Document rightDoc, string fontFamily, double fontSize)
        {
            LeftName = leftName; RightName = rightName; LeftDoc = leftDoc; RightDoc = rightDoc;
            leftFixed = leftDoc == null ? leftText : null; rightFixed = rightDoc == null ? rightText : null;
            foreach (var v in new[] { L, R }) { v.SetFont(fontFamily, fontSize); v.HighlightLine = false; }
            L.LineBack = i => i < Result.Rows.Count ? Back(Result.Rows[i].Kind, true) : null;
            R.LineBack = i => i < Result.Rows.Count ? Back(Result.Rows[i].Kind, false) : null;
            L.LineNo = i => i < Result.Rows.Count && Result.Rows[i].Left >= 0 ? (Result.Rows[i].Left + 1).ToString() : null;
            R.LineNo = i => i < Result.Rows.Count && Result.Rows[i].Right >= 0 ? (Result.Rows[i].Right + 1).ToString() : null;
            L.LineWords = i => { var w = WordsOf(i); return w != null ? w.Left : null; };
            R.LineWords = i => { var w = WordsOf(i); return w != null ? w.Right : null; };
            L.LineMark = i => MarkOf(i, true); R.LineMark = i => MarkOf(i, false);
            Build(leftText, rightText);

            ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) }); ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition());
            BuildBar();
            AddHeader(leftName, 0); AddHeader(rightName, 2);
            var line = new Border { Background = Ui.Res("Line") }; SetColumn(line, 1); SetRow(line, 1); SetRowSpan(line, 2); Children.Add(line);
            SetRow(L, 2); SetColumn(L, 0); SetRow(R, 2); SetColumn(R, 2); Children.Add(L); Children.Add(R);
            SetRow(vbar, 2); SetColumn(vbar, 3); Children.Add(vbar);
            L.VBar = vbar;
            vbar.Scroll += (s, e) => { L.ScrollToLine((int)vbar.Value, 0); };
            L.Scrolled += () => Sync(L, R); R.Scrolled += () => Sync(R, L);
            // the caret row is shared: clicking either side picks the change the toolbar acts on
            L.CaretMoved += () => Follow(L, R);
            R.CaretMoved += () => Follow(R, L);
        }
        void Follow(EditorView from, EditorView to)
        {
            if (syncing) return; syncing = true;
            curRow = from.CaretLine;
            int ln = Math.Min(curRow, to.Document.Text.LineCount - 1);
            to.Sels = new List<Sel> { new Sel(to.Document.Text.LineStart(ln), to.Document.Text.LineStart(ln)) }; to.Invalidate();
            syncing = false;
        }
        public int CurrentRow { get { return curRow; } }

        // v1.6: what differs inside a changed row (null = the whole line: not a changed row, too long, or too little in common)
        public WordSpans WordsOf(int row)
        {
            if (row < 0 || row >= Result.Rows.Count || Result.Rows[row].Kind != DiffKind.Changed) return null;
            WordSpans w; if (!words.TryGetValue(row, out w)) { w = WordDiff.Row(ll[Result.Rows[row].Left], rl[Result.Rows[row].Right]); words[row] = w; }
            return w;
        }
        // the sign in the gutter: - only on the left, + only on the right, ~ changed
        public string MarkOf(int row, bool left)
        {
            if (row < 0 || row >= Result.Rows.Count) return null;
            switch (Result.Rows[row].Kind)
            {
                case DiffKind.Removed: return left ? "-" : null;
                case DiffKind.Added: return left ? null : "+";
                case DiffKind.Changed: return "~";
            }
            return null;
        }

        // (re)computes the diff and the two lined-up texts
        void Build(string leftText, string rightText)
        {
            ll = Myers.SplitLines(leftText); rl = Myers.SplitLines(rightText);
            Result = Myers.Lines(ll, rl, false); words.Clear();
            var lsb = new StringBuilder(); var rsb = new StringBuilder();
            var rows = Result.Rows;
            for (int k = 0; k < rows.Count; k++)
            {
                if (k > 0) { lsb.Append('\n'); rsb.Append('\n'); }
                if (rows[k].Left >= 0) lsb.Append(ll[rows[k].Left]);
                if (rows[k].Right >= 0) rsb.Append(rl[rows[k].Right]);
            }
            L.Document = new Document(lsb.ToString()) { Eol = Eol.LF, ReadOnly = true }; R.Document = new Document(rsb.ToString()) { Eol = Eol.LF, ReadOnly = true };
            L.Document.Lang = Languages.ForFile(LeftName); R.Document.Lang = Languages.ForFile(RightName);
            if (LeftDoc != null) leftVer = LeftDoc.Text.Version;
            if (RightDoc != null) rightVer = RightDoc.Text.Version;
            Summary.Text = Result.Identical ? "The files are identical" : Result.Hunks + (Result.Hunks == 1 ? " difference" : " differences") + "   +" + Result.Added + "  -" + Result.Removed + "  ~" + Result.Changed;
        }
        public string LeftText { get { return LeftDoc != null ? LeftDoc.Text.GetText() : leftFixed; } }
        public string RightText { get { return RightDoc != null ? RightDoc.Text.GetText() : rightFixed; } }
        // compares again (keeping the caret row and the scroll position)
        public void Refresh()
        {
            int row = curRow, top = L.TopLine;
            Build(LeftText, RightText);
            row = Math.Max(0, Math.Min(row, Result.Rows.Count - 1));
            syncing = true; L.SetCaret(L.Document.Text.LineStart(row)); syncing = false; Follow(L, R);
            L.ScrollToLine(Math.Min(top, Math.Max(0, Result.Rows.Count - 1)), 0);
            UpdateBar();
            var h = Changed; if (h != null) h();
        }
        // after the compared documents were edited somewhere else
        public bool RefreshIfChanged()
        {
            if ((LeftDoc != null && LeftDoc.Text.Version != leftVer) || (RightDoc != null && RightDoc.Text.Version != rightVer)) { Refresh(); return true; }
            return false;
        }

        void BuildBar()
        {
            var bar = new DockPanel { Margin = new Thickness(8, 4, 8, 4) };
            var b = new Border { Child = bar }; b.SetResourceReference(Border.BackgroundProperty, "Chrome");
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            var prev = Ui.Ghost("Previous", "Previous change (Shift+F8)", () => Go(false), true);
            var next = Ui.Ghost("Next", "Next change (F8)", () => Go(true), true);
            ToLeftBtn = Ui.Ghost("Copy to left", LeftDoc != null ? "Copy this change to the left side (Alt+Left)" : "The left side is the saved file - it can't be changed here", () => { var h = CopyRequested; if (h != null) h(false); });
            ToRightBtn = Ui.Ghost("Copy to right", RightDoc != null ? "Copy this change to the right side (Alt+Right)" : "The right side is the saved file - it can't be changed here", () => { var h = CopyRequested; if (h != null) h(true); });
            AllLeftBtn = Ui.Ghost("All to left", LeftDoc != null ? "Copy every change to the left side, as one undo step (Ctrl+Alt+Left)" : "The left side is the saved file - it can't be changed here", () => { var h = CopyAllRequested; if (h != null) h(false); });
            AllRightBtn = Ui.Ghost("All to right", RightDoc != null ? "Copy every change to the right side, as one undo step (Ctrl+Alt+Right)" : "The right side is the saved file - it can't be changed here", () => { var h = CopyAllRequested; if (h != null) h(true); });
            var refresh = Ui.Ghost("Refresh", "Compare again", Refresh, true);
            foreach (var x in new[] { prev, next, ToLeftBtn, ToRightBtn, AllLeftBtn, AllRightBtn, refresh }) { x.Margin = new Thickness(2, 0, 0, 0); right.Children.Add(x); }
            DockPanel.SetDock(right, Dock.Right); bar.Children.Add(right);
            Summary.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            bar.Children.Add(Summary);
            SetColumnSpan(b, 4); Children.Add(b);
            UpdateBar();
        }
        public event Action<bool> CopyRequested;   // the window checks the target tab is still open, then calls CopyChange
        public event Action<bool> CopyAllRequested;   // v1.6: the same for CopyAll
        void UpdateBar()
        {
            if (ToLeftBtn == null) return;
            bool any = !Result.Identical;
            ToLeftBtn.IsEnabled = any && LeftDoc != null && !LeftDoc.ReadOnly; ToRightBtn.IsEnabled = any && RightDoc != null && !RightDoc.ReadOnly;
            AllLeftBtn.IsEnabled = ToLeftBtn.IsEnabled; AllRightBtn.IsEnabled = ToRightBtn.IsEnabled;
            foreach (var b in new[] { ToLeftBtn, ToRightBtn, AllLeftBtn, AllRightBtn }) ToolTipService.SetShowOnDisabled(b, true);
        }
        void AddHeader(string name, int col)
        {
            var b = new Border { Padding = new Thickness(14, 6, 10, 6) };   // v1.1: a quiet name row, no line
            b.SetResourceReference(Border.BackgroundProperty, "Chrome");
            var t = new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis }; t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            b.Child = t;
            SetRow(b, 1); SetColumn(b, col); if (col == 2) SetColumnSpan(b, 2); Children.Add(b);
        }
        static Brush Back(DiffKind k, bool left)
        {
            switch (k)
            {
                case DiffKind.Removed: return left ? EdColors.Removed : EdColors.Filler;
                case DiffKind.Added: return left ? EdColors.Filler : EdColors.Added;
                case DiffKind.Changed: return EdColors.Changed;
            }
            return null;
        }
        void Sync(EditorView from, EditorView to)
        {
            if (syncing) return; syncing = true;
            to.ScrollToLine(from.TopLine, 0); to.HOffset = from.HOffset; vbar.Value = from.TopLine;
            syncing = false;
        }
        // jumps to the next / previous hunk
        public void Go(bool next)
        {
            var rows = Result.Rows; int cur = curRow;
            if (next) { int k = cur; while (k < rows.Count && rows[k].Kind != DiffKind.Same) k++; while (k < rows.Count && rows[k].Kind == DiffKind.Same) k++; if (k < rows.Count) Jump(k); }
            else { int k = cur - 1; while (k >= 0 && rows[k].Kind != DiffKind.Same) k--; while (k >= 0 && rows[k].Kind == DiffKind.Same) k--; while (k > 0 && rows[k - 1].Kind != DiffKind.Same) k--; if (k >= 0) Jump(k); }
        }
        public void Jump(int row) { var p = L.Document.Text.LineStart(row); L.SetCaret(p); L.ScrollToLine(Math.Max(0, row - 5), 0); }

        // ---- v1.2: merge - copy the change under the caret to the other side
        // returns null when done, else why not
        public string CopyChange(bool toRight)
        {
            var target = toRight ? RightDoc : LeftDoc;
            var no = CantCopy(target, toRight); if (no != null) return no;
            RefreshIfChanged();
            var rows = Result.Rows;
            int cur = Math.Min(curRow, rows.Count - 1);
            if (cur < 0 || rows[cur].Kind == DiffKind.Same) return "Put the caret on a change first (F8 jumps to the next one).";
            int a = cur; while (a > 0 && rows[a - 1].Kind != DiffKind.Same) a--;
            int b = cur; while (b + 1 < rows.Count && rows[b + 1].Kind != DiffKind.Same) b++;
            var before = target.LastEdit;
            CopyRows(target, toRight, a, b);
            Remember(target, before);
            curRow = a;
            Refresh();
            return null;
        }
        // for Ctrl+Z here: which edit of which document the copy was
        void Remember(Document d, object before) { if (d.LastEdit != before) merged.Push(new Copy { Doc = d, Edit = d.LastEdit }); }
        string CantCopy(Document target, bool toRight)
        {
            if (target == null) return "The " + (toRight ? "right" : "left") + " side is the saved file - it can't be changed here.";
            return target.ReadOnly ? target.Name + " is read-only." : null;
        }
        // v1.6: every change to one side, as one undo step there (like CopyChange it only changes the open tab, never a file). From the
        // last change up, so the line numbers of the ones above stay right; lines that are the same aren't touched.
        public string CopyAll(bool toRight)
        {
            var target = toRight ? RightDoc : LeftDoc;
            var no = CantCopy(target, toRight); if (no != null) return no;
            RefreshIfChanged();
            if (Result.Identical) return "The two sides are the same - nothing to copy.";
            var rows = Result.Rows; var before = target.LastEdit;
            // the bookmarks stay with their rows: afterwards a row has the line number it has on the other side (none there = gone)
            var marks = new List<int>(target.Bookmarks); var kept = new List<int>();
            if (marks.Count > 0) foreach (var r in rows) { int t = toRight ? r.Right : r.Left, o = toRight ? r.Left : r.Right; if (t >= 0 && o >= 0 && target.HasBookmark(t)) kept.Add(o); }
            target.BeginGroup(null, null);
            try
            {
                for (int b = rows.Count - 1; b >= 0; b--)
                {
                    if (rows[b].Kind == DiffKind.Same) continue;
                    int a = b; while (a > 0 && rows[a - 1].Kind != DiffKind.Same) a--;
                    CopyRows(target, toRight, a, b); b = a;
                }
                if (marks.Count > 0) target.GroupBookmarks(marks, kept);
            }
            finally { target.EndGroup(null); }
            if (marks.Count > 0) target.SetBookmarks(kept);
            Remember(target, before);
            Refresh();
            return null;
        }
        // the rows a..b (one whole change) of the other side over the target's
        void CopyRows(Document target, bool toRight, int a, int b)
        {
            var rows = Result.Rows;
            var src = new List<string>(); int tStart = -1, tCount = 0;
            for (int k = a; k <= b; k++)
            {
                int si = toRight ? rows[k].Left : rows[k].Right, ti = toRight ? rows[k].Right : rows[k].Left;
                if (si >= 0) src.Add((toRight ? ll : rl)[si]);
                if (ti >= 0) { if (tStart < 0) tStart = ti; tCount++; }
            }
            if (tStart < 0)
            {
                // nothing on the target side: insert after the target line of the row above the change
                int prev = -1;
                for (int k = a - 1; k >= 0 && prev < 0; k--) prev = toRight ? rows[k].Right : rows[k].Left;
                tStart = prev + 1;
            }
            ReplaceLines(target, tStart, tCount, src);
        }
        public int MergeCount { get { return merged.Count; } }
        // Ctrl+Z in the compare tab: undoes the last copy in the document it went to
        public string UndoMerge()
        {
            // v1.6: only the copy itself - never typing done in that tab since. Copies already undone there are forgotten.
            while (merged.Count > 0 && !merged.Peek().Doc.HasEdit(merged.Peek().Edit)) merged.Pop();
            if (merged.Count == 0) return "Nothing to undo here.";
            var c = merged.Peek();
            if (c.Doc.LastEdit != c.Edit) return c.Doc.Name + " was edited after the copy - press Ctrl+Z in its tab to undo that first.";
            merged.Pop(); c.Doc.Undo(); Refresh();
            return null;
        }
        // replaces count lines from line start of d with lines (one undo step); lines past the end are appended
        public static void ReplaceLines(Document d, int start, int count, IList<string> lines)
        {
            var t = d.Text; string eol = d.EolText; int lc = t.LineCount;
            start = Math.Max(0, Math.Min(start, lc));
            count = Math.Max(0, Math.Min(count, lc - start));
            int pos, end; string ins;
            if (start + count < lc) { pos = t.LineStart(start); end = t.LineStart(start + count); ins = string.Concat(lines.Select(x => x + eol)); }
            else if (lines.Count == 0) { pos = start == 0 ? 0 : t.LineEnd(start - 1); end = t.Length; ins = ""; }
            else if (start < lc) { pos = t.LineStart(start); end = t.Length; ins = string.Join(eol, lines); }
            else { pos = t.Length; end = t.Length; ins = eol + string.Join(eol, lines); }
            d.Replace(pos, end - pos, ins);
        }
    }
}
