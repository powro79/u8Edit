using EditorIntegration;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using ICSharpCode.AvalonEdit.Document;

namespace U8Edit
{
    internal sealed class SearchWindow : FormWindow
    {
        readonly MainWindow host;
        readonly Sheet initial;
        readonly TextBox query = new TextBox(), replacement = new TextBox(), directory = new TextBox();
        readonly ComboBox scope;
        readonly CheckBox regex = new CheckBox
        {
            Content = Ui.Text["Search.Regex"]
        }, cases = new CheckBox
        {
            Content = Ui.Text["Search.Case"]
        }, whole = new CheckBox
        {
            Content = Ui.Text["Search.Word"]
        };
        readonly ListBox results = new ListBox
        {
            Height = 150,
            Visibility = Visibility.Collapsed
        };
        readonly TextBlock report;
        readonly List<Tuple<TextAnchor, TextAnchor>> selection = new List<Tuple<TextAnchor, TextAnchor>>();
        readonly CancellationTokenSource cancel = new CancellationTokenSource();
        bool busy;
        Hit last;
        string lastQuery;
        sealed class Target
        {
            public Sheet Sheet;
            public ITextSource Source;
            public int Start, Length, Version;
            public string Name, Path, NewText;
        }

        sealed class Hit
        {
            public Target Target;
            public int Offset, Length, Line, Column;
            public string Display, Value, Replacement;
            // Anchor both ends of the coordinates between a possible RTL filename and RTL snippet.
            public override string ToString() => Target.Name + " \u200e(" + Line + ", " + Column + ")\u200e    " + Display;
        }

        public SearchWindow(MainWindow window, bool replace, bool folder) : base(window, replace ? Ui.Text["Search.Title"] : Ui.Text["Search.Find"], 620)
        {
            // Match the editor and inline Find. Keep regex delimiters, $1 and paths in logical order.
            query.FlowDirection = replacement.FlowDirection = directory.FlowDirection =
                results.FlowDirection = FlowDirection.LeftToRight;
            host = window;
            initial = window.Current;
            foreach (ISegment r in initial.Active.TextArea.Selection.Segments)
            {
                var a = initial.Doc.CreateAnchor(r.Offset);
                var b = initial.Doc.CreateAnchor(r.EndOffset);
                a.SurviveDeletion = b.SurviveDeletion = true;
                a.MovementType = AnchorMovementType.BeforeInsertion;
                b.MovementType = AnchorMovementType.AfterInsertion;
                selection.Add(Tuple.Create(a, b));
            }

            if (initial.Active.SelectionLength <= 8192)
                query.Text = initial.Active.SelectedText;
            Field(Ui.Text["Search.Find"], query);
            if (replace)
                Field(Ui.Text["Search.With"], replacement);
            var flags = new WrapPanel
            {
                Margin = new Thickness(0, 8, 0, 2)
            };
            foreach (var c in new[]
            {
                regex,
                cases,
                whole
            }

            )
            {
                c.Margin = new Thickness(0, 0, 14, 0);
                flags.Children.Add(c);
            }

            Fields.Children.Add(flags);
            scope = Choice(new[] { Ui.Text["Search.Current"], Ui.Text["Search.Open"], Ui.Text["Search.Selection"], Ui.Text["Common.Folder"] }, folder ? Ui.Text["Common.Folder"] : Ui.Text["Search.Current"]);
            Field(Ui.Text["Search.Scope"], scope);
            var browse = new Button
            {
                Content = Ui.Text["Common.Browse"],
                Margin = new Thickness(6, 0, 0, 0)
            };
            var row = new DockPanel
            {
                Margin = new Thickness(0, 6, 0, 0)
            };
            DockPanel.SetDock(browse, Dock.Right);
            row.Children.Add(browse);
            row.Children.Add(directory);
            Fields.Children.Add(row);
            directory.Text = initial.Path == null ? "" : System.IO.Path.GetDirectoryName(initial.Path);
            browse.Click += (s, e) =>
            {
                try
                {
                    var path = FolderPicker.Show(this);
                    if (path != null)
                        directory.Text = path;
                }
                catch (Exception ex) { Error(ex.Message); }
            };
            Action visibility = () => row.Visibility = scope.SelectedIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
            scope.SelectionChanged += (s, e) =>
            {
                visibility();
                last = null;
            };
            visibility();
            report = Note("");
            Fields.Children.Add(results);
            results.MouseDoubleClick += async (s, e) =>
            {
                if (results.SelectedItem is Hit)
                    try
                    {
                        await Jump((Hit)results.SelectedItem);
                    }
                    catch (Exception ex)
                    {
                        Error(ex.Message);
                    }
            };
            Button(Ui.Text["Search.Next"], () => Go("Next"), true);
            Button(Ui.Text["Search.FindAll"], () => Go("All"));
            Button(Ui.Text["Search.Count"], () => Go("Count"));
            if (replace)
            {
                Button(Ui.Text["Search.Replace"], () => Go("Replace"));
                Button(Ui.Text["Search.All"], () => Go("ReplaceAll"));
            }

            Button(Ui.Text["Common.Close"], Close, false, true);
            Closed += (s, e) => cancel.Cancel();
            Loaded += (s, e) =>
            {
                query.Focus();
                query.SelectAll();
            };
        }

