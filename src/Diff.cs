// Hallow Notes - compare two texts line by line: Myers' O(ND) diff in linear space (the "middle snake" split), then the two sides
// lined up with blank filler rows so equal lines sit next to each other, and a side-by-side view of two read-only editors that
// scroll together.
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

    // the side-by-side view
    public class DiffView : Grid
    {
        public readonly EditorView L = new EditorView { ReadOnly = true }, R = new EditorView { ReadOnly = true };
        public readonly DiffResult Result; public readonly string LeftName, RightName;
        readonly ScrollBar vbar = new ScrollBar { Orientation = Orientation.Vertical };
        bool syncing;
        public readonly TextBlock Summary = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };

        public DiffView(string leftName, string leftText, string rightName, string rightText, string fontFamily, double fontSize)
        {
            LeftName = leftName; RightName = rightName;
            var ll = Myers.SplitLines(leftText); var rl = Myers.SplitLines(rightText);
            Result = Myers.Lines(ll, rl, false);
            var lsb = new StringBuilder(); var rsb = new StringBuilder();
            var rows = Result.Rows;
            for (int k = 0; k < rows.Count; k++)
            {
                if (k > 0) { lsb.Append('\n'); rsb.Append('\n'); }
                if (rows[k].Left >= 0) lsb.Append(ll[rows[k].Left]);
                if (rows[k].Right >= 0) rsb.Append(rl[rows[k].Right]);
            }
            L.Document = new Document(lsb.ToString()) { Eol = Eol.LF, ReadOnly = true }; R.Document = new Document(rsb.ToString()) { Eol = Eol.LF, ReadOnly = true };
            var lang = Languages.ForFile(leftName); L.Document.Lang = lang; R.Document.Lang = Languages.ForFile(rightName);
            foreach (var v in new[] { L, R }) { v.SetFont(fontFamily, fontSize); v.HighlightLine = false; }
            L.LineBack = i => i < rows.Count ? Back(rows[i].Kind, true) : null;
            R.LineBack = i => i < rows.Count ? Back(rows[i].Kind, false) : null;
            L.LineNo = i => i < rows.Count && rows[i].Left >= 0 ? (rows[i].Left + 1).ToString() : null;
            R.LineNo = i => i < rows.Count && rows[i].Right >= 0 ? (rows[i].Right + 1).ToString() : null;

            ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) }); ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition());
            AddHeader(leftName, 0); AddHeader(rightName, 2);
            var line = new Border { Background = Ui.Res("Line") }; SetColumn(line, 1); SetRowSpan(line, 2); Children.Add(line);
            SetRow(L, 1); SetColumn(L, 0); SetRow(R, 1); SetColumn(R, 2); Children.Add(L); Children.Add(R);
            SetRow(vbar, 1); SetColumn(vbar, 3); Children.Add(vbar);
            L.VBar = vbar;
            vbar.Scroll += (s, e) => { L.ScrollToLine((int)vbar.Value, 0); };
            L.Scrolled += () => Sync(L, R); R.Scrolled += () => Sync(R, L);
            L.CaretMoved += () => { if (!syncing) { syncing = true; R.Sels = new List<Sel> { new Sel(R.Document.Text.LineStart(L.CaretLine), R.Document.Text.LineStart(L.CaretLine)) }; R.Invalidate(); syncing = false; } };
            Summary.Text = Result.Identical ? "The files are identical" : Result.Hunks + (Result.Hunks == 1 ? " difference" : " differences") + "   +" + Result.Added + "  -" + Result.Removed + "  ~" + Result.Changed;
        }
        void AddHeader(string name, int col)
        {
            var b = new Border { Padding = new Thickness(14, 6, 10, 6) };   // v1.1: a quiet name row, no line
            b.SetResourceReference(Border.BackgroundProperty, "Chrome");
            var t = new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis }; t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            b.Child = t;
            SetColumn(b, col); if (col == 2) SetColumnSpan(b, 2); Children.Add(b);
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
            var rows = Result.Rows; int cur = L.CaretLine;
            if (next) { int k = cur; while (k < rows.Count && rows[k].Kind != DiffKind.Same) k++; while (k < rows.Count && rows[k].Kind == DiffKind.Same) k++; if (k < rows.Count) Jump(k); }
            else { int k = cur - 1; while (k >= 0 && rows[k].Kind != DiffKind.Same) k--; while (k >= 0 && rows[k].Kind == DiffKind.Same) k--; while (k > 0 && rows[k - 1].Kind != DiffKind.Same) k--; if (k >= 0) Jump(k); }
        }
        void Jump(int row) { var p = L.Document.Text.LineStart(row); L.SetCaret(p); L.ScrollToLine(Math.Max(0, row - 5), 0); }
    }
}
