using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using VectorPath = System.Windows.Shapes.Path;

namespace ItemViewer
{
    // Shared row cells so every table in the app looks the same: the hand drawn tick box
    // that adds a row to the cart, plus the small vector glyphs used next to it.
    internal static class RowCells
    {
        internal static DataGridTemplateColumn Check(Func<string, string> translate)
        {
            var host = new FrameworkElementFactory(typeof(Border));
            host.SetValue(Control.BackgroundProperty, Brushes.Transparent);
            host.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
            host.SetValue(FrameworkElement.ToolTipProperty, translate("勾选即加入临时列表，再点一次移出"));
            host.AddHandler(UIElement.MouseLeftButtonDownEvent, new MouseButtonEventHandler(delegate(object sender, MouseButtonEventArgs e)
            {
                FrameworkElement element = sender as FrameworkElement;
                ItemEntry entry = element == null ? null : element.DataContext as ItemEntry;
                if (entry == null) return;
                if (entry.InCart) ItemCart.Remove(entry); else ItemCart.Add(entry);
                e.Handled = true;
            }), true);

            var box = new FrameworkElementFactory(typeof(Border));
            box.SetValue(FrameworkElement.WidthProperty, 18.0);
            box.SetValue(FrameworkElement.HeightProperty, 18.0);
            box.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            box.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            box.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            var boxStyle = new Style(typeof(Border));
            boxStyle.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(112, 128, 144))));
            boxStyle.Setters.Add(new Setter(Border.BackgroundProperty, Brushes.Transparent));
            var ticked = new DataTrigger { Binding = new Binding("InCart"), Value = true };
            ticked.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(64, 158, 255))));
            ticked.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(43, 108, 165))));
            boxStyle.Triggers.Add(ticked);
            box.SetValue(FrameworkElement.StyleProperty, boxStyle);

            var tick = new FrameworkElementFactory(typeof(VectorPath));
            tick.SetValue(VectorPath.DataProperty, Tick());
            tick.SetValue(Shape.StrokeProperty, Brushes.White);
            tick.SetValue(Shape.StrokeThicknessProperty, 1.6);
            tick.SetValue(FrameworkElement.WidthProperty, 11.0);
            tick.SetValue(FrameworkElement.HeightProperty, 11.0);
            tick.SetValue(Shape.StretchProperty, Stretch.Uniform);
            tick.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            tick.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            var tickStyle = new Style(typeof(VectorPath));
            tickStyle.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            var shown = new DataTrigger { Binding = new Binding("InCart"), Value = true };
            shown.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
            tickStyle.Triggers.Add(shown);
            tick.SetValue(FrameworkElement.StyleProperty, tickStyle);

            box.AppendChild(tick);
            host.AppendChild(box);

            return new DataGridTemplateColumn
            {
                Header = "",
                Width = new DataGridLength(42),
                CanUserSort = false,
                CanUserResize = false,
                CellTemplate = new DataTemplate { VisualTree = host }
            };
        }

        internal static Geometry Tick()
        {
            var line = new PathFigure { StartPoint = new Point(1.2, 6.4), IsClosed = false };
            line.Segments.Add(new LineSegment(new Point(4.8, 10.2), true));
            line.Segments.Add(new LineSegment(new Point(11.6, 2.4), true));
            var path = new PathGeometry();
            path.Figures.Add(line);
            return path;
        }

        // Header cell that sits above the tick column: one click ticks every row the table is
        // currently showing, a second click takes them all out again.
        internal sealed class SelectAllCell
        {
            private readonly Border host;
            private readonly Border box;
            private readonly VectorPath tick;
            private readonly VectorPath minus;

            internal SelectAllCell(Func<string, string> translate, Action toggle)
            {
                var glyph = new Grid { Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                box = new Border
                {
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(4),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(112, 128, 144)),
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                tick = new VectorPath
                {
                    Data = Tick(),
                    Stroke = Brushes.White,
                    StrokeThickness = 1.6,
                    Width = 11,
                    Height = 11,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = Visibility.Collapsed
                };
                minus = new VectorPath
                {
                    Data = Dash(),
                    Stroke = Brushes.White,
                    StrokeThickness = 1.6,
                    Width = 11,
                    Height = 11,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = Visibility.Collapsed
                };
                glyph.Children.Add(box);
                glyph.Children.Add(tick);
                glyph.Children.Add(minus);

                host = new Border
                {
                    Child = glyph,
                    BorderThickness = new Thickness(0, 0, 1, 0),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(58, 58, 58)),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = translate("全选当前列表，再点一次全部移出")
                };
                host.MouseLeftButtonUp += delegate { toggle(); };
            }

            internal FrameworkElement Element { get { return host; } }

            // all: every visible row is listed; some: only part of them are.
            internal void Update(bool all, bool some)
            {
                box.Background = new SolidColorBrush(all ? Color.FromRgb(43, 108, 165) : (some ? Color.FromRgb(30, 58, 84) : Colors.Transparent));
                box.BorderBrush = new SolidColorBrush(all || some ? Color.FromRgb(64, 158, 255) : Color.FromRgb(112, 128, 144));
                tick.Visibility = all ? Visibility.Visible : Visibility.Collapsed;
                minus.Visibility = !all && some ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        // Small folder glyph used by the naming dialog for the saved categories.
        internal static Geometry Folder()
        {
            var group = new GeometryGroup { FillRule = FillRule.Nonzero };
            var tab = new PathFigure { StartPoint = new Point(1.2, 3.6), IsClosed = true };
            tab.Segments.Add(new LineSegment(new Point(1.2, 2.2), true));
            tab.Segments.Add(new LineSegment(new Point(5.6, 2.2), true));
            tab.Segments.Add(new LineSegment(new Point(6.9, 4.0), true));
            tab.Segments.Add(new LineSegment(new Point(1.2, 4.0), true));
            var tabPath = new PathGeometry();
            tabPath.Figures.Add(tab);
            group.Children.Add(tabPath);

            var body = new PathFigure { StartPoint = new Point(1.2, 3.9), IsClosed = true };
            body.Segments.Add(new LineSegment(new Point(14.8, 3.9), true));
            body.Segments.Add(new LineSegment(new Point(14.8, 12.6), true));
            body.Segments.Add(new LineSegment(new Point(1.2, 12.6), true));
            var bodyPath = new PathGeometry();
            bodyPath.Figures.Add(body);
            group.Children.Add(bodyPath);
            return group;
        }

        private static Geometry Dash()
        {
            var line = new PathFigure { StartPoint = new Point(3.0, 6.4), IsClosed = false };
            line.Segments.Add(new LineSegment(new Point(9.0, 6.4), true));
            var path = new PathGeometry();
            path.Figures.Add(line);
            return path;
        }

        // Trash glyph for the cart page: one click drops a single line.
        internal static Geometry Trash()
        {
            var group = new GeometryGroup { FillRule = FillRule.Nonzero };
            var lid = new PathFigure { StartPoint = new Point(2.2, 4.2), IsClosed = false };
            lid.Segments.Add(new LineSegment(new Point(13.8, 4.2), true));
            var lidPath = new PathGeometry();
            lidPath.Figures.Add(lid);
            group.Children.Add(lidPath);

            var handle = new PathFigure { StartPoint = new Point(6.2, 4.2), IsClosed = false };
            handle.Segments.Add(new LineSegment(new Point(6.6, 1.6), true));
            handle.Segments.Add(new LineSegment(new Point(9.4, 1.6), true));
            handle.Segments.Add(new LineSegment(new Point(9.8, 4.2), true));
            var handlePath = new PathGeometry();
            handlePath.Figures.Add(handle);
            group.Children.Add(handlePath);

            var body = new PathFigure { StartPoint = new Point(3.8, 4.2), IsClosed = true };
            body.Segments.Add(new LineSegment(new Point(5.1, 14.2), true));
            body.Segments.Add(new LineSegment(new Point(10.9, 14.2), true));
            body.Segments.Add(new LineSegment(new Point(12.2, 4.2), true));
            var bodyPath = new PathGeometry();
            bodyPath.Figures.Add(body);
            group.Children.Add(bodyPath);
            return group;
        }
    }
}
