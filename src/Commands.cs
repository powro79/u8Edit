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

        static string TransformTitle(string op) => Ui.Text["Transform." + op.Replace(" ", "")];

        void AddLanguage(MenuItem parent, UiLocale locale)
        {
            var option = Group(parent, locale == null ? Ui.Text["Language.System"] : locale.NativeName);
            if (locale != null) option.FlowDirection = locale.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            option.IsChecked = Ui.Preference == locale;
            option.Click += (s, e) =>
            {
                e.Handled = true;
                if (Ui.Preference == locale) return;
                try
                {
                    Ui.Save(locale, Preferences.SaveLanguage);
                    Ui.Start(locale?.Tag);
                    foreach (var window in Application.Current.Windows.OfType<MainWindow>().ToArray())
                        window.RefreshLanguage();
                }
                catch (Exception ex) { Error(ex); }
            };
        }

        void MakeMenus()
        {
            var f = Group(menu, Ui.Access(Ui.Text["Menu.File"], 'F', '_'));
            Command(f, Ui.Access(Ui.Text["File.New"], 'N', '_'), New, "Ctrl+N");
            Command(f, Ui.Text["File.Window"], () => new MainWindow(new string[0]).Show(), "Ctrl+Shift+N");
            Item(f, Ui.Access(Ui.Text["File.Open"], 'O', '_'), Open, "Ctrl+O");
            Command(f, Ui.Access(Ui.Text["File.Folder"], 'f', '_'), Folder);
            recents = Group(f, Ui.Text["File.Recent"]);
            recents.SubmenuOpened += (s, e) =>
            {
                recents.Items.Clear();
                foreach (var path in Preferences.Load().Recent)
                    Item(recents, path.Replace("_", "__"), () => OpenPath(path));
                if (recents.Items.Count > 0)
                    Line(recents);
                Command(recents, Ui.Text["File.ClearHistory"], () => Prefs = Preferences.Update(p => p.Recent.Clear()));
            };
            recents.Items.Add(new MenuItem { Header = Ui.Text["File.ClearHistory"] });
            Line(f);
            Item(f, Ui.Access(Ui.Text["File.Save"], 'S', '_'), () => Save(Current, false), "Ctrl+S");
            Item(f, Ui.Access(Ui.Text["File.SaveAs"], 'a', '_'), () => Save(Current, true), "Ctrl+Shift+S");
            Item(f, Ui.Text["Encoding.Reopen"] + "…", () => EncodingCommand(true));
            Line(f);
            Item(f, Ui.Access(Ui.Text["Tabs.Close"], 't', '_'), () => CloseMany(new[] { Current }), "Ctrl+W");
            Item(f, Ui.Text["Tabs.Others"], () => CloseMany(Sheets.Where(sh => sh != Current)));
            Item(f, Ui.Text["Tabs.CloseAll"], () => CloseMany(Sheets));
            Line(f);
            Command(f, Ui.Text["File.Path"], () => Clipboard.SetText(RequirePath()));
            Command(f, Ui.Text["File.Directory"], () => System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + RequirePath() + "\""));
            Item(f, Ui.Text["Compare.Title"] + "…", Compare);
            Item(f, Ui.Text["File.Tail"], ToggleTail);
            Line(f);
            Command(f, Ui.Text["Print.Preview"] + "…", () => Print(true));
            Command(f, Ui.Access(Ui.Text["Print.Action"], 'P', '_'), () => Print(false), "Ctrl+P");
            if (PackageIdentity.Family == null)
            {
                var explorer = Group(f, Ui.Text["File.Explorer"]);
                var integration = new ExplorerCommand("u8Edit");
                var add = Item(explorer, Ui.Text["Explorer.Add"], Sync(() => integration.SetEnabled(true)));
                var remove = Item(explorer, Ui.Text["Explorer.Remove"], Sync(() => integration.SetEnabled(false)));
                explorer.SubmenuOpened += (s, e) =>
                {
                    add.IsEnabled = !integration.PointsHere;
                    remove.IsEnabled = integration.Registered;
                };
            }
            Line(f);
            Command(f, Ui.Access(Ui.Text["File.Exit"], 'x', '_'), () => Dispatcher.BeginInvoke(new Action(Close)));
            var edit = Group(menu, Ui.Access(Ui.Text["Menu.Edit"], 'E', '_'));
            Command(edit, Ui.Access(Ui.Text["Edit.Undo"], 'U', '_'), () =>
            {
                Current.Writable();
                Current.Active.Undo();
            }, "Ctrl+Z");
            Command(edit, Ui.Access(Ui.Text["Edit.Redo"], 'R', '_'), () =>
            {
                Current.Writable();
                Current.Active.Redo();
            }, "Ctrl+Y");
            Line(edit);
            Command(edit, Ui.Access(Ui.Text["Edit.Cut"], 't', '_'), () =>
            {
                Current.Writable();
                Current.Active.Cut();
            }, "Ctrl+X");
            Command(edit, Ui.Access(Ui.Text["Edit.Copy"], 'C', '_'), () => Current.Active.Copy(), "Ctrl+C");
            Command(edit, Ui.Access(Ui.Text["Edit.Paste"], 'P', '_'), () =>
            {
                Current.Writable();
                Current.Active.Paste();
            }, "Ctrl+V");
            Command(edit, Ui.Access(Ui.Text["Edit.SelectAll"], 'a', '_'), () => Current.Active.SelectAll(), "Ctrl+A");
            Line(edit);
            Command(edit, Ui.Text["Edit.Indent"], () => Indent(true));
            Command(edit, Ui.Text["Edit.Unindent"], () => Indent(false));
            var search = Group(menu, Ui.Access(Ui.Text["Menu.Search"], 'S', '_'));
            Command(search, Ui.Access(Ui.Text["Search.Find"] + "…", 'F', '_'), OpenFind, "Ctrl+F");
            Command(search, Ui.Text["Search.Next"], () => FindNext(false), "F3");
            Command(search, Ui.Text["Search.Previous"], () => FindNext(true), "Shift+F3");
            Command(search, Ui.Text["Search.Advanced"], () => Search(false));
            Command(search, Ui.Access(Ui.Text["Search.Replace"] + "…", 'R', '_'), () => Search(true), "Ctrl+H");
            Command(search, Ui.Text["Search.Selected"], () => Search(false, true));
            Command(search, Ui.Text["Search.InFolder"], () => Search(false, false, true), "Ctrl+Shift+F");
            Command(search, Ui.Access(Ui.Text["Search.GoTo"], 'G', '_'), Goto, "Ctrl+G");
            var view = Group(menu, Ui.Access(Ui.Text["Menu.View"], 'V', '_'));
            Toggle(view, Ui.Text["View.Wrap"], () => Current.Wrap, () =>
            {
                Current.Wrap = !Current.Wrap;
                Current.Apply();
            });
            Toggle(view, Ui.Text["View.White"], () => Current.White, () =>
            {
                Current.White = !Current.White;
                Current.Apply();
            });
            Toggle(view, Ui.Text["View.Highlight"], () => Current.Highlight, () =>
            {
                Current.Highlight = !Current.Highlight;
                Current.Apply();
            });
            Toggle(view, Ui.Text["View.Spell"], () => Current.Speller != null, Spell);
            var split = Group(view, Ui.Text["View.Split"]);
            foreach (var direction in new[] { "Horizontal", "Vertical", "Single" })
                Command(split, Ui.Text["View." + direction], () => Current.Split(direction));
            Toggle(view, Ui.Text["Markdown.Preview"], () => Current.MarkdownView != null, () =>
            {
                if (Current.MarkdownView == null)
                    ShowPreview(Current, true);
                else
                    HidePreview(Current);
            });
            Command(view, Ui.Text["Markdown.Headings"] + "…", () => Headings());
            Command(view, Ui.Text["View.CloseFolder"], () =>
            {
                tree.Items.Clear();
                folder.Visibility = Visibility.Collapsed;
            });
            Line(view);
            var language = Group(view, Ui.Text["Language.Menu"]);
            AddLanguage(language, null);
            Line(language);
            foreach (var locale in UiLocale.All) AddLanguage(language, locale);
            var themes = Group(view, Ui.Text["Theme.Title"]);
            Action<MenuItem, string> addTheme = (parent, name) =>
                Toggle(parent, Ui.ThemeName(name), () => Prefs.ThemeName == name, () =>
                    ApplyPreferences(Preferences.Update(p => p.ThemeName = name)));
            addTheme(themes, "Light");
            addTheme(themes, "Dark");
            Line(themes);
            foreach (var group in Palette.All.GroupBy(p => p.Group))
            {
                var category = Group(themes, Ui.ThemeName(group.Key));
                foreach (var palette in group) addTheme(category, palette.Name);
            }
            var tools = Group(menu, Ui.Access(Ui.Text["Menu.Tools"], 'T', '_'));
            TransformMenus(tools);
            Line(tools);
            Command(tools, Ui.Text["Character.Inspect"] + "…", InspectCharacter);
            Item(tools, Ui.Text["Stats.Document"], Statistics);
            Item(tools, Ui.Text["Encoding.Check"] + "…", () => CheckEncoding(Current, Current.Format, EncodingAction.Check));
            Item(tools, Ui.Text["Encoding.Change"], () => EncodingCommand(false));
            var eol = Group(tools, Ui.Text["Ending.Change"]);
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
                Item(md, op == "Copy" ? Ui.Text["Markdown.Copy"] : Ui.Text.Format("Export.Action", op), () => MarkdownExport(op));
            Line(tools);
            Command(tools, Ui.Text["Settings.Title"] + "…", () =>
            {
                var p = FormWindow.Settings(this, Prefs);
                if (p != null)
                    ApplyPreferences(p);
            });
            var help = Group(menu, Ui.Access(Ui.Text["Menu.Help"], 'H', '_'));
            var guide = new UserGuide(Ui.Language);
            Command(help, guide.Title, () =>
            {
                var dialog = new FormWindow(this, guide.Title + " — u8Edit", 620);
                var content = new TextBox {
                    Text = guide.Body, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(12),
                    Height = Math.Min(460, SystemParameters.WorkArea.Height * 0.6),
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                };
                System.Windows.Automation.AutomationProperties.SetName(content, guide.Title);
                dialog.Fields.Children.Add(content);
                dialog.Button(Ui.Text["Common.Close"], dialog.Close, true, true);
                dialog.ShowDialog();
            });
            Command(help, Ui.Text["About.Notices"], () =>
            {
                var dialog = new FormWindow(this, Ui.Text["About.Notices"], 640);
                dialog.Fields.Children.Add(new TextBox {
                    Text = EmbeddedFiles.LicenseNotices(), IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                    FlowDirection = FlowDirection.LeftToRight,
                    Height = 350, VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                });
                dialog.Button(Ui.Text["Common.Close"], dialog.Close, true, true);
                dialog.ShowDialog();
            });
            Command(help, Ui.Access(Ui.Text.Format("Common.About", "u8Edit"), 'A', '_'), () => new AboutWindow(this).ShowDialog());
        }

        void TransformMenus(ItemsControl rootMenu)
        {
            var names = new[]
            {
                Ui.Text["Transform.Text"],
                Ui.Text["Transform.Lines"],
                Ui.Text["Transform.Structured"],
                Ui.Text["Transform.Encode"]
            };
            for (int i = 0; i < names.Length; i++)
            {
                var m = Group(rootMenu, names[i]);
                foreach (var op in Transforms.Groups[i])
                    Item(m, TransformTitle(op), () => Transform(op));
            }

            Command(rootMenu, Ui.Text["Crypto.Encrypt"] + "…", () => Crypt(true));
            Command(rootMenu, Ui.Text["Crypto.Decrypt"] + "…", () => Crypt(false));
        }

        public ContextMenu EditorMenu(Sheet page, TextEditor pane)
        {
            var m = new ContextMenu { FlowDirection = Ui.Language.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            m.Opened += (s, e) =>
            {
                page.Active = pane;
                Activate(page);
            };
            Command(m, Ui.Text["Edit.Undo"], () =>
            {
                page.Writable();
                pane.Undo();
            });
            Command(m, Ui.Text["Edit.Redo"], () =>
            {
                page.Writable();
                pane.Redo();
            });
            Line(m);
            Command(m, Ui.Text["Edit.Cut"], () =>
            {
                page.Writable();
                pane.Cut();
            });
            Command(m, Ui.Text["Edit.Copy"], pane.Copy);
            Command(m, Ui.Text["Edit.Paste"], () =>
            {
                page.Writable();
                pane.Paste();
            });
            Command(m, Ui.Text["Edit.SelectAll"], pane.SelectAll);
            Line(m);
            TransformMenus(m);
            return m;
        }

        string RequirePath()
        {
            if (Current.Path == null)
                throw new IOException(Ui.Text["File.SaveFirst"]);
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
                arg = FormWindow.Prompt(this, TransformTitle(op), Ui.Text["Common.Text"]);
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
                throw new IOException(Ui.Text["Transform.Changed"]);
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
                throw new InvalidOperationException(Ui.Text["Crypto.Range"]);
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
            var choice = FormWindow.Pick(this, reopen ? Ui.Text["Encoding.Reopen"] : Ui.Text["Encoding.Save"], Ui.Text["Encoding.Choice"], choices.Select(x => x.Name), s.Format.Name, true);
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
                    throw new IOException(Ui.Text["Encoding.ReloadChanged"]);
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
                throw new IOException((action == EncodingAction.FailedSave ? Ui.Text["Encoding.NotSaved"] + " " : "") +
                    Ui.Text["Encoding.Changed"]);

            if (report.Count == 0 && action == EncodingAction.Change)
            {
                sheet.Writable();
                sheet.SetFormat(format);
                return;
            }

            var dialog = new FormWindow(this, Ui.Text["Encoding.Check"] + " — " + Ui.Technical(sheet.Name), 560);
            if (action == EncodingAction.FailedSave)
                dialog.Note(Ui.Text["Encoding.NotSaved"]);
            else if (action == EncodingAction.Change)
                dialog.Note(Ui.Text.Format("Encoding.Still", Ui.Technical(sheet.Format.Name)));
            if (report.Count == 0)
            {
                dialog.Note(Ui.Text.Format("Encoding.Supported", Ui.Technical(format.Name)));
                dialog.Button(Ui.Text["Common.Close"], dialog.Close, true, true);
                dialog.ShowDialog();
                return;
            }

            string summary = Ui.Text.Format("Encoding.Unsupported", Ui.Technical(format.Name), report.Count);
            if (report.Count > report.Offsets.Count)
                summary += " " + Ui.Text.Format("Encoding.First", report.Offsets.Count);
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
                    string position = Ui.Text.Format("Status.Position", line.LineNumber, offset - line.Offset + 1);
                    string character = CharacterInfo.At(sheet.Doc, offset);
                    return $"{position,-18}  {CharacterInfo.CodePoint(character),-8}  {CharacterInfo.Name(character)}";
                }).ToArray(),
                SelectedIndex = 0
            };
            System.Windows.Automation.AutomationProperties.SetName(results, Ui.Text["Encoding.UnsupportedLabel"]);
            dialog.Fields.Children.Add(results);
            dialog.Note(Ui.Text["Encoding.Edit"]);
            dialog.Button(Ui.Text["Encoding.Go"], () => dialog.DialogResult = true, true);
            dialog.Button(Ui.Text["Common.Close"], dialog.Close, false, true);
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
            string value = FormWindow.Prompt(this, Ui.Text["Common.GoTo"], Ui.Text["Search.LineColumn"], s.Active.TextArea.Caret.Line + ", 1");
            if (value == null)
                return;
            var m = Regex.Match(value, @"^\s*(\d+)(?:\s*[:,]\s*(\d+))?\s*$");
            int line, column = 1;
            if (!m.Success || !int.TryParse(m.Groups[1].Value, out line) || line < 1 || line > s.Doc.LineCount || m.Groups[2].Success && !int.TryParse(m.Groups[2].Value, out column) || column < 1 || column > s.Doc.GetLineByNumber(line).Length + 1)
                throw new FormatException(Ui.Text["Search.InvalidPosition"]);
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
                    throw new InvalidOperationException(Ui.Text["Spell.Available"]);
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
                return Ui.Text["Transform.Lines"] + "     " + lines.ToString("N0")
                    + "\n" + Ui.Text["Stats.Words"] + "     " + words.ToString("N0")
                    + "\n" + Ui.Text["Stats.Characters"] + "     " + chars.ToString("N0")
                    + "\n" + Ui.Text["Stats.Bytes"] + " (" + fmt.Name + ")     "
                    + ((long)fmt.Encoding.GetByteCount(text) + fmt.Prefix.Length).ToString("N0");
            });
            DialogMessage.Show(this, stats, s.Name + " — " + Ui.Text["Stats.Title"]);
        }

        async Task Compare()
        {
            var s = Current;
            var dialog = new FormWindow(this, Ui.Text["Compare.Title"], 600);
            dialog.Field(Ui.Text["Compare.Left"], new TextBox { IsReadOnly = true, Text = s.Path ?? s.Name,
                                                               FlowDirection = FlowDirection.LeftToRight });
            var others = Sheets.Where(page => page != s).ToArray();
            var choices = new ComboBox { MinHeight = 24, FlowDirection = FlowDirection.LeftToRight };
            foreach (var page in others)
                choices.Items.Add(new ComboBoxItem { Content = (page.Path ?? page.Name) + (page.Dirty ? " *" : ""), Tag = page });
            if (choices.Items.Count > 0) choices.SelectedIndex = 0;
            dialog.Field(Ui.Text["Compare.Right"], choices);
            dialog.Button(Ui.Text["Common.Browse"], () =>
            {
                var disk = new OpenFileDialog { Title = Ui.Text["Compare.Choose"] };
                if (disk.ShowDialog(dialog) != true) return;
                var entry = new ComboBoxItem { Content = Ui.Text.Format("Compare.Disk", Ui.Technical(disk.FileName)), Tag = disk.FileName };
                choices.Items.Add(entry);
                choices.SelectedItem = entry;
            });
            var compare = dialog.Button(Ui.Text["Compare.Run"], () => dialog.DialogResult = true, true);
            compare.IsEnabled = choices.SelectedItem != null;
            choices.SelectionChanged += (sender, args) => compare.IsEnabled = choices.SelectedItem != null;
            dialog.Button(Ui.Text["Common.Cancel"], dialog.Close, false, true);
            if (dialog.ShowDialog() != true) return;
            object target = ((ComboBoxItem)choices.SelectedItem).Tag;
            var rightTab = target as Sheet;
            var right = rightTab?.Doc.CreateSnapshot();
            var source = s.Doc.CreateSnapshot();
            string rightName = rightTab == null ? Ui.Text.Format("Compare.Disk", Ui.Technical((string)target)) :
                Ui.Text.Format("Compare.Tab", Ui.Technical(rightTab.Path ?? rightTab.Name));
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
                Text = Ui.Text["Compare.Removed"] + "   " + Ui.Technical(s.Name) + "       " + Ui.Text["Compare.Added"] + "   " + rightName,
                FlowDirection = Ui.Language.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8)
            };
            var legend = new ScrollViewer { Content = label, MaxHeight = 110, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            DockPanel.SetDock(legend, Dock.Top);
            panel.Children.Add(legend);
            panel.Children.Add(list);
            new Window
            {
                Owner = this,
                Title = Ui.Text["Compare.Title"],
                FontFamily = FontFamily,
                Background = (Brush)FindResource("Surface"),
                Foreground = (Brush)FindResource("Ink"),
                Width = Math.Min(850, SystemParameters.WorkArea.Width),
                Height = Math.Min(580, SystemParameters.WorkArea.Height),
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
                            Title = Ui.Text["Print.Preview"] + " — " + Ui.Technical(s.Name),
                            Width = Math.Min(820, SystemParameters.WorkArea.Width),
                            Height = Math.Min(660, SystemParameters.WorkArea.Height),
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
                DialogMessage.Show(this, Ui.Text["Markdown.Empty"], Ui.Text["Markdown.Titles"]);
                return;
            }

            var title = FormWindow.Pick(this, Ui.Text["Markdown.Headings"], Ui.Text["Markdown.Heading"], outline.Headings.Select(h => h.ToString()));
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
                    Filter = Ui.Text.Format("Export.Files", action) + "|*." + ext,
                    DefaultExt = ext,
                    FileName = Path.GetFileNameWithoutExtension(s.Name) + "." + ext
                };
                if (dlg.ShowDialog(this) != true)
                    return;
                path = dlg.FileName;
                if (Sheets.Any(sh => string.Equals(sh.Path, path, StringComparison.OrdinalIgnoreCase)))
                    throw new IOException(Ui.Text["File.NotOpen"]);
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
