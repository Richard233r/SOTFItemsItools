using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Controls;
using TextBlock = System.Windows.Controls.TextBlock;
using UiTextBox = Wpf.Ui.Controls.TextBox;
using VectorPath = System.Windows.Shapes.Path;

namespace ItemViewer
{
    // What the naming dialog decided: either an existing saved category or a brand new name.
    internal sealed class CategoryTarget
    {
        internal int ExistingIndex;  // -1 means a new category
        internal string NewName;

        internal CategoryTarget(int existingIndex, string name)
        {
            ExistingIndex = existingIndex;
            NewName = name;
        }
    }

    // Asks where the ticked rows should go: saved categories show up as folder rows, and
    // typing a name creates a new one. Enter confirms, Esc cancels.
    internal static class CustomCategoryDialog
    {
        internal static CategoryTarget LastTarget { get; private set; }
        internal static UiTextBox LastNameBox { get; private set; }
        internal static Border LastConfirm { get; private set; }
        internal static Border LastCancel { get; private set; }
        internal static List<Border> LastFolderRows { get; private set; }

        // Returns the chosen target, or null when the user cancels.
        internal static CategoryTarget Ask(Window owner, string uiLanguage, int count)
        {
            FluentWindow dialog = Create(owner, uiLanguage, count);
            dialog.ShowDialog();
            return LastTarget;
        }

