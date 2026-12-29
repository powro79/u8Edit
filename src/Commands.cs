using EditorIntegration;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Input;
using System.IO.Packaging;
using System.Windows.Xps.Packaging;
using Microsoft.Win32;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;

namespace U8Edit
{
    internal sealed partial class MainWindow
    {
        MenuItem Group(ItemsControl parent, string name)
        {
            var m = new MenuItem
            {
                Header = name
            };
            parent.Items.Add(m);
            return m;
        }

        MenuItem Item(ItemsControl parent, string name, Func<Task> action, string shortcut = null)
        {
            var m = Group(parent, name);
            m.Click += (s, e) =>
            {
                e.Handled = true;
                Run(action);
            };
            if (shortcut != null)
            {
                var g = (KeyGesture)new KeyGestureConverter().ConvertFromInvariantString(shortcut);
                keys[g] = () => Run(action);
                m.InputGestureText = shortcut;
            }

            return m;
        }

        void Command(ItemsControl parent, string name, Action action, string shortcut = null)
        {
            Item(parent, name, Sync(action), shortcut);
        }

        static void Line(ItemsControl parent) => parent.Items.Add(new Separator());
        void Toggle(ItemsControl parent, string name, Func<bool> state, Action action)
        {
            var m = Item(parent, name, Sync(action));
            ((MenuItem)parent).SubmenuOpened += (s, e) => m.IsChecked = Current != null && state();
        }

