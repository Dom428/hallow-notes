// Hallow Notes 1.5 - tabs that move: drag a tab along the tab row to reorder it, drag it out of the window to open it in a second
// window, or onto another Hallow Notes window to move it there (the tab's right-click menu does the same without a mouse). The main
// window keeps the pipe, the session, the backups and the settings; second windows share them, their tabs are saved in the session
// (and come back in a second window), and closing one moves its tabs back into the main window. Also the folding commands.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowNotes
{
    // the pure parts of dragging a tab (tested without a mouse)
    public static class TabDrag
    {
        // where a dragged tab goes among the others (their widths, in order): past the middle of a neighbour it swaps with it.
        // Only the others' widths and the dragged tab's centre count, so the answer never flips back and forth while dragging.
        public static int InsertIndex(IList<double> others, double dragged, double centre)
        {
            double x = 0; int i = 0;
            foreach (var w in others) { if (x + w / 2 + dragged / 2 < centre) i++; else break; x += w; }
            return i;
        }
        // far enough above / below the tab row (or out of the window) to tear the tab off
        public static bool Outside(Rect bar, Point p, double slack, double windowWidth)
        {
            if (p.X < 0 || p.X > windowWidth) return true;
            return p.Y < bar.Top - slack || p.Y > bar.Bottom + slack;
        }
        // what letting go would do (the drag card's text)
        public static string Action(bool overOther, bool otherIsMain, int tabsHere)
        {
            if (overOther) return otherIsMain ? "Let go to move it to the main window" : "Let go to move it to that window";
            return tabsHere > 1 ? "Let go to open it in a new window" : "It's the only tab here - drop it on another window";
        }
    }

    public partial class MainWindow
    {
        // ================================================================ folding commands
        public MenuItem FoldMenu()
        {
            var m = new MenuItem { Header = "Folding" };
            Func<Action<EditorView>, Action> V = a => () => { if (Active != null && Active.Diff == null) a(ActiveView); };
            m.Items.Add(Item("Fold the block around the caret", V(v => FoldCmd(v, "fold")), false, "Ctrl+Alt+F"));
            m.Items.Add(Item("Unfold the caret's line", V(v => FoldCmd(v, "unfold")), false, "Ctrl+Alt+Shift+F"));
            m.Items.Add(new Separator());
            m.Items.Add(Item("Fold all", V(v => FoldCmd(v, "all")), false, "Alt+0"));
            m.Items.Add(Item("Unfold all", V(v => FoldCmd(v, "none")), false, "Alt+Shift+0"));
            m.Items.Add(new Separator());
            var lv = new MenuItem { Header = "Fold level" }; var ul = new MenuItem { Header = "Unfold level" };
            for (int i = 1; i <= 8; i++) { int n = i; lv.Items.Add(Item("Level " + n, V(v => FoldCmd(v, "fold" + n)), false, "Alt+" + n)); ul.Items.Add(Item("Level " + n, V(v => FoldCmd(v, "unfold" + n)), false, "Alt+Shift+" + n)); }
            m.Items.Add(lv); m.Items.Add(ul);
            bool on = Active != null && Active.Diff == null && ActiveView.FoldOn;
            foreach (var x in m.Items.OfType<MenuItem>()) x.IsEnabled = on;
            if (!on) m.Items.Insert(0, new MenuItem { Header = !S.Folding ? "Code folding is off (View > Code folding)" : "Nothing in this file folds", IsEnabled = false });
            return m;
        }
        // all / none / fold / unfold / foldN / unfoldN; returns what the status bar said (tests)
        public string FoldCmd(EditorView v, string what)
        {
            if (v == null) return null;
            string m;
            if (!v.FoldOn) m = !S.Folding ? "Code folding is off - View > Code folding turns it on." : "Nothing folds in " + (v.Document.Lang != null && v.Document.Lang.Lexer != null ? "this file" : "plain text") + ".";
            else if (what == "all") { int n = v.FoldAll(); m = n == 0 ? "Nothing to fold in this file." : "Folded " + n.ToString("N0") + (n == 1 ? " block" : " blocks") + " - Alt+Shift+0 unfolds them."; }
            else if (what == "none") { int n = v.UnfoldAll(); m = n == 0 ? "Nothing is folded." : "Unfolded " + n.ToString("N0") + (n == 1 ? " block." : " blocks."); }
            else if (what == "fold") m = v.FoldCurrent() ? "Folded - click the ... (or Ctrl+Alt+Shift+F) to open it." : "No block around the caret to fold.";
            else if (what == "unfold") m = v.UnfoldCurrent() ? "Unfolded." : "The caret's line isn't folded.";
            else
            {
                bool fold = what.StartsWith("fold"); int lvl; int.TryParse(what.Substring(fold ? 4 : 6), out lvl); lvl = Math.Max(1, Math.Min(8, lvl));
                int n = v.FoldLevel(lvl, fold);
                m = n == 0 ? "No " + (fold ? "open" : "folded") + " blocks at level " + lvl + "." : (fold ? "Folded " : "Unfolded ") + n.ToString("N0") + (n == 1 ? " block" : " blocks") + " at level " + lvl + ".";
            }
            Msg(m); UpdateStatus(); SaveSessionSoon(); WriteStatus(false);
            return m;
        }

        // ================================================================ windows
        void WireDiff(Tab t)
        {
            var dv = t.Diff; if (dv == null) return;
            dv.CopyRequested += toRight => { if (Active != null && Active.Diff == dv && Tabs.Contains(t)) CopyChange(toRight); };
            dv.CopyAllRequested += toRight => { if (Active != null && Active.Diff == dv && Tabs.Contains(t)) CopyAll(toRight); };
            dv.Changed += () => { if (Active != null && Active.Diff == dv && Tabs.Contains(t)) UpdateStatus(); };
        }
        // a second window (not shown yet): where it was last time, else a little down and right of this one
        MainWindow NewWindow(double[] b)
        {
            var r = Root;
            var w = new MainWindow(S, SnapMode, r);
            r.Others.Add(w);
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            var vs = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (b != null && b.Length == 4 && b[2] > 0 && b[3] > 0 && vs.Contains(new Point(b[0] + 60, b[1] + 20)))
            { w.Left = b[0]; w.Top = b[1]; w.Width = Math.Max(w.MinWidth, b[2]); w.Height = Math.Max(w.MinHeight, b[3]); }
            else
            {
                var mine = Bounds();
                w.Width = Math.Max(w.MinWidth, double.IsNaN(mine.Width) || mine.Width <= 0 ? Width : mine.Width * 0.85);
                w.Height = Math.Max(w.MinHeight, double.IsNaN(mine.Height) || mine.Height <= 0 ? Height : mine.Height * 0.85);
                if (!double.IsNaN(mine.Left)) { w.Left = mine.Left + 48; w.Top = mine.Top + 48; }
            }
            return w;
        }
        public void ShowSecond()
        {
            if (Primary == null || SnapMode || Paths.TestMode || IsVisible) return;
            Show();
            if (watchTimer == null) { watchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; watchTimer.Tick += (o, e) => { if (IsActive) CheckDisk(); }; watchTimer.Start(); }
            if (Active != null && Active.Diff == null) ActiveView.Focus();
        }
        public bool IsSecond { get { return Primary != null; } }
        // a tab into a new window; screen = where the mouse let go (device-independent pixels), null = next to this window
        public MainWindow TearOff(Tab t, Point? screen)
        {
            if (t == null || !Tabs.Contains(t)) return null;
            if (Tabs.Count < 2) { Msg("That's the only tab in this window."); return null; }
            var w = NewWindow(null);
            if (screen.HasValue) { w.Left = screen.Value.X - 90; w.Top = screen.Value.Y - 56; }
            MoveTab(t, w, 0);
            w.ShowSecond();
            if (!SnapMode && !Paths.TestMode) w.Activate();
            Root.Msg("Opened " + t.Name + " in a new window - closing that window moves its tabs back.");
            return w;
        }
        // moves a tab (with its unsaved text, carets, folds, bookmarks and undo) to another window at a place in its tab row
        public bool MoveTab(Tab t, MainWindow to, int index)
        {
            if (t == null || to == null || to == this || !Tabs.Contains(t)) return false;
            if (t == Active) KeepActiveState();
            int i = Tabs.IndexOf(t);
            Tabs.RemoveAt(i); tabStrip.Children.Remove(t.Header); UnwireTab(t);
            bool wasActive = t == Active;
            if (wasActive) { Active = null; if (Tabs.Count > 0) Activate(Tabs[Math.Min(i, Tabs.Count - 1)]); }
            to.Adopt(t, index);
            if (Tabs.Count == 0) { if (Primary != null) { if (!secondClosing) CloseQuietly(); } else NewTab(); }
            SaveSessionSoon(); WriteStatus(false);
            return true;
        }
        void Adopt(Tab t, int index)
        {
            // the empty "new 1" a window may have is replaced by the tab that comes in
            var blank = Tabs.Count == 1 && Tabs[0].Diff == null && Tabs[0].Doc != null && Tabs[0].Doc.FilePath == null && !Tabs[0].Doc.IsDirty && Tabs[0].Doc.Text.Length == 0 ? Tabs[0] : null;
            index = Math.Max(0, Math.Min(Tabs.Count, index));
            MakeHeader(t);
            Tabs.Insert(index, t); tabStrip.Children.Insert(index, t.Header);
            WireTab(t); WireDiff(t);
            Activate(t);
            if (blank != null && blank != t) CloseTab(blank, false);
        }
        public int TabHeaderIndex(Tab t) { return t.Header != null ? tabStrip.Children.IndexOf(t.Header) : -1; }   // tests
        public void ReorderTab(Tab t, int to)
        {
            int from = Tabs.IndexOf(t); if (from < 0) return;
            to = Math.Max(0, Math.Min(Tabs.Count - 1, to)); if (to == from) return;
            Tabs.RemoveAt(from); Tabs.Insert(to, t);
            tabStrip.Children.Remove(t.Header); tabStrip.Children.Insert(to, t.Header);
            SaveSessionSoon();
        }
        public void CloseQuietly() { closingQuietly = true; FinishSecond(); try { Close(); } catch (InvalidOperationException) { } }
        bool secondClosing, secondDone;
        // a second window closing: its tabs go back to the main window (unless the app is quitting - they're in the session then)
        void OnSecondClosing()
        {
            if (secondDone) return;
            secondClosing = true;
            if (!closingQuietly && !Primary.exiting)
            {
                int n = 0;
                foreach (var t in Tabs.ToList())
                {
                    if (t.Diff == null && t.Doc.FilePath == null && !t.Doc.IsDirty && t.Doc.Text.Length == 0) continue;   // an empty new tab just goes
                    if (MoveTab(t, Primary, Primary.Tabs.Count)) n++;
                }
                if (n > 0) Primary.Msg("Moved " + n + (n == 1 ? " tab" : " tabs") + " back from the other window.");
                if (!SnapMode && !Paths.TestMode) try { Primary.Activate(); } catch { }
            }
            FinishSecond();
        }
        void FinishSecond()
        {
            if (Primary == null || secondDone) return;
            secondDone = true;
            Ed1.View.Detach(); Ed2.View.Detach();
            if (watchTimer != null) watchTimer.Stop();
            Primary.Others.Remove(this);
            Primary.SaveSessionSoon(); Primary.WriteStatus(false);
        }

        // ================================================================ dragging tabs
        Tab dragTab; Point dragFrom; bool dragMoved, dragOut, dragEnding; double dragGrab;
        Popup ghost; TextBlock ghostName, ghostText;
        void WireTabDrag()
        {
            tabStrip.MouseMove += (o, e) => DragTabMove(e);
            tabStrip.MouseLeftButtonUp += (o, e) => { if (dragTab != null) { EndTabDrag(true, e.GetPosition(this)); e.Handled = true; } };
            tabStrip.LostMouseCapture += (o, e) => { if (dragTab != null && !dragEnding) { dragTab = null; HideGhost(); } };
        }
        void StartTabDrag(Tab t, MouseButtonEventArgs e)
        {
            if (e.ClickCount > 1 || SnapMode) return;
            dragTab = t; dragFrom = e.GetPosition(this); dragMoved = dragOut = false; dragGrab = e.GetPosition(t.Header).X;
            tabStrip.CaptureMouse();
        }
        Rect BarRect()
        {
            try { return tabBar.TransformToAncestor(this).TransformBounds(new Rect(tabBar.RenderSize)); } catch { return new Rect(0, 0, ActualWidth, 40); }
        }
        List<double> OtherWidths(Tab t) { return Tabs.Where(x => x != t).Select(x => x.Header.ActualWidth + x.Header.Margin.Right).ToList(); }
        void DragTabMove(MouseEventArgs e)
        {
            var t = dragTab; if (t == null) return;
            if (e.LeftButton != MouseButtonState.Pressed) { EndTabDrag(false, e.GetPosition(this)); return; }
            var p = e.GetPosition(this);
            if (!dragMoved && Math.Abs(p.X - dragFrom.X) < SystemParameters.MinimumHorizontalDragDistance * 2 && Math.Abs(p.Y - dragFrom.Y) < SystemParameters.MinimumVerticalDragDistance * 3) return;
            dragMoved = true;
            dragOut = TabDrag.Outside(BarRect(), p, 36, ActualWidth);
            if (!dragOut)
            {
                HideGhost();
                double w = t.Header.ActualWidth + t.Header.Margin.Right;
                int to = TabDrag.InsertIndex(OtherWidths(t), w, e.GetPosition(tabStrip).X - dragGrab + w / 2);
                if (to != Tabs.IndexOf(t)) ReorderTab(t, to);
                return;
            }
            var dev = PointToScreen(p); var target = WindowAt(dev);
            ShowGhost(t.Name, TabDrag.Action(target != null, target != null && target == Root, Tabs.Count), ToDip(dev));
        }
        void EndTabDrag(bool drop, Point p)
        {
            var t = dragTab; if (t == null) return;
            dragEnding = true;
            try { dragTab = null; HideGhost(); if (tabStrip.IsMouseCaptured) tabStrip.ReleaseMouseCapture(); }
            finally { dragEnding = false; }
            if (!drop || !dragMoved) return;
            if (!dragOut) { SaveSessionSoon(); return; }
            var dev = PointToScreen(p); var target = WindowAt(dev);
            if (target != null) { MoveTab(t, target, target.DropIndex(dev)); try { target.Activate(); } catch { } }
            else TearOff(t, ToDip(dev));
        }
        Point ToDip(Point device)
        {
            var src = PresentationSource.FromVisual(this);
            return src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformFromDevice.Transform(device) : device;
        }
        // the other visible Hallow Notes window under a screen point (device pixels)
        MainWindow WindowAt(Point device)
        {
            foreach (var w in AllWindows)
            {
                if (w == this || !w.IsVisible || w.WindowState == WindowState.Minimized) continue;
                try { var lp = w.PointFromScreen(device); if (lp.X >= 0 && lp.Y >= 0 && lp.X <= w.ActualWidth && lp.Y <= w.ActualHeight) return w; } catch { }
            }
            return null;
        }
        // where a tab dropped on this window goes: by the mouse over the tab row, else at the end
        int DropIndex(Point device)
        {
            try
            {
                var lp = PointFromScreen(device); var bar = BarRect();
                if (lp.Y < bar.Top - 20 || lp.Y > bar.Bottom + 20) return Tabs.Count;
                return TabDrag.InsertIndex(OtherWidths(null), 0, tabStrip.PointFromScreen(device).X);
            }
            catch { return Tabs.Count; }
        }
        // the small card that follows the mouse while a tab is outside the tab row
        public Border GhostCard(string name, string action)
        {
            var sp = new StackPanel();
            ghostName = new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, FontSize = 12.5, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis };
            ghostName.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            ghostText = new TextBlock { Text = action, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0) };
            ghostText.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            sp.Children.Add(ghostName); sp.Children.Add(ghostText);
            var card = new Border { Child = sp, Padding = new Thickness(14, 9, 14, 10), CornerRadius = new CornerRadius(8), IsHitTestVisible = false };
            card.SetResourceReference(Border.BackgroundProperty, "PanelHi");
            var bar = new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(0, 0, 10, 0) };
            bar.SetResourceReference(Border.BackgroundProperty, "AccentText");
            var dp = new DockPanel(); DockPanel.SetDock(bar, Dock.Left); dp.Children.Add(bar); sp.Margin = new Thickness(0); card.Child = dp; dp.Children.Add(sp);
            card.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, Opacity = 0.28, ShadowDepth = 2 };
            return card;
        }
        void ShowGhost(string name, string action, Point dip)
        {
            if (ghost == null) ghost = new Popup { AllowsTransparency = true, Placement = PlacementMode.AbsolutePoint, IsHitTestVisible = false, Child = GhostCard(name, action) };
            ghostName.Text = name; ghostText.Text = action;
            ghost.HorizontalOffset = dip.X + 14; ghost.VerticalOffset = dip.Y + 16;
            if (!ghost.IsOpen) ghost.IsOpen = true;
        }
        void HideGhost() { if (ghost != null && ghost.IsOpen) ghost.IsOpen = false; }
    }
}
