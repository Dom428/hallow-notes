// Hallow Notes - the window: menu, tabs (dirty dot, middle-click to close), one editor or two (split view: the same document in two
// panes), the find / replace / find-in-files panel, results, an info bar (file changed on disk, hashes, errors) and the status bar.
// Unsaved tabs are backed up every few seconds and the session is restored at the next start, like Notepad++.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowNotes
{
    public class Tab
    {
        public Document Doc; public ViewState S1, S2; public DiffView Diff;
        public Border Header, Dot, Under; public TextBlock Title; public Button Close;
        public bool AskedAboutDisk;
        public Action DirtyHandler;   // v1.5: the window it's in listens to its document (moved when the tab moves)
        public string Name { get { return Diff != null ? "Compare: " + Path.GetFileName(Diff.LeftName) + " / " + Path.GetFileName(Diff.RightName) : Doc.Name; } }
    }

    public partial class MainWindow : Window
    {
        public static MainWindow Current;
        public static bool ExitOnQuit = true;   // tests: Quit saves everything but leaves the test run going
        public readonly NotesSettings S;
        public readonly bool SnapMode;
        public readonly List<Tab> Tabs = new List<Tab>();
        public Tab Active;
        public readonly EditorHost Ed1 = new EditorHost(), Ed2 = new EditorHost();
        EditorHost focusedHost;
        readonly Grid editorArea = new Grid();
        readonly ContentControl diffHost = new ContentControl();
        public bool Split { get; private set; }
        readonly StackPanel tabStrip = new StackPanel { Orientation = Orientation.Horizontal };
        readonly ScrollViewer tabScroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        readonly Border infoBar = new Border { Visibility = Visibility.Collapsed };
        readonly TextBlock infoText = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        readonly StackPanel infoButtons = new StackPanel { Orientation = Orientation.Horizontal };
        FrameworkElement infoIcon;
        readonly TextBlock stPos = new TextBlock(), stMsg = new TextBlock();
        readonly Button stLang = StatusBtn(), stIndent = StatusBtn(), stEnc = StatusBtn(), stEol = StatusBtn(), stZoom = StatusBtn(), stMode = StatusBtn();
        public readonly Macro Macro;
        // v1.5: a tab dragged out of the window opens in a second window. The main window owns the pipe, the session, the backups and
        // the settings; a second window (Primary set) shares them and its tabs are part of the session. Closing it moves its tabs back.
        public readonly MainWindow Primary;
        public readonly List<MainWindow> Others = new List<MainWindow>();
        public MainWindow Root { get { return Primary ?? this; } }
        public IEnumerable<MainWindow> AllWindows { get { var r = Root; yield return r; foreach (var w in r.Others.ToList()) yield return w; } }
        public IEnumerable<Tab> AllTabs { get { return AllWindows.SelectMany(w => w.Tabs.ToList()).ToList(); } }
        bool closingQuietly;
        readonly Stack<string> closedFiles = new Stack<string>();
        readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        DispatcherTimer backupTimer, watchTimer, lookTimer, statusSoon, msgTimer;
        string lastStatus; bool exiting;
        public bool FindInFilesRunning;
        Menu menu;

        public MainWindow(NotesSettings s, bool snap) : this(s, snap, null) { }
        public MainWindow(NotesSettings s, bool snap, MainWindow primary)
        {
            Primary = primary;
            if (primary == null) Current = this;
            SnapMode = snap; S = primary != null ? primary.S : s ?? new NotesSettings(); S.Fix();
            Macro = primary != null ? primary.Macro : new Macro();
            if (snap || Paths.TestMode) EditorView.Board = new FakeClip();   // tests and snapshots never touch the real clipboard
            Title = "Hallow Notes"; Width = 1180; Height = 760; MinWidth = 560; MinHeight = 360;
            Ui.Prepare(this);
            SetResourceReference(BackgroundProperty, "Bg");
            focusedHost = Ed1;
            Build();
            foreach (var h in new[] { Ed1, Ed2 }) Wire(h);
            ApplySettingsHere();
            AllowDrop = true;
            Drop += OnDrop;
            DragOver += (o, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            PreviewKeyDown += OnPreviewKey;
            Activated += (o, e) => { if (!SnapMode) CheckDisk(); };
            Closing += OnClosing;
        }

        static Button StatusBtn() { var b = new Button { Margin = new Thickness(2, 0, 0, 0), MinHeight = 0 }; b.SetResourceReference(StyleProperty, "Quiet"); b.Focusable = false; return b; }
        static void Res(FrameworkElement e, DependencyProperty p, string key) { e.SetResourceReference(p, key); }

        // ================================================================ layout
        // v1.1 (the Hallow Hub look): one calm chrome surface for the menu and the tabs, no lines between the parts, text tabs
        // with the accent underline, three quiet buttons on the right (find, more, settings); menus that don't fit fold into "More"
        Border topBar, tabBar; Button moreBtn;
        void Build()
        {
            var root = new DockPanel { LastChildFill = true };
            // top bar: the menu, and find / more / settings
            menu = BuildMenu();
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var findBtn = Ui.Ghost("Find", "Find (Ctrl+F)", () => ShowFind("find"), true);
            moreBtn = Ui.Ghost("More", "More", null, true);
            moreBtn.Click += (o, e) => PopMenuBelow(moreBtn, MoreItems());
            var setBtn = Ui.Ghost("Settings", "Settings", () => OpenSettings(null), true);
            foreach (var b in new[] { findBtn, moreBtn, setBtn }) { b.Margin = new Thickness(2, 0, 0, 0); right.Children.Add(b); }
            var top = new DockPanel();
            DockPanel.SetDock(right, Dock.Right); top.Children.Add(right); top.Children.Add(menu);
            topBar = new Border { Padding = new Thickness(6, 4, 8, 0), Child = top };
            Res(topBar, Border.BackgroundProperty, "Chrome");
            menu.SizeChanged += (o, e) => FitMenu();
            DockPanel.SetDock(topBar, Dock.Top); root.Children.Add(topBar);
            // tabs
            tabScroll.Content = tabStrip;
            tabScroll.PreviewMouseWheel += (o, e) => { tabScroll.ScrollToHorizontalOffset(tabScroll.HorizontalOffset - e.Delta); e.Handled = true; };
            var newBtn = Ui.Ghost("New tab", "New tab (Ctrl+N)", () => NewTab(), true); newBtn.Margin = new Thickness(2, 0, 0, 2); newBtn.VerticalAlignment = VerticalAlignment.Center;
            // every tab in a list (when there are more than fit)
            var listBtn = Ui.Ghost("All tabs", "All tabs", null, true); listBtn.Margin = new Thickness(4, 0, 0, 2); listBtn.VerticalAlignment = VerticalAlignment.Center;
            listBtn.Click += (o, e) => PopMenuBelow(listBtn, Tabs.Select(t => { var tt = t; return Item((t.Doc != null && t.Doc.IsDirty && t.Diff == null ? "● " : "") + t.Name, () => Activate(tt), t == Active); }).ToArray());
            var tabRow = new DockPanel();
            DockPanel.SetDock(newBtn, Dock.Right); tabRow.Children.Add(newBtn);
            DockPanel.SetDock(listBtn, Dock.Right); tabRow.Children.Add(listBtn); tabRow.Children.Add(tabScroll);
            tabBar = new Border { Child = tabRow, Padding = new Thickness(8, 2, 8, 0) };
            WireTabDrag();   // v1.5: drag to reorder / out to a new window
            Res(tabBar, Border.BackgroundProperty, "Chrome");
            DockPanel.SetDock(tabBar, Dock.Top); root.Children.Add(tabBar);
            // status bar
            var status = BuildStatus(); DockPanel.SetDock(status, Dock.Bottom); root.Children.Add(status);
            // results (find in files), then the find panel
            var results = BuildResults(); DockPanel.SetDock(results, Dock.Bottom); root.Children.Add(results);
            var find = BuildFind(); DockPanel.SetDock(find, Dock.Bottom); root.Children.Add(find);
            // info bar
            var ig = new DockPanel { Margin = new Thickness(16, 6, 10, 6) };
            infoIcon = Icons.Make("circle-info", 14, Accent.Brush); infoIcon.Margin = new Thickness(0, 0, 10, 0); infoIcon.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(infoIcon, Dock.Left); ig.Children.Add(infoIcon);
            DockPanel.SetDock(infoButtons, Dock.Right); ig.Children.Add(infoButtons);
            ig.Children.Add(infoText);
            infoBar.Child = ig;
            Res(infoBar, Border.BackgroundProperty, "PanelHi"); Res(infoText, TextBlock.ForegroundProperty, "Text");
            DockPanel.SetDock(infoBar, Dock.Top); root.Children.Add(infoBar);
            // editors
            editorArea.ColumnDefinitions.Add(new ColumnDefinition());
            editorArea.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
            editorArea.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
            Grid.SetColumn(Ed1, 0); editorArea.Children.Add(Ed1);
            var splitter = new GridSplitter { Width = 4, HorizontalAlignment = HorizontalAlignment.Stretch, ResizeBehavior = GridResizeBehavior.PreviousAndNext };
            Grid.SetColumn(splitter, 1); editorArea.Children.Add(splitter);
            Grid.SetColumn(Ed2, 2); editorArea.Children.Add(Ed2); Ed2.Visibility = Visibility.Collapsed;
            Grid.SetColumnSpan(diffHost, 3); diffHost.Visibility = Visibility.Collapsed; editorArea.Children.Add(diffHost);
            root.Children.Add(editorArea);
            Content = root;
        }

        Border BuildStatus()
        {
            var dp = new DockPanel { Margin = new Thickness(10, 2, 8, 2), MinHeight = 24 };
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var b in new[] { stMode, stZoom, stIndent, stEol, stEnc, stLang }) right.Children.Insert(0, b);
            DockPanel.SetDock(right, Dock.Right); dp.Children.Add(right);
            stPos.VerticalAlignment = VerticalAlignment.Center; stPos.FontSize = 11.5; stPos.Margin = new Thickness(6, 0, 16, 0); Res(stPos, TextBlock.ForegroundProperty, "Muted");
            stMsg.VerticalAlignment = VerticalAlignment.Center; stMsg.FontSize = 11.5; stMsg.TextTrimming = TextTrimming.CharacterEllipsis; Res(stMsg, TextBlock.ForegroundProperty, "Muted");
            DockPanel.SetDock(stPos, Dock.Left); dp.Children.Add(stPos); dp.Children.Add(stMsg);
            stLang.Click += (o, e) => PopMenu(stLang, Languages.All.Select(l => Item(l.Name, () => SetLanguage(l), Active != null && Active.Doc.Lang == l)).ToArray());
            stIndent.Click += (o, e) => PopMenu(stIndent, IndentItems());
            stEnc.Click += (o, e) => PopMenu(stEnc, EncodingItems());
            stEol.Click += (o, e) => PopMenu(stEol, Item("Convert to Windows (CRLF)", () => ConvertEol(Eol.CRLF), Active != null && Active.Doc.Eol == Eol.CRLF), Item("Convert to Unix (LF)", () => ConvertEol(Eol.LF), Active != null && Active.Doc.Eol == Eol.LF), Item("Convert to old Mac (CR)", () => ConvertEol(Eol.CR), Active != null && Active.Doc.Eol == Eol.CR));
            stZoom.Click += (o, e) => SetZoom(1.0);
            stMode.Click += (o, e) => { var v = ActiveView; v.Overwrite = !v.Overwrite; UpdateStatus(); };
            var b2 = new Border { Child = dp };
            Res(b2, Border.BackgroundProperty, "Chrome");
            return b2;
        }
        void PopMenuBelow(FrameworkElement at, params MenuItem[] items) { PopMenu(at, PlacementMode.Bottom, items); }
        void PopMenu(FrameworkElement at, params MenuItem[] items) { PopMenu(at, PlacementMode.Top, items); }
        void PopMenu(FrameworkElement at, PlacementMode where, MenuItem[] items)
        {
            var cm = new ContextMenu { PlacementTarget = at, Placement = where };
            foreach (var i in items) { if (i == null) cm.Items.Add(new Separator()); else cm.Items.Add(i); }
            cm.IsOpen = true;
        }
        public static MenuItem Item(string header, Action a, bool check = false, string gesture = null)
        {
            var m = new MenuItem { Header = header, IsChecked = check, InputGestureText = gesture ?? "" };
            if (a != null) m.Click += (o, e) => a();
            return m;
        }

        void Wire(EditorHost h)
        {
            var v = h.View;
            v.CaretMoved += () => { if (h == focusedHost || !Split) UpdateStatus(); };
            v.GotKeyboardFocus += (o, e) => { focusedHost = h; UpdateStatus(); };
            v.ZoomRequested += () => SetZoom(S.Zoom + v.ZoomDelta * 0.1);
            v.ContextMenu = new ContextMenu();
            v.MenuRequested += e => BuildEditorMenu(v);
            v.ShowFolds = S.Folding;
        }
        void BuildEditorMenu(EditorView v)
        {
            var cm = v.ContextMenu; cm.Items.Clear();
            foreach (var m in new[] { Item("Cut", v.Cut, false, "Ctrl+X"), Item("Copy", v.Copy, false, "Ctrl+C"), Item("Paste", v.Paste, false, "Ctrl+V"), null, Item("Select all", v.SelectAll, false, "Ctrl+A"),
                Item("Toggle comment", v.ToggleComment, false, "Ctrl+Q"), Item("UPPER CASE", () => v.TransformSelections(s => s.ToUpperInvariant()), false, "Ctrl+Shift+U"), Item("lower case", () => v.TransformSelections(s => s.ToLowerInvariant()), false, "Ctrl+U") })
            { if (m == null) cm.Items.Add(new Separator()); else cm.Items.Add(m); }
            // v1.5: folding, when this file folds
            if (v.FoldOn)
            {
                cm.Items.Add(new Separator());
                if (v.Document.Folds.IsFolded(v.CaretLine)) cm.Items.Add(Item("Unfold this", () => FoldCmd(v, "unfold"), false, "Ctrl+Alt+Shift+F"));
                else cm.Items.Add(Item("Fold the block around the caret", () => FoldCmd(v, "fold"), false, "Ctrl+Alt+F"));
                cm.Items.Add(Item("Fold all", () => FoldCmd(v, "all"), false, "Alt+0"));
                cm.Items.Add(Item("Unfold all", () => FoldCmd(v, "none"), false, "Alt+Shift+0"));
            }
        }

        public EditorView ActiveView { get { return (Split && focusedHost == Ed2 ? Ed2 : Ed1).View; } }
        IEnumerable<EditorView> Views { get { yield return Ed1.View; if (Split) yield return Ed2.View; } }

        // ================================================================ start / tabs
        public void Start(List<string> files)
        {
            Family.Serve("Notes", Command);
            Languages.LoadUser(Languages.UserDir);   // v1.2: before the session, so tabs keep a user language
            RestoreWindow();
            if (S.RestoreSession) RestoreSession();
            foreach (var f in files) OpenArg(f);
            if (Tabs.Count == 0) NewTab();
            if (Languages.UserErrors.Count > 0) ShowInfo("triangle-exclamation", "A user language file couldn't be read: " + Crash.NoPaths(Languages.UserErrors[0]), null);
            Show();
            foreach (var o in Others.ToList()) o.ShowSecond();   // v1.5: a second window from the session
            backupTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(S.BackupSeconds) }; backupTimer.Tick += (o, e) => BackupNow(false); backupTimer.Start();
            watchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; watchTimer.Tick += (o, e) => { if (IsActive) CheckDisk(); }; watchTimer.Start();
            lookTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; lookTimer.Tick += (o, e) => ApplyLook(false); lookTimer.Start();
            WriteStatus(true);
            ShowCrashNote();
            if (S.CheckUpdates && !Paths.TestMode) { DateTime last; if (!DateTime.TryParse(S.LastUpdateCheck, out last) || (DateTime.Now - last).TotalHours > 20) CheckForUpdate(false); }
            ActiveView.Focus();
        }
        void RestoreWindow()
        {
            var sess = SessionData.Load(); if (sess == null) return;
            Width = Math.Max(MinWidth, sess.Width); Height = Math.Max(MinHeight, sess.Height);
            if (!double.IsNaN(sess.Left) && !double.IsNaN(sess.Top))
            {
                var vs = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
                if (vs.Contains(new Point(sess.Left + 60, sess.Top + 20))) { WindowStartupLocation = WindowStartupLocation.Manual; Left = sess.Left; Top = sess.Top; }
            }
            if (sess.Maximized) WindowState = System.Windows.WindowState.Maximized;
        }

        public Tab NewTab()
        {
            var d = new Document { Untitled = NextUntitled(), Eol = Encodings.ParseEol(S.NewEol, Eol.CRLF), Encoding = Encodings.Parse(S.NewEncoding, Enc.Utf8), TabSize = S.TabSize, InsertSpaces = S.InsertSpaces };
            return AddTab(d, true);
        }
        int NextUntitled() { int n = 1; var all = AllTabs; while (all.Any(t => t.Doc != null && t.Doc.FilePath == null && t.Doc.Untitled == n)) n++; return n; }

        public Tab AddTab(Document d, bool activate)
        {
            // an empty, unchanged "new 1" is replaced by the first file opened
            if (d.FilePath != null && Tabs.Count == 1 && Tabs[0].Doc != null && Tabs[0].Doc.FilePath == null && !Tabs[0].Doc.IsDirty && Tabs[0].Doc.Text.Length == 0 && Tabs[0].Diff == null)
                CloseTab(Tabs[0], false);
            var t = new Tab { Doc = d };
            MakeHeader(t);
            Tabs.Add(t); tabStrip.Children.Add(t.Header);
            WireTab(t);
            if (activate) Activate(t);
            WriteStatus(false);
            return t;
        }
        // the window the tab is in follows its document's unsaved state (v1.5: moved to the other window with the tab)
        void WireTab(Tab t)
        {
            if (t.Doc == null || t.Diff != null) return;
            t.DirtyHandler = () => { UpdateHeader(t); if (t == Active) UpdateTitle(); WriteStatus(false); };
            t.Doc.DirtyChanged += t.DirtyHandler;
        }
        void UnwireTab(Tab t) { if (t.Doc != null && t.DirtyHandler != null) t.Doc.DirtyChanged -= t.DirtyHandler; t.DirtyHandler = null; }
        void MakeHeader(Tab t)
        {
            // v1.1: a text tab - the name, a dot while unsaved, the close button on the open tab and under the mouse, the accent underline
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 6, 0) };
            var dot = new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(3.5), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            if (t.Diff != null)
            {
                var ic = Icons.Make("arrow-right-arrow-left", 12, null); ic.Margin = new Thickness(0, 0, 8, 0); ic.VerticalAlignment = VerticalAlignment.Center;
                ((System.Windows.Shapes.Path)ic).SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Muted");
                sp.Children.Add(ic);
            }
            var title = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5, MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis };
            var close = new Button { Content = "x", Tag = "icon", Margin = new Thickness(6, 0, 0, 0), Width = 22, Height = 22, Padding = new Thickness(6), ToolTip = "Close (Ctrl+W)", Focusable = false };
            close.SetResourceReference(StyleProperty, "Ghost");
            close.Click += (o, e) => { CloseTab(t, true); e.Handled = true; };
            sp.Children.Insert(0, dot); sp.Children.Add(title); sp.Children.Add(close);
            var under = new Border { Height = 2, CornerRadius = new CornerRadius(1), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10, 0, 10, 0), Background = Brushes.Transparent };
            var g = new Grid(); g.Children.Add(sp); g.Children.Add(under);
            var b = new Border { Child = g, Height = 34, Margin = new Thickness(0, 0, 2, 0), CornerRadius = new CornerRadius(6, 6, 0, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            b.MouseLeftButtonDown += (o, e) => { Activate(t); StartTabDrag(t, e); e.Handled = true; };
            b.MouseUp += (o, e) => { if (e.ChangedButton == MouseButton.Middle) { CloseTab(t, true); e.Handled = true; } };
            b.MouseEnter += (o, e) => UpdateHeader(t);
            b.MouseLeave += (o, e) => UpdateHeader(t);
            b.ContextMenu = new ContextMenu();
            b.ContextMenuOpening += (o, e) => TabMenu(t, b.ContextMenu);
            t.Header = b; t.Title = title; t.Dot = dot; t.Close = close; t.Under = under;
            UpdateHeader(t);
        }
        public void TabMenu(Tab t, ContextMenu cm)
        {
            cm.Items.Clear();
            cm.Items.Add(Item("Close", () => CloseTab(t, true), false, "Ctrl+W"));
            cm.Items.Add(Item("Close others", () => { foreach (var x in Tabs.Where(x => x != t).ToList()) if (!CloseTab(x, true)) break; }));
            cm.Items.Add(Item("Close tabs to the right", () => { foreach (var x in Tabs.Skip(Tabs.IndexOf(t) + 1).ToList()) if (!CloseTab(x, true)) break; }));
            if (t.Doc != null && t.Doc.FilePath != null)
            {
                cm.Items.Add(new Separator());
                cm.Items.Add(Item("Copy path", () => EditorView.Board.SetText(t.Doc.FilePath)));
                cm.Items.Add(Item("Copy file name", () => EditorView.Board.SetText(Path.GetFileName(t.Doc.FilePath))));
                cm.Items.Add(Item("Show in folder", () => { if (!SnapMode && !Paths.TestMode) try { Process.Start("explorer.exe", "/select,\"" + t.Doc.FilePath + "\""); } catch { } }));
            }
            if (Active != null && Active != t && t.Doc != null && Active.Doc != null && t.Diff == null && Active.Diff == null)
            { cm.Items.Add(new Separator()); cm.Items.Add(Item("Compare with " + Active.Doc.Name, () => Compare(Active, t))); }
            // v1.5: the same as dragging the tab out of the window / onto the other window's tabs
            cm.Items.Add(new Separator());
            var nw = Item("Move to a new window", () => TearOff(t, null)); nw.IsEnabled = Tabs.Count > 1; cm.Items.Add(nw);
            foreach (var w in AllWindows.Where(x => x != this)) { var ww = w; cm.Items.Add(Item(ww == Root ? "Move to the main window" : "Move to the other window", () => MoveTab(t, ww, ww.Tabs.Count))); }
        }
        void UpdateHeader(Tab t)
        {
            bool act = t == Active;
            t.Title.Text = t.Name;
            t.Header.ToolTip = t.Doc != null && t.Doc.FilePath != null ? t.Doc.FilePath : t.Name;
            t.Dot.Visibility = t.Doc != null && t.Doc.IsDirty && t.Diff == null ? Visibility.Visible : Visibility.Collapsed;
            bool hover = t.Header.IsMouseOver;
            t.Close.Visibility = act || hover ? Visibility.Visible : Visibility.Hidden;   // hidden keeps the tab's width
            if (act) { t.Header.Background = Brushes.Transparent; t.Under.SetResourceReference(Border.BackgroundProperty, "AccentText"); t.Title.SetResourceReference(TextBlock.ForegroundProperty, "Text"); t.Dot.SetResourceReference(Border.BackgroundProperty, "Text"); t.Title.FontWeight = FontWeights.SemiBold; }
            else
            {
                if (hover) t.Header.SetResourceReference(Border.BackgroundProperty, "HoverBg"); else t.Header.Background = Brushes.Transparent;
                t.Under.Background = Brushes.Transparent; t.Title.SetResourceReference(TextBlock.ForegroundProperty, hover ? "Text" : "Muted"); t.Dot.SetResourceReference(Border.BackgroundProperty, "Muted"); t.Title.FontWeight = FontWeights.Normal;
            }
        }

        public void Activate(Tab t)
        {
            if (t == null) return;
            if (Active != null && Active != t && Active.Diff == null) { Active.S1 = Ed1.View.SaveState(); Active.S2 = Ed2.View.SaveState(); }
            var old = Active; Active = t;
            if (old != null) UpdateHeader(old);
            UpdateHeader(t);
            if (t.Diff != null)
            {
                t.Diff.RefreshIfChanged();   // v1.2: the compared tabs may have been edited meanwhile
                diffHost.Content = t.Diff; diffHost.Visibility = Visibility.Visible; Ed1.Visibility = Visibility.Collapsed; Ed2.Visibility = Visibility.Collapsed;
            }
            else
            {
                diffHost.Content = null; diffHost.Visibility = Visibility.Collapsed; Ed1.Visibility = Visibility.Visible; Ed2.Visibility = Split ? Visibility.Visible : Visibility.Collapsed;
                Ed1.View.Document = t.Doc; Ed2.View.Document = t.Doc;
                Ed1.View.LoadState(t.S1); Ed2.View.LoadState(t.S2 ?? t.S1);
                foreach (var v in new[] { Ed1.View, Ed2.View }) ApplyView(v);
                if (t.Doc.IsLarge && !t.AskedAboutDisk) ShowInfo("circle-info", t.Doc.Name + " is large (" + Size(t.Doc.Text.Length) + "): highlighting, word wrap and the minimap are off for it.", null);
                else HideInfo();
                if (IsLoaded) ActiveView.Focus();
            }
            t.Header.BringIntoView();
            if (t.Header.ActualWidth == 0)
            {
                // a new tab isn't laid out yet: scroll it into view once it has a size (v1.1: the open tab is never cut off)
                SizeChangedEventHandler once = null;
                once = (o, e) => { t.Header.SizeChanged -= once; if (t == Active) t.Header.BringIntoView(); };
                t.Header.SizeChanged += once;
            }
            UpdateTitle(); UpdateStatus(); ApplyFindHighlight();
            if (!SnapMode && t.Doc != null && t.Doc.FilePath != null && IsLoaded) CheckDisk();
        }
        void UpdateTitle()
        {
            if (Active == null) { Title = "Hallow Notes"; return; }
            Title = (Active.Doc != null && Active.Doc.IsDirty && Active.Diff == null ? "* " : "") + Active.Name + " - Hallow Notes";
        }

        // closing with unsaved changes asks; false = cancelled
        public bool CloseTab(Tab t, bool ask)
        {
            if (t.Diff == null && t.Doc.IsDirty && ask)
            {
                var r = MessageBox.Show(this, "Save changes to " + t.Doc.Name + "?", "Hallow Notes", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (r == MessageBoxResult.Cancel) return false;
                if (r == MessageBoxResult.Yes && !Save(t, false)) return false;
            }
            int i = Tabs.IndexOf(t); if (i < 0) return true;
            if (t.Doc != null && t.Doc.FilePath != null) closedFiles.Push(t.Doc.FilePath);
            DropBackup(t.Doc);
            Tabs.RemoveAt(i); tabStrip.Children.Remove(t.Header); UnwireTab(t);
            if (t == Active)
            {
                Active = null;
                if (Tabs.Count == 0 && !exiting) { if (Primary != null) CloseQuietly(); else NewTab(); }   // v1.5: a second window closes with its last tab
                else if (Tabs.Count > 0) Activate(Tabs[Math.Min(i, Tabs.Count - 1)]);
            }
            SaveSessionSoon(); WriteStatus(false);
            return true;
        }
        public void NextTab(int dir)
        {
            if (Tabs.Count < 2 || Active == null) return;
            int i = (Tabs.IndexOf(Active) + dir + Tabs.Count) % Tabs.Count; Activate(Tabs[i]);
        }

        // ================================================================ files
        public Tab FindTab(string path) { return Tabs.FirstOrDefault(t => t.Doc != null && t.Diff == null && t.Doc.FilePath != null && string.Equals(t.Doc.FilePath, path, StringComparison.OrdinalIgnoreCase)); }
        // "path", "path:line", "path:line:col"
        public string OpenArg(string arg)
        {
            string path; int line, col; Program.ParseFileArg(arg, out path, out line, out col);
            return OpenFile(path, line, col, 0);
        }
        public string OpenFile(string path, int line, int col, int selLen)
        {
            try { path = Path.GetFullPath(path); } catch { return "That isn't a file path."; }
            // v1.5: open in another window already: shown there
            foreach (var w in AllWindows) if (w != this && w.FindTab(path) != null) { w.BringToFront(); return w.OpenFile(path, line, col, selLen); }
            var t = FindTab(path);
            if (t == null)
            {
                if (Directory.Exists(path)) return "That's a folder.";
                if (!File.Exists(path))
                {
                    // like Notepad++: a new file with that name, created when you save
                    var nd = new Document { FilePath = path, Lang = Languages.ForFile(path), Eol = Encodings.ParseEol(S.NewEol, Eol.CRLF), TabSize = S.TabSize, InsertSpaces = S.InsertSpaces };
                    t = AddTab(nd, true); Msg("New file - it's created when you save.");
                }
                else
                {
                    Document d;
                    try { d = Document.Open(path, null); }
                    catch (Exception e) { ShowInfo("triangle-exclamation", "Couldn't open " + Path.GetFileName(path) + ": " + e.Message, null); return e.Message; }
                    if (S.DetectIndent) d.DetectIndent(S.TabSize, S.InsertSpaces); else { d.TabSize = S.TabSize; d.InsertSpaces = S.InsertSpaces; }
                    t = AddTab(d, true);
                    Msg("Opened " + d.Name + " in " + Math.Round(d.LoadMs) + " ms" + (d.Binary ? " - it looks like a binary file (shown as Windows-1252)" : ""));
                }
                S.AddRecent(path); SaveSettingsSoon();
            }
            else Activate(t);
            if (line > 0)
            {
                var v = ActiveView; var tx = t.Doc.Text;
                int ln = Math.Min(tx.LineCount - 1, line - 1); int p = tx.LineStart(ln) + Math.Min(Math.Max(0, col - 1), tx.LineLength(ln));
                if (selLen > 0) v.Select(p, Math.Min(tx.Length, p + selLen)); else v.SetCaret(p);
                v.ShowLine(ln); v.EnsureVisible(v.Caret);
            }
            SaveSessionSoon();
            return null;
        }
        public void OpenDialog()
        {
            if (SnapMode) return;
            var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = "Open", Filter = "All files (*.*)|*.*|Text (*.txt;*.log;*.md)|*.txt;*.log;*.md|Code|*.cs;*.js;*.ts;*.json;*.xml;*.html;*.css;*.py;*.ps1;*.bat;*.cmd;*.sql;*.lua;*.c;*.cpp;*.h;*.yml;*.yaml;*.ini;*.java;*.go;*.rs;*.php;*.rb;*.sh;*.toml;*.kt;*.swift;*.dart;*.pl;*.lang" };
            if (Active != null && Active.Doc != null && Active.Doc.FilePath != null) try { dlg.InitialDirectory = Path.GetDirectoryName(Active.Doc.FilePath); } catch { }
            if (dlg.ShowDialog(this) == true) foreach (var f in dlg.FileNames) OpenFile(f, 0, 0, 0);
        }
        public bool Save(Tab t, bool saveAs)
        {
            if (t == null || t.Diff != null) return false;
            var d = t.Doc; string path = d.FilePath;
            if (saveAs || path == null)
            {
                if (SnapMode) return false;
                var dlg = new Microsoft.Win32.SaveFileDialog { Title = saveAs ? "Save as" : "Save", FileName = d.FilePath != null ? Path.GetFileName(d.FilePath) : d.Name + ".txt", Filter = "All files (*.*)|*.*" };
                if (d.FilePath != null) try { dlg.InitialDirectory = Path.GetDirectoryName(d.FilePath); } catch { }
                if (dlg.ShowDialog(this) != true) return false;
                path = dlg.FileName;
            }
            return SaveTo(t, path);
        }
        public bool SaveTo(Tab t, string path)
        {
            var d = t.Doc;
            if (!Encodings.CanHold(d.Text.Snapshot(), d.Encoding))
            {
                if (SnapMode || MessageBox.Show(this, d.Name + " has characters " + Encodings.Name(d.Encoding) + " can't store - they'd be saved as '?'.\n\nSave as UTF-8 instead?", "Hallow Notes", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes) d.Encoding = Enc.Utf8;
            }
            try { d.Save(path); }
            catch (Exception e) { ShowInfo("triangle-exclamation", "Couldn't save " + Path.GetFileName(path) + ": " + Crash.NoPaths(e.Message), null); return false; }
            DropBackup(d); t.AskedAboutDisk = false;
            UpdateHeader(t); UpdateTitle(); UpdateStatus(); S.AddRecent(d.FilePath); SaveSettingsSoon(); SaveSessionSoon();
            Msg("Saved " + d.Name);
            // v1.2: a language file saved in the languages folder is used right away
            if (d.FilePath.EndsWith(".lang", StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetDirectoryName(d.FilePath).TrimEnd('\\'), Path.GetFullPath(Languages.UserDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                ReloadUserLanguages();
            return true;
        }
        public void SaveAll() { foreach (var t in Tabs.ToList()) if (t.Diff == null && t.Doc.IsDirty) { Activate(t); if (!Save(t, false)) break; } }
        void OnDrop(object o, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[]; if (files == null) return;
            foreach (var f in files) if (File.Exists(f)) OpenFile(f, 0, 0, 0);
            Activate(); e.Handled = true;
        }
        public void ReopenClosed() { while (closedFiles.Count > 0) { var p = closedFiles.Pop(); if (File.Exists(p)) { OpenFile(p, 0, 0, 0); return; } } }

        // ---- the file changed on disk (checked every 2 s while the window is active, and when it's activated)
        void CheckDisk()
        {
            var t = Active; if (t == null || t.Diff != null || t.Doc.FilePath == null || t.AskedAboutDisk) return;
            var d = t.Doc;
            if (d.MissingOnDisk())
            {
                if (d.DiskSize == 0 && d.DiskTime == default(DateTime)) return;   // never saved yet
                t.AskedAboutDisk = true;
                ShowInfo("triangle-exclamation", d.Name + " was deleted or moved on disk. Your text is still here.",
                    new KeyValuePair<string, Action>("Keep it open", () => { d.MarkDirty(); HideInfo(); }), new KeyValuePair<string, Action>("Close", () => { HideInfo(); CloseTab(t, false); }));
                return;
            }
            if (!d.ChangedOnDisk()) return;
            t.AskedAboutDisk = true;
            ShowInfo("arrows-rotate", d.Name + " changed on disk." + (d.IsDirty ? " You have unsaved changes - reloading drops them." : " Reload it?"),
                new KeyValuePair<string, Action>("Reload", () => ReloadTab(t, null)),
                new KeyValuePair<string, Action>("Keep mine", () => { d.Stamp(); t.AskedAboutDisk = false; d.MarkDirty(); HideInfo(); }));
        }
        public void ReloadTab(Tab t, Enc? force)
        {
            if (t == null || t.Diff != null || t.Doc.FilePath == null) return;
            var v = ActiveView; int caret = v.Caret, top = v.TopLine;
            try { t.Doc.Reload(force); }
            catch (Exception e) { ShowInfo("triangle-exclamation", "Couldn't reload: " + Crash.NoPaths(e.Message), null); return; }
            t.AskedAboutDisk = false; DropBackup(t.Doc); HideInfo();
            foreach (var x in Views) { x.SetCaret(Math.Min(caret, t.Doc.Text.Length)); x.ScrollToLine(top, 0); }
            UpdateHeader(t); UpdateStatus(); Msg("Reloaded " + t.Doc.Name);
        }

        // ================================================================ info bar, status
        public void ShowInfo(string icon, string text, params KeyValuePair<string, Action>[] buttons)
        {
            infoText.Text = text;
            var ip = infoIcon as System.Windows.Shapes.Path; if (ip != null) { ip.Data = Icons.Get(icon ?? "circle-info"); ip.Fill = Accent.Brush; }
            infoButtons.Children.Clear();
            if (buttons != null) foreach (var b in buttons) { var a = b.Value; var btn = Ui.Btn(b.Key, null, () => a()); btn.Margin = new Thickness(6, 0, 0, 0); infoButtons.Children.Add(btn); }
            var x = Ui.Ghost("Close", "Close", HideInfo, true); x.Margin = new Thickness(6, 0, 0, 0); infoButtons.Children.Add(x);
            infoBar.Visibility = Visibility.Visible;
        }
        public string InfoText { get { return infoBar.Visibility == Visibility.Visible ? infoText.Text : null; } }
        public string EncodingText { get { return stEnc.Content as string; } }   // v1.4 (tests)
        public void HideInfo() { infoBar.Visibility = Visibility.Collapsed; }
        public void Msg(string s)
        {
            stMsg.Text = s;
            if (msgTimer == null) { msgTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; msgTimer.Tick += (o, e) => { msgTimer.Stop(); stMsg.Text = ""; }; }
            msgTimer.Stop(); msgTimer.Start();
        }
        public static string Size(long chars) { return chars >= 1 << 20 ? (chars / 1048576.0).ToString("0.#") + " MB" : chars >= 1024 ? (chars / 1024.0).ToString("0.#") + " KB" : chars + " B"; }
        public void UpdateStatus()
        {
            var t = Active; if (t == null) return;
            if (t.Diff != null)
            {
                stPos.Text = t.Diff.Summary.Text;
                foreach (var b in new[] { stLang, stIndent, stEnc, stEol, stMode }) b.Visibility = Visibility.Collapsed;
                return;
            }
            foreach (var b in new[] { stLang, stIndent, stEnc, stEol, stMode }) b.Visibility = Visibility.Visible;
            var v = ActiveView; var d = t.Doc;
            int ln = v.CaretLine; int col = v.ColumnCells(v.Caret) + 1;
            var sb = new StringBuilder();
            sb.Append("Ln ").Append((ln + 1).ToString("N0")).Append(", Col ").Append(col);
            int selChars = v.Sels.Sum(s => s.End - s.Start);
            if (selChars > 0) sb.Append("   Sel ").Append(selChars.ToString("N0"));
            if (v.Sels.Count > 1) sb.Append("   ").Append(v.Sels.Count).Append(" carets");
            sb.Append("   ").Append(d.Text.LineCount.ToString("N0")).Append(" lines");
            if (Macro.Recording) sb.Append("   ● Recording macro");
            stPos.Text = sb.ToString();
            stLang.Content = d.Lang != null ? d.Lang.Name : "Plain text";
            stIndent.Content = (d.InsertSpaces ? "Spaces: " : "Tab size: ") + d.TabSize;
            stEnc.Content = Encodings.Name(d.Encoding);
            stEol.Content = Encodings.EolName(d.Eol);
            stZoom.Content = Math.Round(S.Zoom * 100) + "%";
            stMode.Content = v.Overwrite ? "OVR" : "INS";
        }

        // ================================================================ settings, look, zoom
        // v1.5: the settings are shared, so every window takes them
        public void ApplySettings() { foreach (var w in AllWindows) w.ApplySettingsHere(); }
        void ApplySettingsHere()
        {
            EditorView.CtrlDNext = S.CtrlDNext;
            EditorView.SuggestWords = S.SuggestWords;
            foreach (var h in new[] { Ed1, Ed2 }) { ApplyView(h.View); }
            UpdateStatus();
        }
        public List<Document> OpenDocs() { return AllTabs.Where(t => t.Diff == null && t.Doc != null).Select(t => t.Doc).ToList(); }
        void ApplyView(EditorView v)
        {
            v.Zoom = S.Zoom; v.SetFont(S.FontFamily, S.FontSize);
            v.OtherDocs = OpenDocs;   // v1.3: word completion looks in every open tab
            v.Wrap = S.WordWrap; v.ShowWs = S.ShowWhitespace; v.ShowEol = S.ShowEol; v.LineNumbers = S.LineNumbers; v.HighlightLine = S.HighlightLine;
            v.ShowFolds = S.Folding;   // v1.5
            bool big = v.Document != null && v.Document.IsLarge;
            foreach (var h in new[] { Ed1, Ed2 }) if (h.View == v) h.MinimapOn = S.Minimap && !big;
            v.Invalidate();
        }
        public void SetZoom(double z)
        {
            S.Zoom = Math.Max(0.5, Math.Min(4, Math.Round(z, 2)));
            foreach (var h in new[] { Ed1, Ed2 }) { h.View.Zoom = S.Zoom; h.View.SetFont(S.FontFamily, S.FontSize); }
            UpdateStatus(); SaveSettingsSoon();
        }
        DispatcherTimer settingsSoon;
        public void SaveSettingsSoon()
        {
            if (SnapMode) return;
            if (Primary != null) { Primary.SaveSettingsSoon(); return; }
            if (settingsSoon == null) { settingsSoon = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; settingsSoon.Tick += (o, e) => { settingsSoon.Stop(); S.Save(); }; }
            settingsSoon.Stop(); settingsSoon.Start();
        }
        public void ApplyLook(bool force)
        {
            var hex = Accent.Pick(S.UseHallowAccent); var light = Look.Resolve(S.Look, Accent.FilePath);
            if (!force && hex == Accent.Hex && light == Look.IsLight) return;
            Accent.Hex = hex; Look.IsLight = light;
            Program.LoadTheme(Application.Current);
            Look.TitleBars();
            foreach (var w in AllWindows) w.LookChanged();
        }
        void LookChanged()
        {
            foreach (var t in Tabs) UpdateHeader(t);
            foreach (var h in new[] { Ed1, Ed2 }) { h.View.Invalidate(); h.Map.InvalidateVisual(); }
            if (Active != null && Active.Diff != null) { Active.Diff.L.Invalidate(); Active.Diff.R.Invalidate(); }
            var ip = infoIcon as System.Windows.Shapes.Path; if (ip != null) ip.Fill = Accent.Brush;
        }

        // ================================================================ session + backups
        static readonly object backupLock = new object();
        public void BackupNow(bool sync)
        {
            if (SnapMode) return;
            if (Primary != null) { Primary.BackupNow(sync); return; }
            foreach (var t in AllTabs)   // v1.5: every window's tabs
            {
                if (t.Diff != null) continue;
                var d = t.Doc;
                if (!d.IsDirty) { DropBackup(d); continue; }
                if (d.Text.Version == d.BackedUpVersion && d.BackupName != null && File.Exists(Path.Combine(Paths.Backup, d.BackupName))) continue;
                if (!sync && d.IsLarge && (DateTime.UtcNow - d.LastBackup).TotalSeconds < 60) continue;   // a huge unsaved file: at most once a minute (and always on exit)
                d.LastBackup = DateTime.UtcNow;
                if (d.BackupName == null) d.BackupName = (d.FilePath != null ? SafeName(Path.GetFileName(d.FilePath)) : "new " + d.Untitled) + "@" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".txt";
                var snap = d.Text.Snapshot(); var file = Path.Combine(Paths.Backup, d.BackupName); int ver = d.Text.Version;
                Action write = () =>
                {
                    lock (backupLock)
                    {
                        try
                        {
                            Paths.CheckWrite(file); Directory.CreateDirectory(Paths.Backup);
                            var tmp = file + ".tmp";
                            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20)) Encodings.Write(snap, f, Enc.Utf8, false);
                            if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
                            ui.BeginInvoke(new Action(() => { if (d.Text.Version == ver) d.BackedUpVersion = ver; }));
                        }
                        catch { }
                    }
                };
                if (sync) { write(); d.BackedUpVersion = ver; } else ThreadPool.QueueUserWorkItem(_ => write());
            }
            SaveSession();
        }
        static string SafeName(string n) { foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_'); return n; }
        void DropBackup(Document d)
        {
            if (d == null || d.BackupName == null) return;
            var f = Path.Combine(Paths.Backup, d.BackupName); d.BackupName = null; d.BackedUpVersion = -1;
            lock (backupLock) { try { if (File.Exists(f) && (!Paths.TestMode || Paths.InTestDir(f))) File.Delete(f); } catch { } }
        }
        DispatcherTimer sessionSoon;
        public void SaveSessionSoon()
        {
            if (SnapMode) return;
            if (Primary != null) { Primary.SaveSessionSoon(); return; }
            if (sessionSoon == null) { sessionSoon = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; sessionSoon.Tick += (o, e) => { sessionSoon.Stop(); SaveSession(); }; }
            sessionSoon.Stop(); sessionSoon.Start();
        }
        void KeepActiveState() { if (Active != null && Active.Diff == null) { Active.S1 = Ed1.View.SaveState(); Active.S2 = Ed2.View.SaveState(); } }
        Rect Bounds() { return WindowState == System.Windows.WindowState.Normal ? new Rect(Left, Top, ActualWidth > 0 ? ActualWidth : Width, ActualHeight > 0 ? ActualHeight : Height) : RestoreBounds; }
        public SessionData SessionNow()
        {
            if (Primary != null) return Primary.SessionNow();
            foreach (var w in AllWindows) w.KeepActiveState();
            var sd = new SessionData { Split = Split };
            var rb = Bounds();
            if (!rb.IsEmpty && rb.Width > 0) { sd.Left = rb.Left; sd.Top = rb.Top; sd.Width = rb.Width; sd.Height = rb.Height; }
            sd.Maximized = WindowState == System.Windows.WindowState.Maximized;
            // v1.5: a second window's tabs are in the session too (Window = 1), and it comes back where it was
            var other = Others.FirstOrDefault();
            if (other != null) { var ob = other.Bounds(); if (!ob.IsEmpty && ob.Width > 0) sd.Window2 = new[] { ob.Left, ob.Top, ob.Width, ob.Height }; }
            foreach (var t in AllTabs)
            {
                if (t.Diff != null) continue;
                var d = t.Doc;
                if (d.FilePath == null && !d.IsDirty && d.Text.Length == 0) continue;   // empty "new" tabs aren't kept
                var st = t.S1;
                var ts = new TabSession { Path = d.FilePath, Untitled = d.Untitled, Encoding = d.Encoding.ToString(), Eol = Encodings.EolName(d.Eol), Lang = d.Lang != null ? d.Lang.Name : null,
                    TabSize = d.TabSize, InsertSpaces = d.InsertSpaces, Dirty = d.IsDirty, Backup = d.IsDirty ? d.BackupName : null, DiskTicks = d.DiskTime.Ticks, DiskSize = d.DiskSize };
                if (st != null && st.Sels.Count > 0) { ts.Caret = st.Sels[st.Sels.Count - 1].Caret; ts.Anchor = st.Sels[st.Sels.Count - 1].Anchor; ts.Top = st.Top; ts.ScrollX = st.H; }
                if (d.Bookmarks.Count > 0) ts.Bookmarks = new List<int>(d.Bookmarks);
                if (d.Folds.Folded.Count > 0) ts.Folds = new List<int>(d.Folds.Folded);   // v1.5
                if (!Tabs.Contains(t)) ts.Window = 1;
                if (t == Active) sd.Active = sd.Tabs.Count;
                sd.Tabs.Add(ts);
            }
            return sd;
        }
        public void SaveSession()
        {
            if (SnapMode) return;
            try { var sd = SessionNow(); if (!S.RestoreSession) { sd.Tabs.RemoveAll(x => x.Backup == null); } sd.Save(); } catch { }
        }
        public void RestoreSession()
        {
            var sd = SessionData.Load();
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Tab activeTab = null; var second = new List<Tab>();
            if (sd != null)
            {
                for (int i = 0; i < sd.Tabs.Count; i++)
                {
                    var ts = sd.Tabs[i]; Document d = null;
                    try
                    {
                        string bf = ts.Backup != null ? Path.Combine(Paths.Backup, ts.Backup) : null;
                        if (bf != null && File.Exists(bf))
                        {
                            var l = Encodings.Load(bf, Enc.Utf8);
                            d = new Document(new PieceTable(l.Buffer)) { FilePath = ts.Path, Untitled = ts.Untitled, BackupName = ts.Backup };
                            d.Encoding = Encodings.Parse(ts.Encoding, Enc.Utf8); d.Eol = Encodings.ParseEol(ts.Eol, Eol.CRLF); d.CrOnly = d.Eol == Eol.CR;
                            d.Lang = Languages.ByName(ts.Lang) ?? Languages.ForFile(ts.Path);
                            d.DiskTime = new DateTime(ts.DiskTicks, DateTimeKind.Utc); d.DiskSize = ts.DiskSize;
                            d.MarkDirty(); d.BackedUpVersion = d.Text.Version;
                            known.Add(ts.Backup);
                        }
                        else if (ts.Path != null && File.Exists(ts.Path))
                        {
                            d = Document.Open(ts.Path, null);
                            var enc = Encodings.Parse(ts.Encoding, d.Encoding);
                            if (enc != d.Encoding) { try { d.Reload(enc); } catch { } }
                            var lang = Languages.ByName(ts.Lang); if (lang != null && lang != d.Lang) { d.Lang = lang; d.Lex.Reset(); }
                        }
                    }
                    catch { d = null; }
                    if (d == null) continue;
                    d.TabSize = ts.TabSize > 0 ? ts.TabSize : S.TabSize; d.InsertSpaces = ts.TabSize > 0 ? ts.InsertSpaces : S.InsertSpaces;
                    var t = AddTab(d, false);
                    int c = Math.Min(ts.Caret, d.Text.Length), a = Math.Min(ts.Anchor, d.Text.Length);
                    t.S1 = new ViewState { Sels = new List<Sel> { new Sel(a, c) }, Top = Math.Min(ts.Top, d.Text.LineCount - 1), H = Math.Max(0, ts.ScrollX) };
                    if (ts.Bookmarks != null) d.SetBookmarks(ts.Bookmarks);
                    if (ts.Folds != null) d.Folds.SetFolded(ts.Folds);   // v1.5
                    if (ts.Window == 1) second.Add(t);
                    if (i == sd.Active) activeTab = t;
                }
                if (sd.Split) SetSplit(true);
            }
            // unsaved text whose tab never made it into a session (the app was stopped between a backup and the session write)
            try
            {
                if (Directory.Exists(Paths.Backup))
                    foreach (var f in Directory.GetFiles(Paths.Backup, "*.txt").OrderBy(x => x))
                    {
                        var name = Path.GetFileName(f); if (known.Contains(name)) continue;
                        var l = Encodings.Load(f, Enc.Utf8);
                        var d = new Document(new PieceTable(l.Buffer)) { Untitled = NextUntitled(), BackupName = name, Eol = l.Eol };
                        d.MarkDirty(); d.BackedUpVersion = d.Text.Version;
                        AddTab(d, false);
                        Msg("Recovered unsaved text from a backup.");
                    }
            }
            catch { }
            if (Tabs.Count > 0) Activate(activeTab != null && !second.Contains(activeTab) ? activeTab : Tabs.FirstOrDefault(x => !second.Contains(x)) ?? Tabs[0]);
            // v1.5: the second window's tabs go back into a second window
            if (second.Count > 0 && second.Count < Tabs.Count)
            {
                var w2 = NewWindow(sd != null ? sd.Window2 : null);
                foreach (var t in second) MoveTab(t, w2, w2.Tabs.Count);
            }
        }

        void OnClosing(object o, System.ComponentModel.CancelEventArgs e)
        {
            if (Primary != null) { OnSecondClosing(); return; }
            if (exiting) return;
            if (!S.RestoreSession)
            {
                foreach (var w in AllWindows.ToList())
                    foreach (var t in w.Tabs.ToList()) if (t.Diff == null && t.Doc.IsDirty) { w.Activate(t); if (!w.CloseTab(t, true)) { e.Cancel = true; return; } }
            }
            Quit();
        }
        public void Quit()
        {
            if (Primary != null) { Primary.Quit(); return; }
            if (exiting) return;
            exiting = true;
            try { if (S.RestoreSession) BackupNow(true); else SaveSession(); S.Save(); } catch { }
            foreach (var w in Others.ToList()) w.CloseQuietly();   // v1.5: their tabs are in the session already
            Family.Stopping = true;
            try { WriteStatusNow(false); } catch { }
            foreach (var tm in new[] { backupTimer, watchTimer, lookTimer, statusSoon, msgTimer, sessionSoon, settingsSoon }) if (tm != null) tm.Stop();
            if (ExitOnQuit) Application.Current.Shutdown();
        }

        void ShowCrashNote()
        {
            var f = Crash.Files().FirstOrDefault(); if (f == null || f.Name == S.LastCrashShown) return;
            S.LastCrashShown = f.Name; S.Save();
            if (f.LastWriteTime < DateTime.Now.AddDays(-30)) return;
            ShowInfo("triangle-exclamation", "Hallow Notes closed unexpectedly last time. Unsaved text was kept in the backup folder, and a crash report was saved on this PC (Settings > About). Nothing was sent anywhere.", null);
        }
    }
}
