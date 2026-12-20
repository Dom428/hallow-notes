// Hallow Notes 1.3 - word completion: the words already in the open documents (like Notepad++'s auto-completion). No language
// servers, nothing is sent anywhere. Each document keeps a count of its words (letters, digits and _, 2 to 64 characters, not
// starting with a digit). The count is made once - on a background thread from an immutable snapshot past 1M characters - and then
// kept up to date edit by edit: just before an edit the words around it are taken out, right after it the words there now are put
// back, so typing never rescans the file. Until a big document's count is ready (and always in large-file mode, past 20 MB) a lookup
// reads only the 128K characters around the caret.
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

    public static class WordComplete
    {
        public const int Max = 10;
        // the words starting with prefix (any case; each word keeps its own): the current document's first, then the other documents';
        // most used first. typed = the whole word at the caret: its own one use there doesn't count (a word typed once isn't offered).
        public static List<string> Suggest(Document cur, int caret, IEnumerable<Document> others, string prefix, string typed)
        {
            var res = new List<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            var cc = cur.Words.Counts ?? WordIndex.Window(cur.Text, caret);
            Pick(cc, prefix, typed, res, seen);
            if (res.Count < Max && others != null)
            {
                var all = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var d in others)
                {
                    if (d == null || d == cur) continue;
                    var oc = d.Words.Counts; if (oc == null) continue;   // still counting (a big file): next time
                    foreach (var kv in oc)
                        if (kv.Key.Length >= prefix.Length && Starts(kv.Key, prefix) && !seen.Contains(kv.Key)) { int c; all.TryGetValue(kv.Key, out c); all[kv.Key] = c + kv.Value; }
                }
                Pick(all, prefix, null, res, seen);
            }
            return res;
        }
        static void Pick(Dictionary<string, int> counts, string prefix, string typed, List<string> res, HashSet<string> seen)
        {
            int room = Max - res.Count; if (room <= 0) return;
            var top = new List<KeyValuePair<string, int>>(room + 1);
            foreach (var kv in counts)
            {
                var w = kv.Key;
                if (w.Length < prefix.Length || !Starts(w, prefix) || seen.Contains(w)) continue;
                int n = kv.Value; if (typed != null && w == typed) n--;
                if (n <= 0) continue;
                var e = new KeyValuePair<string, int>(w, n);
                if (top.Count == room && Better(top[room - 1], e)) continue;
                int at = top.Count; while (at > 0 && Better(e, top[at - 1])) at--;
                top.Insert(at, e);
                if (top.Count > room) top.RemoveAt(room);
            }
            foreach (var e in top) { res.Add(e.Key); seen.Add(e.Key); }
        }
        // a before b: used more, then alphabetical (ignoring case, then lower case first)
        static bool Better(KeyValuePair<string, int> a, KeyValuePair<string, int> b)
        {
            if (a.Value != b.Value) return a.Value > b.Value;
            int c = string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c < 0;
            return string.CompareOrdinal(a.Key, b.Key) > 0;
        }
        static bool Starts(string w, string p)
        {
            for (int i = 0; i < p.Length; i++)
            {
                char a = w[i], b = p[i];
                if (a != b && char.ToLowerInvariant(a) != char.ToLowerInvariant(b)) return false;
            }
            return true;
        }
    }
}
