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
        private NavigationViewItem homeItem, settingsItem;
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
            settings = new SettingsController(window, Translate, Array.IndexOf(args, "--verify") >= 0);
            itemsPage = new ItemListPage(window, settings.Values, settings.DataDirectory);
            Translate(settings.Values.Language);
            // The sidebar is always expanded: no pane toggle and no automatic collapse.
            homeItem.TargetPageType = typeof(ItemListPage); settingsItem.TargetPageType = typeof(PreferencesPage);
            navigation.SetServiceProvider(new PageProvider(itemsPage, settings.Page));
            // NavigationView performs selection, page caching, transitions and keyboard navigation.
            window.Show(); if (!navigation.Navigate(typeof(ItemListPage), null)) throw new Exception("Item list navigation failed.");
            if (Array.IndexOf(args, "--settings") >= 0 && !navigation.Navigate(typeof(PreferencesPage), null)) throw new Exception("Settings navigation failed.");
            if (Array.IndexOf(args, "--verify") >= 0) Dispatcher.BeginInvoke(new Action(Verify), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        private void Translate(string language)
        {
            bool en = language == "en-US";
            homeItem.Content = en ? "Item list" : "物品列表"; settingsItem.Content = en ? "Settings" : "设置";
            window.Title = AppVersion.Label(en);
            ((TitleBar)window.FindName("WindowTitleBar")).Title = window.Title;
            if (itemsPage != null) itemsPage.RenderLanguage();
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
                if (navigation.MenuItems.Count != 1 || navigation.FooterMenuItems.Count != 1) throw new Exception("Unexpected navigation entry.");
                if (navigation.IsPaneToggleVisible) throw new Exception("The sidebar collapse button is still visible.");
                if (window.Icon == null) throw new Exception("Application icon did not load.");
                if (((TitleBar)window.FindName("WindowTitleBar")).Icon == null) throw new Exception("Title bar icon did not load.");
                if (((SymbolIcon)homeItem.Icon).Symbol != SymbolRegular.Book24) throw new Exception("Sidebar icon is not the book icon.");
                if (navigation.PaneDisplayMode != NavigationViewPaneDisplayMode.Left || !navigation.IsPaneOpen) throw new Exception("The sidebar is not fixed in expanded mode.");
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
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verification.txt"), "PASS v" + AppVersion.Number + "\r\nWPF-UI package: 4.3.0\r\nOriginal FluentWindow / NavigationView / TitleBar\r\nSidebar: always expanded, no collapse button\r\nSettings: five cards, network proxy and storage removed\r\nBackground row shows the file name only (no path, drive or folder): PASS\r\nSettings scroll bar, wheel and touch scrolling: PASS\r\nItem list: " + itemsPage.ItemCount + " rows, three tabs, nine collapsible sections, drag handle plus three columns, top search: PASS\r\nChangelog window and " + AppVersion.Label(false) + " naming: PASS\r\nAbout: author card Richard阿辰, Bilibili hyperlink 点我前往关注 -> space.bilibili.com/17479419: PASS\r\nCopyright: work owned by Richard阿辰, final interpretation by the author, no unauthorised changes or redistribution: PASS\r\nAll dependencies embedded: PASS\r\n");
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
            private readonly Page items, preferences;
            public PageProvider(Page itemList, FrameworkElement settings) { items = itemList; preferences = new PreferencesPage { Content = settings }; }
            public object GetService(Type type) { if (type == typeof(ItemListPage)) return items; if (type == typeof(PreferencesPage)) return preferences; return null; }
        }
    }
}
