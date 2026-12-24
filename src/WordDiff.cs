// Hallow Notes 1.6 - the words that differ inside a changed row of the compare view: a second Myers pass over the row's tokens
// (words, runs of spaces / tabs, single symbols). Pure: no UI. Long lines, lines with very many tokens and lines with little in
// common give null: the whole line then keeps the "changed" colour, which reads better and stays fast.
using System;
using System.Collections.Generic;

namespace HallowNotes
{
    public struct DiffSpan { public int Start, Len; public DiffSpan(int s, int l) { Start = s; Len = l; } public int End { get { return Start + Len; } } }
    public class WordSpans { public List<DiffSpan> Left = new List<DiffSpan>(), Right = new List<DiffSpan>(); }

    public static class WordDiff
    {
        public const int MaxChars = 2000, MaxTokens = 400;   // per side; past these the whole line is marked
        public const double MinAlike = 0.3;                  // at least this share of the longer side (spaces aside) must be the same

        // null = mark the whole line
        public static WordSpans Row(string left, string right)
        {
            if (left == null || right == null || left.Length > MaxChars || right.Length > MaxChars) return null;
            var a = Tokens(left); var b = Tokens(right);
            if (a == null || b == null) return null;
            var ids = new Dictionary<string, int>(StringComparer.Ordinal);
            var m = Myers.Match(Ids(left, a, ids), Ids(right, b, ids));
            var ka = new bool[a.Count]; var kb = new bool[b.Count];   // kept = the same on both sides
            int same = 0;
            for (int i = 0; i < m.Length; i++) if (m[i] >= 0) { ka[i] = true; kb[m[i]] = true; if (!Space(left, a[i])) same += a[i].Len; }
            int most = Math.Max(Ink(left), Ink(right));
            if (most > 0 && same < most * MinAlike) return null;
            return new WordSpans { Left = Spans(left, a, ka), Right = Spans(right, b, kb) };
        }

        // words (letters, digits, _), runs of spaces / tabs, and every other character on its own (a surrogate pair stays whole)
        public static List<DiffSpan> Tokens(string s)
        {
            var res = new List<DiffSpan>(); int i = 0, n = s.Length;
            while (i < n)
            {
                int st = i; char c = s[i++];
                if (WordIndex.IsWordChar(c)) while (i < n && WordIndex.IsWordChar(s[i])) i++;
                else if (IsSpace(c)) while (i < n && IsSpace(s[i])) i++;
                else if (char.IsHighSurrogate(c) && i < n && char.IsLowSurrogate(s[i])) i++;
                if (res.Count == MaxTokens) return null;
                res.Add(new DiffSpan(st, i - st));
            }
            return res;
        }
        static bool IsSpace(char c) { return c == ' ' || c == '\t'; }
        static bool Space(string s, DiffSpan t) { return IsSpace(s[t.Start]); }
        static int Ink(string s) { int n = 0; foreach (var c in s) if (!IsSpace(c)) n++; return n; }
        static int[] Ids(string s, List<DiffSpan> toks, Dictionary<string, int> ids)
        {
            var r = new int[toks.Count];
            for (int i = 0; i < r.Length; i++) { var w = s.Substring(toks[i].Start, toks[i].Len); int v; if (!ids.TryGetValue(w, out v)) { v = ids.Count; ids[w] = v; } r[i] = v; }
            return r;
        }
        // the tokens that aren't kept, joined; the spaces between two changed words are marked with them (one mark, not confetti)
        static List<DiffSpan> Spans(string s, List<DiffSpan> toks, bool[] kept)
        {
            var res = new List<DiffSpan>();
            for (int i = 0; i < toks.Count; i++)
            {
                bool gap = kept[i] && i > 0 && i + 1 < toks.Count && !kept[i - 1] && !kept[i + 1] && Space(s, toks[i]);
                if (kept[i] && !gap) continue;
                var t = toks[i]; int k = res.Count - 1;
                if (k >= 0 && res[k].End == t.Start) res[k] = new DiffSpan(res[k].Start, res[k].Len + t.Len); else res.Add(t);
            }
            return res;
        }
    }
}
