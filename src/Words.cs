// Hallow Notes 1.3 - word completion: the words already in the open documents (like Notepad++'s auto-completion). No language
// servers, nothing is sent anywhere. Each document keeps a count of its words (letters, digits and _, 2 to 64 characters, not
// starting with a digit). The count is made once - on a background thread from an immutable snapshot past 1M characters - and then
// kept up to date edit by edit: just before an edit the words around it are taken out, right after it the words there now are put
// back, so typing never rescans the file. Until a big document's count is ready (and always in large-file mode, past 20 MB) a lookup
// reads only the 128K characters around the caret. v1.6: the language's keywords too, and matches inside words (gUN = getUserName).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace HallowNotes
{
    public sealed class WordIndex
    {
        public const int MinLen = 2, MaxLen = 64;
        public static int BackgroundChars = 1 << 20;   // bigger documents are counted on a background thread
        public static int WindowChars = 64 * 1024;     // until then: this much text on each side of the caret
        static readonly bool[] ascii = MakeAscii();
        static bool[] MakeAscii() { var a = new bool[128]; for (int c = 0; c < 128; c++) a[c] = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_'; return a; }
        public static bool IsWordChar(char c) { return c < 128 ? ascii[c] : char.IsLetterOrDigit(c); }

        sealed class Done { public Dictionary<string, int> Counts; public int Gen; public double Ms; }
        readonly Document doc; readonly PieceTable text;
        Dictionary<string, int> counts;     // null until made
        Dictionary<string, int> pending;    // edits made while the background count runs (+/- per word)
        volatile Done finished;
        int gen, synced = -1; bool building;
        int spanA, spanB; bool spanOk;
        public double BuildMs = -1;          // how long the last full count took
        public int Builds;                   // how many full counts were made (tests: edits never cause one)

        public WordIndex(Document d) { doc = d; text = d.Text; text.Changing += OnChanging; text.Changed += OnChanged; }

        public bool Building { get { Absorb(); return building; } }
        // the word counts, or null while they're being made (and always in large-file mode); asking starts the count
        public Dictionary<string, int> Counts
        {
            get
            {
                Absorb();
                if (doc.IsLarge) { Drop(); return null; }
                if (counts != null && synced != text.Version) counts = null;   // replaced without an edit (reload): count again
                if (counts == null && !building) Start();
                return counts;
            }
        }
        void Drop() { counts = null; pending = null; if (building) { building = false; gen++; } }
        void Start()
        {
            var snap = text.Snapshot(); synced = text.Version; int my = ++gen; Builds++;
            if (snap.Length <= BackgroundChars)
            {
                var sw = Stopwatch.StartNew(); counts = Count(snap); BuildMs = sw.Elapsed.TotalMilliseconds; return;
            }
            building = true; pending = new Dictionary<string, int>(StringComparer.Ordinal);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var sw = Stopwatch.StartNew(); Dictionary<string, int> r = null;
                try { r = Count(snap); } catch { }
                if (r != null) finished = new Done { Counts = r, Gen = my, Ms = sw.Elapsed.TotalMilliseconds };
            });
        }
        // on the UI thread: take the background count in, with the edits made meanwhile
        void Absorb()
        {
            var f = finished; if (f == null) return;
            finished = null;
            if (!building || f.Gen != gen) return;
            foreach (var kv in pending) Add(f.Counts, kv.Key, kv.Value);
            counts = f.Counts; pending = null; building = false; BuildMs = f.Ms;
        }
        // tests: wait for a background count
        public bool WaitReady(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms) { if (Counts != null) return true; Thread.Sleep(5); }
            return Counts != null;
        }

        // ---- kept up to date edit by edit
        void OnChanging(int pos, int len)
        {
            Absorb();
            spanOk = (counts != null || building) && synced == text.Version;
            if (!spanOk) return;
            // the whole words touching the edit (a word longer than MaxLen is never counted, so looking that far is enough)
            int a = pos, b = pos + len, k = 0;
            while (a > 0 && k <= MaxLen && IsWordChar(text.CharAt(a - 1))) { a--; k++; }
            k = 0; while (b < text.Length && k <= MaxLen && IsWordChar(text.CharAt(b))) { b++; k++; }
            spanA = a; spanB = b;
            Span(text.GetText(a, b - a), -1);
        }
        void OnChanged(ChangeInfo c)
        {
            if (!spanOk || text.Version != synced + 1) { if (counts != null || building) Drop(); spanOk = false; return; }
            spanOk = false;
            int b = spanB - c.RemovedLen + c.InsertedLen;
            Span(text.GetText(spanA, b - spanA), 1);
            synced = text.Version;
        }
        void Span(string s, int sign)
        {
            var target = building ? pending : counts; if (target == null) return;
            int i = 0, n = s.Length;
            while (i < n)
            {
                if (!IsWordChar(s[i])) { i++; continue; }
                int st = i; while (i < n && IsWordChar(s[i])) i++;
                int len = i - st;
                if (len >= MinLen && len <= MaxLen && !char.IsDigit(s[st])) Add(target, s.Substring(st, len), sign);
            }
        }
        static void Add(Dictionary<string, int> d, string w, int n)
        {
            int c; d.TryGetValue(w, out c); c += n;
            if (c == 0) d.Remove(w); else d[w] = c;
        }

        // ---- a full count (any thread: it only reads the snapshot)
        static Dictionary<string, int> Count(TextSnapshot s)
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            var w = new char[MaxLen]; int n = 0; bool over = false;
            s.Each((buf, len) =>
            {
                for (int i = 0; i < len; i++)
                {
                    char c = buf[i];
                    if (c < 128 ? ascii[c] : char.IsLetterOrDigit(c)) { if (n < MaxLen) w[n++] = c; else over = true; continue; }
                    if (n > 0) { Take(d, w, n, over); n = 0; over = false; }
                }
            });
            if (n > 0) Take(d, w, n, over);
            return d;
        }
        static void Take(Dictionary<string, int> d, char[] w, int n, bool over)
        {
            if (over || n < MinLen || char.IsDigit(w[0])) return;
            var k = new string(w, 0, n); int c; d.TryGetValue(k, out c); d[k] = c + 1;
        }
        // the words in the text around pos (only whole words: a word cut by the window's edge is left out)
        public static Dictionary<string, int> Window(PieceTable t, int pos)
        {
            int a = Math.Max(0, pos - WindowChars), b = Math.Min(t.Length, pos + WindowChars);
            var s = t.GetText(a, b - a);
            int from = 0, to = s.Length;
            if (a > 0 && IsWordChar(t.CharAt(a - 1))) while (from < to && IsWordChar(s[from])) from++;
            if (b < t.Length && IsWordChar(t.CharAt(b))) while (to > from && IsWordChar(s[to - 1])) to--;
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            int i = from;
            while (i < to)
            {
                if (!IsWordChar(s[i])) { i++; continue; }
                int st = i; while (i < to && IsWordChar(s[i])) i++;
                int len = i - st;
                if (len >= MinLen && len <= MaxLen && !char.IsDigit(s[st])) Add(d, s.Substring(st, len), 1);
            }
            return d;
        }
    }

    // v1.6: also the language's own words, and matches inside words
    public static class WordComplete
    {
        public const int Max = 10;
        // The words for what was typed, best kind of match first (see Rank): words starting with it, then words with a part starting
        // with it, then words matched by the starts of their parts. Within each kind: the current document's words, the language's own
        // words, the other documents' words - most used first, each word once.
        // typed = the whole word at the caret: its own one use there doesn't count (a word typed once isn't offered).
        // asked = Ctrl+Space. Without it the list stays out of the way: once a whole keyword is typed ("end", "return") only longer
        // words from the documents are offered, and all-lower-case letters aren't tried as initials.
        public static List<string> Suggest(Document cur, int caret, IEnumerable<Document> others, string prefix, string typed, bool asked = false)
        {
            var m = new Matcher(prefix, asked);
            var lang = cur.Lang; bool any = lang != null && lang.AnyCase;
            var kw = lang != null ? lang.Words : new List<string>();
            var cmp = any ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            bool whole = !asked && kw.Exists(k => string.Equals(k, prefix, cmp));
            if (whole) m.StartsOnly = true;

            var mine = new Top(); var own = new Top(); var rest = new Top();
            foreach (var kv in cur.Words.Counts ?? WordIndex.Window(cur.Text, caret))
            {
                int rank = m.Rank(kv.Key); if (rank == 0) continue;
                int n = kv.Value; if (typed != null && kv.Key == typed) n--;
                if (n > 0) mine.Add(rank, kv.Key, n);
            }
            if (!whole)
            {
                bool upper = any && AllUpper(prefix);   // SEL offers SELECT, sel offers select
                foreach (var k in kw)
                {
                    int rank = m.Rank(k); if (rank == 0 || string.Equals(k, prefix, cmp) || (typed != null && string.Equals(k, typed, cmp))) continue;
                    own.Add(rank, upper ? k.ToUpperInvariant() : k, 0);
                }
            }
            if (others != null && mine.Starting < Max)
            {
                var all = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var d in others)
                {
                    if (d == null || d == cur) continue;
                    var oc = d.Words.Counts; if (oc == null) continue;   // still counting (a big file): next time
                    foreach (var kv in oc) if (m.Rank(kv.Key) != 0) { int c; all.TryGetValue(kv.Key, out c); all[kv.Key] = c + kv.Value; }
                }
                foreach (var kv in all) rest.Add(m.Rank(kv.Key), kv.Key, kv.Value);
            }
            var res = new List<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int rank = 1; rank <= 3; rank++)
                foreach (var t in new[] { mine, own, rest })
                    foreach (var e in t.Of(rank))
                    {
                        if (res.Count == Max) return res;
                        if (t == own && any && res.Exists(r => string.Equals(r, e.Key, cmp))) continue;   // the document's spelling is there
                        if (seen.Add(e.Key)) res.Add(e.Key);
                    }
            return res;
        }
        static bool AllUpper(string s) { bool letter = false; foreach (var c in s) { if (char.IsLower(c)) return false; if (char.IsUpper(c)) letter = true; } return letter; }

        // the best words of one source, per rank. It keeps twice Max: up to Max of them can turn out to be repeats
        sealed class Top
        {
            readonly List<KeyValuePair<string, int>>[] by = { null, new List<KeyValuePair<string, int>>(), new List<KeyValuePair<string, int>>(), new List<KeyValuePair<string, int>>() };
            const int Room = Max * 2;
            public int Starting { get { return by[1].Count; } }
            public List<KeyValuePair<string, int>> Of(int rank) { return by[rank]; }
            public void Add(int rank, string w, int n)
            {
                var top = by[rank]; var e = new KeyValuePair<string, int>(w, n);
                if (top.Count == Room && Better(top[Room - 1], e)) return;
                int at = top.Count; while (at > 0 && Better(e, top[at - 1])) at--;
                top.Insert(at, e);
                if (top.Count > Room) top.RemoveAt(Room);
            }
        }
        // a before b: used more, then alphabetical (ignoring case, then lower case first)
        static bool Better(KeyValuePair<string, int> a, KeyValuePair<string, int> b)
        {
            if (a.Value != b.Value) return a.Value > b.Value;
            int c = string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c < 0;
            return string.CompareOrdinal(a.Key, b.Key) > 0;
        }

        // ---- matching. A word's parts are its camelCase humps, snake_case pieces and digit runs: get|User|Name, max|_retry|_2
        public static bool PartStart(string w, int i)
        {
            char c = w[i]; if (c == '_') return false;
            if (i == 0) return true;
            char p = w[i - 1];
            if (p == '_' || char.IsDigit(c) != char.IsDigit(p)) return true;
            if (!char.IsUpper(c)) return false;
            return !char.IsUpper(p) || (i + 1 < w.Length && char.IsLower(w[i + 1]));   // the P of XMLParser
        }
        static char Low(char c) { return c < 128 ? (c >= 'A' && c <= 'Z' ? (char)(c + 32) : c) : char.ToLowerInvariant(c); }

        public sealed class Matcher
        {
            readonly string typed, low; readonly bool parts, mixed; public bool StartsOnly;
            int budget;
            public Matcher(string typed, bool asked)
            {
                this.typed = typed ?? ""; var lc = this.typed.ToCharArray(); bool upper = false, lower = false;
                for (int i = 0; i < lc.Length; i++) { if (char.IsUpper(lc[i])) upper = true; else if (char.IsLower(lc[i])) lower = true; lc[i] = Low(lc[i]); }
                low = new string(lc); mixed = upper && lower;
                parts = this.typed.Length > 1 && (asked || upper || this.typed.IndexOf('_') > 0);
            }
            // 0 no match, 1 the word starts with it, 2 one of its parts does (user in getUserName), 3 the starts of its parts spell it
            // (gUN, geUsNa). Any case; in a mixed-case pattern a capital only stands for a capital or the start of a part.
            // at (optional) = which letters of the word matched
            public int Rank(string w, bool[] at = null)
            {
                int n = low.Length;
                if (Same(w, 0)) { Mark(at, 0, n); return 1; }
                if (StartsOnly || n < 2 || w.Length < n) return 0;
                for (int i = 1; i + n <= w.Length; i++)
                    if (Low(w[i]) == low[0] && PartStart(w, i) && Same(w, i)) { Mark(at, i, n); return 2; }
                if (!parts) return 0;
                budget = 400;   // odd words (aAaAaA...) give up instead of trying every split
                return Parts(w, 0, 0, at) ? 3 : 0;
            }
            static void Mark(bool[] at, int from, int n) { if (at != null) for (int i = from; i < from + n; i++) at[i] = true; }
            bool Same(string w, int from)
            {
                if (from + low.Length > w.Length) return false;
                for (int i = 0; i < low.Length; i++) if (w[from + i] != typed[i] && Low(w[from + i]) != low[i]) return false;
                return true;
            }
            // the pattern from q on, starting at a part of w at or after from
            bool Parts(string w, int from, int q, bool[] at)
            {
                while (q < low.Length && low[q] == '_') q++;   // u_n: a _ only says "next part"
                if (q == low.Length) return true;
                for (int s = from; s < w.Length; s++)
                {
                    if (Low(w[s]) != low[q] || !PartStart(w, s)) continue;
                    int k = s, p = q;
                    while (true)
                    {
                        if (--budget < 0) return false;
                        k++; p++;
                        if (p == low.Length || Parts(w, k, p, at)) { Mark(at, s, k - s); return true; }
                        if (k >= w.Length || low[p] == '_' || Low(w[k]) != low[p] || (mixed && char.IsUpper(typed[p]) && !char.IsUpper(w[k]))) break;
                    }
                }
                return false;
            }
        }
    }
}
