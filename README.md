# Hallow Notes

A Notepad++-style text and code editor for Windows 11 - tabs that come back next time (unsaved ones included), highlighting for
27 languages (and your own, from a small text file), several carets and column selection, find / replace with regular
expressions, find in files, compare and merge two files, code folding, tabs you can drag into a second window, bookmarks and bookmark tools, saved macros, word completion from the open tabs and the language's keywords, ~40 encodings, printing, JSON / XML formatting and the usual line tools - with **its own editor control**: a piece table drawn line by line with
`GlyphRun`s, so a 200 MB log opens in about half a second and typing in a 100,000-line file stays well under a frame. No
third-party libraries; built with the C# compiler that ships with Windows. Part of the Hallow family (the family pipe,
`status.json`, `theme.json` light / dark + accent, crash reports on this PC, updates from GitHub that ask first, `--snap`).

It's a normal windowed app with no tray icon. The first `HallowNotes.exe` owns the window and answers the family pipe; starting
it again (`HallowNotes.exe file.txt:120`, "Open with", drag and drop) hands the file to that window as a new tab.

**New in 1.7: a calmer look.** Neutral greys, rounder corners, filled round tabs, and find, results and messages as round cards.
Everything works as before, and code keeps its syntax colours.

**New in 1.6:**
- **Compare marks the words that differ**: inside a changed line, the words (or spaces) that aren't the same get a stronger tint
  and a line under them. Very long lines, and lines with little in common, are still coloured whole. The gutter has a sign beside
  every difference too: **~** changed, **-** only on the left, **+** only on the right.
- **Copy all**: **All to left / All to right** in the compare toolbar (Ctrl+Alt+Left / Ctrl+Alt+Right) copy every change into the
  other open tab as **one undo step**; lines that are the same, and their bookmarks, stay as they are. Like copying one change, it
  only changes the open tab - no file is written until you save. Ctrl+Z in the compare tab undoes the copy, and now leaves alone
  anything you typed in that tab since.
- **Word completion knows the language's keywords** (a user-defined language's too), after this file's own words and without
  listing a word twice, and it looks **inside words**: "user" finds `getUserName`, "gUN" or "geUsNa" does too, "m_d" finds
  `max_retry_delay`. Words that start with what you typed always come first.
- Switches, tabs and option buttons work for screen readers and other accessibility tools.

