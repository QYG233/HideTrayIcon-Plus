using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using WpfApplication = System.Windows.Application;
using WinForms = System.Windows.Forms;

namespace HideTrayIconPlus
{
    public sealed class ShellWindow : Window
    {
        private readonly SettingsStore store;
        private readonly AppSettings settings;
        private readonly TrayManager manager;
        private readonly bool launchInBackground;
        private readonly DispatcherTimer backgroundTimer;
        private readonly DispatcherTimer refreshTimer;
        private readonly WinForms.NotifyIcon trayIcon;
        private readonly System.Drawing.Icon appIcon;
        private readonly List<TrayRow> rows = new List<TrayRow>();
        private List<TrayItem> items = new List<TrayItem>();
        private Grid pageHost;
        private TextBox searchBox;
        private ItemsControl iconList;
        private TextBlock activeCount;
        private TextBlock hiddenCount;
        private TextBlock selectionText;
        private TextBlock statusText;
        private TextBlock hotkeyText;
        private Button manageNav;
        private Button automationNav;
        private Button aboutNav;
        private CheckBox autoStartToggle;
        private CheckBox backgroundToggle;
        private CheckBox stealthToggle;
        private bool allowExit;
        private bool hotkeyRegistered;
        private bool refreshing;
        private bool firstStealthNotice = true;
        private readonly uint taskbarCreatedMessage;
        private int applyingHidden;

