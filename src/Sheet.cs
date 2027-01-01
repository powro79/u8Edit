using EditorIntegration;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Highlighting;
using System.Xml;
using ICSharpCode.AvalonEdit.Folding;
using ICSharpCode.AvalonEdit.Rendering;
using ICSharpCode.AvalonEdit.Indentation;

namespace U8Edit
{
    internal sealed class Sheet : IDisposable
    {
        readonly MainWindow host;
        Brush bracketBackground, matchBackground;
        internal bool Dark => host.Prefs.Dark;
        internal EditorIntegration.Palette ColourTheme => EditorIntegration.Palette.Find(host.Prefs.ThemeName);
        public readonly TextDocument Doc;
        public readonly Grid Layout = new Grid(), Editors = new Grid();
        public readonly TabItem Tab = new TabItem();
        readonly TextBlock tabName = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis,
            FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        readonly System.Windows.Shapes.Ellipse modifiedDot = new System.Windows.Shapes.Ellipse {
            Width = 7, Height = 7, Margin = new Thickness(6, 0, 3, 0), Visibility = Visibility.Hidden };
        public TextEditor Active;
        readonly List<TextEditor> panes = new List<TextEditor>();
        readonly Dictionary<TextEditor, FoldingManager> folders = new Dictionary<TextEditor, FoldingManager>();
        public IEnumerable<TextEditor> Panes => panes;

        public string Path, Untitled;
        internal int UntitledNumber;
        public TextFormat Format = TextFormat.Utf8;
        public DiskFile Disk;
        public Endings Eols;
        public string Newline = "\r\n";
        sealed class FormatChange : IUndoableOperation
        {
            readonly Action undo, redo;
            public FormatChange(Action undo, Action redo)
            {
                this.undo = undo;
                this.redo = redo;
            }

            public void Undo() => undo();
            public void Redo() => redo();
        }

        public void SetFormat(TextFormat value)
        {
            if (Format.Name == value.Name)
                return;
            var old = Format;
            var change = new FormatChange(() => Format = old, () => Format = value);
            change.Redo();
            Doc.UndoStack.Push(change);
        }

        public void SetNewline(string value)
        {
            var old = Newline;
            string original = Doc.Text;
            string converted = System.Text.RegularExpressions.Regex.Replace(original, "\r\n|\r|\n", value);
            using (Doc.RunUpdate())
            {
                if (old != value)
                {
                    var change = new FormatChange(() => Newline = old, () => Newline = value);
                    change.Redo();
                    Doc.UndoStack.Push(change);
                }

                if (original != converted)
                    Doc.Replace(0, Doc.TextLength, converted);
            }
        }

        public bool Tail, Busy, Wrap, White, Highlight = true, Disposed;
        public volatile bool DiskSignal;
        FileSystemWatcher watcher;
        public bool ReadOnly => Tail || (Disk != null && Disk.ReadOnly);
        public bool Dirty => !Doc.UndoStack.IsOriginalFile || (Disk != null ? Disk.Format.Name != Format.Name : Format.Name != TextFormat.Utf8.Name);
        public string Name => Path == null ? Untitled : System.IO.Path.GetFileName(Path);
        public bool Markdown => new[]
        {
            ".md",
            ".markdown",
            ".mdown"
        }.Contains(Extension);
        public string Extension => System.IO.Path.GetExtension(Path ?? "").ToLowerInvariant();

