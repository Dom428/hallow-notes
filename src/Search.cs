// Hallow Notes - find / replace (plain, whole word, match case, regular expressions) over the piece table in blocks that start at a
// line, so ^ and $ behave and a 200 MB file never becomes one giant string just to find the next match. Find in files walks a
// folder, or reads Hallow Find's index (read only) to list the files when the index covers the folder.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace HallowNotes
{
    public class SearchOptions
    {
        public string Query = "", Replacement = "";
        public bool MatchCase, WholeWord, Regex, Wrap = true, InSelection;
    }
    public struct Hit { public int Pos, Len; public Hit(int p, int l) { Pos = p; Len = l; } }

    public static class Search
    {
        const int Chunk = 4 * 1024 * 1024, Margin = 64 * 1024;
        public static Regex Build(SearchOptions o)
        {
            if (o == null || string.IsNullOrEmpty(o.Query)) return null;
            var p = o.Regex ? o.Query : System.Text.RegularExpressions.Regex.Escape(o.Query);
            if (o.WholeWord) p = @"(?<![\w])(?:" + p + @")(?![\w])";
            var opt = RegexOptions.Multiline | RegexOptions.CultureInvariant;
            if (!o.MatchCase) opt |= RegexOptions.IgnoreCase;
            return new Regex(p, opt, TimeSpan.FromSeconds(5));
        }
        // null = fine; else what's wrong with the pattern
        public static string Check(SearchOptions o) { try { Build(o); return null; } catch (ArgumentException e) { return e.Message; } }

        // plain text, no regex: block by block with IndexOf
        public static int FindPlain(PieceTable t, string needle, int from, bool forward, bool matchCase)
        {
            if (string.IsNullOrEmpty(needle)) return -1;
            var cmp = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int len = t.Length, overlap = needle.Length - 1;
            if (forward)
            {
                for (int s = Math.Max(0, from); s < len; s += Chunk)
                {
                    int n = Math.Min(Chunk + overlap, len - s);
                    var text = t.GetText(s, n); int i = text.IndexOf(needle, cmp);
                    if (i >= 0) return s + i;
                    if (s + n >= len) break;
                }
                return -1;
            }
            for (int e = Math.Min(from, len); e > 0; e -= Chunk)
            {
                int s = Math.Max(0, e - Chunk); int n = Math.Min(len, e + overlap) - s;
                var text = t.GetText(s, n);
                int i = text.LastIndexOf(needle, cmp);
                while (i >= 0 && s + i >= from) i = i > 0 ? text.LastIndexOf(needle, i - 1, cmp) : -1;
                if (i >= 0) return s + i;
            }
            return -1;
        }

        // the next match at or after from (forward) / the last one starting before from (backward); wraps around when asked
        public static bool Next(PieceTable t, Regex rx, int from, bool forward, bool wrap, out Hit hit)
        {
            hit = new Hit(-1, 0);
            if (rx == null) return false;
            if (forward)
            {
                if (Forward(t, rx, from, t.Length, out hit)) return true;
                return wrap && from > 0 && Forward(t, rx, 0, Math.Min(t.Length, from + Margin), out hit) && hit.Pos < from;
            }
            if (Backward(t, rx, from, 0, out hit)) return true;
            return wrap && Backward(t, rx, t.Length, from, out hit);
        }
        static bool Forward(PieceTable t, Regex rx, int from, int limit, out Hit hit)
        {
            hit = new Hit(-1, 0);
            int len = t.Length; from = Math.Max(0, Math.Min(len, from));
            int cs = t.LineStart(t.LineOf(from));
            while (cs <= len)
            {
                int n = Math.Min(Chunk, len - cs);
                var text = t.GetText(cs, n);
                var m = rx.Match(text, Math.Max(0, from - cs));
                bool atEnd = cs + n >= len;
                if (m.Success)
                {
                    if (cs + m.Index >= limit) return false;
                    if (atEnd || m.Index + m.Length < n - Margin || m.Length == 0 && m.Index < n - Margin) { hit = new Hit(cs + m.Index, m.Length); return true; }
                    int next = t.LineStart(t.LineOf(cs + m.Index));
                    if (next <= cs) { hit = new Hit(cs + m.Index, m.Length); return true; }
                    cs = next; continue;
                }
                if (atEnd) return false;
                int nx = t.LineStart(t.LineOf(cs + n - Margin)); if (nx <= cs) nx = cs + n - Margin;
                from = Math.Max(from, nx); cs = nx;
            }
            return false;
        }
        static bool Backward(PieceTable t, Regex rx, int from, int floor, out Hit hit)
        {
            hit = new Hit(-1, 0);
            int len = t.Length;
            int end = Math.Min(len, from);
            while (end > floor)
            {
                int cs = t.LineStart(t.LineOf(Math.Max(floor, end - Chunk)));
                int ce = Math.Min(len, end + Margin);
                var text = t.GetText(cs, ce - cs);
                Match best = null;
                for (var m = rx.Match(text); m.Success; m = m.Length == 0 ? rx.Match(text, m.Index + 1 <= text.Length ? m.Index + 1 : text.Length) : m.NextMatch())
                {
                    if (cs + m.Index >= end) break;
                    if (cs + m.Index >= floor) best = m;
                    if (m.Length == 0 && m.Index >= text.Length) break;
                }
                if (best != null) { hit = new Hit(cs + best.Index, best.Length); return true; }
                if (cs <= floor) return false;
                end = cs;
            }
            return false;
        }

        public static List<Hit> All(PieceTable t, Regex rx, int max)
        {
            // every match, block by block (each block read once; a match near a block's end is taken from the next block)
            var res = new List<Hit>(); if (rx == null) return res;
            int len = t.Length, cs = 0, from = 0;
            while (true)
            {
                int n = Math.Min(Chunk, len - cs); bool atEnd = cs + n >= len;
                var text = t.GetText(cs, n);
                var m = rx.Match(text, Math.Max(0, Math.Min(n, from - cs)));
                while (m.Success)
                {
                    if (!atEnd && m.Index + m.Length >= n - Margin) break;
                    res.Add(new Hit(cs + m.Index, m.Length)); if (res.Count >= max) return res;
                    from = cs + m.Index + Math.Max(1, m.Length);
                    if (m.Length > 0) m = m.NextMatch();
                    else m = m.Index + 1 <= text.Length ? rx.Match(text, m.Index + 1) : Match.Empty;
                }
                if (atEnd) break;
                int nx = t.LineStart(t.LineOf(cs + n - Margin)); if (nx <= cs) nx = cs + n - Margin;
                from = Math.Max(from, nx); cs = nx;
            }
            return res;
        }
        public static int Count(PieceTable t, Regex rx) { return All(t, rx, int.MaxValue).Count; }

        // the text a match is replaced with ($1, ${name} in regex mode; literal otherwise)
        public static string Expand(Regex rx, SearchOptions o, string matched)
        {
            if (!o.Regex) return o.Replacement ?? "";
            var m = rx.Match(matched);
            return m.Success && m.Index == 0 && m.Length == matched.Length ? m.Result(UnEscape(o.Replacement ?? "")) : (o.Replacement ?? "");
        }
        // \n, \t, \r, \\ in a regex replacement
        public static string UnEscape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char c = s[i + 1];
                    if (c == 'n') { sb.Append('\n'); i++; continue; }
                    if (c == 't') { sb.Append('\t'); i++; continue; }
                    if (c == 'r') { sb.Append('\r'); i++; continue; }
                    if (c == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }
        // replace every match in [start, end) - returns how many, applied as one undo step
        public static int ReplaceAll(Document d, Regex rx, SearchOptions o, int start, int end, object sel)
        {
            if (rx == null) return 0;
            var hits = All(d.Text, rx, int.MaxValue).Where(h => h.Pos >= start && h.Pos + h.Len <= end).ToList();
            if (hits.Count == 0) return 0;
            if (hits.Count <= 2000)
            {
                d.BeginGroup(sel, null);
                for (int i = hits.Count - 1; i >= 0; i--)
                {
                    var h = hits[i]; var matched = d.Text.GetText(h.Pos, h.Len);
                    d.Replace(h.Pos, h.Len, Expand(rx, o, matched));
                }
                d.EndGroup(sel);
                return hits.Count;
            }
            // many: rebuild the text once (fast; undo keeps the old text)
            var text = d.Text.GetText();
            var sb = new StringBuilder(text.Length); int last = 0;
            var rep = o.Regex ? UnEscape(o.Replacement ?? "") : null;
            foreach (var h in hits)
            {
                sb.Append(text, last, h.Pos - last);
                if (o.Regex) { var m = rx.Match(text, h.Pos); sb.Append(m.Success && m.Index == h.Pos ? m.Result(rep) : o.Replacement); }
                else sb.Append(o.Replacement ?? "");
                last = h.Pos + h.Len;
            }
            sb.Append(text, last, text.Length - last);
            d.SetAllText(sb.ToString(), sel, sel);
            return hits.Count;
        }
    }

    // ================================================================ find in files
    public class FifHit { public string File; public int Line, Col, Len; public string Text; }
    public class FifResult { public List<FifHit> Hits = new List<FifHit>(); public int Files, FilesWithHits; public string Via = "folder"; public bool Capped, Cancelled; public double Ms; public string Error; }

    public static class FindInFiles
    {
        public const int MaxHits = 20000; public const long MaxFile = 64L * 1024 * 1024;
        static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".git", ".svn", ".hg", "node_modules", "bin", "obj", ".vs", "__pycache__" };
        public static Regex Mask(string mask)
        {
            var parts = (mask ?? "").Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || parts.Contains("*") || parts.Contains("*.*")) return null;
            return new Regex("^(?:" + string.Join("|", parts.Select(p => Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", "."))) + ")$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        public static IEnumerable<string> Files(string folder, Regex mask, bool sub, FifResult r, CancellationToken stop)
        {
            var ix = FindIndexReader.Load(Paths.FindIndex);
            int node = ix == null ? -1 : ix.Find(folder);
            if (node >= 0)
            {
                r.Via = "Hallow Find index";
                foreach (var i in ix.FilesUnder(node, sub))
                {
                    if (stop.IsCancellationRequested) yield break;
                    var name = ix.Name(i); if (mask != null && !mask.IsMatch(name)) continue;
                    var full = ix.FullPath(i);
                    if (File.Exists(full)) yield return full;   // the index can be a few minutes behind
                }
                yield break;
            }
            var q = new Queue<string>(); q.Enqueue(folder);
            while (q.Count > 0)
            {
                if (stop.IsCancellationRequested) yield break;
                var d = q.Dequeue(); string[] files = null, dirs = null;
                try { files = Directory.GetFiles(d); } catch { }
                if (files != null) { Array.Sort(files, StringComparer.OrdinalIgnoreCase); foreach (var f in files) if (mask == null || mask.IsMatch(Path.GetFileName(f))) yield return f; }
                if (!sub) continue;
                try { dirs = Directory.GetDirectories(d); } catch { }
                if (dirs == null) continue;
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                foreach (var x in dirs)
                {
                    if (SkipDirs.Contains(Path.GetFileName(x))) continue;
                    try { if ((File.GetAttributes(x) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                    q.Enqueue(x);
                }
            }
        }
        public static FifResult Run(string folder, string mask, bool sub, Regex rx, CancellationToken stop, Action<FifResult> progress)
        {
            var r = new FifResult(); var sw = Stopwatch.StartNew();
            try
            {
                var m = Mask(mask);
                foreach (var f in Files(folder, m, sub, r, stop))
                {
                    if (stop.IsCancellationRequested) { r.Cancelled = true; break; }
                    if (r.Hits.Count >= MaxHits) { r.Capped = true; break; }
                    SearchFile(f, rx, r);
                    if (progress != null && (r.Files % 200) == 0) progress(r);
                }
            }
            catch (Exception e) { r.Error = e.Message; }
            r.Ms = sw.Elapsed.TotalMilliseconds;
            return r;
        }
        static void SearchFile(string f, Regex rx, FifResult r)
        {
            try
            {
                var fi = new FileInfo(f); if (fi.Length > MaxFile || fi.Length == 0) return;
                var data = Encodings.ReadAll(f);
                var l = Encodings.Decode(data, null);
                if (l.Binary) return;
                r.Files++;
                var t = new PieceTable(l.Buffer);
                var text = t.GetText(); bool any = false;
                int lineNo = 0, lineStart = 0; int lastLineCounted = 0;
                foreach (Match m in rx.Matches(text))
                {
                    if (m.Length == 0) continue;
                    // line of the match, counting forward from the last one
                    for (int i = lastLineCounted; i < m.Index; i++) if (text[i] == '\n') { lineNo++; lineStart = i + 1; }
                    lastLineCounted = m.Index;
                    int le = text.IndexOf('\n', m.Index); if (le < 0) le = text.Length;
                    var line = text.Substring(lineStart, le - lineStart).TrimEnd('\r');
                    r.Hits.Add(new FifHit { File = f, Line = lineNo, Col = m.Index - lineStart, Len = Math.Min(m.Length, Math.Max(0, line.Length - (m.Index - lineStart))), Text = line.Length > 400 ? line.Substring(0, 400) : line });
                    any = true;
                    if (r.Hits.Count >= MaxHits) break;
                }
                if (any) r.FilesWithHits++;
            }
            catch { }
        }
    }

    // Hallow Find's index.bin (format 1, read only - see HallowFind\src\FileIndex.cs): magic, version, built ticks, build seconds,
    // roots, then per entry parent / flags / size / mtime / name length, and the names as one UTF-16 pool.
    public sealed class FindIndexReader
    {
        const int Magic = 0x58494648, FormatVersion = 1;
        public int Count; public int[] Parent, NameOff; public ushort[] NameLen; public byte[] Flags; public char[] Pool;
        const byte FDir = 1, FDeleted = 2;
        static FindIndexReader cached; static DateTime cachedStamp; static readonly object gate = new object();
        public static FindIndexReader Load(string path)
        {
            lock (gate)
            {
                try
                {
                    if (!File.Exists(path)) return null;
                    var stamp = File.GetLastWriteTimeUtc(path);
                    if (cached != null && stamp == cachedStamp) return cached;
                    cached = Read(path); cachedStamp = stamp; return cached;
                }
                catch { return null; }
            }
        }
        static void ReadArr(BinaryReader r, Array a, int bytes)
        {
            var buf = new byte[Math.Min(Math.Max(bytes, 1), 1 << 20)];
            for (int done = 0; done < bytes; ) { int k = Math.Min(buf.Length, bytes - done); int got = r.Read(buf, 0, k); if (got <= 0) throw new EndOfStreamException(); Buffer.BlockCopy(buf, 0, a, done, got); done += got; }
        }
        static FindIndexReader Read(string path)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20))
                using (var r = new BinaryReader(fs))
                {
                    if (r.ReadInt32() != Magic || r.ReadInt32() != FormatVersion) return null;
                    r.ReadInt64(); r.ReadDouble();
                    int rc = r.ReadInt32(); if (rc < 0 || rc > 1000) return null;
                    for (int k = 0; k < rc; k++) r.ReadString();
                    int n = r.ReadInt32(); if (n < 0 || n > 100000000) return null;
                    var ix = new FindIndexReader { Count = n, Parent = new int[n], Flags = new byte[n], NameLen = new ushort[n], NameOff = new int[n] };
                    var size = new long[n]; var mt = new int[n];
                    ReadArr(r, ix.Parent, n * 4); ReadArr(r, ix.Flags, n); ReadArr(r, size, n * 8); ReadArr(r, mt, n * 4); ReadArr(r, ix.NameLen, n * 2);
                    long pool = r.ReadInt64(); if (pool < 0 || pool > int.MaxValue / 2) return null;
                    ix.Pool = new char[pool]; ReadArr(r, ix.Pool, (int)pool * 2);
                    if (r.ReadInt32() != Magic) return null;
                    int off = 0;
                    for (int i = 0; i < n; i++) { int p = ix.Parent[i]; if (p >= i || p < -1) return null; ix.NameOff[i] = off; off += ix.NameLen[i]; }
                    return off == pool ? ix : null;
                }
            }
            catch { return null; }
        }
        public string Name(int i) { return new string(Pool, NameOff[i], NameLen[i]); }
        public bool IsDir(int i) { return (Flags[i] & FDir) != 0; }
        public int Find(string path)
        {
            path = path.TrimEnd('\\'); int cur = -1, best = -1;
            for (int i = 0; i < Count; i++)
            {
                if (Parent[i] != -1 || (Flags[i] & FDeleted) != 0) continue;
                var rn = Name(i).TrimEnd('\\');
                if ((path.Length == rn.Length || (path.Length > rn.Length && path[rn.Length] == '\\')) && path.StartsWith(rn, StringComparison.OrdinalIgnoreCase) && rn.Length > best) { cur = i; best = rn.Length; }
            }
            if (cur < 0) return -1;
            var rest = path.Length > best ? path.Substring(best + 1) : "";
            foreach (var part in rest.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int next = -1;
                for (int i = cur + 1; i < Count; i++) if (Parent[i] == cur && (Flags[i] & FDeleted) == 0 && string.Equals(Name(i), part, StringComparison.OrdinalIgnoreCase)) { next = i; break; }
                if (next < 0) return -1; cur = next;
            }
            return cur;
        }
        public string FullPath(int i)
        {
            var parts = new List<int>(); for (int x = i; x >= 0; x = Parent[x]) parts.Add(x);
            var sb = new StringBuilder();
            for (int k = parts.Count - 1; k >= 0; k--) { if (sb.Length > 0 && sb[sb.Length - 1] != '\\') sb.Append('\\'); sb.Append(Pool, NameOff[parts[k]], NameLen[parts[k]]); }
            return sb.ToString();
        }
        public IEnumerable<int> FilesUnder(int folder, bool sub)
        {
            var inside = new bool[Count]; inside[folder] = true;
            for (int i = folder + 1; i < Count; i++)
            {
                int p = Parent[i]; if (p < 0 || !inside[p] || (Flags[i] & FDeleted) != 0) continue;
                if (IsDir(i)) { if (sub) inside[i] = true; continue; }
                yield return i;
            }
        }
    }
}
