using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace U8Edit
{
    internal sealed partial class MainWindow
    {
        readonly WrapPanel findBar = new WrapPanel { Visibility = Visibility.Collapsed };
        readonly TextBox findField = new TextBox { Width = 205, VerticalContentAlignment = VerticalAlignment.Center };
        readonly CheckBox findCase = new CheckBox { Content = "Match case", VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock findStatus = new TextBlock { VerticalAlignment = VerticalAlignment.Center };

        int findRequest;

        void BuildFindBar()
        {
            findBar.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, "Surface");
            findBar.Children.Add(new Label { Content = "_Find", Target = findField });
            AutomationProperties.SetName(findField, "Find text");
            findBar.Children.Add(findField);
            AddFindButton("Previous", () => FindNext(true));
            AddFindButton("Next", () => FindNext(false));
            findBar.Children.Add(findCase);
            AddFindButton("Close", CloseFind);
            findBar.Children.Add(findStatus);
            foreach (FrameworkElement child in findBar.Children) child.Margin = new Thickness(3);
            findCase.Checked += (s, e) => findRequest++;
            findCase.Unchecked += (s, e) => findRequest++;
            findField.TextChanged += (s, e) => { findRequest++; findStatus.Text = ""; };
            findField.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter) return;
                FindNext(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                e.Handled = true;
            };
            DockPanel.SetDock(findBar, Dock.Top);
            root.Children.Add(findBar);
        }

        void AddFindButton(string label, Action action)
        {
            var button = new Button { Content = label, Padding = new Thickness(7, 1, 7, 1) };
            button.Click += (s, e) => action();
            findBar.Children.Add(button);
        }

        void OpenFind()
        {
            if (Current == null) return;
            findRequest++;
            var ed = Current.Active;
            if (ed.SelectionLength > 0 && ed.SelectionLength <= 8192) findField.Text = ed.SelectedText;
            findBar.Visibility = Visibility.Visible;
            findStatus.Text = "";
            findField.Focus();
            findField.SelectAll();
        }

        void CloseFind()
        {
            findRequest++;
            findBar.Visibility = Visibility.Collapsed;
            Current?.Active.Focus();
        }

        async void FindNext(bool backwards)
        {
            var sheet = Current;
            if (sheet == null) return;
            string term = findField.Text;
            if (term.Length == 0) { OpenFind(); return; }
            var ed = sheet.Active;
            // Each invocation starts from the live pane. Edits and pane switches invalidate old match offsets.
            var snapshot = sheet.Doc.CreateSnapshot();
            int caret = ed.CaretOffset, selection = ed.SelectionStart, length = ed.SelectionLength;
            int start = length == 0 ? caret : selection + (backwards ? 0 : length);
            var comparison = findCase.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int request = ++findRequest;
            long revision = sheet.Revision;
            bool wrapped = false;
            Func<int> search = () =>
            {
                string text = snapshot.Text;
                int hit = backwards ? (start == 0 ? -1 : text.LastIndexOf(term, start - 1, start, comparison)) :
                                      text.IndexOf(term, start, comparison);
                wrapped = hit < 0;
                if (wrapped) hit = backwards ? text.LastIndexOf(term, comparison) : text.IndexOf(term, comparison);
                return hit;
            };
            int found;
            try { found = snapshot.TextLength < 262144 ? search() : await Task.Run(search); }
            catch (Exception ex) { if (request == findRequest) findStatus.Text = ex.Message; return; }
            if (request != findRequest || sheet != Current || ed != sheet.Active || sheet.Revision != revision ||
                ed.CaretOffset != caret || ed.SelectionStart != selection || ed.SelectionLength != length) return;
            if (found < 0)
            {
                findBar.Visibility = Visibility.Visible;
                findStatus.Text = "No matches";
                return;
            }
            sheet.Select(found, term.Length);
            ed.Focus();
            findStatus.Text = wrapped ? "Wrapped" : "";
        }

        void InspectCharacter()
        {
            var sheet = Current;
            if (sheet == null) return;
            var dialog = new FormWindow(this, "Inspect character");
            dialog.Note(CharacterInfo.Describe(sheet.Doc, sheet.Active.CaretOffset, sheet.Format));
            dialog.Button("Close", dialog.Close, true, true);
            dialog.ShowDialog();
        }
    }
}