        public void FindAll()
        {
            Go("All");
        }

        List<Target> Targets(int mode)
        {
            var list = new List<Target>();
            var pages = mode == 1 ? host.Sheets : new[]
            {
                mode == 2 ? initial : host.Current
            };
            foreach (var p in pages)
            {
                var source = p.Doc.CreateSnapshot();
                if (mode == 2 && (selection.Count == 0 || selection.All(a => a.Item1.Offset == a.Item2.Offset)))
                    throw new InvalidOperationException(Ui.Text["Search.Select"]);
                var spans = mode == 2 ? selection.Select(x => Tuple.Create(x.Item1.Offset, x.Item2.Offset - x.Item1.Offset)) : new[]
                {
                    Tuple.Create(0, source.TextLength)
                };
                foreach (var span in spans)
                    list.Add(new Target { Sheet = p, Version = p.Revision, Source = source, Start = span.Item1, Length = span.Item2, Name = p.Name, Path = p.Path });
            }

            return list;
        }

        async Task Jump(Hit hit)
        {
            var t = hit.Target;
            var s = t.Sheet ?? await host.OpenPath(t.Path);
            if ((t.Sheet != null && s.Revision != t.Version) || hit.Offset + hit.Length > s.Doc.TextLength || s.Doc.GetText(hit.Offset, hit.Length) != hit.Value)
                throw new IOException(Ui.Text["Search.Result"]);
            host.Activate(s);
            s.Select(hit.Offset, hit.Length);
            last = hit;
        }

