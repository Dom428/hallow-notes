// Hallow Notes - text tools: JSON / XML pretty print and minify, sort lines, remove duplicate lines, trim trailing spaces,
// Base64 / URL / HTML encode and decode, SHA-256 / SHA-1 / SHA-512 / MD5 of the selection; and keystroke macros (record, play;
// v1.2: saved by name in settings.json).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Input;
using System.Xml;

namespace HallowNotes
{
    public static class TextTools
    {
        // ---- JSON: a tokenizer of our own, so key order, numbers and escapes are kept exactly
        public static string JsonFormat(string s, string indent, bool minify)
        {
            var sb = new StringBuilder(s.Length + s.Length / 4);
            int depth = 0;
            Action newline = () => { sb.Append('\n'); for (int k = 0; k < depth; k++) sb.Append(indent); };
            int i = 0, n = s.Length;
            int stackCheck = 0;
            while (i < n)
            {
                char c = s[i];
                if (c == '"')
                {
                    int e = i + 1; while (e < n && s[e] != '"') { if (s[e] == '\\') e++; e++; }
                    if (e >= n) throw new FormatException("A string isn't closed (from character " + i + ").");
                    sb.Append(s, i, e - i + 1); i = e + 1; continue;
                }
                if (c == '/' && i + 1 < n && (s[i + 1] == '/' || s[i + 1] == '*'))
                {
                    // JSONC comments are kept in pretty mode, dropped when minifying
                    int e = s[i + 1] == '/' ? s.IndexOf('\n', i) : s.IndexOf("*/", i + 2, StringComparison.Ordinal) + 2;
                    if (e < (s[i + 1] == '/' ? 0 : 2)) e = n;
                    if (!minify) { sb.Append(s.Substring(i, e - i).TrimEnd('\r', '\n')); if (s[i + 1] == '/') newline(); }
                    i = e; continue;
                }
                if (char.IsWhiteSpace(c)) { i++; continue; }
                switch (c)
                {
                    case '{': case '[':
                        stackCheck++;
                        int nx = i + 1; while (nx < n && char.IsWhiteSpace(s[nx])) nx++;
                        if (nx < n && (s[nx] == '}' || s[nx] == ']')) { sb.Append(c).Append(s[nx]); i = nx + 1; stackCheck--; continue; }
                        sb.Append(c); depth++; if (!minify) newline(); break;
                    case '}': case ']':
                        stackCheck--; if (stackCheck < 0) throw new FormatException("An extra '" + c + "' at character " + i + ".");
                        depth--; if (!minify) newline(); sb.Append(c); break;
                    case ',': sb.Append(','); if (!minify) newline(); break;
                    case ':': sb.Append(minify ? ":" : ": "); break;
                    default:
                        int st = i; while (i < n && !char.IsWhiteSpace(s[i]) && ",:{}[]\"/".IndexOf(s[i]) < 0) i++;
                        var word = s.Substring(st, i - st);
                        if (!(word == "true" || word == "false" || word == "null" || IsNumber(word))) throw new FormatException("Not JSON: '" + (word.Length > 20 ? word.Substring(0, 20) + "..." : word) + "' at character " + st + ".");
                        sb.Append(word); continue;
                }
                i++;
            }
            if (stackCheck != 0) throw new FormatException("A '{' or '[' isn't closed.");
            return sb.ToString();
        }
        static bool IsNumber(string w) { double d; return w.Length > 0 && (char.IsDigit(w[0]) || w[0] == '-') && double.TryParse(w, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d); }

        // ---- XML (the framework's own reader / writer; DTDs are not processed)
        public static string XmlFormat(string s, string indent, bool minify)
        {
            var doc = new XmlDocument { PreserveWhitespace = !minify && false, XmlResolver = null };
            var rs = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, IgnoreWhitespace = true };
            using (var r = XmlReader.Create(new StringReader(s), rs)) doc.Load(r);
            var ws = new XmlWriterSettings { Indent = !minify, IndentChars = indent, NewLineChars = "\n", NewLineHandling = NewLineHandling.Replace, OmitXmlDeclaration = !s.TrimStart().StartsWith("<?xml") };
            var sb = new StringBuilder();
            using (var w = XmlWriter.Create(sb, ws)) doc.Save(w);
            var res = sb.ToString();
            // XmlWriter writes encoding="utf-16" into a StringBuilder: keep what the original said
            if (!ws.OmitXmlDeclaration)
            {
                var m = System.Text.RegularExpressions.Regex.Match(s, "<\\?xml[^>]*\\?>");
                var m2 = System.Text.RegularExpressions.Regex.Match(res, "<\\?xml[^>]*\\?>");
                if (m.Success && m2.Success) res = m.Value + res.Substring(m2.Index + m2.Length);
            }
            return res;
        }

