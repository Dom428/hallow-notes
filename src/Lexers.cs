// Hallow Notes - syntax highlighting: a small lexer per language. Each lexes ONE line, given the state the previous line ended in
// (inside a block comment, a multi-line string, a code fence...), and returns the state this line ends in. LexCache keeps the state
// at the start of every line it has seen; an edit re-lexes from the edited line until the states match the old ones again.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowNotes
{
    public enum TK : byte { Text, Keyword, Type, String, Number, Comment, Preproc, Operator, Function, Tag, Attr, Variable, Key, Heading, Section, Emphasis, Link, Code, Punct }
    public struct Tok { public int Start, Len; public TK Kind; public Tok(int s, int l, TK k) { Start = s; Len = l; Kind = k; } }

    public abstract class Lexer
    {
        public abstract int Lex(string s, int state, List<Tok> t);
        // v1.5: is a line that starts in this state inside something spanning lines (a comment, a string, a code fence)? - folding
        public virtual bool InSpan(int state) { return state != 0; }
        // v1.6: the language's own words (keywords, types, constants) as it writes them - word completion
        public virtual IEnumerable<string> OwnWords { get { return new string[0]; } }
        public virtual bool AnyCase { get { return false; } }   // SELECT = select
        protected static void Add(List<Tok> t, int s, int e, TK k) { if (t != null && e > s) t.Add(new Tok(s, e - s, k)); }
        protected static bool IsIdStart(char c) { return char.IsLetter(c) || c == '_'; }
        protected static bool IsId(char c) { return char.IsLetterOrDigit(c) || c == '_'; }
        protected static bool At(string s, int i, string w) { return w.Length > 0 && i + w.Length <= s.Length && string.CompareOrdinal(s, i, w, 0, w.Length) == 0; }
        protected static bool AtCi(string s, int i, string w) { return i + w.Length <= s.Length && string.Compare(s, i, w, 0, w.Length, StringComparison.OrdinalIgnoreCase) == 0; }
        protected static int SkipWs(string s, int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\t')) i++; return i; }
        protected static int Number(string s, int i)
        {
            int n = s.Length;
            if (s[i] == '0' && i + 1 < n && (s[i + 1] == 'x' || s[i + 1] == 'X' || s[i + 1] == 'b' || s[i + 1] == 'B')) { i += 2; while (i < n && (Uri.IsHexDigit(s[i]) || s[i] == '_')) i++; }
            else
            {
                while (i < n && (char.IsDigit(s[i]) || s[i] == '_' || s[i] == '.')) { if (s[i] == '.' && (i + 1 >= n || !char.IsDigit(s[i + 1]))) break; i++; }
                if (i < n && (s[i] == 'e' || s[i] == 'E') && i + 1 < n && (char.IsDigit(s[i + 1]) || ((s[i + 1] == '+' || s[i + 1] == '-') && i + 2 < n && char.IsDigit(s[i + 2])))) { i += 2; while (i < n && char.IsDigit(s[i])) i++; }
            }
            while (i < n && char.IsLetter(s[i])) i++;   // suffixes: 10f, 5UL, 2px...
            return i;
        }
        // a string from i (the opening quote) to its closing quote, or to the end of the line
        protected static int QuotedEnd(string s, int i, char q, char esc)
        {
            int n = s.Length; i++;
            while (i < n) { char c = s[i]; if (esc != '\0' && c == esc) { i += 2; continue; } if (c == q) return i + 1; i++; }
            return n;
        }
    }

    // ---- C-like languages, PowerShell, Python, SQL, Lua, JSON: configured, not hand-written
    public class MultiLine { public string Open, Close; public char Escape; public bool Doubled; public TK Kind = TK.String; }
    public class CLexer : Lexer
    {
        public HashSet<string> Keywords = new HashSet<string>(), Types = new HashSet<string>(), Constants = new HashSet<string>();
        public bool CaseInsensitive, HashPreproc, DollarVars, AtDecorators, JsonKeys, DashIdents, DashParams, Funcs = true;
        // v1.2: ShortChars = a ' that doesn't close within a char literal is not a string (Rust lifetimes 'a); MacroBang = name!( is a
        // macro call (Rust); ShellVars = $1 $# $? $@ $$ and $(...) are variables (shell, make)
        public bool ShortChars, MacroBang, ShellVars;
        public string[] LineComments = new string[0];
        public string[][] Blocks = new string[0][];
        public List<MultiLine> Multi = new List<MultiLine>();
        public string Quotes = "\"'"; public char Escape = '\\';
        public string Operators = "+-*/%=<>!&|^~?:";

        readonly List<string> own = new List<string>();
        public override IEnumerable<string> OwnWords { get { return own; } }
        public override bool AnyCase { get { return CaseInsensitive; } }
        public CLexer Kw(string words) { foreach (var w in words.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)) { own.Add(w); Keywords.Add(CaseInsensitive ? w.ToLowerInvariant() : w); } return this; }
        public CLexer Ty(string words) { foreach (var w in words.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)) { own.Add(w); Types.Add(CaseInsensitive ? w.ToLowerInvariant() : w); } return this; }
        public CLexer Co(string words) { foreach (var w in words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { own.Add(w); Constants.Add(CaseInsensitive ? w.ToLowerInvariant() : w); } return this; }

        int Close(string s, int i, string close, char esc, bool doubled)
        {
            int n = s.Length;
            while (i < n)
            {
                if (esc != '\0' && s[i] == esc) { i += 2; continue; }
                if (At(s, i, close)) { if (doubled && close.Length == 1 && i + 1 < n && s[i + 1] == close[0]) { i += 2; continue; } return i + close.Length; }
                i++;
            }
            return -1;
        }

        public override int Lex(string s, int state, List<Tok> t)
        {
            int n = s.Length, i = 0;
            if (state > 0 && state < 10 && state - 1 < Blocks.Length)
            {
                int e = Close(s, 0, Blocks[state - 1][1], '\0', false);
                if (e < 0) { Add(t, 0, n, TK.Comment); return state; }
                Add(t, 0, e, TK.Comment); i = e; state = 0;
            }
            else if (state >= 10 && state - 10 < Multi.Count)
            {
                var m = Multi[state - 10];
                int e = Close(s, 0, m.Close, m.Escape, m.Doubled);
                if (e < 0) { Add(t, 0, n, m.Kind); return state; }
                Add(t, 0, e, m.Kind); i = e; state = 0;
            }
            else state = 0;
            bool firstToken = true;
            while (i < n)
            {
                char c = s[i];
                if (c == ' ' || c == '\t') { i++; continue; }
                if (HashPreproc && c == '#' && firstToken) { Add(t, i, n, TK.Preproc); return 0; }
                firstToken = false;
                bool done = false;
                for (int b = 0; b < Blocks.Length && !done; b++)
                    if (At(s, i, Blocks[b][0]))
                    {
                        int e = Close(s, i + Blocks[b][0].Length, Blocks[b][1], '\0', false);
                        if (e < 0) { Add(t, i, n, TK.Comment); return b + 1; }
                        Add(t, i, e, TK.Comment); i = e; done = true;
                    }
                if (done) continue;
                foreach (var lc in LineComments) if (At(s, i, lc)) { Add(t, i, n, TK.Comment); return 0; }
                for (int m = 0; m < Multi.Count && !done; m++)
                {
                    var ml = Multi[m];
                    if (!At(s, i, ml.Open)) continue;
                    int e = Close(s, i + ml.Open.Length, ml.Close, ml.Escape, ml.Doubled);
                    if (e < 0) { Add(t, i, n, ml.Kind); return 10 + m; }
                    Add(t, i, e, ml.Kind); i = e; done = true;
                }
                if (done) continue;
                if (ShortChars && c == '\'')
                {
                    // 'a' '\n' '\u{1F600}' are chars; 'a in &'a str is a lifetime (shown as an attribute)
                    int e = QuotedEnd(s, i, c, Escape);
                    bool closed = e <= n && e - 1 > i && s[e - 1] == '\'';
                    if (!closed || (e - i > 4 && !(i + 1 < n && s[i + 1] == '\\' && e - i <= 12)))
                    {
                        int k = i + 1; while (k < n && IsId(s[k])) k++;
                        Add(t, i, k, TK.Attr); i = Math.Max(k, i + 1); continue;
                    }
                    Add(t, i, e, TK.String); i = e; continue;
                }
                if (Quotes.IndexOf(c) >= 0)
                {
                    int e = QuotedEnd(s, i, c, Escape);
                    var kind = TK.String;
                    if (JsonKeys) { int k = SkipWs(s, e); if (k < n && s[k] == ':') kind = TK.Key; }
                    Add(t, i, e, kind); i = e; continue;
                }
                if (char.IsDigit(c) || (c == '.' && i + 1 < n && char.IsDigit(s[i + 1]) && (i == 0 || !IsId(s[i - 1]))))
                {
                    int e = Number(s, i); Add(t, i, e, TK.Number); i = e; continue;
                }
                if (ShellVars && c == '$' && i + 1 < n && ("#?@*$!-0123456789(<^".IndexOf(s[i + 1]) >= 0))
                {
                    int e = i + 2;
                    if (s[i + 1] == '(') { int depth = 1; while (e < n && depth > 0) { if (s[e] == '(') depth++; else if (s[e] == ')') depth--; e++; } }
                    Add(t, i, e, TK.Variable); i = e; continue;
                }
                if (DollarVars && c == '$' && i + 1 < n && (IsIdStart(s[i + 1]) || s[i + 1] == '{' || s[i + 1] == '_'))
                {
                    int e = i + 1;
                    if (s[e] == '{') { int cl = s.IndexOf('}', e); e = cl < 0 ? n : cl + 1; }
                    else while (e < n && (IsId(s[e]) || (s[e] == ':' && e + 1 < n && IsIdStart(s[e + 1])))) e++;
                    Add(t, i, e, TK.Variable); i = e; continue;
                }
                if (AtDecorators && c == '@' && i + 1 < n && IsIdStart(s[i + 1]))
                {
                    int e = i + 1; while (e < n && (IsId(s[e]) || s[e] == '.')) e++;
                    Add(t, i, e, TK.Attr); i = e; continue;
                }
                if (DashParams && c == '-' && i + 1 < n && IsIdStart(s[i + 1]) && (i == 0 || !IsId(s[i - 1])))
                {
                    int e = i + 1; while (e < n && IsId(s[e])) e++;
                    var w = s.Substring(i, e - i).ToLowerInvariant();
                    Add(t, i, e, Keywords.Contains(w) ? TK.Keyword : TK.Attr); i = e; continue;
                }
                if (IsIdStart(c))
                {
                    int e = i + 1;
                    while (e < n && (IsId(s[e]) || (DashIdents && s[e] == '-' && e + 1 < n && char.IsLetter(s[e + 1])))) e++;
                    var w = s.Substring(i, e - i); var key = CaseInsensitive ? w.ToLowerInvariant() : w;
                    TK k = TK.Text;
                    if (Keywords.Contains(key)) k = TK.Keyword;
                    else if (Types.Contains(key)) k = TK.Type;
                    else if (Constants.Contains(key)) k = TK.Number;
                    else if (DashIdents && w.IndexOf('-') > 0) k = TK.Function;
                    else if (MacroBang && e < n && s[e] == '!' && (e + 1 >= n || s[e + 1] != '=')) { Add(t, i, e + 1, TK.Preproc); i = e + 1; continue; }
                    else if (Funcs) { int a = SkipWs(s, e); if (a < n && s[a] == '(') k = TK.Function; }
                    Add(t, i, e, k); i = e; continue;
                }
                if (Operators.IndexOf(c) >= 0) { int e = i + 1; while (e < n && Operators.IndexOf(s[e]) >= 0 && e - i < 3) e++; Add(t, i, e, TK.Operator); i = e; continue; }
                if ("()[]{},;.".IndexOf(c) >= 0) { Add(t, i, i + 1, TK.Punct); i++; continue; }
                i++;
            }
            return 0;
        }
    }

    // ---- XML / HTML: 0 text, 1 in a tag, 2 comment, 3 CDATA, 4/5 attribute value "..." / '...', 6 <? ?>
    public class XmlLexer : Lexer
    {
        public override bool InSpan(int state) { return state == 2 || state == 3 || state == 6; }   // a comment, CDATA, <? ?> (a tag over lines folds by its tags)
        public override int Lex(string s, int state, List<Tok> t)
        {
            int n = s.Length, i = 0;
            while (i < n)
            {
                if (state == 2 || state == 3 || state == 6)
                {
                    string close = state == 2 ? "-->" : state == 3 ? "]]>" : "?>";
                    int e = s.IndexOf(close, i, StringComparison.Ordinal);
                    var k = state == 2 ? TK.Comment : state == 3 ? TK.Code : TK.Preproc;
                    if (e < 0) { Add(t, i, n, k); return state; }
                    Add(t, i, e + close.Length, k); i = e + close.Length; state = 0; continue;
                }
                if (state == 4 || state == 5)
                {
                    int e = s.IndexOf(state == 4 ? '"' : '\'', i);
                    if (e < 0) { Add(t, i, n, TK.String); return state; }
                    Add(t, i, e + 1, TK.String); i = e + 1; state = 1; continue;
                }
                char c = s[i];
                if (state == 1)
                {
                    if (c == ' ' || c == '\t') { i++; continue; }
                    if (c == '>') { Add(t, i, i + 1, TK.Tag); i++; state = 0; continue; }
                    if (c == '/' && i + 1 < n && s[i + 1] == '>') { Add(t, i, i + 2, TK.Tag); i += 2; state = 0; continue; }
                    if (c == '"' || c == '\'') { state = c == '"' ? 4 : 5; Add(t, i, i + 1, TK.String); i++; continue; }
                    if (c == '=') { Add(t, i, i + 1, TK.Operator); i++; continue; }
                    int e = i; while (e < n && " \t=>/\"'".IndexOf(s[e]) < 0) e++;
                    if (e == i) e++;
                    Add(t, i, e, TK.Attr); i = e; continue;
                }
                // text
                if (c == '<')
                {
                    if (At(s, i, "<!--")) { state = 2; continue; }
                    if (At(s, i, "<![CDATA[")) { state = 3; continue; }
                    if (At(s, i, "<?")) { state = 6; continue; }
                    int e = i + 1; if (e < n && (s[e] == '/' || s[e] == '!')) e++;
                    while (e < n && (IsId(s[e]) || s[e] == ':' || s[e] == '-' || s[e] == '.')) e++;
                    Add(t, i, e, TK.Tag); i = e; state = 1; continue;
                }
                if (c == '&') { int e = s.IndexOf(';', i); if (e > i && e - i < 12) { Add(t, i, e + 1, TK.Variable); i = e + 1; continue; } }
                i++;
            }
            return state;
        }
    }

    // ---- CSS (also SCSS / Less, roughly). state = mode + 4 * (how many @media / @supports blocks we're inside);
    // mode 0 selectors, 1 inside { }, 2 / 3 a comment that started in 0 / 1
    public class CssLexer : Lexer
    {
        public override IEnumerable<string> OwnWords { get { return Words; } }
        public override bool InSpan(int state) { return (state & 3) >= 2; }   // in a comment (the rest of the state is the block depth)
        static readonly HashSet<string> Words = new HashSet<string> { "important", "inherit", "initial", "unset", "none", "auto" };
        public override int Lex(string s, int state, List<Tok> t)
        {
            int n = s.Length, i = 0; bool value = false, atRule = false;
            int mode = state & 3, depth = state >> 2;
            while (i < n)
            {
                if (mode >= 2)
                {
                    int e = s.IndexOf("*/", i, StringComparison.Ordinal);
                    if (e < 0) { Add(t, i, n, TK.Comment); return mode + 4 * depth; }
                    Add(t, i, e + 2, TK.Comment); i = e + 2; mode -= 2; continue;
                }
                char c = s[i];
                if (c == ' ' || c == '\t') { i++; continue; }
                if (At(s, i, "/*")) { mode += 2; Add(t, i, i + 2, TK.Comment); i += 2; continue; }
                if (At(s, i, "//") && (i == 0 || s[i - 1] != ':')) { Add(t, i, n, TK.Comment); return mode + 4 * depth; }
                if (c == '"' || c == '\'') { int e = QuotedEnd(s, i, c, '\\'); Add(t, i, e, TK.String); i = e; continue; }
                if (c == '{')
                {
                    Add(t, i, i + 1, TK.Punct); i++; value = false;
                    if (mode == 0 && atRule) { depth = Math.Min(depth + 1, 15); atRule = false; } else mode = 1;
                    continue;
                }
                if (c == '}') { Add(t, i, i + 1, TK.Punct); i++; value = false; if (mode == 1) mode = 0; else if (depth > 0) depth--; continue; }
                if (c == '@') { int e = i + 1; while (e < n && (IsId(s[e]) || s[e] == '-')) e++; Add(t, i, e, TK.Keyword); if (mode == 0) atRule = true; i = e; continue; }
                if (mode == 0)
                {
                    if (atRule) { if (char.IsDigit(c)) { int e = Number(s, i); Add(t, i, e, TK.Number); i = e; continue; } i++; continue; }
                    if (c == '.' || c == '#') { int e = i + 1; while (e < n && (IsId(s[e]) || s[e] == '-')) e++; Add(t, i, e, c == '.' ? TK.Attr : TK.Type); i = e; continue; }
                    if (c == ':') { int e = i + 1; while (e < n && (IsId(s[e]) || s[e] == '-' || s[e] == ':')) e++; Add(t, i, e, TK.Keyword); i = e; continue; }
                    if (IsIdStart(c)) { int e = i + 1; while (e < n && (IsId(s[e]) || s[e] == '-')) e++; Add(t, i, e, TK.Tag); i = e; continue; }
                    i++; continue;
                }
                if (c == ':' && !value) { value = true; Add(t, i, i + 1, TK.Operator); i++; continue; }
                if (c == ';') { value = false; Add(t, i, i + 1, TK.Punct); i++; continue; }
                if (!value && (IsIdStart(c) || c == '-')) { int e = i + 1; while (e < n && (IsId(s[e]) || s[e] == '-')) e++; Add(t, i, e, TK.Key); i = e; continue; }
                if (value)
                {
                    if (c == '#') { int e = i + 1; while (e < n && IsId(s[e])) e++; Add(t, i, e, TK.Number); i = e; continue; }
                    if (char.IsDigit(c) || (c == '.' && i + 1 < n && char.IsDigit(s[i + 1])) || (c == '-' && i + 1 < n && char.IsDigit(s[i + 1]))) { int e = Number(s, c == '-' ? i + 1 : i); if (e < n && s[e] == '%') e++; Add(t, i, e, TK.Number); i = e; continue; }
                    if (c == '!') { int e = i + 1; while (e < n && IsId(s[e])) e++; Add(t, i, e, TK.Keyword); i = e; continue; }
                    if (IsIdStart(c) || c == '-')
                    {
                        int e = i + 1; while (e < n && (IsId(s[e]) || s[e] == '-')) e++;
                        var w = s.Substring(i, e - i);
                        Add(t, i, e, e < n && s[e] == '(' ? TK.Function : Words.Contains(w) ? TK.Keyword : TK.Text); i = e; continue;
                    }
                }
                i++;
            }
            return mode + 4 * depth;
        }
    }
    // ---- Markdown: 0 normal, 1 inside a ``` / ~~~ fence
    public class MarkdownLexer : Lexer
    {
        public override int Lex(string s, int state, List<Tok> t)
        {
            int n = s.Length; int f = SkipWs(s, 0);
            bool fence = At(s, f, "```") || At(s, f, "~~~");
            if (state == 1) { Add(t, 0, n, TK.Code); return fence ? 0 : 1; }
            if (fence) { Add(t, 0, n, TK.Code); return 1; }
            if (f < n && s[f] == '#') { Add(t, 0, n, TK.Heading); return 0; }
            if (f < n && s[f] == '>') { Add(t, 0, n, TK.Comment); return 0; }
            if (s.Length >= 3 && s.Trim().Length >= 3 && s.Trim().All(ch => ch == '-' || ch == '=' || ch == '*') ) { Add(t, 0, n, TK.Operator); return 0; }
            if (f < 4 && f + 1 < n && (s[f] == '-' || s[f] == '*' || s[f] == '+') && s[f + 1] == ' ') Add(t, f, f + 1, TK.Operator);
            else { int d = f; while (d < n && char.IsDigit(s[d])) d++; if (d > f && d + 1 < n && (s[d] == '.' || s[d] == ')') && s[d + 1] == ' ') Add(t, f, d + 1, TK.Operator); }
            int i = f;
            while (i < n)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < n) { i += 2; continue; }
                if (c == '`') { int e = s.IndexOf('`', i + 1); if (e > 0) { Add(t, i, e + 1, TK.Code); i = e + 1; continue; } }
                if ((c == '*' || c == '_') && i + 1 < n && s[i + 1] != ' ')
                {
                    string mark = i + 1 < n && s[i + 1] == c ? new string(c, 2) : c.ToString();
                    if (c == '_' && i > 0 && IsId(s[i - 1])) { i++; continue; }
                    int e = s.IndexOf(mark, i + mark.Length, StringComparison.Ordinal);
                    if (e > i + mark.Length) { Add(t, i, e + mark.Length, TK.Emphasis); i = e + mark.Length; continue; }
                }
                if (c == '[' || (c == '!' && i + 1 < n && s[i + 1] == '['))
                {
                    int cb = s.IndexOf(']', i);
                    if (cb > 0 && cb + 1 < n && s[cb + 1] == '(') { int cp = s.IndexOf(')', cb); if (cp > 0) { Add(t, i, cb + 1, TK.Link); Add(t, cb + 1, cp + 1, TK.String); i = cp + 1; continue; } }
                }
                if (c == '<' && (At(s, i, "<http") || (i + 1 < n && (char.IsLetter(s[i + 1]) || s[i + 1] == '/')))) { int e = s.IndexOf('>', i); if (e > 0) { Add(t, i, e + 1, TK.Tag); i = e + 1; continue; } }
                i++;
            }
            return 0;
        }
    }

    // ---- INI / .cfg / .reg (stateless); v1.2: TOML too (only # comments, """ / ''' strings over lines: state 1 / 2)
    public class IniLexer : Lexer
    {
        public bool Toml;
        public override int Lex(string s, int state, List<Tok> t)
        {
            int n = s.Length, f = SkipWs(s, 0);
            if (Toml && (state == 1 || state == 2))
            {
                int e = s.IndexOf(state == 1 ? "\"\"\"" : "'''", StringComparison.Ordinal);
                if (e < 0) { Add(t, 0, n, TK.String); return state; }
                Add(t, 0, e + 3, TK.String); return 0;
            }
            if (f >= n) return 0;
            if (s[f] == '#' || (!Toml && s[f] == ';')) { Add(t, f, n, TK.Comment); return 0; }
            if (Toml)
            {
                int eqT = s.IndexOf('=', f);
                if (eqT > f && s[f] != '[')
                {
                    int v = SkipWs(s, eqT + 1);
                    foreach (var q in new[] { "\"\"\"", "'''" })
                        if (At(s, v, q) && s.IndexOf(q, v + 3, StringComparison.Ordinal) < 0)
                        {
                            Add(t, f, eqT, TK.Key); Add(t, eqT, eqT + 1, TK.Operator); Add(t, v, n, TK.String);
                            return q[0] == '"' ? 1 : 2;
                        }
                }
            }
            if (s[f] == '[') { int e = s.IndexOf(']', f); Add(t, f, e < 0 ? n : e + 1, TK.Section); return 0; }
            int eq = s.IndexOfAny(new[] { '=', ':' }, f);
            if (eq > f)
            {
                Add(t, f, eq, TK.Key); Add(t, eq, eq + 1, TK.Operator);
                int v = SkipWs(s, eq + 1);
                if (v < n && (s[v] == '"' || s[v] == '\'')) { int e = QuotedEnd(s, v, s[v], '\\'); Add(t, v, e, TK.String); v = e; }
                else if (v < n && (char.IsDigit(s[v]) || s[v] == '-')) { int e = v; while (e < n && (char.IsDigit(s[e]) || ".-:xabcdefABCDEF".IndexOf(s[e]) >= 0)) e++; if (e == n || s[e] == ' ') Add(t, v, e, TK.Number); }
                else { var rest = s.Substring(v).Trim().ToLowerInvariant(); if (rest == "true" || rest == "false" || rest == "yes" || rest == "no" || rest == "on" || rest == "off") Add(t, v, n, TK.Keyword); }
                int c = Toml ? -1 : s.IndexOf(" ;", v, StringComparison.Ordinal); if (c < 0) c = s.IndexOf(" #", v, StringComparison.Ordinal);
                if (c > 0) Add(t, c + 1, n, TK.Comment);
            }
            return 0;
        }
    }

    // ---- YAML (stateless; block scalars are left plain)
    public class YamlLexer : Lexer
    {
        static readonly HashSet<string> Words = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "true", "false", "null", "yes", "no", "on", "off", "~" };
        public override int Lex(string s, int state, List<Tok> t)
        {
            int n = s.Length, i = SkipWs(s, 0);
            if (i >= n) return 0;
            if (At(s, i, "---") || At(s, i, "...")) { Add(t, i, n, TK.Preproc); return 0; }
            if (s[i] == '#') { Add(t, i, n, TK.Comment); return 0; }
            while (i < n && s[i] == '-' && (i + 1 == n || s[i + 1] == ' ')) { Add(t, i, i + 1, TK.Operator); i = SkipWs(s, i + 1); }
            // key:
            int k = i; bool quotedKey = k < n && (s[k] == '"' || s[k] == '\'');
            int keyEnd = quotedKey ? QuotedEnd(s, k, s[k], '\\') : k;
            if (!quotedKey) while (keyEnd < n && s[keyEnd] != ':' && s[keyEnd] != '#' && !(s[keyEnd] == ' ' && keyEnd + 1 < n && s[keyEnd + 1] == '#')) keyEnd++;
            if (keyEnd < n && s[keyEnd] == ':' && (keyEnd + 1 == n || s[keyEnd + 1] == ' ') && keyEnd > k)
            {
                Add(t, k, keyEnd, TK.Key); Add(t, keyEnd, keyEnd + 1, TK.Operator); i = keyEnd + 1;
            }
            while (i < n)
            {
                char c = s[i];
                if (c == ' ' || c == '\t') { i++; continue; }
                if (c == '#' && (i == 0 || s[i - 1] == ' ')) { Add(t, i, n, TK.Comment); return 0; }
                if (c == '"' || c == '\'') { int e = QuotedEnd(s, i, c, c == '"' ? '\\' : '\0'); Add(t, i, e, TK.String); i = e; continue; }
                if (c == '&' || c == '*' || c == '!') { int e = i + 1; while (e < n && s[e] != ' ') e++; Add(t, i, e, TK.Variable); i = e; continue; }
                if (c == '|' || c == '>') { Add(t, i, i + 1, TK.Operator); i++; continue; }
                int w = i; while (w < n && !(s[w] == ' ' && w + 1 < n && s[w + 1] == '#')) w++;
                var word = s.Substring(i, w - i).Trim();
                double d;
                if (Words.Contains(word)) Add(t, i, i + word.Length, TK.Keyword);
                else if (double.TryParse(word, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) Add(t, i, i + word.Length, TK.Number);
                i = w;
            }
            return 0;
        }
    }

    // ---- Windows batch files (stateless)
    public class BatchLexer : Lexer
    {
        public override IEnumerable<string> OwnWords { get { return Kw; } }
        public override bool AnyCase { get { return true; } }
        static readonly HashSet<string> Kw = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "echo", "set", "if", "else", "goto", "call", "for", "in", "do", "exit", "not", "exist", "defined", "errorlevel", "setlocal", "endlocal", "shift", "pushd", "popd",
            "cd", "chdir", "start", "pause", "cls", "copy", "move", "del", "erase", "mkdir", "md", "rmdir", "rd", "type", "title", "ren", "rename", "equ", "neq", "lss", "leq", "gtr", "geq",
            "enabledelayedexpansion", "enableextensions", "nul", "con", "choice", "timeout", "where", "findstr", "find", "xcopy", "robocopy", "powershell", "cmd" };
        public override int Lex(string s, int state, List<Tok> t)
        {
            int n = s.Length, i = SkipWs(s, 0);
            if (i < n && s[i] == '@') { Add(t, i, i + 1, TK.Operator); i++; }
            if (AtCi(s, i, "rem") && (i + 3 == n || s[i + 3] == ' ' || s[i + 3] == '\t')) { Add(t, i, n, TK.Comment); return 0; }
            if (At(s, i, "::")) { Add(t, i, n, TK.Comment); return 0; }
            if (i < n && s[i] == ':') { Add(t, i, n, TK.Section); return 0; }
            bool first = true;
            while (i < n)
            {
                char c = s[i];
                if (c == ' ' || c == '\t') { i++; continue; }
                if (c == '%')
                {
                    if (i + 1 < n && s[i + 1] == '%') { int e = i + 2; while (e < n && IsId(s[e])) e++; Add(t, i, e, TK.Variable); i = e; continue; }
                    if (i + 1 < n && (char.IsDigit(s[i + 1]) || s[i + 1] == '*' || s[i + 1] == '~')) { int e = i + 2; while (e < n && IsId(s[e])) e++; Add(t, i, e, TK.Variable); i = e; continue; }
                    int cl = s.IndexOf('%', i + 1); if (cl > i) { Add(t, i, cl + 1, TK.Variable); i = cl + 1; continue; }
                }
                if (c == '!') { int cl = s.IndexOf('!', i + 1); if (cl > i + 1 && s.Substring(i + 1, cl - i - 1).IndexOf(' ') < 0) { Add(t, i, cl + 1, TK.Variable); i = cl + 1; continue; } }
                if (c == '"') { int e = QuotedEnd(s, i, '"', '\0'); StringWithVars(s, i, e, t); i = e; continue; }
                if ("|&<>()=".IndexOf(c) >= 0) { Add(t, i, i + 1, TK.Operator); i++; first = true; continue; }
                int w = i; while (w < n && " \t|&<>()=\"%".IndexOf(s[w]) < 0) w++;
                if (w == i) { i++; continue; }
                var word = s.Substring(i, w - i);
                if (Kw.Contains(word)) Add(t, i, w, TK.Keyword);
                else if (word.StartsWith("/") || (word.StartsWith("-") && word.Length > 1)) Add(t, i, w, TK.Attr);
                else if (char.IsDigit(word[0])) Add(t, i, w, TK.Number);
                else if (first) Add(t, i, w, TK.Function);
                first = false; i = w;
            }
            return 0;
        }
        // "...%VAR%..." - the variables inside a string are still variables (cmd expands them)
        static void StringWithVars(string s, int a, int e, List<Tok> t)
        {
            int i = a, last = a;
            while (i < e)
            {
                char c = s[i]; int close = -1;
                if (c == '%' && i + 1 < e && s[i + 1] == '%') { close = i + 2; while (close < e && IsId(s[close])) close++; }
                else if (c == '%' && i + 1 < e && char.IsDigit(s[i + 1])) close = i + 2;
                else if (c == '%' || c == '!') { int k = s.IndexOf(c, i + 1); if (k > i + 1 && k < e) close = k + 1; }
                if (close > i) { Add(t, last, i, TK.String); Add(t, i, close, TK.Variable); i = close; last = i; continue; }
                i++;
            }
            Add(t, last, e, TK.String);
        }
    }

    // ---- the per-line lexer state of one document
    public class LexCache
    {
        readonly Document doc;
        readonly List<int> states = new List<int> { 0 };   // state at the start of line i, for the lines lexed so far
        public int Relexed;   // lines re-lexed by the last edit (tests)
        public LexCache(Document d) { doc = d; }
        public int Known { get { return states.Count; } }
        public void Reset() { states.Clear(); states.Add(0); }
        Lexer L { get { return doc.Lang == null ? null : doc.Lang.Lexer; } }
        public int StateAt(int line)
        {
            var lx = L; if (lx == null || !doc.Highlight) return 0;
            if (line < 0) return 0;
            if (line >= doc.Text.LineCount) line = doc.Text.LineCount - 1;
            while (states.Count <= line)
            {
                int k = states.Count - 1;
                states.Add(lx.Lex(doc.Text.LineText(k), states[k], null));
            }
            return states[line];
        }
        public void Tokens(int line, string text, List<Tok> into)
        {
            into.Clear();
            var lx = L; if (lx == null || !doc.Highlight) return;
            lx.Lex(text, StateAt(line), into);
        }
        public void OnChange(ChangeInfo c)
        {
            Relexed = 0;
            var lx = L; if (lx == null || !doc.Highlight) { if (states.Count > 1) Reset(); return; }
            int L0 = c.Line;
            if (L0 + 1 >= states.Count) return;   // past what we've lexed: nothing cached to fix
            int remEnd = Math.Min(states.Count, L0 + 1 + c.LinesRemoved);
            bool cut = remEnd < L0 + 1 + c.LinesRemoved;
            states.RemoveRange(L0 + 1, remEnd - (L0 + 1));
            if (cut) return;
            if (c.LinesInserted > 0) states.InsertRange(L0 + 1, Enumerable.Repeat(-1, c.LinesInserted));
            for (int k = L0; k < states.Count - 1; k++)
            {
                int end = lx.Lex(doc.Text.LineText(k), states[k], null); Relexed++;
                if (k >= L0 + c.LinesInserted && states[k + 1] == end) break;
                states[k + 1] = end;
            }
        }
    }
}