        void MakeMenus()
        {
            var f = Group(menu, "_File");
            Command(f, "_New", New, "Ctrl+N");
            Command(f, "New window", () => new MainWindow(new string[0]).Show(), "Ctrl+Shift+N");
            Item(f, "_Open…", Open, "Ctrl+O");
            Command(f, "Open _folder…", Folder);
            recents = Group(f, "Recent files");
            recents.SubmenuOpened += (s, e) =>
            {
                recents.Items.Clear();
                foreach (var path in Preferences.Load().Recent)
                    Item(recents, path.Replace("_", "__"), () => OpenPath(path));
                if (recents.Items.Count > 0)
                    Line(recents);
                Command(recents, "Clear history", () => Prefs = Preferences.Update(p => p.Recent.Clear()));
            };
            recents.Items.Add(new MenuItem { Header = "Clear history" });
            Line(f);
            Item(f, "_Save", () => Save(Current, false), "Ctrl+S");
            Item(f, "Save _as…", () => Save(Current, true), "Ctrl+Shift+S");
            Item(f, "Reopen with encoding…", () => EncodingCommand(true));
            Line(f);
            Item(f, "Close _tab", () => CloseMany(new[] { Current }), "Ctrl+W");
            Item(f, "Close other tabs", () => CloseMany(Sheets.Where(sh => sh != Current)));
            Item(f, "Close all tabs", () => CloseMany(Sheets));
            Line(f);
            Command(f, "Copy file path", () => Clipboard.SetText(RequirePath()));
            Command(f, "Open containing folder", () => System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + RequirePath() + "\""));
            Item(f, "Compare files…", Compare);
            Item(f, "Tail mode", ToggleTail);
            Line(f);
            Command(f, "Print preview…", () => Print(true));
            Command(f, "_Print…", () => Print(false), "Ctrl+P");
            if (PackageIdentity.Family == null)
            {
                var explorer = Group(f, "Explorer integration");
                var integration = new ExplorerCommand("u8Edit");
                var add = Item(explorer, "Add or update Explorer command", Sync(() => integration.SetEnabled(true)));
                var remove = Item(explorer, "Remove Explorer command", Sync(() => integration.SetEnabled(false)));
                explorer.SubmenuOpened += (s, e) =>
                {
                    add.IsEnabled = !integration.PointsHere;
                    remove.IsEnabled = integration.Registered;
                };
            }
            Line(f);
            Command(f, "E_xit", () => Dispatcher.BeginInvoke(new Action(Close)));
            var edit = Group(menu, "_Edit");
            Command(edit, "_Undo", () =>
            {
                Current.Writable();
                Current.Active.Undo();
            }, "Ctrl+Z");
            Command(edit, "_Redo", () =>
            {
                Current.Writable();
                Current.Active.Redo();
            }, "Ctrl+Y");
            Line(edit);
            Command(edit, "Cu_t", () =>
            {
                Current.Writable();
                Current.Active.Cut();
            }, "Ctrl+X");
            Command(edit, "_Copy", () => Current.Active.Copy(), "Ctrl+C");
            Command(edit, "_Paste", () =>
            {
                Current.Writable();
                Current.Active.Paste();
            }, "Ctrl+V");
            Command(edit, "Select _all", () => Current.Active.SelectAll(), "Ctrl+A");
            Line(edit);
            Command(edit, "Indent selected lines", () => Indent(true));
            Command(edit, "Unindent selected lines", () => Indent(false));
            var search = Group(menu, "_Search");
            Command(search, "_Find…", OpenFind, "Ctrl+F");
            Command(search, "Find next", () => FindNext(false), "F3");
            Command(search, "Find previous", () => FindNext(true), "Shift+F3");
            Command(search, "Advanced find…", () => Search(false));
            Command(search, "_Replace…", () => Search(true), "Ctrl+H");
            Command(search, "Find all selected text", () => Search(false, true));
            Command(search, "Find in folder…", () => Search(false, false, true), "Ctrl+Shift+F");
            Command(search, "_Go to line and column…", Goto, "Ctrl+G");
            var view = Group(menu, "_View");
            Toggle(view, "Word wrap", () => Current.Wrap, () =>
            {
                Current.Wrap = !Current.Wrap;
                Current.Apply();
            });
            Toggle(view, "Show whitespace", () => Current.White, () =>
            {
                Current.White = !Current.White;
                Current.Apply();
            });
            Toggle(view, "Highlight selected text", () => Current.Highlight, () =>
            {
                Current.Highlight = !Current.Highlight;
                Current.Apply();
            });
            Toggle(view, "Check spelling", () => Current.Speller != null, Spell);
            var split = Group(view, "Split editor");
            foreach (var d in new[]
            {
                "Horizontal",
                "Vertical",
                "Single"
            }

            )
                Command(split, d, () => Current.Split(d));
            Toggle(view, "Markdown preview", () => Current.MarkdownView != null, () =>
            {
                if (Current.MarkdownView == null)
                    ShowPreview(Current, true);
                else
                    HidePreview(Current);
            });
            Command(view, "Markdown headings…", () => Headings());
            Command(view, "Close folder pane", () =>
            {
                tree.Items.Clear();
                folder.Visibility = Visibility.Collapsed;
            });
            Line(view);
            var themes = Group(view, "Colour theme");
            Action<MenuItem, string> addTheme = (parent, name) =>
                Toggle(parent, name, () => Prefs.ThemeName == name, () =>
                    ApplyPreferences(Preferences.Update(p => p.ThemeName = name)));
            addTheme(themes, "Light");
            addTheme(themes, "Dark");
            Line(themes);
            foreach (var group in Palette.All.GroupBy(p => p.Group))
            {
                var category = Group(themes, group.Key);
                foreach (var palette in group) addTheme(category, palette.Name);
            }
            var tools = Group(menu, "_Tools");
            TransformMenus(tools);
            Line(tools);
            Command(tools, "Inspect character…", InspectCharacter);
            Item(tools, "Document statistics", Statistics);
            Item(tools, "Check save encoding…", () => CheckEncoding(Current, Current.Format, EncodingAction.Check));
            Item(tools, "Change encoding…", () => EncodingCommand(false));
            var eol = Group(tools, "Change line endings");
            Command(eol, "Windows (CRLF)", () => ChangeNewline("\r\n"));
            Command(eol, "Unix (LF)", () => ChangeNewline("\n"));
            var md = Group(tools, "Markdown");
            foreach (string op in new[]
            {
                "HTML",
                "PDF",
                "Copy"
            }

            )
                Item(md, op == "Copy" ? "Copy rendered rich text" : "Export " + op + "…", () => MarkdownExport(op));
            Line(tools);
            Command(tools, "Settings…", () =>
            {
                var p = FormWindow.Settings(this, Prefs);
                if (p != null)
                    ApplyPreferences(p);
            });
            var help = Group(menu, "_Help");
            Command(help, "License notices", () =>
            {
                var dialog = new FormWindow(this, "License notices", 640);
                dialog.Fields.Children.Add(new TextBox {
                    Text = EmbeddedFiles.LicenseNotices(), IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                    Height = 350, VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                });
                dialog.Button("Close", dialog.Close, true, true);
                dialog.ShowDialog();
            });
            Command(help, "_About u8Edit", () => new AboutWindow(this).ShowDialog());
        }

