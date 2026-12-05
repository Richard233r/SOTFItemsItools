using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using UiTextBox = Wpf.Ui.Controls.TextBox;
using TextBlock = System.Windows.Controls.TextBlock;
using VectorPath = System.Windows.Shapes.Path;

namespace ItemViewer
{
    public sealed class ItemEntry
    {
        public string Id { get; set; }
        public string Cn { get; set; }
        public string En { get; set; }
        // 0 = item, 1 = blueprint, 2 = page, 3 = artifact piece.
        public int Group { get; set; }
        // Animal head trophies are shown inside the collapsible panel, never as ordinary rows.
        public bool IsAnimalHead { get; set; }
    }

    // Item viewer home page: a top search box in the translation toolbox style and a
    // three column item table (ID / Chinese / English) inside one rounded card.
    public sealed class ItemListPage : Page
    {
        private readonly Window owner;
        private readonly ViewerSettings settings;
        private readonly ObservableCollection<ItemEntry> items = new ObservableCollection<ItemEntry>();
        private readonly ObservableCollection<ItemEntry> animalRows = new ObservableCollection<ItemEntry>();
        private readonly UiTextBox search = new UiTextBox();
        private readonly TextBlock count = new TextBlock();
        private readonly DataGrid grid = new DataGrid();
        private readonly DataGridTextColumn idColumn = new DataGridTextColumn();
        private readonly DataGridTextColumn cnColumn = new DataGridTextColumn();
        private readonly DataGridTextColumn enColumn = new DataGridTextColumn();
        private Canvas noticeViewport;
        private TextBlock noticeText;
        private TranslateTransform noticeShift;
        private readonly List<Border> tabBorders = new List<Border>();
        private readonly List<TextBlock> tabLabels = new List<TextBlock>();
        private static readonly string[] GroupNamesZh = { "物品", "其他", "服饰", "食物", "药品", "护甲", "钥匙卡", "种子", "蓝图", "书页", "神器碎片" };
        private static readonly string[] GroupNamesEn = { "Items", "Other", "Clothing", "Food", "Medicine", "Armor", "Key cards", "Seeds", "Blueprints", "Pages", "Artifact pieces" };
        private int group;
        private Grid layout;
        private readonly ItemOrder order;
        private DataGridTemplateColumn gripColumn;
        private Border arrangeButton;
        private Border saveButton;
        private TextBlock orderHint;
        private bool arrange;
        private bool dragging;
        private ItemEntry dragEntry;
        private Border animalToggle;
        private DataGrid animalGrid;
        private Panel animalSection;
        private TextBlock animalLabel;
        private VectorPath animalChevron;
        private bool animalExpanded;

        public ItemListPage(Window target, ViewerSettings preferences, string dataDirectory)
        {
            owner = target;
            settings = preferences;
            order = new ItemOrder(dataDirectory);
            SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
            SetResourceReference(Control.FontFamilyProperty, "TextThemeFontFamily");
            Build();
            RenderLanguage();
        }

        private string L(string zh, string en) { return settings.Language == "en-US" ? en : zh; }

        internal int ItemCount { get { return items.Count; } }
        internal bool Dragging { get { return dragging; } }

        private static Border Card(UIElement child, Thickness margin, Thickness padding)
        {
            return new Border
            {
                Child = child,
                Margin = margin,
                Padding = padding,
                CornerRadius = new CornerRadius(8),
                BorderBrush = new SolidColorBrush(Color.FromRgb(64, 64, 64)),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(39, 39, 39))
            };
        }

        private void Build()
        {
            layout = new Grid { Margin = new Thickness(32, 20, 32, 20) };
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border notice = Announcement();
            Grid.SetRow(notice, 0);
            layout.Children.Add(notice);

            WrapPanel tabs = Tabs();
            Grid.SetRow(tabs, 1);
            layout.Children.Add(tabs);

            search.TextChanged += delegate { UpdateFilter(); };
            search.Margin = new Thickness(0, 0, 8, 12);
            search.TextAlignment = TextAlignment.Center;
            var searchRow = new Grid();
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchRow.Children.Add(search);
            Border arrangePill = ArrangeButton();
            Grid.SetColumn(arrangePill, 1);
            searchRow.Children.Add(arrangePill);
            Grid.SetRow(searchRow, 2);
            layout.Children.Add(searchRow);

            ConfigureGrid();

            var cardContent = new Grid();
            cardContent.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            cardContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            // The animal section sits under the table, inside the same card: a header row plus a panel
            // that opens in place when expanded.
            Panel animalPanel = AnimalSection();
            animalSection = animalPanel;
            Grid.SetRow(animalPanel, 1);
            cardContent.Children.Add(animalPanel);
            Grid.SetRow(grid, 0);
            cardContent.Children.Add(grid);
            count.Margin = new Thickness(12, 2, 12, 10);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            count.TextAlignment = TextAlignment.Center;
            count.VerticalAlignment = VerticalAlignment.Center;
            count.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            Grid.SetRow(count, 2);
            cardContent.Children.Add(count);

            var saveRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(12, 0, 12, 12) };
            saveButton = Pill(L("保存排列", "Save order"), true);
            saveButton.MouseLeftButtonUp += delegate { SaveOrder(); };
            saveButton.Visibility = Visibility.Collapsed;
            saveRow.Children.Add(saveButton);
            orderHint = new TextBlock { FontSize = 11, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            orderHint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            saveRow.Children.Add(orderHint);
            Grid.SetRow(saveRow, 3);
            cardContent.Children.Add(saveRow);

            Border card = Card(cardContent, new Thickness(0), new Thickness(8));
            Grid.SetRow(card, 3);
            layout.Children.Add(card);

            Content = layout;
            var viewport = (FrameworkElement)owner.FindName("RootNavigation");
            Action resize = delegate
            {
                // Small guard band so the page never spawns an outer scroll bar.
                if (viewport.ActualHeight > 1) layout.Height = Math.Max(0, viewport.ActualHeight - layout.Margin.Top - layout.Margin.Bottom - 6);
            };
            viewport.SizeChanged += delegate { resize(); };

            noticeViewport.SizeChanged += delegate { StartMarquee(); };
            Loaded += delegate { resize(); StartMarquee(); };
            Unloaded += delegate { if (noticeShift != null) noticeShift.BeginAnimation(TranslateTransform.XProperty, null); };

            LoadItems();
            UpdateFilter();
        }

