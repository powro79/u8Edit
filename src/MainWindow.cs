using EditorIntegration;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Globalization;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml;
using Microsoft.Win32;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace U8Edit
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            Ui.Start(Preferences.Load().UiLanguage);
            ExternalOpen.ResolvePaths(args);
            try
            {
                using (var external = new ExternalOpen("u8Edit"))
                {
                    if (!external.TakeOwnershipOrForward(args))
                        return;
                    EmbeddedFiles.RegisterAssemblies();
                    RunEditor(args, external);
                }
            }
            catch (IOException ex)
            {
                DialogMessage.Show(null, ex.Message, "u8Edit", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (UnauthorizedAccessException ex)
            {
                DialogMessage.Show(null, ex.Message, "u8Edit", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Install the resolver before the JIT binds any editor types.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void RunEditor(string[] args, ExternalOpen external)
        {
            var app = new Application();
            app.DispatcherUnhandledException += (s, e) =>
            {
                DialogMessage.Show(null, e.Exception.Message, "u8Edit", MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
            };
            var window = new MainWindow(args);
            external.Listen(paths =>
            {
                var open = app.Dispatcher.BeginInvoke(DispatcherPriority.Background,
                    new Action(() => OpenExternalFiles(app, paths)));
                if (open.Status == DispatcherOperationStatus.Aborted)
                    throw new InvalidOperationException();
            });
            app.Run(window);
        }

        static void OpenExternalFiles(Application app, string[] paths)
        {
            var windows = app.Windows.OfType<MainWindow>().Where(w => w.IsVisible).ToArray();
            var target = windows.FirstOrDefault(w => w.IsActive) ?? windows.FirstOrDefault();
            if (target == null)
                return;

            var window = target;
            foreach (string path in paths)
            {
                window = windows.FirstOrDefault(w => w.HasOpenOrQueuedPath(path)) ?? target;
                window.QueueExternalFile(path);
            }
            ExternalOpen.BringToForeground(new WindowInteropHelper(window).Handle);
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
        double untitledTabWidth;
        const double StandardTabWidth = 152;
        readonly ObservableCollection<TabItem> tabOrder = new ObservableCollection<TabItem>();
        internal TabDrag TabDrag { get; private set; }
        readonly TreeView tree = new TreeView();
        readonly TextBlock status = new TextBlock { TextAlignment = TextAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock fileState = new TextBlock { Margin = new Thickness(7, 0, 16, 0) };
        readonly System.Windows.Shapes.Ellipse stateDot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7 };
        readonly Menu menu = new Menu();
        readonly DispatcherTimer monitor = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1.3)
        };
        readonly Dictionary<Sheet, Tuple<DateTime, long>> observed = new Dictionary<Sheet, Tuple<DateTime, long>>();
        readonly Dictionary<Sheet, byte[]> declined = new Dictionary<Sheet, byte[]>();
        readonly Dictionary<KeyGesture, Action> keys = new Dictionary<KeyGesture, Action>();
        readonly Queue<string> externalFiles = new Queue<string>();
        bool working, checking, closing;
        int untitled;
        MenuItem recents;
        internal Sheet Current => tabs.SelectedItem == null ? null : (Sheet)((TabItem)tabs.SelectedItem).Tag;
        internal Sheet[] Sheets => tabs.Items.Cast<TabItem>().Select(t => (Sheet)t.Tag).ToArray();

        public MainWindow(string[] args)
        {
            var workArea = SystemParameters.WorkArea;
            Width = Math.Min(1240, workArea.Width);
            Height = Math.Min(832, workArea.Height);
            MinWidth = 640;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Title = "u8Edit";
            FontFamily = new FontFamily("Inter, Segoe UI");
            Resources.MergedDictionaries.Add(LoadStyles("Chrome.xaml"));
            UpdateLanguageResources();
            using (var stream = EmbeddedFiles.Open("assets/u8Edit.ico"))
            {
                var frames = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames;
                Icon = frames[frames.Count - 1];
                BuildHeader(frames.First(f => f.PixelWidth == 48));
            }
            using (var stream = EmbeddedFiles.Open("assets/Markdown.xshd"))
            using (var reader = XmlReader.Create(stream))
                MarkdownSyntax = HighlightingLoader.Load(reader, HighlightingManager.Instance);
            Content = root;
            BuildStatus();
            tabs.SetResourceReference(Control.TemplateProperty, "DocumentTabs");
            tabs.ItemContainerStyle = (Style)FindResource("DocumentTab");
            tabs.ItemsSource = tabOrder;
            CommandBindings.Add(new CommandBinding(ApplicationCommands.New, (s, e) => { if (!working) New(); },
                (s, e) => e.CanExecute = !working));
            BuildFindBar();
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
                        if (page == null || page != Current) return;
                        page.Tab.BringIntoView();
                        if (OwnedWindows.Count == 0)
                            page.Active?.Focus();
                    }));
                }
            };
            PreviewKeyDown += (s, e) =>
            {
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (key == Key.Escape && TabDrag?.Cancel() == true)
                {
                    e.Handled = true;
                    return;
                }
                if (key == Key.Escape && findBar.IsVisible)
                {
                    CloseFind();
                    e.Handled = true;
                    return;
                }
                if (findField.IsKeyboardFocusWithin && Keyboard.Modifiers == ModifierKeys.Control &&
                    new[] { Key.A, Key.C, Key.V, Key.X, Key.Z, Key.Y }.Contains(key)) return;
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
                TabDrag?.Cancel();
                monitor.Stop();
                foreach (var page in Sheets)
                    page.Dispose();
            };
            monitor.Tick += async (s, e) => await CheckDisk();
            Loaded += (s, e) =>
            {
                SetupTabScrolling();
                New();
                monitor.Start();
                if (args.Length > 0)
                    Run(() => OpenPaths(args));
            };
        }

        void UpdateLanguageResources()
        {
            foreach (var key in new[] { "Tabs.Close", "Tabs.New", "Tabs.Left", "Tabs.Right", "Tabs.All",
                "Preview.Close", "View.Close", "Common.Folder" })
                Resources[key] = Ui.Text[key];
            Resources["Tabs.NewTip"] = Ui.Text["Tabs.New"] + " (Ctrl+N)";
            // Tab scrolling and drag insertion rely on equal widths. Reserve room for the
            // localized title and its number, plus the glyph, change indicator and close button.
            var sample = new FormattedText(Ui.Text.Format("File.Untitled", 999), CultureInfo.CurrentCulture,
                Ui.Language.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                new Typeface(FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                FontSize, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            untitledTabWidth = Math.Min(260, Math.Max(StandardTabWidth, Math.Ceiling(sample.Width) + 74));
            menu.FlowDirection = folder.FlowDirection = fileState.FlowDirection = status.FlowDirection =
                findBar.FlowDirection = Ui.Language.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        }

        // Recreate only the presentation. Keep the existing editor controls and their histories.
        internal void RefreshLanguage()
        {
            Prefs.UiLanguage = Ui.Preference?.Tag;
            UpdateLanguageResources();
            menu.Items.Clear();
            keys.Clear();
            MakeMenus();
            BuildFindBar();
            foreach (var page in Sheets)
            {
                if (page.Path == null && page.UntitledNumber > 0)
                    page.Untitled = Ui.Text.Format("File.Untitled", page.UntitledNumber);
                foreach (var pane in page.Panes) pane.ContextMenu = EditorMenu(page, pane);
                page.MarkdownView?.Schedule();
            }
            Refresh();
        }

        void SetupTabScrolling()
        {
            var row = (Border)tabs.Template.FindName("TabRow", tabs);
            var area = (Grid)tabs.Template.FindName("TabArea", tabs);
            var viewport = (ScrollViewer)tabs.Template.FindName("TabViewport", tabs);
            var headers = (StackPanel)viewport.Content;
            var arrows = (StackPanel)tabs.Template.FindName("TabArrows", tabs);
            var left = (Button)tabs.Template.FindName("ScrollTabsLeft", tabs);
            var right = (Button)tabs.Template.FindName("ScrollTabsRight", tabs);
            var more = (Button)tabs.Template.FindName("AllOpenFiles", tabs);
            double tabWidth = 0, scrollTarget = 0;
            int wheelRemainder = 0;

            void FitTabs(object sender, SizeChangedEventArgs args)
            {
                if (tabs.Items.Count == 0) return;
                tabWidth = ((TabItem)tabs.Items[0]).ActualWidth;
                if (tabWidth <= 0) return;
                double room = area.ActualWidth;
                bool overflow = tabs.Items.Count * tabWidth > room;
                wheelRemainder = 0;
                arrows.Visibility = overflow ? Visibility.Visible : Visibility.Collapsed;
                if (overflow) room -= left.Width + right.Width + more.Width;
                TabDrag.DropWidth = room;
                // Leave room for complete tabs, including their close buttons.
                viewport.Width = Math.Max(1, Math.Floor(room / tabWidth)) * tabWidth;
            }

            void ScrollTabs(int count)
            {
                // Several wheel events can arrive before the next layout updates HorizontalOffset.
                scrollTarget = Math.Max(0, Math.Min(viewport.ScrollableWidth, scrollTarget + count * tabWidth));
                viewport.ScrollToHorizontalOffset(scrollTarget);
            }

            var marker = (Border)tabs.Template.FindName("TabInsertion", tabs);
            TabDrag = new TabDrag(row, viewport, marker, tabOrder, ScrollTabs);
            Deactivated += (s, e) => TabDrag.Cancel();
            area.SizeChanged += FitTabs;
            headers.SizeChanged += FitTabs;
            viewport.SizeChanged += (s, e) => Current?.Tab.BringIntoView();
            viewport.ScrollChanged += (s, e) =>
            {
                scrollTarget = viewport.HorizontalOffset;
                left.IsEnabled = viewport.HorizontalOffset > 0;
                right.IsEnabled = viewport.HorizontalOffset < viewport.ScrollableWidth;
            };
            left.Click += (s, e) => ScrollTabs(-1);
            right.Click += (s, e) => ScrollTabs(1);
            row.MouseLeave += (s, e) => wheelRemainder = 0;
            row.PreviewMouseWheel += (s, e) =>
            {
                e.Handled = true;
                if (viewport.ScrollableWidth <= 0) return;
                if (Math.Sign(e.Delta) != Math.Sign(wheelRemainder))
                    wheelRemainder = 0;
                wheelRemainder += e.Delta;
                int steps = wheelRemainder / Mouse.MouseWheelDeltaForOneLine;
                wheelRemainder %= Mouse.MouseWheelDeltaForOneLine;
                if (steps != 0) ScrollTabs(-steps);
            };

            var files = new ContextMenu
            {
                PlacementTarget = more,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom
            };
            more.ContextMenu = files;
            more.Click += (s, e) => files.IsOpen = true;
            files.Opened += (s, e) =>
            {
                foreach (var sheet in Sheets)
                {
                    var item = Group(files, sheet.Name.Replace("_", "__"));
                    item.IsChecked = sheet == Current;
                    item.ToolTip = sheet.Path;
                    item.Click += (sender, args) => { if (!sheet.Disposed) Activate(sheet); };
                }
            };
            files.Closed += (s, e) => files.Items.Clear();
        }

        void BuildHeader(ImageSource mark)
        {
            var header = new DockPanel { MinHeight = 31 };
            header.SetResourceReference(Panel.BackgroundProperty, "Paper");
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 0, 10, 0) };
            brand.Children.Add(new Image { Source = mark, Width = 21, Height = 21 });
            brand.Children.Add(new TextBlock { Text = "u8Edit", FontSize = 16, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
            header.Children.Add(brand);
            var divider = new Border { Width = 1, Height = 16, Margin = new Thickness(0, 0, 4, 0) };
            divider.SetResourceReference(Border.BackgroundProperty, "Outline");
            header.Children.Add(divider);
            menu.SetResourceReference(Control.TemplateProperty, "MenuRow");
            header.Children.Add(new ScrollViewer { Content = menu, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled });
            var frame = new Border { Child = header, BorderThickness = new Thickness(0, 0, 0, 1) };
            frame.SetResourceReference(Border.BorderBrushProperty, "Outline");
            DockPanel.SetDock(frame, Dock.Top);
            root.Children.Add(frame);
        }

        void BuildStatus()
        {
            var row = new DockPanel { Margin = new Thickness(12, 4, 12, 4) };
            row.Children.Add(stateDot);
            row.Children.Add(fileState);
            status.FontFamily = new FontFamily("IBM Plex Mono, Consolas");
            status.SetResourceReference(TextBlock.ForegroundProperty, "StatusInk");
            status.VerticalAlignment = fileState.VerticalAlignment = VerticalAlignment.Center;
            status.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = status });
            row.Children.Add(status);
            var bar = new Border { Child = row, MinHeight = 26 };
            bar.SetResourceReference(TextElement.ForegroundProperty, "StatusInk");
            bar.SetResourceReference(Border.BackgroundProperty, "StatusBar");
            DockPanel.SetDock(bar, Dock.Bottom);
            root.Children.Add(bar);
        }

        public void Refresh()
        {
            var d = Current;
            var pages = Sheets;
            double width = pages.Any(sh => sh.Path == null) ? untitledTabWidth : StandardTabWidth;
            foreach (var sh in pages)
            {
                if (sh.Tab.Width != width) sh.Tab.Width = width;
                sh.Caption();
            }
            if (d == null || d.Active == null)
            {
                fileState.Text = status.Text = "";
                stateDot.Visibility = Visibility.Hidden;
                return;
            }

            Title = (d.Path ?? d.Name) + (d.Dirty ? " *" : "") + " — u8Edit";
            fileState.Text = d.Dirty ? Ui.Text["Status.Modified"] : d.Path == null ? Ui.Text["Tabs.New"] : Ui.Text["Status.Saved"];
            stateDot.Visibility = Visibility.Visible;
            stateDot.Fill = (Brush)FindResource(d.Dirty ? "ModifiedDot" : "SavedDot");
            string ending = d.Eols.StatusLabel(d.Newline);
            status.Text = (d.Tail ? Ui.Text["Status.Tail"] + "   ·   " : d.ReadOnly ? Ui.Text["Status.ReadOnly"] + "   ·   " : "") +
                Ui.Text.Format("Status.Position", d.Active.TextArea.Caret.Line, d.Active.TextArea.Caret.Column) +
                "   ·   " + Ui.Text.Format("Status.Selected", d.Active.TextArea.Selection.Length) +
                "   ·   " + Ui.Technical(d.Format.Name) + "   ·   " + ending;
        }

        static ResourceDictionary LoadStyles(string name)
        {
            using (var stream = EmbeddedFiles.Open("assets/" + name))
                return (ResourceDictionary)System.Windows.Markup.XamlReader.Load(stream);
        }

        ResourceDictionary darkControls;
        static void ApplyPreferences(Preferences preferences)
        {
            foreach (var window in Application.Current.Windows.OfType<MainWindow>())
            {
                window.Prefs = preferences;
                window.ApplyTheme();
            }
        }

        private ResourceDictionary colourOverrides;
        private void ApplyPaletteResources(Palette p)
        {
            if (colourOverrides != null) Resources.MergedDictionaries.Remove(colourOverrides);
            colourOverrides = null;
            if (p == null) return;
            var colours = new Dictionary<string, int>
            {
                { "Paper", p.Paper }, { "Ink", p.Ink }, { "MutedInk", p.Muted }, { "AccentInk", p.Accent },
                { "Surface", p.Surface }, { "TabStrip", p.Tabs }, { "Outline", p.Outline },
                { "Hover", Palette.Blend(p.Paper, p.Accent, 16) }, { "Pressed", Palette.Blend(p.Paper, p.Accent, 25) },
                { "Selection", p.Selection }, { "SelectionInk", p.SelectionInk },
                { "CurrentLine", Palette.Blend(p.Paper, p.Accent, 9) }, { "Bracket", Palette.Blend(p.Paper, 0x55AA88, 30) },
                { "Match", Palette.Blend(p.Paper, 0xD29E35, 28) }, { "StatusBar", p.Rail }, { "StatusInk", p.RailInk },
                { "DiffAdded", Palette.Blend(p.Paper, 0x329956, 32) }, { "DiffRemoved", Palette.Blend(p.Paper, 0xC65065, 32) }
            };
            colourOverrides = new ResourceDictionary();
            foreach (var entry in colours)
            {
                int rgb = entry.Value;
                var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
                brush.Freeze();
                colourOverrides[entry.Key] = brush;
            }
            Resources.MergedDictionaries.Add(colourOverrides);
        }

        void ApplyTheme()
        {
            var res = Resources;
            if (Prefs.Dark && darkControls == null)
                darkControls = LoadStyles("Dark.xaml");
            if (Prefs.Dark && !res.MergedDictionaries.Contains(darkControls))
                res.MergedDictionaries.Add(darkControls);
            else if (!Prefs.Dark && darkControls != null)
                res.MergedDictionaries.Remove(darkControls);
            var palette = Palette.Find(Prefs.ThemeName);
            ApplyPaletteResources(palette);
            var paper = (Brush)FindResource("Paper");
            var ink = (Brush)FindResource("Ink");
            Background = root.Background = menu.Background = paper;
            Foreground = menu.Foreground = ink;
            foreach (var k in new[]
            {
                SystemColors.ControlBrushKey,
                SystemColors.MenuBrushKey,
                SystemColors.WindowBrushKey,
                SystemColors.ControlLightBrushKey
            }

            )
                if (Prefs.Dark || palette != null)
                    res[k] = paper;
                else
                    res.Remove(k);
            foreach (var k in new[]
            {
                SystemColors.ControlTextBrushKey,
                SystemColors.WindowTextBrushKey,
                SystemColors.MenuTextBrushKey
            }

            )
                if (Prefs.Dark || palette != null)
                    res[k] = ink;
                else
                    res.Remove(k);
            tree.Background = (Brush)FindResource("Surface");
            tree.Foreground = ink;
            foreach (var page in Sheets)
            {
                page.Apply();
                page.MarkdownView?.ApplyTheme();
            }
            Refresh();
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
                DrainExternalFiles();
            }
        }

        internal void Error(Exception ex) => DialogMessage.Show(this, ex.Message, "u8Edit", MessageBoxButton.OK, MessageBoxImage.Warning);
        static Func<Task> Sync(Action a) => () =>
        {
            a();
            return Task.CompletedTask;
        };
        internal void Activate(Sheet s)
        {
            if (Current == s)
                s.Tab.BringIntoView();
            else
                tabs.SelectedItem = s.Tab;
            Refresh();
        }

        void New()
        {
            Add(new Sheet(this, Ui.Text.Format("File.Untitled", ++untitled), null, new TextDocument(), null) { UntitledNumber = untitled });
        }

        void Add(Sheet s)
        {
            tabOrder.Add(s.Tab);
            Activate(s);
            s.Active.Focus();
        }

        internal bool HasOpenOrQueuedPath(string path)
        {
            return FindOpenPath(path) != null || externalFiles.Contains(path, StringComparer.OrdinalIgnoreCase);
        }

        internal void QueueExternalFile(string path)
        {
            externalFiles.Enqueue(path);
            if (externalFiles.Count == 1)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(DrainExternalFiles));
        }

        void DrainExternalFiles()
        {
            if (working || checking || closing || externalFiles.Count == 0)
                return;
            Run(async () =>
            {
                while (externalFiles.Count != 0)
                {
                    await OpenPaths(new[] { externalFiles.Peek() });
                    externalFiles.Dequeue();
                }
            });
        }

        Sheet FindOpenPath(string path)
        {
            return Sheets.FirstOrDefault(s => string.Equals(s.Path, path, StringComparison.OrdinalIgnoreCase));
        }

        internal async Task<Sheet> OpenPath(string input, TextFormat encoding = null)
        {
            string path = Path.GetFullPath(input);
            var existing = FindOpenPath(path);
            if (existing != null)
            {
                Activate(existing);
                return existing;
            }

            var loaded = await Load(path, encoding);
            // A search result can open a file while another open is awaiting disk I/O.
            existing = FindOpenPath(path);
            if (existing != null)
            {
                Activate(existing);
                return existing;
            }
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
                Error(new IOException(Ui.Text["File.RecentError"] + " " + ex.Message));
            }
        }

        async Task Open()
        {
            var d = new OpenFileDialog
            {
                Multiselect = true,
                Filter = Ui.Text["File.All"] + "|*.*"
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
                    Filter = Ui.Text["File.All"] + "|*.*",
                    AddExtension = false,
                    OverwritePrompt = true
                };
                if (dlg.ShowDialog(this) != true)
                    return false;
                path = dlg.FileName;
            }

            if (Sheets.Any(sh => sh != s && string.Equals(sh.Path, path, StringComparison.OrdinalIgnoreCase)))
                throw new IOException(Ui.Text["File.Duplicate"]);
            bool same = string.Equals(s.Path, path, StringComparison.OrdinalIgnoreCase);
            if (same && s.ReadOnly)
                throw new IOException(Ui.Text["File.ReadOnly"]);
            byte[] expected = same ? s.Disk.Hash : null;
            if (File.Exists(path))
            {
                byte[] current = await Task.Run(() =>
                {
                    using (var f = File.OpenRead(path))
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                        return sha.ComputeHash(f);
                });
                if (same && !current.SequenceEqual(expected) && DialogMessage.Show(this, Ui.Text["File.Overwrite"],
                    Ui.Text["File.Save"] + " " + Ui.Technical(s.Name), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                    return false;
                expected = current;
            }
            else if (same && DialogMessage.Show(this, Ui.Text["File.Recreate"], Ui.Text["File.Save"] + " " + Ui.Technical(s.Name), MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return false;
            else
                expected = null;
            var snapshot = s.Doc.CreateSnapshot();
            int version = s.Revision;
            var format = s.Format;
            s.Busy = true;
            try
            {
                DiskFile disk;
                try
                {
                    disk = await Task.Run(() => DiskFile.Save(path, snapshot, format, expected));
                }
                catch (EncoderFallbackException)
                {
                    await CheckEncoding(s, format, EncodingAction.FailedSave);
                    return false;
                }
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
            var choice = DialogMessage.Show(this, Ui.Text.Format("File.SaveChanges", Ui.Technical(s.Name)), "u8Edit", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (choice == MessageBoxResult.Yes)
                return await Save(s, false) && !s.Dirty;
            return choice == MessageBoxResult.No;
        }

        void Remove(Sheet s)
        {
            s.Dispose();
            observed.Remove(s);
            declined.Remove(s);
            tabOrder.Remove(s.Tab);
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
                            DialogMessage.Show(this, Ui.Text.Format("File.Removed", Ui.Technical(s.Name)), "u8Edit");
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
                        if (DialogMessage.Show(this, Ui.Text.Format("File.Reload", Ui.Technical(s.Name)) + (s.Dirty ? " " + Ui.Text["File.Discard"] : ""),
                            Ui.Text["File.External"], MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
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
                status.Text = Ui.Text["File.Monitor"] + ": " + ex.Message;
            }
            finally
            {
                checking = false;
                DrainExternalFiles();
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
                throw new IOException(Ui.Text["File.SaveBeforeTail"]);
            if (!await CanDiscard(s))
                return;
            int rev = s.Revision;
            var data = await Load(s.Path, s.Format);
            if (s.Revision != rev)
                throw new IOException(Ui.Text["File.ChangedTail"]);
            s.Tail = true;
            s.Reload(data.Item2, data.Item1);
            observed.Remove(s);
        }

        void MakeFolder()
        {
            var folderTitle = new TextBlock();
            folderTitle.SetResourceReference(TextBlock.TextProperty, "Common.Folder");
            var top = new PaneHeader(folderTitle, "View.Close", () =>
            {
                folder.Visibility = Visibility.Collapsed;
                tree.Items.Clear();
            });
            tree.BorderThickness = new Thickness(0, 0, 1, 0);
            tree.SetResourceReference(Control.BorderBrushProperty, "Outline");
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

        void Folder()
        {
            var path = FolderPicker.Show(this);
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