        void TransformMenus(ItemsControl rootMenu)
        {
            var names = new[]
            {
                "Text and whitespace",
                "Lines",
                "JSON and XML",
                "Encoding and decoding"
            };
            for (int i = 0; i < names.Length; i++)
            {
                var m = Group(rootMenu, names[i]);
                foreach (var op in Transforms.Groups[i])
                    Item(m, op, () => Transform(op));
            }

            Command(rootMenu, "Encrypt…", () => Crypt(true));
            Command(rootMenu, "Decrypt…", () => Crypt(false));
        }

        public ContextMenu EditorMenu(Sheet page, TextEditor pane)
        {
            var m = new ContextMenu();
            m.Opened += (s, e) =>
            {
                page.Active = pane;
                Activate(page);
            };
            Command(m, "Undo", () =>
            {
                page.Writable();
                pane.Undo();
            });
            Command(m, "Redo", () =>
            {
                page.Writable();
                pane.Redo();
            });
            Line(m);
            Command(m, "Cut", () =>
            {
                page.Writable();
                pane.Cut();
            });
            Command(m, "Copy", pane.Copy);
            Command(m, "Paste", () =>
            {
                page.Writable();
                pane.Paste();
            });
            Command(m, "Select all", pane.SelectAll);
            Line(m);
            TransformMenus(m);
            return m;
        }

        string RequirePath()
        {
            if (Current.Path == null)
                throw new IOException("Save this document first.");
            return Current.Path;
        }

        static ISegment[] Ranges(Sheet s)
        {
            var sel = s.Active.TextArea.Selection;
            return sel.IsEmpty ? new ISegment[]
            {
                new TextSegment
                {
                    StartOffset = 0,
                    Length = s.Doc.TextLength
                }
            }

            : sel.Segments.Cast<ISegment>().ToArray();
        }

        static int TabColumn(ITextSource source, int offset, int width)
        {
            // A tab or line break always leaves us at a multiple of the tab width.
            int start = offset;
            while (start > 0)
            {
                char c = source.GetCharAt(start - 1);
                if (c == '\t' || c == '\r' || c == '\n')
                    break;
                start--;
            }
            return (offset - start) % width;
        }

        async Task Transform(string op)
        {
            var s = Current;
            s.Writable();
            var ranges = Ranges(s);
            string arg = "";
            if (op.EndsWith("prefix") || op.EndsWith("suffix"))
            {
                arg = FormWindow.Prompt(this, op, "Text");
                if (arg == null)
                    return;
            }

            int version = s.Revision, width = Prefs.Tab;
            var source = s.Doc.CreateSnapshot();
            bool convertTabs = op == "Tabs to spaces" || op == "Spaces to tabs";
            string[] results = await Task.Run(() => ranges.Select(r =>
            {
                int column = convertTabs ? TabColumn(source, r.Offset, width) : 0;
                return Transforms.Run(op, source.GetText(r.Offset, r.Length), width, arg, column);
            }).ToArray());
            if (s.Disposed || s.Revision != version)
                throw new IOException("The document changed. Run the transformation again.");
            s.Writable();
            using (s.Doc.RunUpdate())
                for (int i = ranges.Length - 1; i >= 0; i--)
                    if (source.GetText(ranges[i].Offset, ranges[i].Length) != results[i])
                        s.Doc.Replace(ranges[i].Offset, ranges[i].Length, results[i]);
        }

