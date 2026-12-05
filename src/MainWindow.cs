using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml;
using Microsoft.Win32;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using Forms = System.Windows.Forms;

namespace U8Edit
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            EmbeddedFiles.RegisterAssemblies();
            RunEditor(args);
        }

        // Install the resolver before the JIT binds any editor types.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void RunEditor(string[] args)
        {
            var app = new Application();
            app.DispatcherUnhandledException += (s, e) =>
            {
                MessageBox.Show(e.Exception.Message, "u8Edit", MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
            };
            app.Run(new MainWindow(args));
        }
    }

    internal sealed partial class MainWindow : Window
    {
        public Preferences Prefs = Preferences.Load();
        public IHighlightingDefinition MarkdownSyntax;
        readonly DockPanel root = new DockPanel(), folder = new DockPanel
        {
            Width = 225,
            Visibility = Visibility.Collapsed
        };
        readonly TabControl tabs = new TabControl();
        readonly TreeView tree = new TreeView();
        readonly TextBlock status = new TextBlock
        {
            Margin = new Thickness(9, 4, 9, 4)
        };
        readonly Menu menu = new Menu();
        readonly DispatcherTimer monitor = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1.3)
        };
        readonly Dictionary<Sheet, Tuple<DateTime, long>> observed = new Dictionary<Sheet, Tuple<DateTime, long>>();
        readonly Dictionary<Sheet, byte[]> declined = new Dictionary<Sheet, byte[]>();
        readonly Dictionary<KeyGesture, Action> keys = new Dictionary<KeyGesture, Action>();
        bool working, checking, closing;
        int untitled;
        MenuItem recents;
        internal Sheet Current => tabs.SelectedItem == null ? null : (Sheet)((TabItem)tabs.SelectedItem).Tag;
        internal Sheet[] Sheets => tabs.Items.Cast<TabItem>().Select(t => (Sheet)t.Tag).ToArray();

        public MainWindow(string[] args)
        {
            Width = 1050;
            Height = 740;
            MinWidth = 640;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Title = "u8Edit";
            using (var stream = EmbeddedFiles.Open("assets/Markdown.xshd"))
            using (var reader = XmlReader.Create(stream))
                MarkdownSyntax = HighlightingLoader.Load(reader, HighlightingManager.Instance);
            Content = root;
            DockPanel.SetDock(menu, Dock.Top);
            root.Children.Add(menu);
            var bottom = new Border
            {
                Child = status,
                BorderThickness = new Thickness(0, 1, 0, 0),
                BorderBrush = Brushes.Silver
            };
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);
            DockPanel.SetDock(folder, Dock.Left);
            root.Children.Add(folder);
            root.Children.Add(tabs);
            MakeMenus();
            MakeFolder();
            ApplyTheme();
            tabs.SelectionChanged += (s, e) =>
            {
                if (e.Source == tabs)
                {
                    Refresh();
                    var page = Current;
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (page != null && page == Current && OwnedWindows.Count == 0)
                            page.Active?.Focus();
                    }));
                }
            };
            PreviewKeyDown += (s, e) =>
            {
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                foreach (var k in keys)
                    if (k.Key.Key == key && k.Key.Modifiers == Keyboard.Modifiers)
                    {
                        e.Handled = true;
                        k.Value();
                        return;
                    }
            };
            AllowDrop = true;
            PreviewDragOver += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effects = DragDropEffects.Copy;
                    e.Handled = true;
                }
            };
            PreviewDrop += (s, e) =>
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop))
                    return;
                e.Handled = true;
                var paths = (string[])e.Data.GetData(DataFormats.FileDrop);
                Run(() => OpenPaths(paths));
            };
            Closing += (s, e) =>
            {
                if (closing)
                    return;
                if (!working && !checking && Sheets.All(sh => !sh.Dirty))
                {
                    closing = true;
                    return;
                }

                e.Cancel = true;
                if (working || checking)
                    return;
                Dispatcher.BeginInvoke(new Action(() => Run(async () =>
                {
                    foreach (var sh in Sheets)
                        if (!await CanDiscard(sh))
                            return;
                    closing = true;
                    Close();
                })));
            };
            Closed += (s, e) =>
            {
                monitor.Stop();
                foreach (var page in Sheets)
                    page.Dispose();
            };
            monitor.Tick += async (s, e) => await CheckDisk();
            Loaded += (s, e) =>
            {
                New();
                monitor.Start();
                if (args.Length > 0)
                    Run(() => OpenPaths(args));
            };
        }

        public void Refresh()
        {
            var d = Current;
            foreach (var sh in Sheets)
                sh.Caption();
            if (d == null || d.Active == null)
            {
                status.Text = "";
                return;
            }

            Title = (d.Path ?? d.Name) + (d.Dirty ? " *" : "") + " — u8Edit";
            status.Text = d.Format.Name + "     " + (d.Eols.Label == "None" ? (d.Newline == "\n" ? "LF" : "CRLF") : d.Eols.Label) + "     Ln " + d.Active.TextArea.Caret.Line + "    Col " + d.Active.TextArea.Caret.Column + "     Selection " + d.Active.TextArea.Selection.Length + (d.Tail ? "     Tail" : d.ReadOnly ? "     Read-only" : "");
        }

        ResourceDictionary darkControls;
        void ApplyTheme()
        {
            Brush bg = Prefs.Dark ? BrushesFor.Dark : SystemColors.ControlBrush, fg = Prefs.Dark ? Brushes.WhiteSmoke : Brushes.Black;
            Background = root.Background = menu.Background = bg;
            Foreground = menu.Foreground = fg;
            var res = Resources;
            if (Prefs.Dark && darkControls == null)
            {
                using (var stream = EmbeddedFiles.Open("assets/Dark.xaml"))
                    darkControls = (ResourceDictionary)System.Windows.Markup.XamlReader.Load(stream);
            }
            if (Prefs.Dark && !res.MergedDictionaries.Contains(darkControls))
                res.MergedDictionaries.Add(darkControls);
            else if (!Prefs.Dark && darkControls != null)
                res.MergedDictionaries.Remove(darkControls);
            foreach (var k in new[]
            {
                SystemColors.ControlBrushKey,
                SystemColors.MenuBrushKey,
                SystemColors.WindowBrushKey,
                SystemColors.ControlLightBrushKey
            }

            )
                if (Prefs.Dark)
                    res[k] = BrushesFor.Dark;
                else
                    res.Remove(k);
            foreach (var k in new[]
            {
                SystemColors.ControlTextBrushKey,
                SystemColors.WindowTextBrushKey,
                SystemColors.MenuTextBrushKey
            }

            )
                if (Prefs.Dark)
                    res[k] = Brushes.WhiteSmoke;
                else
                    res.Remove(k);
            tabs.Background = tree.Background = Prefs.Dark ? BrushesFor.Dark : Brushes.White;
            tree.Foreground = fg;
            foreach (var page in Sheets)
                page.Apply();
        }

        internal async void Run(Func<Task> action)
        {
            if (working)
                return;
            working = true;
            try
            {
                await action();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Error(ex);
            }
            finally
            {
                working = false;
                Refresh();
            }
        }

        internal void Error(Exception ex) => MessageBox.Show(this, ex.Message, "u8Edit", MessageBoxButton.OK, MessageBoxImage.Warning);
        static Func<Task> Sync(Action a) => () =>
        {
            a();
            return Task.CompletedTask;
        };
        internal void Activate(Sheet s)
        {
            tabs.SelectedItem = s.Tab;
            Refresh();
        }

        void New()
        {
            Add(new Sheet(this, "Untitled " + (++untitled), null, new TextDocument(), null));
        }

        void Add(Sheet s)
        {
            tabs.Items.Add(s.Tab);
            Activate(s);
            s.Active.Focus();
        }

        internal async Task<Sheet> OpenPath(string input, TextFormat encoding = null)
        {
            string path = Path.GetFullPath(input);
            var existing = Sheets.FirstOrDefault(s => string.Equals(s.Path, path, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                Activate(existing);
                return existing;
            }

            var loaded = await Load(path, encoding);
            var blank = Current;
            var page = new Sheet(this, null, path, loaded.Item2, loaded.Item1);
            if (blank != null && blank.Path == null && !blank.Dirty && blank.Doc.TextLength == 0 && Sheets.Length == 1)
                Remove(blank);
            Add(page);
            Remember(path);
            return page;
        }

        static async Task<Tuple<DiskFile, TextDocument>> Load(string path, TextFormat encoding = null)
        {
            var ui = Thread.CurrentThread;
            return await Task.Run(() =>
            {
                var data = DiskFile.Read(path, encoding);
                var doc = new TextDocument(data.Text);
                doc.SetOwnerThread(ui);
                return Tuple.Create(data, doc);
            });
        }

        async Task OpenPaths(IEnumerable<string> paths)
        {
            foreach (var path in paths)
                try
                {
                    await OpenPath(path);
                }
                catch (Exception ex)
                {
                    Error(ex);
                }
        }

        void Remember(string path)
        {
            try
            {
                Prefs = Preferences.Remember(path);
            }
            catch (Exception ex)
            {
                Error(new IOException("The file is open, but the recent-files list could not be saved. " + ex.Message));
            }
        }

        async Task Open()
        {
            var d = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "All files|*.*"
            };
            if (d.ShowDialog(this) == true)
                await OpenPaths(d.FileNames);
        }

        async Task<bool> Save(Sheet s, bool saveAs)
        {
            if (s == null)
                return false;
            string path = s.Path;
            bool choose = path == null || saveAs || s.ReadOnly;
            if (choose)
            {
                var dlg = new SaveFileDialog
                {
                    FileName = s.Path == null ? "" : s.Name,
                    Filter = "All files|*.*",
                    AddExtension = false,
                    OverwritePrompt = true
                };
                if (dlg.ShowDialog(this) != true)
                    return false;
                path = dlg.FileName;
            }

            if (Sheets.Any(sh => sh != s && string.Equals(sh.Path, path, StringComparison.OrdinalIgnoreCase)))
                throw new IOException("That file is already open in another tab.");
            bool same = string.Equals(s.Path, path, StringComparison.OrdinalIgnoreCase);
            if (same && s.ReadOnly)
                throw new IOException("Choose a different destination for this read-only file.");
            byte[] expected = same ? s.Disk.Hash : null;
            if (File.Exists(path))
            {
                byte[] current = await Task.Run(() =>
                {
                    using (var f = File.OpenRead(path))
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                        return sha.ComputeHash(f);
                });
                if (same && !current.SequenceEqual(expected) && MessageBox.Show(this, "The file on disk changed. Overwrite it with the editor contents?", "Save " + s.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                    return false;
                expected = current;
            }
            else if (same && MessageBox.Show(this, "The file was removed. Create it again?", "Save " + s.Name, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return false;
            else
                expected = null;
            var snapshot = s.Doc.CreateSnapshot();
            int version = s.Revision;
            var format = s.Format;
            s.Busy = true;
            try
            {
                var disk = await Task.Run(() => DiskFile.Save(path, snapshot, format, expected));
                s.Path = path;
                s.Disk = disk;
                observed.Remove(s);
                declined.Remove(s);
                s.Tail = false;
                s.WatchFile();
                if (s.Revision == version)
                    s.Doc.UndoStack.MarkAsOriginalFile();
                else
                    s.Doc.UndoStack.DiscardOriginalFileMarker();
                s.Apply();
                s.RefreshLanguage();
                Remember(path);
                Refresh();
                return true;
            }
            finally
            {
                s.Busy = false;
            }
        }

        async Task<bool> CanDiscard(Sheet s)
        {
            if (!s.Dirty)
                return true;
            Activate(s);
            var choice = MessageBox.Show(this, "Save changes to " + s.Name + "?", "u8Edit", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (choice == MessageBoxResult.Yes)
                return await Save(s, false) && !s.Dirty;
            return choice == MessageBoxResult.No;
        }

        void Remove(Sheet s)
        {
            s.Dispose();
            observed.Remove(s);
            declined.Remove(s);
            tabs.Items.Remove(s.Tab);
        }

        public void CloseSheet(Sheet s)
        {
            Run(() => CloseMany(new[] { s }));
        }

        async Task CloseMany(IEnumerable<Sheet> list)
        {
            foreach (var s in list.ToArray())
            {
                if (!await CanDiscard(s))
                    break;
                Remove(s);
            }

            if (tabs.Items.Count == 0)
                New();
        }

        async Task CheckDisk()
        {
            if (working || checking || closing)
                return;
            checking = true;
            try
            {
                foreach (var s in Sheets.Where(p => p.Path != null))
                {
                    if (working || s.Disposed)
                        break;
                    if (!s.Tail && (!IsActive || OwnedWindows.Cast<Window>().Any(w => w.IsVisible)))
                        continue;
                    var info = new FileInfo(s.Path);
                    var stamp = Tuple.Create(info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue, info.Exists ? info.Length : -1L);
                    Tuple<DateTime, long> last;
                    if (!observed.TryGetValue(s, out last))
                        last = Tuple.Create(s.Disk.Modified, s.Disk.Length);
                    if (info.Exists && s.Disk.ReadOnly != info.IsReadOnly)
                    {
                        s.Disk.ReadOnly = info.IsReadOnly;
                        s.Apply();
                        Refresh();
                    }

                    bool signaled = s.DiskSignal;
                    s.DiskSignal = false;
                    if (stamp.Equals(last) && (!info.Exists || !signaled))
                        continue;
                    if (!info.Exists)
                    {
                        observed[s] = stamp;
                        if (!s.Tail)
                            MessageBox.Show(this, s.Name + " was removed. Its text is still open.", "u8Edit");
                        continue;
                    }

                    if (!s.Tail)
                    {
                        var baseline = s.Disk;
                        byte[] current = await Task.Run(() => DiskFile.HashFile(info.FullName));
                        if (s.Disposed || s.Disk != baseline || working)
                            continue;
                        byte[] dismissed;
                        if (current.SequenceEqual(baseline.Hash) || declined.TryGetValue(s, out dismissed) && current.SequenceEqual(dismissed))
                        {
                            observed[s] = stamp;
                            continue;
                        }

                        Activate(s);
                        if (MessageBox.Show(this, s.Name + " changed on disk. Reload it?" + (s.Dirty ? " This discards unsaved edits." : ""), "External change", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                        {
                            observed[s] = stamp;
                            declined[s] = current;
                            continue;
                        }
                    }

                    int rev = s.Revision;
                    var old = s.Disk;
                    if (s.Tail)
                    {
                        var delta = await Task.Run(() => DiskFile.ReadAppend(s.Path, old));
                        if (s.Disposed || s.Revision != rev || s.Disk != old || !s.Tail || working)
                            continue;
                        if (delta != null)
                        {
                            s.Doc.Insert(s.Doc.TextLength, delta.Text);
                            delta.Text = null;
                            s.Disk = delta;
                            s.Doc.UndoStack.ClearAll();
                            s.Doc.UndoStack.MarkAsOriginalFile();
                            s.Active.CaretOffset = s.Doc.TextLength;
                            s.Active.ScrollToEnd();
                            observed.Remove(s);
                            Refresh();
                            continue;
                        }
                    }

                    var loaded = await Load(s.Path);
                    if (s.Disposed || s.Revision != rev || s.Disk != old || working)
                        continue;
                    s.Reload(loaded.Item2, loaded.Item1);
                    observed.Remove(s);
                    declined.Remove(s);
                }
            }
            catch (IOException ex)
            {
                status.Text = ex.Message;
            }
            catch (Exception ex)
            {
                status.Text = "File monitoring: " + ex.Message;
            }
            finally
            {
                checking = false;
            }
        }

        async Task ToggleTail()
        {
            var s = Current;
            if (s.Tail)
            {
                s.Tail = false;
                s.Apply();
                return;
            }

            if (s.Path == null)
                throw new IOException("Save or open a file before enabling tail mode.");
            if (!await CanDiscard(s))
                return;
            int rev = s.Revision;
            var data = await Load(s.Path, s.Format);
            if (s.Revision != rev)
                throw new IOException("The document changed. Enable tail mode again.");
            s.Tail = true;
            s.Reload(data.Item2, data.Item1);
            observed.Remove(s);
        }

        void MakeFolder()
        {
            var top = new DockPanel();
            var hide = new Button
            {
                Content = "×",
                ToolTip = "Close folder",
                Padding = new Thickness(6, 0, 6, 0)
            };
            hide.Click += (s, e) =>
            {
                folder.Visibility = Visibility.Collapsed;
                tree.Items.Clear();
            };
            DockPanel.SetDock(hide, Dock.Right);
            top.Children.Add(hide);
            top.Children.Add(new TextBlock { Text = "Folder", Margin = new Thickness(7, 3, 7, 3) });
            DockPanel.SetDock(top, Dock.Top);
            folder.Children.Add(top);
            folder.Children.Add(tree);
            tree.MouseDoubleClick += (s, e) => OpenTreeFile();
            tree.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                    OpenTreeFile();
            };
        }

        void OpenTreeFile()
        {
            var n = tree.SelectedItem as TreeViewItem;
            var p = n?.Tag as string;
            if (p != null && File.Exists(p))
                Run(() => OpenPath(p));
        }

        internal string PickFolder()
        {
            using (var d = new Forms.FolderBrowserDialog
            {
                ShowNewFolderButton = false
            }

            )
                return d.ShowDialog() == Forms.DialogResult.OK ? d.SelectedPath : null;
        }

        void Folder()
        {
            var path = PickFolder();
            if (path == null)
                return;
            tree.Items.Clear();
            var n = FolderNode(path, true);
            tree.Items.Add(n);
            folder.Visibility = Visibility.Visible;
            n.IsExpanded = true;
        }

        TreeViewItem FolderNode(string path, bool directory)
        {
            var node = new TreeViewItem
            {
                Header = Path.GetFileName(path).Length == 0 ? path : Path.GetFileName(path),
                Tag = path,
                ToolTip = path
            };
            if (directory)
            {
                node.Items.Add("");
                node.Expanded += async (s, e) =>
                {
                    if (e.OriginalSource != node || node.Items.Count != 1 || !(node.Items[0] is string))
                        return;
                    node.Items.Clear();
                    try
                    {
                        var children = await Task.Run(() => new DirectoryInfo(path).EnumerateFileSystemInfos().OrderByDescending(x => x is DirectoryInfo).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray());
                        foreach (var f in children)
                            node.Items.Add(FolderNode(f.FullName, f is DirectoryInfo));
                    }
                    catch (Exception ex)
                    {
                        node.Items.Add(new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap });
                    }
                };
            }

            return node;
        }
    }
}