        async void Go(string op)
        {
            if (busy)
                return;
            busy = true;
            try
            {
                if (query.Text == "")
                    throw new FormatException(Ui.Text["Search.Required"]);
                int mode = scope.SelectedIndex;
                bool useRegex = regex.IsChecked == true;
                string expr = useRegex ? query.Text : Regex.Escape(query.Text);
                if (whole.IsChecked == true)
                    expr = @"(?<!\w)(?:" + expr + @")(?!\w)";
                var options = RegexOptions.Multiline | RegexOptions.CultureInvariant;
                if (cases.IsChecked != true)
                    options |= RegexOptions.IgnoreCase;
                var pattern = new Regex(expr, options, TimeSpan.FromSeconds(2));
                string subst = replacement.Text, folder = directory.Text;
                if (mode == 3 && (op == "Replace" || op == "ReplaceAll"))
                    throw new InvalidOperationException(Ui.Text["Search.ReadOnly"]);
                if (mode == 3 && op == "Next")
                    op = "All";
                var targets = mode == 3 ? new List<Target>() : Targets(mode);
                string identity = expr + "\n" + options + "\n" + mode;
                if (identity != lastQuery)
                    last = null;
                lastQuery = identity;
                var active = host.Current;
                int offset = active.Active.SelectionStart;
                var same = last != null && last.Target.Sheet == active && last.Offset == offset && last.Length == active.Active.SelectionLength && last.Target.Version == active.Revision;
                bool replaceHere = op == "Replace" && same;
                if (same && !replaceHere)
                    offset += Math.Max(1, last.Length);
                var token = cancel.Token;
                long count = 0;
                int skipped = 0;
                var hits = new List<Hit>();
                Hit first = null, next = null, other = null;
                int otherRank = int.MaxValue, activeIndex = Array.FindIndex(host.Sheets, s => s == active);
                var pages = host.Sheets;
                report.Text = Ui.Text["Search.Searching"];
                results.ItemsSource = null;
                await Task.Run(() =>
                {
                    Action<Target> scan = t =>
                    {
                        token.ThrowIfCancellationRequested();
                        string text = t.Source.GetText(t.Start, t.Length);
                        StringBuilder changed = op == "ReplaceAll" ? new StringBuilder() : null;
                        int pos = 0, line = 1, col = 1, scanned = 0;
                        bool hadMatch = false;
                        if (t.Start > 0 && op == "All")
                            Advance(t.Source.GetText(0, t.Start), t.Start, ref scanned, ref line, ref col);
                        scanned = 0;
                        for (var m = pattern.Match(text); m.Success; m = m.NextMatch())
                        {
                            token.ThrowIfCancellationRequested();
                            count++;
                            hadMatch = true;
                            if (op == "Count")
                                continue;
                            if (changed != null)
                            {
                                changed.Append(text, pos, m.Index - pos).Append(useRegex ? m.Result(subst) : subst);
                                pos = m.Index + m.Length;
                                continue;
                            }

                            if (op == "All" && hits.Count >= 2000)
                                continue;
                            var h = new Hit
                            {
                                Target = t,
                                Offset = t.Start + m.Index,
                                Length = m.Length,
                                Value = m.Value
                            };
                            if (op == "All")
                            {
                                Advance(text, m.Index, ref scanned, ref line, ref col);
                                h.Line = line;
                                h.Column = col;
                                int start = m.Index;
                                while (start > 0 && start > m.Index - 45 && text[start - 1] != '\r' && text[start - 1] != '\n')
                                    start--;
                                int end = m.Index;
                                while (end < text.Length && end < start + 130 && text[end] != '\r' && text[end] != '\n')
                                    end++;
                                h.Display = text.Substring(start, end - start);
                                hits.Add(h);
                                continue;
                            }

                            if (first == null)
                                first = h;
                            if (t.Sheet == active && h.Offset >= offset && next == null)
                            {
                                next = h;
                                h.Replacement = useRegex ? m.Result(subst) : subst;
                            }

                            if (t.Sheet != active)
                            {
                                int rank = (Array.IndexOf(pages, t.Sheet) - activeIndex + pages.Length) % pages.Length;
                                if (rank < otherRank)
                                {
                                    other = h;
                                    otherRank = rank;
                                }
                            }
                        }

                        if (changed != null && hadMatch)
                        {
                            changed.Append(text, pos, text.Length - pos);
                            t.NewText = changed.ToString();
                        }
                    };
                    if (mode != 3)
                        foreach (var t in targets)
                            scan(t);
                    else
                    {
                        if (!Directory.Exists(folder))
                            throw new DirectoryNotFoundException(Ui.Text["Search.Folder"]);
                        var dirs = new Stack<string>();
                        dirs.Push(folder);
                        while (dirs.Count > 0)
                        {
                            token.ThrowIfCancellationRequested();
                            FileSystemInfo[] children;
                            try
                            {
                                children = new DirectoryInfo(dirs.Pop()).GetFileSystemInfos();
                            }
                            catch (UnauthorizedAccessException)
                            {
                                skipped++;
                                continue;
                            }
                            catch (IOException)
                            {
                                skipped++;
                                continue;
                            }

                            foreach (var f in children)
                            {
                                token.ThrowIfCancellationRequested();
                                if ((f.Attributes & FileAttributes.ReparsePoint) != 0)
                                {
                                    skipped++;
                                    continue;
                                }

                                if (f is DirectoryInfo)
                                {
                                    dirs.Push(f.FullName);
                                    continue;
                                }

                                try
                                {
                                    string content = DiskFile.Read(f.FullName).Text;
                                    if (content.IndexOf('\0') >= 0)
                                    {
                                        skipped++;
                                        continue;
                                    }

                                    var target = new Target
                                    {
                                        Name = f.FullName,
                                        Path = f.FullName,
                                        Source = new StringTextSource(content),
                                        Length = content.Length
                                    };
                                    scan(target);
                                    target.Source = null;
                                }
                                catch (UnauthorizedAccessException)
                                {
                                    skipped++;
                                }
                                catch (IOException)
                                {
                                    skipped++;
                                }
                                catch (DecoderFallbackException)
                                {
                                    skipped++;
                                }
                            }
                        }
                    }
                }, token);
                if (token.IsCancellationRequested)
                    return;
                if (op == "All")
                {
                    results.ItemsSource = hits;
                    results.Visibility = Visibility.Visible;
                }
                else if (op == "ReplaceAll")
                {
                    var affected = targets.Where(t => t.NewText != null).GroupBy(t => t.Sheet).ToArray();
                    foreach (var g in affected)
                    {
                        g.Key.Writable();
                        if (g.Any(t => t.Version != g.Key.Revision))
                            throw new IOException(Ui.Text["Search.Changed"]);
                    }

                    if (affected.Length > 0 && DialogMessage.Show(this, Ui.Text.Format("Search.Confirm", count, affected.Length), Ui.Text["Search.All"], MessageBoxButton.OKCancel) != MessageBoxResult.OK)
                        return;
                    foreach (var g in affected)
                        using (g.Key.Doc.RunUpdate())
                            foreach (var t in g.OrderByDescending(t => t.Start))
                                g.Key.Doc.Replace(t.Start, t.Length, t.NewText);
                    last = null;
                }
                else if (op != "Count")
                {
                    var h = next ?? other ?? first;
                    if (h != null)
                    {
                        await Jump(h);
                        if (replaceHere && h.Target.Sheet == active && h.Offset == offset)
                        {
                            active.Writable();
                            active.Doc.Replace(h.Offset, h.Length, h.Replacement);
                            active.Select(h.Offset + h.Replacement.Length, 0);
                            last = null;
                        }
                    }
                }

                report.Text = Ui.Text.Count(op == "ReplaceAll" ? "Search.Replaced" : "Search.Matches", count)
                    + (op == "All" && count > hits.Count ? " · " + Ui.Text.Format("Search.Limit", hits.Count) : "")
                    + (skipped > 0 ? " · " + Ui.Text.Format("Search.Skipped", skipped) : "");
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (IsVisible)
                    Error(ex.Message);
            }
            finally
            {
                busy = false;
            }
        }

        static void Advance(string text, int end, ref int pos, ref int line, ref int col)
        {
            while (pos < end)
            {
                char c = text[pos++];
                if (c == '\r')
                {
                    if (pos < end && text[pos] == '\n')
                        pos++;
                    line++;
                    col = 1;
                }
                else if (c == '\n')
                {
                    line++;
                    col = 1;
                }
                else
                    col++;
            }
        }
    }
}