        void Crypt(bool encrypt)
        {
            var s = Current;
            s.Writable();
            var ranges = Ranges(s);
            if (ranges.Length != 1)
                throw new InvalidOperationException("Select a continuous text range for encryption or decryption.");
            var range = ranges[0];
            var dialog = new CryptoWindow(this, encrypt, s.Doc.GetText(range.Offset, range.Length));
            if (dialog.ShowDialog() == true)
            {
                s.Doc.Replace(range.Offset, range.Length, dialog.Result);
                s.Select(range.Offset, dialog.Result.Length);
            }
        }

        void Indent(bool add)
        {
            var s = Current;
            s.Writable();
            var range = s.Active.TextArea.Selection.SurroundingSegment;
            int start = range?.Offset ?? s.Active.CaretOffset, end = range?.EndOffset ?? start;
            int a = s.Doc.GetLineByOffset(start).LineNumber, b = s.Doc.GetLineByOffset(Math.Max(start, end - 1)).LineNumber;
            using (s.Doc.RunUpdate())
                for (int i = b; i >= a; i--)
                {
                    var line = s.Doc.GetLineByNumber(i);
                    if (add)
                        s.Doc.Insert(line.Offset, "\t");
                    else
                    {
                        string initial = s.Doc.GetText(line.Offset, Math.Min(line.Length, Prefs.Tab));
                        int len = initial.StartsWith("\t") ? 1 : initial.TakeWhile(c => c == ' ').Count();
                        if (len > 0)
                            s.Doc.Remove(line.Offset, len);
                    }
                }
        }

        void ChangeNewline(string eol)
        {
            var s = Current;
            s.Writable();
            s.SetNewline(eol);
        }

        async Task EncodingCommand(bool reopen)
        {
            var s = Current;
            if (reopen)
                RequirePath();
            else
                s.Writable();
            var choices = TextFormat.Choices.GroupBy(x => x.Name).Select(g => g.First()).ToList();
            var choice = FormWindow.Pick(this, reopen ? "Reopen with encoding" : "Change save encoding", "Encoding name or Windows code page", choices.Select(x => x.Name), s.Format.Name, true);
            if (choice == null)
                return;
            var format = choices.FirstOrDefault(x => string.Equals(x.Name, choice, StringComparison.OrdinalIgnoreCase));
            if (format == null)
            {
                int cp;
                format = new TextFormat(int.TryParse(choice, out cp) ? Encoding.GetEncoding(cp) : Encoding.GetEncoding(choice));
            }

            if (reopen)
            {
                if (!await CanDiscard(s))
                    return;
                int v = s.Revision;
                var data = await Load(s.Path, format);
                if (v != s.Revision)
                    throw new IOException("The text changed during reload.");
                s.Reload(data.Item2, data.Item1);
            }
            else
                await CheckEncoding(s, format, EncodingAction.Change);
        }

        enum EncodingAction { Check, Change, FailedSave }

