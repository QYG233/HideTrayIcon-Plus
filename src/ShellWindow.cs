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
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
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
        private readonly DispatcherTimer searchTimer;
        private readonly LatestOnlyRunner refreshRunner = new LatestOnlyRunner();
        private readonly SemaphoreSlim operationGate = new SemaphoreSlim(1, 1);
        private readonly HashSet<string> selectedIdentities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<TrayRow> rows = new List<TrayRow>();
        private readonly WinForms.NotifyIcon trayIcon;
        private readonly System.Drawing.Icon appIcon;
        private List<TrayItem> items = new List<TrayItem>();
        private Grid pageHost;
        private FrameworkElement managementPage;
        private FrameworkElement automationPage;
        private FrameworkElement aboutPage;
        private FrameworkElement currentPage;
        private TextBox searchBox;
        private ComboBox filterBox;
        private ItemsControl iconList;
        private ScrollViewer iconScroll;
        private Border emptyState;
        private TextBlock emptyTitle;
        private TextBlock emptyDescription;
        private TextBlock activeCount;
        private TextBlock hiddenCount;
        private TextBlock pendingCount;
        private TextBlock selectionText;
        private TextBlock scanSummary;
        private TextBlock statusText;
        private Border statusIndicator;
        private TextBlock hotkeyText;
        private Button manageNav;
        private Button automationNav;
        private Button aboutNav;
        private CheckBox autoStartToggle;
        private CheckBox backgroundToggle;
        private CheckBox stealthToggle;
        private bool allowExit;
        private bool hotkeyRegistered;
        private bool firstStealthNotice = true;
        private bool scanLoaded;
        private bool statusIsError;
        private bool closing;
        private int applyQueued;
        private DateTime lastScan = DateTime.MinValue;
        private readonly uint taskbarCreatedMessage;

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
            Background = WpfStyles.Brush(WpfStyles.WindowColor);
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

            backgroundTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            backgroundTimer.Tick += delegate { SafeApplyHidden(); };
            backgroundTimer.Start();
            refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            refreshTimer.Tick += async delegate
            {
                if (IsVisible && currentPage == managementPage) await RefreshIcons(false);
            };
            refreshTimer.Start();
            searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            searchTimer.Tick += delegate { searchTimer.Stop(); RebuildRows(); };
            Loaded += async delegate
            {
                await RefreshIcons(false);
                if (launchInBackground || settings.StartInBackground) HideToBackground(true);
                SafeApplyHidden();
            };
            SourceInitialized += delegate
            {
                ApplyNativeWindowEffects();
                if (!RegisterAppHotkey()) SetStatus("全局唤回热键注册失败，请在“自动化与唤回”中更换。", true);
            };
        }

        private void BuildShell()
        {
            Grid root = new Grid { Background = WpfStyles.Brush(WpfStyles.WindowColor) };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
            Content = root;
            root.Children.Add(BuildTitleBar());

            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(208) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(body, 1);
            root.Children.Add(body);
            body.Children.Add(BuildSidebar());
            pageHost = new Grid { Background = WpfStyles.Brush(WpfStyles.ContentColor) };
            Grid.SetColumn(pageHost, 1);
            body.Children.Add(pageHost);

            managementPage = BuildManagementPage();
            automationPage = BuildAutomationPage();
            aboutPage = BuildAboutPage();
            foreach (FrameworkElement page in new[] { managementPage, automationPage, aboutPage })
            {
                page.Visibility = Visibility.Collapsed;
                pageHost.Children.Add(page);
            }
            ShowPage(managementPage, manageNav);

            Border feedback = new Border
            {
                Background = WpfStyles.Brush(WpfStyles.SidebarColor),
                BorderBrush = WpfStyles.Brush(WpfStyles.BorderColor),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            Grid.SetRow(feedback, 2);
            Grid feedbackGrid = new Grid { Margin = new Thickness(16, 0, 18, 0) };
            feedbackGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            feedbackGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statusIndicator = new Border { Width = 3, Height = 14, CornerRadius = new CornerRadius(2), Background = WpfStyles.Accent, HorizontalAlignment = HorizontalAlignment.Left };
            feedbackGrid.Children.Add(statusIndicator);
            statusText = new TextBlock
            {
                Text = "准备扫描托盘图标…",
                Foreground = WpfStyles.Muted,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            AutomationProperties.SetName(statusText, "操作反馈");
            AutomationProperties.SetLiveSetting(statusText, AutomationLiveSetting.Polite);
            Grid.SetColumn(statusText, 1);
            feedbackGrid.Children.Add(statusText);
            feedback.Child = feedbackGrid;
            root.Children.Add(feedback);
        }

        private FrameworkElement BuildTitleBar()
        {
            Grid title = new Grid { Background = WpfStyles.Brush(WpfStyles.SidebarColor), Height = 48 };
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            title.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) ToggleMaximize();
                else if (e.ButtonState == MouseButtonState.Pressed) DragMove();
            };
            StackPanel product = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            product.Children.Add(new System.Windows.Controls.Image { Source = Icon, Width = 18, Height = 18, Margin = new Thickness(0, 0, 10, 0) });
            product.Children.Add(new TextBlock { Text = "HideTrayIcon Plus", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text, VerticalAlignment = VerticalAlignment.Center });
            title.Children.Add(product);
            StackPanel captions = new StackPanel { Orientation = Orientation.Horizontal };
            Grid.SetColumn(captions, 1);
            Button minimize = CaptionButton("\uE921", "最小化", false);
            minimize.Click += delegate { WindowState = WindowState.Minimized; };
            Button maximize = CaptionButton("\uE922", "最大化或还原", false);
            maximize.Click += delegate { ToggleMaximize(); };
            Button close = CaptionButton("\uE8BB", "隐藏到后台", true);
            close.Click += delegate { Close(); };
            captions.Children.Add(minimize);
            captions.Children.Add(maximize);
            captions.Children.Add(close);
            title.Children.Add(captions);
            return title;
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private Button CaptionButton(string glyph, string description, bool close)
        {
            Button button = new Button
            {
                Content = glyph,
                Width = 46,
                Height = 48,
                FontFamily = WpfStyles.IconFont,
                FontSize = 10,
                Foreground = WpfStyles.Text,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ToolTip = description
            };
            AutomationProperties.SetName(button, description);
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "border");
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);
            template.VisualTree = border;
            Trigger hover = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, close ? WpfStyles.Brush(Color.FromRgb(196, 43, 28)) : WpfStyles.Brush(WpfStyles.HoverColor), "border"));
            hover.Setters.Add(new Setter(Button.ForegroundProperty, close ? Brushes.White : WpfStyles.Text));
            Trigger focus = new Trigger { Property = Button.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, WpfStyles.Accent, "border"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "border"));
            template.Triggers.Add(hover);
            template.Triggers.Add(focus);
            button.Template = template;
            return button;
        }

        private FrameworkElement BuildSidebar()
        {
            Border sidebar = new Border { Background = WpfStyles.Brush(WpfStyles.SidebarColor) };
            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sidebar.Child = layout;
            layout.Children.Add(new TextBlock
            {
                Text = "托盘工具",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = WpfStyles.Text,
                Margin = new Thickness(24, 18, 16, 18)
            });
            StackPanel nav = new StackPanel();
            Grid.SetRow(nav, 1);
            manageNav = WpfStyles.NavButton("\uE80F", "图标管理");
            manageNav.Click += delegate { ShowPage(managementPage, manageNav); };
            automationNav = WpfStyles.NavButton("\uE713", "自动化与唤回");
            automationNav.Click += delegate { ShowPage(automationPage, automationNav); };
            aboutNav = WpfStyles.NavButton("\uE946", "关于");
            aboutNav.Click += delegate { ShowPage(aboutPage, aboutNav); };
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
            layout.Children.Add(bottom);
            return sidebar;
        }

        private FrameworkElement BuildManagementPage()
        {
            Grid page = new Grid { Margin = new Thickness(26, 22, 26, 12) };
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid heading = new Grid();
            StackPanel titles = new StackPanel();
            titles.Children.Add(new TextBlock { Text = "图标管理", FontSize = 28, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text });
            titles.Children.Add(new TextBlock { Text = "集中整理系统托盘；运行中但暂未定位的项目会单独标记。", FontSize = 12, Foreground = WpfStyles.Muted, Margin = new Thickness(0, 6, 0, 0) });
            heading.Children.Add(titles);
            StackPanel counts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16, 0, 0, 0) };
            activeCount = CountLabel("—", WpfStyles.AccentColor);
            hiddenCount = CountLabel("—", WpfStyles.MutedColor);
            pendingCount = CountLabel("—", WpfStyles.WarningColor);
            counts.Children.Add(activeCount);
            counts.Children.Add(hiddenCount);
            counts.Children.Add(pendingCount);
            heading.Children.Add(counts);
            page.Children.Add(heading);

            Grid filters = new Grid { Margin = new Thickness(0, 20, 0, 12) };
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetRow(filters, 1);
            Grid searchGrid = new Grid { Margin = new Thickness(0, 0, 12, 0) };
            searchBox = WpfStyles.SearchBox();
            searchBox.Padding = new Thickness(34, 6, 10, 6);
            searchBox.TextChanged += delegate { searchTimer.Stop(); searchTimer.Start(); };
            searchGrid.Children.Add(searchBox);
            searchGrid.Children.Add(new TextBlock { Text = "\uE721", FontFamily = WpfStyles.IconFont, Foreground = WpfStyles.Muted, FontSize = 14, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false });
            filters.Children.Add(searchGrid);
            filterBox = WpfStyles.FilterComboBox();
            filterBox.Items.Add(new ComboBoxItem { Content = "全部图标", Tag = "All" });
            filterBox.Items.Add(new ComboBoxItem { Content = "活动", Tag = "Active" });
            filterBox.Items.Add(new ComboBoxItem { Content = "已隐藏", Tag = "Hidden" });
            filterBox.Items.Add(new ComboBoxItem { Content = "待定位", Tag = "Pending" });
            filterBox.SelectedIndex = 0;
            AutomationProperties.SetName(filterBox, "筛选图标状态");
            filterBox.SelectionChanged += delegate { if (iconList != null) RebuildRows(); };
            Grid.SetColumn(filterBox, 1);
            filters.Children.Add(filterBox);
            page.Children.Add(filters);
            WrapPanel commands = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            Grid.SetRow(commands, 2);
            commands.Children.Add(CommandButton("隐藏所选", true, delegate { return HideItems(SelectedItems()); }));
            commands.Children.Add(CommandButton("显示所选", false, delegate { return ShowItems(SelectedItems()); }));
            commands.Children.Add(CommandButton("固定显示", false, delegate { return SetPromoted(true); }));
            commands.Children.Add(CommandButton("移至溢出区", false, delegate { return SetPromoted(false); }));
            commands.Children.Add(CommandButton("全部恢复", false, RestoreAll));
            commands.Children.Add(CommandButton("刷新", false, delegate { return RefreshIcons(true); }));
            page.Children.Add(commands);

            Border headerBorder = new Border { Margin = new Thickness(0, 0, 0, 7), Padding = new Thickness(12, 0, 10, 0) };
            Grid.SetRow(headerBorder, 3);
            Grid listHeader = new Grid();
            AddListColumns(listHeader);
            AddHeader(listHeader, "", 0);
            AddHeader(listHeader, "", 1);
            AddHeader(listHeader, "名称", 2);
            AddHeader(listHeader, "进程", 3);
            AddHeader(listHeader, "位置", 4);
            AddHeader(listHeader, "状态", 5);
            AddHeader(listHeader, "操作", 6);
            headerBorder.Child = listHeader;
            page.Children.Add(headerBorder);

            Border separator = new Border { Height = 1, Background = WpfStyles.Brush(WpfStyles.BorderColor), Margin = new Thickness(0, 0, 0, 8) };
            Grid.SetRow(separator, 4);
            page.Children.Add(separator);
            Grid listHost = new Grid();
            Grid.SetRow(listHost, 5);
            iconScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 4, 0) };
            iconList = new ItemsControl();
            iconScroll.Content = iconList;
            listHost.Children.Add(iconScroll);
            emptyState = BuildEmptyState();
            listHost.Children.Add(emptyState);
            page.Children.Add(listHost);

            Grid footer = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(footer, 6);
            selectionText = new TextBlock { Text = "未选择图标", Foreground = WpfStyles.Muted, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            footer.Children.Add(selectionText);
            scanSummary = new TextBlock { Foreground = WpfStyles.Muted, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(12, 0, 0, 0) };
            Grid.SetColumn(scanSummary, 1);
            footer.Children.Add(scanSummary);
            page.Children.Add(footer);
            RebuildRows();
            return page;
        }

        private static void AddListColumns(Grid grid)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star), MinWidth = 150 });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star), MinWidth = 110 });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
        }

        private Border BuildEmptyState()
        {
            Border border = new Border { Background = WpfStyles.Brush(WpfStyles.ContentColor), Visibility = Visibility.Visible };
            StackPanel panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 380 };
            panel.Children.Add(new TextBlock { Text = "\uE8B7", FontFamily = WpfStyles.IconFont, FontSize = 32, Foreground = WpfStyles.Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 18) });
            emptyTitle = new TextBlock { Text = "正在发现托盘图标", FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text, HorizontalAlignment = HorizontalAlignment.Center };
            panel.Children.Add(emptyTitle);
            emptyDescription = new TextBlock { Text = "正在读取系统图标并匹配运行中的进程，请稍候。", FontSize = 12, Foreground = WpfStyles.Muted, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, LineHeight = 21, Margin = new Thickness(0, 8, 0, 0) };
            panel.Children.Add(emptyDescription);
            border.Child = panel;
            return border;
        }

        private FrameworkElement BuildAutomationPage()
        {
            ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            StackPanel page = new StackPanel { Margin = new Thickness(34, 26, 34, 24), MaxWidth = 880 };
            page.Children.Add(new TextBlock { Text = "自动化与唤回", FontSize = 28, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text });
            page.Children.Add(new TextBlock { Text = "让工具安静地在后台工作，同时始终保留找回它的方式。", FontSize = 12, Foreground = WpfStyles.Muted, Margin = new Thickness(0, 6, 0, 24) });
            autoStartToggle = WpfStyles.Toggle("开机自动启动", settings.AutoStart);
            autoStartToggle.Click += delegate { SaveAutoStart(); };
            page.Children.Add(SettingCard("\uE835", "开机自动启动", "登录当前 Windows 用户后，在后台应用已保存的隐藏规则。", autoStartToggle));
            backgroundToggle = WpfStyles.Toggle("启动时最小化", settings.StartInBackground);
            backgroundToggle.Click += delegate
            {
                bool old = settings.StartInBackground;
                settings.StartInBackground = backgroundToggle.IsChecked == true;
                if (!SaveSettings()) settings.StartInBackground = old;
                backgroundToggle.IsChecked = settings.StartInBackground;
            };
            page.Children.Add(SettingCard("\uE7C4", "启动时最小化", "启动后不打开主窗口；关闭主窗口也会继续留在后台。", backgroundToggle));
            stealthToggle = WpfStyles.Toggle("隐藏自身托盘图标", settings.StealthMode);
            stealthToggle.Click += delegate { SaveStealth(); };
            page.Children.Add(SettingCard("\uED1A", "隐藏自身托盘图标", "开启隐身模式后，使用全局热键或桌面快捷方式唤回主窗口。", stealthToggle));
            Button hotkeyButton = WpfStyles.Button(HotkeyToString() + "   更改", false);
            hotkeyButton.Click += delegate { ChangeHotkey(hotkeyButton); };
            page.Children.Add(SettingCard("\uE765", "全局唤回热键", "窗口和自身托盘图标都隐藏时，热键仍然有效。", hotkeyButton));
            Button shortcut = WpfStyles.Button("创建快捷方式", false);
            shortcut.Click += delegate { CreateShortcut(); };
            page.Children.Add(SettingCard("\uE71B", "桌面唤回入口", "创建一个带 --show 参数的快捷方式；重复启动不会开启多个实例。", shortcut));
            Button folder = WpfStyles.Button("打开数据文件夹", false);
            folder.Click += delegate { Process.Start("explorer.exe", store.DataDirectory); };
            page.Children.Add(SettingCard("\uE838", "设置与日志", "隐藏规则、热键和运行日志均保存在当前用户的本地应用目录。", folder));
            scroll.Content = page;
            return scroll;
        }

        private FrameworkElement BuildAboutPage()
        {
            ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            StackPanel page = new StackPanel { Margin = new Thickness(34, 26, 34, 24), MaxWidth = 850 };
            page.Children.Add(new TextBlock { Text = "关于 HideTrayIcon Plus", FontSize = 28, FontWeight = FontWeights.SemiBold, Foreground = WpfStyles.Text });
            page.Children.Add(new TextBlock { Text = "版本 2.2.0 · Windows 11 托盘图标管理器", FontSize = 12, Foreground = WpfStyles.Muted, Margin = new Thickness(0, 6, 0, 24) });
            page.Children.Add(InfoCard("更完整地发现图标", "结合通知图标配置、进程、普通窗口和消息窗口定位图标；相同实时图标只显示一次，合法多实例仍分别保留。"));
            page.Children.Add(InfoCard("清楚地呈现边界", "未运行且无隐藏规则的历史项默认不显示。运行中但未能定位的项目会标为“待定位”，不能盲目隐藏。"));
            page.Children.Add(InfoCard("安全中心可直接恢复", "隐藏 Windows 安全中心只会修改通知图标的可见状态，不会关闭 Microsoft Defender；仅直接恢复失败时才尝试重建其托盘进程。"));
            page.Children.Add(InfoCard("界面与开源致谢", "基于 LCiZY/HideTrayIcon 的思路重新实现。视觉与交互借鉴 Fluent 2、WPF UI 和 ModernWPF；保持单文件运行，不引入额外界面库。"));
            scroll.Content = page;
            return scroll;
        }

        private FrameworkElement SettingCard(string glyph, string title, string description, FrameworkElement action)
        {
            Border card = Card();
            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            card.Child = grid;
            grid.Children.Add(new TextBlock { Text = glyph, FontFamily = WpfStyles.IconFont, FontSize = 20, Foreground = WpfStyles.Accent, VerticalAlignment = VerticalAlignment.Center });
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
            return new TextBlock { Text = text, Foreground = WpfStyles.Brush(color), FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(16, 4, 0, 0) };
        }

        private Button CommandButton(string text, bool primary, Func<Task> action)
        {
            Button button = WpfStyles.Button(text, primary);
            button.Margin = new Thickness(0, 0, 8, 0);
            button.Click += async delegate
            {
                try { await action(); }
                catch (Exception ex) { SetStatus("操作失败：" + ex.Message, true); }
            };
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
            if (closing) return;
            if (announce) SetStatus("正在扫描托盘图标…");
            if (!scanLoaded)
            {
                emptyTitle.Text = "正在发现托盘图标";
                emptyDescription.Text = "正在读取系统图标并匹配运行中的进程，请稍候。";
            }
            try
            {
                AppSettings snapshot = settings.Snapshot();
                LatestOnlyResult<TrayScanResult> response = await refreshRunner.Run(() => Task.Run(() => manager.Scan(snapshot)));
                if (!response.IsCurrent || closing) return;
                TrayScanResult result = response.Value;
                items = result.Items;
                scanLoaded = true;
                lastScan = DateTime.UtcNow;
                selectedIdentities.IntersectWith(items.Select(x => x.LiveIdentity));
                RebuildRows();
                scanSummary.Text = "注册 " + result.RegisteredCount + " · 运行候选 " + result.RunningCandidateCount + " · 合并 " + result.MergedCount + " · " + result.ElapsedMilliseconds + " ms";
                if (result.FailureCount > 0)
                    SetStatus("已更新，但有 " + result.FailureCount + " 项读取失败；详情请查看日志。", true);
                else if (announce || !statusIsError)
                    SetStatus((announce ? "已刷新" : "已更新") + " · " + items.Count + " 项 · " + DateTime.Now.ToString("HH:mm:ss"));
            }
            catch (Exception ex)
            {
                if (closing) return;
                if (!scanLoaded)
                {
                    emptyTitle.Text = "暂时无法读取托盘图标";
                    emptyDescription.Text = "请检查应用日志，然后点击“刷新”重试。";
                    emptyState.Visibility = Visibility.Visible;
                }
                SetStatus("刷新失败：" + ex.Message, true);
            }
        }

        private void RebuildRows()
        {
            if (iconList == null) return;
            rows.Clear();
            string filter = searchBox.Text == null ? string.Empty : searchBox.Text.Trim();
            string statusFilter = CurrentFilter();
            foreach (TrayItem item in items)
            {
                if (!string.IsNullOrEmpty(filter) && (item.DisplayName + " " + item.FileName + " " + item.ToolTip).IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                if (statusFilter == "Active" && (!item.IsLocated || item.IsHidden)) continue;
                if (statusFilter == "Hidden" && !item.IsHidden) continue;
                if (statusFilter == "Pending" && item.IsLocated) continue;
                TrayRow row = new TrayRow(item);
                row.SelectBox.IsChecked = selectedIdentities.Contains(item.LiveIdentity);
                row.SelectBox.Click += delegate
                {
                    if (row.SelectBox.IsChecked == true) selectedIdentities.Add(item.LiveIdentity);
                    else selectedIdentities.Remove(item.LiveIdentity);
                    UpdateSelection();
                };
                row.ActionButton.Click += async delegate
                {
                    if (item.IsHidden) await ShowItems(new[] { item });
                    else await HideItems(new[] { item });
                };
                rows.Add(row);
            }
            iconList.ItemsSource = rows.ToList();
            activeCount.Text = items.Count(x => x.IsLocated && !x.IsHidden) + " 活动";
            hiddenCount.Text = items.Count(x => x.IsHidden) + " 已隐藏";
            pendingCount.Text = items.Count(x => !x.IsLocated && x.IsRunning) + " 待定位";
            emptyState.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            iconScroll.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (rows.Count == 0 && scanLoaded)
            {
                bool filtered = !string.IsNullOrEmpty(filter) || statusFilter != "All";
                emptyTitle.Text = filtered ? "没有匹配的图标" : "暂时没有可管理的图标";
                emptyDescription.Text = filtered ? "试试其他关键词，或将状态筛选改为“全部图标”。已选择的项目不会因筛选而取消。" : "启动一个带托盘图标的应用后点击“刷新”。历史配置项不会在未运行时占据列表。";
            }
            UpdateSelection();
        }

        private string CurrentFilter()
        {
            ComboBoxItem selected = filterBox == null ? null : filterBox.SelectedItem as ComboBoxItem;
            return selected == null ? "All" : Convert.ToString(selected.Tag);
        }

        private List<TrayItem> SelectedItems()
        {
            List<TrayItem> selected = items.Where(x => selectedIdentities.Contains(x.LiveIdentity)).ToList();
            if (selected.Count == 0) SetStatus("请先勾选至少一个图标。");
            return selected;
        }

        private void UpdateSelection()
        {
            selectionText.Text = selectedIdentities.Count == 0 ? "未选择图标" : "已选择 " + selectedIdentities.Count + " 个图标（跨筛选保留）";
        }

        private async Task HideItems(IEnumerable<TrayItem> selected)
        {
            List<TrayItem> targets = selected.Where(x => x.IsLocated && !x.IsHidden).ToList();
            if (targets.Count == 0) return;
            await operationGate.WaitAsync();
            try
            {
                int success = 0, failed = 0;
                List<TrayItem> succeeded = new List<TrayItem>();
                string lastError = string.Empty;
                foreach (TrayItem item in targets)
                {
                    TrayOperationResult result = await Task.Run(() => manager.Hide(item));
                    if (result.Success)
                    {
                        if (settings.FindHidden(item.Identity) == null) settings.HiddenIcons.Add(item.ToHiddenIcon());
                        succeeded.Add(item);
                        success++;
                    }
                    else { failed++; lastError = result.Message; }
                }
                bool saved = SaveSettings();
                if (!saved)
                {
                    settings.HiddenIcons.RemoveAll(rule => succeeded.Any(item => string.Equals(item.Identity, rule.Identity, StringComparison.OrdinalIgnoreCase)));
                    int rollbackFailed = 0;
                    foreach (TrayItem item in succeeded)
                    {
                        TrayOperationResult rollback = await Task.Run(() => manager.Show(item));
                        if (!rollback.Success) rollbackFailed++;
                    }
                    SetStatus("保存失败；已回滚 " + (success - rollbackFailed) + " 项，" + rollbackFailed + " 项回滚失败，请检查图标状态。", true);
                }
                else
                {
                    if (success > 0) await Task.Run(() => manager.ApplyHidden(settings.Snapshot()));
                    SetStatus(failed > 0 ? "已保存 " + success + " 条规则，" + failed + " 项失败：" + lastError :
                        "已保存 " + success + " 条隐藏规则，后台会持续应用。", failed > 0);
                }
                await RefreshIcons(false);
            }
            finally { operationGate.Release(); }
        }

        private async Task ShowItems(IEnumerable<TrayItem> selected)
        {
            List<TrayItem> targets = selected.Where(x => x.IsHidden).ToList();
            if (targets.Count == 0) return;
            await operationGate.WaitAsync();
            try
            {
                int success = 0, failed = 0;
                string lastError = string.Empty;
                foreach (TrayItem item in targets) RemoveHiddenAliases(item);
                bool saved = SaveSettings();
                foreach (TrayItem item in targets)
                {
                    TrayOperationResult result = await Task.Run(() => manager.Show(item));
                    if (result.Success) { success++; selectedIdentities.Remove(item.LiveIdentity); }
                    else { failed++; lastError = result.Message; }
                }
                SetStatus(!saved ? "设置保存失败，请先检查数据目录的写入权限。" :
                    failed > 0 ? "已解除所选规则；" + failed + " 项未直接恢复：" + lastError :
                    "已恢复 " + success + " 个图标。", failed > 0 || !saved);
                await RefreshIcons(false);
            }
            finally { operationGate.Release(); }
        }

        private void RemoveHiddenAliases(TrayItem item)
        {
            HashSet<string> identities = new HashSet<string>(item.AliasIdentities, StringComparer.OrdinalIgnoreCase);
            identities.Add(item.Identity);
            settings.HiddenIcons.RemoveAll(x => identities.Contains(x.Identity));
        }

        private async Task RestoreAll()
        {
            if (settings.HiddenIcons.Count == 0) { SetStatus("没有需要恢复的图标。"); return; }
            if (System.Windows.MessageBox.Show(this, "将解除全部 " + settings.HiddenIcons.Count + " 条隐藏规则，并尝试恢复对应图标。\n是否继续？", "全部恢复", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            await operationGate.WaitAsync();
            try
            {
                List<TrayItem> hidden = settings.HiddenIcons.Select(TrayItem.FromHidden).ToList();
                settings.HiddenIcons.Clear();
                bool saved = SaveSettings();
                int success = 0, failed = 0;
                string lastError = string.Empty;
                foreach (TrayItem item in hidden)
                {
                    TrayOperationResult result = await Task.Run(() => manager.Show(item));
                    if (result.Success) success++;
                    else { failed++; lastError = result.Message; }
                }
                selectedIdentities.Clear();
                SetStatus(!saved ? "设置保存失败，请检查数据目录后再试。" :
                    "已解除全部隐藏规则；直接恢复 " + success + " 项，需应用响应或重启 " + failed + " 项。" + lastError,
                    failed > 0 || !saved);
                await RefreshIcons(false);
            }
            finally { operationGate.Release(); }
        }

        private async Task SetPromoted(bool promoted)
        {
            List<TrayItem> selected = SelectedItems().Where(x => x.IsLocated && !x.IsHidden).ToList();
            if (selected.Count == 0) return;
            await operationGate.WaitAsync();
            try
            {
                int success = 0, failed = 0;
                string lastError = string.Empty;
                foreach (TrayItem item in selected)
                {
                    TrayOperationResult result = await Task.Run(() => manager.SetPromoted(item, promoted));
                    if (result.Success) success++;
                    else { failed++; lastError = result.Message; }
                }
                SetStatus("已更新 " + success + " 个图标的位置" + (failed > 0 ? "，" + failed + " 项失败：" + lastError : "。"), failed > 0);
                await RefreshIcons(false);
            }
            finally { operationGate.Release(); }
        }

        private void SaveAutoStart()
        {
            bool old = settings.AutoStart;
            bool requested = autoStartToggle.IsChecked == true;
            try
            {
                AutoStartManager.Set(requested, WpfApplication.Current.ExecutablePath());
                settings.AutoStart = requested;
                if (SaveSettings()) SetStatus(requested ? "已启用开机自启。" : "已关闭开机自启。");
                else
                {
                    settings.AutoStart = old;
                    try { AutoStartManager.Set(old, WpfApplication.Current.ExecutablePath()); }
                    catch (Exception rollbackError) { store.Log("启动项回滚失败：" + rollbackError.Message); }
                }
            }
            catch (Exception ex)
            {
                settings.AutoStart = old;
                SetStatus("启动项设置失败：" + ex.Message, true);
            }
            autoStartToggle.IsChecked = settings.AutoStart;
        }

        private void SaveStealth()
        {
            bool old = settings.StealthMode;
            settings.StealthMode = stealthToggle.IsChecked == true;
            if (settings.StealthMode)
            {
                try { ShortcutManager.CreateDesktopShortcut(WpfApplication.Current.ExecutablePath()); }
                catch (Exception ex) { SetStatus("创建唤回快捷方式失败：" + ex.Message, true); }
            }
            if (!SaveSettings()) settings.StealthMode = old;
            else SetStatus(settings.StealthMode ? "已隐藏自身托盘图标，可使用热键唤回。" : "已显示自身托盘图标。");
            stealthToggle.IsChecked = settings.StealthMode;
            trayIcon.Visible = !settings.StealthMode;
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

        private bool SaveSettings()
        {
            try { store.Save(settings); return true; }
            catch (Exception ex) { SetStatus("保存设置失败：" + ex.Message, true); return false; }
        }

        private void SetStatus(string text, bool error = false)
        {
            if (statusText == null) return;
            statusIsError = error;
            statusText.Text = text;
            statusText.ToolTip = text;
            statusText.Foreground = error ? WpfStyles.Brush(WpfStyles.ErrorColor) : WpfStyles.Muted;
            statusIndicator.Background = error ? WpfStyles.Brush(WpfStyles.ErrorColor) : WpfStyles.Accent;
            if (error) store.Log(text);
        }

        private void SafeApplyHidden()
        {
            if (closing || Interlocked.Exchange(ref applyQueued, 1) != 0) return;
            Task.Run(async delegate
            {
                try
                {
                    await operationGate.WaitAsync();
                    try
                    {
                        Interlocked.Exchange(ref applyQueued, 0);
                        if (!closing) manager.ApplyHidden(settings.Snapshot());
                    }
                    finally { operationGate.Release(); }
                }
                catch (Exception ex)
                {
                    Interlocked.Exchange(ref applyQueued, 0);
                    store.Log("后台应用隐藏规则失败：" + ex.Message);
                }
            });
        }

        private void ShowPage(FrameworkElement page, Button active)
        {
            if (page == null) return;
            foreach (FrameworkElement child in pageHost.Children) child.Visibility = child == page ? Visibility.Visible : Visibility.Collapsed;
            currentPage = page;
            WpfStyles.SetNavSelected(manageNav, manageNav == active);
            WpfStyles.SetNavSelected(automationNav, automationNav == active);
            WpfStyles.SetNavSelected(aboutNav, aboutNav == active);
            WpfStyles.FadeIn(page);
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
            if (msg == (int)taskbarCreatedMessage)
            {
                SafeApplyHidden();
                Dispatcher.BeginInvoke(new Func<Task>(async delegate
                {
                    await Task.Delay(900);
                    await RefreshIcons(false);
                }));
            }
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
            if (DateTime.UtcNow - lastScan > TimeSpan.FromSeconds(5)) Dispatcher.BeginInvoke(new Func<Task>(() => RefreshIcons(false)));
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
            closing = true;
            searchTimer.Stop();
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
                path.AddArc(rectangle.Left, rectangle.Bottom - d, d, d, 0, 90);
                path.AddArc(rectangle.Right - d, rectangle.Bottom - d, d, d, 90, 90);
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