        // ---- lines
        public static string[] Lines(string s) { return s.Replace("\r\n", "\n").Split('\n'); }
        static string Join(string[] lines, string eol, bool trailing) { return string.Join(eol, lines) + (trailing ? eol : ""); }
        static bool EndsEol(string s) { return s.EndsWith("\n"); }
        public static string SortLines(string s, string eol, bool desc, bool ignoreCase, bool numeric)
        {
            bool tail = EndsEol(s); var lines = Lines(tail ? s.Substring(0, s.Length - (s.EndsWith("\r\n") ? 2 : 1)) : s);
            Comparison<string> cmp;
            if (numeric) cmp = (a, b) => { double x, y; bool xa = double.TryParse(a.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x), yb = double.TryParse(b.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y); if (xa && yb) return x.CompareTo(y); if (xa) return -1; if (yb) return 1; return string.CompareOrdinal(a, b); };
            else if (ignoreCase) cmp = (a, b) => { int c = string.Compare(a, b, StringComparison.OrdinalIgnoreCase); return c != 0 ? c : string.CompareOrdinal(a, b); };
            else cmp = string.CompareOrdinal;
            // stable
            var idx = Enumerable.Range(0, lines.Length).ToArray();
            Array.Sort(idx, (p, q) => { int c = cmp(lines[p], lines[q]); if (desc) c = -c; return c != 0 ? c : p.CompareTo(q); });
            return Join(idx.Select(k => lines[k]).ToArray(), eol, tail);
        }
        public static string RemoveDuplicates(string s, string eol, bool onlyAdjacent)
        {
            bool tail = EndsEol(s); var lines = Lines(tail ? s.Substring(0, s.Length - (s.EndsWith("\r\n") ? 2 : 1)) : s);
            var res = new List<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var l in lines)
            {
                if (onlyAdjacent) { if (res.Count > 0 && res[res.Count - 1] == l) continue; res.Add(l); }
                else if (seen.Add(l)) res.Add(l);
            }
            return Join(res.ToArray(), eol, tail);
        }
        public static string TrimTrailing(string s)
        {
            var sb = new StringBuilder(s.Length); int i = 0;
            while (i < s.Length)
            {
                int e = s.IndexOf('\n', i); int end = e < 0 ? s.Length : e;
                int lineEnd = end > i && s[end - 1] == '\r' ? end - 1 : end;
                int t = lineEnd; while (t > i && (s[t - 1] == ' ' || s[t - 1] == '\t')) t--;
                sb.Append(s, i, t - i); sb.Append(s, lineEnd, end - lineEnd);
                if (e < 0) break; sb.Append('\n'); i = e + 1;
            }
            return sb.ToString();
        }
        public static string TitleCase(string s) { return System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToLower()); }

        // ---- encode / decode (UTF-8 bytes)
        public static string Base64Encode(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); }
        public static string Base64Decode(string s)
        {
            var t = new string(s.Where(c => !char.IsWhiteSpace(c)).ToArray()).Replace('-', '+').Replace('_', '/');
            while (t.Length % 4 != 0) t += "=";
            return Encoding.UTF8.GetString(Convert.FromBase64String(t));
        }
        public static string UrlEncode(string s) { return Uri.EscapeDataString(s); }
        public static string UrlDecode(string s) { return Uri.UnescapeDataString(s.Replace('+', ' ')); }
        // v1.2: HTML entities (&lt; &amp; &quot; &#39; ... decode also knows the named ones like &eacute; and &#x1F600;)
        public static string HtmlEncode(string s) { return System.Net.WebUtility.HtmlEncode(s); }
        public static string HtmlDecode(string s) { return System.Net.WebUtility.HtmlDecode(s); }
        public static readonly string[] HashNames = { "SHA-256", "SHA-1", "SHA-512", "MD5" };
        public static string Hash(string s, string algo)
        {
            using (HashAlgorithm h = algo == "MD5" ? (HashAlgorithm)MD5.Create() : algo == "SHA-1" ? SHA1.Create() : algo == "SHA-512" ? SHA512.Create() : (HashAlgorithm)SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant();
        }
    }

    // keystroke macros: what was typed and which editing keys were pressed, played back through the same editor code
    public class Macro
    {
        public readonly List<MacroStep> Steps = new List<MacroStep>();
        public bool Recording { get; private set; }
        public void Start() { Steps.Clear(); Recording = true; EditorView.Recorder = s => { if (Recording) Add(s); }; }
        void Add(MacroStep s)
        {
            // typing in a row is one step (smaller, and plays back as one undo step per run)
            if (s.Text != null && Steps.Count > 0 && Steps[Steps.Count - 1].Text != null && s.Text != "\n" && Steps[Steps.Count - 1].Text.Length < 4000 && !Steps[Steps.Count - 1].Text.EndsWith("\n")) { Steps[Steps.Count - 1].Text += s.Text; return; }
            Steps.Add(new MacroStep { Text = s.Text, Key = s.Key, Mods = s.Mods });
        }
        public void Stop() { Recording = false; EditorView.Recorder = null; }
        // v1.2: saved by name (settings.json) and loaded back
        public SavedMacro ToSaved(string name)
        {
            return new SavedMacro { Name = name, Saved = DateTime.Now.ToString("s"), Steps = Steps.Select(s => new SavedStep { Text = s.Text, Key = (int)s.Key, Mods = (int)s.Mods }).ToList() };
        }
        public static Macro From(SavedMacro m)
        {
            var r = new Macro();
            if (m != null && m.Steps != null) foreach (var s in m.Steps) r.Steps.Add(new MacroStep { Text = s.Text, Key = (Key)s.Key, Mods = (ModifierKeys)s.Mods });
            return r;
        }
        public void LoadFrom(SavedMacro m) { if (Recording) return; Steps.Clear(); Steps.AddRange(From(m).Steps); }
        // a short description of a macro, for lists ("type "- ", End, type ";", Down, Home")
        public static string Describe(SavedMacro m, int max)
        {
            if (m == null || m.Steps == null || m.Steps.Count == 0) return "(empty)";
            var parts = m.Steps.Select(s => s.Text != null ? "type \"" + (s.Text.Length > 16 ? s.Text.Substring(0, 16) + "..." : s.Text).Replace("\n", "\\n").Replace("\t", "\\t") + "\"" : ((ModifierKeys)s.Mods == ModifierKeys.None ? "" : ((ModifierKeys)s.Mods).ToString().Replace(", ", "+") + "+") + (Key)s.Key);
            var res = string.Join(", ", parts.Take(max));
            return m.Steps.Count > max ? res + ", ..." : res;
        }
        public void Play(EditorView v, int times)
        {
            if (Recording || Steps.Count == 0) return;
            var keep = EditorView.Recorder; EditorView.Recorder = null;
            bool wasPlaying = EditorView.Playing; EditorView.Playing = true; v.CloseSuggestions();   // v1.3: no word list while a macro plays
            try
            {
                for (int t = 0; t < times; t++)
                    foreach (var s in Steps) { if (s.Text != null) v.TypeText(s.Text); else v.HandleKey(s.Key, s.Mods); }
            }
            finally { EditorView.Recorder = keep; EditorView.Playing = wasPlaying; }
        }
        // play until the caret reaches the end of the file (or stops moving)
        public int PlayToEnd(EditorView v, int max)
        {
            int n = 0;
            while (n < max)
            {
                int before = v.Caret, len = v.Document.Text.Length;
                Play(v, 1); n++;
                if (v.Caret >= v.Document.Text.Length || (v.Caret == before && v.Document.Text.Length == len)) break;
            }
            return n;
        }
    }
}
