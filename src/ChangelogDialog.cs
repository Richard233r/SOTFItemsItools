using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;
using Wpf.Ui.Controls;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ItemViewer
{
    // Same changelog window composition as the translation toolbox: FluentWindow, TitleBar,
    // scrolling stack of CardExpander entries.
    public static class ChangelogDialog
    {
        private static string language = "zh-CN";
        private static string L(string zh, string en) { return language == "en-US" ? en : zh; }

        // Author details shown on the about page; the address opens in the default browser.
        internal const string AuthorName = "Richard阿辰";
        internal const string BilibiliUrl = "https://space.bilibili.com/17479419";
        internal const string CopyrightNotice = "本作归属 Richard阿辰，最终解释权归作者所有，任何人不得随意修改、转发或魔改。";
        internal static Hyperlink AuthorLink { get; private set; }

        private static TextBlock Text(string value, bool secondary = false)
        {
            var label = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap };
            label.SetResourceReference(TextBlock.ForegroundProperty, secondary ? "TextFillColorTertiaryBrush" : "TextFillColorPrimaryBrush");
            if (secondary) label.FontSize = 12;
            return label;
        }
        private static void AddCard(StackPanel parent, string titleText, string detail, bool expanded, SymbolRegular icon, params string[] changes)
        {
            var header = new StackPanel();
            var title = Text(titleText);
            title.FontWeight = FontWeights.SemiBold;
            header.Children.Add(title);
            header.Children.Add(Text(detail, true));
            var body = new StackPanel();
            foreach (string change in changes)
            {
                var item = Text("•  " + change);
                item.Margin = new Thickness(16, 8, 18, 4);
                body.Children.Add(item);
            }
            var card = new CardExpander
            {
                Header = header,
                Icon = new SymbolIcon(icon),
                Content = body,
                ContentPadding = new Thickness(0, 4, 0, 12),
                Margin = new Thickness(0, 0, 0, 10),
                IsExpanded = expanded
            };
            parent.Children.Add(card);
        }
        // Same expander shell as AddCard, but the body is a custom element (used for the author link).
        private static void AddCardContent(StackPanel parent, string titleText, string detail, bool expanded, SymbolRegular icon, UIElement content)
        {
            var header = new StackPanel();
            var title = Text(titleText);
            title.FontWeight = FontWeights.SemiBold;
            header.Children.Add(title);
            header.Children.Add(Text(detail, true));
            var card = new CardExpander
            {
                Header = header,
                Icon = new SymbolIcon(icon),
                Content = content,
                ContentPadding = new Thickness(0, 4, 0, 12),
                Margin = new Thickness(0, 0, 0, 10),
                IsExpanded = expanded
            };
            parent.Children.Add(card);
        }
        private static void OpenAuthorLink(object sender, RequestNavigateEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
            e.Handled = true;
        }
        private static void AddAuthorCard(StackPanel parent)
        {
            var body = new StackPanel();
            var author = Text(L("作者 ID：" + AuthorName, "Author ID: " + AuthorName));
            author.FontSize = 13;
            author.Margin = new Thickness(16, 8, 18, 4);
            body.Children.Add(author);
            // The page itself carries only the link text; the address is in the tooltip.
            var account = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(16, 4, 18, 4) };
            account.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            account.Inlines.Add(new Run(L("哔哩哔哩：", "Bilibili: ")));
            AuthorLink = new Hyperlink(new Run(L("点我前往关注", "Follow me on Bilibili")))
            {
                NavigateUri = new Uri(BilibiliUrl),
                ToolTip = BilibiliUrl,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            AuthorLink.RequestNavigate += OpenAuthorLink;
            account.Inlines.Add(AuthorLink);
            body.Children.Add(account);
            var hint = Text(L("点击链接会用默认浏览器打开主页。", "The link opens the page in your default browser."), true);
            hint.Margin = new Thickness(16, 4, 18, 4);
            body.Children.Add(hint);
            AddCardContent(parent, L("作者资料", "Author"), L("制作与维护", "Made and maintained by"), true, SymbolRegular.Person24, body);
        }
        private static void AddEntry(StackPanel parent, string version, string date, bool current, params string[] changes)
        {
            AddCard(parent, version + (current ? L(" · 本次更新", " · Current release") : ""), date, current,
                current ? SymbolRegular.ArrowDownload24 : SymbolRegular.Document24, changes);
        }

        public static FluentWindow Create(Window owner, string uiLanguage)
        {
            language = uiLanguage == "en-US" ? "en-US" : "zh-CN";
            var dialog = new FluentWindow
            {
                Title = L("更新日志", "Changelog"),
                Width = 560,
                Height = 440,
                MinWidth = 450,
                MinHeight = 330,
                Owner = owner,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ExtendsContentIntoTitleBar = true,
                // No backdrop: the dialog keeps its dark colour when another window takes the focus.
                WindowBackdropType = WindowBackdropType.None
            };
            dialog.SetResourceReference(Control.FontFamilyProperty, "TextThemeFontFamily");
            dialog.SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
            dialog.SetResourceReference(Control.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var titleBar = new TitleBar { Title = dialog.Title };
            grid.Children.Add(titleBar);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Visible, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly };
            Grid.SetRow(scroll, 1);
            var panel = new StackPanel { Margin = new Thickness(24, 16, 24, 24) };
            var intro = Text(L("查看本次更新内容及之前版本的改动。", "Review this release and earlier changes."), true);
            intro.Margin = new Thickness(0, 0, 0, 16);
            panel.Children.Add(intro);
            AddEntry(panel, "v" + AppVersion.Number, "2026-12-15", true,
                L("版本概览：窗口失去焦点后不再变灰——去掉了磨砂 / Mica 背景层，窗口与标题栏始终是同一块深色，切到别的窗口再回来颜色不变。", "Release overview: the window no longer turns gray when another window takes the focus; the frosted Mica backdrop is gone and the window and title bar keep one dark colour in both states."),
                L("窗口由 Windows 的 Mica 磨砂背景改为纯深色实底（#202020），因此系统无法在失焦时叠出那层灰白的非活动底色。", "The window switched from the Windows Mica backdrop to a solid dark surface, so Windows can no longer paint its washed out inactive layer over it."),
                L("标题栏同步使用同一块深色，标题文字、图标与窗口按钮的对比度保持不变。", "The custom title bar uses the same dark brush, so its title, icon and window buttons keep their contrast."),
                L("获得焦点、失去焦点两个时机都会重新套用这块深色，最小化恢复、切换桌面、弹出更新日志后再回来同样不会变色。", "The same brush is re-applied on both focus events, so restoring from the taskbar, switching desktops or closing the changelog never brings the gray back."),
                L("自建背景图片功能不受影响：图片仍盖在深色实底上，按原来的拉伸与不透明度显示。", "The custom background image still works: it sits on the same dark surface with its stretch mode and opacity unchanged."),
                L("更新日志与「加入分类」弹框一并去掉磨砂背景，失焦时同样保持深色。", "The changelog and the Add to category dialog lose the frosted backdrop too and stay dark while unfocused."));
            AddEntry(panel, "v22", "2026-12-09", false,
                L("版本概览：物品列表的「蓝图」分区只保留不在建造本上的剧情与洞穴蓝图共 13 条，建造本上已有的蓝图整批从列表里去掉——不再占条目、不进搜索、不计入任何条数。", "Release overview: the blueprint section now holds only the 13 blueprints that are not in the build book; every build book blueprint is taken out of the list, so it no longer takes a row, shows up in search or counts anywhere."),
                L("保留的非建造本蓝图：物品镀层、通电十字架、血椅、血沙发、研磨陷阱、聚光灯、时钟、旋转陷阱、投矛陷阱、腿灯、传送器、黄金护甲镀层、滑翔翼发射器。", "Blueprints kept: Item Plating, Powered Cross, Gore Chair, Gore Couch, Grind Trap, Spotlight, Clock, Spin Trap, Spear Thrower, Leg Lamp, Teleporter, Gold Armor Plater and Hang Glider Launcher."),
                L("其余 47 条建造本蓝图从三个分栏、九个折叠分区、分栏胶囊条数、「显示 X / Y 条」与搜索里一起消失，蓝图分区条数由 60 变为 13。", "The other 47 build book blueprints leave all three tabs, the nine collapsible sections, the tab counts, the Showing X of Y counter and search; the blueprint section drops from 60 rows to 13."),
                L("只改列表显示，物品数据本身仍完整保存在 assets\\items.csv 里，想恢复哪一条只需把它的 ID 从过滤清单里去掉。", "Only the list display changes; the item data stays complete in assets\\items.csv, and restoring a row is a matter of dropping its id from the filter list."),
                L("清单里的多重陷阱、太阳石发电机、骨塔驱逐器三条在游戏物品数据里没有对应条目，所以蓝图分区里也不会出现它们。", "Multi Trap, Solafite Generator and Bone Tower Repeller have no item entry in the game data, so they cannot appear in the section either."));
            AddEntry(panel, "v21", "2026-12-09", false,
                L("版本概览：新增列表检测——物品一旦放进自建分类，就不再出现在物品列表里（三个分栏、折叠分区、条数统计一起算），搜索框右侧出现「已归档 N」小标签，点一下可临时把这些物品显示回来，再点一下重新隐藏。", "Release overview: a new list check keeps rows that already sit in a custom category out of the item list, tabs, sections and counts included, with a Filed N chip next to the search box that can show them again and hide them once more."),
                L("过滤规则：只要物品 ID 出现在任一自建分类里，物品列表的三个分栏都不再显示它，折叠分区里的条目同样被剔除。", "Rule: an item id that appears in any saved category is dropped from all three tabs and from its collapsible section as well."),
                L("搜索框右侧新增「已归档 N」标签，显示当前有多少条物品已归档；点一下把这批物品在列表里显示出来（标签变成「显示已归档 N · 已显示」并高亮），再点一下恢复隐藏。", "A Filed N chip beside the search box reports how many rows are filed; one click shows them (the chip turns active and reads Filed N · shown), a second click hides them again."),
                L("分栏胶囊上的条数、「显示 X / Y 条」、「＋ 添加整个分类」的条目数都只统计未归档的物品，归档后数字同步变小。", "Tab counts, the Showing X of Y counter and the Add whole category size now count only unfiled rows, so the numbers drop right after filing."),
                L("归档与取消隐藏都不会改动数据本身：物品仍完整保存在自建分类里，临时列表也不受影响。", "Filing and toggling never touch the data itself: the rows stay complete in the category and the temp list is untouched."),
                L("应用重启后按同样的规则过滤：已归档的物品不会重新回到物品列表。", "The same rule applies after a restart: filed rows do not come back into the item list."));
            AddEntry(panel, "v20", "2026-12-09", false,
                L("版本概览：确认加入自建分类后，这些物品会立刻从临时列表里消失并取消勾选，避免同一批物品被重复归档；弹框标题同步改为「加入分类」。", "Release overview: once the rows are filed into a category they leave the temp list and lose their tick straight away, so the same rows cannot be filed twice, and the dialog is titled Add to category."),
                L("无论新建分类还是并入已有分类，确认之后当前勾选的物品都会从临时列表移出，勾选框同时回到未勾选状态。", "Whether it is a new category or an existing one, the filed rows leave the temp list and their tick boxes go back to unticked."),
                L("「＋ 添加到新分类」按钮与件数角标随临时列表清空同步消失，底部只剩临时列表图标，方便接着归档下一批。", "The Add to new category button and the count badge disappear with the emptied temp list, leaving only the temp list icon for the next batch."),
                L("物品本身不会从物品列表或自建分类里消失：归档结果在侧栏「自建分类」里完整保留。", "Nothing is removed from the item list or the category itself: the filed rows stay complete under Categories in the sidebar."),
                L("临时列表与自建分类仍写入本机文件，归档后立即落盘。", "The temp list and the categories are still written to disk, and the change is saved right after filing."));
            AddEntry(panel, "v19", "2026-12-09", false,
                L("版本概览：勾选列的顶部新增「全选」方框，一下把当前列表（含搜索筛选结果）全部加入临时列表，再点一次全部移出；「添加到新分类」弹框里会把已有自建分类按文件夹列出，点一下就并入该分类，也可以照旧输入名字新建。", "Release overview: a select all box now sits above the tick column and puts every row the table is showing (search results included) into the temp list in one click, or takes them all out again; the Add to category dialog lists the saved categories as folders so a click merges into one, while typing a name still creates a new one."),
                L("表头勾选列上方新增全选框：列表里没有任何勾选时点一下即全选，全部勾上时再点一下即全部移出，部分勾选时显示为蓝色半选横杠。", "The header above the tick column gains a select all box: one click ticks the whole list, a second click clears it, and a partly ticked list shows a blue dash."),
                L("全选只作用于表格当前显示出来的行：搜索筛选后有搜索词时只选中筛选结果，切到其他分栏时只选中该分栏的行，打开的折叠分区里的行也一起计入。", "Select all follows what the table shows: with a search only the matches are ticked, switching tabs limits it to that tab, and open section rows count too."),
                L("自建分类页的表头同样带全选框，作用于当前分类（或当前搜索）的全部行。", "The Categories page carries the same header select all over its current category or search result."),
                L("「添加到新分类」弹框改为「加入分类」：上方按文件夹样式列出已有的自建分类，带名称与条数，点一条即选中并高亮，确认后把当前勾选的物品并入该分类，重复的物品自动忽略。", "The Add to new category dialog becomes Add to category: saved categories show as folder rows with name and count, one click highlights it, and Confirm merges the ticked rows into it while duplicates are skipped."),
                L("弹框里仍可输入新名字新建分类：一旦输入文字，文件夹选中状态自动取消；名字为空且没有选分类时确认不生效，Esc 取消，Enter 确认。", "Typing a name still creates a new category and clears the folder selection; an empty name with no category does not confirm, Esc cancels and Enter confirms."),
                L("并入已有分类时只追加新物品，原有条目保持不动，分类页里的排序仍按物品 ID。", "Merging only appends new items, the existing lines stay put and the category page keeps its id order."));
            AddEntry(panel, "v18", "2026-12-09", false,
                L("版本概览：购物车改成抽屉式的「临时列表」——点底部图标从右侧滑出，可逐条删除、可一键清空；勾选物品后底部出现「＋ 添加到新分类」，弹框命名确认后进入侧栏第三项「自建分类」，该页按物品列表布局；临时列表与自建分类都会存到本机，下次打开自动恢复。", "Release overview: the cart becomes a drawer style Temp list that slides in from the right edge with per line remove and a clear button; ticking rows raises a Add to new category button whose naming dialog feeds a third sidebar page, Categories, laid out like the item list; both the temp list and the categories are saved on this PC and restored next launch."),
                L("底部「临时列表」图标点击后从窗口右侧滑出抽屉，覆盖在物品列表上；点遮罩或右上角 ✕ 收起，滑入与滑出各带 180ms / 160ms 动画。", "The Temp list icon now slides a drawer in from the right edge over the list; clicking the scrim or the X closes it, with 180ms in and 160ms out."),
                L("抽屉顶部是「临时列表 N 件」，右侧「清空」一键清空整份列表；抽屉内保持物品 ID、中文、英文三列，每行右侧垃圾桶只删掉这一条。", "The drawer header reads Temp list with a count and a Clear button; inside it keeps the ID, Chinese and English columns and a trash glyph per line that removes only that row."),
                L("全站「购物车」措辞统一改为「临时列表」，侧栏不再保留独立购物车页，腾出的位置给自建分类；整个分类加入时仍按单条物品平铺。", "Every cart wording becomes Temp list and the standalone cart page is gone, freeing the slot for Categories; a whole category still lands as single lines."),
                L("临时列表写入 %LOCALAPPDATA%\\ItemViewer\\temp-list.txt，自建分类写入 custom-categories.txt，启动时自动读回；数据里已不存在的物品 ID 会被丢弃。", "The temp list is saved to temp-list.txt and the categories to custom-categories.txt under %LOCALAPPDATA%\\ItemViewer, read back at launch, and ids that no longer exist are dropped."),
                L("勾选任意物品后页面底部出现「＋ 添加到新分类」，点击弹出命名弹框，含输入框与取消、确认两个按钮，名字为空时确认不生效，Esc 直接取消。", "Ticking any row brings up Add to new category at the bottom of the page; the dialog has a text box plus Cancel and Confirm, an empty name does not confirm, and Esc cancels."),
                L("确认名字后，当前勾选的物品组成一个自建分类，写入侧栏第三项「自建分类」，同一分类里的物品按 ID 顺序排列。", "Once confirmed, the ticked rows form one category under the third sidebar page Categories, ordered by item id."),
                L("自建分类页按物品列表的布局：分类以胶囊列出并可切换，下面是搜索框与固定表头的三列勾选表格，底部显示当前分类的条目数；没有分类时给出引导文案。", "The Categories page mirrors the item list: category pills on top, then a search box and one pinned three column table with a small count, plus a hint while no category exists."));
            AddEntry(panel, "v17", "2026-12-09", false,
                L("版本概览：物品列表每行左侧新增勾选框，勾上即把这条物品放进购物车；分类胶囊右侧加了「添加整个分类」按钮；页面底部新增购物车图标与件数角标；另外新开一个购物车页面，逐条列出已加入的物品，每条右侧带删除图标。", "Release overview: every item row gains a tick box that puts the row straight into the cart, a Add whole category button sits to the right of the category pills, a cart badge rides at the bottom of the page, and a new cart page lists every added item with a remove icon per line."),
                L("物品列表每一行最左侧新增可勾选的方框，勾选即加入购物车，取消勾选即从购物车移除。", "Each row starts with a tick box: ticking adds that item to the cart, clearing the tick removes it."),
                L("页面最底部新增购物车图标，图标带件数角标，数字随购物车实时变化；图标主要用来观感点缀，点一下也能直接进入购物车页面。", "A cart glyph with a live count badge sits at the very bottom of the page; it is mainly there for looks, and a click also opens the cart page."),
                L("分类胶囊右侧新增「＋ 添加整个分类」按钮，按钮上带当前分类的条目数，点一下就把该分类的全部物品加入购物车。", "A blue Add whole category button sits to the right of the category pills and shows the current category count; one click puts every item of that category into the cart."),
                L("整个分类加入时按单条物品平铺进购物车，购物车里不出现分类名、不折叠成一组，每条都是独立的一行。", "A whole category arrives in the cart as separate single lines - no category name and no collapsed group."),
                L("新增购物车页面：物品 ID、中文、英文三栏，每条物品右侧带一个删除图标，点一下只删掉这一条。", "New cart page with item ID, Chinese and English columns; each line carries a trash icon on the right that removes only that item."),
                L("购物车为空时显示提示文案，提示可以勾选物品或使用「添加整个分类」。", "An empty cart shows a hint pointing at the tick boxes and the Add whole category button."),
                L("侧边栏新增「购物车」入口，入口图标为购物车图形。", "The sidebar gains a Cart entry with a cart icon."));
            AddEntry(panel, "v16", "2026-12-02", false,
                L("版本概览：关于页面新增版权归属卡片，声明本作归属 Richard阿辰、最终解释权归作者所有、禁止随意修改转发魔改；EXE 属性同步写入版权信息。", "Release overview: the about page gains a copyright card stating the work belongs to Richard A-Chen, the author holds the final right of interpretation and unauthorised changes or redistribution are not allowed; the EXE metadata carries the same notice."),
                L("关于页面新增“版权归属”卡片：本作归属 Richard阿辰，最终解释权归作者所有。", "The about page gains a Copyright card: the work belongs to Richard A-Chen and the author holds the final right of interpretation."),
                L("明确任何人不得随意修改、转发或魔改本作及其衍生版本，转载引用需先征得作者同意并保留署名与来源。", "Modifying, redistributing or reworking the work and its derivatives is not allowed; quoting needs the author's consent and keeps the credit and source."),
                L("版权卡片排在作者资料之后，两张卡默认展开，打开关于即可看到完整声明。", "The Copyright card follows the Author card; both start expanded so the notice is visible immediately."),
                L("EXE 文件属性写入“Copyright © 2026 Richard阿辰，最终解释权归作者所有”。", "The executable metadata now carries the copyright and the interpretation notice."),
                L("独立版文件夹内的使用说明同步补上版权声明。", "The standalone folder's readme also carries the copyright notice."),
                L("设置页“背景图片”一栏固定只显示文件名，路径、盘符与文件夹都不再出现在界面上，名字过长时从开头截断并保留悬停提示。", "The Background image row shows the file name only: no drive, folder or path anywhere in the UI, and long names clip from the start with the name kept on hover."));
            AddEntry(panel, "v15", "2026-12-02", false,
                L("版本概览：关于页面新增作者资料卡片，哔哩哔哩主页以超链接文本“点我前往关注”呈现；本次同时输出独立版文件夹与源码包两种产物。", "Release overview: the about page gains an author card whose Bilibili page shows as the link text Follow me on Bilibili; this release ships both a standalone folder and a source package."),
                L("关于窗口顶部新增“作者资料”卡片：作者 ID 为 Richard阿辰。", "The about window starts with an Author card listing the author ID Richard A-Chen."),
                L("哔哩哔哩一行只显示“点我前往关注”，真实地址为 https://space.bilibili.com/17479419，悬停可看完整链接。", "The Bilibili row shows only Follow me on Bilibili; the address https://space.bilibili.com/17479419 appears on hover."),
                L("链接为蓝色超链接文本，鼠标变手形，点击调用系统默认浏览器打开，不写入任何文件。", "The link is blue hyperlink text with a hand cursor and opens in the default browser; nothing is written to disk."),
                L("关于页面顺序改为作者资料、项目概况、数据来源、界面来源与许可，作者资料默认展开。", "The about page order is now author, overview, data source, interface and licenses, with the author card expanded."),
                L("打包改为双产物：独立版放在单独的“物品查看器-v" + AppVersion.Number + "-独立版”文件夹内，里面只有单个 EXE；源码包仍按版本号命名。", "Packaging now produces two artefacts: a standalone build that sits alone in its own v" + AppVersion.Number + " folder, plus the versioned source zip."));
            AddEntry(panel, "v14", "2026-11-30", false,
                L("物品分栏合并为一项大列表：普通物品排在前面，服饰、食物、药品、护甲、钥匙卡、种子、蓝图、神器碎片、动物头颅依次作为列表末尾的分区。", "The item tab is now one long list: ordinary rows first, then clothing, food, medicine, armor, key cards, seeds, blueprints, artifact pieces and animal heads as sections at the end."),
                L("展开与收起不再锁在页面底部，整张列表只有一条滚动条，滚过最后一条普通物品才会看到分区卡片。", "Nothing is pinned to the bottom any more: the list has a single scroll bar and the sections only appear once the last ordinary row scrolls past."),
                L("分区沿用设置页的展开卡片样式：图标、标题与说明在左，箭头在右，展开后条目直接续在列表里，不再另开小窗滚动。", "The sections use the settings page expander card: icon, title and hint left, arrow right; expanded rows continue in the same list instead of scrolling inside a small box."),
                L("分页胶囊由十一项收为物品、其他、书页三项，表格文字加大到 14px，分区标题加粗加大。", "The tabs shrank from eleven to items, other and pages; table text grew to 14px and section titles are larger and semibold."),
                L("搜索时会同时检索分区内的条目，清空搜索后回到只看普通物品的状态。", "Search also looks inside the sections; clearing it returns to plain rows only."),
                L("物品 ID、中文、英文三个表头固定在卡片顶部，列表滚动时始终可见；每个分区展开后，第一行也重复同一行表头。", "The item ID, Chinese and English column titles stay pinned at the top of the card while the list scrolls, and every opened section repeats the same title row as its first row."),
                L("地堡地图A（693）、马戏团小册子（705）、圣经纸D（716）、圣经碎纸片A（721）由其他分栏移入书页，书页现为 60 条、其他 30 条。", "Bunker Map A (693), Circus Pamphlet (705), Bible Paper D (716) and Bible Paper Scrap A (721) moved from Other to pages, which now holds 60 rows while Other holds 30."));
            AddEntry(panel, "v12", "2026-11-30", false,
                L("“动物头颅”改成展开面板：展开后 11 个头颅只出现在面板里，主表不再混入这些条目。", "Animal heads opened in a panel: expanded, the eleven heads appeared only inside the panel, never in the main table."),
                L("面板带自己的滚动条，最多同时显示四行，主表仍可继续浏览。", "The panel scrolled on its own and showed four rows at a time."),
                L("折叠后只留一行“动物头颅 11 展开”，表格回到 111 条物品。", "Collapsed, only the Animal heads row remained and the table returned to 111 items."));
            AddEntry(panel, "v11", "2026-11-30", false,
                L("“动物头颅”展开/折叠条从表格上方移入表格内部，作为列表最后一行的样式贴在表格底边。", "The Animal heads toggle moved from above the table into the table itself, styled as the last row of the list."),
                L("展开后 11 个头颅连续排在物品列表末尾，不再和普通物品按 ID 混排。", "Expanded, the eleven heads now sit together at the end of the item list instead of being interleaved by ID."),
                L("排列模式下头颅始终留在末尾分块，不会被拖进普通物品中间。", "In arrange mode the heads stay as one block at the end and cannot be dragged between ordinary items."));
            AddEntry(panel, "v10", "2026-11-30", false,
                L("删除 5 条“其他”分栏记录：526 Mr Puffy 遗嘱、528 MrPuffy 财务、552 S.C.R.E.W.、589 S.C.R.E.W./教程、592 诡异皮肤。", "Removed five Other rows: 526 Mr Puffy's will, 528 MrPuffy finances, 552 S.C.R.E.W., 589 S.C.R.E.W./tutorial and 592 eerie skin."),
                L("这五条不再出现在任何分栏，也搜不到；“其他”剩 34 条，全库合计 359 条。", "Those rows no longer appear in any tab or in search; Other now holds 34 rows, 359 in total."));
            AddEntry(panel, "v9", "2026-11-30", false,
                L("11 种动物头颅（鸭头、鹰头、兔头、鹿头等）从“其他”移回“物品”分栏。", "The eleven animal head trophies (duck, eagle, rabbit, deer and the rest) moved back from Other to the item tab."),
                L("物品列表顶部新增“动物头颅”展开/折叠框，折叠时不显示这些条目，展开后回到列表，不新增任何分页。", "Added a collapsible Animal heads section at the top of the item list: collapsed hides those rows, expanded brings them back, no extra tab."),
                L("右箭头表示已折叠、下箭头表示已展开，分栏数量和顺序保持不变。", "A right arrow means collapsed, a down arrow means expanded; tab count and order stay unchanged."));
            AddEntry(panel, "v8", "2026-11-30", false,
                L("修复拖动无效：改为鼠标捕获后实时换位，不再依赖系统拖放。", "Fixed dragging: rows now swap live under a captured mouse instead of relying on OLE drag and drop."),
                L("拖动时鼠标指针切换为四向箭头，松开即结束，拖动过程无需保存也能继续调整。", "The cursor turns into a four way arrow while dragging and releasing ends it."));
            AddEntry(panel, "v7", "2026-11-30", false,
                L("搜索框右侧新增“排列”按钮，图标按 Element UI 的 rank 图标绘制成矢量图形。", "Added an Arrange button next to the search box, using a vector version of the Element UI rank icon."),
                L("每行最左侧新增拖动按钮，启用排列后可直接拖动调整顺序。", "Every row now has a drag handle on the left; after enabling Arrange the rows can be dragged into any order."),
                L("表格底部新增“保存排列”按钮，保存后写入 item-order.log 记录文件。", "A Save order button at the bottom of the table writes the result to item-order.log."),
                L("下次启动读取该记录文件，按上次保存的顺序排列所有物品。", "The next start reads that log and restores the saved arrangement."));
            AddEntry(panel, "v6", "2026-11-30", false,
                L("新增“种子”分栏，13 种可种植种子从物品栏独立出来。", "Added a Seeds tab: the 13 plantable seeds moved out of the item tab."),
                L("分栏顺序为物品、其他、服饰、食物、药品、护甲、钥匙卡、种子、蓝图、书页、神器碎片。", "Tab order: items, other, clothing, food, medicine, armor, key cards, seeds, blueprints, pages, artifact pieces."),
                L("物品栏同步移除种子条目，搜索仍限定在当前分栏。", "The item tab no longer lists seeds; the search still stays inside the active tab."));
            AddEntry(panel, "v5", "2026-11-30", false,
                L("物品分栏扩展为十项，新增“其他”与“钥匙卡”分栏。", "The tabs grew to ten, adding Other and Key cards."),
                L("物品页只保留可使用的物品与可合成材料，用途不明确的收藏、奖杯、躯体、货币等移入“其他”。", "The item tab keeps only usable and craftable things; unclear collectibles, trophies, body parts and currency moved to Other."),
                L("维护、访客、VIP 三张钥匙卡独立成页。", "The maintenance, guest and VIP key cards have their own tab."),
                L("移除应急背包（351）与 Holoville 通知 A~D 四条记录，现存 364 条。", "Removed the grab and go bag (351) and the four Holoville notice rows, leaving 364 records."));
            AddEntry(panel, "v4", "2026-11-30", false,
                L("设置页背景图片只显示文件名，不再显示完整路径。", "The settings page shows only the background file name instead of the full path."),
                L("文件仍保留在原位置，清除与重新选择逻辑不变。", "The file stays where it is and the clear / reselect behaviour is unchanged."));
            AddEntry(panel, "v3", "2026-11-30", false,
                L("剪报、笔记、教派标志、小说统一归入书页分栏，书页栏现收录全部印刷类物品。", "Newspaper cutouts, notes, cult signs and novels now share the page tab, which holds every printed item."),
                L("书页分栏条目增加，搜索仍在当前分栏内生效。", "The page tab grew; the search still stays inside the active tab."),
                L("本次更新同时补录 v2 与 v1 的完整更新日志。", "This release also fills in the full v2 and v1 changelog entries."));
            AddEntry(panel, "v2", "2026-11-30", false,
                L("版本概览：八分栏物品查看、公告滚动条、精简设置、更新日志与版本化打包。", "Release overview: eight way item browsing, the announcement marquee, a trimmed settings page, the changelog and versioned packaging."),
                L("物品按“物品 / 服饰 / 食物 / 药品 / 护甲 / 蓝图 / 书页 / 神器碎片”八栏展示，胶囊显示各栏条数，搜索只在当前分栏内生效。", "Items are split into eight tabs (items, clothing, food, medicine, armor, blueprints, pages, artifact pieces) with per tab counts, and the search stays inside the active tab."),
                L("服饰、食物、药品、护甲按 ID 清单归类，蓝图、书页、神器碎片按名称识别，文件与邮件归入书页。", "Clothing, food, medicine and armor come from id lists; blueprints, pages and artifact pieces are recognised by name; documents and mails join the page tab."),
                L("排除原木与木板系列材料 8 条，收录 369 条记录，ID / 中文 / 英文三栏按 ID 升序居中显示。", "Eight log and plank rows are excluded, leaving 369 records shown in three centred columns ordered by ID."),
                L("搜索框上方为 Element UI 风格公告条，循环滚动显示 spawnitem 控制台命令提示。", "An Element UI style announcement bar above the search box scrolls the spawnitem console hint."),
                L("侧栏固定展开且无收起按钮；设置只保留语言、背景、托盘、更新日志与关于。", "The sidebar stays expanded with no collapse button; settings keep language, background, tray, changelog and about only."),
                L("每次更新递增版本号并输出独立命名的源码包，窗口标题、关于与日志共用同一版本号。", "Every update increments the version and ships its own named package; window title, about and changelog share one version."));
            AddEntry(panel, "v1", "2026-11-30", false,
                L("新增“物品 / 蓝图 / 书页 / 神器碎片”四个分栏，按名称归类并显示各栏条数，搜索只在当前分栏内生效。", "Added four tabs (items, blueprints, pages, artifact pieces) grouped by name with per tab counts; the search stays inside the active tab."),
                L("搜索框上方新增公告滚动条，循环显示控制台添加物品命令提示。", "Added a scrolling announcement bar above the search box with the console add item command."),
                L("软件图标改用随包图标，窗口、任务栏、标题栏与 EXE 图标保持一致；侧边栏改用书本图标。", "The bundled icon is used for the window, taskbar, title bar and executable; the sidebar uses a book icon."),
                L("修复设置页下拉条：滚动条保持可见，滚轮、拖动滑块和触摸滑动均可滚动。", "Fixed the settings scroll bar: it stays visible and responds to the wheel, thumb dragging and touch."),
                L("移除设置页的“网络与代理”分类及其全部功能，移除“存储空间”卡片。", "Removed the Network and proxy section with all of its controls, and the Storage card."),
                L("移除侧边栏收起按钮，窗口变窄时侧栏也不再自动收起。", "Removed the sidebar collapse button; the pane no longer collapses when the window narrows."),
                L("启动页改为物品列表，导航使用文本列表图标。", "The start page became the item list, with a text-list icon in the sidebar."),
                L("新增物品 ID / 中文 / 英文 三栏表格，按 ID 升序整理，并支持表头分栏与行分隔。", "Added a three column item table (ID / Chinese / English) sorted by ID with split column headers."),
                L("搜索框置于页面顶部，沿用翻译工具箱的搜索框与圆角卡片样式，其余内容统一放在同一个大圆角框内。", "The search box sits at the top in the translation toolbox style; everything else shares one large rounded card."),
                L("文字统一居中，表头、单元格与计数行一致。", "All text is centred consistently across headers, cells and the counter row."),
                L("软件名称、窗口标题、托盘提示与关于信息统一为“物品查看器”。", "The software name, window title, tray tooltip and about information read Item Viewer."));
            AddEntry(panel, "v1 · 早期界面", "2026-11-12", false,
                L("接入 Fluent 深色控件资源、MiSans 字体与侧栏选中动画。", "Adopted the Fluent dark control resources, the MiSans font and the sidebar selection animation."),
                L("保留启动与设置两个导航入口。", "Kept the Start and Settings navigation entries."));
            scroll.Content = panel;
            grid.Children.Add(scroll);
            dialog.Content = grid;
            return dialog;
        }

        public static FluentWindow CreateAbout(Window owner, string uiLanguage)
        {
            // Reuse the changelog's exact FluentWindow, TitleBar, ScrollViewer and card composition.
            var dialog = Create(owner, uiLanguage);
            dialog.Title = L("关于物品查看器", "About Item Viewer");
            var grid = (Grid)dialog.Content;
            ((TitleBar)grid.Children[0]).Title = dialog.Title;
            var scroll = (ScrollViewer)grid.Children[1];
            var panel = (StackPanel)scroll.Content;
            panel.Children.Clear();
            var intro = Text(L("查看物品查看器的版本、数据来源与界面说明。", "Version, data source and interface notes."), true);
            intro.Margin = new Thickness(0, 0, 0, 16);
            panel.Children.Add(intro);
            AddAuthorCard(panel);
            AddCard(panel, L("版权归属", "Copyright"), L("归属作者所有", "All rights reserved by the author"), true, SymbolRegular.Shield24,
                L("本作归属 " + AuthorName + "，最终解释权归作者所有。", "This work belongs to " + AuthorName + "; the author holds the final right of interpretation."),
                L("任何人不得随意修改、转发或魔改本作及其衍生版本。", "No one may modify, redistribute or rework this work or its derivatives without permission."),
                L("转载、引用或二次分发请先征得作者同意，并保留作者署名与来源。", "Quoting or redistributing requires the author's consent, with the author credit and source kept."),
                L("作者主页：哔哩哔哩 " + BilibiliUrl, "Author page: Bilibili " + BilibiliUrl));
            AddCard(panel, AppVersion.Label(language), L("项目概况", "Overview"), false, SymbolRegular.Info24,
                L("独立物品查看器，界面使用 Fluent 深色风格。", "An independent item viewer with a Fluent dark interface."),
                L("侧边栏包含物品列表与设置。", "The sidebar contains the item list and settings."),
                L("物品列表提供关键词搜索与三栏对照，不写入任何外部文件。", "The list offers keyword search and three column reference only; no external files are written."));
            AddCard(panel, L("数据来源", "Data source"), L("物品中英对照", "Item names"), false, SymbolRegular.DocumentTable24,
                L("物品 ID、中文、英文来自 SOTFEdit 物品中英对照三栏表。", "Item ID, Chinese and English names come from the SOTFEdit three column item table."),
                L("物品记录随程序内置并按 ID 升序显示，原木与木板系列材料已排除。", "Item records are embedded and shown in ascending ID order; log and plank materials are excluded."),
                L("数据文件位于源码 assets/items.csv，可按同一格式替换或扩充。", "The data file is assets/items.csv in the source; replace or extend it in the same format."));
            AddCard(panel, L("界面来源与许可", "Interface and licenses"), L("控件与字体", "Controls and fonts"), false, SymbolRegular.Document24,
                L("使用 WPF-UI 4.3.0 控件、Fluent 图标与侧栏选中动画。", "Uses WPF-UI 4.3.0 controls, Fluent icons and the sidebar selection animation."),
                L("WPF-UI 遵循 MIT 许可；MiSans 字体版权归北京小米移动软件有限公司所有。", "WPF-UI follows the MIT license; the MiSans font is copyright Beijing Xiaomi Mobile Software Co., Ltd."),
                L("运行需要 Windows .NET Framework 4.8。", "Requires Windows .NET Framework 4.8."));
            return dialog;
        }

        public static void Show(Window owner, string uiLanguage) { Create(owner, uiLanguage).ShowDialog(); }
        public static void ShowAbout(Window owner, string uiLanguage) { CreateAbout(owner, uiLanguage).ShowDialog(); }
    }
}