        private const int WM_SETTINGCHANGE = 0x001A;
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);
        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        public ShellWindow(SettingsStore settingsStore, AppSettings appSettings, bool background)
        {
            store = settingsStore;
            settings = appSettings;
            manager = new TrayManager(store);
            launchInBackground = background;
            taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");
            settings.AutoStart = AutoStartManager.IsEnabled();

            WpfStyles.LoadTheme();
            Title = "HideTrayIcon Plus";
            Width = 1160;
            Height = 780;
            MinWidth = 980;
            MinHeight = 660;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            AllowsTransparency = false;
            Background = System.Windows.Media.Brushes.Transparent;
            FontFamily = WpfStyles.Font;
            Foreground = WpfStyles.Text;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6),
                NonClientFrameEdges = NonClientFrameEdges.None,
                UseAeroCaptionButtons = false
            });

            appIcon = CreateAppIcon();
            Icon = Imaging.CreateBitmapSourceFromHIcon(appIcon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
            BuildShell();
            trayIcon = new WinForms.NotifyIcon
            {
                Icon = appIcon,
                Text = "HideTrayIcon Plus — " + HotkeyToString(),
                Visible = !settings.StealthMode,
                ContextMenuStrip = BuildTrayMenu()
            };
            trayIcon.DoubleClick += delegate { ShowMain(); };

            backgroundTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            backgroundTimer.Tick += delegate { ThreadPool.QueueUserWorkItem(_ => SafeApplyHidden()); };
            backgroundTimer.Start();
            refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            refreshTimer.Tick += async delegate { if (IsVisible) await RefreshIcons(false); };
            refreshTimer.Start();
            Loaded += async delegate
            {
                await RefreshIcons(false);
                if (launchInBackground || settings.StartInBackground) HideToBackground(true);
                ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(2200); SafeApplyHidden(); });
            };
            SourceInitialized += delegate
            {
                ApplyNativeWindowEffects();
                RegisterAppHotkey();
            };
        }

        private void BuildShell()
        {
            Grid root = new Grid { Background = System.Windows.Media.Brushes.Transparent };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Content = root;
            root.Children.Add(BuildTitleBar());

            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(212) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(body, 1);
            root.Children.Add(body);
            body.Children.Add(BuildSidebar());
            pageHost = new Grid { Background = Translucent(WpfStyles.ContentColor, 0.84) };
            Grid.SetColumn(pageHost, 1);
            body.Children.Add(pageHost);
            ShowPage(BuildManagementPage(), manageNav);
        }

        private FrameworkElement BuildTitleBar()
        {
            Grid title = new Grid { Background = Translucent(WpfStyles.SidebarColor, 0.78), Height = 48 };
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            title.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) { if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal; else WindowState = WindowState.Maximized; }
                else DragMove();
            };
            StackPanel product = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Controls.Image icon = new System.Windows.Controls.Image { Source = Icon, Width = 18, Height = 18, Margin = new Thickness(0, 0, 10, 0) };
            product.Children.Add(icon);
            product.Children.Add(new TextBlock { Text = "HideTrayIcon Plus", FontSize = 12, Foreground = WpfStyles.Text, VerticalAlignment = VerticalAlignment.Center });
            title.Children.Add(product);
            StackPanel captions = new StackPanel { Orientation = Orientation.Horizontal };
            Grid.SetColumn(captions, 1);
            Button minimize = CaptionButton("\uE921", false);
            minimize.Click += delegate { WindowState = WindowState.Minimized; };
            Button maximize = CaptionButton("\uE922", false);
            maximize.Click += delegate { if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal; else WindowState = WindowState.Maximized; };
            Button close = CaptionButton("", true);
            close.Click += delegate { Close(); };
            captions.Children.Add(minimize);
            captions.Children.Add(maximize);
            captions.Children.Add(close);
            title.Children.Add(captions);
            return title;
        }

        private Button CaptionButton(string glyph, bool close)
        {
            Button button = new Button
            {
                Content = glyph,
                Width = 46,
                Height = 48,
                FontFamily = WpfStyles.IconFont,
                FontSize = 10,
                Foreground = WpfStyles.Text,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0)
            };
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "border");
            border.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);
            template.VisualTree = border;
            Trigger hover = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, close ? WpfStyles.Brush(Color.FromRgb(196, 43, 28)) : WpfStyles.Brush(WpfStyles.HoverColor), "border"));
            hover.Setters.Add(new Setter(Button.ForegroundProperty, close ? System.Windows.Media.Brushes.White : WpfStyles.Text));
            template.Triggers.Add(hover);
            button.Template = template;
            return button;
        }

        private FrameworkElement BuildSidebar()
        {
            Border sidebar = new Border { Background = Translucent(WpfStyles.SidebarColor, 0.76) };
            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sidebar.Child = layout;
            TextBlock heading = new TextBlock
            {
                Text = "托盘工具",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = WpfStyles.Text,
                Margin = new Thickness(20, 16, 16, 16)
            };
            layout.Children.Add(heading);
            StackPanel nav = new StackPanel();
            Grid.SetRow(nav, 1);
            manageNav = WpfStyles.NavButton("", "图标管理");
            manageNav.Click += async delegate { ShowPage(BuildManagementPage(), manageNav); await RefreshIcons(false); };
            automationNav = WpfStyles.NavButton("", "自动化与唤回");
            automationNav.Click += delegate { ShowPage(BuildAutomationPage(), automationNav); };
            aboutNav = WpfStyles.NavButton("", "关于");
            aboutNav.Click += delegate { ShowPage(BuildAboutPage(), aboutNav); };
            nav.Children.Add(manageNav);
            nav.Children.Add(automationNav);
            nav.Children.Add(aboutNav);
            layout.Children.Add(nav);

            StackPanel bottom = new StackPanel { Margin = new Thickness(12, 8, 12, 16) };
            Grid.SetRow(bottom, 2);
            hotkeyText = new TextBlock
            {
                Text = HotkeyToString() + " 唤回",
                Foreground = WpfStyles.Muted,
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            };
            bottom.Children.Add(hotkeyText);
            Button hide = WpfStyles.Button("隐藏窗口", false);
            hide.HorizontalAlignment = HorizontalAlignment.Stretch;
            hide.Click += delegate { HideToBackground(); };
            bottom.Children.Add(hide);
            Button exit = WpfStyles.Button("退出", false);
            exit.HorizontalAlignment = HorizontalAlignment.Stretch;
            exit.Margin = new Thickness(0, 8, 0, 0);
            exit.Click += delegate { ExitApplication(); };
            bottom.Children.Add(exit);
            layout.Children.Add(bottom);
            return sidebar;
        }

        private FrameworkElement BuildManagementPage()
        {
            Grid page = new Grid { Margin = new Thickness(28, 22, 28, 16) };
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid heading = new Grid();
            StackPanel titles = new StackPanel();
            titles.Children.Add(new TextBlock { Text = "图标管理", FontSize = 28, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text });
            titles.Children.Add(new TextBlock { Text = "选择要隐藏或显示的托盘图标，隐藏规则会永久保存。", FontSize = 12, Foreground = WpfStyles.Muted, Margin = new Thickness(0, 6, 0, 0) });
            heading.Children.Add(titles);
            StackPanel counts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
            activeCount = CountLabel("—", WpfStyles.AccentColor);
            hiddenCount = CountLabel("—", WpfStyles.MutedColor);
            counts.Children.Add(activeCount);
            counts.Children.Add(hiddenCount);
            heading.Children.Add(counts);
            page.Children.Add(heading);

            WrapPanel commands = new WrapPanel { Margin = new Thickness(0, 22, 0, 12) };
            Grid.SetRow(commands, 1);
            Grid searchGrid = new Grid { Width = 260, Margin = new Thickness(0, 0, 12, 8) };
            searchBox = WpfStyles.SearchBox();
            searchBox.Padding = new Thickness(34, 6, 10, 6);
            searchBox.TextChanged += delegate { RebuildRows(); };
            searchGrid.Children.Add(searchBox);
            TextBlock searchGlyph = new TextBlock { Text = "", FontFamily = WpfStyles.IconFont, Foreground = WpfStyles.Muted, FontSize = 14, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            searchGrid.Children.Add(searchGlyph);
            commands.Children.Add(searchGrid);
            commands.Children.Add(CommandButton("隐藏所选", true, async delegate { await HideItems(SelectedItems()); }));
            commands.Children.Add(CommandButton("显示所选", false, async delegate { await ShowItems(SelectedItems()); }));
            commands.Children.Add(CommandButton("固定显示", false, delegate { SetPromoted(true); }));
            commands.Children.Add(CommandButton("移至溢出区", false, delegate { SetPromoted(false); }));
            commands.Children.Add(CommandButton("全部恢复", false, async delegate { await RestoreAll(); }));
            Button refresh = CommandButton("刷新", false, async delegate { await RefreshIcons(true); });
            refresh.FontFamily = WpfStyles.Font;
            commands.Children.Add(refresh);
            page.Children.Add(commands);

            Grid listHeader = new Grid { Margin = new Thickness(14, 0, 88, 6) };
            listHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            listHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.1, GridUnitType.Star) });
            listHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
            listHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            listHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            AddHeader(listHeader, "", 0);
            AddHeader(listHeader, "名称", 1);
            AddHeader(listHeader, "进程", 2);
            AddHeader(listHeader, "位置", 3);
            AddHeader(listHeader, "状态", 4);
            Grid.SetRow(listHeader, 2);
            page.Children.Add(listHeader);

            Border separator = new Border { Height = 1, Background = WpfStyles.Brush(WpfStyles.BorderColor), Margin = new Thickness(0, 0, 0, 4) };
            Grid.SetRow(separator, 3);
            page.Children.Add(separator);
            ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 2, 4, 0) };
            Grid.SetRow(scroll, 4);
            iconList = new ItemsControl();
            scroll.Content = iconList;
            page.Children.Add(scroll);

            Grid footer = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            Grid.SetRow(footer, 5);
            selectionText = new TextBlock { Text = "未选择图标", Foreground = WpfStyles.Muted, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            statusText = new TextBlock { Text = "就绪", Foreground = WpfStyles.Muted, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis };
            footer.Children.Add(selectionText);
            footer.Children.Add(statusText);
            page.Children.Add(footer);
            return page;
        }

        private FrameworkElement BuildAutomationPage()
        {
            ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel page = new StackPanel { Margin = new Thickness(34, 26, 34, 24), MaxWidth = 880 };
            page.Children.Add(new TextBlock { Text = "自动化与唤回", FontSize = 28, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text });
            page.Children.Add(new TextBlock { Text = "让工具安静地在后台工作，同时始终保留找回它的方式。", FontSize = 12, Foreground = WpfStyles.Muted, Margin = new Thickness(0, 6, 0, 24) });

            autoStartToggle = WpfStyles.Toggle("", settings.AutoStart);
            autoStartToggle.Click += delegate { SaveAutoStart(); };
            page.Children.Add(SettingCard("", "开机自动启动", "登录当前 Windows 用户后，在后台应用已保存的隐藏规则。", autoStartToggle));
            backgroundToggle = WpfStyles.Toggle("", settings.StartInBackground);
            backgroundToggle.Click += delegate { settings.StartInBackground = backgroundToggle.IsChecked == true; SaveSettings(); };
            page.Children.Add(SettingCard("", "启动时最小化", "启动后不打开主窗口；关闭主窗口也会继续留在后台。", backgroundToggle));
            stealthToggle = WpfStyles.Toggle("", settings.StealthMode);
            stealthToggle.Click += delegate { SaveStealth(); };
            page.Children.Add(SettingCard("", "隐藏自身托盘图标", "开启隐身模式后，使用全局热键或桌面快捷方式唤回主窗口。", stealthToggle));

            Button hotkeyButton = WpfStyles.Button(HotkeyToString() + "   更改", false);
            hotkeyButton.Click += delegate { ChangeHotkey(hotkeyButton); };
            page.Children.Add(SettingCard("", "全局唤回热键", "窗口和自身托盘图标都隐藏时，热键仍然有效。", hotkeyButton));
            Button shortcut = WpfStyles.Button("创建快捷方式", false);
            shortcut.Click += delegate { CreateShortcut(); };
            page.Children.Add(SettingCard("", "桌面唤回入口", "创建一个带 --show 参数的快捷方式；重复启动不会开启多个实例。", shortcut));
            Button folder = WpfStyles.Button("打开数据文件夹", false);
            folder.Click += delegate { Process.Start("explorer.exe", store.DataDirectory); };
            page.Children.Add(SettingCard("", "设置与日志", "隐藏规则、热键和运行日志均保存在当前用户的本地应用目录。", folder));
            scroll.Content = page;
            return scroll;
        }

        private FrameworkElement BuildAboutPage()
        {
            StackPanel page = new StackPanel { Margin = new Thickness(34, 26, 34, 24), MaxWidth = 850 };
            page.Children.Add(new TextBlock { Text = "关于 HideTrayIcon Plus", FontSize = 28, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text });
            page.Children.Add(new TextBlock { Text = "基于 LCiZY/HideTrayIcon 的思路，为 Windows 11 重新实现。", FontSize = 12, Foreground = WpfStyles.Muted, Margin = new Thickness(0, 6, 0, 24) });
            page.Children.Add(InfoCard("专为 Windows 11 重写", "原项目的 ToolbarWindow32 机制在当前系统上已失效。本版本使用 NotifyIconSettings、图标 GUID／UID 和 NIS_HIDDEN 直接保持隐藏状态，不删除图标，避免反复重建造成闪烁。"));
            page.Children.Add(InfoCard("安全中心可直接恢复", "隐藏 Windows 安全中心只会修改通知图标的可见状态，不会关闭 Microsoft Defender；只有图标已经缺失时才会重启托盘进程。"));
            page.Children.Add(InfoCard("本机验证", "已通过设置持久化、开机启动、快捷方式、安全中心隐藏与恢复、普通托盘应用隐藏与恢复等 14 项核心测试。普通应用若不响应系统重建消息，需要重启该应用后恢复图标。"));
            return page;
        }

        private FrameworkElement SettingCard(string glyph, string title, string description, FrameworkElement action)
        {
            Border card = Card();
            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            card.Child = grid;
            TextBlock icon = new TextBlock { Text = glyph, FontFamily = WpfStyles.IconFont, FontSize = 20, Foreground = WpfStyles.Muted, VerticalAlignment = VerticalAlignment.Center };
            grid.Children.Add(icon);
            StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text });
            text.Children.Add(new TextBlock { Text = description, FontSize = 11, Foreground = WpfStyles.Muted, Margin = new Thickness(0, 4, 16, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);
            action.VerticalAlignment = VerticalAlignment.Center;
            action.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(action, 2);
            grid.Children.Add(action);
            return card;
        }

        private FrameworkElement InfoCard(string title, string text)
        {
            Border card = Card();
            StackPanel panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text });
            panel.Children.Add(new TextBlock { Text = text, FontSize = 12, LineHeight = 22, Foreground = WpfStyles.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
            card.Child = panel;
            return card;
        }

        private static Border Card()
        {
            return new Border
            {
                Background = WpfStyles.Brush(WpfStyles.CardColor),
                BorderBrush = WpfStyles.Brush(WpfStyles.BorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(18, 16, 18, 16),
                Margin = new Thickness(0, 0, 0, 10)
            };
        }

        private TextBlock CountLabel(string text, Color color)
        {
            return new TextBlock { Text = text, Foreground = WpfStyles.Brush(color), FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(16, 4, 0, 0) };
        }

        private Button CommandButton(string text, bool primary, Action action)
        {
            Button button = WpfStyles.Button(text, primary);
            button.Margin = new Thickness(0, 0, 8, 8);
            button.Click += delegate { action(); };
            return button;
        }

        private static void AddHeader(Grid grid, string text, int column)
        {
            TextBlock label = new TextBlock { Text = text, Foreground = WpfStyles.Muted, FontSize = 11 };
            Grid.SetColumn(label, column);
            grid.Children.Add(label);
        }

        private async Task RefreshIcons(bool announce)
        {
            if (refreshing || searchBox == null) return;
            refreshing = true;
            if (announce) statusText.Text = "正在扫描托盘图标…";
            try
            {
                List<TrayItem> scanned = await Task.Run(() => manager.GetIcons(settings));
                items = scanned;
                RebuildRows();
                if (announce) statusText.Text = "已更新 · " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch (Exception ex) { statusText.Text = "刷新失败：" + ex.Message; store.Log("刷新失败：" + ex); }
            finally { refreshing = false; }
        }

        private void RebuildRows()
        {
            if (iconList == null) return;
            HashSet<string> selected = new HashSet<string>(rows.Where(x => x.SelectBox.IsChecked == true).Select(x => x.Item.Identity), StringComparer.OrdinalIgnoreCase);
            rows.Clear();
            string filter = searchBox.Text == null ? "" : searchBox.Text.Trim();
            foreach (TrayItem item in items)
            {
                if (!string.IsNullOrEmpty(filter) && (item.DisplayName + " " + item.FileName + " " + item.ToolTip).IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                TrayRow row = new TrayRow(item);
                row.SelectBox.IsChecked = selected.Contains(item.Identity);
                row.SelectBox.Click += delegate { UpdateSelection(); };
                row.ActionButton.Click += async delegate
                {
                    if (item.IsHidden) await ShowItems(new[] { item });
                    else await HideItems(new[] { item });
                };
                rows.Add(row);
            }
            iconList.ItemsSource = rows.ToList();
            activeCount.Text = items.Count(x => !x.IsHidden) + " 个活动";
            hiddenCount.Text = items.Count(x => x.IsHidden) + " 个已隐藏";
            UpdateSelection();
        }

        private List<TrayItem> SelectedItems()
        {
            List<TrayItem> selected = rows.Where(x => x.SelectBox.IsChecked == true).Select(x => x.Item).ToList();
            if (selected.Count == 0) statusText.Text = "请先勾选至少一个图标。";
            return selected;
        }

        private void UpdateSelection()
        {
            int count = rows.Count(x => x.SelectBox.IsChecked == true);
            selectionText.Text = count == 0 ? "未选择图标" : "已选择 " + count + " 个图标";
        }

        private async Task HideItems(IEnumerable<TrayItem> selected)
        {
            List<TrayItem> targets = selected.Where(x => !x.IsHidden).ToList();
            if (targets.Count == 0) return;
            int success = 0;
            foreach (TrayItem item in targets)
            {
                TrayOperationResult result = await Task.Run(() => manager.Hide(item));
                if (result.Success)
                {
                    if (settings.FindHidden(item.Identity) == null) settings.HiddenIcons.Add(item.ToHiddenIcon());
                    success++;
                }
                else statusText.Text = result.Message;
            }
            SaveSettings();
            statusText.Text = "已保存 " + success + " 条隐藏规则，后台会持续应用。";
            await RefreshIcons(false);
        }

        private async Task ShowItems(IEnumerable<TrayItem> selected)
        {
            List<TrayItem> targets = selected.Where(x => x.IsHidden).ToList();
            if (targets.Count == 0) return;
            string last = "";
            foreach (TrayItem item in targets)
            {
                HiddenIcon hidden = settings.FindHidden(item.Identity);
                if (hidden != null) settings.HiddenIcons.Remove(hidden);
                SaveSettings();
                TrayOperationResult result = await Task.Run(() => manager.Show(item));
                last = result.Message;
            }
            statusText.Text = last;
            await RefreshIcons(false);
        }

        private async Task RestoreAll()
        {
            if (settings.HiddenIcons.Count == 0) { statusText.Text = "没有需要恢复的图标。"; return; }
            List<TrayItem> hidden = settings.HiddenIcons.Select(TrayItem.FromHidden).ToList();
            settings.HiddenIcons.Clear();
            SaveSettings();
            await Task.Run(() =>
            {
                foreach (TrayItem item in hidden) manager.Show(item);
            });
            statusText.Text = "已解除全部隐藏规则；个别应用需重启后恢复图标。";
            await Task.Delay(1200);
            await RefreshIcons(false);
        }

        private void SetPromoted(bool promoted)
        {
            List<TrayItem> selected = SelectedItems().Where(x => !x.IsHidden).ToList();
            int count = 0;
            foreach (TrayItem item in selected) if (manager.SetPromoted(item, promoted).Success) count++;
            statusText.Text = "已更新 " + count + " 个图标的显示位置。";
            Dispatcher.BeginInvoke(new Func<Task>(() => RefreshIcons(false)));
        }

        private void SaveAutoStart()
        {
            try
            {
                AutoStartManager.Set(autoStartToggle.IsChecked == true, WpfApplication.Current.ExecutablePath());
                settings.AutoStart = autoStartToggle.IsChecked == true;
                SaveSettings();
                statusText.Text = settings.AutoStart ? "已启用开机自启。" : "已关闭开机自启。";
            }
            catch (Exception ex) { SetStatus("启动项设置失败：" + ex.Message); }
        }

        private void SaveStealth()
        {
            settings.StealthMode = stealthToggle.IsChecked == true;
            trayIcon.Visible = !settings.StealthMode;
            if (settings.StealthMode)
            {
                try { ShortcutManager.CreateDesktopShortcut(WpfApplication.Current.ExecutablePath()); }
                catch (Exception ex) { store.Log("创建唤回快捷方式失败：" + ex.Message); }
            }
            SaveSettings();
        }

        private void ChangeHotkey(Button source)
        {
            HotkeyWindow dialog = new HotkeyWindow(settings.HotkeyModifiers, settings.HotkeyKey) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            UnregisterAppHotkey();
            int oldModifiers = settings.HotkeyModifiers, oldKey = settings.HotkeyKey;
            settings.HotkeyModifiers = dialog.SelectedModifiers;
            settings.HotkeyKey = dialog.SelectedKey;
            if (!RegisterAppHotkey())
            {
                settings.HotkeyModifiers = oldModifiers;
                settings.HotkeyKey = oldKey;
                RegisterAppHotkey();
                System.Windows.MessageBox.Show(this, "该热键可能已被占用，请换一组。", "无法注册热键", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            source.Content = HotkeyToString() + "   更改";
            hotkeyText.Text = HotkeyToString() + " 唤回";
            trayIcon.Text = "HideTrayIcon Plus — " + HotkeyToString();
            SaveSettings();
        }

        private void CreateShortcut()
        {
            try
            {
                ShortcutManager.CreateDesktopShortcut(WpfApplication.Current.ExecutablePath());
                System.Windows.MessageBox.Show(this, "桌面快捷方式已创建。\n窗口和自身托盘图标隐藏后，双击它即可唤回。", "快捷方式已创建", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { System.Windows.MessageBox.Show(this, ex.Message, "创建失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void SaveSettings()
        {
            try { store.Save(settings); }
            catch (Exception ex) { SetStatus("保存设置失败：" + ex.Message); }
        }

        private void SetStatus(string text)
        {
            if (statusText != null) statusText.Text = text;
            store.Log(text);
        }

        private void SafeApplyHidden()
        {
            if (Interlocked.Exchange(ref applyingHidden, 1) != 0) return;
            try { manager.ApplyHidden(settings); }
            catch (Exception ex) { store.Log("后台应用隐藏规则失败：" + ex.Message); }
            finally { Interlocked.Exchange(ref applyingHidden, 0); }
        }

        private void ShowPage(FrameworkElement page, Button active)
        {
            pageHost.Children.Clear();
            pageHost.Children.Add(page);
            foreach (Button nav in new[] { manageNav, automationNav, aboutNav })
            {
                if (nav == null) continue;
                nav.Background = nav == active ? WpfStyles.Brush(WpfStyles.CardColor) : System.Windows.Media.Brushes.Transparent;
                nav.FontWeight = nav == active ? FontWeights.SemiBold : FontWeights.Normal;
            }
            page.Opacity = 0;
            page.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        }

        private WinForms.ContextMenuStrip BuildTrayMenu()
        {
            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("打开主界面", null, delegate { ShowMain(); });
            menu.Items.Add("隐藏窗口", null, delegate { Dispatcher.BeginInvoke(new Action(() => HideToBackground())); });
            menu.Items.Add("创建桌面快捷方式", null, delegate { Dispatcher.BeginInvoke(new Action(CreateShortcut)); });
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { Dispatcher.BeginInvoke(new Action(ExitApplication)); });
            return menu;
        }

        public string HotkeyToString()
        {
            List<string> parts = new List<string>();
            if ((settings.HotkeyModifiers & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((settings.HotkeyModifiers & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
            if ((settings.HotkeyModifiers & NativeMethods.MOD_SHIFT) != 0) parts.Add("Shift");
            if ((settings.HotkeyModifiers & NativeMethods.MOD_WIN) != 0) parts.Add("Win");
            parts.Add(((WinForms.Keys)settings.HotkeyKey).ToString());
            return string.Join(" + ", parts);
        }

        private void ApplyNativeWindowEffects()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            int enabled = WpfStyles.IsDark ? 1 : 0;
            DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int));
            int round = 2;
            DwmSetWindowAttribute(handle, 33, ref round, sizeof(int));
            int backdrop = 2;
            DwmSetWindowAttribute(handle, 38, ref backdrop, sizeof(int));
        }

        private bool RegisterAppHotkey()
        {
            if (hotkeyRegistered || new WindowInteropHelper(this).Handle == IntPtr.Zero) return hotkeyRegistered;
            hotkeyRegistered = NativeMethods.RegisterHotKey(new WindowInteropHelper(this).Handle, 701,
                settings.HotkeyModifiers | NativeMethods.MOD_NOREPEAT, settings.HotkeyKey);
            if (!hotkeyRegistered) hotkeyRegistered = NativeMethods.RegisterHotKey(new WindowInteropHelper(this).Handle, 701, settings.HotkeyModifiers, settings.HotkeyKey);
            return hotkeyRegistered;
        }

        private void UnregisterAppHotkey()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (hotkeyRegistered && handle != IntPtr.Zero) NativeMethods.UnregisterHotKey(handle, 701);
            hotkeyRegistered = false;
        }

        private IntPtr WindowHook(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == 701) { handled = true; ShowMain(); }
            if (msg == (int)taskbarCreatedMessage) ThreadPool.QueueUserWorkItem(_ => SafeApplyHidden());
            return IntPtr.Zero;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(WindowHook);
        }

        public void ShowMain()
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(ShowMain)); return; }
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
            trayIcon.Visible = !settings.StealthMode;
        }

        private void HideToBackground(bool silent = false)
        {
            if (!silent && settings.StealthMode && firstStealthNotice)
            {
                firstStealthNotice = false;
                System.Windows.MessageBox.Show(this, "窗口和自身托盘图标都会隐藏。\n按 " + HotkeyToString() + " 或双击桌面快捷方式即可唤回。", "记住唤回方式", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            Hide();
            trayIcon.Visible = !settings.StealthMode;
            if (!silent && trayIcon.Visible && firstStealthNotice)
            {
                firstStealthNotice = false;
                trayIcon.ShowBalloonTip(1800, "HideTrayIcon Plus", "仍在后台运行。双击图标或按 " + HotkeyToString() + " 唤回。", WinForms.ToolTipIcon.Info);
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!allowExit)
            {
                e.Cancel = true;
                HideToBackground();
                return;
            }
            UnregisterAppHotkey();
            backgroundTimer.Stop();
            refreshTimer.Stop();
            trayIcon.Visible = false;
            trayIcon.Dispose();
            base.OnClosing(e);
        }

        private void ExitApplication()
        {
            allowExit = true;
            trayIcon.Visible = false;
            Close();
        }

        private System.Drawing.Icon CreateAppIcon()
        {
            using (System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap(32, 32))
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (System.Drawing.SolidBrush brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(WpfStyles.AccentColor.R, WpfStyles.AccentColor.G, WpfStyles.AccentColor.B)))
                        g.FillRoundedRectangle(brush, new System.Drawing.Rectangle(2, 2, 28, 28), 7);
                    using (System.Drawing.Pen pen = new System.Drawing.Pen(System.Drawing.Color.White, 2f))
                    {
                        g.DrawLine(pen, 9, 11, 23, 11);
                        g.DrawLine(pen, 9, 16, 20, 16);
                        g.DrawLine(pen, 9, 21, 17, 21);
                    }
                }
                IntPtr handle = bitmap.GetHicon();
                try { return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        private static Brush Translucent(Color color, double opacity)
        {
            SolidColorBrush brush = new SolidColorBrush(color) { Opacity = opacity };
            return brush;
        }
    }

    internal static class GraphicsExtensions
    {
        public static void FillRoundedRectangle(this System.Drawing.Graphics graphics, System.Drawing.Brush brush, System.Drawing.Rectangle rectangle, int radius)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                int d = radius * 2;
                path.AddArc(rectangle.Left, rectangle.Top, d, d, 180, 90);
                path.AddArc(rectangle.Right - d, rectangle.Top, d, d, 270, 90);
                path.AddArc(rectangle.Right - d, rectangle.Bottom - d, d, d, 0, 90);
                path.AddArc(rectangle.Left, rectangle.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                graphics.FillPath(brush, path);
            }
        }

        public static string ExecutablePath(this WpfApplication app)
        {
            return Process.GetCurrentProcess().MainModule.FileName;
        }
    }
}
