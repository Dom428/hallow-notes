# Hallow Notes roadmap

## Done

| Version | What it added |
|---|---|
| **1.0** | Own editor control (piece table with per-buffer line indexes and immutable snapshots; `GlyphRun` rendering of only the visible lines; ASCII / Windows-1252 files kept as bytes). Tabs with session restore and Notepad++-style backups of unsaved text, recent files, drag and drop, `file:line` arguments, single instance through the family pipe. 14 lexers with incremental per-line state. Line numbers, current line, bracket matching, auto-indent, per-file tabs / spaces (detected), word wrap, whitespace / EOL marks, minimap, split view, zoom. Several carets, column selection, next occurrence. Find / replace (case, whole word, regex, in selection) in line-aligned blocks, find in files (Hallow Find's index when it covers the folder), go to line. Encodings (UTF-8 ± BOM, UTF-16 LE / BE, Windows-1252, detection, reopen / convert), line endings (detect, convert, CR round trip). Changed-on-disk bar. Compare (Myers, side by side). JSON / XML format / minify, sort, dedupe, trim, case, Base64 / URL, SHA-256 / MD5. Keystroke macros. Settings, light / dark + accent, crash reports, updater, `--snap`, 418 tests |
| **1.1** | A cleaner, calmer look matching Hallow Hub: one chrome surface without lines, text tabs with the accent underline, find / More / Settings on the right (menus fold into More when narrow), quiet find panel and settings cards, slim scroll bars. |
| **1.2** | Merge in compare (copy a change to the left / right into the open tab, one undo step, Ctrl+Z in the compare tab, refresh after edits; the saved-file side is never written), a quiet compare toolbar. 13 more languages (Java, Go, Rust, PHP, Ruby, Bash, TOML, Kotlin, Swift, Dart, Dockerfile, Makefile, Perl = 27; files found by name) and user-defined languages (`*.lang` key = value files, applied on save). Saved macros (by name in settings.json, play once / N times / to the end, Settings > Macros: rename, play, delete). Bookmarks (Ctrl+F2 / F2 / Shift+F2 / Ctrl+Shift+F2, jump list, kept in the session). HTML encode / decode, SHA-1 / SHA-512. Optional VS Code Ctrl+D. Session keeps the horizontal scroll and bookmarks. 637 tests |
| **1.3** | Word completion (Notepad++'s auto-completion, no language servers): after 3 letters a list of up to 10 words already in the open tabs (this one first, most used first, any case, each word keeps its own), Up / Down, Tab / Enter (one undo step), Esc; Ctrl+Space any time; Settings > Editor > "Suggest words as I type". Each document's words are counted once (on a background thread past 1M characters) and kept up to date edit by edit; large-file mode looks at 128K characters around the caret. 733 tests |
| **1.4** | More encodings (from the Ideas list): UTF-16 / UTF-32 LE / BE with and without a BOM and ~30 code pages built into .NET 4.8 (Windows-1250..1258, ISO-8859-1..15, KOI8-R / U, DOS 437 / 850 / 866, Thai, Shift-JIS, EUC-JP, GBK, GB18030, Big5, Korean, EUC-KR) grouped by region in Reopen with encoding / Convert to; detection unchanged except UTF-32's BOM (UTF-16 without a BOM is now saved without one); `?` instead of best-fit, asked before saving. Bookmark tools: cut / copy / delete / paste to (replace) bookmarked lines, remove unbookmarked lines, invert, bookmark lines with matches (find panel button) - one undo step with the bookmarks. Print (Ctrl+P): a preview with the editor's font, the light token colours, line numbers and a "file name / Page x of y" header (switches), Windows' print dialog; pagination in a pure `PrintLayout`. 1135 tests |

Already there before 1.2 (asked for again, not rebuilt): session restore with unsaved text from backups, caret and scroll; several
carets / Ctrl+click / Alt+drag column selection / typing at every caret; side-by-side compare with F8 navigation; record / play
macros with "N times" and "to the end of the file"; sort lines, remove duplicates, trim; Base64 / URL; SHA-256 / MD5.

## Ideas

| Idea | Notes |
|---|---|
| Code folding | Brace / indent based ranges from the lexer states; needs a visible-line map between logical and folded lines (the row builder already separates them for wrapping) |
| Inline diff | Word-level highlights inside changed rows (a second Myers pass on tokens), "copy all" to one side, compare against git HEAD, 3-way |
| Smarter encoding guess | Guess 8-bit and East Asian code pages from byte statistics, and UTF-32 without a BOM (1.4 opens them as Windows-1252 until reopened with the right one) |
| Embedded languages | `<script>` / `<style>` in HTML and fenced code in Markdown highlighted with their own lexer (a state stack in the line state) |
| Tab drag and tear-off | Reorder tabs by dragging; drag a tab out into a second window (the controller already owns the documents) |
| Richer word completion | The language's keywords (and a user language's) in the list too, matches inside words (camelCase humps), words from recently closed tabs |
| Richer macros | Record menu commands and find / replace steps too (1.2 saves keystroke macros by name); a shortcut per saved macro |
| Richer user languages | Number / operator colours, folding markers and a delimiter list per user language (Notepad++'s UDL has more); import Notepad++ UDL XML |
| Proportional wrap scroll bar | Keep a lazily filled row count per line so the thumb matches wrapped rows |
| Large-file highlighting | Lex only the visible window (approximate state from the nearest known line) for files past 20 MB |
| "Open in Hallow Notes" everywhere | Hallow Files' menu and preview "Edit", Hallow Find results (`path:line`), Hub's menu (see README: what they need) |