        async Task CheckEncoding(Sheet sheet, TextFormat format, EncodingAction action)
        {
            int revision = sheet.Revision;
            var source = sheet.Doc.CreateSnapshot();
            var report = await Task.Run(() => EncodingReport.Scan(source, format));
            if (sheet.Disposed || sheet.Revision != revision)
                throw new IOException((action == EncodingAction.FailedSave ? "The file was not saved. " : "") +
                    "The document changed. Check the encoding again.");

            if (report.Count == 0 && action == EncodingAction.Change)
            {
                sheet.Writable();
                sheet.SetFormat(format);
                return;
            }

            var dialog = new FormWindow(this, "Check save encoding — " + sheet.Name, 560);
            if (action == EncodingAction.FailedSave)
                dialog.Note("The file was not saved.");
            else if (action == EncodingAction.Change)
                dialog.Note("The save encoding is still " + sheet.Format.Name + ".");
            if (report.Count == 0)
            {
                dialog.Note(format.Name + " can encode every character in the current document.");
                dialog.Button("Close", dialog.Close, true, true);
                dialog.ShowDialog();
                return;
            }

            string summary = format.Name + " cannot encode " + report.Count.ToString("N0") +
                (report.Count == 1 ? " character." : " characters.");
            if (report.Count > report.Offsets.Count)
                summary += " Showing the first " + report.Offsets.Count.ToString("N0") + ".";
            dialog.Note(summary).FontWeight = FontWeights.SemiBold;
            var results = new ListBox
            {
                MaxHeight = 230,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                BorderBrush = (Brush)FindResource("Outline"),
                Background = (Brush)FindResource("Paper"),
                Foreground = (Brush)FindResource("Ink"),
                ItemsSource = report.Offsets.Select(offset =>
                {
                    var line = sheet.Doc.GetLineByOffset(offset);
                    string position = "Ln " + line.LineNumber + ", Col " + (offset - line.Offset + 1);
                    string character = CharacterInfo.At(sheet.Doc, offset);
                    return $"{position,-18}  {CharacterInfo.CodePoint(character),-8}  {CharacterInfo.Name(character)}";
                }).ToArray(),
                SelectedIndex = 0
            };
            System.Windows.Automation.AutomationProperties.SetName(results, "Unsupported characters");
            dialog.Fields.Children.Add(results);
            dialog.Note("Edit the text or choose another encoding under Tools → Change encoding.");
            dialog.Button("Go to character", () => dialog.DialogResult = true, true);
            dialog.Button("Close", dialog.Close, false, true);
            results.MouseDoubleClick += (sender, args) => dialog.DialogResult = true;
            dialog.Loaded += (sender, args) => results.Focus();
            if (dialog.ShowDialog() != true || results.SelectedIndex < 0) return;
            int start = report.Offsets[results.SelectedIndex];
            Activate(sheet);
            sheet.Select(start, CharacterInfo.At(sheet.Doc, start).Length);
            sheet.Active.Focus();
        }

        void Goto()
        {
            var s = Current;
            string value = FormWindow.Prompt(this, "Go to", "Line, column", s.Active.TextArea.Caret.Line + ", 1");
            if (value == null)
                return;
            var m = Regex.Match(value, @"^\s*(\d+)(?:\s*[:,]\s*(\d+))?\s*$");
            int line, column = 1;
            if (!m.Success || !int.TryParse(m.Groups[1].Value, out line) || line < 1 || line > s.Doc.LineCount || m.Groups[2].Success && !int.TryParse(m.Groups[2].Value, out column) || column < 1 || column > s.Doc.GetLineByNumber(line).Length + 1)
                throw new FormatException("Enter a line and column within this document.");
            s.Select(s.Doc.GetOffset(line, column), 0);
        }

        void Spell()
        {
            var s = Current;
            if (s.Speller != null)
            {
                s.Speller.Dispose();
                s.Speller = null;
            }
            else
            {
                if (!s.Markdown && s.Active.SyntaxHighlighting != null)
                    throw new InvalidOperationException("Spelling is available for plain text and Markdown.");
                s.Speller = new Spelling();
            }

            s.Apply();
        }

        async Task Statistics()
        {
            var s = Current;
            var source = s.Doc.CreateSnapshot();
            var fmt = s.Format;
            int lines = s.Doc.LineCount;
            string stats = await Task.Run(() =>
            {
                string text = source.Text;
                int chars = 0;
                for (int i = 0; i < text.Length; i++, chars++)
                    if (char.IsSurrogatePair(text, i))
                        i++;
                int words = 0;
                for (var match = Regex.Match(text, @"[\p{L}\p{N}]+(?:['’][\p{L}\p{N}]+)*"); match.Success; match = match.NextMatch())
                    words++;
                return "Lines     " + lines.ToString("N0") + "\nWords     " + words.ToString("N0")
                    + "\nCharacters     " + chars.ToString("N0") + "\nBytes (" + fmt.Name + ")     "
                    + ((long)fmt.Encoding.GetByteCount(text) + fmt.Prefix.Length).ToString("N0");
            });
            MessageBox.Show(this, stats, s.Name + " — Statistics");
        }

