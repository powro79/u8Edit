using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using EditorIntegration;
namespace U8Edit
{
    internal static class CatalogCapture
    {
        static string temp;
        static string output;
        [STAThread]
        static int Main(string[] args)
        {
            EmbeddedFiles.RegisterAssemblies(); output = args[0]; Ui.Initialize(args[1]);
            if (Ui.Language.Tag != args[1]) throw new ArgumentException("Unknown locale");
            return UiProofs();
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int UiProofs()
        {
            temp = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
            Preferences.Store = new UserSettingsFile("u8Edit", () => null, temp);
            var app = new Application();
            var w = new MainWindow(new string[0]) { ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -12000, Top = 0, Width = 1400, Height = 900 };
            w.ContentRendered += async (sender, ev) =>
            {
                try { await StoreShots(w); await CaptureThemes(output); Console.WriteLine("OK"); Environment.Exit(0); }
                catch (Exception ex) { Console.Error.WriteLine(ex); Environment.Exit(1); }
            };
            return app.Run(w);
        }
        static async Task Render(MainWindow w, string file, Window dialog = null)
        {
            await Task.Delay(280);
            var p = (FrameworkElement)w.Content; p.UpdateLayout();
            var dpi = VisualTreeHelper.GetDpi(p);
            var result = new RenderTargetBitmap((int)Math.Round(p.ActualWidth * dpi.DpiScaleX), (int)Math.Round(p.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            result.Render(p);
            if (dialog != null)
            {
                var c = (FrameworkElement)dialog.Content; c.UpdateLayout();
                double x = (p.ActualWidth - c.ActualWidth) / 2, y = (p.ActualHeight - c.ActualHeight) / 2;
                if (x < 1 || y < 1) throw new Exception("Dialog exceeds the screenshot area: " + file);
                var v = new DrawingVisual();
                using (var dc = v.RenderOpen())
                {
                    dc.DrawRectangle(dialog.Background ?? Brushes.White, new Pen(SystemColors.ActiveBorderBrush, 1), new Rect(x - 1, y - 1, c.ActualWidth + 2, c.ActualHeight + 2));
                    // VisualBrush starts at the content, after the window's RTL transform.
                    if (c.FlowDirection == FlowDirection.RightToLeft)
                        dc.PushTransform(new ScaleTransform(-1, 1, p.ActualWidth / 2, 0));
                    dc.DrawRectangle(new VisualBrush(c), null, new Rect(x, y, c.ActualWidth, c.ActualHeight));
                    if (c.FlowDirection == FlowDirection.RightToLeft) dc.Pop();
                }
                result.Render(v);
            }
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(result)); using (var stream = File.Create(Path.Combine(output, file + ".png"))) png.Save(stream);
        }
        static async Task StoreShots(MainWindow w)
        {
            Action<string> command = header => { var item = Children<MenuItem>(w).Single(m => Equals(m.Header, header)); item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, item)); };
            var report = string.Join("\r\n", Enumerable.Range(1, 12).Select(i => string.Format("  {0:00}:15    Ridge {1}    {2} km/h    {3} C     {4}", i, (char)(64 + i), 8 + i, 7 + i % 4, i % 3 == 0 ? "Mist" : "Clear")));
            string log = "NORTH RIDGE     /     Weather station 07\r\n========================================\r\n\r\n  Local time   Sensor    Wind       Air     Sky\r\n" + report + "\r\n\r\nNotes\r\n-----\r\nA light breeze from the east.\r\nClear skies over the northern pass.\r\n";
            var a = Path.Combine(temp, "ridge.txt"); var western = new TextFormat(Encoding.GetEncoding(1252));
            File.WriteAllBytes(a, western.Encoding.GetBytes(log)); var left = await w.OpenPath(a, western);
            left.Doc.Insert(0, "Northern survey  →  Reykjavík  ·  ΔT  ·  東京  ·  Αθήνα\r\n\r\n");
            left.Select(17, 1);
            _ = w.Dispatcher.BeginInvoke(new Action(() => command(Ui.Text["Encoding.Check"] + "…")));
            await Until(() => w.OwnedWindows.OfType<FormWindow>().Any(), "encoding");
            var d = w.OwnedWindows.OfType<FormWindow>().Single(); await Render(w, "encoding", d); d.Close(); await Task.Delay(120);
            left.Doc.UndoStack.Undo(); left.Doc.UndoStack.MarkAsOriginalFile();
            var b = Path.Combine(temp, "ridge-b.txt"); File.WriteAllText(b, log.Replace("Mist", "Fog").Replace("08:15", "08:30").Replace("from the east", "from the south").Replace("station 07", "station 08"), new UTF8Encoding(false));
            var updated = await w.OpenPath(b);
            updated.Path = @"C:\Survey\ridge-b.txt";
            left.Path = @"C:\Survey\ridge.txt";
            var choose = w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                var picker = w.OwnedWindows.OfType<FormWindow>().Single(); var combo = Children<ComboBox>(picker).Single();
                combo.SelectedItem = combo.Items.Cast<ComboBoxItem>().Single(i => i.Tag == left);
                Children<Button>(picker).Single(bt => Equals(bt.Content, Ui.Text["Compare.Run"])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }));
            _ = w.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => command(Ui.Text["Compare.Title"] + "…")));
            await Until(() => w.OwnedWindows.Cast<Window>().Any(win => Children<ListBox>(win).Any()), "compare"); var diff = w.OwnedWindows.Cast<Window>().Single();
            await Render(w, "compare", diff); diff.Close(); await Task.Delay(180);
            await Task.Delay(100);
            var find = new SearchWindow(w, true, false) { ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -12000, Top = 0 }; find.Show();
            var boxes = Children<TextBox>(find.Fields).ToArray(); boxes[0].Text = @"Ridge ([A-L])"; boxes[1].Text = "Station $1";
            Children<CheckBox>(find.Fields).First(c => (string)c.Content == Ui.Text["Search.Regex"]).IsChecked = true;
            Children<Button>(find).First(bt => Equals(bt.Content, Ui.Text["Search.FindAll"])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => Children<ListBox>(find.Fields).Any(lb => lb.Items.Count > 0), "matches"); await Render(w, "regex", find); find.Close();
            // Let focus return from the modeless search UI before opening the JSON tab.
            await w.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            command(Ui.ThemeName("Dark"));
            var data = Path.Combine(temp, "observations.json");
            File.WriteAllText(data, "{\n  \"station\": \"North Ridge\",\n  \"timezone\": \"UTC\",\n  \"readings\": [\n" + string.Join(",\n", Enumerable.Range(1, 18).Select(i => "    {\n      \"time\": \"" + i.ToString("00") + ":15\",\n      \"wind\": " + (8 + i) + ",\n      \"temperature\": " + (7 + i % 4) + ",\n      \"sky\": \"" + (i % 3 == 0 ? "Mist" : "Clear") + "\"\n    }")) + "\n  ]\n}", new UTF8Encoding(false));
            var sh = await w.OpenPath(data); sh.Split("Vertical"); await Task.Delay(250);
            w.Activate(sh);
            var panes = sh.Panes.ToArray();
            await Until(() => w.Current == sh && panes.All(pane => pane.IsVisible && pane.ActualWidth > 0), "split panes");
            panes[0].ScrollToLine(1);
            panes[1].ScrollToLine(84);
            await Render(w, "split");
        }
        static IEnumerable<T> Children<T>(DependencyObject parent)
            where T : DependencyObject
        {
            foreach (var value in LogicalTreeHelper.GetChildren(parent))
            {
                var child = value as DependencyObject;
                if (child == null)
                    continue;
                if (child is T)
                    yield return (T)child;
                foreach (var nested in Children<T>(child))
                    yield return nested;
            }
        }

        static async Task CaptureThemes(string directory)
        {
            var path = Path.Combine(temp, "field-notes.md");
            File.WriteAllText(path, string.Join("\n", new[] {
                "# Aurora field notes", "", "## North ridge", "",
                "A pale green arc formed above the pines just after",
                "midnight. A second band appeared to the east.", "",
                "| Time | Observation |", "| --- | --- |", "| 00:12 | First green arc |",
                "| 00:27 | Second band |", "| 00:41 | Clouds moved in |", "",
                "## Next clear night", "", "- [x] Mark the tripod position",
                "- [ ] Photograph the eastern horizon", "", "> Look for the gap between the two tall pines."
            }), new UTF8Encoding(false));
            foreach (bool dark in new[] { false, true })
            {
                Preferences.Update(p => p.Dark = dark);
                var window = new MainWindow(new string[0])
                {
                    ShowActivated = false,
                    ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -12000,
                    Top = 0,
                    Width = 1400,
                    Height = 900
                };
                window.Show();
                try
                {
                    var sheet = await window.OpenPath(path);
                    var command = Children<MenuItem>(window).Single(m => Equals(m.Header, Ui.Text["Markdown.Preview"]));
                    command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, command));
                    await sheet.MarkdownView.Use(null, null);
                    await Task.Delay(250);
                    var web = Children<Microsoft.Web.WebView2.Wpf.WebView2>(sheet.MarkdownView.Panel).Single();
                    var panel = (FrameworkElement)window.Content;
                    panel.UpdateLayout();
                    var dpi = VisualTreeHelper.GetDpi(panel);
                    var bitmap = new RenderTargetBitmap(
                        (int)Math.Round(panel.ActualWidth * dpi.DpiScaleX), (int)Math.Round(panel.ActualHeight * dpi.DpiScaleY),
                        dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                    bitmap.Render(panel);
                    // The native browser surface is outside WPF's visual tree.
                    using (var stream = new MemoryStream())
                    {
                        await web.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, stream);
                        stream.Position = 0;
                        var preview = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        var overlay = new DrawingVisual();
                        using (var drawing = overlay.RenderOpen())
                            drawing.DrawImage(preview, new Rect(web.TranslatePoint(new Point(), panel), web.RenderSize));
                        bitmap.Render(overlay);
                    }
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using (var file = File.Create(Path.Combine(directory, dark ? "dark.png" : "markdown.png")))
                        encoder.Save(file);
                }
                finally { window.Close(); }
            }
            Preferences.Update(p => p.Dark = false);
        }

        static async Task Until(Func<bool> done, string name)
        {
            for (int i = 0; i < 150; i++)
            {
                if (done())
                    return;
                await Task.Delay(50);
            }

            throw new Exception("Timed out waiting for " + name);
        }

    }
}