        // Element UI style announcement bar: rounded tinted strip, info icon, rotating message.
        private Border Announcement()
        {
            noticeText = new TextBlock
            {
                Text = "",
                FontSize = 12,
                TextWrapping = TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(154, 199, 245))
            };
            noticeShift = new TranslateTransform();
            noticeText.RenderTransform = noticeShift;
            noticeViewport = new Canvas { Height = 18, ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center };
            noticeViewport.Children.Add(noticeText);

            var icon = new Wpf.Ui.Controls.SymbolIcon
            {
                Symbol = Wpf.Ui.Controls.SymbolRegular.Info24,
                FontSize = 14,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(64, 158, 255))
            };

            var row = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            row.Children.Add(noticeViewport);

            return new Border
            {
                Child = row,
                Margin = new Thickness(0, 0, 0, 12),
                Padding = new Thickness(14, 9, 14, 9),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(42, 71, 102)),
                Background = new SolidColorBrush(Color.FromRgb(28, 41, 55))
            };
        }

        // Element UI style segmented tabs: rounded pills, the active one tinted with the accent color.
        private WrapPanel Tabs()
        {
            var row = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            for (int i = 0; i < GroupNamesZh.Length; i++)
            {
                int index = i;
                var label = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
                var pill = new Border
                {
                    Child = label,
                    Padding = new Thickness(10, 5, 10, 5),
                    Margin = new Thickness(0, 0, 6, 6),
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                pill.MouseLeftButtonUp += delegate { SelectGroup(index); };
                tabBorders.Add(pill);
                tabLabels.Add(label);
                row.Children.Add(pill);
            }
            return row;
        }

        private void SelectGroup(int index)
        {
            if (group == index) return;
            group = index;
            UpdateTabs();
            UpdateFilter();
        }

        // Element UI flat button look, adapted to WPF pills.
        private Border Pill(string text, bool accent)
        {
            var label = new TextBlock { Text = text, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(accent ? Color.FromRgb(255, 255, 255) : Color.FromRgb(154, 199, 245)) };
            var pill = new Border
            {
                Child = label,
                Padding = new Thickness(12, 6, 12, 6),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(42, 71, 102)),
                Background = new SolidColorBrush(accent ? Color.FromRgb(38, 62, 88) : Color.FromRgb(28, 41, 55)),
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            return pill;
        }

        // Element UI "rank" glyph (four arrows) drawn as vector paths, so no icon font is needed.
        private static Geometry RankGeometry()
        {
            string data = "M7,1 L9.6,4 H4.4 Z M7,13 L4.4,10 H9.6 Z M1,7 L4,4.4 V9.6 Z M13,7 L10,9.6 V4.4 Z M5.8,5.8 H8.2 V8.2 H5.8 Z";
            return Geometry.Parse(data);
        }

        private Border ArrangeButton()
        {
            var icon = new VectorPath { Data = RankGeometry(), Fill = new SolidColorBrush(Color.FromRgb(154, 199, 245)), Width = 12, Height = 12, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            var label = new TextBlock { Text = L("排列", "Arrange"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Color.FromRgb(154, 199, 245)) };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(icon);
            row.Children.Add(label);
            arrangeButton = new Border
            {
                Child = row,
                Padding = new Thickness(12, 6, 12, 6),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(42, 71, 102)),
                Background = new SolidColorBrush(Color.FromRgb(28, 41, 55)),
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            arrangeButton.MouseLeftButtonUp += delegate { SetArrange(!arrange); };
            return arrangeButton;
        }

        internal void SetArrange(bool value)
        {
            arrange = value;
            dragging = false;
            dragEntry = null;
            arrangeButton.Background = new SolidColorBrush(arrange ? Color.FromRgb(38, 62, 88) : Color.FromRgb(28, 41, 55));
            arrangeButton.BorderBrush = new SolidColorBrush(arrange ? Color.FromRgb(64, 158, 255) : Color.FromRgb(42, 71, 102));
            if (saveButton != null) saveButton.Visibility = arrange ? Visibility.Visible : Visibility.Collapsed;
            if (orderHint != null) orderHint.Text = arrange ? L("拖动左侧图标调整顺序，保存后写入排列记录", "Drag the left handle, then save the order") : "";
            UpdateFilter();
        }

        // Reordering both the visible list and the master collection keeps every tab consistent.
        internal void MoveEntry(ItemEntry dragged, ItemEntry target)
        {
            if (dragged == null || target == null || ReferenceEquals(dragged, target)) return;
            // Animal heads stay a single block at the end, so they never mix with ordinary rows.
            if (AnimalHeadIds.Contains(dragged.Id) != AnimalHeadIds.Contains(target.Id)) return;
            int from = items.IndexOf(dragged);
            int to = items.IndexOf(target);
            if (from < 0 || to < 0) return;
            items.Move(from, to);
            UpdateFilter();
        }

        internal void SaveOrder()
        {
            order.Save(items);
            if (orderHint != null) orderHint.Text = L("已保存排列，记录文件：", "Saved, log file: ") + ItemOrder.FileName;
        }

        // Collapsible animal head section that lives inside the item tab instead of its own tab.
        // Collapsed it is a single row at the bottom of the table; expanded it opens a panel that
        // holds the eleven heads, so they never mix with the ordinary item rows.
        private Panel AnimalSection()
        {
            animalLabel = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Color.FromRgb(154, 199, 245)) };
            animalChevron = new VectorPath
            {
                Data = Geometry.Parse("M0,0 L8,0 L4,5 Z"),
                Fill = new SolidColorBrush(Color.FromRgb(154, 199, 245)),
                Width = 8,
                Height = 5,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(6, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            row.Children.Add(animalLabel);
            row.Children.Add(animalChevron);
            animalToggle = new Border
            {
                Child = row,
                Height = 42,
                BorderThickness = new Thickness(0, 1, 0, 0),
                BorderBrush = new SolidColorBrush(Color.FromRgb(58, 58, 58)),
                Background = new SolidColorBrush(Color.FromRgb(43, 43, 43)),
                Cursor = System.Windows.Input.Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            animalToggle.MouseLeftButtonUp += delegate { animalExpanded = !animalExpanded; UpdateFilter(); };

            animalGrid = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                CanUserResizeRows = false,
                CanUserReorderColumns = false,
                CanUserResizeColumns = false,
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Single,
                SelectionUnit = DataGridSelectionUnit.FullRow,
                HeadersVisibility = DataGridHeadersVisibility.None,
                GridLinesVisibility = DataGridGridLinesVisibility.None,
                Background = new SolidColorBrush(Color.FromRgb(39, 39, 39)),
                BorderThickness = new Thickness(0),
                RowBackground = Brushes.Transparent,
                AlternatingRowBackground = Brushes.Transparent,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                // Four rows tall at most: the panel scrolls instead of swallowing the item table.
                MaxHeight = 42 * 4 + 2,
                Visibility = Visibility.Collapsed
            };
            animalGrid.RowStyle = grid.RowStyle;

            var display = new Style(typeof(TextBlock));
            display.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brushes.White));
            display.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            display.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Center));
            display.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center));
            display.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));

            var idCol = new DataGridTextColumn { Binding = new Binding("Id"), Width = new DataGridLength(164), CellStyle = CellStyle(true), ElementStyle = display };
            var cnCol = new DataGridTextColumn { Binding = new Binding("Cn"), Width = new DataGridLength(1.1, DataGridLengthUnitType.Star), MinWidth = 160, CellStyle = CellStyle(true), ElementStyle = display };
            var enCol = new DataGridTextColumn { Binding = new Binding("En"), Width = new DataGridLength(1.6, DataGridLengthUnitType.Star), MinWidth = 220, CellStyle = CellStyle(false), ElementStyle = display };
            animalGrid.Columns.Add(idCol);
            animalGrid.Columns.Add(cnCol);
            animalGrid.Columns.Add(enCol);
            animalGrid.ItemsSource = animalRows;

            var section = new StackPanel { Orientation = Orientation.Vertical };
            section.Children.Add(animalToggle);
            section.Children.Add(animalGrid);
            return section;
        }

        internal int AnimalHeadCount { get { return items.Count(delegate(ItemEntry entry) { return AnimalHeadIds.Contains(entry.Id); }); } }
        internal int AnimalPanelCount { get { return animalRows.Count; } }
        internal bool AnimalExpanded { get { return animalExpanded; } }
        internal bool AnimalPanelVisible { get { return animalGrid != null && animalGrid.Visibility == Visibility.Visible; } }
        internal void ToggleAnimals() { animalExpanded = !animalExpanded; UpdateFilter(); }
        internal void SetAnimals(bool expanded) { animalExpanded = expanded; UpdateFilter(); }
        internal void ScrollToLast() { if (grid.Items.Count > 0) grid.ScrollIntoView(grid.Items[grid.Items.Count - 1]); }

        private void UpdateTabs()
        {
            for (int i = 0; i < tabBorders.Count; i++)
            {
                bool active = i == group;
                int total = items.Count(delegate(ItemEntry entry) { return entry.Group == i; });
                tabBorders[i].Background = new SolidColorBrush(active ? Color.FromRgb(38, 62, 88) : Colors.Transparent);
                tabBorders[i].BorderBrush = new SolidColorBrush(active ? Color.FromRgb(64, 158, 255) : Color.FromRgb(58, 58, 58));
                tabLabels[i].Foreground = new SolidColorBrush(active ? Color.FromRgb(255, 255, 255) : Color.FromRgb(160, 160, 160));
                tabLabels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
                tabLabels[i].Text = (settings.Language == "en-US" ? GroupNamesEn[i] : GroupNamesZh[i]) + "  " + total.ToString("N0");
            }
        }

        private void StartMarquee()
        {
            if (noticeText == null || noticeViewport == null) return;
            noticeText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double textWidth = noticeText.DesiredSize.Width;
            double hostWidth = noticeViewport.ActualWidth;
            if (textWidth <= 0 || hostWidth <= 0) return;

            // Hold the message fully visible, then scroll it out to the left and repeat.
            double travelSeconds = Math.Max(4, (textWidth + 20) / 55.0);
            var animation = new DoubleAnimationUsingKeyFrames
            {
                RepeatBehavior = RepeatBehavior.Forever,
                Duration = TimeSpan.FromSeconds(2 + travelSeconds)
            };
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2))));
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(-textWidth - 20, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2 + travelSeconds))));
            noticeShift.BeginAnimation(TranslateTransform.XProperty, animation);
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

        private void ConfigureGrid()
        {
            grid.AutoGenerateColumns = false;
            grid.CanUserAddRows = false;
            grid.CanUserDeleteRows = false;
            grid.IsReadOnly = true;
            grid.SelectionMode = DataGridSelectionMode.Single;
            grid.SelectionUnit = DataGridSelectionUnit.FullRow;
            grid.HeadersVisibility = DataGridHeadersVisibility.Column;
            grid.GridLinesVisibility = DataGridGridLinesVisibility.None;
            grid.Background = Brushes.Transparent;
            grid.BorderThickness = new Thickness(0);
            grid.RowBackground = Brushes.Transparent;
            grid.AlternatingRowBackground = Brushes.Transparent;
            grid.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            grid.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            grid.Margin = new Thickness(0);

            var rowStyle = new Style(typeof(DataGridRow));
            rowStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 42.0));
            rowStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(48, 48, 48))));
            rowStyle.Triggers.Add(hover);
            var selected = new Trigger { Property = DataGridRow.IsSelectedProperty, Value = true };
            selected.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(56, 56, 56))));
            rowStyle.Triggers.Add(selected);
            grid.RowStyle = rowStyle;

            var headerStyle = new Style(typeof(DataGridColumnHeader));
            headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(51, 51, 51))));
            headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 10, 10, 10)));
            headerStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 0, 1)));
            headerStyle.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(58, 58, 58))));
            headerStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
            headerStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            grid.ColumnHeaderStyle = headerStyle;

            var display = new Style(typeof(TextBlock));
            display.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brushes.White));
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
            cnColumn.MinWidth = 160;
            cnColumn.CellStyle = CellStyle(true);
            cnColumn.ElementStyle = display;

            enColumn.Binding = new Binding("En");
            enColumn.Width = new DataGridLength(1.6, DataGridLengthUnitType.Star);
            enColumn.MinWidth = 220;
            enColumn.CellStyle = CellStyle(false);
            enColumn.ElementStyle = display;

            grid.Columns.Add(GripColumn());
            grid.Columns.Add(idColumn);
            grid.Columns.Add(cnColumn);
            grid.Columns.Add(enColumn);
            grid.ItemsSource = items;

            // Live reordering: the grip captures the mouse and rows swap as it passes over them.
            // This avoids OLE drag-drop, which DataGrid's own mouse capture blocks.
            grid.PreviewMouseMove += delegate(object sender, System.Windows.Input.MouseEventArgs e)
            {
                if (!dragging || dragEntry == null) return;
                if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { EndDrag(); return; }
                ItemEntry target = EntryAt(grid.InputHitTest(e.GetPosition(grid)) as DependencyObject);
                if (target == null || ReferenceEquals(target, dragEntry)) return;
                MoveEntry(dragEntry, target);
                e.Handled = true;
            };
            grid.PreviewMouseLeftButtonUp += delegate { if (dragging) EndDrag(); };
        }

        private void BeginDrag(ItemEntry entry)
        {
            if (!arrange || entry == null) return;
            // Capture first: the capture call itself can raise mouse events that would end a drag.
            Mouse.Capture(grid, CaptureMode.Element);
            dragEntry = entry;
            dragging = true;
            grid.Cursor = System.Windows.Input.Cursors.SizeAll;
        }

        private void EndDrag()
        {
            dragging = false;
            dragEntry = null;
            grid.Cursor = null;
            if (Mouse.Captured == grid) Mouse.Capture(null);
        }

        // Element UI style drag handle that sits left of every row.
        private DataGridTemplateColumn GripColumn()
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Control.BackgroundProperty, Brushes.Transparent);
            border.SetValue(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.SizeAll);
            border.SetValue(FrameworkElement.ToolTipProperty, L("按住并上下拖动调整顺序", "Press and drag up or down to reorder"));
            border.SetValue(FrameworkElement.MinHeightProperty, 22.0);
            border.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
            border.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new System.Windows.Input.MouseButtonEventHandler(delegate(object sender, System.Windows.Input.MouseButtonEventArgs e)
            {
                if (!arrange) return;
                FrameworkElement element = sender as FrameworkElement;
                BeginDrag(element == null ? null : element.DataContext as ItemEntry);
                e.Handled = true;
            }), true);
            var grip = new FrameworkElementFactory(typeof(VectorPath));
            grip.SetValue(VectorPath.DataProperty, RankGeometry());
            grip.SetValue(Shape.FillProperty, new SolidColorBrush(Color.FromRgb(150, 172, 196)));
            grip.SetValue(FrameworkElement.WidthProperty, 13.0);
            grip.SetValue(FrameworkElement.HeightProperty, 13.0);
            grip.SetValue(Shape.StretchProperty, Stretch.Uniform);
            grip.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            grip.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(grip);

            gripColumn = new DataGridTemplateColumn
            {
                Header = "",
                Width = new DataGridLength(44),
                CanUserSort = false,
                CanUserResize = false,
                CellTemplate = new DataTemplate { VisualTree = border }
            };
            return gripColumn;
        }

        private ItemEntry EntryAt(DependencyObject source)
        {
            while (source != null && !(source is DataGridRow)) source = VisualTreeHelper.GetParent(source);
            DataGridRow row = source as DataGridRow;
            if (row == null) return null;
            return row.Item as ItemEntry;
        }

        private void LoadItems()
        {
            List<ItemEntry> loaded = new List<ItemEntry>();
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Assets.items.csv"))
            {
                if (stream == null) return;
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    string line;
                    bool header = true;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.Trim().Length == 0) continue;
                        string[] parts = SplitCsv(line);
                        if (header)
                        {
                            header = false;
                            if (parts.Length > 0 && parts[0].Trim().ToLowerInvariant() == "id") continue;
                        }
                        if (parts.Length < 3) continue;
                        long number;
                        if (!long.TryParse(parts[0].Trim(), out number)) continue;
                        if (HiddenIds.Contains(parts[0].Trim())) continue;
                        loaded.Add(new ItemEntry { Id = parts[0].Trim(), Cn = parts[1].Trim(), En = parts[2].Trim(), Group = Classify(parts[0].Trim(), parts[1].Trim(), parts[2].Trim()) });
                    }
                }
            }
            // A saved arrangement wins over the natural id order. Animal heads always stay as one
            // block at the end of the item tab so they read as a group instead of being scattered.
            loaded.Sort(delegate(ItemEntry a, ItemEntry b)
            {
                bool headA = AnimalHeadIds.Contains(a.Id), headB = AnimalHeadIds.Contains(b.Id);
                if (headA != headB) return headA ? 1 : -1;
                int rankA = order.RankOf(a.Id), rankB = order.RankOf(b.Id);
                if (rankA != rankB) return rankA.CompareTo(rankB);
                return long.Parse(a.Id).CompareTo(long.Parse(b.Id));
            });
            foreach (ItemEntry entry in loaded)
            {
                entry.IsAnimalHead = AnimalHeadIds.Contains(entry.Id);
                items.Add(entry);
                // Heads live in the collapsible panel, so the main table never lists them.
                if (entry.IsAnimalHead) animalRows.Add(entry);
            }
        }

        // Raw wood materials are left out of the list entirely: logs (原木) and planks (木板),
        // including their quarter / half / three quarter variants.
        private static readonly HashSet<string> HiddenIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "78",  // 原木 Log
            "395", // 木板 Log Plank
            "406", // 四分之一原木 Quarter Log
            "408", // 半根原木 Half Log
            "409", // 四分之三原木 Three Quarter Log
            "576", // 四分之一木板 Quarter Log Plank
            "577", // 半块木板 Half Log Plank
            "578", // 四分之三木板 Three Quarter Log Plank
            "351", // 应急背包 Grab & Go Bag
            "562", // Holoville 通知 A
            "563", // Holoville 通知 B
            "564", // Holoville 通知 C
            "565", // Holoville 通知 D
            "526", // Mr Puffy 遗嘱
            "528", // MrPuffy 财务
            "552", // S.C.R.E.W.
            "589", // S.C.R.E.W. / 教程
            "592"  // 诡异皮肤
        };

        // Key cards get their own tab.
        private static readonly HashSet<string> KeyCardIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "566", // 维护钥匙卡 Maintenance Key Card
            "567", // 访客钥匙卡 Guest Key Card
            "568"  // VIP 钥匙卡 VIP Key Card
        };

        // Animal head trophies stay in the item tab, behind a collapsible section instead of a tab.
        private static readonly HashSet<string> AnimalHeadIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "642","643","644","646","647","648","650","651","652","715","729"
        };

        // The item tab only keeps things that can be used or crafted. Everything whose purpose is
        // unclear (trophies, body parts, currency, junk collectibles) moves to the Other tab.
        private static readonly HashSet<string> OtherIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "340","391","410","412","430","435","467","480","481","482","496","497","498","502",
            "509","518","524","525","529","590","617","627","628",
            "630","631","633","636","637","693","705","707","716","721","728"
        };

        // Garments, food and drink, medicine and body armour. Listed by item id so every row
        // lands in exactly one category and the split stays reviewable.
        private static readonly HashSet<string> ClothingIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "487","488","489","490","491","492","493","495","499","500","501","555","556","557","558","619","639","703","749"
        };

        private static readonly HashSet<string> FoodIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "397","398","399","400","401","414","421","425","433","434","436","438","439","441",
            "445","446","447","448","449","450","451","452","453","454","464","465","466",
            "512","569","570","571","594","595"
        };

        private static readonly HashSet<string> MedicineIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "437","455","456","461","462"
        };

        private static readonly HashSet<string> ArmorIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "473","494","519","554","572","593","727"
        };

        // Tab order: items, other, clothing, food, medicine, armour, key cards, seeds, blueprints,
        // pages, artifact pieces.
        private static int Classify(string id, string cn, string en)
        {
            string chinese = cn ?? "";
            string english = en ?? "";
            if (chinese.IndexOf("神器碎片", StringComparison.Ordinal) >= 0 || english.IndexOf("Artifact Piece", StringComparison.OrdinalIgnoreCase) >= 0) return 10;
            if (chinese.IndexOf("蓝图", StringComparison.Ordinal) >= 0 || english.IndexOf("Blueprint", StringComparison.OrdinalIgnoreCase) >= 0) return 8;
            if (chinese.IndexOf("书页", StringComparison.Ordinal) >= 0 || chinese.EndsWith("页", StringComparison.Ordinal) || english.IndexOf("Page", StringComparison.OrdinalIgnoreCase) >= 0) return 9;
            // Documents and mails read like pages, so they share the page tab.
            if (chinese.IndexOf("文件", StringComparison.Ordinal) >= 0 || chinese.IndexOf("邮件", StringComparison.Ordinal) >= 0 || chinese.IndexOf("打印件", StringComparison.Ordinal) >= 0) return 9;
            if (english.IndexOf("Document", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Email", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("E-Mail", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Mail", StringComparison.OrdinalIgnoreCase) >= 0) return 9;
            // Newspaper cutouts, notes, cult signs and novels are printed matter as well.
            if (chinese.IndexOf("剪报", StringComparison.Ordinal) >= 0 || chinese.IndexOf("笔记", StringComparison.Ordinal) >= 0 || chinese.IndexOf("教派标志", StringComparison.Ordinal) >= 0 || chinese.IndexOf("小说", StringComparison.Ordinal) >= 0) return 9;
            if (english.IndexOf("Newspaper Cutout", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Note", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Cult Sign", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Novel", StringComparison.OrdinalIgnoreCase) >= 0) return 9;
            // Every seed gets its own tab so the planting material stays together.
            if (chinese.IndexOf("种子", StringComparison.Ordinal) >= 0 || english.IndexOf("Seed", StringComparison.OrdinalIgnoreCase) >= 0) return 7;
            if (KeyCardIds.Contains(id)) return 6;
            if (ClothingIds.Contains(id)) return 2;
            if (FoodIds.Contains(id)) return 3;
            if (MedicineIds.Contains(id)) return 4;
            if (ArmorIds.Contains(id)) return 5;
            if (OtherIds.Contains(id)) return 1;
            return 0;
        }

        private static string[] SplitCsv(string line)
        {
            List<string> cells = new List<string>();
            StringBuilder current = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                        else quoted = false;
                    }
                    else current.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { cells.Add(current.ToString()); current.Clear(); }
                else current.Append(c);
            }
            cells.Add(current.ToString());
            return cells.ToArray();
        }

        internal void RenderLanguage()
        {
            search.PlaceholderText = L("搜索物品 ID、中文或英文名称", "Search item ID, Chinese or English name");
            idColumn.Header = L("物品 ID", "Item ID");
            cnColumn.Header = L("中文", "Chinese");
            enColumn.Header = L("英文", "English");
            noticeText.Text = L("使用控制台命令：spawnitem [name/id] [数量？]添加物品", "Console command: spawnitem [name/id] [amount?] to add an item");
            StartMarquee();
            UpdateTabs();
            UpdateFilter();
        }

        private void UpdateFilter()
        {
            ICollectionView view = CollectionViewSource.GetDefaultView(items);
            string query = (search.Text ?? "").Trim();
            int current = group;
            view.Filter = delegate(object value)
            {
                ItemEntry entry = (ItemEntry)value;
                if (entry.Group != current) return false;
                if (entry.IsAnimalHead) return false;
                if (query.Length == 0) return true;
                return (entry.Id ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (entry.Cn ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (entry.En ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            };
            int shown = view.Cast<object>().Count();
            int total = items.Count(delegate(ItemEntry entry) { return entry.Group == current; });
            string unit = L(GroupNamesZh[current], GroupNamesEn[current]);
            count.Text = L("显示 ", "Showing ") + shown.ToString("N0") + " / " + total.ToString("N0") + L(" 条", " ") + unit;
            if (animalToggle != null)
            {
                int heads = AnimalHeadCount;
                bool inItems = current == 0 && heads > 0;
                if (animalSection != null) animalSection.Visibility = inItems ? Visibility.Visible : Visibility.Collapsed;
                if (animalGrid != null) animalGrid.Visibility = inItems && animalExpanded ? Visibility.Visible : Visibility.Collapsed;
                animalLabel.Text = L("动物头颅 ", "Animal heads ") + heads.ToString("N0") + (animalExpanded ? L(" 收起", " collapse") : L(" 展开", " expand"));
                animalChevron.Data = Geometry.Parse(animalExpanded ? "M0,5 L8,5 L4,0 Z" : "M0,0 L8,0 L4,5 Z");
            }
        }

        internal void Verify()
        {
            if (items.Count < 100) throw new Exception("Item data was not loaded.");
            foreach (ItemEntry entry in items) { if (HiddenIds.Contains(entry.Id)) throw new Exception("Raw wood material is still listed: " + entry.Id + " " + entry.Cn); }
            if (items.Count == 377) throw new Exception("Raw wood rows were not removed.");
            if (grid.Columns.Count != 4) throw new Exception("Item table must have a drag handle column.");
            if (arrange) throw new Exception("Arrange mode should start disabled.");
            if (noticeText == null || (noticeText.Text ?? "").IndexOf("spawnitem", StringComparison.Ordinal) < 0) throw new Exception("Announcement text is missing.");
            if (noticeViewport.ActualWidth < 1 || noticeText.DesiredSize.Width < 1) throw new Exception("Announcement marquee was not laid out.");
            if (!noticeShift.HasAnimatedProperties) throw new Exception("Announcement marquee is not scrolling.");
            if (tabBorders.Count != 11) throw new Exception("Expected eleven category tabs.");
            int itemsOnly = Count(0), other = Count(1), clothing = Count(2), food = Count(3), medicine = Count(4), armor = Count(5), keys = Count(6), seeds = Count(7), blueprints = Count(8), pages = Count(9), pieces = Count(10);
            if (clothing < 15 || food < 30 || medicine < 5 || armor < 7) throw new Exception("New categories look wrong: " + clothing + "/" + food + "/" + medicine + "/" + armor);
            if (keys != 3) throw new Exception("Key card tab should hold three rows: " + keys);
            if (seeds < 10) throw new Exception("Seed tab looks too small: " + seeds);
            if (other < 30) throw new Exception("Other tab looks too small: " + other);
            if (blueprints < 20 || pages < 20 || pieces < 1 || itemsOnly < 100) throw new Exception("Category counts look wrong: " + itemsOnly + "/" + blueprints + "/" + pages + "/" + pieces);
            foreach (ItemEntry entry in items)
            {
                if (entry.Group != 0) continue;
                if ((entry.Cn ?? "").IndexOf("通知", StringComparison.Ordinal) >= 0) throw new Exception("Notification rows are still listed: " + entry.Cn);
                if ((entry.Cn ?? "").IndexOf("应急背包", StringComparison.Ordinal) >= 0) throw new Exception("The grab and go bag is still listed.");
                if ((entry.Cn ?? "").IndexOf("种子", StringComparison.Ordinal) >= 0) throw new Exception("A seed is still in the item tab: " + entry.Cn);
            }
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 9 && (entry.Cn ?? "").IndexOf("邮件", StringComparison.Ordinal) >= 0; }) < 10) throw new Exception("Mails are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 9 && (entry.Cn ?? "").IndexOf("文件", StringComparison.Ordinal) >= 0; }) < 5) throw new Exception("Documents are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 9 && (entry.Cn ?? "").IndexOf("小说", StringComparison.Ordinal) >= 0; }) < 4) throw new Exception("Novels are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 9 && (entry.Cn ?? "").IndexOf("笔记", StringComparison.Ordinal) >= 0; }) < 10) throw new Exception("Notes are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 9 && (entry.Cn ?? "").IndexOf("剪报", StringComparison.Ordinal) >= 0; }) < 3) throw new Exception("Newspaper cutouts are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 9 && (entry.Cn ?? "").IndexOf("教派标志", StringComparison.Ordinal) >= 0; }) < 5) throw new Exception("Cult signs are not filed under pages.");
            if (itemsOnly + other + clothing + food + medicine + armor + keys + seeds + blueprints + pages + pieces != items.Count) throw new Exception("Categories do not cover every row.");
            // Animal heads live in the item tab behind a collapsible section, not in their own tab.
            int heads = AnimalHeadCount;
            if (heads != 11) throw new Exception("Animal head count changed: " + heads);
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 1 && AnimalHeadIds.Contains(entry.Id); }) != 0) throw new Exception("An animal head is still in the other tab.");
            SelectGroup(0); RefreshLayout();
            if (animalToggle == null || animalToggle.Visibility != Visibility.Visible) throw new Exception("Animal section toggle is missing.");
            if (AnimalExpanded) throw new Exception("Animal section should start collapsed.");
            if (AnimalPanelVisible) throw new Exception("Animal panel must start closed.");
            if (grid.Items.Count != itemsOnly - heads) throw new Exception("Collapsed animal section still lists heads: " + grid.Items.Count);
            ToggleAnimals(); RefreshLayout();
            if (!AnimalExpanded) throw new Exception("Animal section did not expand.");
            if (!AnimalPanelVisible) throw new Exception("Animal panel did not open below the table.");
            if (AnimalPanelCount != heads) throw new Exception("Animal panel does not hold every head: " + AnimalPanelCount);
            // Heads only live in the panel; the item table never mixes them with ordinary rows.
            if (grid.Items.Count != itemsOnly - heads) throw new Exception("Animal heads leaked into the item table: " + grid.Items.Count);
            foreach (ItemEntry row in animalRows)
            {
                if (!AnimalHeadIds.Contains(row.Id)) throw new Exception("Animal panel holds a foreign row: " + row.Cn);
            }
            ToggleAnimals(); RefreshLayout();
            if (AnimalPanelVisible) throw new Exception("Animal panel did not close again.");
            if (grid.Items.Count != itemsOnly - heads) throw new Exception("Animal section did not collapse again.");
            SelectGroup(8); RefreshLayout();
            if (grid.Items.Count != blueprints) throw new Exception("Blueprint tab did not filter.");
            SelectGroup(10); RefreshLayout();
            if (grid.Items.Count != pieces) throw new Exception("Artifact piece tab did not filter.");
            SelectGroup(2); RefreshLayout();
            if (grid.Items.Count != clothing) throw new Exception("Clothing tab did not filter.");
            SelectGroup(3); RefreshLayout();
            if (grid.Items.Count != food) throw new Exception("Food tab did not filter.");
            SelectGroup(4); RefreshLayout();
            if (grid.Items.Count != medicine) throw new Exception("Medicine tab did not filter.");
            SelectGroup(5); RefreshLayout();
            if (grid.Items.Count != armor) throw new Exception("Armor tab did not filter.");
            SelectGroup(6); RefreshLayout();
            if (grid.Items.Count != 3) throw new Exception("Key card tab did not filter.");
            SelectGroup(7); RefreshLayout();
            if (grid.Items.Count != seeds) throw new Exception("Seed tab did not filter.");
            SelectGroup(1); RefreshLayout();
            if (grid.Items.Count != other) throw new Exception("Other tab did not filter.");
            search.Text = "故事"; SelectGroup(9); RefreshLayout();
            if (grid.Items.Count < 1) throw new Exception("Search inside a category did not work.");
            search.Text = ""; SelectGroup(0); RefreshLayout();
            search.Text = "392";
            RefreshLayout();
            if (grid.Items.Count != 1) throw new Exception("Item ID search did not return exactly one row: " + grid.Items.Count);
            search.Text = "木棍";
            RefreshLayout();
            int matched = grid.Items.Count;
            if (matched < 1 || matched > 10) throw new Exception("Item name search returned " + matched + " rows.");
            search.Text = "";
            RefreshLayout();
            if (grid.Items.Count != itemsOnly - heads) throw new Exception("Item search did not reset.");

            // Arrange mode: drag handle, save button and a log file that remembers the order.
            SelectGroup(0); RefreshLayout();
            SetArrange(true); RefreshLayout();
            if (saveButton == null || saveButton.Visibility != Visibility.Visible) throw new Exception("Save order button is hidden in arrange mode.");
            ItemEntry firstRow = items.Count > 0 ? (ItemEntry)grid.Items[0] : null;
            ItemEntry movedRow = grid.Items.Count > 1 ? (ItemEntry)grid.Items[1] : null;
            if (firstRow == null || movedRow == null) throw new Exception("Not enough rows to verify arrangement.");
            MoveEntry(movedRow, firstRow); RefreshLayout();
            if (!ReferenceEquals(grid.Items[0], movedRow)) throw new Exception("Drag reorder did not apply.");
            SaveOrder();
            if (!File.Exists(order.LogPath)) throw new Exception("Order log file was not written: " + order.LogPath);
            if (order.SaveCount < 1) throw new Exception("Order log has no save entry.");
            ItemOrder reloaded = new ItemOrder(System.IO.Path.GetDirectoryName(order.LogPath));
            if (reloaded.SaveCount < 1) throw new Exception("Saved arrangement cannot be read back.");
            if (reloaded.RankOf(movedRow.Id) >= reloaded.RankOf(firstRow.Id)) throw new Exception("Saved arrangement was not remembered.");
            if (reloaded.RankOf(movedRow.Id) < 0) throw new Exception("Saved arrangement is empty.");
            SetArrange(false); RefreshLayout();
            if (saveButton.Visibility != Visibility.Collapsed) throw new Exception("Save order button stays visible outside arrange mode.");
            SetArrange(true); RefreshLayout();
            BeginDrag((ItemEntry)grid.Items[0]);
            if (!Dragging || dragEntry == null) throw new Exception("Drag handle did not start a drag.");
            EndDrag();
            if (Dragging || dragEntry != null) throw new Exception("Drag did not stop.");
            SetArrange(false); RefreshLayout();
        }

        private void RefreshLayout() { Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate { })); }

        private int Count(int target) { return items.Count(delegate(ItemEntry entry) { return entry.Group == target; }); }

        // Used by the verification run to capture a non default category.
        internal void ShowGroup(int index)
        {
            group = index;
            UpdateTabs();
            UpdateFilter();
        }
    }
}
