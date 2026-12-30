// Hallow Notes - Settings: look, the editor, session and backups, "open text files with Hallow Notes" (a manual step, explained -
// the app never changes file associations), updates and about; v1.2: saved macros, the Ctrl+D choice, user-defined languages.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowNotes
{
    public class SettingsWindow : Window
    {
        readonly MainWindow w; readonly NotesSettings S;
        readonly Dictionary<string, FrameworkElement> pages = new Dictionary<string, FrameworkElement>();
        readonly StackPanel nav = new StackPanel { Margin = new Thickness(10, 14, 10, 10) };
        readonly ContentControl body = new ContentControl();
        string current;
        public SettingsWindow(MainWindow owner)
        {
            w = owner; S = owner.S;
            Title = "Hallow Notes Settings"; Width = 820; Height = 620; MinWidth = 640; MinHeight = 420; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Ui.Prepare(this); SetResourceReference(BackgroundProperty, "Bg");
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(184) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var side = new Border { Child = nav }; side.BorderThickness = new Thickness(0, 0, 1, 0);   // v1.7: a thin line beside the page list
            side.SetResourceReference(Border.BackgroundProperty, "Chrome"); side.SetResourceReference(Border.BorderBrushProperty, "BarLine");
            g.Children.Add(side);
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body, Padding = new Thickness(24, 20, 24, 20) };
            Grid.SetColumn(sv, 1); g.Children.Add(sv);
            Content = g;
            Page("general", "Look", "circle-half-stroke", General);
            Page("editor", "Editor", "code", Editor);
            Page("session", "Tabs and backups", "floppy-disk", Session);
            Page("macros", "Macros", "play", Macros);   // v1.2
            Page("assoc", "Open text files", "file-lines", Assoc);
            Page("about", "About and updates", "circle-info", About);
            Go("general");
        }
        void Page(string id, string title, string icon, Func<FrameworkElement> build)
        {
            // a plain row (the family button template centres its content)
            var b = new Border { Margin = new Thickness(0, 0, 0, 2), Padding = new Thickness(12, 8, 10, 8), Tag = id, CornerRadius = new CornerRadius(9), Cursor = System.Windows.Input.Cursors.Hand, Background = Brushes.Transparent };
            b.Child = Icons.WithText(icon, title, 13, Ui.Res("Text"));
            b.MouseLeftButtonUp += (o, e) => Go(id);
            b.MouseEnter += (o, e) => { if ((string)b.Tag != current) b.SetResourceReference(Border.BackgroundProperty, "HoverBg"); };
            b.MouseLeave += (o, e) => { if ((string)b.Tag != current) b.Background = Brushes.Transparent; };
            nav.Children.Add(b);
            pages[id] = null;
            builders[id] = build;
        }
        readonly Dictionary<string, Func<FrameworkElement>> builders = new Dictionary<string, Func<FrameworkElement>>();
        public void Go(string id)
        {
            if (!builders.ContainsKey(id)) return;
            current = id;
            body.Content = builders[id]();   // rebuilt each time (always shows the current values)
            foreach (Border b in nav.Children.OfType<Border>())
            {
                bool on = (string)b.Tag == id;
                if (on) b.SetResourceReference(Border.BackgroundProperty, "PanelHi"); else b.Background = Brushes.Transparent;
                var tx = ((Panel)b.Child).Children.OfType<TextBlock>().FirstOrDefault(); if (tx != null) tx.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }
        public string CurrentPage { get { return current; } }
        void Changed() { w.ApplySettings(); S.Save(); }

        StackPanel Stack(params UIElement[] kids) { var sp = new StackPanel(); foreach (var k in kids) if (k != null) sp.Children.Add(k); return sp; }
        FrameworkElement Combo(string label, string[] items, int sel, Action<int> changed)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
            var t = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Width = 150, Margin = new Thickness(0, 0, 8, 0), TextWrapping = TextWrapping.Wrap }; t.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            var c = new ComboBox { Width = 200, HorizontalAlignment = HorizontalAlignment.Left };
            c.SetResourceReference(StyleProperty, "Combo");
            foreach (var i in items) c.Items.Add(i);
            c.SelectedIndex = sel; c.SelectionChanged += (o, e) => changed(c.SelectedIndex);
            DockPanel.SetDock(t, Dock.Left); dp.Children.Add(t); dp.Children.Add(c);
            return dp;
        }

        FrameworkElement General()
        {
            var looks = new[] { "Follow Hallow (theme.json)", "Light", "Dark" };
            int li = S.Look == "light" ? 1 : S.Look == "dark" ? 2 : 0;
            return Stack(Ui.Heading("Look"),
                Ui.Card(Stack(
                    Combo("Light or dark", looks, li, i => { S.Look = i == 1 ? "light" : i == 2 ? "dark" : "follow"; S.Save(); w.ApplyLook(true); Go("general"); }),
                    Ui.Switch("Use the Hallow accent colour (from Hallow Toolkit)", S.UseHallowAccent, b => { S.UseHallowAccent = b; S.Save(); w.ApplyLook(true); }),
                    Ui.Small("\"Follow Hallow\" uses the family's mode in %APPDATA%\\Hallow\\theme.json (dark, light or Windows' own), checked every few seconds."))),
                Ui.Card(Stack(Ui.Label("FONT"),
                    Combo("Font", new[] { "Cascadia Mono (or Consolas)", "Consolas", "Courier New", "Lucida Console" }, S.FontFamily == "Consolas" ? 1 : S.FontFamily == "Courier New" ? 2 : S.FontFamily == "Lucida Console" ? 3 : 0,
                        i => { S.FontFamily = i == 1 ? "Consolas" : i == 2 ? "Courier New" : i == 3 ? "Lucida Console" : ""; Changed(); }),
                    Combo("Size", new[] { "10", "11", "12", "13", "14", "15", "16", "18", "20", "24" }, Math.Max(0, Array.IndexOf(new[] { 10, 11, 12, 13, 14, 15, 16, 18, 20, 24 }, (int)S.FontSize)),
                        i => { S.FontSize = new[] { 10, 11, 12, 13, 14, 15, 16, 18, 20, 24 }[i]; Changed(); }),
                    Ui.Small("Ctrl + mouse wheel zooms (Ctrl+0 resets)."))));
        }
        FrameworkElement Editor()
        {
            return Stack(Ui.Heading("Editor"),
                Ui.Card(Stack(Ui.Label("INDENTATION (NEW FILES; EACH TAB CAN CHANGE ITS OWN IN THE STATUS BAR)"),
                    Combo("Tab width", new[] { "2", "4", "8" }, S.TabSize == 2 ? 0 : S.TabSize == 8 ? 2 : 1, i => { S.TabSize = new[] { 2, 4, 8 }[i]; Changed(); }),
                    Ui.Switch("Insert spaces when Tab is pressed", S.InsertSpaces, b => { S.InsertSpaces = b; Changed(); }),
                    Ui.Switch("Detect a file's indentation when it's opened", S.DetectIndent, b => { S.DetectIndent = b; Changed(); }))),
                Ui.Card(Stack(Ui.Label("SHOW"),
                    Ui.Switch("Word wrap (Alt+Z)", S.WordWrap, b => { S.WordWrap = b; Changed(); }),
                    Ui.Switch("Line numbers", S.LineNumbers, b => { S.LineNumbers = b; Changed(); }),
                    Ui.Switch("Highlight the current line", S.HighlightLine, b => { S.HighlightLine = b; Changed(); }),
                    Ui.Switch("Spaces and tabs as dots and arrows", S.ShowWhitespace, b => { S.ShowWhitespace = b; Changed(); }),
                    Ui.Switch("Line endings (CRLF / LF marks)", S.ShowEol, b => { S.ShowEol = b; Changed(); }),
                    Ui.Switch("Minimap", S.Minimap, b => { S.Minimap = b; Changed(); }))),
                Ui.Card(Stack(Ui.Label("KEYS"),
                    Ui.Switch("Ctrl+D selects the next match, like VS Code (Ctrl+Shift+D then duplicates the line)", S.CtrlDNext, b => { S.CtrlDNext = b; Changed(); w.RemakeMenus(); }),
                    Ui.Small("Off: Notepad++'s keys - Ctrl+D duplicates the line and Ctrl+Shift+D selects the next match."))),
                Ui.Card(Stack(Ui.Label("WORD COMPLETION"),
                    Ui.Switch("Suggest words as I type", S.SuggestWords, b => { S.SuggestWords = b; Changed(); }),
                    Ui.Small("After 3 letters, a list of words already in your open tabs (this one first) and the language's keywords. It also looks inside words: gUN finds getUserName. Up / Down to pick, Tab or Enter to use it, Esc to close. Ctrl+Space shows it any time, on or off. It all stays on this PC."))),
                Ui.Card(Stack(Ui.Label("USER-DEFINED LANGUAGES"),
                    Ui.Small(UserLangText()),
                    WithButtons(Ui.Btn("New language", "Make an example language file and open it", () => { w.NewUserLanguage(); Close(); }), Paths.TestMode || Snap.On ? null : Ui.Btn("Languages folder", null, () => { try { Directory.CreateDirectory(Languages.UserDir); Process.Start("explorer.exe", "\"" + Languages.UserDir + "\""); } catch { } })))),
                Ui.Card(Stack(Ui.Label("NEW FILES"),
                    Combo("Line endings", new[] { "Windows (CRLF)", "Unix (LF)" }, S.NewEol == "LF" ? 1 : 0, i => { S.NewEol = i == 1 ? "LF" : "CRLF"; S.Save(); }),
                    Combo("Encoding", new[] { "UTF-8", "UTF-8 with BOM" }, S.NewEncoding == "UTF-8 with BOM" ? 1 : 0, i => { S.NewEncoding = i == 1 ? "UTF-8 with BOM" : "UTF-8"; S.Save(); }))));
        }
        FrameworkElement Session()
        {
            return Stack(Ui.Heading("Tabs and backups"),
                Ui.Card(Stack(
                    Ui.Switch("Reopen my tabs next time, unsaved ones included (like Notepad++)", S.RestoreSession, b => { S.RestoreSession = b; S.Save(); }),
                    Ui.Small("Unsaved text is copied to " + (Snap.On ? @"%LOCALAPPDATA%\HallowNotes\backup" : Paths.Backup) + " every " + S.BackupSeconds + " seconds and when you close Hallow Notes, so closing never asks and never loses anything. A backup is deleted when you save the tab or close it without saving. Turned off, closing asks about each unsaved tab."),
                    Combo("Back up every", new[] { "3 seconds", "7 seconds", "15 seconds", "30 seconds", "60 seconds" }, Math.Max(0, Array.IndexOf(new[] { 3, 7, 15, 30, 60 }, S.BackupSeconds)), i => { S.BackupSeconds = new[] { 3, 7, 15, 30, 60 }[i]; S.Save(); }))),
                Ui.Card(Stack(Ui.Label("RECENT FILES"), Ui.Small(S.Recent.Count + " in the list (File > Recent files)."),
                    WithButton(Ui.Btn("Clear recent", null, () => { S.Recent.Clear(); S.Save(); Go("session"); })))));
        }
        FrameworkElement WithButton(Button b) { b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 8, 0, 0); return b; }
        FrameworkElement WithButtons(params Button[] bs)
        {
            var sp = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (var b in bs) if (b != null) { b.Margin = new Thickness(0, 0, 8, 0); sp.Children.Add(b); }
            return sp;
        }
        string UserLangText()
        {
            var user = Languages.All.Where(l => l.User).ToList();
            var where = Snap.On ? @"%APPDATA%\HallowNotes\languages" : Languages.UserDir;
            return (user.Count == 0 ? "None yet. " : user.Count + (user.Count == 1 ? " loaded: " : " loaded: ") + string.Join(", ", user.Select(l => l.Name)) + ". ") +
                "Any language Hallow Notes doesn't know can be added as a small text file (name, extensions, keywords, comment and string marks) in " + where + "." +
                (Languages.UserErrors.Count > 0 ? " Couldn't read: " + string.Join("; ", Languages.UserErrors.Take(3)) : "");
        }

        // v1.2: saved macros - rename in place, play, delete (asks first)
        FrameworkElement Macros()
        {
            var list = new StackPanel();
            if (S.Macros.Count == 0)
                list.Children.Add(Ui.Small("No saved macros yet. Record one with Ctrl+Shift+R (type and use editing keys, Ctrl+Shift+R again to stop), then Macro > Save the current macro."));
            foreach (var m in S.Macros.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList())
            {
                var mm = m;
                var row = new DockPanel { Margin = new Thickness(0, 4, 0, 8) };
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
                var play = Ui.Ghost("Play", "Play it once in the open tab", () => { w.PlaySaved(mm, 1); w.Activate(); }, true);
                var del = Ui.Ghost("Delete", "Delete this macro", () =>
                {
                    if (!Snap.On && MessageBox.Show(this, "Delete the macro \"" + mm.Name + "\"?\n\nThis can't be undone.", "Hallow Notes", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                    w.DeleteMacro(mm); Go("macros");
                }, true);
                buttons.Children.Add(play); buttons.Children.Add(del);
                DockPanel.SetDock(buttons, Dock.Right); row.Children.Add(buttons);
                var name = new TextBox { Text = mm.Name, FontWeight = FontWeights.SemiBold, FontSize = 13, MinWidth = 120, MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-7, 0, 0, 0), ToolTip = "Click to rename (Enter keeps it)" };
                name.SetResourceReference(StyleProperty, "InlineField");
                Action commit = () => { if (!w.RenameMacro(mm, name.Text)) name.Text = mm.Name; };
                name.LostKeyboardFocus += (o, e) => commit();
                name.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) { commit(); e.Handled = true; } };
                var info = Ui.Small(mm.Steps.Count + (mm.Steps.Count == 1 ? " step" : " steps") + "  ·  " + Macro.Describe(mm, 6));
                info.TextTrimming = TextTrimming.CharacterEllipsis; info.TextWrapping = TextWrapping.NoWrap; info.Margin = new Thickness(0, 0, 8, 0);
                row.Children.Add(Stack(name, info));
                list.Children.Add(row);
            }
            return Stack(Ui.Heading("Macros"),
                Ui.Card(Stack(Ui.Label("SAVED MACROS"), list)),
                Ui.Card(Stack(Ui.Label("PLAYING"),
                    Ui.Small("Macro menu: each saved macro plays once, a number of times, or until the end of the file, in the open tab. \"Make it the current macro\" puts it on Ctrl+Shift+P. Macros record typing and editing keys (not menu commands or find / replace) and are kept in settings.json on this PC."))));
        }
        FrameworkElement Assoc()
        {
            var steps = "1.  Right-click a .txt file (or .log, .md, .json...) in File Explorer and choose Open with > Choose another app.\n" +
                        "2.  Pick Hallow Notes (or \"Choose an app on your PC\" and go to " + @"%LOCALAPPDATA%\Programs\Hallow Notes\HallowNotes.exe" + ").\n" +
                        "3.  Tick \"Always use this app\" and click OK. Repeat for each kind of file you want.\n\n" +
                        "To undo it: Windows Settings > Apps > Default apps > Hallow Notes (or the file type), and pick another app.";
            return Stack(Ui.Heading("Open text files with Hallow Notes"),
                Ui.Card(Stack(Ui.Small("Hallow Notes never changes which app opens your files - Windows keeps that choice, and only you make it. It's two clicks per file type:"),
                    new TextBlock { Text = steps, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 4), Foreground = Ui.Res("Text"), LineHeight = 20 })),
                Ui.Card(Stack(Ui.Label("FROM OTHER APPS AND SCRIPTS"), Ui.Small("HallowNotes.exe file.txt:120 opens the file at line 120 (\"-n120 file.txt\" works too, like Notepad++); if Hallow Notes is already open, the file opens there as a new tab. Hallow apps use the family link: HallowNotes.exe --cmd \"open file.txt:120\"."))));
        }
        FrameworkElement About()
        {
            var crash = Crash.Files();
            return Stack(Ui.Heading("About Hallow Notes"),
                Ui.Card(Stack(new TextBlock { Text = "Hallow Notes " + Program.Version, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("Text") },
                    Ui.Small("A fast text and code editor for Windows 11, part of the Hallow family. Its own editor control (a piece table, drawn line by line) - no third-party libraries."),
                    Ui.Small("Icons: Font Awesome Free (CC BY 4.0)."))),
                Ui.Card(Stack(Ui.Label("UPDATES"),
                    Ui.Small(w.UpdateText ?? ("Checks GitHub (Dom428/hallow-notes) about once a day when this is on; it always asks before installing.")),
                    Ui.Switch("Check for updates automatically", S.CheckUpdates, b => { S.CheckUpdates = b; S.Save(); }),
                    WithButton(w.HasUpdate ? Ui.Btn("Update now", null, () => w.InstallUpdate()) : Ui.Btn("Check for updates", null, () => { w.CheckForUpdate(true); Go("about"); })))),
                Ui.Card(Stack(Ui.Label("CRASH REPORTS"),
                    Ui.Small(crash.Count == 0 ? "None - Hallow Notes hasn't crashed." : crash.Count + " saved on this PC (newest " + crash[0].LastWriteTime.ToString("d MMM yyyy HH:mm") + "). They hold what broke, never your text or file paths, and are never sent anywhere."),
                    WithButton(Ui.Btn("Crash reports", null, () => { if (!Snap.On && !Paths.TestMode) try { Directory.CreateDirectory(Crash.Dir); Process.Start("explorer.exe", "\"" + Crash.Dir + "\""); } catch { } })))));
        }
    }
}
