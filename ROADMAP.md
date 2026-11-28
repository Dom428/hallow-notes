# Hallow Notes roadmap

## Done

| Version | What it added |
|---|---|
| **1.0** | Own editor control (piece table with per-buffer line indexes and immutable snapshots; `GlyphRun` rendering of only the visible lines; ASCII / Windows-1252 files kept as bytes). Tabs with session restore and Notepad++-style backups of unsaved text, recent files, drag and drop, `file:line` arguments, single instance through the family pipe. 14 lexers with incremental per-line state. Line numbers, current line, bracket matching, auto-indent, per-file tabs / spaces (detected), word wrap, whitespace / EOL marks, minimap, split view, zoom. Several carets, column selection, next occurrence. Find / replace (case, whole word, regex, in selection) in line-aligned blocks, find in files (Hallow Find's index when it covers the folder), go to line. Encodings (UTF-8 ± BOM, UTF-16 LE / BE, Windows-1252, detection, reopen / convert), line endings (detect, convert, CR round trip). Changed-on-disk bar. Compare (Myers, side by side). JSON / XML format / minify, sort, dedupe, trim, case, Base64 / URL, SHA-256 / MD5. Keystroke macros. Settings, light / dark + accent, crash reports, updater, `--snap`, 418 tests |
| **1.1** | A cleaner, calmer look matching Hallow Hub: one chrome surface without lines, text tabs with the accent underline, find / More / Settings on the right (menus fold into More when narrow), quiet find panel and settings cards, slim scroll bars. |

## Ideas

| Idea | Notes |
|---|---|
| Code folding | Brace / indent based ranges from the lexer states; needs a visible-line map between logical and folded lines (the row builder already separates them for wrapping) |
| Inline diff | Word-level highlights inside changed rows (a second Myers pass on tokens), "copy to the other side" buttons, compare against git HEAD |
| More encodings | Any Windows code page through `Encoding.GetEncoding` (Shift-JIS, GB18030...), UTF-32; a smarter 8-bit guess |
| Embedded languages | `<script>` / `<style>` in HTML and fenced code in Markdown highlighted with their own lexer (a state stack in the line state) |
| Word completion | Words already in the open documents (Notepad++'s auto-completion), no language servers |
| Tab drag and tear-off | Reorder tabs by dragging; drag a tab out into a second window (the controller already owns the documents) |
| Saved macros | Name and keep macros in settings.json; record menu commands and find / replace steps too |
| Print | `FlowDocument` / `DocumentPaginator` from the same token colours |
| Proportional wrap scroll bar | Keep a lazily filled row count per line so the thumb matches wrapped rows |
| Large-file highlighting | Lex only the visible window (approximate state from the nearest known line) for files past 20 MB |
| "Open in Hallow Notes" everywhere | Hallow Files' menu and preview "Edit", Hallow Find results (`path:line`), Hub's menu (see README: what they need) |
