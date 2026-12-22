// Hallow Notes - text encodings and line endings: detect on open (BOM, UTF-16 without BOM, valid UTF-8, else Windows-1252),
// load fast (one streamed read; ASCII and Windows-1252 files stay as bytes), save in the same encoding through a temp file.
// v1.4: UTF-16 / UTF-32 with or without a BOM and ~40 code pages (reopen with / convert to; detection is unchanged except UTF-32's BOM).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace HallowNotes
{
    // v1.4: + UTF-16 / UTF-32 with and without a BOM, and the Windows / ISO / DOS / East Asian code pages .NET 4.8 has built in (a code
    // page's value is its number; the first five keep their old values and names, so saved sessions still read)
    public enum Enc
    {
        Utf8, Utf8Bom, Utf16LE, Utf16BE, Win1252, Utf16LENoBom, Utf16BENoBom, Utf32LE, Utf32BE, Utf32LENoBom, Utf32BENoBom,
        Dos437 = 437, Dos850 = 850, Dos866 = 866, Win874 = 874, ShiftJis = 932, Gbk = 936, Korean = 949, Big5 = 950,
        Win1250 = 1250, Win1251 = 1251, Win1253 = 1253, Win1254 = 1254, Win1255 = 1255, Win1256 = 1256, Win1257 = 1257, Win1258 = 1258,
        Koi8R = 20866, Koi8U = 21866, Iso8859_1 = 28591, Iso8859_2 = 28592, Iso8859_3 = 28593, Iso8859_4 = 28594, Iso8859_5 = 28595,
        Iso8859_6 = 28596, Iso8859_7 = 28597, Iso8859_8 = 28598, Iso8859_9 = 28599, Iso8859_13 = 28603, Iso8859_15 = 28605,
        EucJp = 51932, EucKr = 51949, Gb18030 = 54936
    }
    public enum Eol { CRLF, LF, CR }

    public static class Encodings
    {
        // v1.4: the Unicode ones (the top of the menus), then the code pages by region (like Notepad++'s "Character sets")
        public static readonly Enc[] Unicode = { Enc.Utf8, Enc.Utf8Bom, Enc.Utf16LE, Enc.Utf16LENoBom, Enc.Utf16BE, Enc.Utf16BENoBom, Enc.Utf32LE, Enc.Utf32LENoBom, Enc.Utf32BE, Enc.Utf32BENoBom };
        public static readonly KeyValuePair<string, Enc[]>[] Groups = {
            G("Arabic", Enc.Win1256, Enc.Iso8859_6),
            G("Baltic", Enc.Win1257, Enc.Iso8859_4, Enc.Iso8859_13),
            G("Central European", Enc.Win1250, Enc.Iso8859_2),
            G("Chinese", Enc.Gb18030, Enc.Gbk, Enc.Big5),
            G("Cyrillic", Enc.Win1251, Enc.Iso8859_5, Enc.Koi8R, Enc.Koi8U, Enc.Dos866),
            G("Greek", Enc.Win1253, Enc.Iso8859_7),
            G("Hebrew", Enc.Win1255, Enc.Iso8859_8),
            G("Japanese", Enc.ShiftJis, Enc.EucJp),
            G("Korean", Enc.Korean, Enc.EucKr),
            G("South European", Enc.Iso8859_3),
            G("Thai", Enc.Win874),
            G("Turkish", Enc.Win1254, Enc.Iso8859_9),
            G("Vietnamese", Enc.Win1258),
            G("Western European", Enc.Win1252, Enc.Iso8859_1, Enc.Iso8859_15, Enc.Dos850, Enc.Dos437) };
        static KeyValuePair<string, Enc[]> G(string name, params Enc[] e) { return new KeyValuePair<string, Enc[]>(name, e); }
        public static readonly Enc[] All = Unicode.Concat(Groups.SelectMany(g => g.Value)).ToArray();
        public static bool IsUnicode(Enc e) { return (int)e < 400 && e != Enc.Win1252; }
        public static bool IsWide(Enc e) { return IsUnicode(e) && e != Enc.Utf8 && e != Enc.Utf8Bom; }
        // the same encoding with a BOM (UTF-8 -> UTF-8 with BOM...); a code page has none
        public static Enc WithBom(Enc e)
        {
            switch (e) { case Enc.Utf8: return Enc.Utf8Bom; case Enc.Utf16LENoBom: return Enc.Utf16LE; case Enc.Utf16BENoBom: return Enc.Utf16BE; case Enc.Utf32LENoBom: return Enc.Utf32LE; case Enc.Utf32BENoBom: return Enc.Utf32BE; }
            return e;
        }
        public static int CodePage(Enc e)
        {
            switch (e)
            {
                case Enc.Utf8: case Enc.Utf8Bom: return 65001;
                case Enc.Utf16LE: case Enc.Utf16LENoBom: return 1200;
                case Enc.Utf16BE: case Enc.Utf16BENoBom: return 1201;
                case Enc.Utf32LE: case Enc.Utf32LENoBom: return 12000;
                case Enc.Utf32BE: case Enc.Utf32BENoBom: return 12001;
                case Enc.Win1252: return 1252;
            }
            return (int)e;
        }
        public static string Name(Enc e)
        {
            switch (e)
            {
                case Enc.Utf8: return "UTF-8"; case Enc.Utf8Bom: return "UTF-8 with BOM";
                case Enc.Utf16LE: return "UTF-16 LE"; case Enc.Utf16LENoBom: return "UTF-16 LE without BOM";
                case Enc.Utf16BE: return "UTF-16 BE"; case Enc.Utf16BENoBom: return "UTF-16 BE without BOM";
                case Enc.Utf32LE: return "UTF-32 LE"; case Enc.Utf32LENoBom: return "UTF-32 LE without BOM";
                case Enc.Utf32BE: return "UTF-32 BE"; case Enc.Utf32BENoBom: return "UTF-32 BE without BOM";
                case Enc.Win1252: return "Windows-1252";
                case Enc.Dos437: return "OEM 437 (DOS US)"; case Enc.Dos850: return "OEM 850 (DOS Western)"; case Enc.Dos866: return "OEM 866 (DOS Cyrillic)";
                case Enc.Win874: return "Windows-874 (Thai)"; case Enc.ShiftJis: return "Shift-JIS"; case Enc.Gbk: return "GBK (936)"; case Enc.Korean: return "Windows-949 (Korean)"; case Enc.Big5: return "Big5";
                case Enc.Koi8R: return "KOI8-R"; case Enc.Koi8U: return "KOI8-U"; case Enc.EucJp: return "EUC-JP"; case Enc.EucKr: return "EUC-KR"; case Enc.Gb18030: return "GB18030";
            }
            int cp = (int)e;
            if (cp >= 1250 && cp <= 1258) return "Windows-" + cp;
            if (cp >= 28591 && cp <= 28605) return "ISO-8859-" + (cp - 28590);
            return "Code page " + cp;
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
                case Enc.Utf8: case Enc.Utf8Bom: return new UTF8Encoding(false);
                case Enc.Utf16LE: case Enc.Utf16LENoBom: return new UnicodeEncoding(false, false);
                case Enc.Utf16BE: case Enc.Utf16BENoBom: return new UnicodeEncoding(true, false);
                case Enc.Utf32LE: case Enc.Utf32LENoBom: return new UTF32Encoding(false, false);
                case Enc.Utf32BE: case Enc.Utf32BENoBom: return new UTF32Encoding(true, false);
                case Enc.Win1252: return Win1252;
            }
            // v1.4: a code page, with '?' for what it can't hold (never Windows' "best fit" guesses) - asked about before saving
            lock (pages)
            {
                Encoding x;
                if (!pages.TryGetValue((int)e, out x)) pages[(int)e] = x = Encoding.GetEncoding((int)e, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
                return x;
            }
        }
        static readonly Dictionary<int, Encoding> pages = new Dictionary<int, Encoding>();
        // v1.4: whether this PC's .NET has the code page (all of the list ship with .NET Framework 4.8)
        public static bool Available(Enc e) { try { return Get(e) != null; } catch { return false; } }
        public static byte[] Bom(Enc e)
        {
            switch (e)
            {
                case Enc.Utf8Bom: return new byte[] { 0xEF, 0xBB, 0xBF };
                case Enc.Utf16LE: return new byte[] { 0xFF, 0xFE };
                case Enc.Utf16BE: return new byte[] { 0xFE, 0xFF };
                case Enc.Utf32LE: return new byte[] { 0xFF, 0xFE, 0, 0 };
                case Enc.Utf32BE: return new byte[] { 0, 0, 0xFE, 0xFF };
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
            // v1.4: UTF-32 by its BOM (checked before UTF-16 LE's, which starts the same)
            if (len >= 4 && b[0] == 0xFF && b[1] == 0xFE && b[2] == 0 && b[3] == 0) { bom = 4; return Enc.Utf32LE; }
            if (len >= 4 && b[0] == 0 && b[1] == 0 && b[2] == 0xFE && b[3] == 0xFF) { bom = 4; return Enc.Utf32BE; }
            if (len >= 2 && b[0] == 0xFF && b[1] == 0xFE) { bom = 2; return Enc.Utf16LE; }
            if (len >= 2 && b[0] == 0xFE && b[1] == 0xFF) { bom = 2; return Enc.Utf16BE; }
            // UTF-16 without a BOM: mostly-ASCII text has a NUL in every other byte
            int sample = Math.Min(len, 4096) & ~1;
            if (sample >= 4)
            {
                int evenNul = 0, oddNul = 0;
                for (int i = 0; i < sample; i += 2) { if (b[i] == 0) evenNul++; if (b[i + 1] == 0) oddNul++; }
                int pairs = sample / 2;
                // v1.4: kept without a BOM when saved (before 1.4 saving added one)
                if (oddNul > pairs * 0.4 && evenNul < pairs * 0.05) return Enc.Utf16LENoBom;
                if (evenNul > pairs * 0.4 && oddNul < pairs * 0.05) return Enc.Utf16BENoBom;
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
                // v1.4: reading a file that starts with the BOM of the encoding asked for (with or without BOM) skips the BOM and keeps it
                enc = force.Value; var wb = WithBom(enc); var bb = Bom(wb);
                if (bb.Length > 0 && StartsWith(data, bb)) { enc = wb; bom = bb.Length; } else bom = 0;
            }
            var r = new Loaded { Encoding = enc, Bytes = data.Length };
            int len = data.Length - bom;
            // a NUL in the first 8 KB of an 8-bit file = probably binary (opened anyway, as Windows-1252, read as-is)
            if (!IsWide(enc)) for (int i = bom; i < Math.Min(data.Length, bom + 8192); i++) if (data[i] == 0) { r.Binary = true; break; }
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
        // characters this encoding can't hold (a code page) - asked about before saving
        public static bool CanHold(TextSnapshot snap, Enc enc)
        {
            if (IsUnicode(enc)) return true;
            bool ok = true;
            if (enc == Enc.Win1252)
            {
                var map = new HashSet<char>(Map1252);
                snap.Each((b, n) => { if (!ok) return; for (int i = 0; i < n; i++) if (b[i] >= 0x80 && !map.Contains(b[i])) { ok = false; return; } });
                return ok;
            }
            // v1.4: any other code page - encoded once with an encoder that stops at the first character it can't hold
            var strict = Encoding.GetEncoding(CodePage(enc), EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback);
            var encoder = strict.GetEncoder(); byte[] outBuf = null;
            snap.Each((b, n) =>
            {
                if (!ok) return;
                int max = strict.GetMaxByteCount(n); if (outBuf == null || outBuf.Length < max) outBuf = new byte[max];
                try { encoder.GetBytes(b, 0, n, outBuf, 0, false); } catch (EncoderFallbackException) { ok = false; }
            });
            if (ok) try { encoder.GetBytes(new char[0], 0, 0, new byte[16], 0, true); } catch (EncoderFallbackException) { ok = false; }
            return ok;
        }
    }
}