**New in 1.5:**
- **Code folding**, like Notepad++: a chevron in the gutter beside every line that starts a block; click it to fold the block to
  one line ending in a small **...** (click that, or the chevron, to open it again). Blocks come from the highlighter, so braces in
  strings and comments don't count: **braces** for C#, C/C++, JavaScript / TypeScript, JSON, CSS, Java, Go, Rust, PHP, Kotlin,
  Swift, Dart, PowerShell, shell, Perl and user languages (plus `#region` / `#endregion`; `} else {` keeps both blocks), **indent**
  for Python, YAML, Ruby, Lua, SQL, Batch, Makefile and Dockerfile, **tags** for XML / HTML (`<br>` and the other void elements
  need no closing tag), **headings** for Markdown and **sections** for INI / TOML; comments and strings over several lines fold too.
  View > Folding (or the editor's right-click menu): **fold / unfold the block around the caret** (Ctrl+Alt+F / Ctrl+Alt+Shift+F),
  **fold all / unfold all** (Alt+0 / Alt+Shift+0), **fold / unfold a level** (Alt+1..8 / Alt+Shift+1..8). Up / Down / Page keys,
  clicks, the scroll bar, the minimap, split view, word wrap and selecting by the gutter all go by the folded lines; anything that
  puts the caret inside a fold (find, go to line, a bookmark, undo, find in files) opens it. Folds are kept in the session and
  move with the lines when you edit above them. View > Code folding turns the gutter off. Plain text and files past 20 MB don't fold.
- **Tabs that move**: **drag a tab** along the tab row to reorder it, **drag it out of the window** to open it in a **second
  window**, or onto the other window's tabs to move it there (the tab's right-click menu has "Move to a new window" / "Move to the
  other window" too). The tab keeps its unsaved text, carets, undo, folds and bookmarks. Both windows share the settings, macros,
  backups and the session: next start brings the second window back where it was, with its tabs. **Closing the second window moves
  its tabs back** into the main window; closing the main window closes both (unsaved tabs in either are kept or asked about, as before).

**New in 1.4:**
- **More encodings**: besides UTF-8 and Windows-1252, the Encoding menu (or the status bar) can **reopen a file with** or
  **convert it to** UTF-16 LE / BE and UTF-32 LE / BE, each with or without a BOM, and about 30 code pages grouped by region like
  Notepad++'s "Character sets": Windows-1250 to 1258, ISO-8859-1 to -15, KOI8-R / KOI8-U, DOS 437 / 850 / 866, Thai (874),
  Shift-JIS and EUC-JP, GBK, GB18030 and Big5, Korean (949) and EUC-KR - all built into Windows' .NET, nothing to install.
  Detection is as before (a BOM, UTF-16 without a BOM, valid UTF-8, else Windows-1252) plus UTF-32's BOM; a file in another code
  page opens as Windows-1252 until you reopen it with the right one, and then saves in it byte for byte. UTF-16 files without a
  BOM now stay without one when saved. Saving characters the encoding can't hold asks first (and offers UTF-8).
- **Bookmark tools** (Search > Bookmarks, like Notepad++): **cut, copy, delete** the bookmarked lines, **paste to (replace)**
  them, **remove the lines that aren't bookmarked**, **invert** the bookmarks, and **bookmark every line with a match** (the
  find panel's bookmark button, or the menu). Each change to the text is one Ctrl+Z, and that puts the bookmarks back too.
- **Print** (File > Print, Ctrl+P): a preview page by page with the editor's font, the light theme's colours (or black only),
  **line numbers** and a **header** with the file name and "Page x of y" (each a switch, remembered); long lines wrap. Print...
  opens Windows' print dialog and lays the pages out again for that printer's paper.

**New in 1.3:** **Word completion** (like Notepad++'s auto-completion). After 3 letters of a word, a small list under the caret
shows words already in your open tabs that start that way (any case; each keeps its own): this file's first, then the other
tabs', the most used first, at most 10. Up / Down picks, Tab or Enter puts it in (one undo step gives back what you typed), Esc or
any key that isn't part of a word closes it. **Ctrl+Space** shows it any time, even after fewer letters. Settings > Editor >
"Suggest words as I type" turns the automatic list off (Ctrl+Space still works). No language servers - the words come from
your tabs and nothing is sent anywhere. Each tab's words are counted once (on a background thread for big files) and then
kept up to date edit by edit, so typing in a 5 MB file stays quick.

**New in 1.2.1:** Update prompts show the full version number (e.g. v1.4.1).

**New in 1.2:**
- **Compare and merge**: the compare tab has a quiet toolbar - previous / next change, **Copy to left / Copy to right** (Alt+Left /
  Alt+Right) that copy the change under the caret into the other open tab (one undo step there; Ctrl+Z in the compare tab undoes
  the last copy), and Refresh. Comparing with the saved file lets you copy the saved lines back into yours (= revert one change);
  the file on disk is never written. The compare follows edits made in the tabs.
- **27 languages** (13 new: Java, Go, Rust, PHP, Ruby, Bash / shell, TOML, Kotlin, Swift, Dart, Dockerfile, Makefile, Perl; files
  without an extension like `Dockerfile`, `Makefile`, `Gemfile` are recognised by name) and **user-defined languages**: a
  `name = ...` / `extensions = ...` / `keywords = ...` text file per language in `%APPDATA%\HallowNotes\languages\*.lang`
  (Language > User-defined languages > New language file makes an example; saving it applies it right away).
- **Saved macros**: Macro > Save the current macro (by name, kept in settings.json); every saved macro plays once, N times or to
  the end of the file from the Macro menu, or becomes the current macro (Ctrl+Shift+P); Settings > Macros renames, plays and
  deletes them (deleting asks first).
- **Bookmarks** (Notepad++'s keys): Ctrl+F2 toggles, F2 / Shift+F2 jump, Ctrl+Shift+F2 clears (with Undo); Search > Bookmarks
  lists every bookmarked line with its text to jump to. They move with the text and come back with the session.
- **HTML encode / decode** and **SHA-1 / SHA-512** next to Base64, URL, SHA-256 and MD5.
- **Ctrl+D the VS Code way** (Settings > Editor > Keys, off by default so Notepad++'s Ctrl+D = duplicate keeps working): Ctrl+D
  selects the word, then each next match, and typing goes to all of them; Ctrl+Shift+D then duplicates.
- The session also keeps the horizontal scroll position and the bookmarks of every tab.

**New in 1.1:** a cleaner, calmer look matching Hallow Hub - one quiet surface for the menu, tabs, find panel and status bar (no
lines between them), text tabs with the accent underline (close button on the open tab and under the mouse), find / More (⋯) /
Settings on the right, menus that don't fit a narrow window fold into More, quiet find options and buttons (Find all is the one
accent button), borderless settings cards and slim scroll bars, in light and dark.

## Speed (measured by `tests\NotesTests.exe` on this PC)

| What | Result |
|---|---|
| Open a generated 200 MB ASCII log (2.6 million lines, warm file cache) | **459 ms**; memory +211 MB (the file stays as bytes: 1 byte per character + 4 bytes per line) |
| Ctrl+End in it / type a word in the middle / find text at the very end | 0 ms / 0 ms / 350 ms |
| Typing in a 100,000-line C# file (edit + incremental re-lex + redraw), 300 keys | median **0.29 ms**, 95th percentile 0.50 ms, max 0.82 ms |
| Enter + Backspace there | 0.32 ms per key |
| Lexing 20,000 C lines from the top / jumping to the end of 100,000 lines the first time | 17 ms / 21 ms |
| Replace all, 50,000 matches (one undo step) | 13 ms |
| Word completion in a 5 MB file (84,000 different words): first list / counting the file in the background / each key after | 1 ms / 34 ms / 0.4-1.5 ms |
| Diff of two 100,000-line files with 101 differences | 32 ms |
| Copy all, 10,000 changes in 60,000 lines (and compare again) / word marks for 50 of the longest lines | 0.5 s / 4 ms |
| Word completion, matching inside 60,000 different words | up to 7 ms per key |
| Code folding, 100,000-line C# file: finding every block / folding 20,000 of them / typing with them folded | 62 ms / 7 ms / median 0.91 ms, 95th 1.73 ms |
| The folded-line map, 100,000 lines with 20,000 folds: build / 140,000 lookups | 4.5 ms / 3 ms |

The editor numbers are the time to apply the edit and rebuild the visible lines' drawing (`RenderNow` into a `DrawingVisual`);
WPF's own composition and the GPU come on top (normally ~1 frame). A cold read of a 200 MB file is as fast as the disk.

## Features

### Tabs, session, files
- Tabs with a dot for unsaved changes, middle-click / Ctrl+W to close, Ctrl+Tab / Ctrl+PageDown to switch, a list of all tabs
  (the chevron) when they don't fit, Ctrl+Shift+T reopens the last closed file, right-click: close others / to the right, copy
  path, show in folder, compare with the current tab.
- **Session restore like Notepad++**: every unsaved tab is copied to `%LOCALAPPDATA%\HallowNotes\backup` every 7 seconds (your
  choice: 3-60) and when the app closes, so closing never asks and never loses text. Next start reopens every tab - files from
  disk, unsaved text from the backups - with its caret, scroll position (v1.2: horizontal too), bookmarks, encoding, line endings,
  language and indentation. A backup is deleted
  when the tab is saved or closed without saving. A backup that no session mentions (the app was stopped between a backup and the
  session write) is reopened as an unsaved tab. Turn it off in Settings and closing asks about each unsaved tab instead.
- Recent files (15), drag and drop files onto the window, `HallowNotes.exe file.txt:120[:5]` or `-n120 file.txt` opens at a line.
  Opening a path that doesn't exist makes a new tab that's created when you save (Notepad++ does the same).
- **Changed on disk**: checked every 2 s while the window is active and when it's activated; an info bar offers Reload / Keep mine
  (deleted or moved files: Keep it open / Close).
- Saves go to a temp file next to the original and replace it (`File.Replace`), keeping the encoding, BOM and line endings
  byte for byte; read-only files are refused with a message.

### Editing
- Line numbers, current-line highlight, bracket matching (`()[]{}`, Ctrl+B jumps), auto-indent (one level more after `{ [ (`, and
  after `:` in Python / YAML; Enter between `{}` opens a block; `}` on a blank line steps out), smart Home, smart Backspace in
  spaces indentation, overwrite mode (Insert).
- **Indentation per file**: detected on open (tabs vs spaces, 2 vs 4) and changeable in the status bar; convert indentation to
  spaces / tabs.
- **Several carets**: Ctrl+click adds one, Ctrl+Alt+Up / Down add above / below, Ctrl+Shift+D adds the next occurrence of the
  selection (or the word), **Alt+drag or Alt+Shift+arrows make a column selection**. Typing, Backspace, Delete, Enter, Tab, paste,
  case changes and cut / copy work on every caret, and an edit at several carets is one undo step that puts all the carets back.
  Copy with N selections + paste with N carets gives one piece each. Settings > Editor > Keys can make **Ctrl+D** select the next
  match the VS Code way (Ctrl+Shift+D then duplicates); it's off by default, so Ctrl+D duplicates like Notepad++.
- **Bookmarks** (v1.2): Ctrl+F2 toggles one on the caret's line (an accent mark in the gutter), F2 / Shift+F2 jump to the next /
  previous (wrapping around), Ctrl+Shift+F2 clears them (Undo in the info bar). Search > Bookmarks lists each bookmarked line with
  its text; click one to jump there. They move with the text when lines are added or removed and are kept in the session.
- **Word completion** (v1.3): after 3 letters (letters, digits and `_`; not after a number) a list of up to 10 words already in
  the open tabs that start with them, ignoring case (this tab's words first, then the others', the most used first). Up / Down /
  Page Up / Page Down pick, Tab or Enter (or a click) replaces the typed letters with the word, Esc or a non-word key closes it.
  Ctrl+Space (Edit > Complete word) opens it any time. A word you've typed only once (the one you're typing) isn't offered. Off
  while a macro records or plays, and with several carets. Settings > Editor > Word completion turns the automatic list off.
  v1.6: the language's keywords, types and constants are in the list too (this file's words, then those, then the other tabs'
  words; in SQL and other any-case languages in the case you're typing). Below the words that start with the letters come words
  with a part that does (parts = camelCase humps, snake_case pieces, digits), then words whose parts' first letters spell them:
  type a capital or a `_` ("gUN", "m_d"), or press Ctrl+Space to try small letters ("gun"). To stay out of the way, a keyword typed
  in full brings up no other keywords, and Enter on a match inside a word is a new line unless you picked it with the arrows (Tab takes it).
- **Bookmark tools** (v1.4, Search > Bookmarks): cut / copy / delete the bookmarked lines (copy gives each with its line break),
  paste to (replace) them (every bookmarked line becomes the clipboard's text, its breaks the document's own), remove the lines
  that aren't bookmarked, invert, and bookmark the lines with a match of the find panel's text (case / word / regex as set). One
  undo step each, bookmarks included; 100,000-line files take a few milliseconds (many lines are changed as one edit).
- **Print** (v1.4, Ctrl+P): the preview shows each page as it will print (A4 or Letter by the PC's region until a printer is
  chosen), with switches for line numbers, the header (file name, Page x of y) and colours; Page Up / Page Down turn pages.
  Tabs print at the tab width, long lines wrap after a space when there's one in the second half of the row.
- Line tools: duplicate (Ctrl+D), delete (Ctrl+L), move up / down (Ctrl+Shift+Up / Down), join (Ctrl+J), toggle comment (Ctrl+Q),
  UPPER / lower / Title case, sort (ascending, descending, ignoring case, numbers), remove duplicate / consecutive duplicate lines,
  trim trailing spaces, indent / outdent (Tab / Shift+Tab).
- Undo / redo of everything (typing is grouped by word; a caret move starts a new step); the file is "clean" again when you undo
  back to the saved text.

### View
- Word wrap (Alt+Z) at word boundaries with wrap-aware Up / Down / Home / End, show spaces and tabs, show line endings (CRLF / LF / CR
  marks), optional **minimap** (click or drag to scroll), **split view** (Ctrl+\\: the same document in two panes, each with its
  own carets and scroll position), zoom (Ctrl+wheel, Ctrl++ / Ctrl+- / Ctrl+0), Cascadia Mono (Consolas when it isn't installed)
  or Consolas / Courier New / Lucida Console.
- Tabs expand to the file's tab width; CJK characters take two cells; characters the font lacks (emoji, other scripts) are drawn
  with Windows' font fallback in their cells; control characters show as their Unicode pictures.

### Highlighting
A small lexer per language, each lexing one line from the state the previous line ended in (inside a block comment, a multi-line
string, a Markdown fence, a CSS block, an @media block...). The state at the start of every line is cached; an edit re-lexes from
the edited line until the states match the old ones again (typing a letter = 1-2 lines; opening `/*` = the lines it comments out).

| Language | Files | Highlights |
|---|---|---|
| C# | .cs .csx | keywords, types, strings incl. `@"..."`, `$@"..."`, `"""raw"""`, comments, `#if` lines, numbers, method calls |
| JavaScript / TypeScript | .js .mjs .cjs .jsx .ts .tsx | keywords, TS types, template strings (multi-line), decorators |
| JSON | .json .jsonc .json5 | keys vs values, numbers, true / false / null, `//` and `/* */` |
| XML / HTML | .xml .xaml .csproj .config .html .htm .svg .resx ... | tags, attributes, values (also over lines), comments, CDATA, `<? ?>`, entities |
| CSS | .css .scss .less | selectors (.class, #id, elements, :pseudo), properties, values, units, colours, !important, functions, @rules |
| Python | .py .pyw .pyi | keywords, built-ins, `"""` / `'''` strings over lines, decorators, comments |
| PowerShell | .ps1 .psm1 .psd1 | cmdlets (Verb-Noun), `-Parameters`, `-eq` operators, `$variables`, here-strings, `<# #>` |
| Batch | .bat .cmd | REM / `::` comments, `:labels`, `%vars%` / `%%a` / `!delayed!` (also inside quotes), keywords, switches |
| SQL | .sql | keywords and types (any case), `--` and `/* */`, strings |
| Markdown | .md .markdown | headings, emphasis, inline code, code fences, links, quotes, list markers |
| INI | .ini .cfg .inf .reg .properties .editorconfig .gitconfig | sections, keys, values, comments |
| YAML | .yml .yaml | keys, list dashes, strings, numbers, booleans, anchors / tags, comments, `---` |
| Lua | .lua | keywords, built-ins, `--[[ ]]` comments, `[[ ]]` strings |
| C / C++ | .c .h .cpp .hpp .cc .cxx .inl .ino | keywords, types, `#include` / `#define` lines, comments, strings |
| Java (1.2) | .java .groovy .gradle | keywords, types, `@Annotations`, `"""` text blocks, comments, method calls |
| Go (1.2) | .go | keywords, built-in types and functions, `` `raw` `` strings over lines |
| Rust (1.2) | .rs | keywords, types, `#[attributes]`, `macro!` calls, `'c'` chars vs `'a` lifetimes |
| PHP (1.2) | .php .phtml | keywords, `$variables`, `//` `#` `/* */` comments, common functions |
| Ruby (1.2) | .rb .rake .gemspec, Gemfile, Rakefile | keywords, `@ivars`, `$globals`, `=begin` / `=end` comments |
| Bash / shell (1.2) | .sh .bash .zsh, .bashrc, .profile | keywords, `$VAR` `${x}` `$1` `$#` `$?` `$(...)`, `-options`, common commands |
| TOML (1.2) | .toml, Cargo.lock | tables, keys, values, `"""` / `'''` strings over lines, `#` comments (`.toml` was INI before) |
| Kotlin (1.2) | .kt .kts | keywords, types, `@Annotations`, `"""` strings over lines |
| Swift (1.2) | .swift | keywords, types, `@attributes`, `#if` lines, `"""` strings over lines |
| Dart (1.2) | .dart | keywords, types, `@annotations`, `'''` / `"""` strings, `$interpolation` |
| Dockerfile (1.2) | Dockerfile, Containerfile, *.dockerfile | instructions (any case), `$VARS`, strings, comments |
| Makefile (1.2) | Makefile, GNUmakefile, .mk .mak | `ifeq` / `endif` / `include`..., `$(VAR)`, `$@` `$<`, comments |
| Perl (1.2) | .pl .pm | keywords and built-ins, `$scalars`, `=pod` / `=cut` blocks, comments |

Files past 20 MB open as plain text (no highlighting, wrap or minimap), like Notepad++ does.

**User-defined languages (1.2).** Any other language can be added as a small text file, one per language, in
`%APPDATA%\HallowNotes\languages\<name>.lang` (Language > User-defined languages > **New language file** writes an example and
opens it; saving a `.lang` file in that folder applies it right away; "Reload language files" picks up files copied there). The
format is `key = value` lines (`#` starts a comment); only `name` and `extensions` (or `files`) are needed:

```
name = Lantern Script
extensions = .lan .lantern
files = Lanternfile
keywords = if then else end while for in function return local and or not
types = number string bool list
constants = true false nil
line comment = --
block comment = --[[ ]]
strings = " '
escape = \
multi-line string = [[ ]]
case insensitive = no
variables = $
decorators = @
preprocessor = no
```

A user language is listed in the Language menu, takes over its extensions from the built-in ones, and a file that can't be read is
named in the Language menu and Settings > Editor (it never stops the app).

### Find, replace, find in files
- **Find** (Ctrl+F) searches as you type from the caret and marks every match in the visible lines; Enter / F3 next, Shift+Enter /
  Shift+F3 previous (wraps around), "3 of 12" count. **Match case**, **whole word**, **regular expressions** (.NET syntax, `^` / `$`
  per line, a 5-second timeout; a broken pattern shows "Pattern error" with the reason as a tooltip).
- **Replace** (Ctrl+H): Replace (this match, then the next) and **Replace all** (one undo step; `$1` / `${name}` and `\n` `\t` in
  regex mode, literal otherwise), optionally **in the selection** only.
- Searching a big file never turns it into one giant string: it works in 4 MB blocks that start at a line and overlap.
- **Find in files** (Ctrl+Shift+F): a folder, file masks (`*.cs;*.md`), subfolders on / off. Skips `.git`, `node_modules`, `bin`,
  `obj`, `.vs`, binary files (NUL in the first 8 KB), files over 64 MB and junctions. **When Hallow Find's index
  (`%LOCALAPPDATA%\HallowFind\index.bin`, read only, format 1) covers the folder, the index lists the files** instead of walking the
  disk (the header says which). Results: file + count, then each line; double-click or Enter opens the file at the match with it
  selected. Runs on a background thread with Stop; capped at 20,000 hits.
- **Go to line** (Ctrl+G; `line:column` works too).

### Encodings and line endings
- Detected on open: BOM (UTF-8, UTF-16 LE / BE, v1.4: UTF-32 LE / BE), UTF-16 without a BOM (NUL pattern; v1.4: saved without
  one too), strict UTF-8 (overlongs and surrogates rejected), else **Windows-1252**. ASCII and Windows-1252 files are kept as bytes
  (half the memory).
- Status bar / Encoding menu: **Reopen with encoding** (reads the file again) or **Convert to** (converts when saved; saving
  characters the encoding can't hold asks first and offers UTF-8). v1.4: UTF-8 with / without BOM, UTF-16 and UTF-32 LE / BE with
  / without BOM, then the code pages by region: Arabic (Windows-1256, ISO-8859-6), Baltic (1257, ISO-8859-4, -13), Central
  European (1250, ISO-8859-2), Chinese (GB18030, GBK, Big5), Cyrillic (1251, ISO-8859-5, KOI8-R, KOI8-U, DOS 866), Greek (1253,
  ISO-8859-7), Hebrew (1255, ISO-8859-8), Japanese (Shift-JIS, EUC-JP), Korean (949, EUC-KR), South European (ISO-8859-3), Thai
  (874), Turkish (1254, ISO-8859-9), Vietnamese (1258), Western European (1252, ISO-8859-1, -15, DOS 850, 437). A character a code
  page doesn't have is written as `?` (never a "best fit" look-alike). Reopening a file that has a BOM as "... without BOM" keeps
  the BOM (it isn't shown as a character).
- Line endings CRLF / LF / CR detected (the first 1,000 breaks vote), shown in the status bar, **converted** in one undo step;
  Enter and paste use the document's ending. CR-only (old Mac) files round-trip.

### Tools
Format / minify **JSON** (its own tokenizer: key order, number spelling and escapes are kept; JSONC comments kept when formatting;
errors say where) and **XML** (the framework's reader / writer, DTDs ignored, the original declaration kept) - on the selection or
the whole file, with the document's indent and line endings. Base64, URL and (1.2) **HTML entity** encode / decode (UTF-8).
**SHA-256 / SHA-1 / SHA-512 / MD5** of the selection or the file (shown with a Copy button). **Compare** (side by side, Myers' O(ND)
diff in linear space): with another tab, or with the saved file on disk; equal lines lined up with filler rows, changed / added /
removed colours with ~ + - in the gutter, F8 / Shift+F8 jump between differences, both sides scroll together. Changed lines are
compared again word by word (1.6) when they're drawn: words, runs of spaces and single symbols; lines past 2,000 characters or 400
such parts, or with less than 30% in common, keep the whole-line colour.

**Merge (1.2):** the compare tab's toolbar has previous / next change, **Copy to left** / **Copy to right** (Alt+Left / Alt+Right)
and Refresh. Clicking a line on either side picks the change; copying replaces the other side's lines of that change in its open
tab (one undo step there, the tab becomes unsaved; Ctrl+Z in the compare tab undoes the last copy) and the compare is redone.
Edits made in the tabs show up when you come back to the compare tab. When comparing with the saved file, only your side takes
changes (copying the saved lines into yours reverts that change); the file on disk is never written. If a compared tab was closed,
copying into it is refused. **All to left** / **All to right** (1.6, Ctrl+Alt+Left / Ctrl+Alt+Right) do it for every change at once.

### Macros
Ctrl+Shift+R starts and stops recording what you type and the editing keys you press (arrows, Home / End, Enter, Backspace,
Ctrl+ shortcuts handled by the editor...); Ctrl+Shift+P plays it; also "play until the end of the file" and "play N times".
Playback goes through the same code as the keyboard, so it works with several carets and undoes like typing.

**Saved macros (1.2):** Macro > **Save the current macro** asks for a name and keeps it in `settings.json` (a name that's taken
asks before replacing). Each saved macro has its own submenu in the Macro menu: Play, Play several times, Play until the end of the
file, Make it the current macro (Ctrl+Shift+P). **Settings > Macros** lists them with their steps (`type "- ", Down, Home`): rename
in place, play, delete (asks first; it can't be undone).

## Keyboard

| Keys | Does |
|---|---|
| Ctrl+N / O / S / Shift+S / W | new, open, save, save as, close tab |
| Ctrl+Tab, Ctrl+PageDown / PageUp, Ctrl+Shift+T | next / previous tab, reopen closed |
| Ctrl+F / H / Shift+F, F3 / Shift+F3, Ctrl+G | find, replace, find in files, next / previous, go to line |
| Ctrl+D / L / J / Q | duplicate, delete line, join, toggle comment |
| Ctrl+Shift+Up / Down | move lines |
| Ctrl+U / Ctrl+Shift+U | lower / UPPER case |
| Ctrl+Space; Up / Down, Tab / Enter, Esc | word completion: show the list; pick, use the word, close |
| Ctrl+click, Ctrl+Alt+Up / Down, Ctrl+Shift+D | add a caret, above / below, next occurrence (Ctrl+D with the VS Code setting) |
| Ctrl+F2, F2 / Shift+F2, Ctrl+Shift+F2 | toggle a bookmark, next / previous bookmark, clear them |
| Ctrl+P | print (preview, then Windows' print dialog) |
| Ctrl+Alt+F / Ctrl+Alt+Shift+F, Alt+0 / Alt+Shift+0, Alt+1..8 / Alt+Shift+1..8 | fold / unfold the caret's block, all, a level (1.5) |
| Alt+drag, Alt+Shift+arrows | column selection |
| Esc | back to one caret |
| Ctrl+B | matching bracket |
| Alt+Z, Ctrl+\\, Ctrl+wheel / Ctrl++ / Ctrl+- / Ctrl+0 | wrap, split view, zoom |
| Ctrl+Shift+R / Ctrl+Shift+P | record / play a macro |
| F8 / Shift+F8 | next / previous difference (compare tab) |
| Alt+Right / Alt+Left, Ctrl+Z | copy the change to the right / left, undo the last copy (compare tab) |
| Ctrl+Alt+Right / Ctrl+Alt+Left | copy every change to the right / left (compare tab) |
| Insert | overwrite mode |
| F1 | the shortcuts in the info bar |

## Open text files with Hallow Notes (optional, a manual step)

Hallow Notes **never changes file associations** (no registry writes). To make it open `.txt` (or `.log`, `.md`, `.json`...):
right-click such a file in File Explorer > **Open with** > **Choose another app** > **Hallow Notes** (or "Choose an app on your PC"
> `%LOCALAPPDATA%\Programs\Hallow Notes\HallowNotes.exe`) > tick **Always** > OK. Repeat per file type. Undo: Windows Settings >
Apps > Default apps. (Settings > "Open text files" says the same.)

## Honest limits (vs Notepad++ / VS Code)

- **No IntelliSense, no language servers, no plugins, no spell check.** Folding (1.5) is by braces / indent / tags / headings per language (not by syntax tree; user languages fold by braces only; no hover preview of a folded block). Two windows at most are reopened by the session (a third torn-off window's tabs come back in the second). Word completion (1.3) only knows the
  words in the open tabs (no keywords lists, no members, no function hints); in large-file mode (past 20 MB) it looks at the 128K
  characters around the caret only. Highlighting is lexical
  (no semantic colours): JavaScript regex literals and C++ raw strings aren't recognised, HTML's `<script>` / `<style>` contents
  are plain, Markdown is line-based (no setext headings or nested emphasis), YAML block scalars are plain.
- The listed 27 languages + plain text, and user-defined ones (keywords, comments, strings, numbers; folded by braces - no themes beyond
  light / dark + the accent). Shell heredocs, Ruby / Perl regex literals and `%w()` forms, PHP mixed with HTML, and string
  interpolation inside strings aren't coloured.
- Word wrap scrolls by logical line on the scroll bar (the thumb isn't proportional to wrapped rows); lines past 1,000,000
  characters are drawn cut (editing still works); right-to-left text and complex scripts aren't shaped (each character takes a
  cell); an IME composition window isn't positioned at the caret.
- Files up to 2 GB; a non-ASCII UTF-8 or UTF-16 file costs 2 bytes per character in memory. Regex searches are done in 4 MB
  blocks, so a single match longer than 64 KB can be missed in a file over 4 MB. Replace all with more than 2,000 matches rebuilds
  the text (fast, but undo keeps the old copy in memory). Find in files reads files up to 64 MB.
- Encodings: the ~40 in the Encoding menu (v1.4); detection doesn't guess code pages - it can't tell Windows-1252 from other 8-bit
  code pages or Shift-JIS / GBK, so those open as Windows-1252 until reopened with the right one, and UTF-32 without a BOM isn't
  detected. Code pages other than Windows-1252 cost 2 bytes per character in memory.
- Printing (v1.4) has no page range, no "selection only", no page setup of its own (margins are 0.625 inch; the printer dialog
  picks the paper), no headers / footers beyond the file name and page number, and wrapped rows start at the left edge.
- Macros record keys and typing, not menu commands or find / replace. Saved macros store keys, so a macro saved with Ctrl+D plays
  whatever Ctrl+D means at the time (the Keys setting).
- No tab drag-to-reorder or tear-off windows, one window per instance, no sessions other than "the last one",
  no "file changed" detection for files on network drives that don't update timestamps.
- Compare pairs lines (words are marked inside a pair, moved lines aren't recognised), no 3-way and no comparing with git; a
  copied change takes the target file's line ending for its lines. Bookmarks are per line (Enter at the start of a bookmarked line
  pushes it down with its text; deleting the line moves it to the line that takes its place).
- Dragging selected text inside the editor isn't supported (cut / paste).

## Privacy and safety

- Nothing is sent anywhere except the update check (GitHub's releases API, about once a day when on; installing always asks and
  checks the download's SHA-256).
- `status.json` and the pipe's `status` hold **counts and states only** - never a file name, folder, path or any of your text.
  `open <file>` is the only thing that comes in.
- Crash reports (`%APPDATA%\HallowNotes\crashes`, newest 20) hold what broke with paths scrubbed (`<path>`), never your text.
  A crash first copies unsaved tabs to the backup folder.
- `session.json` holds paths, caret / scroll positions and bookmarked line numbers; the text of unsaved tabs is only in the backup
  files. Saved macros (what you typed while recording) are in `settings.json`; user languages in `%APPDATA%\HallowNotes\languages`.
- No registry writes, no admin, no service. The installer only adds shortcuts and the per-user Apps entry.

## Developer notes

- `.\build.ps1` builds `HallowNotes.exe` (+ `HallowNotes.exe.config`, WPF's per-monitor DPI switch; the embedded `app.manifest` is
  per-monitor DPI aware v2 like Hallow Capture 1.1) with `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (C# 5, .NET 4.8,
  WPF built in code, `Theme.xaml` loaded at runtime), and copies both into `package\`.
- `.\build.ps1 -Tests` also builds `tests\NotesTests.exe` (`NotesTests.cs` + `NotesTests12.cs` + `NotesTests13.cs` + ... + `NotesTests16.cs`): 1601 checks - piece table (6,000 random edits vs a StringBuilder),
  undo / redo / dirty, editing keys, several carets and column selection, every lexer on samples (+ no lexer throws in any
  state), incremental re-lex vs a fresh lex, find / replace / regex / block boundaries, encodings round trip and detection, line
  endings, diff (300 random cases vs LCS), JSON / XML, text tools and hashes, macros, session backup / restore of unsaved text,
  command-line parsing, find in files with a generated Hallow Find index, wrapping / hit testing / split view / zoom, the pipe and
  status.json (no paths, no text), typing latency in 100,000 lines and a generated 200 MB file (`--quick`: 20 MB); 1.2: the 13 new
  lexers on samples, user language files (parse, load, override, errors, save-to-apply), bookmarks moving with edits, merge (every
  case of ReplaceLines, Alt+Left / Right, undo, refresh, closed tab, saved-file side, 200 random pairs made equal), saved macros
  (save / replace / rename / delete / play N times / to the end, settings.json round trip, 1.1 settings), HTML encode / decode,
  SHA-1 / SHA-512, the Ctrl+D setting, and the session keeping bookmarks and both scroll positions (and a 1.1 session.json);
  1.3: word completion (matching and order, case, accept + one-step undo, Esc and the keys that close it, the setting and
  Ctrl+Space, macros, words with digits / `_`, the word counts after 1,500 random edits and during a background count vs a fresh
  count, reload, the list drawn below / above the caret, and a 5 MB file's lookup times); 1.4: every encoding available, named and
  read back from the session, each Unicode variant's BOM, detection and byte-identical save, a sample in every code page opened and
  saved byte for byte, Shift-JIS left undetected then reopened, what each code page can't hold, Convert to / Reopen with in the
  window and the grouped menus; the bookmark tools (copy, cut, delete, paste over, remove the others, invert, mark matches; last
  lines without a break, CRLF, read-only, undo / redo with the bookmarks, 100,000 lines) through the window and the fake
  clipboard; printing's tab expansion, wrapping, rows / columns per page, pagination and header text, pages drawn in memory
  (white paper, dark text, colours on / off), the preview's pages and switches - nothing is ever sent to a printer; 1.6: the words marked in changed lines
  (samples, 2,000 random pairs, the limits, their contrast in dark and light), copy all (400 random pairs each way, one undo step,
  no file written, later typing kept, 10,000 changes), keywords per language and matches inside words (60,000 different words).
  `--only=<section>` runs one section.
  Everything it writes is inside `HALLOW_NOTES_TESTDIR` (a temp folder, refused elsewhere), the clipboard is a fake, no window is
  shown, and the folder is removed file by file.
- `HallowNotes.exe --snap <folder>` draws code (dirty tabs, highlighting, minimap), find / replace, find-in-files results,
  compare, split view with whitespace and the "changed on disk" bar, at 1280 and 900 px, dark and light; every Settings page in
  both looks; and one picture per language - from made-up text only, with a fake clipboard and nothing saved. 1.2 adds merge
  (1280 / 560), bookmarks, the save-a-macro prompt, Settings > Macros, the whole Editor page and a user-defined language; 1.3
  the word completion list (900 / 560); 1.4 the print preview (900 / 560, and without colours / line numbers), the Encoding menu,
  its Reopen with / Convert to list and a region, Search > Bookmarks, and the find panel's bookmark button (900 / 560).
  1.6 adds the word marks in compare (1280 / 900 / 560), copy all and three word lists.
  `--snap <folder> --only14` makes just the 1.4 pictures (`--only15`, `--only16` likewise).
- `tools\gen-icons.ps1` copies the Font Awesome path data it needs from the sibling apps' `Icons.g.cs` (nothing downloaded);
  `tools\make-icon.ps1` draws `src\hallow.ico`.
- Source map: `TextModel.cs` (piece table, snapshots), `Document.cs` (undo groups, files), `Encodings.cs`, `Lexers.cs` +
  `Languages.cs`, `EditorView.cs` (the control: rendering, carets, input), `Host.cs` (scroll bars, minimap), `Search.cs` (find,
  replace, find in files, Hallow Find index reader), `Diff.cs`, `Tools.cs` (formatters, line tools, macros), `Words.cs` (1.3: word counts and
  completion), `Bookmarks.cs` (1.4: bookmark tools), `Print.cs` (1.4: print layout, pages, preview), `MainWindow*.cs`,
  `SettingsWindow.cs`, `App.cs`, the family files (`Family.cs`, `Hallow.cs`, `Look.cs`, `Updater.cs`, `Theme.xaml`).
- Family pipe `HallowFamily.Notes.<user>`: `ping`, `status`, `open [<file>[:line[:col]]]`, `menu`, `invoke <id>` (new-tab, open,
  find-in-files, settings), `quit`. `HallowNotes.exe --cmd <line>` prints the reply (0 ok, 1 error, 2 not running).

### What Hub, Setup and Files need to add (not done here)

- **Hallow Hub**: add `"Notes"` to `FamilyTray.Newer` and `FamilyTray.Windowed` (no tray icon, starts with its window, no
  `--tray`); an icon (`file-lines`) and description ("A fast text and code editor: tabs, highlighting, find in files") in
  `FamilyPage`; a card reading `status.json` (`tabs`, `unsavedTabs`, `compareTabs`, `largeFiles`, `macroRecording`, 1.2:
  `savedMacros`, `bookmarks`, `userLanguages`,
  `findInFilesRunning`, `lastCrash`). The `menu` / `invoke` answer already follows the family format.
- **Hallow Setup**: a `HallowApp { Name = "Notes", Icon = "file-lines", Desc = ... }` entry pointing at `Dom428/hallow-notes`;
  treat it like Files / Browser (`NoTray`, no Start-with-Windows); uninstall with `--cmd quit` first (`QuitByCmdFirst`) and wait
  ~10 s - quitting writes the backups of unsaved tabs; the data folders are `%APPDATA%\HallowNotes` and
  `%LOCALAPPDATA%\HallowNotes` (the backups - only delete with the user's yes, it's unsaved text).
- **Hallow Files**: an **"Open in Hallow Notes"** entry in its own right-click items for files (not folders): if
  `Family.Send("Notes", "open " + path, 3000)` answers, done; otherwise start
  `%LOCALAPPDATA%\Programs\Hallow Notes\HallowNotes.exe "<path>"` (it opens the file and becomes the running copy). Optionally
  the preview pane's "Edit" for text files, and `path:line` from search results.
