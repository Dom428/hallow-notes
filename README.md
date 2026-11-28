# Hallow Notes

A Notepad++-style text and code editor for Windows 11 - tabs that come back next time (unsaved ones included), highlighting for
14 languages, several carets and column selection, find / replace with regular expressions, find in files, compare two files,
JSON / XML formatting and the usual line tools - with **its own editor control**: a piece table drawn line by line with
`GlyphRun`s, so a 200 MB log opens in about half a second and typing in a 100,000-line file stays well under a frame. No
third-party libraries; built with the C# compiler that ships with Windows. Part of the Hallow family (the family pipe,
`status.json`, `theme.json` light / dark + accent, crash reports on this PC, updates from GitHub that ask first, `--snap`).

It's a normal windowed app with no tray icon. The first `HallowNotes.exe` owns the window and answers the family pipe; starting
it again (`HallowNotes.exe file.txt:120`, "Open with", drag and drop) hands the file to that window as a new tab.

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
| Diff of two 100,000-line files with 101 differences | 32 ms |

The editor numbers are the time to apply the edit and rebuild the visible lines' drawing (`RenderNow` into a `DrawingVisual`);
WPF's own composition and the GPU come on top (normally ~1 frame). A cold read of a 200 MB file is as fast as the disk.

## Features

### Tabs, session, files
- Tabs with a dot for unsaved changes, middle-click / Ctrl+W to close, Ctrl+Tab / Ctrl+PageDown to switch, a list of all tabs
  (the chevron) when they don't fit, Ctrl+Shift+T reopens the last closed file, right-click: close others / to the right, copy
  path, show in folder, compare with the current tab.
- **Session restore like Notepad++**: every unsaved tab is copied to `%LOCALAPPDATA%\HallowNotes\backup` every 7 seconds (your
  choice: 3-60) and when the app closes, so closing never asks and never loses text. Next start reopens every tab - files from
  disk, unsaved text from the backups - with its caret, encoding, line endings, language and indentation. A backup is deleted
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
  Copy with N selections + paste with N carets gives one piece each.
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
| INI | .ini .cfg .inf .reg .toml .properties .editorconfig .gitconfig | sections, keys, values, comments |
| YAML | .yml .yaml | keys, list dashes, strings, numbers, booleans, anchors / tags, comments, `---` |
| Lua | .lua | keywords, built-ins, `--[[ ]]` comments, `[[ ]]` strings |
| C / C++ | .c .h .cpp .hpp .cc .cxx .inl .ino | keywords, types, `#include` / `#define` lines, comments, strings |

Files past 20 MB open as plain text (no highlighting, wrap or minimap), like Notepad++ does.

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
- Detected on open: BOM (UTF-8, UTF-16 LE / BE), UTF-16 without a BOM (NUL pattern), strict UTF-8 (overlongs and surrogates
  rejected), else **Windows-1252**. ASCII and Windows-1252 files are kept as bytes (half the memory).
