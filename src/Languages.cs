// Hallow Notes - the languages it highlights, their file extensions, keywords and comment markers.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HallowNotes
{
    public class Language
    {
        public string Name; public string[] Ext; public Lexer Lexer; public string LineComment; public string[] Block;
        public bool IndentAfterColon;
        public string[] Names;   // v1.2: whole file names without an extension (Dockerfile, Makefile), lower case
        public bool User;        // v1.2: from a user-defined language file
        public override string ToString() { return Name; }
        // v1.6: its keywords, types and constants for word completion (each once; only what can be typed as a word: no -eq, no $true)
        List<string> words;
        public List<string> Words
        {
            get
            {
                if (words != null) return words;
                words = new List<string>(); if (Lexer == null) return words;
                var seen = new HashSet<string>(Lexer.AnyCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
                foreach (var w in Lexer.OwnWords) if (w.Length >= WordIndex.MinLen && w.Length <= WordIndex.MaxLen && WordIndex.IsWordChar(w[0]) && !char.IsDigit(w[0]) && seen.Add(w)) words.Add(w);
                return words;
            }
        }
        public bool AnyCase { get { return Lexer != null && Lexer.AnyCase; } }
    }

    public static class Languages
    {
        public static readonly Language Plain = new Language { Name = "Plain text", Ext = new[] { ".txt", ".log" } };
        public static readonly List<Language> All = new List<Language>();

        const string CKw = "auto break case char const continue default do double else enum extern float for goto if inline int long register restrict return short signed sizeof static struct switch typedef union unsigned void volatile while _Bool";
        const string CppKw = "alignas alignof and asm bool catch class compl concept consteval constexpr constinit const_cast co_await co_return co_yield decltype delete dynamic_cast explicit export false friend mutable namespace new noexcept not nullptr operator or private protected public reinterpret_cast requires static_assert static_cast template this thread_local throw true try typeid typename using virtual wchar_t xor override final";
        const string CsKw = "abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while add alias ascending async await by descending dynamic equals from get global group into join let nameof on orderby partial remove select set value var when where yield record init required with not and or file scoped";
        const string JsKw = "break case catch class const continue debugger default delete do else export extends finally for function if import in instanceof let new return super switch this throw try typeof var void while with yield async await of static get set from as true false null undefined NaN Infinity";
        const string TsKw = "interface type enum implements namespace module declare abstract private protected public readonly keyof infer is asserts unique satisfies override";
        const string TsTy = "string number boolean any unknown never object symbol bigint void Array Promise Record Partial Readonly Map Set Date Error RegExp JSON Math console window document";
        const string PyKw = "False None True and as assert async await break class continue def del elif else except finally for from global if import in is lambda nonlocal not or pass raise return try while with yield match case self cls";
        const string PyTy = "int float str bytes bool list dict set tuple object type range len print open super isinstance enumerate zip map filter sorted reversed sum min max abs any all iter next repr format Exception ValueError TypeError KeyError IndexError";
        const string PsKw = "begin break catch class continue data define do dynamicparam else elseif end enum exit filter finally for foreach from function hidden if in param process return static switch throw trap try until using var while workflow -and -or -not -xor -band -bor -eq -ne -gt -ge -lt -le -like -notlike -match -notmatch -contains -notcontains -in -notin -replace -split -join -is -isnot -as -f";
        const string SqlKw = "add all alter and any as asc backup begin between by case check column commit constraint create cross database default delete desc distinct drop else end exec execute exists foreign from full group having if in index inner insert into is join key left like limit merge not null on or order outer primary procedure references right rollback select set table then top transaction truncate union unique update values view when where with declare cursor fetch open close return function returns trigger go use over partition row_number count sum avg min max cast convert coalesce isnull";
        const string SqlTy = "int integer bigint smallint tinyint bit decimal numeric float real money date datetime datetime2 time timestamp char varchar nchar nvarchar text ntext binary varbinary uniqueidentifier xml boolean serial";
        const string LuaKw = "and break do else elseif end false for function goto if in local nil not or repeat return then true until while self";
        const string LuaTy = "print pairs ipairs type tostring tonumber require pcall error assert select setmetatable getmetatable rawget rawset next unpack string table math io os coroutine";
        // v1.2: more languages
        const string JavaKw = "abstract assert boolean break byte case catch char class const continue default do double else enum extends final finally float for goto if implements import instanceof int interface long native new package private protected public return short static strictfp super switch synchronized this throw throws transient try void volatile while var record sealed permits yield true false null";
        const string JavaTy = "String Integer Long Double Boolean Object List ArrayList Map HashMap Set HashSet Optional Stream System Math Exception RuntimeException Thread StringBuilder";
        const string GoKw = "break case chan const continue default defer else fallthrough for func go goto if import interface map package range return select struct switch type var true false nil iota";
        const string GoTy = "bool byte complex64 complex128 error float32 float64 int int8 int16 int32 int64 rune string uint uint8 uint16 uint32 uint64 uintptr any append cap close copy delete len make new panic print println recover fmt";
        const string RustKw = "as async await break const continue crate dyn else enum extern false fn for if impl in let loop match mod move mut pub ref return self Self static struct super trait true type unsafe use where while";
        const string RustTy = "i8 i16 i32 i64 i128 isize u8 u16 u32 u64 u128 usize f32 f64 bool char str String Vec Option Some None Result Ok Err Box Rc Arc HashMap";
        const string PhpKw = "abstract and array as break callable case catch class clone const continue declare default do echo else elseif empty enddeclare endfor endforeach endif endswitch endwhile enum extends final finally fn for foreach function global goto if implements include include_once instanceof insteadof interface isset list match namespace new or print private protected public readonly require require_once return static switch throw trait try unset use var while xor yield true false null php";
        const string PhpTy = "int float string bool void mixed object iterable never self parent Exception strlen count array_map array_filter json_encode json_decode";
        const string RubyKw = "BEGIN END alias and begin break case class def do else elsif end ensure false for if in module next nil not or redo rescue retry return self super then true undef unless until when while yield require require_relative attr_accessor attr_reader attr_writer private protected public lambda proc puts";
        const string BashKw = "if then else elif fi case esac for select while until do done in function time return exit break continue local export readonly declare typeset unset shift source alias set trap eval exec echo printf read cd test true false";
        const string KotlinKw = "as break class continue do else false for fun if in interface is null object package return super this throw true try typealias typeof val var when while by catch constructor finally get import init set where abstract annotation companion const data enum external final infix inline inner internal lateinit open operator out override private protected public reified sealed suspend tailrec vararg";
        const string KotlinTy = "Int Long Short Byte Double Float Boolean Char String Any Unit Nothing List MutableList Map MutableMap Set Array Pair println listOf mapOf setOf";
        const string SwiftKw = "associatedtype class deinit enum extension fileprivate func import init inout internal let open operator private protocol public rethrows static struct subscript typealias var break case continue default defer do else fallthrough for guard if in repeat return switch where while as catch false is nil super self Self throw throws true try async await actor some any mutating override final lazy weak convenience required";
        const string SwiftTy = "Int Int8 Int16 Int32 Int64 UInt Double Float Bool String Character Array Dictionary Set Optional Void Any AnyObject print";
        const string DockerKw = "from run cmd label expose env add copy entrypoint volume user workdir arg onbuild stopsignal healthcheck shell maintainer as";
        const string PerlKw = "my our local sub if elsif else unless while until for foreach do last next redo return use no require package print printf say die warn eval defined undef wantarray ref bless shift push pop scalar keys values each exists delete chomp split join map grep sort qw";
        const string DartKw = "abstract as assert async await break case catch class const continue covariant default deferred do dynamic else enum export extends extension external factory false final finally for get if implements import in interface is late library mixin new null on operator part required rethrow return sealed set show static super switch sync this throw true try typedef var void when while with yield";
        const string DartTy = "int double num bool String List Map Set Future Stream Object Iterable print";
        const string MakeKw = "ifeq ifneq ifdef ifndef else endif include define endef export unexport override vpath";

        static Language Add(Language l) { All.Add(l); return l; }
        static CLexer C(string kw, string ty) { var c = new CLexer { LineComments = new[] { "//" }, Blocks = new[] { new[] { "/*", "*/" } } }; c.Kw(kw); if (ty != null) c.Ty(ty); return c; }

        static Languages()
        {
            var cs = C(CsKw, "String Int32 Int64 List Dictionary Task Console Math DateTime TimeSpan Exception IEnumerable Action Func StringBuilder");
            cs.HashPreproc = true;
            cs.Multi.Add(new MultiLine { Open = "\"\"\"", Close = "\"\"\"" });
            cs.Multi.Add(new MultiLine { Open = "$@\"", Close = "\"", Doubled = true });
            cs.Multi.Add(new MultiLine { Open = "@$\"", Close = "\"", Doubled = true });
            cs.Multi.Add(new MultiLine { Open = "@\"", Close = "\"", Doubled = true });
            Add(new Language { Name = "C#", Ext = new[] { ".cs", ".csx" }, Lexer = cs, LineComment = "//", Block = new[] { "/*", "*/" } });

            var cpp = C(CKw + " " + CppKw, "size_t int8_t int16_t int32_t int64_t uint8_t uint16_t uint32_t uint64_t std string vector map unique_ptr shared_ptr FILE NULL"); cpp.HashPreproc = true;
            Add(new Language { Name = "C/C++", Ext = new[] { ".c", ".h", ".cpp", ".hpp", ".cc", ".cxx", ".hh", ".hxx", ".inl", ".ino" }, Lexer = cpp, LineComment = "//", Block = new[] { "/*", "*/" } });

            var js = C(JsKw + " " + TsKw, TsTy);
            js.Quotes = "\"'"; js.Multi.Add(new MultiLine { Open = "`", Close = "`", Escape = '\\' }); js.AtDecorators = true;
            Add(new Language { Name = "JavaScript / TypeScript", Ext = new[] { ".js", ".mjs", ".cjs", ".jsx", ".ts", ".tsx", ".mts", ".cts" }, Lexer = js, LineComment = "//", Block = new[] { "/*", "*/" } });

            var json = new CLexer { LineComments = new[] { "//" }, Blocks = new[] { new[] { "/*", "*/" } }, Quotes = "\"", JsonKeys = true, Funcs = false, Operators = ":" };
            json.Kw("true false null");
            Add(new Language { Name = "JSON", Ext = new[] { ".json", ".jsonc", ".json5", ".geojson", ".babelrc", ".eslintrc" }, Lexer = json });

            Add(new Language { Name = "XML / HTML", Ext = new[] { ".xml", ".xaml", ".csproj", ".vbproj", ".props", ".targets", ".config", ".html", ".htm", ".xhtml", ".svg", ".resx", ".manifest", ".xsd", ".xsl", ".xslt", ".nuspec", ".plist", ".vue" }, Lexer = new XmlLexer(), Block = new[] { "<!--", "-->" } });
            Add(new Language { Name = "CSS", Ext = new[] { ".css", ".scss", ".less", ".sass" }, Lexer = new CssLexer(), Block = new[] { "/*", "*/" } });

            var py = new CLexer { LineComments = new[] { "#" }, AtDecorators = true };
            py.Kw(PyKw); py.Ty(PyTy);
            py.Multi.Add(new MultiLine { Open = "\"\"\"", Close = "\"\"\"", Escape = '\\' });
            py.Multi.Add(new MultiLine { Open = "'''", Close = "'''", Escape = '\\' });
            Add(new Language { Name = "Python", Ext = new[] { ".py", ".pyw", ".pyi" }, Lexer = py, LineComment = "#", IndentAfterColon = true });

            var ps = new CLexer { CaseInsensitive = true, LineComments = new[] { "#" }, Blocks = new[] { new[] { "<#", "#>" } }, DollarVars = true, DashIdents = true, DashParams = true, Escape = '`' };
            ps.Kw(PsKw); ps.Co("$true $false $null");
            ps.Multi.Add(new MultiLine { Open = "@\"", Close = "\"@" });
            ps.Multi.Add(new MultiLine { Open = "@'", Close = "'@" });
            ps.Ty("string int long bool double hashtable array pscustomobject datetime void object switch");
            Add(new Language { Name = "PowerShell", Ext = new[] { ".ps1", ".psm1", ".psd1" }, Lexer = ps, LineComment = "#", Block = new[] { "<#", "#>" } });

            Add(new Language { Name = "Batch", Ext = new[] { ".bat", ".cmd" }, Lexer = new BatchLexer(), LineComment = "REM " });

            var sql = new CLexer { CaseInsensitive = true, LineComments = new[] { "--" }, Blocks = new[] { new[] { "/*", "*/" } }, Quotes = "'\"", Escape = '\0', DollarVars = false };
            sql.Kw(SqlKw); sql.Ty(SqlTy);
            Add(new Language { Name = "SQL", Ext = new[] { ".sql", ".ddl", ".psql" }, Lexer = sql, LineComment = "--", Block = new[] { "/*", "*/" } });

            Add(new Language { Name = "Markdown", Ext = new[] { ".md", ".markdown", ".mdown", ".mkd" }, Lexer = new MarkdownLexer() });
            Add(new Language { Name = "INI", Ext = new[] { ".ini", ".cfg", ".inf", ".reg", ".properties", ".editorconfig", ".gitconfig", ".conf", ".desktop" }, Lexer = new IniLexer(), LineComment = ";" });
            Add(new Language { Name = "YAML", Ext = new[] { ".yml", ".yaml" }, Lexer = new YamlLexer(), LineComment = "#", IndentAfterColon = true });

            var lua = new CLexer { LineComments = new[] { "--" }, Blocks = new[] { new[] { "--[[", "]]" } } };
            lua.Kw(LuaKw); lua.Ty(LuaTy);
            lua.Multi.Add(new MultiLine { Open = "[[", Close = "]]" });
            Add(new Language { Name = "Lua", Ext = new[] { ".lua" }, Lexer = lua, LineComment = "--", Block = new[] { "--[[", "]]" } });

            // v1.2: more languages, configured from the same small lexers
            var java = C(JavaKw, JavaTy); java.AtDecorators = true; java.Multi.Insert(0, new MultiLine { Open = "\"\"\"", Close = "\"\"\"", Escape = '\\' });
            Add(new Language { Name = "Java", Ext = new[] { ".java", ".jav", ".groovy", ".gradle" }, Lexer = java, LineComment = "//", Block = new[] { "/*", "*/" } });
            var go = C(GoKw, GoTy); go.Multi.Add(new MultiLine { Open = "`", Close = "`" });
            Add(new Language { Name = "Go", Ext = new[] { ".go" }, Lexer = go, LineComment = "//", Block = new[] { "/*", "*/" } });
            var rust = C(RustKw, RustTy); rust.HashPreproc = true; rust.ShortChars = true; rust.MacroBang = true;
            Add(new Language { Name = "Rust", Ext = new[] { ".rs" }, Lexer = rust, LineComment = "//", Block = new[] { "/*", "*/" } });
            var php = C(PhpKw, PhpTy); php.LineComments = new[] { "//", "#" }; php.DollarVars = true;
            Add(new Language { Name = "PHP", Ext = new[] { ".php", ".phtml", ".php4", ".php5", ".phps" }, Lexer = php, LineComment = "//", Block = new[] { "/*", "*/" } });
            var ruby = new CLexer { LineComments = new[] { "#" }, Blocks = new[] { new[] { "=begin", "=end" } }, DollarVars = true, AtDecorators = true };
            ruby.Kw(RubyKw); ruby.Ty("Integer Float String Array Hash Symbol Proc Struct Comparable Enumerable Kernel");
            Add(new Language { Name = "Ruby", Ext = new[] { ".rb", ".rake", ".gemspec", ".ru" }, Names = new[] { "rakefile", "gemfile", "vagrantfile" }, Lexer = ruby, LineComment = "#" });
            var sh = new CLexer { LineComments = new[] { "#" }, DollarVars = true, ShellVars = true, DashParams = true, Funcs = false };
            sh.Kw(BashKw); sh.Ty("grep sed awk cat ls cp mv rm mkdir chmod chown curl wget tar git sudo find xargs sort uniq head tail");
            Add(new Language { Name = "Bash / shell", Ext = new[] { ".sh", ".bash", ".zsh", ".ksh", ".bashrc", ".zshrc", ".profile", ".bash_profile" }, Lexer = sh, LineComment = "#" });
            Add(new Language { Name = "TOML", Ext = new[] { ".toml" }, Names = new[] { "cargo.lock", "poetry.lock" }, Lexer = new IniLexer { Toml = true }, LineComment = "#" });
            var kt = C(KotlinKw, KotlinTy); kt.AtDecorators = true; kt.Multi.Insert(0, new MultiLine { Open = "\"\"\"", Close = "\"\"\"" });
            Add(new Language { Name = "Kotlin", Ext = new[] { ".kt", ".kts" }, Lexer = kt, LineComment = "//", Block = new[] { "/*", "*/" } });
            var swift = C(SwiftKw, SwiftTy); swift.AtDecorators = true; swift.HashPreproc = true; swift.Quotes = "\""; swift.Multi.Insert(0, new MultiLine { Open = "\"\"\"", Close = "\"\"\"", Escape = '\\' });
            Add(new Language { Name = "Swift", Ext = new[] { ".swift" }, Lexer = swift, LineComment = "//", Block = new[] { "/*", "*/" } });
            var dart = C(DartKw, DartTy); dart.AtDecorators = true; dart.DollarVars = true;
            dart.Multi.Insert(0, new MultiLine { Open = "'''", Close = "'''", Escape = '\\' }); dart.Multi.Insert(0, new MultiLine { Open = "\"\"\"", Close = "\"\"\"", Escape = '\\' });
            Add(new Language { Name = "Dart", Ext = new[] { ".dart" }, Lexer = dart, LineComment = "//", Block = new[] { "/*", "*/" } });
            var docker = new CLexer { CaseInsensitive = true, LineComments = new[] { "#" }, DollarVars = true, Funcs = false, DashParams = true };
            docker.Kw(DockerKw);
            Add(new Language { Name = "Dockerfile", Ext = new[] { ".dockerfile" }, Names = new[] { "dockerfile", "containerfile" }, Lexer = docker, LineComment = "#" });
            var make = new CLexer { LineComments = new[] { "#" }, DollarVars = true, ShellVars = true, Funcs = false };
            make.Kw(MakeKw);
            Add(new Language { Name = "Makefile", Ext = new[] { ".mk", ".mak", ".make" }, Names = new[] { "makefile", "gnumakefile" }, Lexer = make, LineComment = "#" });
            var perl = new CLexer { LineComments = new[] { "#" }, Blocks = new[] { new[] { "=pod", "=cut" } }, DollarVars = true };
            perl.Kw(PerlKw);
            Add(new Language { Name = "Perl", Ext = new[] { ".pl", ".pm" }, Lexer = perl, LineComment = "#" });

            All.Add(Plain);
        }

        // v1.2: user-defined languages - small "key = value" files in %APPDATA%\HallowNotes\languages\*.lang (UserLanguages.Parse)
        public static string UserDir { get { return Path.Combine(Paths.Dir, "languages"); } }
        public static List<string> UserErrors = new List<string>();
        public static int LoadUser(string dir)
        {
            All.RemoveAll(l => l.User);
            UserErrors = new List<string>();
            int n = 0;
            try
            {
                if (dir == null || !Directory.Exists(dir)) return 0;
                foreach (var f in Directory.GetFiles(dir, "*.lang").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    string err; Language l = null;
                    try { l = UserLanguages.Parse(File.ReadAllText(f), out err); } catch (Exception e) { err = e.Message; }
                    if (l == null) { UserErrors.Add(Path.GetFileName(f) + ": " + err); continue; }
                    if (All.Any(x => string.Equals(x.Name, l.Name, StringComparison.OrdinalIgnoreCase))) l.Name += " (user)";
                    All.Insert(All.Count - 1, l); n++;   // before "Plain text"
                }
            }
            catch (Exception e) { UserErrors.Add(e.Message); }
            return n;
        }

        public static Language ForFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return Plain;
            var name = Path.GetFileName(path).ToLowerInvariant();
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == "" && name.StartsWith(".")) ext = name;   // .editorconfig, .gitconfig
            // v1.2: user languages first (they may take over an extension), then whole file names (Dockerfile, Makefile)
            foreach (var l in All.Where(x => x.User).Concat(All.Where(x => !x.User)))
            {
                if (l.Names != null && l.Names.Contains(name)) return l;
                if (l.Ext != null && ext != "" && l.Ext.Contains(ext)) return l;
            }
            if (name.StartsWith("dockerfile.")) return ByName("Dockerfile") ?? Plain;
            return Plain;
        }
        public static Language ByName(string name)
        {
            foreach (var l in All) if (string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) return l;
            return null;
        }
    }

    // v1.2: a user-defined language: a plain "key = value" file (one per language) turned into the same configurable lexer the
    // built-in C-like languages use. Unknown keys are ignored; only "name" and "extensions" (or "files") are needed.
    public static class UserLanguages
    {
        public const string Example =
            "# A Hallow Notes language file. Save it in the languages folder as <name>.lang - it's used right away.\r\n" +
            "# Only name and extensions (or files) are needed; leave out what your language doesn't have.\r\n" +
            "name = Lantern Script\r\n" +
            "extensions = .lan .lantern\r\n" +
            "files = Lanternfile\r\n" +
            "keywords = if then else end while for in function return local and or not\r\n" +
            "types = number string bool list\r\n" +
            "constants = true false nil\r\n" +
            "line comment = --\r\n" +
            "block comment = --[[ ]]\r\n" +
            "strings = \" '\r\n" +
            "escape = \\\r\n" +
            "multi-line string = [[ ]]\r\n" +
            "case insensitive = no\r\n" +
            "variables = $\r\n" +
            "decorators = @\r\n" +
            "preprocessor = no\r\n" +
            "operators = +-*/%=<>!&|^~?:\r\n";

        public static Language Parse(string text, out string error)
        {
            error = null;
            var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = string.Join(" ", line.Substring(0, eq).Trim().ToLowerInvariant().Split(new[] { ' ', '\t', '_', '-' }, StringSplitOptions.RemoveEmptyEntries));
                kv[key] = line.Substring(eq + 1).Trim();
            }
            Func<string, string> get = k => { string v; return kv.TryGetValue(k, out v) ? v : null; };
            Func<string, string[]> words = k => (get(k) ?? "").Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
            Func<string, bool> yes = k => { var v = (get(k) ?? "").ToLowerInvariant(); return v == "yes" || v == "true" || v == "on" || v == "1"; };
            var name = get("name");
            if (string.IsNullOrWhiteSpace(name)) { error = "it needs a \"name = ...\" line"; return null; }
            var ext = words("extensions").Concat(words("extension")).Select(e => (e.StartsWith(".") ? e : "." + e).ToLowerInvariant()).Distinct().ToArray();
            var files = words("files").Select(f => f.ToLowerInvariant()).ToArray();
            if (ext.Length == 0 && files.Length == 0) { error = "it needs \"extensions = .abc\" or \"files = Name\""; return null; }
            var lx = new CLexer { CaseInsensitive = yes("case insensitive"), Funcs = true };
            lx.Kw(get("keywords") ?? ""); lx.Ty(get("types") ?? ""); lx.Co(get("constants") ?? "");
            var lc = words("line comment"); lx.LineComments = lc;
            var bc = words("block comment"); if (bc.Length >= 2) lx.Blocks = new[] { new[] { bc[0], bc[1] } };
            var q = get("strings"); lx.Quotes = q == null ? "\"'" : new string(q.Where(c => c == '"' || c == '\'' || c == '`').ToArray());
            var esc = get("escape"); lx.Escape = esc == null ? '\\' : esc.Length == 0 || esc.ToLowerInvariant() == "none" ? '\0' : esc[0];
            var ml = words("multi line string"); if (ml.Length >= 2) lx.Multi.Add(new MultiLine { Open = ml[0], Close = ml[1], Escape = lx.Escape });
            lx.DollarVars = (get("variables") ?? "").Contains("$");
            lx.AtDecorators = (get("decorators") ?? "").Contains("@");
            lx.HashPreproc = yes("preprocessor") || get("preprocessor") == "#";
            var ops = get("operators"); if (ops != null) lx.Operators = ops.Replace(" ", "");
            return new Language { Name = name.Trim(), Ext = ext, Names = files, Lexer = lx, LineComment = lc.Length > 0 ? lc[0] : null, Block = bc.Length >= 2 ? new[] { bc[0], bc[1] } : null, User = true, IndentAfterColon = yes("indent after colon") };
        }
    }
}
