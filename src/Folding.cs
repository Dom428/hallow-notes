// Hallow Notes 1.5 - code folding. Fold ranges come from the lexer: braces / brackets (and #region) counted only in punctuation
// tokens, so a "{" in a string or a comment never folds; tags in XML / HTML; headings in Markdown; [sections] in INI / TOML;
// indentation for Python, YAML, Ruby, Lua, SQL, Batch, Makefile and Dockerfile; and every comment / string / code fence that spans
// lines (the lexer's line state). A range is (header line, last hidden line): folding it hides the lines after the header.
// Each line's fold facts (opens, closes, indent, heading level) are cached and only made again for lines whose text or lexer state
// changed, so one range is a short integer walk and every range of a 100,000-line file is a few milliseconds.
// LineMap is the visible-line map: logical lines <-> screen lines when some ranges are folded. Everything in the editor that walks
// lines (drawing, scrolling, the scroll bar, caret up / down, page up / down, clicks, go to line, find, bookmarks, the minimap) goes
// through it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowNotes
{
    public enum FoldStyle { None, Braces, Indent, Tags, Headings, Sections }

    public struct FoldRange
    {
        public int Header, End, Depth;   // lines Header+1..End are hidden when it's folded; Depth 0 = outermost
        public FoldRange(int h, int e, int d) { Header = h; End = e; Depth = d; }
        public override string ToString() { return Header + "-" + End; }
    }

    // ---- the visible-line map: sorted, separate hidden intervals and a running count of hidden lines (binary searches only)
    public sealed class LineMap
    {
        readonly int lineCount; readonly int[] hs, he, cum, vh;   // first / last hidden line, hidden lines before interval k, visible index of its header
        static readonly int[] None = new int[0];
        public int LineCount { get { return lineCount; } }
        public int VisibleCount { get { return lineCount - (hs.Length == 0 ? 0 : cum[hs.Length - 1] + he[hs.Length - 1] - hs[hs.Length - 1] + 1); } }
        public int Intervals { get { return hs.Length; } }
        public bool Any { get { return hs.Length > 0; } }
        public static LineMap Identity(int lines) { return new LineMap(lines, null); }
        // hidden: (first, last) pairs; overlapping / touching / nested ones are merged, line 0 is never hidden
        public LineMap(int lines, IEnumerable<KeyValuePair<int, int>> hidden)
        {
            lineCount = Math.Max(1, lines);
            if (hidden == null) { hs = he = cum = vh = None; return; }
            var list = hidden.Where(p => p.Value >= p.Key).Select(p => new KeyValuePair<int, int>(Math.Max(1, p.Key), Math.Min(lineCount - 1, p.Value))).Where(p => p.Value >= p.Key).OrderBy(p => p.Key).ToList();
            var a = new List<int>(); var b = new List<int>();
            foreach (var p in list)
            {
                int n = a.Count;
                if (n > 0 && p.Key <= b[n - 1] + 1) { if (p.Value > b[n - 1]) b[n - 1] = p.Value; continue; }
                a.Add(p.Key); b.Add(p.Value);
            }
            hs = a.ToArray(); he = b.ToArray(); cum = new int[hs.Length]; vh = new int[hs.Length];
            int sum = 0;
            for (int k = 0; k < hs.Length; k++) { cum[k] = sum; vh[k] = hs[k] - 1 - sum; sum += he[k] - hs[k] + 1; }
        }
        // the last interval starting at or before line (-1: none)
        int At(int line)
        {
            int lo = 0, hi = hs.Length - 1, r = -1;
            while (lo <= hi) { int m = (lo + hi) >> 1; if (hs[m] <= line) { r = m; lo = m + 1; } else hi = m - 1; }
            return r;
        }
        public bool IsHidden(int line) { if (hs.Length == 0) return false; int k = At(line); return k >= 0 && line <= he[k]; }
        // the visible index of a line (a hidden line counts as its fold's header)
        public int ToVisible(int line)
        {
            if (hs.Length == 0) return line;
            int k = At(line); if (k < 0) return line;
            if (line <= he[k]) return vh[k];
            return line - cum[k] - (he[k] - hs[k] + 1);
        }
        // the line shown at a visible index (clamped)
        public int ToLine(int visible)
        {
            if (visible <= 0) return 0;
            int vc = VisibleCount; if (visible >= vc) visible = vc - 1;
            if (hs.Length == 0) return visible;
            // intervals whose header is above this visible index are all before it
            int lo = 0, hi = vh.Length - 1, m0 = 0;
            while (lo <= hi) { int m = (lo + hi) >> 1; if (vh[m] < visible) { m0 = m + 1; lo = m + 1; } else hi = m - 1; }
            if (m0 == 0) return visible;
            return visible + cum[m0 - 1] + he[m0 - 1] - hs[m0 - 1] + 1;
        }
        // the first visible line after line (-1: none)
        public int NextVisible(int line)
        {
            int l = line + 1; if (l >= lineCount) return -1;
            if (hs.Length == 0) return l;
            int k = At(l); if (k >= 0 && l <= he[k]) l = he[k] + 1;
            return l < lineCount ? l : -1;
        }
        // the last visible line before line (-1: none)
        public int PrevVisible(int line)
        {
            int l = line - 1; if (l < 0) return -1;
            if (hs.Length == 0) return l;
            int k = At(l); if (k >= 0 && l <= he[k]) l = hs[k] - 1;
            return l;
        }
        // the line itself, or the header of the fold hiding it
        public int Shown(int line) { if (hs.Length == 0) return line; int k = At(line); return k >= 0 && line <= he[k] ? hs[k] - 1 : line; }
        // the last line of the block a visible line stands for (itself, or the end of the fold that starts after it)
        public int BlockEnd(int line) { if (hs.Length == 0) return line; int k = At(line + 1); return k >= 0 && hs[k] == line + 1 ? he[k] : line; }
    }

    // ---- one document's folds
    public sealed class Folding
    {
        struct LineFacts { public bool Valid, Blank; public int State; public short Opens, Closes, Indent; public byte Level; public sbyte Region; }
        readonly Document doc;
        readonly List<LineFacts> facts = new List<LineFacts>();
        Language factsLang; int factsTab = -1; FoldStyle factsStyle;
        readonly List<int> folded = new List<int>();   // folded header lines, sorted
        LineMap map; bool mapDirty = true;
        List<FoldRange> all; int allVersion = -1;
        readonly List<Tok> toks = new List<Tok>();
        public event Action Changed;
        public int ComputedLines;   // tests: line facts made since the last reset
        public double LastMapMs;

        public Folding(Document d) { doc = d; }

        public static FoldStyle StyleFor(Language l)
        {
            if (l == null || l.Lexer == null) return FoldStyle.None;
            switch (l.Name)
            {
                case "XML / HTML": return FoldStyle.Tags;
                case "Markdown": return FoldStyle.Headings;
                case "INI": case "TOML": return FoldStyle.Sections;
                case "Python": case "YAML": case "Ruby": case "Lua": case "SQL": case "Batch": case "Makefile": case "Dockerfile": return FoldStyle.Indent;
            }
            return FoldStyle.Braces;   // C-like languages, JSON, CSS, PowerShell, shell, Perl, PHP... and user-defined languages
        }
        public FoldStyle Style { get { return doc.IsLarge ? FoldStyle.None : StyleFor(doc.Lang); } }
        public bool Enabled { get { return Style != FoldStyle.None; } }
        public IList<int> Folded { get { Check(); return folded.AsReadOnly(); } }
        public bool IsFolded(int header) { Check(); return folded.BinarySearch(header) >= 0; }

        // the language, its lexer or the tab width changed: every cached fact is stale (folds whose header still folds are kept)
        void Check()
        {
            var st = Style;
            if (doc.Lang == factsLang && doc.TabSize == factsTab && st == factsStyle) return;
            facts.Clear(); factsLang = doc.Lang; factsTab = doc.TabSize; factsStyle = st; mapDirty = true; allVersion = -1;
            if (st == FoldStyle.None) folded.Clear();
        }
        public void Reset() { facts.Clear(); factsLang = null; folded.Clear(); mapDirty = true; allVersion = -1; ComputedLines = 0; }

        // ---- edits: the facts and the folded headers move with the lines (like bookmarks)
        public void OnChange(ChangeInfo c)
        {
            allVersion = -1;
            if (c.LinesInserted == 0 && c.LinesRemoved == 0 && c.Line < facts.Count && folded.Count > 0)
            {
                // typing inside one line: the map stays unless this line's facts (or the lines after it) changed
                var old = facts[c.Line];
                facts[c.Line] = new LineFacts();
                if (!old.Valid || doc.Lex.Relexed > 1 || !Same(old, Facts(c.Line))) mapDirty = true;
                return;
            }
            if (c.Line < facts.Count)
            {
                facts[c.Line] = new LineFacts();
                int from = c.Line + 1, rem = Math.Min(c.LinesRemoved, Math.Max(0, facts.Count - from));
                if (rem > 0) facts.RemoveRange(from, rem);
                if (c.LinesInserted > 0 && from <= facts.Count) facts.InsertRange(from, Enumerable.Repeat(new LineFacts(), c.LinesInserted));
            }
            if (c.LinesInserted == 0 && c.LinesRemoved == 0) { if (folded.Count > 0) mapDirty = true; return; }
            mapDirty = true;
            if (folded.Count == 0) return;
            bool pushed = c.RemovedLen == 0 && c.Line < doc.Text.LineCount && doc.Text.LineStart(c.Line) == c.Pos;
            bool cut = c.RemovedLen > 0 && c.LinesRemoved > 0 && c.Line < doc.Text.LineCount && doc.Text.LineStart(c.Line) == c.Pos;   // whole lines from the start of c.Line removed
            var res = new List<int>(folded.Count);
            foreach (var h in folded)
            {
                if (pushed && h == c.Line) { res.Add(h + c.LinesInserted); continue; }
                if (cut && h == c.Line) continue;   // the header line itself was cut
                if (h <= c.Line) { res.Add(h); continue; }
                if (h <= c.Line + c.LinesRemoved) continue;   // its line was removed
                res.Add(h + c.LinesInserted - c.LinesRemoved);
            }
            folded.Clear(); folded.AddRange(res.Where(h => h >= 0 && h < doc.Text.LineCount).Distinct().OrderBy(h => h));
        }
        static bool Same(LineFacts a, LineFacts b) { return a.Opens == b.Opens && a.Closes == b.Closes && a.Indent == b.Indent && a.Level == b.Level && a.Region == b.Region && a.Blank == b.Blank; }

        // ---- one line's facts (cached; made again when the line's text or its starting lexer state changed)
        LineFacts Facts(int line)
        {
            int state = doc.Lex.StateAt(line);
            if (line < facts.Count) { var f = facts[line]; if (f.Valid && f.State == state) return f; }
            var nf = Make(line, state);
            while (facts.Count <= line) facts.Add(new LineFacts());
            facts[line] = nf;
            return nf;
        }
        LineFacts Make(int line, int state)
        {
            ComputedLines++;
            var f = new LineFacts { Valid = true, State = state, Indent = -1 };
            int s = doc.Text.LineStart(line), e = doc.Text.LineEnd(line);
            var text = doc.Text.GetText(s, Math.Min(e - s, 100000));
            int k = 0; while (k < text.Length && (text[k] == ' ' || text[k] == '\t')) k++;
            f.Blank = k == text.Length;
            var st = factsStyle;
            var lx = doc.Lang != null ? doc.Lang.Lexer : null;
            bool inSpan = lx != null && lx.InSpan(state);
            if (st == FoldStyle.Indent)
            {
                if (!f.Blank && !inSpan) { int col = 0; for (int i = 0; i < k; i++) col += text[i] == '\t' ? doc.TabSize - col % doc.TabSize : 1; f.Indent = (short)Math.Min(col, 30000); }
                return f;
            }
            if (f.Blank) return f;
            doc.Lex.Tokens(line, text, toks);
            if (st == FoldStyle.Braces)
            {
                int depth = 0, opens = 0, closes = 0;
                foreach (var t in toks)
                {
                    if (t.Kind == TK.Punct && t.Len == 1)
                    {
                        char c = text[t.Start];
                        if (c == '{' || c == '[') { depth++; opens++; }
                        else if (c == '}' || c == ']') { if (depth > 0) { depth--; opens--; } else closes++; }
                    }
                    else if (t.Kind == TK.Preproc)
                    {
                        var p = text.Substring(t.Start, t.Len).TrimStart();
                        if (p.StartsWith("#region") || p.StartsWith("#pragma region")) f.Region = 1;
                        else if (p.StartsWith("#endregion") || p.StartsWith("#pragma endregion")) f.Region = -1;
                    }
                }
                f.Opens = (short)Math.Min(opens, 30000); f.Closes = (short)Math.Min(closes, 30000);
            }
            else if (st == FoldStyle.Tags)
            {
                int depth = 0, opens = 0, closes = 0; bool voidTag = false;
                foreach (var t in toks)
                {
                    if (t.Kind != TK.Tag) continue;
                    if (t.Len >= 2 && text[t.Start] == '<' && text[t.Start + 1] == '/') { if (depth > 0) { depth--; opens--; } else closes++; continue; }
                    if (t.Len == 2 && text[t.Start] == '/' && text[t.Start + 1] == '>') { if (voidTag) { voidTag = false; continue; } if (depth > 0) { depth--; opens--; } else closes++; continue; }
                    if (t.Len >= 2 && text[t.Start] == '<' && text[t.Start + 1] != '!' && text[t.Start + 1] != '?')
                    {
                        var name = text.Substring(t.Start + 1, t.Len - 1).ToLowerInvariant();
                        voidTag = VoidTags.Contains(name);
                        if (!voidTag) { depth++; opens++; }
                    }
                }
                f.Opens = (short)Math.Min(opens, 30000); f.Closes = (short)Math.Min(closes, 30000);
            }
            else if (st == FoldStyle.Headings)
            {
                if (toks.Count > 0 && toks[0].Kind == TK.Heading && !inSpan) { int h = k; while (h < text.Length && text[h] == '#') h++; f.Level = (byte)Math.Max(1, Math.Min(6, h - k)); }
            }
            else if (st == FoldStyle.Sections)
            {
                if (toks.Count > 0 && toks[0].Kind == TK.Section) f.Level = 1;
            }
            return f;
        }
        static readonly HashSet<string> VoidTags = new HashSet<string> { "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr", "!doctype" };

        bool SpanStarts(int line)
        {
            var lx = doc.Lang != null ? doc.Lang.Lexer : null;
            if (lx == null || line + 1 >= doc.Text.LineCount) return false;
            return !lx.InSpan(doc.Lex.StateAt(line)) && lx.InSpan(doc.Lex.StateAt(line + 1));
        }
        // a header's own (kind-specific) end, before the "a closing line that is a header itself stays visible" rule; -1 = none
        int RawEnd(int h, bool wantSpan)
        {
            int n = doc.Text.LineCount; if (h < 0 || h >= n - 1) return -1;
            var st = factsStyle; var fh = Facts(h); int best = -1;
            if (st == FoldStyle.Braces || st == FoldStyle.Tags)
            {
                if (fh.Opens > 0)
                {
                    int d = fh.Opens, j = h + 1;
                    for (; j < n; j++) { var fj = Facts(j); int m = d - fj.Closes; if (m <= 0) break; d = m + fj.Opens; }
                    best = Math.Max(best, Math.Min(j, n - 1));
                }
                if (fh.Region > 0)
                {
                    int d = 1, j = h + 1;
                    for (; j < n; j++) { var r = Facts(j).Region; if (r > 0) d++; else if (r < 0 && --d == 0) break; }
                    best = Math.Max(best, Math.Min(j, n - 1));
                }
            }
            else if (st == FoldStyle.Indent)
            {
                if (fh.Indent >= 0)
                {
                    int last = -1;
                    for (int j = h + 1; j < n; j++) { var fj = Facts(j); if (fj.Indent < 0) continue; if (fj.Indent <= fh.Indent) break; last = j; }
                    best = Math.Max(best, last);
                }
            }
            else if (st == FoldStyle.Headings || st == FoldStyle.Sections)
            {
                if (fh.Level > 0)
                {
                    int last = -1;
                    for (int j = h + 1; j < n; j++) { var fj = Facts(j); if (fj.Level > 0 && fj.Level <= fh.Level) break; if (!fj.Blank) last = j; }
                    best = Math.Max(best, last);
                }
            }
            if (wantSpan && SpanStarts(h))
            {
                var lx = doc.Lang.Lexer; int j = h + 1;
                while (j < n - 1 && lx.InSpan(doc.Lex.StateAt(j + 1))) j++;
                best = Math.Max(best, j);
            }
            return best;
        }
        // could this line start a fold? (cheap: looks at this line and the next one only - used for the gutter markers)
        public bool IsHeader(int line)
        {
            Check(); if (factsStyle == FoldStyle.None) return false;
            int n = doc.Text.LineCount; if (line < 0 || line >= n - 1) return false;
            var f = Facts(line); var st = factsStyle;
            if (st == FoldStyle.Braces || st == FoldStyle.Tags)
            {
                if (f.Region > 0) return true;
                if (f.Opens > 0) { var g = Facts(line + 1); if (!(g.Closes >= f.Opens && Opener(line + 1))) return true; }
            }
            else if (st == FoldStyle.Indent)
            {
                if (f.Indent >= 0)
                    for (int j = line + 1; j < n && j < line + 2000; j++) { var g = Facts(j); if (g.Indent < 0) continue; if (g.Indent > f.Indent) return true; break; }
            }
            else if (f.Level > 0)
            {
                for (int j = line + 1; j < n && j < line + 2000; j++) { var g = Facts(j); if (g.Level > 0 && g.Level <= f.Level) break; if (!g.Blank) return true; }
            }
            return SpanStarts(line) && EndOf(line) > line;
        }
        // a line that opens a fold of its own (so a range that closes on it ends just before it: "} else {")
        bool Opener(int line)
        {
            var f = Facts(line); var st = factsStyle;
            if (st == FoldStyle.Braces || st == FoldStyle.Tags) return f.Opens > 0 || f.Region > 0;
            return false;   // indent / headings / sections never end on a line of their own
        }
        // the last line a fold starting at this header hides (-1: the line doesn't fold)
        public int EndOf(int h)
        {
            Check(); if (factsStyle == FoldStyle.None) return -1;
            int e = RawEnd(h, true);
            if (e <= h) return -1;
            if ((factsStyle == FoldStyle.Braces || factsStyle == FoldStyle.Tags) && !SpanStarts(h) && Opener(e)) e--;
            return e > h ? e : -1;
        }

        // ---- every range in the document (cached for the text version; one pass with a stack for each kind)
        public List<FoldRange> All()
        {
            Check();
            if (allVersion == doc.Text.Version && all != null) return all;
            var res = new List<FoldRange>();
            if (factsStyle != FoldStyle.None)
            {
                int n = doc.Text.LineCount;
                var ends = new Dictionary<int, int>();
                Action<int, int> put = (h, e) => { int old; if (e > h && (!ends.TryGetValue(h, out old) || e > old)) ends[h] = e; };
                var st = factsStyle;
                if (st == FoldStyle.Braces || st == FoldStyle.Tags)
                {
                    var stack = new List<KeyValuePair<int, int>>();   // (header, base depth)
                    var regions = new List<int>();
                    int depth = 0;
                    for (int i = 0; i < n; i++)
                    {
                        var f = Facts(i);
                        int m = Math.Max(0, depth - f.Closes);
                        if (f.Closes > 0) while (stack.Count > 0 && stack[stack.Count - 1].Value >= m) { put(stack[stack.Count - 1].Key, i); stack.RemoveAt(stack.Count - 1); }
                        depth = m + f.Opens;
                        if (f.Opens > 0) stack.Add(new KeyValuePair<int, int>(i, m));
                        if (f.Region > 0) regions.Add(i);
                        else if (f.Region < 0 && regions.Count > 0) { put(regions[regions.Count - 1], i); regions.RemoveAt(regions.Count - 1); }
                    }
                    foreach (var p in stack) put(p.Key, n - 1);
                    foreach (var r in regions) put(r, n - 1);
                }
                else if (st == FoldStyle.Indent)
                {
                    var stack = new List<KeyValuePair<int, int>>();   // (line, indent)
                    var lastBelow = new List<int>();                  // the last deeper line seen under each stacked line
                    for (int i = 0; i < n; i++)
                    {
                        var f = Facts(i); if (f.Indent < 0) continue;
                        while (stack.Count > 0 && stack[stack.Count - 1].Value >= f.Indent) { int k = stack.Count - 1; put(stack[k].Key, lastBelow[k]); stack.RemoveAt(k); lastBelow.RemoveAt(k); }
                        for (int k = 0; k < lastBelow.Count; k++) lastBelow[k] = i;
                        stack.Add(new KeyValuePair<int, int>(i, f.Indent)); lastBelow.Add(-1);
                    }
                    for (int k = 0; k < stack.Count; k++) put(stack[k].Key, lastBelow[k]);
                }
                else
                {
                    var stack = new List<KeyValuePair<int, int>>();   // (heading line, level)
                    var lastText = new List<int>();
                    for (int i = 0; i < n; i++)
                    {
                        var f = Facts(i);
                        if (f.Level > 0)
                        {
                            while (stack.Count > 0 && stack[stack.Count - 1].Value >= f.Level) { int k = stack.Count - 1; put(stack[k].Key, lastText[k]); stack.RemoveAt(k); lastText.RemoveAt(k); }
                            for (int k = 0; k < lastText.Count; k++) lastText[k] = i;
                            stack.Add(new KeyValuePair<int, int>(i, f.Level)); lastText.Add(-1);
                        }
                        else if (!f.Blank) for (int k = 0; k < lastText.Count; k++) lastText[k] = i;
                    }
                    for (int k = 0; k < stack.Count; k++) put(stack[k].Key, lastText[k]);
                }
                // comments / strings / fences over several lines
                var lx = doc.Lang.Lexer;
                for (int i = 0; i < n - 1; i++)
                {
                    if (!SpanStarts(i)) continue;
                    int j = i + 1; while (j < n - 1 && lx.InSpan(doc.Lex.StateAt(j + 1))) j++;
                    put(i, j);
                    i = j - 1;
                }
                // a range that closes on a line opening a fold of its own ends just before it ("} else {")
                var keys = ends.Keys.OrderBy(h => h).ToList();
                var spans = new HashSet<int>();
                foreach (var h in keys) if (SpanStarts(h)) spans.Add(h);
                foreach (var h in keys)
                {
                    int e = ends[h];
                    if ((st == FoldStyle.Braces || st == FoldStyle.Tags) && !spans.Contains(h) && Opener(e)) e--;
                    if (e > h) res.Add(new FoldRange(h, e, 0));
                }
                // depth: how many ranges contain it
                var open = new List<int>();
                for (int i = 0; i < res.Count; i++)
                {
                    var r = res[i];
                    while (open.Count > 0 && res[open[open.Count - 1]].End < r.Header) open.RemoveAt(open.Count - 1);
                    r.Depth = open.Count; res[i] = r;
                    open.Add(i);
                }
            }
            all = res; allVersion = doc.Text.Version;
            return res;
        }
        // the innermost range around a line (or starting on it); null when there's none
        public FoldRange? Around(int line)
        {
            FoldRange? best = null;
            foreach (var r in All()) if (r.Header <= line && line <= r.End && (best == null || r.Header >= best.Value.Header)) best = r;
            return best;
        }

        // ---- folding and unfolding
        void Done() { mapDirty = true; var h = Changed; if (h != null) h(); }
        public bool Fold(int header)
        {
            Check(); if (EndOf(header) <= header) return false;
            int i = folded.BinarySearch(header); if (i >= 0) return false;
            folded.Insert(~i, header); Done(); return true;
        }
        public bool Unfold(int header) { Check(); int i = folded.BinarySearch(header); if (i < 0) return false; folded.RemoveAt(i); Done(); return true; }
        public bool Toggle(int header) { return IsFolded(header) ? Unfold(header) : Fold(header); }
        public int FoldAll() { int n = 0; var list = All(); folded.Clear(); foreach (var r in list) { folded.Add(r.Header); n++; } folded.Sort(); Done(); return n; }
        public int UnfoldAll() { Check(); int n = folded.Count; if (n == 0) return 0; folded.Clear(); Done(); return n; }
        // level 1 = the outermost ranges
        public int FoldLevel(int level, bool fold)
        {
            int n = 0;
            foreach (var r in All().Where(x => x.Depth == level - 1))
            {
                int i = folded.BinarySearch(r.Header);
                if (fold && i < 0) { folded.Insert(~i, r.Header); n++; }
                else if (!fold && i >= 0) { folded.RemoveAt(i); n++; }
            }
            if (n > 0) Done();
            return n;
        }
        // unfolds every fold that hides this line; true when something opened
        public bool Reveal(int line)
        {
            if (folded.Count == 0 || !Map.IsHidden(line)) return false;
            bool any = false;
            foreach (var r in All())
            {
                if (r.Header >= line) break;
                if (line <= r.End) { int i = folded.BinarySearch(r.Header); if (i >= 0) { folded.RemoveAt(i); any = true; } }
            }
            if (any) Done();
            return any;
        }
        // the session's folded headers (checked when the map is made)
        public void SetFolded(IEnumerable<int> headers)
        {
            folded.Clear();
            if (headers != null) folded.AddRange(headers.Where(h => h >= 0 && h < doc.Text.LineCount).Distinct().OrderBy(h => h));
            mapDirty = true;
        }

        // ---- the visible-line map (made again only when the folds or the folded text changed)
        public LineMap Map
        {
            get
            {
                Check();
                int lc = doc.Text.LineCount;
                if (!mapDirty && map != null && map.LineCount == Math.Max(1, lc)) return map;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                if (folded.Count == 0 || factsStyle == FoldStyle.None) { folded.Clear(); map = LineMap.Identity(lc); }
                else
                {
                    var hidden = new List<KeyValuePair<int, int>>(); var keep = new List<int>(); int coveredTo = -1;
                    foreach (var h in folded)
                    {
                        if (h <= coveredTo) { if (IsHeader(h)) keep.Add(h); continue; }   // inside a folded range: stays folded while it still starts a block
                        int e = EndOf(h);
                        if (e <= h) continue;                             // no longer a fold (its text changed)
                        keep.Add(h); hidden.Add(new KeyValuePair<int, int>(h + 1, e)); coveredTo = e;
                    }
                    folded.Clear(); folded.AddRange(keep);
                    map = new LineMap(lc, hidden);
                }
                mapDirty = false; LastMapMs = sw.Elapsed.TotalMilliseconds;
                return map;
            }
        }
    }
}
