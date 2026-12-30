Hallow Notes 1.7 - a fast text and code editor for Windows 11 (part of the Hallow family)

INSTALL: double-click INSTALL.bat. It copies Hallow Notes to %LOCALAPPDATA%\Programs\Hallow Notes (no admin), adds Start menu and
Desktop shortcuts and a Windows Settings > Apps entry. Nothing else on your PC is changed.

WHAT'S NEW IN 1.7
- A calmer look: neutral greys, rounder corners, filled round tabs, and find, results and messages as round cards.
  Everything works as before, and code keeps its syntax colours.

NEW IN 1.6
- Compare marks the words that differ inside a changed line (a stronger tint and a line under them), and the gutter shows
  ~ changed, - only on the left, + only on the right.
- Compare: All to left / All to right (Ctrl+Alt+Left / Ctrl+Alt+Right) copies every change into the other open tab as one
  undo step. No file is written until you save. Ctrl+Z in the compare tab undoes it.
- Word completion also offers the language's keywords (your own languages' too) and looks inside words: "user" or "gUN"
  finds getUserName, "m_d" finds max_retry_delay. Words that start with what you typed come first.
- Switches, tabs and option buttons work for screen readers and other accessibility tools.

NEW IN 1.5
- Code folding: click the arrow beside a block in the gutter (or the ... at its end to open it again). Braces for C-like
  languages, JSON, CSS, PowerShell; indent for Python, YAML, SQL and the like; tags for XML / HTML; headings for Markdown;
  sections for INI / TOML. View > Folding: Ctrl+Alt+F / Ctrl+Alt+Shift+F fold / unfold the block, Alt+0 / Alt+Shift+0 all,
  Alt+1..8 a level. Find, go to line and bookmarks open the fold they land in. Folds are kept in the session.
- Tabs that move: drag a tab to reorder it, or drag it out of the window to open it in a second window (or right-click the tab).
  Both windows share the session; closing the second one moves its tabs back.

NEW IN 1.4
- More encodings: Encoding > Reopen with encoding / Convert to now has UTF-16 and UTF-32 (with or without BOM) and about 30
  code pages by region - Windows-1250 to 1258, ISO-8859, KOI8-R, Shift-JIS, GB18030, GBK, Big5, Korean and more. A file in
  one of them opens as Windows-1252 until you reopen it with the right one; then it saves in it byte for byte.
- Bookmark tools (Search > Bookmarks): cut, copy, delete or paste over the bookmarked lines, remove the lines that aren't
  bookmarked, invert the bookmarks, bookmark every line with a match (the bookmark button in the find panel). Ctrl+Z undoes
  each one, bookmarks included.
- Print (File > Print, Ctrl+P): a preview in the editor's font with colours, line numbers and a header with the file name and
  "Page x of y" (each can be turned off), then Windows' print dialog.

NEW IN 1.3
- Word completion: after 3 letters, a small list of words already in your open tabs (this one first, the most used first).
  Up / Down to pick, Tab or Enter to use it (Ctrl+Z gives back what you typed), Esc to close. Ctrl+Space shows it any time.
  Settings > Editor > "Suggest words as I type" turns the automatic list off. Nothing is sent anywhere.

NEW IN 1.2.1
- Update prompts show the full version number (e.g. v1.4.1).

NEW IN 1.2:
- Compare and merge: Copy to left / Copy to right (Alt+Left / Alt+Right) copies the change under the caret into the other tab
  (Ctrl+Z in the compare tab undoes it). Comparing with the saved file can revert one change; the file itself is never written.
- 27 languages (new: Java, Go, Rust, PHP, Ruby, Bash, TOML, Kotlin, Swift, Dart, Dockerfile, Makefile, Perl) and your own
  languages from a small text file (Language > User-defined languages > New language file).
- Saved macros: Macro > Save the current macro; play once, N times or to the end of the file; Settings > Macros.
- Bookmarks: Ctrl+F2 toggle, F2 / Shift+F2 jump, Ctrl+Shift+F2 clear, Search > Bookmarks lists them.
- HTML encode / decode, SHA-1 / SHA-512; optional VS Code-style Ctrl+D (Settings > Editor > Keys).
- Tabs come back with their bookmarks and horizontal scroll too.

NEW IN 1.1: a cleaner, calmer look matching Hallow Hub - text tabs with the accent underline, a quiet find panel, find /
more / settings on the right (menus that don't fit a narrow window fold into More), slim scroll bars, light and dark.

WHAT IT DOES
- Tabs that come back next time, unsaved ones included (backed up every few seconds to %LOCALAPPDATA%\HallowNotes\backup).
- Highlighting for 27 languages: C#, C / C++, Java, JavaScript / TypeScript, Python, PowerShell, Bash, Batch, Go, Rust, PHP, Ruby,
  SQL, XML / HTML, CSS, JSON, YAML, TOML, INI, Markdown, Lua, Kotlin, Swift, Dart, Dockerfile, Makefile, Perl - plus your own.
- Several carets (Ctrl+click), column selection (Alt+drag), find / replace with regular expressions, find in files (uses Hallow
  Find's index when it covers the folder), compare and merge two files side by side, bookmarks, JSON / XML format, sort lines,
  Base64 / URL / HTML, hashes, saved macros, word completion from your open tabs.
- Opens a 200 MB log in about a second. Encodings: UTF-8, UTF-16 and UTF-32 (with / without BOM), Windows-1252 (detected on
  open) and about 30 more code pages to reopen with or convert to. Printing with a preview.

OPEN TEXT FILES WITH IT (optional, your choice): right-click a .txt file > Open with > Choose another app > Hallow Notes >
"Always". Hallow Notes never changes file associations itself. To undo: Windows Settings > Apps > Default apps.

COMMAND LINE: HallowNotes.exe file.txt:120 (opens at line 120; "-n120 file.txt" works too). HallowNotes.exe --cmd status
prints counts only (no file names, paths or text).

UNINSTALL: Windows Settings > Apps > Hallow Notes > Uninstall (asks whether to keep settings and backups).

Privacy: nothing is sent anywhere. Crash reports stay on this PC and never contain your text or file paths. Updates come from
GitHub (Dom428/hallow-notes) and are only installed when you say so.
Icons: Font Awesome Free (CC BY 4.0) - see FontAwesome-LICENSE.txt.