- Status bar / Encoding menu: **Reopen as** another encoding (reads the file again) or **Save as** another encoding (converts when
  saved; saving characters Windows-1252 can't hold asks first and offers UTF-8).
- Line endings CRLF / LF / CR detected (the first 1,000 breaks vote), shown in the status bar, **converted** in one undo step;
  Enter and paste use the document's ending. CR-only (old Mac) files round-trip.

### Tools
Format / minify **JSON** (its own tokenizer: key order, number spelling and escapes are kept; JSONC comments kept when formatting;
errors say where) and **XML** (the framework's reader / writer, DTDs ignored, the original declaration kept) - on the selection or
the whole file, with the document's indent and line endings. Base64 and URL encode / decode (UTF-8). **SHA-256 / MD5** of the
selection or the file (shown with a Copy button). **Compare** (side by side, Myers' O(ND) diff in linear space): with another tab,
or with the saved file on disk; equal lines lined up with filler rows, changed / added / removed colours, F8 / Shift+F8 jump
between differences, both sides scroll together.

### Macros
Ctrl+Shift+R starts and stops recording what you type and the editing keys you press (arrows, Home / End, Enter, Backspace,
Ctrl+ shortcuts handled by the editor...); Ctrl+Shift+P plays it; also "play until the end of the file" and "play N times".
Playback goes through the same code as the keyboard, so it works with several carets and undoes like typing.

## Keyboard

| Keys | Does |
|---|---|
| Ctrl+N / O / S / Shift+S / W | new, open, save, save as, close tab |
| Ctrl+Tab, Ctrl+PageDown / PageUp, Ctrl+Shift+T | next / previous tab, reopen closed |
| Ctrl+F / H / Shift+F, F3 / Shift+F3, Ctrl+G | find, replace, find in files, next / previous, go to line |
| Ctrl+D / L / J / Q | duplicate, delete line, join, toggle comment |
| Ctrl+Shift+Up / Down | move lines |
| Ctrl+U / Ctrl+Shift+U | lower / UPPER case |
| Ctrl+click, Ctrl+Alt+Up / Down, Ctrl+Shift+D | add a caret, above / below, next occurrence |
| Alt+drag, Alt+Shift+arrows | column selection |
| Esc | back to one caret |
| Ctrl+B | matching bracket |
| Alt+Z, Ctrl+\\, Ctrl+wheel / Ctrl++ / Ctrl+- / Ctrl+0 | wrap, split view, zoom |
| Ctrl+Shift+R / Ctrl+Shift+P | record / play a macro |
| F8 / Shift+F8 | next / previous difference (compare tab) |
| Insert | overwrite mode |
| F1 | the shortcuts in the info bar |

## Open text files with Hallow Notes (optional, a manual step)

Hallow Notes **never changes file associations** (no registry writes). To make it open `.txt` (or `.log`, `.md`, `.json`...):
right-click such a file in File Explorer > **Open with** > **Choose another app** > **Hallow Notes** (or "Choose an app on your PC"
> `%LOCALAPPDATA%\Programs\Hallow Notes\HallowNotes.exe`) > tick **Always** > OK. Repeat per file type. Undo: Windows Settings >
Apps > Default apps. (Settings > "Open text files" says the same.)

## Honest limits (vs Notepad++ / VS Code)

- **No code folding, no auto-complete / IntelliSense, no language servers, no plugins, no spell check.** Highlighting is lexical
  (no semantic colours): JavaScript regex literals and C++ raw strings aren't recognised, HTML's `<script>` / `<style>` contents
  are plain, Markdown is line-based (no setext headings or nested emphasis), YAML block scalars are plain.
- Only the listed 14 languages + plain text; no user-defined languages or themes beyond light / dark + the accent.
- Word wrap scrolls by logical line on the scroll bar (the thumb isn't proportional to wrapped rows); lines past 1,000,000
  characters are drawn cut (editing still works); right-to-left text and complex scripts aren't shaped (each character takes a
  cell); an IME composition window isn't positioned at the caret.
- Files up to 2 GB; a non-ASCII UTF-8 or UTF-16 file costs 2 bytes per character in memory. Regex searches are done in 4 MB
  blocks, so a single match longer than 64 KB can be missed in a file over 4 MB. Replace all with more than 2,000 matches rebuilds
  the text (fast, but undo keeps the old copy in memory). Find in files reads files up to 64 MB.
- Encodings: UTF-8, UTF-16 LE / BE, Windows-1252 only (no Shift-JIS, GB2312, UTF-32 or other code pages); detection can't tell
  Windows-1252 from other 8-bit code pages.
- Macros record keys and typing, not menu commands or find / replace; they aren't saved between sessions.
- No print, no tab drag-to-reorder or tear-off windows, one window per instance, no sessions other than "the last one",
  no "file changed" detection for files on network drives that don't update timestamps.
- Compare is line-based (no inline word highlights, no merge buttons, no 3-way).
- Dragging selected text inside the editor isn't supported (cut / paste).

## Privacy and safety

- Nothing is sent anywhere except the update check (GitHub's releases API, about once a day when on; installing always asks and
  checks the download's SHA-256).
- `status.json` and the pipe's `status` hold **counts and states only** - never a file name, folder, path or any of your text.
  `open <file>` is the only thing that comes in.
- Crash reports (`%APPDATA%\HallowNotes\crashes`, newest 20) hold what broke with paths scrubbed (`<path>`), never your text.
  A crash first copies unsaved tabs to the backup folder.
- `session.json` holds paths and caret positions; the text of unsaved tabs is only in the backup files.
- No registry writes, no admin, no service. The installer only adds shortcuts and the per-user Apps entry.

## Developer notes

- `.\build.ps1` builds `HallowNotes.exe` (+ `HallowNotes.exe.config`, WPF's per-monitor DPI switch; the embedded `app.manifest` is
  per-monitor DPI aware v2 like Hallow Capture 1.1) with `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (C# 5, .NET 4.8,
  WPF built in code, `Theme.xaml` loaded at runtime), and copies both into `package\`.
- `.\build.ps1 -Tests` also builds `tests\NotesTests.exe`: 418 checks - piece table (6,000 random edits vs a StringBuilder),
  undo / redo / dirty, editing keys, several carets and column selection, every lexer on samples (+ no lexer throws in any
  state), incremental re-lex vs a fresh lex, find / replace / regex / block boundaries, encodings round trip and detection, line
  endings, diff (300 random cases vs LCS), JSON / XML, text tools and hashes, macros, session backup / restore of unsaved text,
  command-line parsing, find in files with a generated Hallow Find index, wrapping / hit testing / split view / zoom, the pipe and
  status.json (no paths, no text), typing latency in 100,000 lines and a generated 200 MB file (`--quick`: 20 MB).
  Everything it writes is inside `HALLOW_NOTES_TESTDIR` (a temp folder, refused elsewhere), the clipboard is a fake, no window is
  shown, and the folder is removed file by file.
- `HallowNotes.exe --snap <folder>` draws code (dirty tabs, highlighting, minimap), find / replace, find-in-files results,
  compare, split view with whitespace and the "changed on disk" bar, at 1280 and 900 px, dark and light; every Settings page in
  both looks; and one picture per language - from made-up text only, with a fake clipboard and nothing saved.
- `tools\gen-icons.ps1` copies the Font Awesome path data it needs from the sibling apps' `Icons.g.cs` (nothing downloaded);
  `tools\make-icon.ps1` draws `src\hallow.ico`.
- Source map: `TextModel.cs` (piece table, snapshots), `Document.cs` (undo groups, files), `Encodings.cs`, `Lexers.cs` +
  `Languages.cs`, `EditorView.cs` (the control: rendering, carets, input), `Host.cs` (scroll bars, minimap), `Search.cs` (find,
  replace, find in files, Hallow Find index reader), `Diff.cs`, `Tools.cs` (formatters, line tools, macros), `MainWindow*.cs`,
  `SettingsWindow.cs`, `App.cs`, the family files (`Family.cs`, `Hallow.cs`, `Look.cs`, `Updater.cs`, `Theme.xaml`).
- Family pipe `HallowFamily.Notes.<user>`: `ping`, `status`, `open [<file>[:line[:col]]]`, `menu`, `invoke <id>` (new-tab, open,
  find-in-files, settings), `quit`. `HallowNotes.exe --cmd <line>` prints the reply (0 ok, 1 error, 2 not running).

### What Hub, Setup and Files need to add (not done here)

- **Hallow Hub**: add `"Notes"` to `FamilyTray.Newer` and `FamilyTray.Windowed` (no tray icon, starts with its window, no
  `--tray`); an icon (`file-lines`) and description ("A fast text and code editor: tabs, highlighting, find in files") in
  `FamilyPage`; a card reading `status.json` (`tabs`, `unsavedTabs`, `compareTabs`, `largeFiles`, `macroRecording`,
  `findInFilesRunning`, `lastCrash`). The `menu` / `invoke` answer already follows the family format.
- **Hallow Setup**: a `HallowApp { Name = "Notes", Icon = "file-lines", Desc = ... }` entry pointing at `Dom428/hallow-notes`;
  treat it like Files / Browser (`NoTray`, no Start-with-Windows); uninstall with `--cmd quit` first (`QuitByCmdFirst`) and wait
  ~10 s - quitting writes the backups of unsaved tabs; the data folders are `%APPDATA%\HallowNotes` and
  `%LOCALAPPDATA%\HallowNotes` (the backups - only delete with the user's yes, it's unsaved text).
- **Hallow Files**: an **"Open in Hallow Notes"** entry in its own right-click items for files (not folders): if
  `Family.Send("Notes", "open " + path, 3000)` answers, done; otherwise start
  `%LOCALAPPDATA%\Programs\Hallow Notes\HallowNotes.exe "<path>"` (it opens the file and becomes the running copy). Optionally
  the preview pane's "Edit" for text files, and `path:line` from search results.
