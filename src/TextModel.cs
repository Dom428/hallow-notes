// Hallow Notes - the text model: a piece table. The file's text is one read-only buffer (kept as bytes when the file is ASCII or
// Windows-1252, so a 200 MB log costs ~200 MB, not 400), everything typed goes into an append-only buffer, and the document is a
// list of pieces pointing into the two. Each buffer knows where its line breaks are, so line <-> offset lookups are binary searches.
// Because both buffers only ever grow, a copy of the piece list is an immutable snapshot (saving and backups run on a background
// thread from one). Line breaks are '\n'; a "\r\n" line's end is before the '\r'.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HallowNotes
{
    public abstract class TextBuffer
    {
        public abstract int Length { get; }
        public abstract char this[int i] { get; }
        public abstract void CopyTo(int src, char[] dst, int di, int n);
        protected int[] nl = new int[0]; protected int nlCount;   // positions of '\n', ascending
        public int NlCount { get { return nlCount; } }
        public int NlAt(int k) { return nl[k]; }
        // how many '\n' are at positions < pos
        public int NlBefore(int pos)
        {
            int lo = 0, hi = nlCount;
            while (lo < hi) { int m = (lo + hi) >> 1; if (nl[m] < pos) lo = m + 1; else hi = m; }
            return lo;
        }
        public int NlBetween(int start, int end) { return end <= start ? 0 : NlBefore(end) - NlBefore(start); }
        public long MemoryBytes { get { return (long)nl.Length * 4 + DataBytes; } }
        protected abstract long DataBytes { get; }
    }

    // the file as bytes: identity (ASCII) or a 256-entry table (Windows-1252)
    public sealed class ByteBuffer : TextBuffer
    {
        readonly byte[] data; readonly int off, len; readonly char[] map;
        public ByteBuffer(byte[] data, int off, int len, char[] map, int[] newlines, int count) { this.data = data; this.off = off; this.len = len; this.map = map; nl = newlines; nlCount = count; }
        public override int Length { get { return len; } }
        public override char this[int i] { get { return map == null ? (char)data[off + i] : map[data[off + i]]; } }
        public override void CopyTo(int src, char[] dst, int di, int n)
        {
            int s = off + src;
            if (map == null) for (int k = 0; k < n; k++) dst[di + k] = (char)data[s + k];
            else for (int k = 0; k < n; k++) dst[di + k] = map[data[s + k]];
        }
        protected override long DataBytes { get { return data.LongLength; } }
    }

    public sealed class CharBuffer : TextBuffer
    {
        readonly char[] data; readonly int len;
        public CharBuffer(char[] data, int len) { this.data = data; this.len = len; Scan(); }
        public CharBuffer(string s) : this(s.ToCharArray(), s.Length) { }
        void Scan()
        {
            int c = 0; for (int i = 0; i < len; i++) if (data[i] == '\n') c++;
            nl = new int[c]; nlCount = c; int k = 0;
            for (int i = 0; i < len; i++) if (data[i] == '\n') nl[k++] = i;
        }
        public override int Length { get { return len; } }
        public override char this[int i] { get { return data[i]; } }
        public override void CopyTo(int src, char[] dst, int di, int n) { Array.Copy(data, src, dst, di, n); }
        protected override long DataBytes { get { return (long)data.Length * 2; } }
    }

    // everything typed or pasted: fixed 64K-char chunks that never move
    public sealed class AddBuffer : TextBuffer
    {
        public const int Shift = 16, Size = 1 << Shift, Mask = Size - 1;
        readonly List<char[]> chunks = new List<char[]>();
        int len;
        public override int Length { get { return len; } }
        public override char this[int i] { get { return chunks[i >> Shift][i & Mask]; } }
        public override void CopyTo(int src, char[] dst, int di, int n)
        {
            while (n > 0)
            {
                var c = chunks[src >> Shift]; int o = src & Mask; int k = Math.Min(n, Size - o);
                Array.Copy(c, o, dst, di, k); src += k; di += k; n -= k;
            }
        }
        public int Append(string s)
        {
            int start = len;
            for (int i = 0; i < s.Length; )
            {
                if ((len >> Shift) >= chunks.Count) chunks.Add(new char[Size]);
                var c = chunks[len >> Shift]; int o = len & Mask; int k = Math.Min(s.Length - i, Size - o);
                s.CopyTo(i, c, o, k);
                for (int j = 0; j < k; j++) if (c[o + j] == '\n') { if (nlCount == nl.Length) Array.Resize(ref nl, Math.Max(64, nl.Length * 2)); nl[nlCount++] = len + j; }
                i += k; len += k;
            }
            return start;
        }
        public char[][] Chunks() { return chunks.ToArray(); }
        protected override long DataBytes { get { return (long)chunks.Count * Size * 2; } }
    }

    public struct Piece
    {
        public byte Buf; public int Start, Len, Lines;
        public Piece(byte buf, int start, int len, int lines) { Buf = buf; Start = start; Len = len; Lines = lines; }
    }

    public class ChangeInfo
    {
        public int Pos, RemovedLen, InsertedLen, Line, LinesRemoved, LinesInserted;
    }

    // an immutable view of the document at one moment (safe to read on another thread)
    public sealed class TextSnapshot
    {
        readonly Piece[] pieces; readonly TextBuffer orig; readonly char[][] add; public readonly int Length;
        public TextSnapshot(Piece[] p, TextBuffer o, char[][] a, int len) { pieces = p; orig = o; add = a; Length = len; }
        void Copy(Piece p, int from, char[] dst, int di, int n)
        {
            if (p.Buf == 0) { orig.CopyTo(p.Start + from, dst, di, n); return; }
            int src = p.Start + from;
            while (n > 0)
            {
                var c = add[src >> AddBuffer.Shift]; int o = src & AddBuffer.Mask; int k = Math.Min(n, AddBuffer.Size - o);
                Array.Copy(c, o, dst, di, k); src += k; di += k; n -= k;
            }
        }
        // calls write(buffer, count) with consecutive blocks of the text (each up to 1M chars)
        public void Each(Action<char[], int> write)
        {
            var buf = new char[1 << 20]; int fill = 0;
            foreach (var p in pieces)
            {
                int done = 0;
                while (done < p.Len)
                {
                    int k = Math.Min(p.Len - done, buf.Length - fill);
                    Copy(p, done, buf, fill, k); fill += k; done += k;
                    if (fill == buf.Length) { write(buf, fill); fill = 0; }
                }
            }
            if (fill > 0) write(buf, fill);
        }
        public override string ToString() { var sb = new StringBuilder(Length); Each((b, n) => sb.Append(b, 0, n)); return sb.ToString(); }
    }

    public sealed class PieceTable
    {
        TextBuffer orig;
        readonly AddBuffer add = new AddBuffer();
        readonly List<Piece> pieces = new List<Piece>();
        int[] cumLen = new int[16], cumLines = new int[16]; int valid;   // cumLen[i] = chars before piece i, valid for i <= valid
        int length, lines;
        public int Version { get; private set; }
        public event Action<ChangeInfo> Changed;
        public event Action<int, int> Changing;   // v1.3: (pos, removed length) just before an edit

        public PieceTable() : this(new CharBuffer("")) { }
        public PieceTable(string text) : this(new CharBuffer(text ?? "")) { }
        public PieceTable(TextBuffer original) { Reset(original); }
        public void Reset(TextBuffer original)
        {
            orig = original; pieces.Clear();
            if (orig.Length > 0) pieces.Add(new Piece(0, 0, orig.Length, orig.NlCount));
            length = orig.Length; lines = orig.NlCount; valid = 0; Version++;
        }
        public int Length { get { return length; } }
        public int LineCount { get { return lines + 1; } }
        public int PieceCount { get { return pieces.Count; } }
        public long MemoryBytes { get { return orig.MemoryBytes + add.MemoryBytes + pieces.Count * 16L; } }
        TextBuffer B(Piece p) { return p.Buf == 0 ? orig : (TextBuffer)add; }

        void EnsureCum()
        {
            int n = pieces.Count;
            if (cumLen.Length < n + 1) { int sz = Math.Max(n + 1, cumLen.Length * 2); Array.Resize(ref cumLen, sz); Array.Resize(ref cumLines, sz); }
            if (valid > n) valid = n;
            if (valid == 0) { cumLen[0] = 0; cumLines[0] = 0; }
            for (int i = valid; i < n; i++) { cumLen[i + 1] = cumLen[i] + pieces[i].Len; cumLines[i + 1] = cumLines[i] + pieces[i].Lines; }
            valid = n;
        }
        void Invalidate(int i) { if (i < valid) valid = Math.Max(0, i); }

        // the piece holding pos (pos == Length gives Count, offset 0)
        int Find(int pos, out int off)
        {
            EnsureCum();
            int n = pieces.Count;
            if (pos >= length) { off = 0; return n; }
            int lo = 0, hi = n - 1;
            while (lo < hi) { int m = (lo + hi + 1) >> 1; if (cumLen[m] <= pos) lo = m; else hi = m - 1; }
            off = pos - cumLen[lo]; return lo;
        }

        public char CharAt(int pos)
        {
            if (pos < 0 || pos >= length) return '\0';
            int off; int i = Find(pos, out off); var p = pieces[i];
            return B(p)[p.Start + off];
        }
        public void CopyTo(int pos, char[] dst, int di, int n)
        {
            if (n <= 0) return;
            int off; int i = Find(pos, out off);
            while (n > 0 && i < pieces.Count)
            {
                var p = pieces[i]; int k = Math.Min(n, p.Len - off);
                B(p).CopyTo(p.Start + off, dst, di, k); di += k; n -= k; off = 0; i++;
            }
        }
        public string GetText(int pos, int len)
        {
            if (pos < 0) { len += pos; pos = 0; }
            if (pos + len > length) len = length - pos;
            if (len <= 0) return "";
            var buf = new char[len]; CopyTo(pos, buf, 0, len); return new string(buf);
        }
        public string GetText() { return GetText(0, length); }
        public TextSnapshot Snapshot() { return new TextSnapshot(pieces.ToArray(), orig, add.Chunks(), length); }

        // ---- lines
        public int LineStart(int line)
        {
            if (line <= 0) return 0;
            if (line > lines) return length;
            EnsureCum();
            int n = pieces.Count, lo = 0, hi = n - 1;
            while (lo < hi) { int m = (lo + hi) >> 1; if (cumLines[m + 1] >= line) hi = m; else lo = m + 1; }
            var p = pieces[lo]; var b = B(p);
            int k = line - cumLines[lo];   // the k-th break inside this piece (1-based)
            int nlPos = b.NlAt(b.NlBefore(p.Start) + k - 1);
            return cumLen[lo] + (nlPos - p.Start) + 1;
        }
        // end of the line's text (before "\r\n" or "\n")
        public int LineEnd(int line)
        {
            int s = LineStart(line);
            int e = line >= lines ? length : LineStart(line + 1) - 1;
            if (e > s && CharAt(e - 1) == '\r') e--;
            return e;
        }
        // end including the line break
        public int LineEndFull(int line) { return line >= lines ? length : LineStart(line + 1); }
        public int LineOf(int pos)
        {
            if (pos <= 0) return 0;
            if (pos >= length) return lines;
            int off; int i = Find(pos, out off); var p = pieces[i]; var b = B(p);
            return cumLines[i] + b.NlBetween(p.Start, p.Start + off);
        }
        public string LineText(int line) { int s = LineStart(line); return GetText(s, LineEnd(line) - s); }
        public int LineLength(int line) { return LineEnd(line) - LineStart(line); }

        // ---- edits (raw: undo lives in Document)
        static int CountNl(string s) { int c = 0; foreach (var ch in s) if (ch == '\n') c++; return c; }
        public void Replace(int pos, int len, string text)
        {
            if (pos < 0 || len < 0 || pos + len > length) throw new ArgumentOutOfRangeException("pos");
            text = text ?? "";
            if (len == 0 && text.Length == 0) return;
            var pre = Changing; if (pre != null) pre(pos, len);   // v1.3: the text is still the old one here (the word index reads it)
            var info = new ChangeInfo { Pos = pos, RemovedLen = len, InsertedLen = text.Length, Line = LineOf(pos) };
            if (len > 0) info.LinesRemoved = DeleteRaw(pos, len);
            if (text.Length > 0) { InsertRaw(pos, text); info.LinesInserted = CountNl(text); }
            Version++;
            var h = Changed; if (h != null) h(info);
        }
        public void Insert(int pos, string text) { Replace(pos, 0, text); }
        public void Delete(int pos, int len) { Replace(pos, len, null); }

        void InsertRaw(int pos, string text)
        {
            int start = add.Append(text);
            var np = new Piece(1, start, text.Length, CountNl(text));
            int off; int i = Find(pos, out off);
            if (off == 0)
            {
                // typing at the end of the last typed piece just makes it longer
                if (i > 0) { var prev = pieces[i - 1]; if (prev.Buf == 1 && prev.Start + prev.Len == start) { prev.Len += np.Len; prev.Lines += np.Lines; pieces[i - 1] = prev; Invalidate(i - 1); Done(text.Length, np.Lines); return; } }
                pieces.Insert(i, np); Invalidate(i);
            }
            else
            {
                var p = pieces[i]; var b = B(p);
                var left = new Piece(p.Buf, p.Start, off, b.NlBetween(p.Start, p.Start + off));
                var right = new Piece(p.Buf, p.Start + off, p.Len - off, p.Lines - left.Lines);
                pieces[i] = left; pieces.Insert(i + 1, np); pieces.Insert(i + 2, right); Invalidate(i);
            }
            Done(text.Length, np.Lines);
        }
        void Done(int chars, int nls) { length += chars; lines += nls; }

        int DeleteRaw(int pos, int len)
        {
            int end = pos + len, off; int i = Find(pos, out off);
            int removedLines = 0;
            var keep = new List<Piece>(2);
            int j = i, cur = pos - off;   // cur = start of piece j
            if (off > 0) { var p = pieces[i]; var b = B(p); keep.Add(new Piece(p.Buf, p.Start, off, b.NlBetween(p.Start, p.Start + off))); }
            while (j < pieces.Count)
            {
                var p = pieces[j]; int pEnd = cur + p.Len;
                int from = Math.Max(pos, cur) - cur, to = Math.Min(end, pEnd) - cur;
                removedLines += B(p).NlBetween(p.Start + from, p.Start + to);
                j++;
                if (pEnd >= end)
                {
                    if (pEnd > end) { var b = B(p); int s = p.Start + (end - cur); keep.Add(new Piece(p.Buf, s, pEnd - end, b.NlBetween(s, p.Start + p.Len))); }
                    break;
                }
                cur = pEnd;
            }
            pieces.RemoveRange(i, j - i); pieces.InsertRange(i, keep); Invalidate(i);
            length -= len; lines -= removedLines;
            return removedLines;
        }

        // sequential reading without a lookup per char
        public IEnumerable<char> Chars(int from)
        {
            if (from >= length) yield break;
            int off; int i = Find(from, out off);
            for (; i < pieces.Count; i++)
            {
                var p = pieces[i]; var b = B(p);
                for (int k = off; k < p.Len; k++) yield return b[p.Start + k];
                off = 0;
            }
        }
    }
}
