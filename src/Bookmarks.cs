// Hallow Notes 1.4 - bookmark tools (Notepad++'s Search > Bookmark): copy / cut / delete the bookmarked lines, paste over them,
// remove the lines that aren't bookmarked, invert the bookmarks, bookmark every line with a match. Text changes are one undo step
// that also gives the bookmarks back. Pure logic on a Document (no window, no clipboard) - the window passes the clipboard text in.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HallowNotes
{
    public static class BookmarkTools
    {
        // the lines that count: the empty "line" after a final line break isn't one
        public static int RealLines(PieceTable t)
        {
            int n = t.LineCount;
            if (n > 1 && t.LineStart(n - 1) == t.Length) n--;
            return n;
        }
        public static List<int> Marked(Document d) { int n = RealLines(d.Text); return d.Bookmarks.Where(b => b < n).ToList(); }
        public static List<int> Unmarked(Document d)
        {
            int n = RealLines(d.Text); var res = new List<int>(); int k = 0; var marks = d.Bookmarks;
            for (int i = 0; i < n; i++) { while (k < marks.Count && marks[k] < i) k++; if (k < marks.Count && marks[k] == i) continue; res.Add(i); }
            return res;
        }

        // every bookmarked line, each with a line break (the document's own)
        public static string Copy(Document d)
        {
            var t = d.Text; var sb = new StringBuilder();
            foreach (var b in Marked(d))
            {
                int s = t.LineStart(b), e = t.LineEndFull(b);
                var line = t.GetText(s, e - s);
                sb.Append(line);
                if (!line.EndsWith("\n")) sb.Append(d.EolText);
            }
            return sb.ToString();
        }

        // removes these lines (one undo step; the bookmarks of the lines left stay on them, and come back with Ctrl+Z)
        public static int Delete(Document d, IList<int> lines, object sel)
        {
            var t = d.Text; int n = RealLines(t);
            var del = lines.Where(x => x >= 0 && x < n).Distinct().OrderBy(x => x).ToList();
            if (del.Count == 0 || d.ReadOnly) return 0;
            var before = new List<int>(d.Bookmarks);
            // the bookmarks left, moved up by the deleted lines above them
            var after = new List<int>(); int k = 0;
            foreach (var b in before)
            {
                while (k < del.Count && del[k] < b) k++;
                if (k < del.Count && del[k] == b) continue;
                after.Add(b - k);
            }
            // runs of neighbouring lines, deleted from the bottom up (so the positions above stay right)
            var runs = new List<int[]>();
            foreach (var x in del) { if (runs.Count > 0 && runs[runs.Count - 1][1] == x - 1) runs[runs.Count - 1][1] = x; else runs.Add(new[] { x, x }); }
            var ranges = new List<int[]>();
            foreach (var run in runs)
            {
                int a = run[0], b = run[1];
                int start = t.LineStart(a), end = t.LineEndFull(b);
                // the last line has no break after it: take the break before it instead (so no empty line is left behind)
                bool hasBreak = end > start && t.CharAt(end - 1) == '\n';
                if (!hasBreak && a > 0) start = t.LineStart(a) - BreakLen(t, a - 1);
                if (end > start) ranges.Add(new[] { start, end });
            }
            d.BeginGroup(sel, null);
            ReplaceRanges(d, ranges, "");
            d.GroupBookmarks(before, after);
            d.EndGroup(sel);
            d.SetBookmarks(after);
            return del.Count;
        }
        // ranges (in order, not overlapping) replaced by the same text inside the open undo group: one by one from the bottom up
        // when there are few, else as one edit from the first to the last (100,000 small edits would be slow)
        static void ReplaceRanges(Document d, List<int[]> ranges, string with)
        {
            if (ranges.Count == 0) return;
            if (ranges.Count <= 64) { for (int i = ranges.Count - 1; i >= 0; i--) d.Replace(ranges[i][0], ranges[i][1] - ranges[i][0], with); return; }
            int from = ranges[0][0], to = ranges[ranges.Count - 1][1];
            var old = d.Text.GetText(from, to - from); var sb = new StringBuilder(old.Length);
            for (int i = 0; i < ranges.Count; i++)
            {
                sb.Append(with);
                if (i + 1 < ranges.Count) sb.Append(old, ranges[i][1] - from, ranges[i + 1][0] - ranges[i][1]);
            }
            d.Replace(from, to - from, sb.ToString());
        }
        static int BreakLen(PieceTable t, int line)
        {
            int e = t.LineEndFull(line); if (e == 0 || t.CharAt(e - 1) != '\n') return 0;
            return e >= 2 && t.CharAt(e - 2) == '\r' ? 2 : 1;
        }

        public static int DeleteMarked(Document d, object sel) { return Delete(d, Marked(d), sel); }
        public static int DeleteUnmarked(Document d, object sel) { return Delete(d, Unmarked(d), sel); }

        // each bookmarked line's text becomes the pasted text (its last line break dropped; its breaks become the document's own)
        public static int PasteOver(Document d, string text, object sel)
        {
            var marks = Marked(d); if (marks.Count == 0 || text == null || d.ReadOnly) return 0;
            var t = d.Text;
            var norm = text.Replace("\r\n", "\n").Replace('\r', '\n');
            if (norm.EndsWith("\n")) norm = norm.Substring(0, norm.Length - 1);
            int extra = norm.Count(c => c == '\n');
            var put = norm.Replace("\n", d.EolText);
            var before = new List<int>(d.Bookmarks);
            // a bookmark stays on the first line of what was pasted; the lines below move down by the pasted lines
            var after = new List<int>(); int k = 0;
            foreach (var b in before)
            {
                while (k < marks.Count && marks[k] < b) k++;
                after.Add(b + k * extra);
            }
            d.BeginGroup(sel, null);
            ReplaceRanges(d, marks.Select(m => new[] { t.LineStart(m), t.LineEnd(m) }).ToList(), put);
            d.GroupBookmarks(before, after);
            d.EndGroup(sel);
            d.SetBookmarks(after);
            return marks.Count;
        }

        // every line that wasn't bookmarked is, and the other way round (returns the old ones, for the Undo button)
        public static List<int> Invert(Document d)
        {
            var old = new List<int>(d.Bookmarks);
            d.SetBookmarks(Unmarked(d));
            return old;
        }

        // bookmarks every line with a match (added to the ones already there); returns how many lines got a new one
        public static int MarkMatches(Document d, Regex rx, out int matches)
        {
            matches = 0; if (rx == null) return 0;
            var t = d.Text; var set = new HashSet<int>(d.Bookmarks); int added = 0;
            var hits = Search.All(t, rx, 1000000); matches = hits.Count;
            int lastLine = -1;
            foreach (var h in hits)
            {
                int ln = t.LineOf(h.Pos); if (ln == lastLine) continue; lastLine = ln;
                if (set.Add(ln)) added++;
            }
            if (added > 0) d.SetBookmarks(set);
            return added;
        }
    }
}
