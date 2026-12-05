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
        // Tab the row belongs to: 0 = items, 1 = other, 2 = pages.
        public int Group { get; set; }
        // Inside the item tab: 0 = plain row, 1..9 = collapsible section.
        public int Section { get; set; }
    }

    // Item viewer home page: a top search box in the translation toolbox style and a
    // three column item table (ID / Chinese / English) inside one rounded card.
    public sealed class ItemListPage : Page
    {
        private readonly Window owner;
        private readonly ViewerSettings settings;
        private readonly ObservableCollection<ItemEntry> items = new ObservableCollection<ItemEntry>();
        private readonly Dictionary<int, ObservableCollection<ItemEntry>> sectionRows = new Dictionary<int, ObservableCollection<ItemEntry>>();
        private readonly Dictionary<int, Wpf.Ui.Controls.CardExpander> sectionExpanders = new Dictionary<int, Wpf.Ui.Controls.CardExpander>();
        private readonly Dictionary<int, DataGrid> sectionGrids = new Dictionary<int, DataGrid>();
        private readonly Dictionary<int, TextBlock> sectionTitles = new Dictionary<int, TextBlock>();
        private readonly Dictionary<int, TextBlock> sectionHints = new Dictionary<int, TextBlock>();
        private readonly Dictionary<int, FrameworkElement> sectionHeaders = new Dictionary<int, FrameworkElement>();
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
        private static readonly string[] GroupNamesZh = { "物品", "其他", "书页" };
        private static readonly string[] GroupNamesEn = { "Items", "Other", "Pages" };
        // Sections that live inside the item tab as collapsible groups, in display order.
        private static readonly string[] SectionNamesZh = { "", "动物头颅", "服饰", "食物", "药品", "护甲", "钥匙卡", "种子", "蓝图", "神器碎片" };
        private static readonly string[] SectionNamesEn = { "", "Animal heads", "Clothing", "Food", "Medicine", "Armor", "Key cards", "Seeds", "Blueprints", "Artifact pieces" };
        private const int SectionCount = 9;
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
        private ScrollViewer sectionScroll;
        private FrameworkElement headerRow;
        private ScrollViewer listViewer;
        private StackPanel sectionStack;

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
            cardContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardContent.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            cardContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            // The column titles stay pinned above the scroll; only the rows travel.
            FrameworkElement header = HeaderRow();
            headerRow = header;
            Grid.SetRow(header, 0);
            cardContent.Children.Add(header);
            // One scroll for the whole list: plain rows first, then the collapsible sections.
            var listStack = new StackPanel { Orientation = Orientation.Vertical };
            grid.Margin = new Thickness(0);
            listStack.Children.Add(grid);
            FrameworkElement sections = SectionArea();
            listStack.Children.Add(sections);
            var listScroll = new ScrollViewer
            {
                Content = listStack,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            listViewer = listScroll;
            Grid.SetRow(listScroll, 1);
            cardContent.Children.Add(listScroll);
            count.Margin = new Thickness(12, 6, 12, 10);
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
            orderHint = new TextBlock { FontSize = 12, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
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
                // Fit the page to its real host height so nothing is pushed past the bottom edge.
                double host = ActualHeight > 1 ? ActualHeight : viewport.ActualHeight;
                if (host > 1) layout.Height = Math.Max(0, host - layout.Margin.Top - layout.Margin.Bottom - 2);
            };
            SizeChanged += delegate { resize(); };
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

        // Column titles pinned above the scroll; widths mirror the table columns exactly
        // (44 handle, 120 id, 1.1 star Chinese, 1.6 star English, then the scroll bar gutter).
        private FrameworkElement HeaderRow()
        {
            return TableHeader(true, 42, 14);
        }

        // Same three titles for one section list, which has no drag handle column.
        private FrameworkElement SectionHeaderRow()
        {
            FrameworkElement header = TableHeader(false, 34, 13.5);
            header.Margin = new Thickness(0, 0, 0, 2);
            return header;
        }

        // Shared three column title bar: optional 44px handle column, optional scroll bar gutter.
        private FrameworkElement TableHeader(bool withGrip, double height, double fontSize)
        {
            var row = new Grid { Height = height, Background = new SolidColorBrush(Color.FromRgb(51, 51, 51)) };
            if (withGrip) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            if (withGrip) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SystemParameters.VerticalScrollBarWidth) });
            string[] titles = { L("物品 ID", "Item ID"), L("中文", "Chinese"), L("英文", "English") };
            int firstColumn = withGrip ? 1 : 0;
            for (int i = 0; i < titles.Length; i++)
            {
                var label = new TextBlock
                {
                    Text = titles[i],
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = fontSize,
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
                Grid.SetColumn(cell, firstColumn + i);
                row.Children.Add(cell);
            }
            return new Border
            {
                Child = row,
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(58, 58, 58)),
                Background = new SolidColorBrush(Color.FromRgb(51, 51, 51))
            };
        }

        // Drawn after the last plain row of the item tab: one collapsible section per category,
        // using the same expander card as the settings page. Nothing is pinned, the sections only
        // show up once the list is scrolled past its last row.
        private FrameworkElement SectionArea()
        {
            var stack = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 2, 0, 4) };
            for (int i = 1; i <= SectionCount; i++)
            {
                stack.Children.Add(SectionExpander(i));
            }
            sectionStack = stack;
            return stack;
        }

        private Wpf.Ui.Controls.CardExpander SectionExpander(int index)
        {
            int number = index;
            var title = new TextBlock { Text = "", FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            var hint = new TextBlock { Text = "", FontSize = 12.5, Margin = new Thickness(0, 4, 0, 0) };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            var header = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            header.Children.Add(title);
            header.Children.Add(hint);

            var list = new DataGrid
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
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                RowBackground = Brushes.Transparent,
                AlternatingRowBackground = Brushes.Transparent,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 0, 0, 6)
            };
            list.RowStyle = RowStyle(36);
            // Sections are short, so every row is realised at once and grows the one outer scroll.
            VirtualizingPanel.SetIsVirtualizing(list, false);
            ScrollViewer.SetCanContentScroll(list, false);

            var display = new Style(typeof(TextBlock));
            display.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brushes.White));
            display.Setters.Add(new Setter(TextBlock.FontSizeProperty, 13.5));
            display.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            display.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Center));
            display.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center));
            display.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));

            list.Columns.Add(new DataGridTextColumn { Binding = new Binding("Id"), Width = new DataGridLength(120), CellStyle = CellStyle(true), ElementStyle = display });
            list.Columns.Add(new DataGridTextColumn { Binding = new Binding("Cn"), Width = new DataGridLength(1.1, DataGridLengthUnitType.Star), MinWidth = 150, CellStyle = CellStyle(true), ElementStyle = display });
            list.Columns.Add(new DataGridTextColumn { Binding = new Binding("En"), Width = new DataGridLength(1.6, DataGridLengthUnitType.Star), MinWidth = 200, CellStyle = CellStyle(false), ElementStyle = display });

            ObservableCollection<ItemEntry> bucket;
            if (!sectionRows.TryGetValue(number, out bucket)) { bucket = new ObservableCollection<ItemEntry>(); sectionRows[number] = bucket; }
            list.ItemsSource = bucket;
            sectionGrids[number] = list;
            list.Margin = new Thickness(0, 0, 0, 6);

            // Each open section repeats the column titles as its first row.
            var body = new StackPanel { Orientation = Orientation.Vertical };
            FrameworkElement sectionHeader = SectionHeaderRow();
            sectionHeader.Margin = new Thickness(0, 0, 0, 2);
            body.Children.Add(sectionHeader);
            body.Children.Add(list);
            sectionHeaders[number] = sectionHeader;

            var expander = new Wpf.Ui.Controls.CardExpander
            {
                Header = header,
                Icon = new Wpf.Ui.Controls.SymbolIcon { Symbol = Wpf.Ui.Controls.SymbolRegular.Tag24 },
                Margin = new Thickness(12, 3, 12, 3),
                ContentPadding = new Thickness(0, 0, 0, 4),
                Content = body,
                IsExpanded = false
            };
            expander.SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
            expander.Expanded += delegate { SyncSections(); };
            expander.Collapsed += delegate { SyncSections(); };
            sectionExpanders[number] = expander;
            sectionTitles[number] = title;
            sectionHints[number] = hint;
            return expander;
        }

        internal int AnimalHeadCount { get { return SectionCountOf(1); } }
        internal int SectionCountOf(int section)
        {
            ObservableCollection<ItemEntry> bucket;
            return sectionRows.TryGetValue(section, out bucket) ? bucket.Count : 0;
        }
        internal bool AnimalExpanded { get { return IsSectionOpen(1); } }
        internal bool AnimalPanelVisible { get { return IsSectionOpen(1); } }
        internal bool IsSectionOpen(int section)
        {
            Wpf.Ui.Controls.CardExpander expander;
            return sectionExpanders.TryGetValue(section, out expander) && expander.IsExpanded;
        }
        internal void ToggleAnimals() { SetAnimals(!AnimalExpanded); }
        internal void SetAnimals(bool expanded) { SetSection(1, expanded); }
        internal void SetSection(int section, bool expanded)
        {
            Wpf.Ui.Controls.CardExpander expander;
            if (sectionExpanders.TryGetValue(section, out expander) && expander.IsExpanded != expanded) expander.IsExpanded = expanded;
            SyncSections();
        }

        // Section titles, counts and visibility; also called when the tab or the search changes.
        private void SyncSections()
        {
            bool queryEmpty = ((search.Text ?? "").Trim()).Length == 0;
            bool visible = group == 0 && queryEmpty;
            if (sectionStack != null) sectionStack.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 1; i <= SectionCount; i++)
            {
                TextBlock title, hint;
                if (sectionTitles.TryGetValue(i, out title)) title.Text = L(SectionNamesZh[i], SectionNamesEn[i]);
                if (sectionHints.TryGetValue(i, out hint))
                {
                    int count = SectionCountOf(i);
                    hint.Text = count.ToString("N0") + (IsSectionOpen(i)
                        ? L(" 项 · 点击标题收起", " items · click to fold")
                        : L(" 项 · 点击标题展开", " items · click to open"));
                }
            }
        }
        internal void ScrollToLast() { if (grid.Items.Count > 0) grid.ScrollIntoView(grid.Items[grid.Items.Count - 1]); }
        internal void ScrollListTop() { if (listViewer != null) listViewer.ScrollToHome(); }
        internal void ScrollListEnd() { if (listViewer != null) listViewer.ScrollToEnd(); }
        internal FrameworkElement SectionCard(int section)
        {
            Wpf.Ui.Controls.CardExpander expander;
            return sectionExpanders.TryGetValue(section, out expander) ? expander : null;
        }
        // Scrolls the single list so that one section card starts at the top of the viewport.
        internal void ScrollToSection(int section)
        {
            Wpf.Ui.Controls.CardExpander expander;
            if (!sectionExpanders.TryGetValue(section, out expander) || listViewer == null || sectionStack == null) return;
            var content = (UIElement)listViewer.Content;
            content.UpdateLayout();
            listViewer.UpdateLayout();
            double offset = sectionStack.TranslatePoint(new Point(0, 0), content).Y
                + expander.TranslatePoint(new Point(0, 0), sectionStack).Y;
            listViewer.ScrollToVerticalOffset(Math.Max(0, offset - 6));
            listViewer.UpdateLayout();
        }
        // Opens one section and brings its card to the top of the list.
        internal void ShowSection(int section)
        {
            SetSection(section, true);
            ScrollToSection(section);
        }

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

        private static Style RowStyle(double minHeight)
        {
            var rowStyle = new Style(typeof(DataGridRow));
            rowStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, minHeight));
            rowStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(48, 48, 48))));
            rowStyle.Triggers.Add(hover);
            var selected = new Trigger { Property = DataGridRow.IsSelectedProperty, Value = true };
            selected.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(56, 56, 56))));
            rowStyle.Triggers.Add(selected);
            return rowStyle;
        }

        private void ConfigureGrid()
        {
            grid.AutoGenerateColumns = false;
            grid.CanUserAddRows = false;
            grid.CanUserDeleteRows = false;
            grid.IsReadOnly = true;
            grid.SelectionMode = DataGridSelectionMode.Single;
            grid.SelectionUnit = DataGridSelectionUnit.FullRow;
            // Titles live in the pinned header above the scroll, not inside the table.
            grid.HeadersVisibility = DataGridHeadersVisibility.None;
            grid.GridLinesVisibility = DataGridGridLinesVisibility.None;
            grid.Background = Brushes.Transparent;
            grid.BorderThickness = new Thickness(0);
            grid.RowBackground = Brushes.Transparent;
            grid.AlternatingRowBackground = Brushes.Transparent;
            grid.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            // Rows grow with the list; the card around it owns the single scroll bar.
            grid.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            grid.Margin = new Thickness(0);

            grid.RowStyle = RowStyle(42);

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
            // A saved arrangement wins over the natural id order. Rows that belong to a collapsible
            // section always sit behind the plain rows, so the main table stays a clean list.
            loaded.Sort(delegate(ItemEntry a, ItemEntry b)
            {
                bool sectionA = a.Group == 0 && SectionOf(a.Id, a.Cn, a.En) > 0;
                bool sectionB = b.Group == 0 && SectionOf(b.Id, b.Cn, b.En) > 0;
                if (sectionA != sectionB) return sectionA ? 1 : -1;
                int rankA = order.RankOf(a.Id), rankB = order.RankOf(b.Id);
                if (rankA != rankB) return rankA.CompareTo(rankB);
                return long.Parse(a.Id).CompareTo(long.Parse(b.Id));
            });
            foreach (ItemEntry entry in loaded)
            {
                entry.Section = entry.Group == 0 ? SectionOf(entry.Id, entry.Cn, entry.En) : 0;
                items.Add(entry);
                // Section rows are listed inside their own collapsible group, not in the main table.
                if (entry.Section > 0)
                {
                    ObservableCollection<ItemEntry> bucket;
                    if (!sectionRows.TryGetValue(entry.Section, out bucket)) { bucket = new ObservableCollection<ItemEntry>(); sectionRows[entry.Section] = bucket; }
                    bucket.Add(entry);
                }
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
            "630","631","633","636","637","707","728"
        };

        // Printed matter that the name rules would not catch on their own, listed by id:
        // 693 bunker map A, 705 circus pamphlet, 716 bible paper D, 721 bible paper scrap A.
        private static readonly HashSet<string> PageIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "693","705","716","721"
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

        // Three tabs: items (with collapsible sections), other, pages.
        private static int Classify(string id, string cn, string en)
        {
            string chinese = cn ?? "";
            string english = en ?? "";
            if (PageIds.Contains(id)) return 2;
            if (chinese.IndexOf("书页", StringComparison.Ordinal) >= 0 || chinese.EndsWith("页", StringComparison.Ordinal) || english.IndexOf("Page", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            // Documents and mails read like pages, so they share the page tab.
            if (chinese.IndexOf("文件", StringComparison.Ordinal) >= 0 || chinese.IndexOf("邮件", StringComparison.Ordinal) >= 0 || chinese.IndexOf("打印件", StringComparison.Ordinal) >= 0) return 2;
            if (english.IndexOf("Document", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Email", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("E-Mail", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Mail", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            // Newspaper cutouts, notes, cult signs and novels are printed matter as well.
            if (chinese.IndexOf("剪报", StringComparison.Ordinal) >= 0 || chinese.IndexOf("笔记", StringComparison.Ordinal) >= 0 || chinese.IndexOf("教派标志", StringComparison.Ordinal) >= 0 || chinese.IndexOf("小说", StringComparison.Ordinal) >= 0) return 2;
            if (english.IndexOf("Newspaper Cutout", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Note", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Cult Sign", StringComparison.OrdinalIgnoreCase) >= 0 || english.IndexOf("Novel", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            if (OtherIds.Contains(id)) return 1;
            return 0;
        }

        // Section number for rows that belong to a collapsible group inside the item tab.
        private static int SectionOf(string id, string cn, string en)
        {
            string chinese = cn ?? "";
            string english = en ?? "";
            if (chinese.IndexOf("神器碎片", StringComparison.Ordinal) >= 0 || english.IndexOf("Artifact Piece", StringComparison.OrdinalIgnoreCase) >= 0) return 9;
            if (chinese.IndexOf("蓝图", StringComparison.Ordinal) >= 0 || english.IndexOf("Blueprint", StringComparison.OrdinalIgnoreCase) >= 0) return 8;
            if (chinese.IndexOf("种子", StringComparison.Ordinal) >= 0 || english.IndexOf("Seed", StringComparison.OrdinalIgnoreCase) >= 0) return 7;
            if (KeyCardIds.Contains(id)) return 6;
            if (ArmorIds.Contains(id)) return 5;
            if (MedicineIds.Contains(id)) return 4;
            if (FoodIds.Contains(id)) return 3;
            if (ClothingIds.Contains(id)) return 2;
            if (AnimalHeadIds.Contains(id)) return 1;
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
                // Without a search the item tab only lists plain rows; section rows stay in their
                // collapsible group. While searching every row of the tab is fair game.
                if (query.Length == 0) return entry.Section == 0;
                return (entry.Id ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (entry.Cn ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (entry.En ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            };
            int shown = view.Cast<object>().Count();
            int total = items.Count(delegate(ItemEntry entry) { return entry.Group == current; });
            string unit = L(GroupNamesZh[current], GroupNamesEn[current]);
            string tail = current == 0 && query.Length == 0 ? L("（其余在可展开分区里）", " (the rest sit in the sections below)") : "";
            count.Text = L("显示 ", "Showing ") + shown.ToString("N0") + " / " + total.ToString("N0") + L(" 条", " ") + unit + tail;
            SyncSections();
        }

        internal void Verify()
        {
            if (items.Count < 100) throw new Exception("Item data was not loaded.");
            foreach (ItemEntry entry in items) { if (HiddenIds.Contains(entry.Id)) throw new Exception("Raw wood material is still listed: " + entry.Id + " " + entry.Cn); }
            if (items.Count == 377) throw new Exception("Raw wood rows were not removed.");
            if (grid.Columns.Count != 4) throw new Exception("Item table must have a drag handle column.");
            if (headerRow == null) throw new Exception("The pinned column header row is missing.");
            if (IsDescendantOf(headerRow, listViewer)) throw new Exception("The column header scrolls away with the rows.");
            if (arrange) throw new Exception("Arrange mode should start disabled.");
            if (noticeText == null || (noticeText.Text ?? "").IndexOf("spawnitem", StringComparison.Ordinal) < 0) throw new Exception("Announcement text is missing.");
            if (noticeViewport.ActualWidth < 1 || noticeText.DesiredSize.Width < 1) throw new Exception("Announcement marquee was not laid out.");
            if (!noticeShift.HasAnimatedProperties) throw new Exception("Announcement marquee is not scrolling.");
            if (tabBorders.Count != 3) throw new Exception("Expected three tabs: items, other, pages.");
            int itemsAll = Count(0), other = Count(1), pages = Count(2);
            int plain = items.Count(delegate(ItemEntry entry) { return entry.Group == 0 && entry.Section == 0; });
            int clothing = SectionCountOf(2), food = SectionCountOf(3), medicine = SectionCountOf(4), armor = SectionCountOf(5), keys = SectionCountOf(6), seeds = SectionCountOf(7), blueprints = SectionCountOf(8), pieces = SectionCountOf(9);
            if (clothing < 15 || food < 30 || medicine < 5 || armor < 7) throw new Exception("Category sections look wrong: " + clothing + "/" + food + "/" + medicine + "/" + armor);
            if (keys != 3) throw new Exception("Key card section should hold three rows: " + keys);
            if (seeds < 10) throw new Exception("Seed section looks too small: " + seeds);
            if (other < 30) throw new Exception("Other tab looks too small: " + other);
            if (blueprints < 20 || pages < 20 || pieces < 1 || plain < 100) throw new Exception("Category counts look wrong: " + plain + "/" + blueprints + "/" + pages + "/" + pieces);
            if (plain + SectionCountOf(1) + clothing + food + medicine + armor + keys + seeds + blueprints + pieces != itemsAll) throw new Exception("Sections do not cover the item tab.");
            if (itemsAll + other + pages != items.Count) throw new Exception("Tabs do not cover every row.");
            foreach (ItemEntry entry in items)
            {
                if (entry.Group != 0) continue;
                if ((entry.Cn ?? "").IndexOf("通知", StringComparison.Ordinal) >= 0) throw new Exception("Notification rows are still listed: " + entry.Cn);
                if ((entry.Cn ?? "").IndexOf("应急背包", StringComparison.Ordinal) >= 0) throw new Exception("The grab and go bag is still listed.");
            }
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 2 && (entry.Cn ?? "").IndexOf("邮件", StringComparison.Ordinal) >= 0; }) < 10) throw new Exception("Mails are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 2 && (entry.Cn ?? "").IndexOf("文件", StringComparison.Ordinal) >= 0; }) < 5) throw new Exception("Documents are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 2 && (entry.Cn ?? "").IndexOf("小说", StringComparison.Ordinal) >= 0; }) < 4) throw new Exception("Novels are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 2 && (entry.Cn ?? "").IndexOf("笔记", StringComparison.Ordinal) >= 0; }) < 10) throw new Exception("Notes are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 2 && (entry.Cn ?? "").IndexOf("剪报", StringComparison.Ordinal) >= 0; }) < 3) throw new Exception("Newspaper cutouts are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 2 && (entry.Cn ?? "").IndexOf("教派标志", StringComparison.Ordinal) >= 0; }) < 5) throw new Exception("Cult signs are not filed under pages.");
            if (items.Count(delegate(ItemEntry entry) { return entry.Group == 0 && PageIds.Contains(entry.Id); }) != 0) throw new Exception("Printed matter is still sitting in the item tab.");
            int pageIds = items.Count(delegate(ItemEntry entry) { return entry.Group == 2 && PageIds.Contains(entry.Id); });
            if (pageIds != PageIds.Count) throw new Exception("Not every map, pamphlet and bible paper reached the page tab: " + pageIds);

            SelectGroup(0); RefreshLayout();
            for (int i = 1; i <= SectionCount; i++)
            {
                Wpf.Ui.Controls.CardExpander expander;
                if (!sectionExpanders.TryGetValue(i, out expander)) throw new Exception("Missing section expander " + i);
                if (sectionGrids[i].Items.Count != SectionCountOf(i)) throw new Exception("Section " + i + " list does not match its bucket.");
                var body = expander.Content as StackPanel;
                if (body == null || body.Children.Count != 2 || !ReferenceEquals(body.Children[0], sectionHeaders[i])) throw new Exception("Section " + i + " is missing its column titles as the first row.");
                if (IsSectionOpen(i)) throw new Exception("Section " + i + " should start collapsed.");
            }
            if (grid.Items.Count != plain) throw new Exception("Item table should only list plain rows: " + grid.Items.Count);
            // The sections ride at the end of the very same scroll, never pinned to the card bottom.
            var strip = (StackPanel)listViewer.Content;
            if (strip.Children.Count != 2 || !ReferenceEquals(strip.Children[0], grid) || !ReferenceEquals(strip.Children[1], sectionStack)) throw new Exception("Sections are not part of the item list itself.");
            if (listViewer.ScrollableHeight <= 0) throw new Exception("The item list does not scroll past the sections.");
            SetSection(2, true); RefreshLayout();
            if (!IsSectionOpen(2)) throw new Exception("Clothing section did not open.");
            if (grid.Items.Count != plain) throw new Exception("Opening a section changed the item table.");
            SetSection(2, false); RefreshLayout();
            if (IsSectionOpen(2)) throw new Exception("Clothing section did not close.");
            SetSection(7, true); RefreshLayout();
            if (sectionGrids[7].Items.Count != seeds) throw new Exception("Seed section lost rows.");
            SetSection(7, false); RefreshLayout();
            SelectGroup(1); RefreshLayout();
            if (grid.Items.Count != other) throw new Exception("Other tab did not filter.");
            SelectGroup(2); RefreshLayout();
            if (grid.Items.Count != pages) throw new Exception("Pages tab did not filter.");
            search.Text = "故事"; SelectGroup(2); RefreshLayout();
            if (grid.Items.Count < 1) throw new Exception("Search inside a category did not work.");
            search.Text = ""; SelectGroup(0); RefreshLayout();
            search.Text = "392";
            RefreshLayout();
            if (grid.Items.Count != 1) throw new Exception("Item ID search did not return exactly one row: " + grid.Items.Count);
            // Searching reaches inside the collapsible sections as well.
            search.Text = "鸭头";
            RefreshLayout();
            if (grid.Items.Count != 1) throw new Exception("Search does not look inside the sections: " + grid.Items.Count);
            search.Text = "木棍";
            RefreshLayout();
            int matched = grid.Items.Count;
            if (matched < 1 || matched > 10) throw new Exception("Item name search returned " + matched + " rows.");
            search.Text = "";
            RefreshLayout();
            if (grid.Items.Count != plain) throw new Exception("Item search did not reset.");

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

        private static bool IsDescendantOf(DependencyObject child, DependencyObject parent)
        {
            while (child != null)
            {
                if (ReferenceEquals(child, parent)) return true;
                child = System.Windows.Media.VisualTreeHelper.GetParent(child);
            }
            return false;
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