        async Task Compare()
        {
            var s = Current;
            var dialog = new FormWindow(this, "Compare files", 600);
            dialog.Field("Left · current tab", new TextBox { IsReadOnly = true, Text = s.Path ?? s.Name });
            var others = Sheets.Where(page => page != s).ToArray();
            var choices = new ComboBox { MinHeight = 24 };
            foreach (var page in others)
                choices.Items.Add(new ComboBoxItem { Content = (page.Path ?? page.Name) + (page.Dirty ? " *" : ""), Tag = page });
            if (choices.Items.Count > 0) choices.SelectedIndex = 0;
            dialog.Field("Right · open tab or file on disk", choices);
            dialog.Button("Browse…", () =>
            {
                var disk = new OpenFileDialog { Title = "Choose a file on disk" };
                if (disk.ShowDialog(dialog) != true) return;
                var entry = new ComboBoxItem { Content = disk.FileName + " (disk)", Tag = disk.FileName };
                choices.Items.Add(entry);
                choices.SelectedItem = entry;
            });
            var compare = dialog.Button("Compare", () => dialog.DialogResult = true, true);
            compare.IsEnabled = choices.SelectedItem != null;
            choices.SelectionChanged += (sender, args) => compare.IsEnabled = choices.SelectedItem != null;
            dialog.Button("Cancel", dialog.Close, false, true);
            if (dialog.ShowDialog() != true) return;
            object target = ((ComboBoxItem)choices.SelectedItem).Tag;
            var rightTab = target as Sheet;
            var right = rightTab?.Doc.CreateSnapshot();
            var source = s.Doc.CreateSnapshot();
            string rightName = rightTab == null ? target + " (disk)" : (rightTab.Path ?? rightTab.Name) + " (open tab)";
            var model = await Task.Run(() => InlineDiffBuilder.Diff(source.Text, right == null ?
                DiskFile.Read((string)target).Text : right.Text, false, false));
            var list = new ListBox
            {
                FontFamily = new FontFamily(Prefs.Font),
                Background = (Brush)FindResource("Paper"),
                Foreground = (Brush)FindResource("Ink"),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                ItemsSource = model.Lines
            };
            var factory = new FrameworkElementFactory(typeof(TextBlock));
            factory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text"));
            list.ItemTemplate = new DataTemplate
            {
                VisualTree = factory
            };
            var style = new Style(typeof(ListBoxItem));
            foreach (var pair in new[]
            {
                Tuple.Create(ChangeType.Inserted, (Brush)FindResource("DiffAdded")),
                Tuple.Create(ChangeType.Deleted, (Brush)FindResource("DiffRemoved"))
            }

            )
            {
                var trigger = new DataTrigger
                {
                    Binding = new System.Windows.Data.Binding("Type"),
                    Value = pair.Item1
                };
                trigger.Setters.Add(new Setter(Control.BackgroundProperty, pair.Item2));
                trigger.Setters.Add(new Setter(Control.ForegroundProperty, (Brush)FindResource("Ink")));
                style.Triggers.Add(trigger);
            }

            list.ItemContainerStyle = style;
            var panel = new DockPanel();
            var label = new TextBlock
            {
                Text = "Removed (red)   " + s.Name + "       Added (green)   " + rightName,
                Margin = new Thickness(8)
            };
            DockPanel.SetDock(label, Dock.Top);
            panel.Children.Add(label);
            panel.Children.Add(list);
            new Window
            {
                Owner = this,
                Title = "Compare files",
                FontFamily = FontFamily,
                Background = (Brush)FindResource("Surface"),
                Foreground = (Brush)FindResource("Ink"),
                Width = 850,
                Height = 580,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = panel
            }.ShowDialog();
        }

