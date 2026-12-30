// Hallow Notes 1.7 tests: the new look (Graphite) - neutral greys, readable text in both themes, code keeps its colours, and the
// chrome never takes the editor's room at the smallest window.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowNotes.Tests
{
    public static partial class Run
    {
        static void Look17()
        {
            bool keep = Look.IsLight;
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Program.LoadTheme(Application.Current); var tag = "1.7 look, " + (light ? "light" : "dark") + ": ";
                Func<string, Color> col = k => ((SolidColorBrush)Application.Current.Resources[k]).Color; Func<Color, string> hex = x => "#" + x.R.ToString("X2") + x.G.ToString("X2") + x.B.ToString("X2");
                var tinted = new[] { "Bg", "Chrome", "Panel", "PanelHi", "Line", "BarLine", "Text", "Muted" }.Where(k => { var x = col(k); return x.R > x.G + 2; }).ToList();
                Eq(tinted.Count, 0, tag + "no purple in the greys " + string.Join(", ", tinted));
                Ok(new[] { "Bg", "Panel", "PanelHi" }.All(b => new[] { "Text", "Muted" }.All(t => Look.Contrast(hex(col(t)), hex(col(b))) >= 4.5)), tag + "text is at least 4.5:1");
                Func<Brush, string> h = b => hex(((SolidColorBrush)b).Color);
                Ok(Look.Contrast(h(EdColors.GutterText), h(EdColors.Gutter)) >= 4.5 && Look.Contrast(h(EdColors.Text), h(EdColors.Bg)) >= 10, tag + "code and line numbers are readable");
                Eq(h(EdColors.Tok[(int)TK.Keyword]), light ? "#7A3EC8" : "#C69CF4", tag + "keywords keep their colour");
                Eq(h(EdColors.Tok[(int)TK.String]), light ? "#2F7D32" : "#A5D98A", tag + "strings keep their colour");
                var w = new MainWindow(new NotesSettings(), true); w.NewTab(); w.NewTab();
                var c = w.Content as UIElement; w.Content = null; var host = new Border { Child = c, Width = 560, Height = 330 };
                host.Measure(new Size(560, 330)); host.Arrange(new Rect(0, 0, 560, 330)); host.UpdateLayout();
                Ok(w.Ed1.ActualHeight >= 330 - 112 && w.Ed1.ActualWidth >= 559, tag + "the editor keeps its room at the smallest window (" + Math.Round(w.Ed1.ActualWidth) + " x " + Math.Round(w.Ed1.ActualHeight) + ")");
                Ok(w.Tabs.All(t => t.Header.CornerRadius.TopLeft == t.Header.CornerRadius.BottomLeft && t.Header.ActualHeight >= 30), tag + "round tabs, big enough to click");
                host.Child = null;
            }
            Look.IsLight = keep; Program.LoadTheme(Application.Current);
        }
    }
}
