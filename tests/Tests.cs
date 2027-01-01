using System;
using EditorIntegration;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;
using ICSharpCode.AvalonEdit.Document;

namespace U8Edit
{
    internal static class Tests
    {
        static int passed;
        static string temp;
        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception(label);
            passed++;
        }

        static void Reject<T>(Action action, string label)
            where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                passed++;
                return;
            }

            throw new Exception(label);
        }

        [STAThread]
        static int Main(string[] args)
        {
            EmbeddedFiles.RegisterAssemblies();
            if (args.FirstOrDefault() == "--visual")
                return VisualTests.Run(args.Skip(1).ToArray());
            if (args.FirstOrDefault() == "--gallery")
                return VisualTests.Gallery();
            return Run(args);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int Run(string[] args)
        {
            temp = Path.Combine(Path.GetTempPath(), "u8edit-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            Check(Preferences.Store.FileName == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "u8Edit", "settings.xml"), "Default per-user settings location");
            Preferences.Store = new UserSettingsFile("u8Edit", () => UserSettingsFile.ReadXml(Path.Combine(temp, "u8Edit.config.xml")), temp);
            try
            {
                foreach (string name in new[] { "ICSharpCode.AvalonEdit", "BouncyCastle.Cryptography", "Newtonsoft.Json", "DiffPlex",
                    "Microsoft.Web.WebView2.Wpf", "Microsoft.Web.WebView2.Core" })
                    Check(System.Reflection.Assembly.Load(name).Location == "", name + " loaded from the executable");
                Check(EmbeddedFiles.LicenseNotices().Contains("MIT License"), "Embedded license notices");
                LocalizationTests.Run(Check);
                CatalogTests.Run(Check);
                Files();
                EncodingChecks();
                Tools();
                Encryption();
                Folders();
                Settings();
                var chars = new TextDocument(" \u00A0\u200B\U0001F600\t");
                Check(CharacterInfo.Describe(chars, 1, TextFormat.Utf8).Contains("NO-BREAK SPACE\nU+00A0") &&
                      CharacterInfo.Describe(chars, 1, TextFormat.Utf8).EndsWith("C2 A0"), "Non-breaking space and UTF-8 bytes");
                Check(CharacterInfo.Describe(chars, 2, TextFormat.Utf8).Contains("ZERO WIDTH SPACE"), "Zero-width space");
                Check(CharacterInfo.Describe(chars, 4, TextFormat.Utf8).Contains("GRINNING FACE\nU+1F600"), "Low surrogate at caret");
                Check(CharacterInfo.Describe(chars, 5, TextFormat.Utf8).Contains("CHARACTER TABULATION"), "Control alias");
                Check(CharacterInfo.Describe(chars, 1, new TextFormat(Encoding.GetEncoding(1252))).EndsWith("A0") &&
                      CharacterInfo.Describe(chars, 3, new TextFormat(Encoding.ASCII)).Contains("Cannot represent"), "Save encoding");
                Check(CharacterInfo.Describe(chars, chars.TextLength, TextFormat.Utf8) == "End of document", "EOF inspection");
                if (args.Contains("--ui"))
                    Gui();
                Console.WriteLine(passed + " checks passed.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
            finally
            {
                Directory.Delete(temp, true);
            }
        }

        static void Files()
        {
            try
            {
                Ui.Initialize("fr");
                var line = Endings.Count("Une seule ligne");
                Check(line.StatusLabel("\n") == "LF" && line.StatusLabel("\r\n") == "CRLF" &&
                      Endings.Count("a\rb\nc").StatusLabel("\n") == Ui.Text["Ending.Mixed"],
                      "Line ending defaults are independent of translated labels");
            }
            finally { Ui.Initialize(UiLocale.Reference.Tag); }
            string path = Path.Combine(temp, "sample.txt");
            foreach (var f in TextFormat.Choices)
            {
                string sample = f.Encoding.CodePage == 20127 ? "abc\r\n2\n3\rEND\t " : "café\r\n2\n3\rEND\t ";
                if (f.Encoding.CodePage == 932)
                    sample = "日本語\r\n2\n3\rEND\t ";
                byte[] original = f.Prefix.Concat(f.Encoding.GetBytes(sample)).ToArray();
                File.WriteAllBytes(path, original);
                var disk = DiskFile.Read(path, f);
                Check(disk.Text == sample && disk.Endings.Label == "Mixed", "Mixed endings and explicit decoding");
                DiskFile.Save(path, new StringTextSource(disk.Text), disk.Format, disk.Hash);
                Check(File.ReadAllBytes(path).SequenceEqual(original), "Byte-exact save " + f.Name);
            }

            var b = TextFormat.Utf8;
            File.WriteAllText(path, "a\r\nb\nc", b.Encoding);
            var baseline = DiskFile.Read(path);
            Reject<EncoderFallbackException>(() => DiskFile.Save(path, new StringTextSource("🚀"), new TextFormat(Encoding.ASCII), baseline.Hash), "Lossy save accepted");
            Check(File.ReadAllText(path) == "a\r\nb\nc", "Original changed after failed encode");
            File.WriteAllText(path, "external");
            Reject<IOException>(() => DiskFile.Save(path, new StringTextSource("bad"), b, baseline.Hash), "Stale save accepted");
            Check(File.ReadAllText(path) == "external", "External data overwritten");
            File.WriteAllBytes(path, new byte[] { 0xc3, 0x28 });
            Reject<DecoderFallbackException>(() => DiskFile.Read(path, b), "Invalid UTF-8 accepted");
            File.WriteAllBytes(path, new byte[0]);
            var empty = DiskFile.Read(path);
            foreach (var encoding in new[]
            {
                Encoding.UTF8,
                Encoding.Unicode,
                Encoding.BigEndianUnicode,
                Encoding.UTF32,
                new UTF32Encoding(true, true)
            }

            )
            {
                File.WriteAllBytes(path, encoding.GetPreamble().Concat(encoding.GetBytes("a😀\n")).ToArray());
                var d = DiskFile.Read(path);
                Check(d.Format.Encoding.CodePage == encoding.CodePage && d.Format.Bom && d.Text == "a😀\n", "BOM detection");
                var firstWrite = DiskFile.ReadAppend(path, empty) ?? DiskFile.Read(path);
                Check(firstWrite.Text == d.Text && firstWrite.Format.Name == d.Format.Name,
                    "Tail from empty file should match opening " + d.Format.Name);
            }

            string longText = new string ('x', 16383) + "😀" + new string ('y', 32768);
            string longPath = Path.Combine(temp, "long.txt");
            DiskFile.Save(longPath, new StringTextSource(longText), TextFormat.Utf8, null);
            Check(File.ReadAllText(longPath) == longText, "Surrogate pair across streaming buffer");
            string log = Path.Combine(temp, "tail.log");
            File.WriteAllText(log, "start\r", new UTF8Encoding(false));
            var prefix = DiskFile.Read(log);
            using (var writer = new FileStream(log, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
            {
                var part = Encoding.UTF8.GetBytes("\n€");
                writer.Write(part, 0, 2);
                writer.Flush();
                Reject<DecoderFallbackException>(() => DiskFile.ReadAppend(log, prefix), "Partial UTF-8 appeared as corrupted text");
                writer.Write(part, 2, 2);
                writer.Flush();
                var delta = DiskFile.ReadAppend(log, prefix);
                Check(delta.Text == "\n€" && delta.Hash.SequenceEqual(DiskFile.HashFile(log)), "Tail append with active writer and split code point");
            }

            var beforeMarker = DiskFile.Read(log);
            File.AppendAllText(log, "\uFEFFmore", new UTF8Encoding(false));
            Check(DiskFile.ReadAppend(log, beforeMarker).Text == "\uFEFFmore", "Tail preserves an embedded U+FEFF");
            File.WriteAllText(log, "rewritten and longer", new UTF8Encoding(false));
            Check(DiskFile.ReadAppend(log, prefix) == null, "Rewritten prefix detected");
            string shared = Path.Combine(temp,"concurrent.txt");
            File.WriteAllText(shared,"original");
            var expected = DiskFile.HashFile(shared);
            int saved = 0, rejected = 0;
            Parallel.For(0, 4, i =>
            {
                try
                {
                    DiskFile.Save(shared,new StringTextSource("edit "+i),TextFormat.Utf8,expected);
                    Interlocked.Increment(ref saved);
                }
                catch (IOException) { Interlocked.Increment(ref rejected); }
            });
            Check(saved == 1 && rejected == 3, "Concurrent stale saves are rejected");
        }

        static void EncodingChecks()
        {
            var ascii = new TextFormat(Encoding.ASCII);
            var western = new TextFormat(Encoding.GetEncoding(1252));
            var japanese = new TextFormat(Encoding.GetEncoding(932));
            var sample = new StringTextSource("é\r\n€\n日\r🚀🚀");
            Check(EncodingReport.Scan(new StringTextSource(""), ascii).Count == 0, "Empty document is encodable");
            Check(EncodingReport.Scan(sample, ascii).Offsets.SequenceEqual(new[] { 0, 3, 5, 7, 9 }),
                "Each unsupported character has one offset, including repeated surrogate pairs");
            Check(EncodingReport.Scan(sample, western).Offsets.SequenceEqual(new[] { 5, 7, 9 }),
                "Windows-1252 can represent accents and the euro sign");
            Check(EncodingReport.Scan(new StringTextSource("日本🚀語"), japanese).Offsets.SequenceEqual(new[] { 2 }),
                "Shift-JIS offsets refer to characters, not bytes");
            Reject<EncoderFallbackException>(() => ascii.Encoding.GetBytes("é"), "Check weakened strict encoding");

            var boundary = new StringTextSource(new string('x', 16383) + "🚀a🚀");
            foreach (var format in new[] { ascii, western, japanese })
            {
                var report = EncodingReport.Scan(boundary, format);
                Check(report.Offsets.SequenceEqual(new[] { 16383, 16386 }),
                    format.Name + " pair across a buffer boundary: " + string.Join(", ", report.Offsets));
            }
            foreach (var format in new[] { TextFormat.Utf8, new TextFormat(Encoding.Unicode, true),
                new TextFormat(Encoding.UTF32), new TextFormat(Encoding.GetEncoding("GB18030")) })
            {
                Check(EncodingReport.Scan(boundary, format).Count == 0, "Valid Unicode across buffers in " + format.Name);
                var report = EncodingReport.Scan(new StringTextSource("😀\uDC00x\uD800"), format);
                Check(report.Offsets.SequenceEqual(new[] { 2, 4 }),
                    format.Name + " unpaired surrogates: " + string.Join(", ", report.Offsets));
            }
            var many = EncodingReport.Scan(new StringTextSource(new string('é', 50000)), ascii);
            Check(many.Count == 50000 && many.Offsets.SequenceEqual(Enumerable.Range(0, 2000)),
                "Only the displayed results are capped");
            Check(CharacterInfo.Describe(new TextDocument("\uD800"), 0, TextFormat.Utf8).Contains("Unpaired surrogate\nU+D800"),
                "Report malformed text without trying to display an invalid character");
        }

        static void Tools()
        {
            Func<string, string, string> run = (op, text) => Transforms.Run(op, text, 4);
            Check(run("Remove duplicate lines", "b\r\na\nb") == "b\r\na", "Duplicate final line");
            Check(run("Sort ascending", "b\r\na\n") == "a\r\nb\n", "Sort preserves terminators");
            Check(run("Remove empty lines", "\r\na\r\n\r\nb") == "a\r\nb", "Empty lines");
            Check(run("Tabs to spaces", "a\tb") == "a   b" && run("Spaces to tabs", "a   b") == "a\tb", "Tab stops");
            Check(Transforms.Run("Tabs to spaces", "\tx\n\ty\r\tz", 3, initialColumn: 2) == " x\n   y\r   z",
                "Only the first selected line starts partway through a tab stop");
            Check(Transforms.Run("Spaces to tabs", "    x", 4, initialColumn: 1) == "\t x",
                "Spaces after the next tab stop are preserved");
            Check(run("Trim trailing whitespace", "a \r\n b\t") == "a\r\n b", "Trailing whitespace");
            const string original = "{\"n\":1.000000000000000000000000001e+32,\"n\":2,\"s\":\"\\\\\\\"\",\"a\":[true,null]}";
            Check(run("Minify JSON", run("Format JSON", original)) == original, "Lossless JSON tokens");
            foreach (var bad in new[]
            {
                "[1,]",
                "{]",
                "{\"x\":}",
                "true true",
                "[01]",
                "",
                "\"\t\""
            }

            )
                Reject<FormatException>(() => run("Format JSON", bad), "Invalid JSON " + bad);
            Check(run("Unescape JSON string", run("Escape JSON string", "a\n\"😀")) == "a\n\"😀", "JSON string round trip");
            Check(run("Base64 decode", run("Base64 encode", "Δ🎈")) == "Δ🎈", "Base64 UTF-8");
            Check(run("URL decode", run("URL encode", "/a+b &😀")) == "/a+b &😀", "URL UTF-8");
            Reject<DecoderFallbackException>(() => run("URL decode", "%FF"), "Malformed UTF-8 URL accepted");
            Reject<System.Xml.XmlException>(() => run("Format XML", "<!DOCTYPE r><r/>"), "XML DTD accepted");
            foreach (string op in new[] { "Minify XML", "Format XML" })
            {
                Check(run(op, "<r><i/> <b/> mixed</r>") == "<r><i /> <b /> mixed</r>", op + " preserves mixed content");
                Check(run(op, "<p><b>A</b>&#xA0;<i>B</i></p>") == "<p><b>A</b>\u00A0<i>B</i></p>",
                    op + " preserves a nonbreaking space between elements");
                const string spaced = "<p>\u2003<b>A</b> <i>B</i></p>";
                Check(run(op, spaced) == spaced, op + " preserves Unicode and ordinary spaces in mixed content");
                const string cdata = "<p><a /><![CDATA[ ]]><b /></p>";
                Check(run(op, cdata) == cdata, op + " preserves whitespace-only CDATA");
                const string preserved = "<r xml:space=\"preserve\"><p><a /> <b /></p></r>";
                Check(run(op, preserved) == preserved, op + " respects inherited xml:space");
            }

            const string layout = "<r> \t<a/> \r\n <b/> </r>";
            Check(run("Minify XML", layout) == "<r><a /><b /></r>", "Minify XML removes indentation");
            Check(run("Format XML", layout) == "<r>\r\n  <a />\r\n  <b />\r\n</r>", "Format XML normalizes indentation");
        }

        static void Encryption()
        {
            var o = new CryptoOptions
            {
                Secret = "pässword",
                Salt = "00112233445566778899aabbccddeeff",
                IV = new string ('0', 24),
                OutputFormat = "Hex",
                Iterations = 4096
            };
            string cipher = Crypto.Transform("café 🚀", o, true);
            Check(cipher == "DEDE93D8E2598675060F" && o.Tag == "2D52DAE70CA1724D78F25F10E34C1959", "Independent Node/OpenSSL AES-GCM/PBKDF2 vector");
            Check(Crypto.Transform(cipher, o, false) == "café 🚀", "GCM round trip");
            o.Tag = new string ('0', 32);
            Reject<FormatException>(() => Crypto.Transform(cipher, o, false), "Wrong tag accepted");
            o = new CryptoOptions
            {
                Algorithm = "Triple DES",
                Secret = "0123456789abcdeffedcba987654321089abcdef01234567",
                KeyMode = "Raw key",
                KeyFormat = "Hex",
                OutputFormat = "Hex",
                IV = new string ('0', 16)
            };
            Check(Crypto.Transform("café 🚀", o, true) == "CB72A71B1986C1FBB60FB401DA6094A2", "OpenSSL 3DES vector");
            foreach (string algo in CryptoOptions.Algorithms)
            {
                var p = new CryptoOptions
                {
                    Algorithm = algo,
                    Iterations = 1000,
                    Secret = "sample password"
                };
                var a = Crypto.Transform("a\nb", p, true);
                Check(Crypto.Transform(a, p, false) == "a\nb", "Round trip " + algo);
                Check(p.Salt.Length == 32 && p.IV.Length == p.IvSize * 2, "Generated parameters");
            }

            Reject<FormatException>(() => Crypto.Transform("abc", new CryptoOptions { KeyMode = "Raw key", KeyFormat = "Hex", Secret = "ab" }, true), "Invalid AES key");
            var aad = new CryptoOptions
            {
                KeyMode = "Raw key",
                KeyFormat = "Hex",
                Secret = new string ('a', 64),
                AssociatedData = "ABCD",
                TagBytes = 12
            };
            string authenticated = Crypto.Transform("data", aad, true);
            Check(aad.Tag.Length == 24 && Crypto.Transform(authenticated, aad, false) == "data", "AAD and truncated tag");
            aad.AssociatedData = "ABCE";
            Reject<FormatException>(() => Crypto.Transform(authenticated, aad, false), "Modified AAD accepted");
        }

        static async Task NewEditorWorkflows(MainWindow w)
        {
            Action<string> command = header =>
            {
                var item = Children<MenuItem>(w).Single(m => Equals(m.Header, header));
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, item));
            };
            command("_New");
            var left = w.Current;
            left.Doc.Text = "a\tb\tc\r\n\td";
            left.Select(3, 5);
            command("Tabs to spaces");
            await Until(() => !left.Doc.Text.Contains("b\t"), "selected tab expansion");
            Check(left.Doc.Text == "a\tb   c\r\n    d", "Tab expansion respects the preceding tab and resets after CRLF");
            left.Select(3, 3);
            command("Spaces to tabs");
            await Until(() => left.Doc.Text.Contains("b\t"), "selected space compression");
            Check(left.Doc.Text == "a\tb\tc\r\n    d", "Tab compression uses the selection's column and leaves other lines alone");
            left.Active.Undo();
            Check(left.Doc.Text == "a\tb   c\r\n    d", "One undo restores the converted selection");
            left.Doc.Text = "typo one typo two typo";
            left.Active.CaretOffset = 0;
            command("_Find…");
            var field = Children<TextBox>(w).Single(t =>
                System.Windows.Automation.AutomationProperties.GetName(t) == "Find text");
            field.Text = "typo";
            command("Find next");
            Check(left.Active.SelectionStart == 0 && left.Active.SelectedText == "typo", "Inline Find selects a match");
            left.Active.SelectedText = "corrected";
            command("Find next");
            Check(left.Active.SelectionStart == 14 && left.Active.SelectedText == "typo", "F3 search resumes after a longer edit");
            command("Find previous");
            Check(left.Active.SelectionStart == 23, "Previous match wraps");
            int caret = left.Active.CaretOffset;
            Children<Button>(w).First(b => b.IsVisible && Equals(b.Content, "Close"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(left.Active.CaretOffset == caret && !field.IsVisible, "Closing Find preserves the live caret");

            command("_New");
            var right = w.Current;
            right.Doc.Text = "comparison draft";
            var choose = w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                var dialog = w.OwnedWindows.OfType<FormWindow>().Single();
                var choices = Children<ComboBox>(dialog).Single();
                var other = choices.Items.Cast<ComboBoxItem>().Single(i => i.Tag == left);
                choices.SelectedItem = other;
                Children<Button>(dialog).Single(btn => Equals(btn.Content, "Compare")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }));
            command("Compare files…");
            await choose.Task;
            await Until(() => w.OwnedWindows.Cast<Window>().Any(win => Children<ListBox>(win).Any()), "comparison result");
            var result = w.OwnedWindows.Cast<Window>().Single();
            var lines = Children<ListBox>(result).Single().Items.Cast<object>().Select(d => (string)d.GetType().GetProperty("Text").GetValue(d)).ToArray();
            Check(lines.Contains(right.Doc.Text) && lines.Contains(left.Doc.Text), "Both unsaved untitled buffers are compared");
            result.Close();
            await Task.Delay(20);

            Action openFolder = () => command("Open _folder…");
            await UseFolderPicker(w, openFolder, temp);
            var tree = Children<TreeView>(w).Single();
            var root = (TreeViewItem)tree.Items[0];
            Check(tree.IsVisible && Equals(root.Tag, temp), "Selected folder opens in the pane");
            await UseFolderPicker(w, openFolder, null);
            Check(tree.IsVisible && tree.Items[0] == root, "Cancelling keeps the current folder");
            await EncodingWorkflows(w, command);
        }

        static async Task EncodingWorkflows(MainWindow w, Action<string> command)
        {
            string path = Path.Combine(temp, "western.txt");
            var western = new TextFormat(Encoding.GetEncoding(1252));
            var original = western.Encoding.GetBytes("café\r\n");
            File.WriteAllBytes(path, original);
            var sheet = await w.OpenPath(path, western);
            string title = "Check save encoding — " + sheet.Name;

            async Task<FormWindow> Dialog(string menu, string caption)
            {
                // Queue the command so we can interact with its modal dialog.
                if (menu != null)
                    _ = w.Dispatcher.BeginInvoke(new Action(() => command(menu)));
                await Until(() => w.OwnedWindows.OfType<FormWindow>().Any(d => d.Title == caption), caption);
                return w.OwnedWindows.OfType<FormWindow>().Single(d => d.Title == caption);
            }

            async Task Click(FormWindow dialog, string button)
            {
                Children<Button>(dialog).Single(b => Equals(b.Content, button)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Yield();
            }

            async Task Change(string encoding)
            {
                var picker = await Dialog("Change encoding…", "Change save encoding");
                Children<ComboBox>(picker).Single().Text = encoding;
                await Click(picker, "OK");
            }

            var clean = await Dialog("Check save encoding…", title);
            bool compatible = Children<TextBlock>(clean.Fields).Any(b => b.Text.Contains("can encode every character"));
            await Click(clean, "Close");
            Check(compatible && !sheet.Dirty, "Checking a compatible document keeps its save point");

            sheet.Doc.Insert(sheet.Doc.TextLength, "AΔ🚀\rÉ\n🚀");
            string edited = sheet.Doc.Text;
            sheet.Select(0, 1);
            var check = await Dialog("Check save encoding…", title);
            var results = Children<ListBox>(check.Fields).Single();
            string[] labels = results.Items.Cast<string>().ToArray();
            results.SelectedIndex = 1;
            await Click(check, "Go to character");
            Check(labels.Length == 3 && labels[0].StartsWith("Ln 2, Col 2") && labels[1].StartsWith("Ln 2, Col 3") &&
                labels[1].Contains("ROCKET") && labels[1].Contains("U+1F680") && labels[2].StartsWith("Ln 4, Col 1"),
                "Report covers the whole document with mixed line endings and Unicode names");
            Check(sheet.Active.SelectionStart == 8 && sheet.Active.SelectedText == "🚀", "Navigate to the complete surrogate pair");

            command("Dark");
            var failed = await Dialog("_Save", title);
            bool blocked = Children<TextBlock>(failed.Fields).Any(b => b.Text.Contains("not saved"));
            await Click(failed, "Close");
            command("Light");
            Check(blocked && sheet.Dirty && !sheet.Busy && sheet.Active.SelectedText == "🚀" &&
                sheet.Doc.Text == edited && File.ReadAllBytes(path).SequenceEqual(original), "Failed save preserves bytes, selection and edits");

            await Change("20127");
            var rejected = await Dialog(null, title);
            int count = Children<ListBox>(rejected.Fields).Single().Items.Count;
            await Click(rejected, "Close");
            Check(count == 5 && sheet.Format == western && sheet.Doc.Text == edited, "Rejected encoding reports the proposed code page");
            await Change("UTF-8 BOM");
            await Until(() => sheet.Format.Name == "UTF-8 BOM", "compatible encoding change");
            command("_Undo");
            Check(sheet.Format == western && sheet.Doc.Text == edited, "Compatible change is one undo step");
            command("_Redo");
            command("_Save");
            await Until(() => !sheet.Dirty, "save after changing encoding");
            Check(File.ReadAllBytes(path).SequenceEqual(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(edited))),
                "Saving with a compatible encoding preserves all characters, line endings and the chosen BOM");
        }

        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr window, uint command);

        [DllImport("user32.dll")]
        static extern IntPtr GetDlgItem(IntPtr dialog, int id);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool SetDlgItemText(IntPtr dialog, int id, string text);

        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        static async Task UseFolderPicker(Window owner, Action open, string path)
        {
            var ownerHandle = new System.Windows.Interop.WindowInteropHelper(owner).Handle;
            var showing = owner.Dispatcher.InvokeAsync(open);
            await Task.Run(async () =>
            {
                IntPtr popup = IntPtr.Zero;
                await Until(() =>
                {
                    popup = GetWindow(ownerHandle, 6); // GW_ENABLEDPOPUP
                    return popup != IntPtr.Zero && popup != ownerHandle;
                }, "owned folder picker");
                try
                {
                    const int folderName = 0x480; // edt1 in the Windows common dialog
                    await Until(() => IsWindowVisible(GetDlgItem(popup, folderName)), "visible folder name field");
                    if (path != null && !SetDlgItemText(popup, folderName, path))
                        throw new Exception("Could not fill the folder name field");
                    int button = path == null ? 2 : 1; // IDCANCEL / IDOK
                    IntPtr control = GetDlgItem(popup, button);
                    PostMessage(control, 0x00F5, IntPtr.Zero, IntPtr.Zero); // BM_CLICK
                    await Until(() => showing.Task.IsCompleted, "folder picker to close");
                }
                catch
                {
                    PostMessage(popup, 0x0010, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE
                    throw;
                }
            });
            await showing.Task;
        }

        static void Folders()
        {
            var outline = Outline.Parse("# One\nA\n## Two\nB\n~~~md\n# literal\n~~~\n# Three\nC\n", true, CancellationToken.None);
            Check(outline.Headings.Count == 3 && outline.Folds.Count == 3, "Markdown nested folding and fenced content");
            Check(outline.Folds[0].EndOffset == outline.Folds[1].EndOffset, "Heading scopes");
            Check(Outline.Parse("# C#\n", true, CancellationToken.None).Headings[0].Title == "C#", "Literal trailing hash in heading");
            Check(Outline.Parse("{\r\n\"x\": [\n1\n]\n}", false, CancellationToken.None).Folds.Count == 2, "Nested code folding");
            var cf = Preview.ClipboardHtml("<b>é🚀</b>");
            var bytes = Encoding.UTF8.GetBytes(cf);
            var lines = cf.Split('\n');
            int start = int.Parse(lines[3].Split(':')[1]), end = int.Parse(lines[4].Split(':')[1]);
            Check(Encoding.UTF8.GetString(bytes, start, end - start) == "<b>é🚀</b>", "Unicode clipboard byte offsets");
        }

        static void Settings()
        {
            string legacy = Path.Combine(temp, "u8Edit.config.xml");
            File.WriteAllText(legacy, "<u8Edit><fontFamily>Arial</fontFamily><fontSize>14</fontSize><theme>Sepia</theme>" +
                "<tabWidth>8</tabWidth><recentFiles><file>old.txt</file></recentFiles></u8Edit>");
            var imported = Preferences.Load();
            Check(imported.Font == "Arial" && imported.Size == 14 && imported.ThemeName == "Sepia" && imported.Tab == 8 &&
                imported.Recent.SequenceEqual(new[] { "old.txt" }) && File.Exists(Preferences.Store.FileName), "Import portable preferences and history");
            File.WriteAllText(legacy, "<u8Edit><theme>Dark</theme></u8Edit>");
            Check(Preferences.Load().ThemeName == "Sepia", "Existing profile takes precedence over portable preferences");
            for (int i = 0; i < 23; i++)
                Preferences.Remember("example" + i);
            Preferences.Remember("example4");
            var p = Preferences.Load();
            Check(p.Recent.Count == 20 && p.Recent[0] == "example4", "MRU order and cap");
            var root = XElement.Load(Preferences.Store.FileName);
            Check(root.Elements().Select(x => x.Name.LocalName).SequenceEqual(new[] { "fontFamily", "fontSize", "theme", "tabWidth", "recentFiles" }), "Five settings only");
            Check(p.UiLanguage == null, "Old profiles default to automatic language");
            Preferences.SaveLanguage(UiLocale.Resolve("pa-Arab"));
            Preferences.Remember("example4");
            p = Preferences.Load();
            Check(p.UiLanguage == "pa-Arab" && p.ThemeName == "Sepia" && p.Recent.Count == 20 &&
                p.Font == "Arial" && p.Size == 14 && p.Tab == 8, "Saving history keeps language and editor settings");
            root = XElement.Load(Preferences.Store.FileName);
            var packaged = new UserSettingsFile("u8Edit", null, temp, "TestFamily");
            Check(packaged.FileName == Path.Combine(temp, "Packages", "TestFamily", "LocalState", "settings.xml") &&
                  XElement.DeepEquals(root, packaged.Load()), "Package imports the portable profile");
            packaged.Update(s => { s.SetElementValue("theme", "Dark"); return s; });
            Check(Preferences.Load().ThemeName == "Sepia" && (string)packaged.Load().Element("theme") == "Dark",
                "Package settings stay independent");
            Preferences.SaveLanguage(null);
            Check(Preferences.Load().UiLanguage == null && XElement.Load(Preferences.Store.FileName).Element("uiLanguage") == null &&
                (string)packaged.Load().Element("uiLanguage") == "pa-Arab", "Reset language independently of package");
            File.Delete(packaged.FileName);
            Check(packaged.Load() == null, "Resetting the packaged copy does not reimport portable settings");
            File.Delete(Preferences.Store.FileName);
            p = Preferences.Load();
            Check(p.Font == "Consolas" && !p.Dark && p.Tab == 4 && p.Recent.Count == 0, "Reset defaults");
        }

        static async Task DragTabs(MainWindow window, TabControl tabs, ScrollViewer viewport)
        {
            var drag = window.TabDrag;
            var marker = (Border)tabs.Template.FindName("TabInsertion", tabs);
            var selected = window.Current;
            var other = window.Sheets[1];
            double width = selected.Tab.ActualWidth, y = selected.Tab.ActualHeight / 2;
            Point At(double x) => new Point(x, y);
            void Begin(Sheet sheet)
            {
                var header = (Panel)sheet.Tab.Header;
                var start = sheet.Tab.TranslatePoint(At(35), viewport);
                Check(drag.Begin(header, start), "Capture a tab by its header");
            }
            void Move(Sheet sheet, int gap)
            {
                Begin(sheet);
                var point = At(gap * width);
                drag.Move(point);
                Check(marker.IsVisible, "Display the insertion marker while dragging");
                drag.Drop(point);
                window.UpdateLayout();
            }
            var close = Children<Button>((Panel)selected.Tab.Header).Single();
            Check(!drag.Begin(close, At(130)), "Close buttons do not start a drag");
            Begin(other);
            drag.Drop(At(width + 36));
            Check(window.Current == other && window.Sheets[1] == other, "Small pointer movements still select the clicked tab");
            Begin(selected);
            drag.Drop(At(35));
            selected.Doc.Insert(0, "edit");
            selected.Select(1, 2);
            Move(selected, 3);
            Check(window.Current == selected && window.Sheets[2] == selected && selected.Dirty &&
                  selected.Active.SelectedText == "di", "Moving the active tab retains the document, selection and edits");
            Move(other, 3);
            Check(window.Current == selected && window.Sheets[1] == selected && window.Sheets[2] == other,
                "Moving an inactive tab across the selected tab keeps the same document active");
            Move(selected, 0);
            Check(window.Sheets[0] == selected && window.Current == selected, "Move a tab to the start");
            selected.Active.Undo();
            Check(!selected.Dirty && selected.Doc.TextLength == 0, "Undo still edits the moved document");
            var order = window.Sheets;
            Begin(selected);
            drag.Move(At(width * 2));
            drag.Cancel();
            drag.Drop(At(width * 2));
            Begin(selected);
            drag.Move(At(width * 2));
            drag.Drop(new Point(width * 2, y + viewport.ActualHeight));
            Check(window.Sheets.SequenceEqual(order) && !marker.IsVisible, "Cancelling or dropping below the tab bar preserves order");
            Begin(selected);
            drag.Move(At(width * 2));
            ((Border)tabs.Template.FindName("TabRow", tabs)).ReleaseMouseCapture();
            drag.Drop(At(width * 2));
            Check(window.Sheets.SequenceEqual(order) && !marker.IsVisible, "Losing capture cancels the reorder");
            Begin(selected);
            int visible = (int)Math.Round(viewport.ActualWidth / width);
            var edge = At(viewport.ActualWidth - 4);
            drag.Move(edge);
            await Until(() => viewport.HorizontalOffset > 0, "scroll right during drag");
            drag.Drop(edge);
            window.UpdateLayout();
            Check(Array.IndexOf(window.Sheets, selected) >= visible && selected == window.Current,
                "Drop at a position previously hidden to the right");
            Begin(selected);
            drag.Move(At(2));
            await Until(() => viewport.HorizontalOffset == 0, "scroll left during drag");
            drag.Drop(At(2));
            window.UpdateLayout();
            Check(window.Current == selected && window.Sheets.SequenceEqual(order), "Drag back across the left edge");
        }

        static async Task TabOverflow(MainWindow window, TabControl tabs)
        {
            double width = window.Width;
            var first = window.Current;
            double rowHeight = first.Tab.ActualHeight;
            for (int i = 0; i < 12; i++)
                System.Windows.Input.ApplicationCommands.New.Execute(null, window);
            var last = window.Current;
            await window.Dispatcher.InvokeAsync(() => window.UpdateLayout(), DispatcherPriority.ApplicationIdle);
            Check(window.Sheets.All(s => s.Tab.TranslatePoint(new Point(), tabs).Y < rowHeight),
                "Many open files keep a single row of tabs");

            var left = (Button)tabs.Template.FindName("ScrollTabsLeft", tabs);
            var right = (Button)tabs.Template.FindName("ScrollTabsRight", tabs);
            var more = (Button)tabs.Template.FindName("AllOpenFiles", tabs);
            var viewport = (ScrollViewer)tabs.Template.FindName("TabViewport", tabs);
            bool Visible(Sheet s)
            {
                double x = s.Tab.TranslatePoint(new Point(), viewport).X;
                return x >= -0.5 && x + s.Tab.ActualWidth <= viewport.ActualWidth + 0.5;
            }
            Check(left.IsVisible && left.IsEnabled && !right.IsEnabled && Visible(last), "Newest tab is fully visible at the right edge");
            double end = viewport.HorizontalOffset;
            left.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => viewport.HorizontalOffset < end, "scroll tabs left");
            Check(right.IsEnabled && window.Current == last && Math.Abs(end - viewport.HorizontalOffset - last.Tab.ActualWidth) < 0.5,
                "Left arrow scrolls one tab without switching documents");
            right.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => Visible(last) && !right.IsEnabled, "scroll tabs right");

            bool Wheel(UIElement target, int delta)
            {
                var wheel = new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, delta)
                {
                    RoutedEvent = System.Windows.Input.Mouse.PreviewMouseWheelEvent
                };
                target.RaiseEvent(wheel);
                return wheel.Handled;
            }
            Check(!Wheel(last.Active, 120), "Tab strip leaves editor wheel events alone");
            Check(Wheel(last.Tab, 60), "Tab header handles the wheel");
            await window.Dispatcher.InvokeAsync(() => window.UpdateLayout(), DispatcherPriority.ApplicationIdle);
            Check(viewport.HorizontalOffset == end, "Partial wheel movement waits for a full notch");
            Wheel(last.Tab, 60);
            Wheel(viewport, 120);
            Wheel(viewport, 120);
            await Until(() => viewport.HorizontalOffset == end - 3 * last.Tab.ActualWidth, "three rapid wheel steps left");
            Check(window.Current == last && right.IsEnabled, "Scrolling tabs keeps the active document");
            Wheel(right, -240);
            await Until(() => viewport.HorizontalOffset == end - last.Tab.ActualWidth, "wheel down over the arrow scrolls two tabs right");
            Wheel(viewport, 2400);
            await Until(() => Visible(first) && !left.IsEnabled, "wheel stops at first tab");
            Wheel(viewport, -2400);
            await Until(() => Visible(last) && !right.IsEnabled, "wheel stops at last tab");

            async Task<MenuItem[]> OpenList()
            {
                more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Until(() => more.ContextMenu.IsVisible && more.ContextMenu.Items.Count == tabs.Items.Count, "open file list");
                return more.ContextMenu.Items.Cast<MenuItem>().ToArray();
            }
            Check(more.IsVisible && !Visible(first), "Overflow menu is available when the first tab is hidden");
            var items = await OpenList();
            Check(items.Select(i => i.Header).SequenceEqual(window.Sheets.Select(s => s.Name)) &&
                items.Single(i => i.IsChecked) == items.Last(), "List includes every tab in order and checks only the active one");
            items.First().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            more.ContextMenu.IsOpen = false;
            await Until(() => window.Current == first && Visible(first) && !left.IsEnabled && right.IsEnabled, "reveal selected hidden tab");
            await DragTabs(window, tabs, viewport);
            items = await OpenList();
            Check(items.Select(i => i.Header).SequenceEqual(window.Sheets.Select(s => s.Name)) && items.First().IsChecked,
                "File list follows the new tab order and selection");
            more.ContextMenu.IsOpen = false;
            window.Activate(last);
            await Until(() => Visible(last), "reveal last tab");
            window.Width = window.MinWidth;
            await window.Dispatcher.InvokeAsync(() => window.UpdateLayout(), DispatcherPriority.ApplicationIdle);
            Check(Visible(last) && left.IsVisible && !right.IsEnabled, "Narrowing the window keeps the selected tab visible");
            System.Windows.Input.ApplicationCommands.New.Execute(null, window);
            var added = window.Current;
            await Until(() => added.Tab.ActualWidth > 0 && Visible(added) && !right.IsEnabled, "reveal a newly opened tab");
            window.CloseSheet(added);
            await Until(() => Visible(last) && !right.IsEnabled, "keep the last tab in view after closing a file");

            string path = Path.Combine(temp, "same_name.txt");
            string other = Path.Combine(Directory.CreateDirectory(Path.Combine(temp, "other")).FullName, "same_name.txt");
            File.WriteAllText(path, "one");
            File.WriteAllText(other, "two");
            var original = await window.OpenPath(path);
            await window.OpenPath(other);
            items = await OpenList();
            var duplicates = items.Where(i => Equals(i.Header, "same__name.txt")).ToArray();
            Check(duplicates.Length == 2 && Equals(duplicates[0].ToolTip, path) && Equals(duplicates[1].ToolTip, other) &&
                duplicates[1].IsChecked && items.All(i => !Equals(i.Header, added.Name)), "Reopened list updates paths, check mark and closed files");
            duplicates[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            more.ContextMenu.IsOpen = false;
            await Until(() => window.Current == original && Visible(original), "select the correct same-named file");
            foreach (var sheet in window.Sheets.Skip(1))
                window.CloseSheet(sheet);
            window.Width = width;
            await Until(() => !left.IsVisible && !right.IsVisible && !more.IsVisible && Visible(first), "hide overflow controls when all files fit");
            Wheel(first.Tab, -120);
            Check(window.Current == first && viewport.HorizontalOffset == 0, "Wheel leaves a single tab in place");
        }

        static void Gui()
        {
            var app = new Application();
            Exception failure = null;
            var w = new MainWindow(new string[0])
            {
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -12000,
                Top = 0
            };
            w.ContentRendered += async (s, e) =>
            {
                try
                {
                    var sheet = w.Current;
                    var area = SystemParameters.WorkArea;
                    Check(w.Width == Math.Min(1240, area.Width) && w.Height == Math.Min(832, area.Height),
                          "Default window fits the primary work area");
                    Check(sheet != null && sheet.Doc.Text == "" && sheet.MarkdownView == null, "Fresh editor");
                    var menu = Children<Menu>(w).Single();
                    var tabs = Children<TabControl>(w).Single();
                    double menuBottom = menu.TranslatePoint(new Point(0, menu.ActualHeight), w).Y;
                    Check(Math.Abs(tabs.TranslatePoint(new Point(0, 0), w).Y - menuBottom) <= 1.5, "Document tabs directly below the menu divider");
                    var stateLabel = Children<TextBlock>(w).Single(b => b.Text == "New file");
                    Check(w.Icon != null && menu.ActualHeight <= 36, "Branded compact menu");
                    var aboutCommand = Children<MenuItem>(menu).Single(m => Equals(m.Header, "_About u8Edit"));
                    var inspectAbout = w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                    {
                        var about = w.OwnedWindows.OfType<AboutWindow>().Single();
                        try
                        {
                            var version = System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(AboutWindow).Assembly.Location).ProductVersion;
                            Check(!string.IsNullOrEmpty(version) && Children<TextBlock>(about.Fields).Any(b => b.Text == "u8Edit " + version),
                                "About shows the executable's product version");
                            var links = Children<TextBlock>(about.Fields).SelectMany(b => b.Inlines.OfType<Hyperlink>());
                            Check(links.Select(l => l.NavigateUri.OriginalString).SequenceEqual(
                                new[] { "https://www.u8edit.com", "mailto:info@u8edit.com" }), "About website and email destinations");
                        }
                        finally { about.Close(); }
                    }));
                    aboutCommand.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, aboutCommand));
                    await inspectAbout.Task;
                    System.Windows.Input.ApplicationCommands.New.Execute(null, w);
                    Check(w.Sheets.Length == 2 && w.Current != sheet, "New tab command");
                    w.CloseSheet(w.Current);
                    await TabOverflow(w, tabs);
                    string path = Path.Combine(temp, "example.md");
                    string ticks = new string ((char)96, 3);
                    File.WriteAllBytes(Path.Combine(temp, "pixel.png"), Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a0scAAAAASUVORK5CYII="));
                    File.WriteAllText(path, "# One\n\n| A | B |\n|---|---|\n| 1 | 2 |\n\n- [x] Done\n\n" + ticks + "mermaid\nflowchart LR\n A[First] --> B[Second]\n" + ticks + "\n\n" + ticks + "mermaid\ninvalid diagram\n" + ticks + "\n\nLast paragraph.\n\n![Local picture](pixel.png)\n\n<script>throw 1</script>\n", new UTF8Encoding(false));
                    sheet = await w.OpenPath(path);
                    Check(sheet.Eols.Label == "LF" && !sheet.Dirty, "Opened document");
                    sheet.Split("Vertical");
                    Check(sheet.Panes.Count() == 2 && sheet.Panes.All(pane => pane.Document == sheet.Doc), "Split shared document");
                    string before = sheet.Doc.Text;
                    sheet.Doc.Insert(0, "X\r");
                    Check(sheet.Eols.Label == "Mixed" && sheet.Dirty, "Incremental endings/dirty");
                    sheet.Active.Select(2, 5);
                    foreach (var locale in UiLocale.All.OrderBy(l => l == UiLocale.Reference))
                    {
                        string tag = locale.Tag;
                        var language = Children<MenuItem>(menu).Single(item => Equals(item.Header, locale.NativeName));
                        language.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, language));
                        w.UpdateLayout();
                        Check(Ui.Language.Tag == tag && Preferences.Load().UiLanguage == tag &&
                              menu.FlowDirection == (locale.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight),
                              "Window language and direction " + tag);
                        var guideTitle = new UserGuide(locale).Title;
                        Check(Children<MenuItem>(menu).Any(item => Equals(item.Header, guideTitle)),
                              "Guide command in the active language " + tag);
                        Check(w.Current == sheet && sheet.Dirty && sheet.Doc.Text == "X\r" + before &&
                              sheet.Panes.Count() == 2 && sheet.Active.SelectionStart == 2 && sheet.Active.SelectionLength == 5,
                              "Language preserves split document, edits and selection " + tag);
                    }
                    sheet.Active.Select(0, 0);
                    var dot = Children<System.Windows.Shapes.Ellipse>((Panel)sheet.Tab.Header).Single();
                    var close = Children<Button>((Panel)sheet.Tab.Header).Single();
                    Check(dot.Visibility == Visibility.Visible && close.Visibility == Visibility.Visible &&
                          stateLabel.Text == "Modified", "Modified tab keeps a separate close button");
                    sheet.Active.Undo();
                    Check(sheet.Doc.Text == before && !sheet.Dirty && sheet.Eols.Label == "LF", "Shared undo/save point");
                    Check(dot.Visibility == Visibility.Hidden && stateLabel.Text == "Saved", "Undo restores saved tab and status");
                    sheet.SetNewline("\r\n");
                    Check(sheet.Eols.Label == "CRLF" && sheet.Newline == "\r\n", "Explicit EOL conversion");
                    sheet.Active.Undo();
                    Check(sheet.Doc.Text == before && !sheet.Dirty && sheet.Newline == "\n", "Undo EOL conversion");
                    sheet.SetFormat(new TextFormat(Encoding.Unicode, true));
                    sheet.Active.Undo();
                    Check(sheet.Format.Name == "UTF-8" && !sheet.Dirty, "Undo encoding conversion");
                    var p = new Preview(sheet, () =>
                    {
                    });
                    sheet.MarkdownView = p;
                    sheet.Layout.ColumnDefinitions.Add(new ColumnDefinition());
                    Grid.SetColumn(p.Panel, 1);
                    sheet.Layout.Children.Add(p.Panel);
                    var html = Path.Combine(temp, "render.html");
                    var themeCommand = Children<MenuItem>(menu).Single(m => Equals(m.Header, "Dark"));
                    themeCommand.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, themeCommand));
                    await p.Use("HTML", html);
                    var web = Children<Microsoft.Web.WebView2.Wpf.WebView2>(p.Panel).Single();
                    Check(w.Prefs.Dark && await PreviewMatchesEditor(sheet, web), "Dark theme in the live preview");
                    string source = File.ReadAllText(html);
                    Check(source.Contains("<table>") && source.Contains("checkbox"), "GFM table and task list");
                    Check(source.Contains("<svg") && source.Contains("First") && source.Contains("Second"), "Mermaid rendered as vector SVG");
                    Check(source.Contains("data:image/png;base64,"), "Portable local Markdown image");
                    Check(source.Contains("diagram-error") && source.Contains("Last paragraph.") && !source.Contains("<script>"), "Isolated Mermaid error and inert HTML");
                    var pdf = Path.Combine(temp, "render.pdf");
                    await p.Use("PDF", pdf);
                    var light = Children<MenuItem>(menu).Single(m => Equals(m.Header, "Light"));
                    light.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, light));
                    await p.Use(null, null);
                    Check(!w.Prefs.Dark && await PreviewMatchesEditor(sheet, web), "Open preview follows light theme");
                    Check(Encoding.ASCII.GetString(File.ReadAllBytes(pdf), 0, 5) == "%PDF-", "WebView2 PDF export");
                    string proofs = Environment.GetEnvironmentVariable("U8EDIT_TEST_PROOFS");
                    if (!string.IsNullOrEmpty(proofs))
                    {
                        Directory.CreateDirectory(proofs);
                        File.Copy(pdf, Path.Combine(proofs, "markdown.pdf"), true);
                        await CaptureThemes(proofs);
                    }
                    var dos = Children<MenuItem>(menu).Single(m => Equals(m.Header, "DOS Blue"));
                    dos.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, dos));
                    await p.Use(null, null);
                    Check(Preferences.Load().ThemeName == "DOS Blue" && await PreviewMatchesEditor(sheet, web) &&
                          ((SolidColorBrush)sheet.Active.TextArea.SelectionBrush).Color == Color.FromRgb(255, 255, 85),
                          "Named palette in editor, preview and settings");
                    light.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, light));
                    await SearchAndTail(w);
                    bool printed = false;
                    // A printer driver can pump the dispatcher before Print has created its modal window.
                    var inspectPreview = new DispatcherTimer(DispatcherPriority.Background, w.Dispatcher)
                    {
                        Interval = TimeSpan.FromMilliseconds(25)
                    };
                    inspectPreview.Tick += (sender, args) =>
                    {
                        var preview = w.OwnedWindows.Cast<Window>().FirstOrDefault(win =>
                            win.IsVisible && win.IsLoaded && win.Content is DocumentViewer);
                        if (preview == null) return;
                        inspectPreview.Stop();
                        try
                        {
                            var viewer = (DocumentViewer)preview.Content;
                            printed = viewer.Document.DocumentPaginator.PageCount > 0;
                        }
                        finally { preview.Close(); }
                    };
                    inspectPreview.Start();
                    try { w.Print(true); }
                    finally { inspectPreview.Stop(); }
                    Check(printed, "Paginated print preview");
                    await NewEditorWorkflows(w);
                    await CheckLargeDocument(w);
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
                finally
                {
                    foreach (var sh in w.Sheets)
                        sh.Doc.UndoStack.MarkAsOriginalFile();
                    w.Close();
                }
            };
            app.Run(w);
            if (failure != null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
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

        static async Task<bool> PreviewMatchesEditor(Sheet sheet, Microsoft.Web.WebView2.Wpf.WebView2 web)
        {
            var color = ((System.Windows.Media.SolidColorBrush)sheet.Active.Background).Color;
            string expected = string.Format("\"rgb({0}, {1}, {2})\"", color.R, color.G, color.B);
            return await web.CoreWebView2.ExecuteScriptAsync("getComputedStyle(document.body).backgroundColor") == expected;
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
                var window = new MainWindow(new string[0]) { ShowActivated = false, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual, Left = -12000, Top = 0 };
                window.Show();
                try
                {
                    var sheet = await window.OpenPath(path);
                    var command = Children<MenuItem>(window).Single(m => Equals(m.Header, "Markdown preview"));
                    command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, command));
                    await sheet.MarkdownView.Use(null, null);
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
                    using (var file = File.Create(Path.Combine(directory, dark ? "dark.png" : "light.png")))
                        encoder.Save(file);
                }
                finally { window.Close(); }
            }
            Preferences.Update(p => p.Dark = false);
        }

        static async Task CheckLargeDocument(MainWindow w)
        {
            string path=Path.Combine(temp,"large.txt");
            string line="Entry "+new string('x',100);
            await Task.Run(()=>{
                using(var output=new StreamWriter(path,false,new UTF8Encoding(false)))
                    for(int i=0;i<200000;i++) output.WriteLine(line);
            });
            var sheet=await w.OpenPath(path);
            Check(sheet.Doc.LineCount==200001 && sheet.Doc.TextLength>20000000,"Open a 20 MiB file through the editor");
            var last=sheet.Doc.GetLineByNumber(200000);
            sheet.Select(last.Offset,5);
            Check(sheet.Active.SelectedText=="Entry","Navigate near the end of a large document");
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

        static async Task SearchAndTail(MainWindow w)
        {
            string file = Path.Combine(temp, "find.log");
            File.WriteAllText(file, "red 17\nred 42\n", new UTF8Encoding(false));
            var sheet = await w.OpenPath(file);
            sheet.Select(0, 6);
            var find = new SearchWindow(w, true, false)
            {
                ShowInTaskbar = false
            };
            find.Show();
            var boxes = Children<TextBox>(find.Fields).ToArray();
            boxes[0].Text = @"red (\d+)";
            boxes[1].Text = "blue $1";
            Children<CheckBox>(find.Fields).First(c => (string)c.Content == "Regular expression").IsChecked = true;
            var scope = Children<ComboBox>(find.Fields).First();
            scope.SelectedItem = "Selection";
            Action<string> click = name => Children<Button>(find).First(b => Equals(b.Content, name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            click("Count");
            await Until(() => Children<TextBlock>(find.Fields).Any(b => b.Text == "1 match"), "selection count");
            click("Find next");
            await Until(() => sheet.Active.SelectedText == "red 17", "find next");
            await Task.Delay(150);
            click("Replace");
            await Until(() => sheet.Doc.Text == "blue 17\nred 42\n", "regex group replacement");
            sheet.Active.Undo();
            Check(sheet.Doc.Text == "red 17\nred 42\n", "Regex replacement undo");
            scope.SelectedItem = "All open documents";
            click("Find all");
            var hits = Children<ListBox>(find.Fields).First();
            await Until(() => hits.Items.Count == 2, "all-document results");
            scope.SelectedItem = "Folder";
            boxes[2].Clear();
            await UseFolderPicker(find, () => click("Browse…"), temp);
            Check(boxes[2].Text == temp, "Find in Folder uses the selected directory");
            click("Find all");
            await Until(() => hits.Items.Count == 2 && hits.Items[0].ToString().Contains(file), "folder results");
            find.Close();
            var tail = Children<MenuItem>(w).First(m => Equals(m.Header, "Tail mode"));
            tail.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await Until(() => sheet.Tail, "enable tail");
            Check(sheet.Active.IsReadOnly, "Tail view is read-only");
            File.AppendAllText(file, "followed\n", new UTF8Encoding(false));
            await Until(() => sheet.Doc.Text.EndsWith("followed\n"), "follow append");
            File.WriteAllText(file, "rotated\n", new UTF8Encoding(false));
            await Until(() => sheet.Doc.Text == "rotated\n", "follow rotation");
            File.WriteAllBytes(file, new byte[0]);
            await Until(() => sheet.Doc.TextLength == 0, "follow truncation");
            File.WriteAllText(file, "first €\n", Encoding.Unicode);
            await Until(() => sheet.Doc.Text == "first €\n", "read UTF-16 after truncation");
            File.AppendAllText(file, "next\n", Encoding.Unicode);
            await Until(() => sheet.Doc.Text == "first €\nnext\n", "follow subsequent UTF-16 append");
            Check(sheet.Format.Encoding.CodePage == Encoding.Unicode.CodePage && sheet.Format.Bom &&
                  !sheet.Dirty && sheet.Active.IsReadOnly, "Tail adopts the new encoding and stays read-only");
            tail.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await Until(() => !sheet.Tail, "disable tail");
            Check(!sheet.Dirty && !sheet.Active.IsReadOnly, "Return from tail to editing");
        }
    }
}
