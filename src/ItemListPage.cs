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
using System.Windows.Media.Animation;
using UiTextBox = Wpf.Ui.Controls.TextBox;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ItemViewer
{
    public sealed class ItemEntry
    {
        public string Id { get; set; }
        public string Cn { get; set; }
        public string En { get; set; }
        // 0 = item, 1 = blueprint, 2 = page, 3 = artifact piece.
        public int Group { get; set; }
    }

    // Item viewer home page: a top search box in the translation toolbox style and a
    // three column item table (ID / Chinese / English) inside one rounded card.
    public sealed class ItemListPage : Page
    {
        private readonly Window owner;
        private readonly ViewerSettings settings;
        private readonly ObservableCollection<ItemEntry> items = new ObservableCollection<ItemEntry>();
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

        public ItemListPage(Window target, ViewerSettings preferences)
        {
            owner = target;
            settings = preferences;
            SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
            SetResourceReference(Control.FontFamilyProperty, "TextThemeFontFamily");
            Build();
            RenderLanguage();
        }

        private string L(string zh, string en) { return settings.Language == "en-US" ? en : zh; }

        internal int ItemCount { get { return items.Count; } }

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
            search.Margin = new Thickness(0, 0, 0, 12);
            search.TextAlignment = TextAlignment.Center;
            Grid.SetRow(search, 2);
            layout.Children.Add(search);

            ConfigureGrid();

            var cardContent = new Grid();
            cardContent.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            cardContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardContent.Children.Add(grid);
            count.Margin = new Thickness(12, 2, 12, 10);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            count.TextAlignment = TextAlignment.Center;
            count.VerticalAlignment = VerticalAlignment.Center;
            count.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            Grid.SetRow(count, 1);
            cardContent.Children.Add(count);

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

            grid.Columns.Add(idColumn);
            grid.Columns.Add(cnColumn);
            grid.Columns.Add(enColumn);
            grid.ItemsSource = items;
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
            loaded.Sort(delegate(ItemEntry a, ItemEntry b) { return long.Parse(a.Id).CompareTo(long.Parse(b.Id)); });
            foreach (ItemEntry entry in loaded) items.Add(entry);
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
            "565"  // Holoville 通知 D
        };

        // Key cards get their own tab.
        private static readonly HashSet<string> KeyCardIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "566", // 维护钥匙卡 Maintenance Key Card
            "567", // 访客钥匙卡 Guest Key Card
            "568"  // VIP 钥匙卡 VIP Key Card
        };

        // The item tab only keeps things that can be used or crafted. Everything whose purpose is
        // unclear (trophies, body parts, currency, junk collectibles) moves to the Other tab.
        private static readonly HashSet<string> OtherIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "340","391","410","412","430","435","467","480","481","482","496","497","498","502",
            "509","518","524","525","526","528","529","552","589","590","592","617","627","628",
            "630","631","633","636","637","642","643","644","646","647","648","650","651","652",
            "693","705","707","715","716","721","728","729"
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
                if (query.Length == 0) return true;
                return (entry.Id ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (entry.Cn ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (entry.En ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            };
            int shown = view.Cast<object>().Count();
            int total = items.Count(delegate(ItemEntry entry) { return entry.Group == current; });
            string unit = L(GroupNamesZh[current], GroupNamesEn[current]);
            count.Text = L("显示 ", "Showing ") + shown.ToString("N0") + " / " + total.ToString("N0") + L(" 条", " ") + unit;
        }

        internal void Verify()
        {
            if (items.Count < 100) throw new Exception("Item data was not loaded.");
            foreach (ItemEntry entry in items) { if (HiddenIds.Contains(entry.Id)) throw new Exception("Raw wood material is still listed: " + entry.Id + " " + entry.Cn); }
            if (items.Count == 377) throw new Exception("Raw wood rows were not removed.");
            if (grid.Columns.Count != 3) throw new Exception("Item table must have three columns.");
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
            if (grid.Items.Count != itemsOnly) throw new Exception("Item search did not reset.");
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
