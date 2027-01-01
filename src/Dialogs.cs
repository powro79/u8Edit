using EditorIntegration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace U8Edit
{
    internal static class DialogMessage
    {
        internal static MessageBoxOptions Options => Ui.Language.RightToLeft
            ? MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading : MessageBoxOptions.None;

        internal static MessageBoxResult Show(Window owner, string text, string title,
            MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.None,
            MessageBoxResult initial = MessageBoxResult.None)
        {
            return owner == null ? MessageBox.Show(text, title, buttons, icon, initial, Options)
                                 : MessageBox.Show(owner, text, title, buttons, icon, initial, Options);
        }
    }

    internal class FormWindow : Window
    {
        public readonly StackPanel Fields = new StackPanel();
        protected readonly WrapPanel Buttons = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right
        };
        public FormWindow(Window owner, string title, double width = 430)
        {
            Owner = owner;
            FlowDirection = Ui.Language.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            FontFamily = owner.FontFamily;
            Title = title;
            Width = width;
            MaxWidth = SystemParameters.WorkArea.Width;
            SizeToContent = SizeToContent.Height;
            MaxHeight = Math.Max(360, SystemParameters.WorkArea.Height - 35);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Resources.MergedDictionaries.Add(owner.Resources);
            SetResourceReference(BackgroundProperty, "Paper");
            SetResourceReference(ForegroundProperty, "Ink");
            var panel = new DockPanel
            {
                Margin = new Thickness(14)
            };
            DockPanel.SetDock(Buttons, Dock.Bottom);
            panel.Children.Add(Buttons);
            panel.Children.Add(new ScrollViewer { Content = Fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = panel;
        }

        public void Field(string name, FrameworkElement input)
        {
            Fields.Children.Add(FieldLabel(name, input, 5, 3));
            Fields.Children.Add(input);
        }

        protected static Label FieldLabel(string name, FrameworkElement input, double top, double bottom)
        {
            System.Windows.Automation.AutomationProperties.SetName(input, name);
            return new Label {
                Content = new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap },
                Target = input, Padding = new Thickness(0, top, 0, bottom)
            };
        }

        public TextBlock Note(string value)
        {
            var b = new TextBlock
            {
                Text = value,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 0, 4)
            };
            Fields.Children.Add(b);
            return b;
        }

        public Button Button(string name, Action action, bool primary = false, bool cancel = false)
        {
            var b = new Button
            {
                Content = name,
                MinWidth = 74,
                Margin = new Thickness(5, 11, 0, 0),
                Padding = new Thickness(9, 3, 9, 3),
                IsDefault = primary,
                IsCancel = cancel
            };
            b.Click += (s, e) =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Error(ex.Message);
                }
            };
            Buttons.Children.Add(b);
            return b;
        }

        public void Error(string text) => DialogMessage.Show(this, text, "u8Edit", MessageBoxButton.OK, MessageBoxImage.Warning);
        public static ComboBox Choice(IEnumerable<string> items, string selected = null, bool editable = false)
        {
            var list = items.ToArray();
            var c = new ComboBox
            {
                ItemsSource = list,
                IsEditable = editable,
                MinHeight = 24
            };
            c.SelectedItem = selected ?? list.FirstOrDefault();
            if (editable && selected != null)
                c.Text = selected;
            return c;
        }

        public static string Prompt(Window owner, string title, string label, string value = "")
        {
            var d = new FormWindow(owner, title);
            var box = new TextBox
            {
                Text = value
            };
            d.Field(label, box);
            d.Button(Ui.Text["Common.Ok"], () => d.DialogResult = true, true);
            d.Button(Ui.Text["Common.Cancel"], () => d.DialogResult = false, false, true);
            d.Loaded += (s, e) =>
            {
                box.Focus();
                box.SelectAll();
            };
            return d.ShowDialog() == true ? box.Text : null;
        }

        public static string Pick(Window owner, string title, string label, IEnumerable<string> options, string selected = null, bool custom = false)
        {
            var d = new FormWindow(owner, title);
            var c = Choice(options, selected, custom);
            d.Field(label, c);
            d.Button(Ui.Text["Common.Ok"], () => d.DialogResult = true, true);
            d.Button(Ui.Text["Common.Cancel"], () => d.DialogResult = false, false, true);
            return d.ShowDialog() == true ? c.Text : null;
        }

        public static Preferences Settings(Window owner, Preferences p)
        {
            var d = new FormWindow(owner, Ui.Text["Settings.Title"]);
            var font = Choice(Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(f => f), p.Font, true);
            var size = new TextBox
            {
                Text = p.Size.ToString()
            };
            var tab = new TextBox
            {
                Text = p.Tab.ToString()
            };
            var themeIds = new[] { "Light", "Dark" }.Concat(Palette.All.Select(x => x.Name)).ToArray();
            var theme = Choice(themeIds.Select(Ui.ThemeName));
            theme.SelectedIndex = Array.IndexOf(themeIds, p.ThemeName);
            d.Field(Ui.Text["Settings.Font"], font);
            d.Field(Ui.Text["Settings.Size"], size);
            d.Field(Ui.Text["Settings.Theme"], theme);
            d.Field(Ui.Text["Settings.Tab"], tab);
            Preferences result = null;
            d.Button(Ui.Text["Common.Ok"], () =>
            {
                double n;
                int t;
                if (!double.TryParse(size.Text, out n) || !(n >= 6 && n <= 72) || !int.TryParse(tab.Text, out t) || t < 1 || t > 16 || string.IsNullOrWhiteSpace(font.Text))
                    throw new FormatException(Ui.Text["Settings.Invalid"]);
                result = Preferences.Update(x =>
                {
                    x.Font = font.Text;
                    x.Size = n;
                    x.Tab = t;
                    x.ThemeName = themeIds[theme.SelectedIndex];
                });
                d.DialogResult = true;
            }, true);
            d.Button(Ui.Text["Common.Cancel"], () => d.DialogResult = false, false, true);
            d.ShowDialog();
            return result;
        }
    }

    internal sealed class AboutWindow : FormWindow
    {
        public AboutWindow(Window owner) : base(owner, Ui.Text.Format("Common.About", "u8Edit"), 420)
        {
            const string website = "https://www.u8edit.com", email = "info@u8edit.com";
            Icon = owner.Icon;
            ResizeMode = ResizeMode.NoResize;
            var header = new DockPanel { Margin = new Thickness(4, 0, 0, 13) };
            header.Children.Add(new Image { Source = Icon, Width = 34, Height = 34, Margin = new Thickness(0, 0, 11, 0),
                                            FlowDirection = FlowDirection.LeftToRight });
            var name = new StackPanel();
            var version = typeof(AboutWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
            name.Children.Add(new TextBlock { Text = "u8Edit " + version, FontSize = 19, FontWeight = FontWeights.SemiBold,
                                             FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
            var description = new TextBlock { Text = Ui.Text["About.Description"], TextWrapping = TextWrapping.Wrap };
            description.SetResourceReference(TextBlock.ForegroundProperty, "MutedInk");
            name.Children.Add(description);
            header.Children.Add(name);
            Fields.Children.Add(header);
            AddLink(Ui.Text["Common.Website"], website, website);
            AddLink(Ui.Text["Common.Email"], email, "mailto:" + email);
            var license = Note(Ui.Text["Common.License"]);
            license.Margin = new Thickness(4, 10, 0, 0);
            license.SetResourceReference(TextBlock.ForegroundProperty, "MutedInk");
            Button(Ui.Text["Common.Close"], Close, true, true);
        }

        void AddLink(string label, string text, string target)
        {
            var row = new WrapPanel { Margin = new Thickness(4, 4, 0, 5) };
            var caption = new TextBlock { Text = label, MinWidth = 61, TextWrapping = TextWrapping.Wrap,
                                          Margin = new Thickness(0, 0, 8, 0) };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "MutedInk");
            row.Children.Add(caption);
            var link = new Hyperlink(new Run(text)) { NavigateUri = new Uri(target) };
            link.SetResourceReference(TextElement.ForegroundProperty, "AccentInk");
            link.RequestNavigate += (s, e) =>
            {
                e.Handled = true;
                try
                {
                    using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        e.Uri.OriginalString) { UseShellExecute = true })) { }
                }
                catch (System.ComponentModel.Win32Exception ex) { Error(ex.Message); }
            };
            row.Children.Add(new TextBlock(link) { FlowDirection = FlowDirection.LeftToRight });
            Fields.Children.Add(row);
        }
    }

    internal sealed class CryptoWindow : FormWindow
    {
        readonly ComboBox algorithm, mode, keyFormat, outputFormat, prf, padding, tagSize;
        readonly TextBox iterations, iv, salt, tag, aad;
        readonly PasswordBox secret = new PasswordBox();
        readonly TextBlock warning;
        readonly bool encrypt;
        readonly string input;
        readonly Button run;
        bool prepared, running;
        public string Result { get; private set; }

        public CryptoWindow(Window owner, bool encrypt, string input) : base(owner, encrypt ? Ui.Text["Crypto.EncryptText"] : Ui.Text["Crypto.DecryptText"], 500)
        {
            this.encrypt = encrypt;
            this.input = input;
            algorithm = Choice(CryptoOptions.Algorithms);
            mode = Choice(new[] { Ui.Text["Crypto.Password"], Ui.Text["Crypto.RawKey"] });
            keyFormat = Choice(new[] { "Base64", Ui.Text["Crypto.Hex"], "UTF-8" });
            outputFormat = Choice(new[] { "Base64", Ui.Text["Crypto.Hex"] });
            prf = Choice(new[] { "SHA256", "SHA512", "SHA1" });
            padding = Choice(new[] { "PKCS7", Ui.Text["Common.None"] });
            iterations = new TextBox
            {
                Text = "600000"
            };
            iv = new TextBox();
            salt = new TextBox();
            tag = new TextBox();
            Field(Ui.Text["Crypto.Algorithm"], algorithm);
            warning = Note("");
            Field(Ui.Text["Crypto.KeySource"], mode);
            Field(Ui.Text["Crypto.Input"], secret);
            Pair(Ui.Text["Crypto.KeyFormat"], keyFormat, Ui.Text["Crypto.Output"], outputFormat);
            Pair(Ui.Text["Crypto.Hash"], prf, Ui.Text["Crypto.Iterations"], iterations);
            Field(Ui.Text["Crypto.Salt"], salt);
            Field(Ui.Text["Crypto.Iv"], iv);
            tagSize = Choice(new[] { "128", "120", "112", "104", "96" });
            aad = new TextBox();
            foreach (Control technical in new Control[] { algorithm, iterations, iv, salt, prf, tagSize, aad, tag })
                technical.FlowDirection = FlowDirection.LeftToRight;
            Pair(Ui.Text["Crypto.TagBits"], tagSize, Ui.Text["Crypto.Associated"], aad);
            Pair(Ui.Text["Crypto.Tag"], tag, Ui.Text["Crypto.Padding"], padding);
            Note(encrypt ? Ui.Text["Crypto.Generate"] : Ui.Text["Crypto.Original"]);
            Note(Ui.Text["Crypto.History"]);
            run = Button(encrypt ? Ui.Text["Crypto.Encrypt"] : Ui.Text["Crypto.Decrypt"], () => Execute(), true);
            Button(Ui.Text["Common.Cancel"], () => DialogResult = false, false, true);
            algorithm.SelectionChanged += (s, e) => Update();
            mode.SelectionChanged += (s, e) => Update();
            Update();
            Closing += (s, e) =>
            {
                if (running)
                    e.Cancel = true;
            };
            Closed += (s, e) => secret.Clear();
        }

        void Pair(string a, Control x, string b, Control y)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            int i = 0;
            foreach (var pair in new[]
            {
                Tuple.Create(a, x),
                Tuple.Create(b, y)
            }

            )
            {
                var cell = new StackPanel
                {
                    Margin = new Thickness(0, 3, 6, 0)
                };
                cell.Children.Add(FieldLabel(pair.Item1, pair.Item2, 3, 2));
                cell.Children.Add(pair.Item2);
                Grid.SetColumn(cell, i++);
                grid.Children.Add(cell);
            }

            Fields.Children.Add(grid);
        }

        void Update()
        {
            bool gcm = algorithm.SelectedIndex == 0, password = mode.SelectedIndex == 0;
            warning.Text = gcm ? Ui.Text["Crypto.Authenticated"] :
                (algorithm.SelectedIndex >= 3 ? Ui.Text["Crypto.Legacy"] + " " : "") + Ui.Text["Crypto.Cbc"];
            tag.IsEnabled = tagSize.IsEnabled = aad.IsEnabled = gcm;
            tag.IsReadOnly = encrypt;
            padding.IsEnabled = !gcm;
            salt.IsEnabled = iterations.IsEnabled = prf.IsEnabled = password;
            keyFormat.IsEnabled = !password;
        }

        async void Execute()
        {
            if (prepared)
            {
                DialogResult = true;
                return;
            }

            int n = 0;
            if (mode.SelectedIndex == 0 && !int.TryParse(iterations.Text, out n))
            {
                Error(Ui.Text["Crypto.Integer"]);
                return;
            }

            var o = new CryptoOptions
            {
                Algorithm = algorithm.Text,
                KeyMode = mode.SelectedIndex == 0 ? "Password (PBKDF2)" : "Raw key",
                KeyFormat = keyFormat.SelectedIndex == 1 ? "Hex" : keyFormat.Text,
                OutputFormat = outputFormat.SelectedIndex == 1 ? "Hex" : "Base64",
                Secret = secret.Password,
                IV = iv.Text,
                Salt = salt.Text,
                Tag = tag.Text,
                TagBytes = int.Parse(tagSize.Text) / 8,
                AssociatedData = aad.Text,
                Prf = prf.Text,
                Padding = padding.SelectedIndex == 1 ? "None" : "PKCS7",
                Iterations = n
            };
            running = true;
            run.IsEnabled = Fields.IsEnabled = false;
            try
            {
                Result = await Task.Run(() => Crypto.Transform(input, o, encrypt));
                running = false;
                if (!encrypt)
                {
                    DialogResult = true;
                    return;
                }

                prepared = true;
                secret.Clear();
                iv.Text = o.IV;
                salt.Text = o.Salt;
                tag.Text = o.Tag;
                Fields.IsEnabled = true;
                foreach (var c in new Control[]
                {
                    algorithm,
                    mode,
                    secret,
                    keyFormat,
                    outputFormat,
                    prf,
                    padding,
                    tagSize
                }

                )
                    c.IsEnabled = false;
                foreach (var c in new[]
                {
                    iv,
                    salt,
                    tag,
                    iterations,
                    aad
                }

                )
                    c.IsReadOnly = true;
                warning.Text = Ui.Text["Crypto.Complete"];
                Button(Ui.Text["Crypto.Copy"], () => Clipboard.SetText(o.Algorithm + "\nCiphertext: " + o.OutputFormat + "\nKey source: " + o.KeyMode + (o.KeyMode == "Raw key" ? " (" + o.KeyFormat + ")" : "\nPBKDF2-" + o.Prf + " · " + o.Iterations + " iterations\nSalt (hex): " + o.Salt) + "\nIV/nonce (hex): " + o.IV + (o.Gcm ? "\nTag (" + o.TagBytes * 8 + " bits, hex): " + o.Tag + "\nAssociated data (hex): " + o.AssociatedData : "\nPadding: " + o.Padding)));
                run.Content = Ui.Text["Common.Apply"];
            }
            catch (Exception ex)
            {
                Error(ex is FormatException ? ex.Message : Ui.Text["Crypto.Error"]);
            }
            finally
            {
                o.Secret = "";
                running = false;
                Fields.IsEnabled = run.IsEnabled = true;
            }
        }
    }
}
