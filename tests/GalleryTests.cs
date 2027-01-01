using EditorIntegration;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace U8Edit
{
    internal static partial class VisualTests
    {
        // Compare with a freshly rendered language menu, not a second copy of the stored image.
        // Ignore small differences at antialiased edges and invert foreground for the dark scenes.
        static BitmapSource Read(string file)
        {
            using (var stream = File.OpenRead(file))
            {
                var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                return new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            }
        }

        static byte[] Pixels(BitmapSource image, Int32Rect region)
        {
            var result = new byte[region.Width * region.Height * 4];
            image.CopyPixels(region, result, region.Width * 4, 0);
            return result;
        }

        static double Similarity(byte[] reference, byte[] actual, bool dark)
        {
            int both = 0, either = 0;
            for (int i = 1; i < reference.Length; i += 4)
            {
                bool a = reference[i] < 148, b = dark ? actual[i] > 128 : actual[i] < 148;
                if (a || b) either++;
                if (a && b) both++;
            }
            return (double)both / Math.Max(either, 1);
        }

        static int ContrastPixels(BitmapSource image, Int32Rect region, bool dark)
        {
            var pixels = Pixels(image, region);
            int total = 0;
            for (int i = 1; i < pixels.Length; i += 4)
                if (dark ? pixels[i] > 140 : pixels[i] < 140) total++;
            return total;
        }

        internal static int Gallery()
        {
            var folder = Path.GetFullPath(Path.Combine(Output, "../../publication/media/desktop"));
            var scenes = new[] { "markdown", "dark", "split", "compare", "encoding", "regex" };
            var scores = UiLocale.All.ToDictionary(l => l.Tag, l => new List<string>());
            const int columns = 6, width = 216, height = 154;
            var bounds = new Rect(0, 0, columns * width, height * Math.Ceiling(UiLocale.All.Count / (double)columns));
            foreach (var scene in scenes)
            {
                var panel = new DrawingVisual();
                using (var dc = panel.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.WhiteSmoke, null, bounds);
                    int n = 0;
                    foreach (var locale in UiLocale.All)
                    {
                        tag = locale.Tag;
                        var image = Read(Path.Combine(folder, tag, scene + ".png"));
                        var live = Read(Path.Combine(Output, tag + "-header.png"));
                        if (image.PixelWidth != 1732 || image.PixelHeight != 1078 ||
                            image.PixelWidth != live.PixelWidth || live.PixelHeight != 35)
                            throw new InvalidOperationException("Use the gallery framing (1732 × 1078 at 125%) for menu comparisons.");
                        bool dark = scene == "dark" || scene == "split";
                        var header = new Int32Rect(120, 0, live.PixelWidth - 120, live.PixelHeight);
                        double match = Similarity(Pixels(live, header), Pixels(image, header), dark);
                        scores[tag].Add(match.ToString("P1", CultureInfo.InvariantCulture));
                        Check(match > 0.84, scene + " menu mismatch " + match.ToString("P1"));
                        // The left editor and the central dialog or right preview must contain visible content.
                        var left = new Int32Rect(40, 85, 270, 440);
                        bool dual = scene == "markdown" || scene == "dark" || scene == "split";
                        var body = dual ? new Int32Rect(890, 90, 780, 850) : new Int32Rect(560, 345, 620, 370);
                        Check(ContrastPixels(image, left, dark) > 400, scene + " editor empty");
                        Check(ContrastPixels(image, body, dark) > 650, scene + " panel empty");

                        int x = n % columns * width, y = n / columns * height;
                        var small = new TransformedBitmap(image, new ScaleTransform(210.0 / image.PixelWidth, 131.0 / image.PixelHeight));
                        dc.DrawImage(small, new Rect(x + 3, y + 20, 210, 131));
                        dc.DrawText(new FormattedText(tag + "   " + scene, CultureInfo.InvariantCulture,
                            FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.Black, 1), new Point(x + 3, y + 2));
                        n++;
                    }
                }
                var overview = new RenderTargetBitmap((int)bounds.Width, (int)bounds.Height, 96, 96, PixelFormats.Pbgra32);
                overview.Render(panel);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(overview));
                using (var file = File.Create(Path.Combine(Output, "gallery-" + scene + ".png"))) encoder.Save(file);
            }
            var report = new List<string> {
                "# u8Edit · Gallery", "", "Menu foreground overlap with WPF render. Also checked for empty editors and panels.",
                "", "| Locale | " + string.Join(" | ", scenes) + " |", "| --- | ---: | ---: | ---: | ---: | ---: | ---: |"
            };
            report.AddRange(scores.Select(row => "| " + row.Key + " | " + string.Join(" | ", row.Value) + " |"));
            report.Add("");
            report.Add($"{checks} checks · {Failures.Count} failures");
            report.AddRange(Failures.Select(issue => "- " + issue));
            File.WriteAllLines(Path.Combine(Output, "gallery.md"), report, new UTF8Encoding(false));
            foreach (var issue in Failures.Take(10)) Console.Error.WriteLine(issue);
            Console.WriteLine("{0} images, {1} failures", scores.Count * scenes.Length, Failures.Count);
            return Failures.Count == 0 ? 0 : 1;
        }
    }
}
