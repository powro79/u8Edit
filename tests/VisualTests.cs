using EditorIntegration;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace U8Edit
{
    // Tests.exe --visual [tags]. Exercise the real WPF controls off screen, in an isolated profile.
    internal static partial class VisualTests
    {
        static readonly string Output = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../Visual"));
        static readonly List<string> Rows = new List<string>(), Failures = new List<string>();
        static readonly HashSet<string> FontsUsed = new HashSet<string>();
        static string tag;
        static int checks, glyphs, wraps, trims;
        static bool pseudo;
        static readonly Size[] Sizes = { new Size(640, 420), new Size(1024, 600), new Size(1400, 900) };
        static FlowDirection Direction => Ui.Language.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        internal static int Run(string[] filter)
        {
            var temp = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "u8edit-layout-" + Guid.NewGuid().ToString("N")));
            try
            {
                Directory.CreateDirectory(Output);
                Preferences.Store = new UserSettingsFile("u8Edit", () => null, temp.FullName);
                Ui.Initialize("en-US");
                var app = new Application();
                var window = new MainWindow(new string[0]);
                Position(window);
                window.ContentRendered += async (sender, e) =>
                {
                    try
                    {
                        var targets = UiLocale.All.Where(l => filter.Length == 0 || filter.Contains(l.Tag)).ToList();
                        if (targets.Count == 0 || filter.Except(targets.Select(l => l.Tag)).Any())
                            throw new ArgumentException("Expected exact locale tags");
                        var page = window.Current;
                        page.Doc.Text = "Ridge A 12\r\nRidge B 34\r\nمرحبا 123 · नमस्ते · A\u0301 · 東京";
                        page.Split("Vertical");
                        foreach (var locale in targets)
                            await Exercise(window, locale, false);
                        await Exercise(window, UiLocale.Reference, true);
                    }
                    catch (Exception ex) { Failures.Add(tag + " " + ex); }
                    finally
                    {
                        foreach (var sheet in window.Sheets) sheet.Doc.UndoStack.MarkAsOriginalFile();
                        window.Close();
                    }
                };
                app.Run(window);
                string report = Path.Combine(Output, filter.Length == 0 ? "report.md" : "subset.md");
                File.WriteAllLines(report, new[] {
                    "# u8Edit · WPF", "", DateTime.UtcNow.ToString("u") + " · " + Failures.Count + " failures", "",
                    "Window sizes in DIPs · 640 × 420, 1024 × 600, 1400 × 900. Screenshots exclude native frames.",
                    "Trims count deliberate ellipses with a tooltip. The last row uses expanded English text.", "",
                    "| Locale | Region | Checks | Glyphs | Wrapped labels | Trims | Failures | Fonts |",
                    "| --- | --- | ---: | ---: | ---: | ---: | ---: | --- |"
                }.Concat(Rows).Concat(new[] { "" }).Concat(Failures.Select(s => "- " + s)), new UTF8Encoding(false));
                foreach (string failure in Failures.Distinct().Take(15)) Console.Error.WriteLine(failure);
                Console.WriteLine("{0} runs, {1} failures. {2}", Rows.Count, Failures.Count, report);
                return Failures.Count == 0 ? 0 : 1;
            }
            finally { temp.Delete(true); }
        }

        static void Position(Window w)
        {
            w.ShowActivated = w.ShowInTaskbar = false;
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = -12000;
            w.Top = 0;
        }

        static void Check(bool valid, string detail)
        {
            checks++;
            if (!valid) Failures.Add(tag + " · " + detail);
        }

        static IEnumerable<T> Children<T>(DependencyObject root) where T : DependencyObject
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                if (child is T match) yield return match;
                foreach (var d in Children<T>(child)) yield return d;
            }
        }

        static IEnumerable<T> Visuals<T>(DependencyObject root) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); ++i)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T match) yield return match;
                foreach (var d in Visuals<T>(child)) yield return d;
            }
        }

        static void Click(FrameworkElement element)
        {
            element.RaiseEvent(new RoutedEventArgs(element is MenuItem ? MenuItem.ClickEvent : Button.ClickEvent, element));
        }

        static void Expand(Dictionary<string, string> source)
        {
            // An in-memory bundle keeps synthetic text out of the product and language registry.
            var buffer = new MemoryStream();
            using (var writer = new ResourceWriter(buffer))
                foreach (var pair in source)
                    writer.AddResource(pair.Key, "⟦" + pair.Value.Replace('a', 'å').Replace('e', 'ë') +
                        " " + new string('ŵ', Math.Max(2, pair.Value.Length / 2)) + "⟧");
            var bytes = buffer.ToArray();
            var expanded = new LocalizedText(UiLocale.Reference, _ => new MemoryStream(bytes));
            typeof(Ui).GetProperty("Text", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Static).SetValue(null, expanded);
        }

        static async Task Exercise(MainWindow w, UiLocale locale, bool expand)
        {
            pseudo = expand;
            tag = pseudo ? "pseudo" : locale.Tag;
            checks = glyphs = wraps = trims = 0;
            FontsUsed.Clear();
            int start = Failures.Count;
            var region = new[] { "de-DE", "fr-FR", "ar-EG", "hi-IN", "en-US" }[Rows.Count % 5];
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(region);
            var menu = Children<Menu>(w).Single();
            var page = w.Current;
            string initial = page.Doc.Text;
            page.Select(0, 7);
            Click(Children<MenuItem>(menu).Single(m => Equals(m.Header, locale.NativeName)));
            Check(Preferences.Load().UiLanguage == locale.Tag && Ui.Language == locale, "preference after language command");
            Ui.Start(Preferences.Load().UiLanguage);
            Check(Ui.Language == locale && CultureInfo.CurrentCulture.Name == region, "saved preference or culture");
            Dictionary<string, string> strings;
            using (var reader = new ResourceReader(typeof(Ui).Assembly.GetManifestResourceStream("localization/" + locale.Tag + ".resources")))
                strings = reader.Cast<DictionaryEntry>().ToDictionary(p => (string)p.Key, p => (string)p.Value);
            if (pseudo)
            {
                Expand(strings);
                w.RefreshLanguage();
                Check(Ui.Text["Menu.View"].StartsWith("⟦"), "pseudo catalog");
            }

            var guide = new UserGuide(locale);
            Check(menu.FlowDirection == Direction && page.Active.FlowDirection == FlowDirection.LeftToRight &&
                page.Active.ContextMenu.FlowDirection == Direction, "menu, context or editor direction");
            Check(page == w.Current && page.Doc.Text == initial && page.Active.SelectionLength == 7 &&
                  page.Panes.Count() == 2, "split, selection or text changed");
            Check(Ui.Text.Count("Search.Matches", 1234567).Contains(1234567.ToString("N0")), "regional count");
            Check(Ui.Technical("A-01/23") == (locale.RightToLeft ? "\u2066A-01/23\u2069" : "A-01/23"), "LTR isolation");
            Check(DialogMessage.Options == (locale.RightToLeft ?
                MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading : MessageBoxOptions.None), "alert direction");
            ProbeText(w, string.Join("  ", strings.Values.Concat(new[] { guide.Title, guide.Body, locale.NativeName })));
            CheckComposition(w);
            Click(Children<MenuItem>(menu).Single(m => m.InputGestureText == "Ctrl+F"));
            foreach (var size in Sizes)
            {
                w.Width = size.Width;
                w.Height = size.Height;
                await Idle(w);
                Check(Math.Abs(w.ActualWidth - size.Width) < 2 && Math.Abs(w.ActualHeight - size.Height) < 2,
                    "window size " + size + " got " + w.ActualWidth + " × " + w.ActualHeight);
                Check(page.Panes.All(p => p.ActualWidth > 100 && p.ActualHeight > 90), "editor space " + size);
                Check(Children<TextBox>(w).Any(b => b.IsVisible && b.FlowDirection == FlowDirection.LeftToRight &&
                    AutomationProperties.GetName(b) == Ui.Text["Search.Text"]), "inline search");
                Inspect(w, "main " + size.Width);
                if (size.Width == 640) Capture(w, "compact");
                if (size.Width == 1400 && !pseudo) Capture(w, "header");
            }
            CheckMenu(menu);
            Click(Children<Button>(w).Single(b => Equals(b.Content, Ui.Text["Common.Close"])));
            await Idle(w);
            var search = new SearchWindow(w, true, false);
            Position(search);
            search.Show();
            try
            {
                var fields = Children<TextBox>(search.Fields).ToArray();
                var results = Children<ListBox>(search.Fields).Single();
                Check(fields.All(t => t.FlowDirection == FlowDirection.LeftToRight) &&
                    results.FlowDirection == FlowDirection.LeftToRight, "technical search direction");
                fields[0].Text = "Ridge ([A-L])";
                fields[1].Text = "Station $1";
                Children<CheckBox>(search.Fields).First().IsChecked = true;
                search.FindAll();
                for (int i = 0; i < 250 && results.Items.Count != 2; ++i) await Task.Delay(10);
                Check(results.Items.Count == 2 && fields[0].Text == "Ridge ([A-L])" && fields[1].Text == "Station $1" &&
                    Children<TextBlock>(search.Fields).Any(b => b.Text == Ui.Text.Count("Search.Matches", 2)), "regex matches");
                await Form(search, "search");
                page.Select(0, 0);
                Click(Children<Button>(search).Single(b => Equals(b.Content, Ui.Text["Search.Next"])));
                for (int i = 0; i < 100 && page.Active.SelectedText != "Ridge A"; i++) await Task.Delay(10);
                Check(page.Active.SelectedText == "Ridge A", "find first match");
                Click(Children<Button>(search).Single(b => Equals(b.Content, Ui.Text["Search.Replace"])));
                for (int i = 0; i < 100 && page.Doc.Text == initial; i++) await Task.Delay(10);
                Check(page.Doc.Text == initial.Replace("Ridge A", "Station A"), "regex replacement");
                if (page.Doc.Text != initial) page.Active.Undo();
                Check(page.Doc.Text == initial, "undo after language change");
                Children<ComboBox>(search.Fields).Single().SelectedIndex = 3;
                await Idle(search);
                Inspect(search, "folder");
                Check(fields[2].IsVisible && fields[2].ActualWidth > 80, "folder field");
            }
            finally { search.Close(); }

            foreach (var d in new FormWindow[] { new AboutWindow(w), new CryptoWindow(w, true, "sample") })
            {
                Position(d);
                d.Show();
                try
                {
                    if (d is CryptoWindow)
                        Check(Children<TextBox>(d.Fields).All(b => b.FlowDirection == FlowDirection.LeftToRight), "technical values");
                    await Form(d, d is CryptoWindow ? "parameters" : "about");
                }
                finally { d.Close(); }
            }
            await Modal(w, "guide", () => Click(Children<MenuItem>(menu).Single(m => Equals(m.Header, guide.Title))));
            await Modal(w, "settings", () => FormWindow.Settings(w, w.Prefs));
            Rows.Add($"| {tag} | {region} | {checks} | {glyphs} | {wraps} | {trims} | {Failures.Count - start} | {string.Join(", ", FontsUsed.OrderBy(s => s))} |");
            if (Rows.Count % 10 == 0) Console.WriteLine("{0} complete", Rows.Count);
        }

        static async Task Idle(Window window)
        {
            await window.Dispatcher.InvokeAsync(() => window.UpdateLayout(), DispatcherPriority.ApplicationIdle);
        }

        static async Task Modal(MainWindow owner, string name, Action open)
        {
            var inspect = owner.Dispatcher.InvokeAsync(async () =>
            {
                var dialog = owner.OwnedWindows.OfType<FormWindow>().Single();
                try
                {
                    if (name == "guide")
                    {
                        var box = Children<TextBox>(dialog.Fields).Single();
                        Check(box.Text == new UserGuide(Ui.Language).Body && box.TextWrapping == TextWrapping.Wrap, "offline guide");
                    }
                    else
                    {
                        var fields = Children<TextBox>(dialog.Fields).ToArray();
                        fields[0].Text = 11.5.ToString(CultureInfo.CurrentCulture);
                    }
                    await Form(dialog, name);
                    if (name == "settings")
                    {
                        Click(Children<Button>(dialog).Single(b => b.IsDefault));
                        Check(Preferences.Load().Size == 11.5 && Preferences.Load().UiLanguage == Ui.Language.Tag,
                            "persist regional decimal and language");
                    }
                }
                finally { if (dialog.IsVisible) dialog.Close(); }
            }, DispatcherPriority.ApplicationIdle);
            open();
            await inspect.Task.Unwrap();
        }

        static async Task Form(FormWindow dialog, string name)
        {
            Check(dialog.FlowDirection == Direction, name + " direction");
            foreach (int height in new[] { 600, 420 })
            {
                dialog.MaxHeight = height;
                await Idle(dialog);
                Check(dialog.ActualWidth <= 641 && dialog.ActualHeight <= height + 1, name + " bounds");
                Inspect(dialog, name + " " + height);
                var scroller = (ScrollViewer)dialog.Fields.Parent;
                Check(scroller.ViewportHeight > 48 && scroller.ScrollableWidth < 1, name + " fields viewport");
                scroller.ScrollToEnd();
                await Idle(dialog);
                Check(scroller.VerticalOffset >= scroller.ScrollableHeight - 1, name + " scroll to last field");
                scroller.ScrollToHome();
                await Idle(dialog);
                if (height == 600 && (name == "search" || tag == "de" || tag == "fi" || pseudo || Ui.Language.RightToLeft))
                    Capture(dialog, name);
            }
        }

        static void CheckMenu(Menu menu)
        {
            Check(menu.Items.Count == 6, "main menu count");
            foreach (var item in Children<MenuItem>(menu).Where(m => !menu.Items.Contains(m)))
            {
                // Measure the actual popup entries without opening native popups over the desktop.
                item.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Check(item.DesiredSize.Width > 0 && item.DesiredSize.Width + 28 <= 640, "popup width " + item.Header);
                if (item.HasItems)
                    Check(item.FlowDirection == Direction && Visuals<TextBlock>(item).Any(b => b.Name == "Arrow" &&
                        b.Text == (Ui.Language.RightToLeft ? "‹" : "›")), "submenu arrow " + item.Header);
                if (!string.IsNullOrEmpty(item.InputGestureText))
                    Check(Visuals<TextBlock>(item).Any(b => b.Name == "Gesture" && b.FlowDirection == FlowDirection.LeftToRight),
                        "shortcut " + item.Header);
            }
            var options = Children<MenuItem>(menu).Single(m => Equals(m.Header, Ui.Text["Language.Menu"]));
            Check(options.Items.OfType<MenuItem>().Count(m => m.IsChecked) == 1, "checked language");
        }

        static Rect Bounds(FrameworkElement child, Visual ancestor)
        {
            return child.TransformToAncestor(ancestor).TransformBounds(new Rect(child.RenderSize));
        }

        static void Inspect(Window window, string name)
        {
            var root = (FrameworkElement)window.Content;
            foreach (var panel in Visuals<WrapPanel>(root).Where(p => p.IsVisible))
            {
                var occupied = new List<Rect>();
                foreach (var child in panel.Children.OfType<FrameworkElement>().Where(c => c.IsVisible && c.ActualWidth > 0))
                {
                    var r = Bounds(child, panel);
                    r.Inflate(-0.75, -0.75);
                    Check(!occupied.Any(b => b.IntersectsWith(r)) && r.Left >= -1 && r.Right <= panel.ActualWidth + 1 &&
                        r.Top >= -1 && r.Bottom <= panel.ActualHeight + 1, name + " overlap or overflow " + child.GetType().Name);
                    occupied.Add(r);
                }
            }
            foreach (var b in Visuals<Button>(root).Where(b => b.IsVisible && b.Content is string))
            {
                Rect r = Bounds(b, root);
                Check(r.Top >= -1 && r.Bottom <= root.ActualHeight + 1 && r.Left >= -1 && r.Right <= root.ActualWidth + 1,
                    name + " button outside " + b.Content);
            }
            foreach (var b in Visuals<TextBlock>(root).Where(b => b.IsVisible && !string.IsNullOrWhiteSpace(b.Text)))
            {
                var text = new FormattedText(b.Text, b.Language.GetEquivalentCulture(), b.FlowDirection,
                    new Typeface(b.FontFamily, b.FontStyle, b.FontWeight, b.FontStretch), b.FontSize, Brushes.Black,
                    VisualTreeHelper.GetDpi(b).PixelsPerDip);
                if (b.TextWrapping != TextWrapping.NoWrap)
                {
                    if (text.Width > b.ActualWidth + 1) wraps++;
                    continue;
                }
                if (text.Width <= b.ActualWidth + 2) continue;
                if (b.TextTrimming != TextTrimming.None && b.ToolTip != null)
                    trims++;
                else Check(false, $"{name} clipped {b.Text} ({text.Width:F0} > {b.ActualWidth:F0})");
            }
        }

        static DrawingGroup Shape(MainWindow window, string value)
        {
            var visual = new DrawingVisual();
            var formatted = new FormattedText(value, CultureInfo.GetCultureInfo("en-US"), Direction,
                new Typeface(window.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                window.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(window).PixelsPerDip) { MaxTextWidth = 900 };
            using (var dc = visual.RenderOpen()) dc.DrawText(formatted, new Point());
            return visual.Drawing;
        }

        static IEnumerable<GlyphRun> Runs(Drawing drawing)
        {
            if (drawing is GlyphRunDrawing text) yield return text.GlyphRun;
            if (drawing is DrawingGroup group)
                foreach (var run in group.Children.SelectMany(Runs)) yield return run;
        }

        static void CheckComposition(MainWindow window)
        {
            double Advance(string value) => Runs(Shape(window, value)).Sum(r => r.AdvanceWidths.Sum());
            Check(Math.Abs(Advance("A\u0301") - Advance("Á")) < 0.1, "decomposed accent advance");
            if (Ui.Language.RightToLeft)
            {
                var forms = Runs(Shape(window, "ببب")).SelectMany(r => r.GlyphIndices).ToArray();
                Check(forms.Distinct().Count() == 3 && !forms.Contains((ushort)0), "Arabic joining forms");
                var ligature = Runs(Shape(window, "لا")).SelectMany(r => r.GlyphIndices).ToArray();
                // Segoe UI draws two contextual components. Tahoma uses one glyph.
                // Both should match the width of the isolated presentation form and beat the unjoined pair.
                Check(ligature.Length > 0 && !ligature.Contains((ushort)0) &&
                    Math.Abs(Advance("لا") - Advance("\uFEFB")) < 0.25 &&
                    Advance("لا") < Advance("ل\u200cا"), "lam-alef composition");
            }
        }

        static void ProbeText(MainWindow window, string value)
        {
            foreach (var run in Runs(Shape(window, value)))
            {
                glyphs += run.GlyphIndices.Count;
                FontsUsed.Add(run.GlyphTypeface.FamilyNames.Values.First());
                if (run.GlyphIndices.Contains((ushort)0))
                    Check(false, "missing glyph " + new string(run.Characters.ToArray()));
            }
            Check(glyphs > 500, "glyph probe empty");
        }

        static void Capture(Window window, string name)
        {
            var root = (FrameworkElement)window.Content;
            var dpi = VisualTreeHelper.GetDpi(root);
            var margin = root.Margin;
            double width = root.ActualWidth + margin.Left + margin.Right;
            double height = root.ActualHeight + margin.Top + margin.Bottom;
            if (name == "header") height = 28;
            var shot = new RenderTargetBitmap((int)Math.Ceiling(width * dpi.DpiScaleX),
                (int)Math.Ceiling(height * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(window.Background, null, new Rect(0, 0, width, height));
                // The native window's RTL transform is outside its content visual.
                if (root.FlowDirection == FlowDirection.RightToLeft)
                    dc.PushTransform(new ScaleTransform(-1, 1, width / 2, 0));
                dc.DrawRectangle(new VisualBrush(root), null, new Rect(new Point(margin.Left, margin.Top), root.RenderSize));
                if (root.FlowDirection == FlowDirection.RightToLeft) dc.Pop();
            }
            shot.Render(window is MainWindow ? (Visual)root : visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(shot));
            using (var file = File.Create(Path.Combine(Output, tag + "-" + name + ".png"))) encoder.Save(file);
        }
    }
}
