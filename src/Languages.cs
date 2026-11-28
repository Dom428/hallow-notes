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
        public override string ToString() { return Name; }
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
            Add(new Language { Name = "INI", Ext = new[] { ".ini", ".cfg", ".inf", ".reg", ".toml", ".properties", ".editorconfig", ".gitconfig", ".conf", ".desktop" }, Lexer = new IniLexer(), LineComment = ";" });
            Add(new Language { Name = "YAML", Ext = new[] { ".yml", ".yaml" }, Lexer = new YamlLexer(), LineComment = "#", IndentAfterColon = true });

            var lua = new CLexer { LineComments = new[] { "--" }, Blocks = new[] { new[] { "--[[", "]]" } } };
            lua.Kw(LuaKw); lua.Ty(LuaTy);
            lua.Multi.Add(new MultiLine { Open = "[[", Close = "]]" });
            Add(new Language { Name = "Lua", Ext = new[] { ".lua" }, Lexer = lua, LineComment = "--", Block = new[] { "--[[", "]]" } });

            All.Add(Plain);
        }

        public static Language ForFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return Plain;
            var name = Path.GetFileName(path).ToLowerInvariant();
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == "" && name.StartsWith(".")) ext = name;   // .editorconfig, .gitconfig
            foreach (var l in All) if (l.Ext != null && l.Ext.Contains(ext)) return l;
            return Plain;
        }
        public static Language ByName(string name)
        {
            foreach (var l in All) if (string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) return l;
            return null;
        }
    }
}
