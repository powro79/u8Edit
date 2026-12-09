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
            FontFamily = owner.FontFamily;
            Title = title;
            Width = width;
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
            Fields.Children.Add(new Label { Content = name, Target = input, Padding = new Thickness(0, 5, 0, 3) });
            Fields.Children.Add(input);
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

        public void Error(string text) => MessageBox.Show(this, text, "u8Edit", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            d.Button("OK", () => d.DialogResult = true, true);
            d.Button("Cancel", () => d.DialogResult = false, false, true);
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
            d.Button("OK", () => d.DialogResult = true, true);
            d.Button("Cancel", () => d.DialogResult = false, false, true);
            return d.ShowDialog() == true ? c.Text : null;
        }

        public static Preferences Settings(Window owner, Preferences p)
        {
            var d = new FormWindow(owner, "Settings");
            var font = Choice(Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(f => f), p.Font, true);
            var size = new TextBox
            {
                Text = p.Size.ToString()
            };
            var tab = new TextBox
            {
                Text = p.Tab.ToString()
            };
            var theme = Choice(new[] { "Light", "Dark" }.Concat(EditorIntegration.Palette.All.Select(x => x.Name)), p.ThemeName);
            d.Field("Font family", font);
            d.Field("Font size (points)", size);
            d.Field("Theme", theme);
            d.Field("Tab width", tab);
            Preferences result = null;
            d.Button("OK", () =>
            {
                double n;
                int t;
                if (!double.TryParse(size.Text, out n) || !(n >= 6 && n <= 72) || !int.TryParse(tab.Text, out t) || t < 1 || t > 16 || string.IsNullOrWhiteSpace(font.Text))
                    throw new FormatException("Choose a font, a size from 6–72 points and a tab width from 1–16.");
                result = Preferences.Update(x =>
                {
                    x.Font = font.Text;
                    x.Size = n;
                    x.Tab = t;
                    x.ThemeName = theme.Text;
                });
                d.DialogResult = true;
            }, true);
            d.Button("Cancel", () => d.DialogResult = false, false, true);
            d.ShowDialog();
            return result;
        }
    }

    internal sealed class AboutWindow : FormWindow
    {
        public AboutWindow(Window owner) : base(owner, "About u8Edit", 366)
        {
            const string website = "https://www.u8edit.com", email = "info@u8edit.com";
            Icon = owner.Icon;
            ResizeMode = ResizeMode.NoResize;
            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 13) };
            header.Children.Add(new Image { Source = Icon, Width = 34, Height = 34, Margin = new Thickness(0, 0, 11, 0) });
            var name = new StackPanel();
            var version = typeof(AboutWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
            name.Children.Add(new TextBlock { Text = "u8Edit " + version, FontSize = 19, FontWeight = FontWeights.SemiBold });
            var description = new TextBlock { Text = "Text editor for Windows" };
            description.SetResourceReference(TextBlock.ForegroundProperty, "MutedInk");
            name.Children.Add(description);
            header.Children.Add(name);
            Fields.Children.Add(header);
            AddLink("Website", website, website);
            AddLink("Email", email, "mailto:" + email);
            var license = Note("Released under the MIT License.");
            license.Margin = new Thickness(4, 10, 0, 0);
            license.SetResourceReference(TextBlock.ForegroundProperty, "MutedInk");
            Button("Close", Close, true, true);
        }

        void AddLink(string label, string text, string target)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 4, 0, 5) };
            var caption = new TextBlock { Text = label, Width = 69 };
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
            row.Children.Add(new TextBlock(link));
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

        public CryptoWindow(Window owner, bool encrypt, string input) : base(owner, encrypt ? "Encrypt text" : "Decrypt text", 500)
        {
            this.encrypt = encrypt;
            this.input = input;
            algorithm = Choice(CryptoOptions.Algorithms);
            mode = Choice(new[] { "Password (PBKDF2)", "Raw key" });
            keyFormat = Choice(new[] { "Base64", "Hex", "UTF-8" });
            outputFormat = Choice(new[] { "Base64", "Hex" });
            prf = Choice(new[] { "SHA256", "SHA512", "SHA1" });
            padding = Choice(new[] { "PKCS7", "None" });
            iterations = new TextBox
            {
                Text = "600000"
            };
            iv = new TextBox();
            salt = new TextBox();
            tag = new TextBox();
            Field("Algorithm", algorithm);
            warning = Note("");
            Field("Key source", mode);
            Field("Password or raw key", secret);
            Pair("Raw key representation", keyFormat, "Ciphertext representation", outputFormat);
            Pair("PBKDF2 hash", prf, "Iterations", iterations);
            Field("PBKDF2 salt (hex)", salt);
            Field("Nonce for GCM / IV for CBC (hex)", iv);
            tagSize = Choice(new[] { "128", "120", "112", "104", "96" });
            aad = new TextBox();
            Pair("GCM tag length (bits)", tagSize, "Associated data (optional hex)", aad);
            Pair("GCM authentication tag (hex)", tag, "CBC padding", padding);
            Note(encrypt ? "Blank salt and IV/nonce fields generate random values. Save these parameters and the separate GCM tag before applying. Only the ciphertext replaces the text." : "Enter the original parameters. The GCM tag is separate from the ciphertext.");
            Note("Plaintext may remain in undo history, previously saved files, backups or clipboard history.");
            run = Button(encrypt ? "Encrypt" : "Decrypt", () => Execute(), true);
            Button("Cancel", () => DialogResult = false, false, true);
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
                cell.Children.Add(new Label { Content = pair.Item1, Padding = new Thickness(0, 3, 0, 2) });
                cell.Children.Add(pair.Item2);
                Grid.SetColumn(cell, i++);
                grid.Children.Add(cell);
            }

            Fields.Children.Add(grid);
        }

        void Update()
        {
            bool gcm = algorithm.SelectedIndex == 0, password = mode.SelectedIndex == 0;
            warning.Text = gcm ? "Authenticated encryption. A generated nonce is 96 bits. Use a fresh nonce for every encryption with the same key." : (algorithm.SelectedIndex >= 3 ? "Legacy algorithm. " : "") + "CBC is unauthenticated. It cannot reliably detect tampering or an incorrect key.";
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
                Error("Enter a whole number of iterations.");
                return;
            }

            var o = new CryptoOptions
            {
                Algorithm = algorithm.Text,
                KeyMode = mode.Text,
                KeyFormat = keyFormat.Text,
                OutputFormat = outputFormat.Text,
                Secret = secret.Password,
                IV = iv.Text,
                Salt = salt.Text,
                Tag = tag.Text,
                TagBytes = int.Parse(tagSize.Text) / 8,
                AssociatedData = aad.Text,
                Prf = prf.Text,
                Padding = padding.Text,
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
                warning.Text = "Encryption complete. Copy the parameters you need, then apply the ciphertext to the document.";
                Button("Copy parameters", () => Clipboard.SetText(o.Algorithm + "\nCiphertext: " + o.OutputFormat + "\nKey source: " + o.KeyMode + (o.KeyMode == "Raw key" ? " (" + o.KeyFormat + ")" : "\nPBKDF2-" + o.Prf + " · " + o.Iterations + " iterations\nSalt (hex): " + o.Salt) + "\nIV/nonce (hex): " + o.IV + (o.Gcm ? "\nTag (" + o.TagBytes * 8 + " bits, hex): " + o.Tag + "\nAssociated data (hex): " + o.AssociatedData : "\nPadding: " + o.Padding)));
                run.Content = "Apply";
            }
            catch (Exception ex)
            {
                Error(ex is FormatException ? ex.Message : "The operation failed. Check the key, ciphertext and parameters.");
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