        internal void Print(bool preview)
        {
            var s = Current;
            var doc = new FlowDocument
            {
                FontFamily = new FontFamily(Prefs.Font),
                FontSize = Prefs.Size * 96 / 72,
                ColumnWidth = 100000,
                PagePadding = new Thickness(48),
                PageWidth = 794,
                PageHeight = 1123,
                Foreground = Brushes.Black,
                Background = Brushes.White
            };
            doc.Blocks.Add(new Paragraph(new Run(s.Doc.Text)) { Margin = new Thickness(0) });
            var dlg = new PrintDialog();
            if (!preview && dlg.ShowDialog() != true)
                return;
            try
            {
                doc.PageWidth = dlg.PrintableAreaWidth;
                doc.PageHeight = dlg.PrintableAreaHeight;
            }
            catch (System.Printing.PrintSystemException) when (preview)
            {
                // The built-in paper size also supports preview without a printer.
            }
            var paginator = ((IDocumentPaginatorSource)doc).DocumentPaginator;
            if (!preview)
            {
                dlg.PrintDocument(paginator, s.Name);
                return;
            }

            using (var memory = new MemoryStream())
            using (var package = Package.Open(memory, FileMode.Create, FileAccess.ReadWrite))
            {
                var uri = new Uri("memorystream://u8edit/" + Guid.NewGuid().ToString("N") + ".xps");
                PackageStore.AddPackage(uri, package);
                try
                {
                    using (var xps = new XpsDocument(package, CompressionOption.Fast, uri.AbsoluteUri))
                    {
                        XpsDocument.CreateXpsDocumentWriter(xps).Write(paginator);
                        var viewer = new DocumentViewer
                        {
                            Document = xps.GetFixedDocumentSequence()
                        };
                        new Window
                        {
                            Owner = this,
                            Title = "Print preview — " + s.Name,
                            Width = 820,
                            Height = 660,
                            Content = viewer,
                            WindowStartupLocation = WindowStartupLocation.CenterOwner
                        }.ShowDialog();
                    }
                }
                finally
                {
                    PackageStore.RemovePackage(uri);
                }
            }
        }

        void Headings()
        {
            var s = Current;
            var outline = Outline.Parse(s.Doc.Text, true, CancellationToken.None);
            if (outline.Headings.Count == 0)
            {
                MessageBox.Show(this, "No Markdown headings found.", "Headings");
                return;
            }

            var title = FormWindow.Pick(this, "Markdown headings", "Heading", outline.Headings.Select(h => h.ToString()));
            var item = outline.Headings.FirstOrDefault(h => h.ToString() == title);
            if (item != null)
                s.Select(s.Doc.GetLineByNumber(item.Line).Offset, 0);
        }

        void ShowPreview(Sheet s, bool render)
        {
            if (s.MarkdownView != null)
                return;
            var p = new Preview(s, () => HidePreview(s));
            s.MarkdownView = p;
            s.Layout.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(p.Panel, 1);
            s.Layout.Children.Add(p.Panel);
            if (render)
                p.Schedule();
        }

        void HidePreview(Sheet s)
        {
            var p = s.MarkdownView;
            if (p == null)
                return;
            s.MarkdownView = null;
            s.Layout.Children.Remove(p.Panel);
            s.Layout.ColumnDefinitions.RemoveAt(1);
            p.Dispose();
        }

        async Task MarkdownExport(string action)
        {
            var s = Current;
            string path = null;
            if (action != "Copy")
            {
                var ext = action.ToLowerInvariant();
                var dlg = new SaveFileDialog
                {
                    Filter = action + " files|*." + ext,
                    DefaultExt = ext,
                    FileName = Path.GetFileNameWithoutExtension(s.Name) + "." + ext
                };
                if (dlg.ShowDialog(this) != true)
                    return;
                path = dlg.FileName;
                if (Sheets.Any(sh => string.Equals(sh.Path, path, StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("Choose a destination other than an open document.");
            }

            bool temporary = s.MarkdownView == null;
            try
            {
                ShowPreview(s, false);
                await s.MarkdownView.Use(action, path);
            }
            finally
            {
                if (temporary && !s.Disposed)
                    HidePreview(s);
            }
        }

        void Search(bool replace, bool all = false, bool folderScope = false)
        {
            var d = new SearchWindow(this, replace, folderScope);
            if (all)
                d.Loaded += (s, e) => d.FindAll();
            d.ShowDialog();
        }
    }
}
