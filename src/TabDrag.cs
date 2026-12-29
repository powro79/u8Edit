using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace U8Edit
{
    // Capture only the header row. The editor and Explorer file drops keep their own handlers.
    internal sealed class TabDrag
    {
        readonly Border row, marker;
        readonly ScrollViewer viewport;
        readonly ObservableCollection<TabItem> order;
        readonly DispatcherTimer edgeScroll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        TabItem pressed;
        Point origin, pointer;
        int insertion = -1, direction;
        bool dragging;
        internal double DropWidth { get; set; }

        internal TabDrag(Border row, ScrollViewer viewport, Border marker, ObservableCollection<TabItem> order, Action<int> scroll)
        {
            this.row = row;
            this.viewport = viewport;
            this.marker = marker;
            this.order = order;
            edgeScroll.Tick += (s, e) => scroll(direction);
            row.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (Begin(e.OriginalSource as DependencyObject, e.GetPosition(viewport))) e.Handled = true;
            };
            row.PreviewMouseMove += (s, e) =>
            {
                if (pressed != null) Move(e.GetPosition(viewport));
            };
            row.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (pressed == null) return;
                e.Handled = true;
                Drop(e.GetPosition(viewport));
            };
            row.LostMouseCapture += (s, e) => { if (!row.IsMouseCaptured) Cancel(); };
            viewport.ScrollChanged += (s, e) => { if (dragging) Move(pointer); };
            order.CollectionChanged += (s, e) => Cancel();
        }

        internal bool Begin(DependencyObject source, Point point)
        {
            // A close button contains its own borders and glyph. Leave the entire button to WPF.
            while (source is Visual && !(source is TabItem))
            {
                if (source is Button) return false;
                source = VisualTreeHelper.GetParent(source);
            }
            if (!(source is TabItem tab) || !order.Contains(tab) || !row.CaptureMouse()) return false;
            pressed = tab;
            origin = point;
            return true;
        }

        internal void Move(Point point)
        {
            if (pressed == null) return;
            if (!dragging && Math.Abs(point.X - origin.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(point.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            dragging = true;
            pointer = point;
            pressed.Opacity = .55;
            insertion = -1;
            direction = 0;
            double width = pressed.ActualWidth;
            if (point.X >= -4 && point.X < DropWidth && point.Y >= 0 && point.Y < viewport.ActualHeight && width > 0)
            {
                double x = Math.Max(0, Math.Min(viewport.ActualWidth, point.X));
                insertion = Math.Min(order.Count, (int)Math.Floor((x + viewport.HorizontalOffset) / width + .5));
                double line = insertion * width - viewport.HorizontalOffset;
                marker.Margin = new Thickness(Math.Max(0, line - 1), 2, 0, 2);
                if (x < 20 && viewport.HorizontalOffset > 0) direction = -1;
                if (x > viewport.ActualWidth - 20 && viewport.HorizontalOffset < viewport.ScrollableWidth) direction = 1;
            }
            edgeScroll.IsEnabled = direction != 0;
            marker.Visibility = insertion < 0 ? Visibility.Collapsed : Visibility.Visible;
            row.Cursor = insertion < 0 ? Cursors.No : Cursors.SizeWE;
        }

        internal void Drop(Point point)
        {
            if (pressed == null) return;
            Move(point);
            var tab = pressed;
            bool click = !dragging && point.X >= 0 && point.X < viewport.ActualWidth &&
                         point.Y >= 0 && point.Y < viewport.ActualHeight;
            int gap = insertion;
            Cancel();
            if (click)
            {
                tab.IsSelected = true;
                ((Sheet)tab.Tag).Active.Focus();
            }
            else if (gap >= 0)
            {
                int from = order.IndexOf(tab);
                int to = gap > from ? gap - 1 : gap;
                if (from != to)
                {
                    order.Move(from, to);
                    tab.BringIntoView();
                }
            }
        }

        internal bool Cancel()
        {
            if (pressed == null) return false;
            pressed.Opacity = 1;
            pressed = null;
            dragging = false;
            insertion = -1;
            edgeScroll.Stop();
            marker.Visibility = Visibility.Collapsed;
            row.Cursor = null;
            row.ReleaseMouseCapture();
            return true;
        }
    }
}
