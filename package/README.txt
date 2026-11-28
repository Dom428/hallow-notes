Hallow Notes 1.1 - a fast text and code editor for Windows 11 (part of the Hallow family)

INSTALL: double-click INSTALL.bat. It copies Hallow Notes to %LOCALAPPDATA%\Programs\Hallow Notes (no admin), adds Start menu and
Desktop shortcuts and a Windows Settings > Apps entry. Nothing else on your PC is changed.

NEW IN 1.1: a cleaner, calmer look matching Hallow Hub - text tabs with the accent underline, a quiet find panel, find /
more / settings on the right (menus that don't fit a narrow window fold into More), slim scroll bars, light and dark.

WHAT IT DOES
- Tabs that come back next time, unsaved ones included (backed up every few seconds to %LOCALAPPDATA%\HallowNotes\backup).
- Highlighting for C#, JavaScript / TypeScript, JSON, XML / HTML, CSS, Python, PowerShell, Batch, SQL, Markdown, INI, YAML, Lua, C / C++.
- Several carets (Ctrl+click), column selection (Alt+drag), find / replace with regular expressions, find in files (uses Hallow
  Find's index when it covers the folder), compare two files side by side, JSON / XML format, sort lines, Base64, hashes, macros.
- Opens a 200 MB log in about a second. Encodings: UTF-8 (with / without BOM), UTF-16 LE / BE, Windows-1252, detected on open.

OPEN TEXT FILES WITH IT (optional, your choice): right-click a .txt file > Open with > Choose another app > Hallow Notes >
"Always". Hallow Notes never changes file associations itself. To undo: Windows Settings > Apps > Default apps.

COMMAND LINE: HallowNotes.exe file.txt:120 (opens at line 120; "-n120 file.txt" works too). HallowNotes.exe --cmd status
prints counts only (no file names, paths or text).

UNINSTALL: Windows Settings > Apps > Hallow Notes > Uninstall (asks whether to keep settings and backups).

Privacy: nothing is sent anywhere. Crash reports stay on this PC and never contain your text or file paths. Updates come from
GitHub (Dom428/hallow-notes) and are only installed when you say so.
Icons: Font Awesome Free (CC BY 4.0) - see FontAwesome-LICENSE.txt.
