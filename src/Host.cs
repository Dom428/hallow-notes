// Hallow Notes - an editor with its scroll bars and the optional minimap (a tiny picture of the file; click or drag it to scroll).
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowNotes
{
    public class EditorHost : Grid
    {
        public readonly EditorView View = new EditorView();
        public readonly ScrollBar V = new ScrollBar { Orientation = Orientation.Vertical }, H = new ScrollBar { Orientation = Orientation.Horizontal };
        public readonly Minimap Map;
        readonly ColumnDefinition mapCol = new ColumnDefinition { Width = new GridLength(0) };
        public EditorHost()
        {
            Map = new Minimap(View);
            ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(mapCol); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition()); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Children.Add(View);
            SetColumn(Map, 1); Children.Add(Map);
            SetColumn(V, 2); Children.Add(V);
            SetRow(H, 1); Children.Add(H);
            View.VBar = V; View.HBar = H;
            V.Scroll += (s, e) => View.ScrollToVisible((int)Math.Round(V.Value));   // v1.5: the bar counts screen lines (folds)
            H.Scroll += (s, e) => View.HOffset = H.Value;
            View.Rendered += () => { if (mapCol.Width.Value > 0) Map.InvalidateVisual(); };
        }
        public bool MinimapOn
        {
            get { return mapCol.Width.Value > 0; }
            set { mapCol.Width = new GridLength(value ? 96 : 0); Map.Visibility = value ? Visibility.Visible : Visibility.Collapsed; if (value) Map.InvalidateVisual(); }
        }
    }

    public class Minimap : FrameworkElement
    {
        readonly EditorView view; const double RowH = 2.2, CharW = 1.1;
        readonly List<Tok> toks = new List<Tok>();
        public Minimap(EditorView v) { view = v; ClipToBounds = true; Cursor = Cursors.Arrow; }
        // v1.5: the minimap shows screen lines (a folded range is its header only), so it goes through the editor's line map
        int First(out int rows)
        {
            rows = (int)(ActualHeight / RowH);
            var m = view.Map; int lc = m.VisibleCount, vis = view.VisibleRows;
            if (lc <= rows) return 0;
            double frac = Math.Max(0, Math.Min(1, view.TopVisible / (double)Math.Max(1, lc - vis)));
            return (int)Math.Round(frac * (lc - rows));
        }
        protected override void OnRender(DrawingContext dc)
        {
            var d = view.Document; if (d == null) return;
            dc.DrawRectangle(EdColors.Gutter, null, new Rect(0, 0, ActualWidth, ActualHeight));
            int rows; int first = First(out rows);
            var m = view.Map;
            int last = Math.Min(m.VisibleCount, first + rows + 1);
            bool hl = d.Highlight;
            for (int vi = first; vi < last; vi++)
            {
                int ln = m.ToLine(vi);
                int s = d.Text.LineStart(ln), e = d.Text.LineEnd(ln);
                var t = d.Text.GetText(s, Math.Min(e - s, 160));
                if (t.Length == 0) continue;
                if (hl) d.Lex.Tokens(ln, t, toks); else toks.Clear();
                double y = (vi - first) * RowH;
                int col = 0, i = 0;
                while (i < t.Length)
                {
                    if (t[i] == ' ') { col++; i++; continue; }
                    if (t[i] == '\t') { col += d.TabSize - col % d.TabSize; i++; continue; }
                    int st = i, sc = col; TK k = Kind(i);
                    while (i < t.Length && t[i] != ' ' && t[i] != '\t' && Kind(i) == k) { i++; col++; }
                    var b = EdColors.Tok[(int)k] ?? EdColors.Text;
                    dc.PushOpacity(0.7); dc.DrawRectangle(b, null, new Rect(4 + sc * CharW, y, (i - st) * CharW, RowH - 0.6)); dc.Pop();
                    if (4 + col * CharW > ActualWidth) break;
                }
            }
            double vy = (view.TopVisible - first) * RowH;
            dc.DrawRoundedRectangle(EdColors.CurLine, null, new Rect(0, Math.Max(0, vy), ActualWidth, view.VisibleRows * RowH), 3, 3);   // v1.1: no frame
        }
        TK Kind(int i) { foreach (var t in toks) if (i >= t.Start && i < t.Start + t.Len) return t.Kind; return TK.Text; }
        void ScrollTo(Point p)
        {
            int rows; int first = First(out rows);
            int ln = first + (int)(p.Y / RowH) - view.VisibleRows / 2;
            view.ScrollToVisible(Math.Max(0, ln));
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { base.OnMouseLeftButtonDown(e); CaptureMouse(); ScrollTo(e.GetPosition(this)); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (IsMouseCaptured) ScrollTo(e.GetPosition(this)); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { base.OnMouseLeftButtonUp(e); ReleaseMouseCapture(); }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { base.OnMouseWheel(e); view.ScrollRows(-(e.Delta / 120) * 3); e.Handled = true; }
    }
}