        // Builds the dialog without showing it, so the verification run can capture it.
        internal static FluentWindow Create(Window owner, string uiLanguage, int count)
        {
            string language = uiLanguage == "en-US" ? "en-US" : "zh-CN";
            Func<string, string, string> L = delegate(string zh, string en) { return language == "en-US" ? en : zh; };
            LastTarget = null;
            LastFolderRows = new List<Border>();
            int folders = CustomCategories.Count;
            int windowHeight = 258 + Math.Min(folders, 3) * 40;

            var dialog = new FluentWindow
            {
                Title = L("加入分类", "Add to category"),
                Width = 470,
                Height = windowHeight,
                MinWidth = 430,
                MinHeight = 230,
                Owner = owner,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ExtendsContentIntoTitleBar = true,
                // No backdrop: the dialog stays dark after the focus moves elsewhere.
                WindowBackdropType = WindowBackdropType.None,
                ResizeMode = ResizeMode.NoResize
            };
            dialog.SetResourceReference(Control.FontFamilyProperty, "TextThemeFontFamily");
            dialog.SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
            dialog.SetResourceReference(Control.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(new TitleBar { Title = dialog.Title });

            var body = new StackPanel { Margin = new Thickness(22, 14, 22, 18) };
            Grid.SetRow(body, 1);

            var title = new TextBlock
            {
                Text = L("把这 " + count.ToString("N0") + " 件物品放进分类", "Put the " + count.ToString("N0") + " ticked items into a category"),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            body.Children.Add(title);

            int selected = -1;
            var folderRows = LastFolderRows;
            Action repaint = delegate { };
            if (folders > 0)
            {
                var caption = new TextBlock
                {
                    Text = L("选一个已有分类，直接并入", "Pick a saved category to merge into"),
                    FontSize = 11.5,
                    Margin = new Thickness(0, 0, 0, 6)
                };
                caption.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
                body.Children.Add(caption);

                var listPanel = new StackPanel { Orientation = Orientation.Vertical };
                for (int i = 0; i < folders; i++)
                {
                    int index = i;
                    CustomCategory group = CustomCategories.Groups[i];
                    var glyph = new VectorPath
                    {
                        Data = RowCells.Folder(),
                        Stroke = new SolidColorBrush(Color.FromRgb(154, 199, 245)),
                        StrokeThickness = 1.3,
                        Width = 16,
                        Height = 16,
                        Stretch = Stretch.Uniform,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 9, 0)
                    };
                    var name = new TextBlock
                    {
                        Text = group.Name,
                        FontSize = 12.5,
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = Brushes.White,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        MaxWidth = 260
                    };
                    var size = new TextBlock
                    {
                        Text = group.Ids.Count.ToString("N0") + L(" 条", " items"),
                        FontSize = 11.5,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Right
                    };
                    size.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
                    var row = new DockPanel { LastChildFill = true, Margin = new Thickness(2, 0, 2, 0) };
                    DockPanel.SetDock(glyph, Dock.Left);
                    DockPanel.SetDock(size, Dock.Right);
                    row.Children.Add(glyph);
                    row.Children.Add(size);
                    row.Children.Add(name);

                    var pill = new Border
                    {
                        Child = row,
                        Padding = new Thickness(10, 6, 10, 6),
                        Margin = new Thickness(0, 0, 0, 5),
                        CornerRadius = new CornerRadius(6),
                        BorderThickness = new Thickness(1),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(58, 58, 58)),
                        Background = Brushes.Transparent,
                        Cursor = Cursors.Hand
                    };
                    pill.MouseLeftButtonUp += delegate
                    {
                        selected = index;
                        LastNameBox.Text = "";
                        repaint();
                    };
                    folderRows.Add(pill);
                    listPanel.Children.Add(pill);
                }
                var scroll = new ScrollViewer
                {
                    Content = listPanel,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    MaxHeight = 120
                };
                body.Children.Add(scroll);
            }

            var newCaption = new TextBlock
            {
                Text = folders > 0 ? L("或者新建一个分类", "Or start a new category") : L("输入名字新建分类", "Type a name to create a category"),
                FontSize = 11.5,
                Margin = new Thickness(0, 6, 0, 6)
            };
            newCaption.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            body.Children.Add(newCaption);

            var box = new UiTextBox
            {
                PlaceholderText = L("新建分类的名字，例如：今晚要用的装备", "New category name, for example: tonight's gear"),
                MaxLength = 24,
                Height = 36,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            body.Children.Add(box);
            LastNameBox = box;

            var hint = new TextBlock
            {
                Text = L("只存在这台电脑上，会出现在侧栏的自建分类里。", "Saved on this PC and listed under custom categories in the sidebar."),
                FontSize = 11.5,
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            body.Children.Add(hint);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            Border cancel = Pill(L("取消", "Cancel"), false);
            Border confirm = Pill(L("确认", "Confirm"), true);
            cancel.Margin = new Thickness(0, 0, 8, 0);
            buttons.Children.Add(cancel);
            buttons.Children.Add(confirm);
            body.Children.Add(buttons);
            grid.Children.Add(body);
            dialog.Content = grid;

            repaint = delegate
            {
                for (int i = 0; i < folderRows.Count; i++)
                {
                    bool active = i == selected;
                    folderRows[i].Background = new SolidColorBrush(active ? Color.FromRgb(38, 62, 88) : Colors.Transparent);
                    folderRows[i].BorderBrush = new SolidColorBrush(active ? Color.FromRgb(64, 158, 255) : Color.FromRgb(58, 58, 58));
                }
            };

            Action<bool> finish = delegate(bool accepted)
            {
                if (!accepted) { LastTarget = null; dialog.Close(); return; }
                string clean = (box.Text ?? "").Trim().Replace("|", "／").Replace("\r", "").Replace("\n", "");
                if (clean.Length > 0)
                {
                    if (clean.Length > 24) clean = clean.Substring(0, 24);
                    LastTarget = new CategoryTarget(-1, clean);
                    dialog.Close();
                    return;
                }
                if (selected >= 0)
                {
                    LastTarget = new CategoryTarget(selected, null);
                    dialog.Close();
                    return;
                }
                hint.Text = L("先选一个已有分类，或者输入新分类的名字。", "Pick a saved category or type a new name first.");
                box.Focus();
            };

            box.TextChanged += delegate
            {
                if ((box.Text ?? "").Trim().Length > 0 && selected >= 0) { selected = -1; repaint(); }
            };
            cancel.MouseLeftButtonUp += delegate { finish(false); };
            confirm.MouseLeftButtonUp += delegate { finish(true); };
            box.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { finish(true); e.Handled = true; }
            };
            dialog.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { finish(false); e.Handled = true; }
            };

            LastConfirm = confirm;
            LastCancel = cancel;
            dialog.Loaded += delegate { if (folders == 0) box.Focus(); };
            return dialog;
        }

        private static Border Pill(string text, bool accent)
        {
            var label = new TextBlock
            {
                Text = text,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(accent ? Color.FromRgb(255, 255, 255) : Color.FromRgb(154, 199, 245))
            };
            return new Border
            {
                Child = label,
                Padding = new Thickness(18, 7, 18, 7),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(accent ? Color.FromRgb(64, 158, 255) : Color.FromRgb(42, 71, 102)),
                Background = new SolidColorBrush(accent ? Color.FromRgb(38, 62, 88) : Color.FromRgb(28, 41, 55)),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }
}
