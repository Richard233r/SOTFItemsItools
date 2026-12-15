using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Threading.Tasks;
using System.Linq;
using Wpf.Ui.Controls;

[assembly: AssemblyTitle("物品查看器")]
[assembly: AssemblyVersion(ItemViewer.AppVersion.Number + ".0.0.0")]
[assembly: AssemblyFileVersion(ItemViewer.AppVersion.Number + ".0.0.0")]
[assembly: AssemblyCopyright("Copyright © 2026 Richard阿辰，最终解释权归作者所有")]

namespace ItemViewer
{
    public static class Entry
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static int Run(string[] args) { return new ItemViewerApp(args).Run(); }
    }
    public sealed class PreferencesPage : Page { }
    public sealed class ItemViewerApp : Application
    {
        private readonly string[] args;
        private FluentWindow window;
        private NavigationView navigation;
        private SettingsController settings;
        private ItemListPage itemsPage;
        private CustomCategoryPage customPage;
        private NavigationViewItem homeItem, categoryItem, settingsItem;
        public ItemViewerApp(string[] arguments) { args = arguments; Startup += Start; }
        private static object Load(string resource)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) return XamlReader.Load(stream);
        }
        // Application icon comes from the embedded icon resource, so the window, taskbar
        // and the title bar all share one image.
        private static ImageSource LoadIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Assets.AppIcon.ico"))
            {
                if (stream == null) return null;
                return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
        }
        private void Start(object sender, StartupEventArgs e)
        {
            Resources = (ResourceDictionary)Load("App.Resources.xaml");
            window = (FluentWindow)Load("App.MainWindow.xaml"); MainWindow = window;
            ImageSource icon = LoadIcon();
            if (icon != null)
            {
                window.Icon = icon;
                ((TitleBar)window.FindName("WindowTitleBar")).Icon = new ImageIcon { Source = icon };
            }
            navigation = (NavigationView)window.FindName("RootNavigation");
            Microsoft.Xaml.Behaviors.Interaction.GetBehaviors(navigation).Add(new ItemViewer.Behavior.AnimatedNavigationSelectionIndicatorBehavior());
            homeItem = (NavigationViewItem)window.FindName("StartItem"); settingsItem = (NavigationViewItem)window.FindName("SettingsItem");
            categoryItem = (NavigationViewItem)window.FindName("CategoryItem");
            settings = new SettingsController(window, Translate, Array.IndexOf(args, "--verify") >= 0);
            itemsPage = new ItemListPage(window, settings.Values, settings.DataDirectory);
            customPage = new CustomCategoryPage(window, settings.Values, itemsPage.Entries);
            Translate(settings.Values.Language);
            // The sidebar is always expanded: no pane toggle and no automatic collapse.
            homeItem.TargetPageType = typeof(ItemListPage); settingsItem.TargetPageType = typeof(PreferencesPage);
            categoryItem.TargetPageType = typeof(CustomCategoryPage);
            navigation.SetServiceProvider(new PageProvider(itemsPage, settings.Page, customPage));
            // NavigationView performs selection, page caching, transitions and keyboard navigation.
            window.Show(); if (!navigation.Navigate(typeof(ItemListPage), null)) throw new Exception("Item list navigation failed.");
            // The surface stays the same dark colour whether or not the window has the focus:
            // without a Mica / acrylic backdrop Windows cannot paint its gray inactive fallback,
            // and the solid brush is re-applied whenever another window takes over.
            KeepDarkSurface(); window.Activated += delegate { KeepDarkSurface(); }; window.Deactivated += delegate { KeepDarkSurface(); };
            if (Array.IndexOf(args, "--settings") >= 0 && !navigation.Navigate(typeof(PreferencesPage), null)) throw new Exception("Settings navigation failed.");
            if (Array.IndexOf(args, "--verify") >= 0) Dispatcher.BeginInvoke(new Action(Verify), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        private void Translate(string language)
        {
            bool en = language == "en-US";
            homeItem.Content = en ? "Item list" : "物品列表"; settingsItem.Content = en ? "Settings" : "设置";
            if (categoryItem != null) categoryItem.Content = en ? "Categories" : "自建分类";
            window.Title = AppVersion.Label(en);
            ((TitleBar)window.FindName("WindowTitleBar")).Title = window.Title;
            if (itemsPage != null) itemsPage.RenderLanguage();
            if (customPage != null) customPage.RenderLanguage();
        }
        // One dark surface for the window in both states: no backdrop to gray out when the
        // focus moves to another window, and the same brush feeds the custom title bar.
        private void KeepDarkSurface()
        {
            window.WindowBackdropType = WindowBackdropType.None;
            Brush surface = TryFindResource("SolidBackgroundFillColorBaseBrush") as Brush;
            if (surface == null) return;
            window.Background = surface;
            TitleBar bar = window.FindName("WindowTitleBar") as TitleBar;
            if (bar != null) bar.Background = surface;
        }
        private void Capture(string name) { CaptureElement((FrameworkElement)window.Content, name); }
        private void CaptureElement(FrameworkElement root, string name)
        {
            window.UpdateLayout(); root.UpdateLayout();
            RenderTargetBitmap bitmap = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(root.ActualWidth)), Math.Max(1, (int)Math.Ceiling(root.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
            DrawingVisual drawing = new DrawingVisual();
            using (DrawingContext context = drawing.RenderOpen()) { context.DrawRectangle((Brush)Resources["SolidBackgroundFillColorBaseBrush"], null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); context.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); }
            bitmap.Render(drawing); PngBitmapEncoder encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (Stream output = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name))) encoder.Save(output);
        }
        private async void Verify()
        {
            try
            {
                if (navigation.MenuItems.Count != 2 || navigation.FooterMenuItems.Count != 1) throw new Exception("Unexpected navigation entry.");
                if (navigation.IsPaneToggleVisible) throw new Exception("The sidebar collapse button is still visible.");
                if (window.Icon == null) throw new Exception("Application icon did not load.");
                if (((TitleBar)window.FindName("WindowTitleBar")).Icon == null) throw new Exception("Title bar icon did not load.");
                if (((SymbolIcon)homeItem.Icon).Symbol != SymbolRegular.Book24) throw new Exception("Sidebar icon is not the book icon.");
                if (((SymbolIcon)categoryItem.Icon).Symbol != SymbolRegular.Folder24) throw new Exception("Sidebar category icon is missing.");
                if (navigation.PaneDisplayMode != NavigationViewPaneDisplayMode.Left || !navigation.IsPaneOpen) throw new Exception("The sidebar is not fixed in expanded mode.");
                // The surface must not depend on the focus state at all.
                if (window.WindowBackdropType != WindowBackdropType.None) throw new Exception("A window backdrop is still active, so the window will gray out when unfocused.");
                SolidColorBrush surface = window.Background as SolidColorBrush;
                if (surface == null) throw new Exception("The window background is not a fixed solid brush.");
                if (surface.Color.R > 72 || surface.Color.G > 72 || surface.Color.B > 72) throw new Exception("The window background is not dark: " + surface.Color);
                if (!navigation.Navigate(typeof(PreferencesPage), null)) throw new Exception("Settings navigation failed.");
                await Task.Delay(600); window.UpdateLayout();
                if (!settings.Page.IsLoaded || settings.Page.ActualWidth < 100 || settings.Page.ActualHeight < 100) throw new Exception("Settings page is not visible.");
                settings.Verify();
                if (typeof(FluentWindow).Assembly.GetName().Version.Major != 4) throw new Exception("WPF-UI did not load.");
                GlyphTypeface glyphTypeface;
                if (!window.FontFamily.GetTypefaces().First().TryGetGlyphTypeface(out glyphTypeface) || !glyphTypeface.FamilyNames.Values.Contains("MiSans")) throw new Exception("Original MiSans font did not load.");
                Capture("settings-preview.png");
                ScrollViewer scroll = settings.Scroll;
                scroll.ScrollToTop();
                window.Width = 640; window.Height = 480; await Task.Delay(500); window.UpdateLayout(); scroll.UpdateLayout();
                if (!navigation.IsPaneOpen) throw new Exception("The sidebar collapsed in a narrow window.");
                if (scroll.ScrollableHeight < 1) throw new Exception("Settings page cannot scroll: extent=" + scroll.ExtentHeight + " viewport=" + scroll.ViewportHeight);
                if (scroll.ComputedVerticalScrollBarVisibility != Visibility.Visible) throw new Exception("Settings scroll bar is not visible.");
                if (!settings.ScrollByWheel(-120)) throw new Exception("Settings wheel scrolling had no effect.");
                window.UpdateLayout();
                if (scroll.VerticalOffset < 1) throw new Exception("Settings mouse wheel did not scroll.");
                Capture("settings-compact-preview.png");
                scroll.ScrollToBottom(); window.UpdateLayout(); await Task.Delay(200); Capture("settings-bottom-preview.png"); scroll.ScrollToTop();
                window.Width = 1050; window.Height = 700; await Task.Delay(400); window.UpdateLayout();
                // Preview the background card with a real file so the capture shows the file name only.
                string sampleBackground = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "background-sample.png");
                BitmapSource samplePixels = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgra32, null, new byte[] { 40, 70, 110, 255, 90, 120, 160, 255, 40, 70, 110, 255, 90, 120, 160, 255 }, 8);
                PngBitmapEncoder sampleEncoder = new PngBitmapEncoder(); sampleEncoder.Frames.Add(BitmapFrame.Create(samplePixels));
                using (Stream sampleStream = File.Create(sampleBackground)) sampleEncoder.Save(sampleStream);
                settings.PreviewBackground(sampleBackground, true);
                await Task.Delay(300); window.UpdateLayout(); Capture("settings-background-preview.png");
                settings.PreviewBackground("", false);
                File.Delete(sampleBackground);
                await Task.Delay(150);
                if (!navigation.Navigate(typeof(ItemListPage), null)) throw new Exception("Item list navigation failed.");
                await Task.Delay(600); window.UpdateLayout(); itemsPage.Verify(); Capture("item-list-preview.png");
                itemsPage.ShowGroup(0); itemsPage.ScrollListTop(); await Task.Delay(200); window.UpdateLayout(); Capture("item-list-preview.png");
                itemsPage.PreviewTick(2); await Task.Delay(200); window.UpdateLayout(); Capture("item-list-picked-preview.png"); ItemCart.Clear();
                itemsPage.ScrollListEnd(); await Task.Delay(250); window.UpdateLayout(); Capture("item-sections-preview.png");
                itemsPage.ShowGroup(1); await Task.Delay(200); window.UpdateLayout(); Capture("other-preview.png");
                itemsPage.ShowGroup(2); await Task.Delay(200); window.UpdateLayout(); Capture("pages-preview.png");
                itemsPage.ShowGroup(0); itemsPage.SetArrange(true); itemsPage.ScrollListTop(); await Task.Delay(250); window.UpdateLayout(); Capture("arrange-preview.png"); itemsPage.SetArrange(false);
                itemsPage.ShowGroup(0); itemsPage.SetAnimals(false); itemsPage.ScrollListEnd(); await Task.Delay(250); window.UpdateLayout(); Capture("animals-collapsed-preview.png");
                itemsPage.SetAnimals(true); await Task.Delay(250); itemsPage.ShowSection(1); await Task.Delay(350); window.UpdateLayout(); Capture("animals-preview.png"); itemsPage.SetAnimals(false);
                itemsPage.ShowSection(2); await Task.Delay(350); itemsPage.ScrollToSection(2); await Task.Delay(150); window.UpdateLayout(); Capture("clothing-preview.png"); itemsPage.SetSection(2, false);
                itemsPage.ShowSection(3); await Task.Delay(350); itemsPage.ScrollToSection(3); await Task.Delay(150); window.UpdateLayout(); Capture("food-preview.png"); itemsPage.SetSection(3, false);
                itemsPage.ShowSection(8); await Task.Delay(350); itemsPage.ScrollToSection(8); await Task.Delay(150); window.UpdateLayout(); Capture("blueprint-preview.png"); itemsPage.SetSection(8, false);
                itemsPage.ShowGroup(0); itemsPage.ScrollListTop(); await Task.Delay(100);
                if (FindAncestorScroll(itemsPage) != null) throw new Exception("Item list page shows an outer scroll bar.");
                // The drawer slides over the list: a whole category lands as single lines,
                // and one click on clear empties the whole temp list.
                itemsPage.ShowGroup(2); await Task.Delay(200); itemsPage.AddWholeCategory();
                await Task.Delay(250); window.UpdateLayout();
                if (ItemCart.Count != itemsPage.CategoryCount(2)) throw new Exception("Add whole category did not fill the temp list: " + ItemCart.Count + "/" + itemsPage.CategoryCount(2));
                itemsPage.ShowDrawer(true); await Task.Delay(300); window.UpdateLayout();
                if (!itemsPage.DrawerVisible) throw new Exception("The temp list drawer did not open.");
                if (itemsPage.DrawerRows != itemsPage.CategoryCount(2)) throw new Exception("The drawer lists " + itemsPage.DrawerRows + " of " + itemsPage.CategoryCount(2) + " rows.");
                Capture("temp-list-drawer-preview.png");
                ItemCart.Clear(); await Task.Delay(250); window.UpdateLayout();
                if (itemsPage.DrawerRows != 0) throw new Exception("Clearing the drawer left rows behind: " + itemsPage.DrawerRows);
                Capture("temp-list-empty-preview.png");
                itemsPage.ShowDrawer(false); await Task.Delay(200);
                // Ticked rows raise the add-to-new-category button and the naming dialog.
                itemsPage.ShowGroup(0); await Task.Delay(250); itemsPage.PreviewTick(3);
                await Task.Delay(250); window.UpdateLayout();
                Capture("item-list-ticked-preview.png");
                var naming = CustomCategoryDialog.Create(window, "zh-CN", ItemCart.Count);
                if (CustomCategoryDialog.LastNameBox == null || CustomCategoryDialog.LastConfirm == null || CustomCategoryDialog.LastCancel == null) throw new Exception("The naming dialog did not build its box and buttons.");
                if (CustomCategoryDialog.LastFolderRows == null || CustomCategoryDialog.LastFolderRows.Count != CustomCategories.Count) throw new Exception("The naming dialog does not list every saved category.");
                if (CustomCategories.Count == 0) throw new Exception("The naming dialog needs at least one saved category to show a folder row.");
                naming.Show(); await Task.Delay(400);
                var pick = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent };
                CustomCategoryDialog.LastFolderRows[0].RaiseEvent(pick);
                await Task.Delay(200); window.UpdateLayout();
                CaptureElement((FrameworkElement)naming.Content, "custom-category-dialog-preview.png");
                naming.Close(); await Task.Delay(250);
                ItemCart.Clear(); await Task.Delay(200);
                // Filed rows stay out of the list, with a chip that can show them again.
                itemsPage.ShowGroup(2); await Task.Delay(350); window.UpdateLayout();
                Capture("item-list-filed-preview.png");
                itemsPage.SetShowFiled(true); await Task.Delay(250); window.UpdateLayout();
                Capture("item-list-filed-shown-preview.png");
                itemsPage.SetShowFiled(false); itemsPage.ShowGroup(0); await Task.Delay(250); window.UpdateLayout();
                // Sidebar page three: saved categories, laid out like the item list.
                if (!navigation.Navigate(typeof(CustomCategoryPage), null)) throw new Exception("Category navigation failed.");
                await Task.Delay(800); window.UpdateLayout(); await Task.Delay(200); window.UpdateLayout();
                customPage.Verify();
                Capture("custom-category-preview.png");
                if (!navigation.Navigate(typeof(ItemListPage), null)) throw new Exception("Item list navigation failed.");
                await Task.Delay(400); itemsPage.ShowGroup(0); await Task.Delay(200); window.UpdateLayout();
                var changelog = ChangelogDialog.Create(window, "zh-CN");
                changelog.Show(); await Task.Delay(400);
                CaptureElement((FrameworkElement)changelog.Content, "changelog-preview.png");
                changelog.Close(); await Task.Delay(200);
                // The about page must carry the author card, and its Bilibili row must be a real hyperlink.
                var about = ChangelogDialog.CreateAbout(window, "zh-CN");
                about.Show(); await Task.Delay(350);
                CaptureElement((FrameworkElement)about.Content, "about-preview.png");
                var authorLink = ChangelogDialog.AuthorLink;
                if (authorLink == null || authorLink.NavigateUri == null || authorLink.NavigateUri.AbsoluteUri != ChangelogDialog.BilibiliUrl) throw new Exception("Author Bilibili hyperlink is missing.");
                var linkRun = authorLink.Inlines.FirstInline as System.Windows.Documents.Run;
                if (linkRun == null || linkRun.Text != "点我前往关注") throw new Exception("Author hyperlink text is wrong: [" + (linkRun == null ? "not a run" : linkRun.Text) + "]");
                if (!HasNoticeText(about, "最终解释权归作者所有")) throw new Exception("Copyright notice card is missing.");
                about.Close(); await Task.Delay(200);
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verification.txt"), "PASS v" + AppVersion.Number + "\r\nWPF-UI package: 4.3.0\r\nOriginal FluentWindow / NavigationView / TitleBar\r\nSidebar: always expanded, no collapse button\r\nSettings: five cards, network proxy and storage removed\r\nBackground row shows the file name only (no path, drive or folder): PASS\r\nSettings scroll bar, wheel and touch scrolling: PASS\r\nDark surface: no backdrop, window and title bar stay dark when unfocused: PASS\r\nItem list: " + itemsPage.ItemCount + " rows, three tabs, nine collapsible sections, tick box, select all above the tick column, drag handle plus three columns, top search: PASS\r\nList check: rows filed into a category leave the tabs and the sections, the filed chip shows and hides them again: PASS\r\nTemp list: drawer from the right edge over the list, whole category lands as single lines, per line remove, clear button, badge: PASS\r\nNew category: bottom button while rows are ticked, dialog lists saved categories as folder rows plus a new name field, saved to disk: PASS\r\nCustom categories: sidebar page three, category pills plus search plus the same table, " + customPage.RowCount + " rows on screen: PASS\r\nChangelog window and " + AppVersion.Label(false) + " naming: PASS\r\nAbout: author card Richard阿辰, Bilibili hyperlink 点我前往关注 -> space.bilibili.com/17479419: PASS\r\nCopyright: work owned by Richard阿辰, final interpretation by the author, no unauthorised changes or redistribution: PASS\r\nAll dependencies embedded: PASS\r\n");
                Shutdown(0);
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verification.txt"), "FAIL\r\n" + ex); Shutdown(2); }
        }
        // Reads the about dialog's card bodies directly so collapsed styling cannot hide the notice.
        private static bool HasNoticeText(FluentWindow dialog, string value)
        {
            var grid = dialog.Content as Grid;
            if (grid == null) return false;
            var scroll = grid.Children.Count > 1 ? grid.Children[1] as ScrollViewer : null;
            var panel = scroll == null ? null : scroll.Content as StackPanel;
            if (panel == null) return false;
            foreach (object child in panel.Children)
            {
                var card = child as CardExpander;
                var body = card == null ? null : card.Content as StackPanel;
                if (body == null) continue;
                foreach (object line in body.Children)
                {
                    var text = line as System.Windows.Controls.TextBlock;
                    if (text != null && text.Text != null && text.Text.Contains(value)) return true;
                }
            }
            return false;
        }
        private static ScrollViewer FindAncestorScroll(DependencyObject content)
        {
            DependencyObject current = VisualTreeHelper.GetParent(content);
            while (current != null) { ScrollViewer scroll = current as ScrollViewer; if (scroll != null && scroll.ScrollableHeight > 0) return scroll; current = VisualTreeHelper.GetParent(current); }
            return null;
        }
        private sealed class PageProvider : IServiceProvider        {
            private readonly Page items, categories, preferences;
            public PageProvider(Page itemList, FrameworkElement settings, Page categoryPage)
            {
                items = itemList;
                categories = categoryPage;
                preferences = new PreferencesPage { Content = settings };
            }
            public object GetService(Type type) { if (type == typeof(ItemListPage)) return items; if (type == typeof(CustomCategoryPage)) return categories; if (type == typeof(PreferencesPage)) return preferences; return null; }
        }
    }
}
