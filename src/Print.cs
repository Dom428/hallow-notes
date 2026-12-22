// Hallow Notes 1.4 - printing: the document in the editor's font (with the light theme's token colours, or black), optional line
// numbers and a header with the file name and "Page x of y". PrintLayout is the pure part (tabs, wrapping long lines, rows per page,
// pages) and is what the tests check; PrintJob draws a page (the preview and the printer get the same drawing); PrintWindow is the
// preview with the switches and a Print button that opens Windows' print dialog. Nothing is printed until that dialog says Print.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace HallowNotes
{
    // one printed row: part of a line (columns after tabs are expanded); First = the line's first row (gets the line number)
    public struct PrintRow { public int Line, Col, Len; public bool First; }

    public static class PrintLayout
    {
        public const double Margin = 60;   // DIPs (1/96 inch) around the page = 0.625 inch
        // tabs become spaces up to the next tab stop; kinds (one per character) are spread over the columns the same way
        public static string Expand(string line, int tab, byte[] kinds, out byte[] outKinds)
        {
            outKinds = null; if (tab < 1) tab = 4;
            if (line.IndexOf('\t') < 0) { outKinds = kinds; return line; }
            var sb = new System.Text.StringBuilder(line.Length + 16); var ok = kinds != null ? new List<byte>(line.Length + 16) : null;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i]; byte k = kinds != null && i < kinds.Length ? kinds[i] : (byte)0;
                if (c == '\t') { int n = tab - sb.Length % tab; sb.Append(' ', n); if (ok != null) for (int j = 0; j < n; j++) ok.Add(k); }
                else { sb.Append(c); if (ok != null) ok.Add(k); }
            }
            if (ok != null) outKinds = ok.ToArray();
            return sb.ToString();
        }
        public static string Expand(string line, int tab) { byte[] k; return Expand(line, tab, null, out k); }

        // a line cut into rows of at most cols characters: after the last space in the row when that's past half of it, else at cols
        // (never between the two halves of a surrogate pair)
        public static List<int[]> Wrap(string s, int cols)
        {
            var res = new List<int[]>(); if (cols < 1) cols = 1;
            int pos = 0;
            while (s.Length - pos > cols)
            {
                int len = cols;
                int sp = s.LastIndexOf(' ', pos + cols - 1, cols - 1);
                if (sp >= pos + cols / 2) len = sp + 1 - pos;
                else if (char.IsHighSurrogate(s[pos + len - 1])) len--;
                res.Add(new[] { pos, len }); pos += len;
            }
            res.Add(new[] { pos, s.Length - pos });
            return res;
        }

        // how many characters fit across and rows fit down the page
        public static void Fit(double pageW, double pageH, double margin, double lineH, double charW, double headerH, int gutterCols, out int cols, out int rows)
        {
            cols = Math.Max(1, (int)Math.Floor((pageW - 2 * margin) / charW + 1e-6) - gutterCols);
            rows = Math.Max(1, (int)Math.Floor((pageH - 2 * margin - headerH) / lineH + 1e-6));
        }
        // the line number column: the widest number and a space
        public static int GutterCols(int lineCount) { return lineCount.ToString(CultureInfo.InvariantCulture).Length + 1; }

        // every page's rows (an empty document is one empty page)
        public static List<PrintRow[]> Paginate(Func<int, string> expandedLine, int lineCount, int cols, int rowsPerPage)
        {
            var pages = new List<PrintRow[]>(); var cur = new List<PrintRow>(rowsPerPage);
            for (int ln = 0; ln < lineCount; ln++)
            {
                foreach (var seg in Wrap(expandedLine(ln) ?? "", cols))
                {
                    cur.Add(new PrintRow { Line = ln, Col = seg[0], Len = seg[1], First = seg[0] == 0 });
                    if (cur.Count == rowsPerPage) { pages.Add(cur.ToArray()); cur.Clear(); }
                }
            }
            if (cur.Count > 0 || pages.Count == 0) pages.Add(cur.ToArray());
            return pages;
        }
        public static string PageText(int page, int pages) { return "Page " + (page + 1) + " of " + pages; }
        // a page size that suits where the PC is (A4, or Letter in the US / Canada...) until a printer is chosen
        public static Size DefaultPage(bool metric) { return metric ? new Size(793.7, 1122.5) : new Size(816, 1056); }
    }

    // a document laid out for printing on pages of one size
    public class PrintJob
    {
        public readonly Document Doc; public readonly string Title;
        public bool LineNumbers, Header, Colour;
        public Size Page; public double Margin = PrintLayout.Margin;
        public Typeface Face, HeadFace; public double Em, LineH, CharW, HeaderH; public int Cols, Rows, Gutter, Lines;
        public List<PrintRow[]> Pages;
        static readonly Brush Black = Frozen("#1E1A26"), Grey = Frozen("#7D768C"), Rule = Frozen("#D9D4E2");
        static Brush[] tok;
        static Brush Frozen(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }

        public PrintJob(Document d, string title, string font, double size, Size page, bool lineNumbers, bool header, bool colour)
        {
            Doc = d; Title = title; LineNumbers = lineNumbers; Header = header; Colour = colour; Page = page;
            Face = new Typeface(new FontFamily(string.IsNullOrEmpty(font) ? EditorView.DefaultFont() : font), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            HeadFace = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            Em = Math.Max(6, Math.Min(36, size));
            if (tok == null) tok = EdColors.LightTok.Select(Frozen).ToArray();
            Layout();
        }
        FormattedText Text(string s, Typeface f, double em, Brush b) { return new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, f, em, b, 1.0); }
        public void Layout()
        {
            LineH = Math.Ceiling(Face.FontFamily.LineSpacing * Em * 100) / 100;
            CharW = Text("MMMMMMMMMM", Face, Em, Black).WidthIncludingTrailingWhitespace / 10;
            HeaderH = Header ? Math.Ceiling(Em * 1.4) + 14 : 0;
            Lines = BookmarkTools.RealLines(Doc.Text);
            Gutter = LineNumbers ? PrintLayout.GutterCols(Lines) : 0;
            PrintLayout.Fit(Page.Width, Page.Height, Margin, LineH, CharW, HeaderH, Gutter, out Cols, out Rows);
            var t = Doc.Text; int tab = Doc.TabSize;
            Pages = PrintLayout.Paginate(ln => PrintLayout.Expand(t.LineText(ln), tab), Lines, Cols, Rows);
        }
        public int PageCount { get { return Pages.Count; } }

        // one page, drawn the same for the preview and the printer
        public void Draw(DrawingContext dc, int page)
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(Page));
            if (page < 0 || page >= Pages.Count) return;
            double x = Margin, y = Margin, right = Page.Width - Margin;
            if (Header)
            {
                var hEm = Math.Max(8, Em * 0.92);
                var p = Text(PrintLayout.PageText(page, Pages.Count), HeadFace, hEm, Grey); p.TextAlignment = TextAlignment.Right;
                var name = Text(Title ?? "", HeadFace, hEm, Black); name.MaxTextWidth = Math.Max(10, right - x - p.Width - 24); name.MaxLineCount = 1; name.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(name, new Point(x, y));
                dc.DrawText(p, new Point(right, y));
                double ly = Math.Round(y + Math.Ceiling(hEm * 1.4) + 4) + 0.5;
                dc.DrawLine(new Pen(Rule, 1), new Point(x, ly), new Point(right, ly));
                y += HeaderH;
            }
            dc.PushClip(new RectangleGeometry(new Rect(Margin, y, Math.Max(0, Page.Width - 2 * Margin), Math.Max(0, Page.Height - Margin - y))));
            double textX = x + Gutter * CharW;
            int curLine = -1; string exp = null; byte[] kinds = null; var toks = new List<Tok>();
            bool colour = Colour && Doc.Highlight;
            foreach (var r in Pages[page])
            {
                if (r.Line != curLine)
                {
                    curLine = r.Line; var raw = Doc.Text.LineText(r.Line); byte[] k = null;
                    if (colour)
                    {
                        Doc.Lex.Tokens(r.Line, raw, toks); k = new byte[raw.Length];
                        foreach (var tk in toks) for (int i = tk.Start; i < tk.Start + tk.Len && i < k.Length; i++) k[i] = (byte)tk.Kind;
                    }
                    exp = PrintLayout.Expand(raw, Doc.TabSize, k, out kinds);
                }
                if (LineNumbers && r.First)
                {
                    var n = Text((r.Line + 1).ToString(CultureInfo.InvariantCulture), Face, Em * 0.9, Grey);
                    dc.DrawText(n, new Point(textX - CharW - n.WidthIncludingTrailingWhitespace, y + (LineH - n.Height) / 2));
                }
                if (r.Len > 0)
                {
                    var ft = Text(exp.Substring(r.Col, r.Len), Face, Em, Black);
                    if (kinds != null)
                        for (int i = 0; i < r.Len; )
                        {
                            byte kk = kinds[r.Col + i]; int j = i + 1;
                            while (j < r.Len && kinds[r.Col + j] == kk) j++;
                            if (kk > 0 && kk < tok.Length) ft.SetForegroundBrush(tok[kk], i, j - i);
                            i = j;
                        }
                    dc.DrawText(ft, new Point(textX, y));
                }
                y += LineH;
            }
            dc.Pop();
        }
        public DocumentPaginator Paginator() { return new Pager(this); }

        class Pager : DocumentPaginator
        {
            readonly PrintJob job;
            public Pager(PrintJob j) { job = j; }
            public override bool IsPageCountValid { get { return true; } }
            public override int PageCount { get { return job.PageCount; } }
            public override Size PageSize { get { return job.Page; } set { job.Page = value; job.Layout(); } }
            public override IDocumentPaginatorSource Source { get { return null; } }
            public override DocumentPage GetPage(int pageNumber)
            {
                var v = new DrawingVisual();
                using (var dc = v.RenderOpen()) job.Draw(dc, pageNumber);
                var r = new Rect(job.Page);
                return new DocumentPage(v, job.Page, r, r);
            }
        }
    }

    // a page drawn at its real size (put in a Viewbox to fit)
    public class PageView : FrameworkElement
    {
        public PrintJob Job; public int Page;
        protected override Size MeasureOverride(Size s) { return Job != null ? Job.Page : new Size(); }
        protected override void OnRender(DrawingContext dc) { if (Job != null) Job.Draw(dc, Page); }
    }

    // the preview: switches for line numbers / header / colours, page by page, Print (Windows' print dialog), Close
    public class PrintWindow : Window
    {
        readonly MainWindow w; readonly NotesSettings S; readonly Document doc; readonly string title;
        public PrintJob Job; public int Page;
        readonly PageView view = new PageView(); readonly TextBlock pageText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), MinWidth = 86, TextAlignment = TextAlignment.Center };
        Button prevBtn, nextBtn;
        public PrintWindow(MainWindow owner, Document d, string name)
        {
            w = owner; S = owner.S; doc = d; title = name;
            Title = "Print - " + name; Width = 900; Height = 760; MinWidth = 560; MinHeight = 420; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Ui.Prepare(this); SetResourceReference(BackgroundProperty, "Bg");
            var root = new DockPanel();
            // the bar: switches on the left, pages in the middle, Print / Close on the right
            var bar = new Grid { Margin = new Thickness(16, 8, 12, 8) };
            bar.ColumnDefinitions.Add(new ColumnDefinition()); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var opts = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            Action<string, bool, Action<bool>> sw = (text, on, set) => { var c = Ui.Switch(text, on, b => { set(b); w.SaveSettingsSoon(); Rebuild(); }); c.Margin = new Thickness(0, 2, 18, 2); opts.Children.Add(c); };
            sw("Line numbers", S.PrintLineNumbers, b => S.PrintLineNumbers = b);
            sw("Header", S.PrintHeader, b => S.PrintHeader = b);
            sw("Colours", S.PrintColour, b => S.PrintColour = b);
            bar.Children.Add(opts);
            var pages = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
            prevBtn = Ui.Ghost("Previous page", "Previous page (Page Up)", () => Go(Page - 1), true); nextBtn = Ui.Ghost("Next page", "Next page (Page Down)", () => Go(Page + 1), true);
            pageText.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            pages.Children.Add(prevBtn); pages.Children.Add(pageText); pages.Children.Add(nextBtn);
            Grid.SetColumn(pages, 1); bar.Children.Add(pages);
            var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var print = Ui.Btn("Print...", "Choose a printer and print (Ctrl+P)", PrintNow); print.SetResourceReference(StyleProperty, "Accent");
            var close = Ui.Btn("Close", "Close (Esc)", Close); close.Margin = new Thickness(6, 0, 0, 0);
            acts.Children.Add(print); acts.Children.Add(close);
            Grid.SetColumn(acts, 2); bar.Children.Add(acts);
            var top = new Border { Child = bar }; top.SetResourceReference(Border.BackgroundProperty, "Chrome");
            DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
            // the page, as big as fits, on white paper with a soft shadow
            var paper = new Border { Background = Brushes.White, Child = view, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 2, Opacity = Look.IsLight ? 0.18 : 0.5, Color = Colors.Black } };
            var box = new Viewbox { Child = paper, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Margin = new Thickness(28, 20, 28, 24) };
            root.Children.Add(box);
            Content = root;
            PreviewKeyDown += (o, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Escape) { Close(); e.Handled = true; }
                else if (e.Key == System.Windows.Input.Key.PageDown || e.Key == System.Windows.Input.Key.Right) { Go(Page + 1); e.Handled = true; }
                else if (e.Key == System.Windows.Input.Key.PageUp || e.Key == System.Windows.Input.Key.Left) { Go(Page - 1); e.Handled = true; }
                else if (e.Key == System.Windows.Input.Key.P && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0) { PrintNow(); e.Handled = true; }
            };
            Rebuild();
        }
        public static Size StartPage() { try { return PrintLayout.DefaultPage(RegionInfo.CurrentRegion.IsMetric); } catch { return PrintLayout.DefaultPage(true); } }
        PrintJob Make(Size page) { return new PrintJob(doc, title, S.FontFamily, S.FontSize, page, S.PrintLineNumbers, S.PrintHeader, S.PrintColour); }
        public void Rebuild()
        {
            var size = Job != null ? Job.Page : (w.SnapMode ? PrintLayout.DefaultPage(false) : StartPage());
            Job = Make(size); view.Job = Job; Go(Math.Min(Page, Job.PageCount - 1));
            view.InvalidateMeasure();
        }
        public void Go(int page)
        {
            Page = Math.Max(0, Math.Min(Job.PageCount - 1, page)); view.Page = Page; view.InvalidateVisual();
            pageText.Text = PrintLayout.PageText(Page, Job.PageCount);
            prevBtn.IsEnabled = Page > 0; nextBtn.IsEnabled = Page < Job.PageCount - 1;
        }
        // Windows' print dialog; the pages are laid out again for the paper that printer uses
        void PrintNow()
        {
            if (w.SnapMode || Paths.TestMode) return;
            try
            {
                var dlg = new PrintDialog { UserPageRangeEnabled = false };
                if (dlg.ShowDialog() != true) return;
                var size = new Size(dlg.PrintableAreaWidth, dlg.PrintableAreaHeight);
                if (size.Width < 200 || size.Height < 200) size = Job.Page;
                var job = Make(size);
                dlg.PrintDocument(job.Paginator(), "Hallow Notes - " + title);
                w.Msg("Sent " + job.PageCount + (job.PageCount == 1 ? " page" : " pages") + " to the printer");
                Close();
            }
            catch (Exception e) { MessageBox.Show(this, "Couldn't print: " + Crash.NoPaths(e.Message), "Hallow Notes", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
    }
}
