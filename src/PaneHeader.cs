using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace U8Edit
{
    internal sealed class PaneHeader : Border
    {
        internal PaneHeader(TextBlock title, string closeLabel, Action close)
        {
            MinHeight = 36;
            Padding = new Thickness(12, 0, 8, 0);
            BorderThickness = new Thickness(0, 0, 1, 1);
            SetResourceReference(BackgroundProperty, "Surface");
            SetResourceReference(BorderBrushProperty, "Outline");
            var row = new DockPanel();
            var button = new Button();
            button.SetResourceReference(ToolTipProperty, closeLabel);
            button.SetResourceReference(StyleProperty, "PaneClose");
            button.SetResourceReference(AutomationProperties.NameProperty, closeLabel);
            button.Click += (s, e) => close();
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(button);
            title.VerticalAlignment = VerticalAlignment.Center;
            title.FontSize = 13;
            title.FontWeight = FontWeights.SemiBold;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.SetBinding(ToolTipProperty, new Binding("Text") { Source = title });
            row.Children.Add(title);
            Child = row;
        }
    }
}
