// Hallow Notes - text encodings and line endings: detect on open (BOM, UTF-16 without BOM, valid UTF-8, else Windows-1252),
// load fast (one streamed read; ASCII and Windows-1252 files stay as bytes), save in the same encoding through a temp file.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace HallowNotes
{
    public enum Enc { Utf8, Utf8Bom, Utf16LE, Utf16BE, Win1252 }
    public enum Eol { CRLF, LF, CR }

    public static class Encodings
    {
        public static readonly Enc[] All = { Enc.Utf8, Enc.Utf8Bom, Enc.Utf16LE, Enc.Utf16BE, Enc.Win1252 };
        public static string Name(Enc e)
        {
            switch (e) { case Enc.Utf8Bom: return "UTF-8 with BOM"; case Enc.Utf16LE: return "UTF-16 LE"; case Enc.Utf16BE: return "UTF-16 BE"; case Enc.Win1252: return "Windows-1252"; }
            return "UTF-8";
        }
        public static Enc Parse(string s, Enc fallback)
        {
            foreach (var e in All) if (string.Equals(Name(e), s, StringComparison.OrdinalIgnoreCase) || string.Equals(e.ToString(), s, StringComparison.OrdinalIgnoreCase)) return e;
            return fallback;
        }
        public static string EolName(Eol e) { return e == Eol.LF ? "LF" : e == Eol.CR ? "CR" : "CRLF"; }
        public static string EolText(Eol e) { return e == Eol.LF ? "\n" : e == Eol.CR ? "\r" : "\r\n"; }
        public static Eol ParseEol(string s, Eol fallback) { return s == "LF" ? Eol.LF : s == "CR" ? Eol.CR : s == "CRLF" ? Eol.CRLF : fallback; }

        static Encoding w1252;
        public static Encoding Win1252 { get { if (w1252 == null) w1252 = Encoding.GetEncoding(1252, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback); return w1252; } }
        // the encoding without a preamble (the BOM is written by Save itself)
        public static Encoding Get(Enc e)
        {
            switch (e)
            {
                case Enc.Utf16LE: return new UnicodeEncoding(false, false);
                case Enc.Utf16BE: return new UnicodeEncoding(true, false);
                case Enc.Win1252: return Win1252;
            }
            return new UTF8Encoding(false);
        }
        public static byte[] Bom(Enc e)
        {
            switch (e)
            {
                case Enc.Utf8Bom: return new byte[] { 0xEF, 0xBB, 0xBF };
                case Enc.Utf16LE: return new byte[] { 0xFF, 0xFE };
                case Enc.Utf16BE: return new byte[] { 0xFE, 0xFF };
            }
            return new byte[0];
        }
        static char[] map1252;
        public static char[] Map1252
        {
            get
            {
                if (map1252 != null) return map1252;
                var m = new char[256]; var bytes = new byte[256]; for (int i = 0; i < 256; i++) bytes[i] = (byte)i;
                var chars = Win1252.GetChars(bytes); Array.Copy(chars, m, 256);
                return map1252 = m;
            }
        }

        // ---- detection
        public static Enc Detect(byte[] b, int len, out int bom)
        {
            bom = 0;
            if (len >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { bom = 3; return Enc.Utf8Bom; }
            if (len >= 2 && b[0] == 0xFF && b[1] == 0xFE) { bom = 2; return Enc.Utf16LE; }
            if (len >= 2 && b[0] == 0xFE && b[1] == 0xFF) { bom = 2; return Enc.Utf16BE; }
            // UTF-16 without a BOM: mostly-ASCII text has a NUL in every other byte
            int sample = Math.Min(len, 4096) & ~1;
            if (sample >= 4)
            {
                int evenNul = 0, oddNul = 0;
                for (int i = 0; i < sample; i += 2) { if (b[i] == 0) evenNul++; if (b[i + 1] == 0) oddNul++; }
                int pairs = sample / 2;
                if (oddNul > pairs * 0.4 && evenNul < pairs * 0.05) return Enc.Utf16LE;
                if (evenNul > pairs * 0.4 && oddNul < pairs * 0.05) return Enc.Utf16BE;
            }
            return IsUtf8(b, 0, len) ? Enc.Utf8 : Enc.Win1252;
        }
        // strict UTF-8 check (overlongs and surrogates rejected); a sequence cut off at the very end counts as valid
        public static bool IsUtf8(byte[] b, int start, int len)
        {
            int i = start, end = start + len;
            while (i < end)
            {
                byte c = b[i];
                if (c < 0x80) { i++; continue; }
                int n; int min;
                if ((c & 0xE0) == 0xC0) { n = 1; min = 0x80; } else if ((c & 0xF0) == 0xE0) { n = 2; min = 0x800; } else if ((c & 0xF8) == 0xF0) { n = 3; min = 0x10000; } else return false;
                if (i + n >= end) return true;
                int cp = c & (0x3F >> n);
                for (int k = 1; k <= n; k++) { byte d = b[i + k]; if ((d & 0xC0) != 0x80) return false; cp = (cp << 6) | (d & 0x3F); }
                if (cp < min || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF)) return false;
                i += n + 1;
            }
            return true;
        }

        // ---- loading
        public class Loaded
        {
            public TextBuffer Buffer; public Enc Encoding; public Eol Eol; public bool CrOnly; public long Bytes; public bool Binary;
            public double ReadMs, ScanMs;
        }
        public static byte[] ReadAll(string path)
        {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan))
            {
                long l = f.Length; if (l > int.MaxValue - 64) throw new IOException("The file is larger than 2 GB - too big for Hallow Notes.");
                var data = new byte[l]; int done = 0;
                while (done < l) { int n = f.Read(data, done, (int)Math.Min(1 << 22, l - done)); if (n <= 0) break; done += n; }
                if (done < l) Array.Resize(ref data, done);
                return data;
            }
        }
        public static Loaded Load(string path, Enc? force)
        {
            var sw = Stopwatch.StartNew();
            var data = ReadAll(path);
            var r = Decode(data, force);
            r.ReadMs = sw.Elapsed.TotalMilliseconds - r.ScanMs;
            return r;
        }
        public static Loaded Decode(byte[] data, Enc? force)
        {
            var sw = Stopwatch.StartNew();
            int bom; var enc = Detect(data, data.Length, out bom);
            if (force.HasValue)
            {
                enc = force.Value; int b2;
                var natural = Detect(data, data.Length, out b2);
                bom = (natural == enc && b2 > 0) || (Bom(enc).Length > 0 && StartsWith(data, Bom(enc))) ? Bom(enc).Length : 0;
            }
            var r = new Loaded { Encoding = enc, Bytes = data.Length };
            int len = data.Length - bom;
            // a NUL in the first 8 KB of an 8-bit file = probably binary (opened anyway, as Windows-1252, read as-is)
            if (enc != Enc.Utf16LE && enc != Enc.Utf16BE) for (int i = bom; i < Math.Min(data.Length, bom + 8192); i++) if (data[i] == 0) { r.Binary = true; break; }
            if (enc == Enc.Utf8 || enc == Enc.Utf8Bom || enc == Enc.Win1252)
            {
                // one pass: ASCII? and how many line breaks
                bool ascii = true; int nls = 0, crs = 0;
                for (int i = bom; i < data.Length; i++) { byte c = data[i]; if (c == 10) nls++; else if (c == 13) crs++; else if (c >= 0x80) ascii = false; }
                if (ascii || enc == Enc.Win1252)
                {
                    bool crOnly = nls == 0 && crs > 0;
                    if (crOnly) { for (int i = bom; i < data.Length; i++) if (data[i] == 13) data[i] = 10; nls = crs; }
                    var pos = new int[nls]; int k = 0;
                    for (int i = bom; i < data.Length; i++) if (data[i] == 10) pos[k++] = i - bom;
                    r.Buffer = new ByteBuffer(data, bom, len, ascii ? null : Map1252, pos, nls);
                    r.CrOnly = crOnly; r.Eol = crOnly ? Eol.CR : GuessEol(r.Buffer);
                    r.ScanMs = sw.Elapsed.TotalMilliseconds;
                    return r;
                }
            }
            var e = Get(enc);
            var chars = e.GetChars(data, bom, len);
            data = null;
            r.CrOnly = Array.IndexOf(chars, '\n') < 0 && Array.IndexOf(chars, '\r') >= 0;
            if (r.CrOnly) for (int i = 0; i < chars.Length; i++) if (chars[i] == '\r') chars[i] = '\n';
            r.Buffer = new CharBuffer(chars, chars.Length);
            r.Eol = r.CrOnly ? Eol.CR : GuessEol(r.Buffer);
            r.ScanMs = sw.Elapsed.TotalMilliseconds;
            return r;
        }
        static bool StartsWith(byte[] d, byte[] p) { if (d.Length < p.Length) return false; for (int i = 0; i < p.Length; i++) if (d[i] != p[i]) return false; return true; }
        // the first 1000 line breaks vote
        public static Eol GuessEol(TextBuffer b)
        {
            int crlf = 0, lf = 0, n = Math.Min(b.NlCount, 1000);
            for (int k = 0; k < n; k++) { int p = b.NlAt(k); if (p > 0 && b[p - 1] == '\r') crlf++; else lf++; }
            if (crlf == 0 && lf == 0) return Eol.CRLF;
            return lf > crlf ? Eol.LF : Eol.CRLF;
        }

        // ---- saving: the text in the encoding (and with the BOM) asked for; CR-only files get their "\n" written as "\r"
        public static void Write(TextSnapshot snap, Stream s, Enc enc, bool crOnly)
        {
            var bom = Bom(enc); s.Write(bom, 0, bom.Length);
            var encoder = Get(enc).GetEncoder();
            byte[] outBuf = null;
            snap.Each((buf, n) =>
            {
                if (crOnly) for (int i = 0; i < n; i++) if (buf[i] == '\n') buf[i] = '\r';
                int max = Get(enc).GetMaxByteCount(n);
                if (outBuf == null || outBuf.Length < max) outBuf = new byte[max];
                int got = encoder.GetBytes(buf, 0, n, outBuf, 0, false);
                s.Write(outBuf, 0, got);
            });
            var tail = new byte[16]; int t = encoder.GetBytes(new char[0], 0, 0, tail, 0, true); s.Write(tail, 0, t);
        }
        public static byte[] ToBytes(string text, Enc enc)
        {
            using (var ms = new MemoryStream()) { Write(new PieceTable(text).Snapshot(), ms, enc, false); return ms.ToArray(); }
        }
        // characters this encoding can't hold (Windows-1252 only) - asked about before saving
        public static bool CanHold(TextSnapshot snap, Enc enc)
        {
            if (enc != Enc.Win1252) return true;
            bool ok = true; var map = new HashSet<char>(Map1252);
            snap.Each((b, n) => { if (!ok) return; for (int i = 0; i < n; i++) if (b[i] >= 0x80 && !map.Contains(b[i])) { ok = false; return; } });
            return ok;
        }
    }
}