        public Preview MarkdownView;
        public Spelling Speller;
        public int Revision;
        double zoom;
        DispatcherTimer timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(380)
        };
        CancellationTokenSource pending;
        public Outline Outline = new Outline();
        public Sheet(MainWindow window, string name, string path, TextDocument doc, DiskFile disk)
        {
            host = window;
            Untitled = name;
            Path = path;
            Doc = doc;
            Disk = disk;
            if (disk != null)
            {
                Format = disk.Format;
                Eols = disk.Endings;
                Newline = Eols.Preferred;
                disk.Text = null;
            }

            Doc.UndoStack.MarkAsOriginalFile();
            Layout.ColumnDefinitions.Add(new ColumnDefinition());
            Layout.Children.Add(Editors);
            Tab.Content = Layout;
            Tab.Tag = this;
            var caption = new DockPanel();
            var fileGlyph = new System.Windows.Shapes.Path { Width = 13, Height = 15, Stretch = Stretch.Uniform,
                Margin = new Thickness(0, 0, 6, 0), StrokeThickness = 1.4, StrokeLineJoin = PenLineJoin.Round,
                Data = Geometry.Parse("M3,1 H10 L15,6 V19 H3 Z M10,1 V6 H15 M6,10 H12 M6,13 H11") };
            fileGlyph.SetResourceReference(FrameworkElement.StyleProperty, "DocumentGlyph");
            caption.Children.Add(fileGlyph);
            var close = new Button
            {
                Style = (Style)host.FindResource("PaneClose"),
                Focusable = false
            };
            close.SetResourceReference(FrameworkElement.ToolTipProperty, "Tabs.Close");
            close.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, "Tabs.Close");
            close.Click += (s, e) =>
            {
                e.Handled = true;
                host.CloseSheet(this);
            };
            DockPanel.SetDock(close, Dock.Right);
            caption.Children.Add(close);
            DockPanel.SetDock(modifiedDot, Dock.Right);
            modifiedDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentInk");
            caption.Children.Add(modifiedDot);
            caption.Children.Add(tabName);
            Tab.Header = caption;
            AddPane();
            Doc.Changing += (s, e) => CountChange(e.Offset, e.RemovalLength, -1);
            Doc.Changed += (s, e) =>
            {
                CountChange(e.Offset, e.InsertionLength, 1);
                Revision++;
                Schedule();
                host.Refresh();
            };
            Doc.UndoStack.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == "IsOriginalFile")
                    host.Refresh();
            };
            timer.Tick += async (s, e) =>
            {
                timer.Stop();
                await RefreshOutline();
                if (MarkdownView != null)
                    MarkdownView.Schedule();
            };
            WatchFile();
            Schedule();
        }

        public void WatchFile()
        {
            watcher?.Dispose();
            watcher = null;
            if (Path == null)
                return;
            try
            {
                watcher = new FileSystemWatcher(System.IO.Path.GetDirectoryName(Path), System.IO.Path.GetFileName(Path));
                watcher.NotifyFilter = NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Attributes;
                watcher.Changed += (s, e) => DiskSignal = true;
                watcher.Created += (s, e) => DiskSignal = true;
                watcher.Renamed += (s, e) => DiskSignal = true;
                watcher.Deleted += (s, e) => DiskSignal = true;
                watcher.Error += (s, e) => DiskSignal = true;
                watcher.EnableRaisingEvents = true;
            }
            catch (IOException)
            {
                watcher?.Dispose();
                watcher = null;
            }
            catch (UnauthorizedAccessException)
            {
                watcher?.Dispose();
                watcher = null;
            }
        }

        void CountChange(int offset, int length, int sign)
        {
            int start = Math.Max(0, offset - 1), end = Math.Min(Doc.TextLength, offset + length + 1);
            Eols.Add(Endings.Count(Doc.GetText(start, end - start)), sign);
        }

        public void RefreshLanguage()
        {
            Apply();
            Schedule();
        }

        void Schedule()
        {
            pending?.Cancel();
            timer.Stop();
            timer.Start();
        }

        async Task RefreshOutline()
        {
            if (Disposed)
                return;
            if (!Markdown && Active.SyntaxHighlighting == null)
                return;
            var source = Doc.CreateSnapshot();
            var cancel = new CancellationTokenSource();
            pending = cancel;
            bool md = Markdown;
            bool xml = Active.SyntaxHighlighting?.Name == "XML";
            try
            {
                var outline = await Task.Run(() =>
                {
                    if (!xml)
                        return Outline.Parse(source.Text, md, cancel.Token);
                    cancel.Token.ThrowIfCancellationRequested();
                    var result = new Outline();
                    var text = new TextDocument(source);
                    using (var reader = XmlReader.Create(source.CreateReader(), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null }))
                    {
                        int error;
                        result.Folds.AddRange(new XmlFoldingStrategy().CreateNewFoldings(text, reader, out error));
                    }

                    return result;
                });
                if (!cancel.IsCancellationRequested && !Disposed)
                {
                    Outline = outline;
                    foreach (var f in folders.Values)
                        f.UpdateFoldings(outline.Folds, -1);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (XmlException)
            {
            }
            finally
            {
                if (pending == cancel)
                    pending = null;
                cancel.Dispose();
            }
        }

        public void Caption()
        {
            tabName.FlowDirection = Path == null && Ui.Language.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            tabName.Text = Name;
            modifiedDot.Visibility = Dirty ? Visibility.Visible : Visibility.Hidden;
            System.Windows.Automation.AutomationProperties.SetName(Tab, Dirty ? Ui.Text.Format("Status.Dirty", Ui.Technical(Name)) : Name);
            Tab.ToolTip = Path ?? Name;
        }

        void AddPane()
        {
            var ed = new TextEditor
            {
                Document = Doc,
                ShowLineNumbers = true,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(5, 3, 3, 3)
            };
            ed.TextArea.IndentationStrategy = new DefaultIndentationStrategy();
            ed.Options.HighlightCurrentLine = true;
            ed.Options.EnableRectangularSelection = true;
            ed.Options.ConvertTabsToSpaces = false;
            ed.Options.CutCopyWholeLine = false;
            ed.Options.EnableHyperlinks = false;
            ed.Options.EnableEmailHyperlinks = false;
            ed.GotKeyboardFocus += (s, e) =>
            {
                Active = ed;
                host.Refresh();
            };
            var marks = new Marks(this, ed);
            ed.TextArea.TextView.LineTransformers.Add(marks);
            ed.TextArea.Caret.PositionChanged += (s, e) =>
            {
                marks.Brackets();
                host.Refresh();
            };
            ed.TextArea.SelectionChanged += (s, e) =>
            {
                marks.SelectionChanged();
                host.Refresh();
            };
            ed.PreviewMouseWheel += (s, e) =>
            {
                if (Keyboard.Modifiers == ModifierKeys.Control)
                {
                    zoom = Math.Max(6 - host.Prefs.Size, Math.Min(72 - host.Prefs.Size, zoom + Math.Sign(e.Delta)));
                    Apply();
                    e.Handled = true;
                }
            };
            ed.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.D && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                    e.Handled = true;
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && !ReadOnly && Doc.LineCount == 1 && Newline != "\r\n")
                {
                    ed.TextArea.Selection.ReplaceSelectionWithText(Newline);
                    ed.TextArea.IndentationStrategy.IndentLine(Doc, Doc.GetLineByOffset(ed.CaretOffset));
                    e.Handled = true;
                }
            };
            ed.ContextMenu = host.EditorMenu(this, ed);
            panes.Add(ed);
            Editors.Children.Add(ed);
            Active = ed;
            folders[ed] = FoldingManager.Install(ed.TextArea);
            var margin = ed.TextArea.LeftMargins.OfType<FoldingMargin>().Single();
            margin.SetResourceReference(FoldingMargin.FoldingMarkerBrushProperty, "MutedInk");
            margin.SetResourceReference(FoldingMargin.FoldingMarkerBackgroundBrushProperty, "Paper");
            margin.SetResourceReference(FoldingMargin.SelectedFoldingMarkerBrushProperty, "AccentInk");
            margin.SetResourceReference(FoldingMargin.SelectedFoldingMarkerBackgroundBrushProperty, "TabStrip");
            Apply();
        }

        public void Split(string direction)
        {
            if (panes.Count > 1)
            {
                var old = panes[1];
                FoldingManager.Uninstall(folders[old]);
                folders.Remove(old);
                Editors.Children.Remove(old);
                old.Document = null;
                panes.RemoveAt(1);
                Active = panes[0];
            }

            Editors.ColumnDefinitions.Clear();
            Editors.RowDefinitions.Clear();
            if (direction != "Single")
            {
                if (direction == "Vertical")
                {
                    Editors.ColumnDefinitions.Add(new ColumnDefinition());
                    Editors.ColumnDefinitions.Add(new ColumnDefinition());
                }
                else
                {
                    Editors.RowDefinitions.Add(new RowDefinition());
                    Editors.RowDefinitions.Add(new RowDefinition());
                }

                var pos = Active.CaretOffset;
                AddPane();
                Active.CaretOffset = pos;
                if (direction == "Vertical")
                    Grid.SetColumn(Active, 1);
                else
                    Grid.SetRow(Active, 1);
                folders[Active].UpdateFoldings(Outline.Folds, -1);
            }

            Active.Focus();
        }

        public void Apply()
        {
            bracketBackground = (Brush)host.FindResource("Bracket");
            matchBackground = (Brush)host.FindResource("Match");
            foreach (var ed in panes)
            {
                var p = host.Prefs;
                ed.IsReadOnly = ReadOnly;
                ed.WordWrap = Wrap;
                ed.Options.IndentationSize = p.Tab;
                ed.FontFamily = new FontFamily(p.Font);
                ed.FontSize = Math.Max(6, p.Size + zoom) * 96 / 72;
                ed.Background = (Brush)host.FindResource("Paper");
                ed.Foreground = (Brush)host.FindResource("Ink");
                ed.LineNumbersForeground = (Brush)host.FindResource("MutedInk");
                ed.TextArea.SelectionBrush = (Brush)host.FindResource("Selection");
                ed.TextArea.SelectionForeground = (Brush)host.FindResource("SelectionInk");
                ed.TextArea.SelectionBorder = null;
                ed.TextArea.TextView.CurrentLineBackground = (Brush)host.FindResource("CurrentLine");
                ed.TextArea.TextView.CurrentLineBorder = (Pen)host.FindResource("CurrentLineBorder");
                ed.Options.ShowSpaces = ed.Options.ShowTabs = ed.Options.ShowEndOfLine = White;
                var def = Markdown ? host.MarkdownSyntax : HighlightingManager.Instance.GetDefinitionByExtension(Extension);
                if (ed.SyntaxHighlighting != def)
                    ed.SyntaxHighlighting = def;
                foreach (var marks in ed.TextArea.TextView.LineTransformers.OfType<Marks>())
                    marks.SelectionChanged();
                ed.TextArea.TextView.Redraw();
            }
        }

        public void Reload(TextDocument loaded, DiskFile data)
        {
            int pos = Active.CaretOffset;
            Doc.Replace(0, Doc.TextLength, loaded.CreateSnapshot());
            Doc.UndoStack.ClearAll();
            Doc.UndoStack.MarkAsOriginalFile();
            Format = data.Format;
            Disk = data;
            data.Text = null;
            Eols = data.Endings;
            Newline = Eols.Preferred;
            Active.CaretOffset = Tail ? Doc.TextLength : Math.Min(pos, Doc.TextLength);
            if (Tail)
                Active.ScrollToEnd();
            Apply();
            host.Refresh();
        }

        public void Select(int offset, int length)
        {
            Active.Select(offset, length);
            Active.TextArea.Caret.BringCaretToView();
        }

        public void Writable()
        {
            if (ReadOnly || Busy)
                throw new InvalidOperationException(Ui.Text["File.Busy"]);
        }

        public void Dispose()
        {
            Disposed = true;
            watcher?.Dispose();
            timer.Stop();
            pending?.Cancel();
            MarkdownView?.Dispose();
            Speller?.Dispose();
            foreach (var f in folders.Values)
                FoldingManager.Uninstall(f);
        }

        sealed class Marks : DocumentColorizingTransformer
        {
            readonly Sheet sheet;
            readonly TextEditor ed;
            int first = -1, second = -1, bracketRequest, selectionRequest;
            string selected = "";
            List<int> largeMatches;
            public Marks(Sheet s, TextEditor editor)
            {
                sheet = s;
                ed = editor;
            }

            public async void SelectionChanged()
            {
                int request = ++selectionRequest;
                largeMatches = null;
                selected = sheet.Highlight && ed.SelectionLength > 0 ? ed.SelectedText : "";
                ed.TextArea.TextView.Redraw();
                if (selected.Length <= 8192)
                    return;
                var source = sheet.Doc.CreateSnapshot();
                var needle = selected;
                var found = await Task.Run(() =>
                {
                    var list = new List<int>();
                    string text = source.Text;
                    int offset = 0;
                    while (request == System.Threading.Volatile.Read(ref selectionRequest) && (offset = text.IndexOf(needle, offset, StringComparison.Ordinal)) >= 0)
                    {
                        list.Add(offset);
                        offset += needle.Length;
                    }

                    return list;
                });
                if (!sheet.Disposed && request == selectionRequest)
                {
                    largeMatches = found;
                    ed.TextArea.TextView.Redraw();
                }
            }

            public async void Brackets()
            {
                int request = ++bracketRequest, old = first;
                first = second = -1;
                const string brackets = "()[]{}";
                int p = ed.CaretOffset;
                var doc = sheet.Doc;
                int k = p > 0 ? brackets.IndexOf(doc.GetCharAt(p - 1)) : -1;
                if (k >= 0)
                    p--;
                else if (p < doc.TextLength)
                    k = brackets.IndexOf(doc.GetCharAt(p));
                if (k >= 0)
                {
                    char a = brackets[k], b = brackets[k ^ 1];
                    int step = k % 2 == 0 ? 1 : -1, depth = 1;
                    int i = p + step;
                    for (; i >= 0 && i < doc.TextLength && Math.Abs(i - p) <= 1024; i += step)
                    {
                        char c = doc.GetCharAt(i);
                        if (c == a)
                            depth++;
                        if (c == b && --depth == 0)
                        {
                            first = p;
                            second = i;
                            break;
                        }
                    }

                    if (first < 0 && i >= 0 && i < doc.TextLength)
                    {
                        if (old >= 0)
                            ed.TextArea.TextView.Redraw();
                        var source = doc.CreateSnapshot();
                        int revision = sheet.Revision;
                        int match = await Task.Run(() =>
                        {
                            while (i >= 0 && i < source.TextLength && request == Volatile.Read(ref bracketRequest))
                            {
                                int lo = step > 0 ? i : Math.Max(0, i - 4095), hi = step > 0 ? Math.Min(source.TextLength, i + 4096) : i + 1;
                                string chunk = source.GetText(lo, hi - lo);
                                for (; i >= lo && i < hi; i += step)
                                {
                                    char c = chunk[i - lo];
                                    if (c == a)
                                        depth++;
                                    if (c == b && --depth == 0)
                                        return i;
                                }
                            }

                            return -1;
                        });
                        if (sheet.Disposed || request != bracketRequest || sheet.Revision != revision)
                            return;
                        if (match >= 0)
                        {
                            first = p;
                            second = match;
                        }
                    }
                }

                if (old >= 0 || first >= 0)
                    ed.TextArea.TextView.Redraw();
            }

            protected override void ColorizeLine(DocumentLine line)
            {
                if (line.Length == 0)
                    return;
                if (sheet.host.Prefs.Dark)
                    ChangeLinePart(line.Offset, line.EndOffset, e =>
                    {
                        var brush = e.TextRunProperties.ForegroundBrush as SolidColorBrush;
                        if (brush != null && Math.Max(brush.Color.R, Math.Max(brush.Color.G, brush.Color.B)) < 200)
                        {
                            var c = brush.Color;
                            e.TextRunProperties.SetForegroundBrush(new SolidColorBrush(Color.FromRgb((byte)(135 + c.R * .45), (byte)(135 + c.G * .45), (byte)(135 + c.B * .45))));
                        }
                    });
                if (sheet.Highlight && selected.Length > 8192 && largeMatches != null)
                {
                    int n = largeMatches.BinarySearch(line.Offset - selected.Length + 1);
                    if (n < 0)
                        n = ~n;
                    for (; n < largeMatches.Count && largeMatches[n] < line.EndOffset; n++)
                        MarkRange(line, largeMatches[n], selected.Length);
                }
                else if (sheet.Highlight && selected.Length > 0 && selected.Length <= 8192)
                {
                    int start = Math.Max(0, line.Offset - selected.Length + 1), end = Math.Min(sheet.Doc.TextLength, line.EndOffset + selected.Length - 1);
                    string area = sheet.Doc.GetText(start, end - start);
                    int i = 0;
                    while ((i = area.IndexOf(selected, i, StringComparison.Ordinal)) >= 0)
                    {
                        MarkRange(line, start + i, selected.Length);
                        i += selected.Length;
                    }
                }

                foreach (int p in new[]
                {
                    first,
                    second
                }

                )
                    if (p >= line.Offset && p < line.EndOffset)
                        ChangeLinePart(p, p + 1, e =>
                        {
                            e.TextRunProperties.SetBackgroundBrush(sheet.bracketBackground);
                            e.TextRunProperties.SetForegroundBrush(ed.Foreground);
                        });
                if (sheet.Speller != null && line.Length < 32768)
                {
                    try
                    {
                        foreach (var r in sheet.Speller.Errors(sheet.Doc.GetText(line)))
                            if (r.Item2 > 0 && r.Item1 + r.Item2 <= line.Length)
                                ChangeLinePart(line.Offset + r.Item1, line.Offset + r.Item1 + r.Item2, e => e.TextRunProperties.SetTextDecorations(TextDecorations.Underline));
                    }
                    catch (System.Runtime.InteropServices.COMException)
                    {
                    }
                }
            }

            void MarkRange(DocumentLine line, int offset, int length)
            {
                int a = Math.Max(line.Offset, offset), b = Math.Min(line.EndOffset, offset + length);
                if (a < b)
                    ChangeLinePart(a, b, e =>
                    {
                        e.TextRunProperties.SetBackgroundBrush(sheet.matchBackground);
                        e.TextRunProperties.SetForegroundBrush(ed.Foreground);
                    });
            }
        }
    }

}
