using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Input;
using UiTextBox = Wpf.Ui.Controls.TextBox;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ItemViewer
{
    // Third sidebar page: the categories the user built from ticked rows. It follows the
    // item list layout - pills on top, a search box, then one pinned three column table.
    public sealed class CustomCategoryPage : Page
    {
        private readonly Window owner;
        private readonly ViewerSettings settings;
        private readonly Dictionary<string, ItemEntry> lookup = new Dictionary<string, ItemEntry>(StringComparer.Ordinal);
        private readonly ObservableCollection<ItemEntry> rows = new ObservableCollection<ItemEntry>();
        private readonly UiTextBox search = new UiTextBox();
        private readonly DataGridTextColumn idColumn = new DataGridTextColumn();
        private readonly DataGridTextColumn cnColumn = new DataGridTextColumn();
        private readonly DataGridTextColumn enColumn = new DataGridTextColumn();
        private readonly DataGrid grid = new DataGrid();
        private readonly TextBlock count = new TextBlock();
        private readonly TextBlock hint = new TextBlock();
        private readonly WrapPanel pills = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        private RowCells.SelectAllCell selectAll;
        private Grid layout;

        internal CustomCategoryPage(Window target, ViewerSettings preferences, IEnumerable<ItemEntry> items)
        {
            owner = target;
            settings = preferences;
            if (items != null) foreach (ItemEntry entry in items) lookup[entry.Id] = entry;
            SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
            SetResourceReference(Control.FontFamilyProperty, "TextThemeFontFamily");
            Build();
            RenderLanguage();
            CustomCategories.Changed += delegate { Refresh(); };
            ItemCart.Changed += delegate { Refresh(); };
        }

        private string L(string zh, string en) { return settings.Language == "en-US" ? en : zh; }

        internal int RowCount { get { return rows.Count; } }

        private void Build()
        {
            layout = new Grid { Margin = new Thickness(32, 20, 32, 20) };
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            layout.Children.Add(pills);

            search.TextChanged += delegate { Refresh(); };
            search.Margin = new Thickness(0, 0, 0, 12);
            search.TextAlignment = TextAlignment.Center;
            Grid.SetRow(search, 1);
            layout.Children.Add(search);

            var cardContent = new Grid();
            cardContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardContent.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            cardContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            FrameworkElement header = HeaderRow();
            Grid.SetRow(header, 0);
            cardContent.Children.Add(header);

            ConfigureGrid();
            var stack = new StackPanel { Orientation = Orientation.Vertical };
            stack.Children.Add(grid);
            hint.FontSize = 12.5;
            hint.TextWrapping = TextWrapping.Wrap;
            hint.TextAlignment = TextAlignment.Center;
            hint.Margin = new Thickness(18, 44, 18, 44);
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            stack.Children.Add(hint);
            var scroll = new ScrollViewer
            {
                Content = stack,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            Grid.SetRow(scroll, 1);
            cardContent.Children.Add(scroll);

            count.FontSize = 12;
            count.Margin = new Thickness(12, 8, 12, 10);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            count.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            Grid.SetRow(count, 2);
            cardContent.Children.Add(count);

            var card = new Border
            {
                Child = cardContent,
                Padding = new Thickness(8),
                CornerRadius = new CornerRadius(8),
                BorderBrush = new SolidColorBrush(Color.FromRgb(64, 64, 64)),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(39, 39, 39))
            };
            Grid.SetRow(card, 2);
            layout.Children.Add(card);

            Content = layout;
            var viewport = (FrameworkElement)owner.FindName("RootNavigation");
            Action resize = delegate
            {
                double host = ActualHeight > 1 ? ActualHeight : viewport.ActualHeight;
                if (host > 1) layout.Height = Math.Max(0, host - layout.Margin.Top - layout.Margin.Bottom - 2);
            };
            SizeChanged += delegate { resize(); };
            viewport.SizeChanged += delegate { resize(); };
            Loaded += delegate { resize(); };
            Refresh();
        }

        private FrameworkElement HeaderRow()
        {
            var row = new Grid { Height = 40, Background = new SolidColorBrush(Color.FromRgb(51, 51, 51)) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SystemParameters.VerticalScrollBarWidth) });
            selectAll = new RowCells.SelectAllCell(delegate(string zh) { return L(zh, "Tick every listed row, click again to take them all out"); }, ToggleSelectAll);
            row.Children.Add(selectAll.Element);

            string[] titles = { L("物品 ID", "Item ID"), L("中文", "Chinese"), L("英文", "English") };
            for (int i = 0; i < titles.Length; i++)
            {
                var label = new TextBlock
                {
                    Text = titles[i],
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 14,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cell = new Border
                {
                    Child = label,
                    Padding = new Thickness(10, 0, 10, 0),
                    BorderThickness = new Thickness(0, 0, i < titles.Length - 1 ? 1 : 0, 0),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(58, 58, 58))
                };
                Grid.SetColumn(cell, i + 1);
                row.Children.Add(cell);
            }
            return new Border
            {
                Child = row,
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(58, 58, 58))
            };
        }

        private void ConfigureGrid()
        {
            grid.AutoGenerateColumns = false;
            grid.CanUserAddRows = false;
            grid.CanUserDeleteRows = false;
            grid.CanUserResizeRows = false;
            grid.CanUserReorderColumns = false;
            grid.CanUserResizeColumns = false;
            grid.IsReadOnly = true;
            grid.SelectionMode = DataGridSelectionMode.Single;
            grid.SelectionUnit = DataGridSelectionUnit.FullRow;
            grid.HeadersVisibility = DataGridHeadersVisibility.None;
            grid.GridLinesVisibility = DataGridGridLinesVisibility.None;
            grid.Background = Brushes.Transparent;
            grid.BorderThickness = new Thickness(0);
            grid.RowBackground = Brushes.Transparent;
            grid.AlternatingRowBackground = Brushes.Transparent;
            grid.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            grid.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            grid.Margin = new Thickness(0);
            VirtualizingPanel.SetIsVirtualizing(grid, false);
            ScrollViewer.SetCanContentScroll(grid, false);
            grid.RowStyle = RowStyle(42);

            var display = new Style(typeof(TextBlock));
            display.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brushes.White));
            display.Setters.Add(new Setter(TextBlock.FontSizeProperty, 14.0));
            display.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            display.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Center));
            display.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center));
            display.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));

            idColumn.Binding = new Binding("Id");
            idColumn.Width = new DataGridLength(120);
            idColumn.CellStyle = CellStyle(true);
            idColumn.ElementStyle = display;
            cnColumn.Binding = new Binding("Cn");
            cnColumn.Width = new DataGridLength(1.1, DataGridLengthUnitType.Star);
            cnColumn.MinWidth = 150;
            cnColumn.CellStyle = CellStyle(true);
            cnColumn.ElementStyle = display;
            enColumn.Binding = new Binding("En");
            enColumn.Width = new DataGridLength(1.6, DataGridLengthUnitType.Star);
            enColumn.MinWidth = 200;
            enColumn.CellStyle = CellStyle(false);
            enColumn.ElementStyle = display;

            grid.Columns.Add(RowCells.Check(delegate(string zh) { return L(zh, "Tick to add it to the temp list"); }));
            grid.Columns.Add(idColumn);
            grid.Columns.Add(cnColumn);
            grid.Columns.Add(enColumn);
            grid.ItemsSource = rows;
        }

        private static Style CellStyle(bool divider)
        {
            var style = new Style(typeof(DataGridCell));
            style.Setters.Add(new Setter(DataGridCell.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(DataGridCell.BorderThicknessProperty, new Thickness(0, 0, divider ? 1 : 0, 0)));
            style.Setters.Add(new Setter(DataGridCell.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(58, 58, 58))));
            style.Setters.Add(new Setter(DataGridCell.ForegroundProperty, Brushes.White));
            style.Setters.Add(new Setter(DataGridCell.PaddingProperty, new Thickness(10, 0, 10, 0)));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
            style.Setters.Add(new Setter(DataGridCell.FocusVisualStyleProperty, null));
            return style;
        }

        private static Style RowStyle(double minHeight)
        {
            var style = new Style(typeof(DataGridRow));
            style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, minHeight));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(48, 48, 48))));
            style.Triggers.Add(hover);
            return style;
        }

        private void BuildPills()
        {
            pills.Children.Clear();
            for (int i = 0; i < CustomCategories.Count; i++)
            {
                int index = i;
                CustomCategory group = CustomCategories.Groups[i];
                bool active = index == CustomCategories.SelectedIndex;
                var label = new TextBlock
                {
                    Text = group.Name + "  " + group.Ids.Count.ToString("N0"),
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = new SolidColorBrush(active ? Colors.White : Color.FromRgb(160, 160, 160)),
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal
                };
                var pill = new Border
                {
                    Child = label,
                    Padding = new Thickness(10, 5, 10, 5),
                    Margin = new Thickness(0, 0, 6, 6),
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(active ? Color.FromRgb(64, 158, 255) : Color.FromRgb(58, 58, 58)),
                    Background = new SolidColorBrush(active ? Color.FromRgb(38, 62, 88) : Colors.Transparent),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = group.Name
                };
                pill.MouseLeftButtonUp += delegate { CustomCategories.Select(index); Refresh(); };
                pills.Children.Add(pill);
            }
        }

        private void Refresh()
        {
            if (count == null) return;
            BuildPills();
            rows.Clear();
            CustomCategory selected = CustomCategories.Selected;
            string query = (search.Text ?? "").Trim();
            if (selected != null)
            {
                List<ItemEntry> list = new List<ItemEntry>();
                foreach (string id in selected.Ids)
                {
                    ItemEntry entry;
                    if (lookup.TryGetValue(id, out entry) && entry != null) list.Add(entry);
                }
                list.Sort(delegate(ItemEntry a, ItemEntry b) { return long.Parse(a.Id).CompareTo(long.Parse(b.Id)); });
                foreach (ItemEntry entry in list)
                {
                    if (query.Length == 0
                        || (entry.Id ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                        || (entry.Cn ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                        || (entry.En ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                        rows.Add(entry);
                }
                count.Text = L("显示 ", "Showing ") + rows.Count.ToString("N0") + " / " + selected.Ids.Count.ToString("N0") + L(" 条", " rows") + (query.Length > 0 ? L("（搜索中）", " (filtered)") : "");
                hint.Visibility = Visibility.Collapsed;
                grid.Visibility = Visibility.Visible;
            }
            else
            {
                count.Text = L("共 0 个自建分类", "No categories yet");
                hint.Visibility = Visibility.Visible;
                grid.Visibility = Visibility.Collapsed;
            }
            hint.Text = L("还没有自建分类。\r\n回到物品列表勾选需要的物品，点页面底部的「添加到新分类」，输入名字确认即可。",
                "No categories yet.\r\nTick the items you want in the item list, then use Add to new category at the bottom of the page and confirm a name.");
            RefreshSelectAll();
        }

        // Header tick box: one click takes every listed row into the temp list, a second
        // click takes them all out again.
        private void ToggleSelectAll()
        {
            if (rows.Count == 0) return;
            bool all = rows.All(delegate(ItemEntry entry) { return entry.InCart; });
            if (all) foreach (ItemEntry entry in rows.ToArray()) ItemCart.Remove(entry);
            else ItemCart.AddRange(rows.ToArray());
            Refresh();
        }

        private void RefreshSelectAll()
        {
            if (selectAll == null) return;
            int ticked = rows.Count(delegate(ItemEntry entry) { return entry.InCart; });
            selectAll.Update(rows.Count > 0 && ticked == rows.Count, ticked > 0 && ticked < rows.Count);
        }

        internal void RenderLanguage()        {
            search.PlaceholderText = L("在当前分类里搜索物品 ID、中文或英文", "Search this category by ID, Chinese or English name");
            idColumn.Header = L("物品 ID", "Item ID");
            cnColumn.Header = L("中文", "Chinese");
            enColumn.Header = L("英文", "English");
            Refresh();
        }

        internal void Verify()
        {
            if (grid.Columns.Count != 4) throw new Exception("The custom category table must have a tick column and three data columns.");
            if (CustomCategories.Count > 0)
            {
                if (rows.Count != CustomCategories.Selected.Ids.Count) throw new Exception("The custom category table does not list every saved row.");
                if (pills.Children.Count != CustomCategories.Count) throw new Exception("The category pills do not match the saved categories.");
                if (CustomCategories.Selected.Name != "验证分类") throw new Exception("The category pill lost its name.");
            }
            else if (hint.Visibility != Visibility.Visible) throw new Exception("The empty category hint is hidden.");
        }

        internal void ShowCategory(int index) { CustomCategories.Select(index); Refresh(); }
    }
}
