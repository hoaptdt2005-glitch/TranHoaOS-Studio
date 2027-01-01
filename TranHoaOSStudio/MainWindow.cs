using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Path = System.IO.Path;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace TranHoaOSStudio
{
    internal sealed partial class MainWindow : Window
    {
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        private Window _watermarkWindow;

        private readonly ContentControl _pageHost;
        private readonly ScrollViewer _scroller;
        private readonly StackPanel _navPanel;
        private readonly TextBlock _pageTitle;
        private readonly Border _topModeChip;
        private readonly TextBlock _topModeText;
        private readonly Ellipse _topModeDot;
        private readonly Border _toastBanner;
        private readonly TextBlock _toastText;
        private readonly DispatcherTimer _toastTimer;
        private string _activeTab = "dashboard";
        private string _exploreSubTab = "online";
        private string _themeSubTab = "desktop";
        private string _cursorCategory = "hot";
        private string _cursorSearch = "";
        private string _cursorLoadedKey = "";
        private List<CursorPackItem> _cursorItems;
        private bool _cursorLoading;
        private string _systemSubTab = "procs";
        private string _softFilter = "win32";
        private string _softQuery = "";
        private List<InstalledAppItem> _softWin32Cache;
        private List<InstalledAppItem> _softStoreCache;
        private List<InstalledAppItem> _softSystemCache;
        private bool _softLoading;
        private string _exploreSource = "home";
        private string _exploreQuery = "";
        private int _explorePage = 1;
        private string _labCategory = "Tất cả";
        private string _labFilterMode = "all";
        private string _labQuery = "";
        private readonly HashSet<string> _expandedLabCats = new HashSet<string>();

        private static BitmapImage TryGetCachedThumb(string url, int decodeWidth = 320)
        {
            return ThumbCacheService.TryGet(url, decodeWidth);
        }

        private static BitmapImage StoreCachedThumb(string url, byte[] bytes, int decodeWidth = 320)
        {
            return ThumbCacheService.StoreAndDecode(url, bytes, decodeWidth);
        }
        private IosSearchBox _labSearchBox;
        private List<FeatureItem> _allFeatures;
        private List<CatalogItem> _currentCatalogItems = new List<CatalogItem>();
        private string _wmCorner = "BR"; // BR, TR, TL, BL
        private string _wmSize = "M";    // S, M, L
        private bool _watermarkWasOnBeforeGaming;
        private bool _autoGamingTriggered;
        private double _lastFreedRamMb;
        private bool _forceExit;
        private bool _gamingExpanded;
        private Forms.NotifyIcon _trayIcon;
        private readonly DesktopWidgetManager _widgets;
        private readonly DispatcherTimer _gameWatchTimer;
        private IosRingGauge _cpuRing;
        private IosRingGauge _ramRing;
        private IosRingGauge _diskRing;
        private TextBlock _netSpeedHeader;
        private TextBlock _sysNetText;
        private TextBlock _shutdownCountdownText;

        public MainWindow(bool startHidden = false)
        {
            ProfileManager.ApplyAccentToTheme(ProfileManager.GetAccentKey());
            Title = "TranHoaOS Studio";
            Width = 1060;
            Height = 680;
            MinWidth = 900;
            MinHeight = 580;
            MaxHeight = SystemParameters.MaximizedPrimaryScreenHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = false;
            Background = IosTheme.BgCanvas;
            IosTheme.ApplyDarkScrollStyle(this);

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0)
            });

            SourceInitialized += (s, e) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int pref = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            };

            // Outer crisp hairline border for separation on dark backgrounds
            var outerFrame = new Border
            {
                Background = IosTheme.BgCanvas,
                BorderBrush = new SolidColorBrush(Color.FromRgb(54, 54, 62)),
                BorderThickness = new Thickness(1)
            };
            StateChanged += (s, e) =>
            {
                if (WindowState == WindowState.Maximized)
                {
                    outerFrame.Margin = new Thickness(7);
                    outerFrame.BorderThickness = new Thickness(0);
                }
                else
                {
                    outerFrame.Margin = new Thickness(0);
                    outerFrame.BorderThickness = new Thickness(1);
                }
            };
            var root = new Grid { Background = IosTheme.BgCanvas };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left iOS Sidebar
            var sidebar = new Border
            {
                Background = IosTheme.BgSidebar,
                BorderBrush = IosTheme.Hairline,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(14, 16, 14, 14)
            };
            var sideDock = new DockPanel();

            // macOS/iOS Traffic-light style header + TranHoaDev Brand Mark
            var brand = new StackPanel { Margin = new Thickness(6, 2, 6, 16) };
            var dots = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            dots.Children.Add(CreateTrafficDot(Color.FromRgb(255, 95, 86), () => HideToTray()));
            dots.Children.Add(CreateTrafficDot(Color.FromRgb(255, 189, 46), () => WindowState = WindowState.Minimized));
            dots.Children.Add(CreateTrafficDot(Color.FromRgb(39, 201, 63), () =>
                WindowState = (WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized)));
            brand.Children.Add(dots);

            var brandRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string markPng = AppPaths.BrandMarkPng;
            if (File.Exists(markPng))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(markPng, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    var markImg = new Image { Source = bmp, Width = 34, Height = 34, Margin = new Thickness(0, 0, 10, 0) };
                    RenderOptions.SetBitmapScalingMode(markImg, BitmapScalingMode.HighQuality);
                    brandRow.Children.Add(markImg);
                }
                catch { }
            }
            var brandTxt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var titleLine = new StackPanel { Orientation = Orientation.Horizontal };
            titleLine.Children.Add(new TextBlock
            {
                Text = "TRANHOA",
                FontFamily = IosTheme.UiFont,
                FontSize = 15,
                FontWeight = FontWeights.Light,
                Foreground = IosTheme.TextPrimary
            });
            titleLine.Children.Add(new TextBlock
            {
                Text = "DEV",
                FontFamily = IosTheme.UiFont,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = IosTheme.IosTeal,
                Margin = new Thickness(2, 0, 0, 0)
            });
            brandTxt.Children.Add(titleLine);
            brandTxt.Children.Add(new TextBlock
            {
                Text = "OS Control Center",
                FontFamily = IosTheme.UiFont,
                FontSize = 11,
                Foreground = IosTheme.TextSecondary,
                Margin = new Thickness(0, 1, 0, 0)
            });
            brandRow.Children.Add(brandTxt);
            brand.Children.Add(brandRow);
            DockPanel.SetDock(brand, Dock.Top);
            sideDock.Children.Add(brand);

            // Footer badge
            var foot = new TextBlock
            {
                Text = "Ctrl+K tìm nhanh  •  Anti-Cheat Safe",
                FontFamily = IosTheme.UiFont,
                FontSize = 10.5,
                Foreground = IosTheme.TextMuted,
                Margin = new Thickness(8, 10, 0, 0)
            };
            DockPanel.SetDock(foot, Dock.Bottom);
            sideDock.Children.Add(foot);

            _navPanel = new StackPanel();
            sideDock.Children.Add(_navPanel);
            sidebar.Child = sideDock;
            sidebar.MouseLeftButtonDown += (s, e) =>
            {
                if (!e.Handled && e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            Grid.SetColumn(sidebar, 0);
            root.Children.Add(sidebar);

            // Right Content Area
            var rightGrid = new Grid();
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(60) });
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Draggable top bar with subtle hairline divider
            var topBarOuter = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 52, 52, 60)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Background = Brushes.Transparent,
                Padding = new Thickness(28, 12, 28, 10)
            };
            var topBar = new Grid();
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topBarOuter.MouseLeftButtonDown += (s, e) =>
            {
                if (!e.Handled && e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            _pageTitle = new TextBlock
            {
                Text = "Tổng quan",
                FontFamily = IosTheme.UiFont,
                FontSize = 21,
                FontWeight = FontWeights.Bold,
                Foreground = IosTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_pageTitle, 0);
            topBar.Children.Add(_pageTitle);

            var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _topModeDot = new Ellipse { Width = 7, Height = 7, Fill = IosTheme.IosTeal, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _topModeText = new TextBlock
            {
                Text = "STUDIO",
                FontFamily = IosTheme.UiFont,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = IosTheme.IosTeal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _topModeChip = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(32, 100, 210, 255)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Bấm để chuyển nhanh Studio / Gaming Mode (Ctrl+G)",
                Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _topModeDot, _topModeText } }
            };
            _topModeChip.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                var snapNow = SystemService.CaptureSnapshot();
                bool isGamingNow = !snapNow.LiteWallRunning && !snapNow.TranslucentTbRunning;
                ApplyGamingModeState(!isGamingNow, false);
                LoadTab(_activeTab);
            };
            topActions.Children.Add(_topModeChip);

            var quickSearchBtn = IosTheme.CreatePillButton("Tìm nhanh", IosTheme.BgPillInactive, () => FocusLabSearch(), true);
            quickSearchBtn.Margin = new Thickness(0, 0, 8, 0);
            topActions.Children.Add(quickSearchBtn);

            var refreshBtn = IosTheme.CreatePillButton("Làm mới", IosTheme.BgPillInactive, () => { LoadTab(_activeTab); ShowToast("Đã cập nhật trạng thái hệ thống"); }, true);
            topActions.Children.Add(refreshBtn);

            Grid.SetColumn(topActions, 1);
            topBar.Children.Add(topActions);
            topBarOuter.Child = topBar;

            Grid.SetRow(topBarOuter, 0);
            rightGrid.Children.Add(topBarOuter);

            _scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(28, 16, 28, 28)
            };
            _pageHost = new ContentControl();
            _scroller.Content = _pageHost;
            Grid.SetRow(_scroller, 1);
            rightGrid.Children.Add(_scroller);

            // Bottom floating iOS toast
            _toastText = new TextBlock
            {
                FontFamily = IosTheme.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = Brushes.White
            };
            _toastBanner = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(235, 36, 36, 42)),
                BorderBrush = IosTheme.Hairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(18, 9, 18, 9),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 20),
                Visibility = Visibility.Collapsed,
                Child = _toastText
            };
            Grid.SetRow(_toastBanner, 1);
            rightGrid.Children.Add(_toastBanner);

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); _toastBanner.Visibility = Visibility.Collapsed; };

            _widgets = new DesktopWidgetManager();

            _gameWatchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
            _gameWatchTimer.Tick += OnGameWatchTick;
            _gameWatchTimer.Start();

            SetupSystemTray();
            Closing += (s, e) =>
            {
                if (!_forceExit)
                {
                    e.Cancel = true;
                    HideToTray();
                    return;
                }
                _gameWatchTimer.Stop();
                PerformanceGovernor.RestoreAllManagedProcesses();
                AnimatedLockOverlay.Stop();
                DisplayPowerService.SetKeepAwake(false);
                _widgets.CloseAll();
                if (_watermarkWindow != null) { try { _watermarkWindow.Close(); } catch { } }
                if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); }
                Application.Current.Shutdown();
            };

            Grid.SetColumn(rightGrid, 1);
            root.Children.Add(rightGrid);
            outerFrame.Child = root;
            Content = outerFrame;

            DisplayPowerService.ApplySavedVisualState();
            DisplayPowerService.CheckAutoThemeSchedule();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                MaintenanceService.CheckAutoMaintenance();
                ThumbCacheService.PruneDiskCacheIfOversized();
            });
            BuildSidebar();
            if (!startHidden)
            {
                LoadTab("dashboard");
            }
            else
            {
                _gameWatchTimer.Interval = TimeSpan.FromSeconds(6.0);
                SystemService.TrimOwnMemory();
            }

            // Pro Keyboard Shortcuts (Ctrl+1..7, Ctrl+R/F5, Ctrl+G, Ctrl+M)
            PreviewKeyDown += OnGlobalShortcut;
        }

        private void OnGlobalShortcut(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F5) { LoadTab(_activeTab); ShowToast("Đã làm mới"); e.Handled = true; return; }
            if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;

            if (e.Key == Key.D1) { LoadTab("dashboard"); e.Handled = true; }
            else if (e.Key == Key.D2) { LoadTab("explore"); e.Handled = true; }
            else if (e.Key == Key.D3) { LoadTab("theme"); e.Handled = true; }
            else if (e.Key == Key.D4) { LoadTab("system"); e.Handled = true; }
            else if (e.Key == Key.D5) { LoadTab("lab"); e.Handled = true; }
            else if (e.Key == Key.K)
            {
                FocusLabSearch();
                e.Handled = true;
            }
            else if (e.Key == Key.R) { LoadTab(_activeTab); ShowToast("Đã làm mới"); e.Handled = true; }
            else if (e.Key == Key.G)
            {
                var snap = SystemService.CaptureSnapshot();
                bool isGaming = !snap.LiteWallRunning && !snap.TranslucentTbRunning;
                ApplyGamingModeState(!isGaming, false);
                LoadTab(_activeTab);
                e.Handled = true;
            }
            else if (e.Key == Key.M)
            {
                var feats = _allFeatures ?? FeatureCatalog.BuildAll100Features();
                var trim = feats.Find(f => f.Source == "MemReduct");
                if (trim != null) ShowToast(trim.Execute(true));
                e.Handled = true;
            }
        }

        private void FocusLabSearch()
        {
            if (_activeTab != "lab") LoadTab("lab");
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (_labSearchBox != null)
                {
                    _labSearchBox.Input.Focus();
                    Keyboard.Focus(_labSearchBox.Input);
                    _labSearchBox.Input.CaretIndex = _labSearchBox.Input.Text.Length;
                }
            }));
        }

        private Ellipse CreateTrafficDot(Color color, Action onClick)
        {
            var dot = new Ellipse
            {
                Width = 12,
                Height = 12,
                Fill = new SolidColorBrush(color),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand
            };
            dot.MouseLeftButtonDown += (s, e) => { e.Handled = true; onClick(); };
            return dot;
        }

        private void BuildSidebar()
        {
            _navPanel.Children.Clear();
            AddNavSection("TRUNG TÂM", true);
            AddNavItem("dashboard", "\uE80F", IosTheme.IosBlue, "Tổng quan");

            AddNavSection("GIAO DIỆN & MEDIA", false);
            AddNavItem("explore", "\uE91B", IosTheme.IosPink, "Hình nền & Khởi động");
            AddNavItem("theme", "\uE790", IosTheme.IosTeal, "Giao diện & Màn hình");

            AddNavSection("HỆ THỐNG", false);
            AddNavItem("system", "\uE9D9", IosTheme.IosOrange, "Hiệu năng & Phần mềm");
            AddNavItem("lab", "\uE713", IosTheme.IosGreen, "Tinh chỉnh Windows");
        }

        private void AddNavSection(string label, bool isFirst)
        {
            _navPanel.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = IosTheme.UiFont,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = IosTheme.TextMuted,
                Margin = new Thickness(10, isFirst ? 2 : 14, 0, 5)
            });
        }

        private void AddNavItem(string id, string glyph, Brush badgeBg, string label)
        {
            bool selected = (_activeTab == id);
            var item = new Border
            {
                Background = selected ? new SolidColorBrush(Color.FromRgb(38, 38, 46)) : Brushes.Transparent,
                BorderBrush = selected ? new SolidColorBrush(Color.FromRgb(56, 56, 66)) : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 7, 10, 7),
                Margin = new Thickness(0, 1.5, 0, 1.5),
                Cursor = Cursors.Hand
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(6),
                Background = badgeBg,
                Margin = new Thickness(0, 0, 10, 0),
                Child = new TextBlock
                {
                    Text = glyph,
                    FontFamily = new FontFamily("Segoe MDL2 Assets, Segoe UI Symbol"),
                    FontSize = 11.5,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });
            row.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = IosTheme.UiFont,
                FontSize = 13,
                FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = selected ? IosTheme.TextPrimary : IosTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            });
            item.Child = row;
            item.MouseEnter += (s, e) => { if (!selected) item.Background = new SolidColorBrush(Color.FromRgb(29, 29, 35)); };
            item.MouseLeave += (s, e) => { if (!selected) item.Background = Brushes.Transparent; };
            item.MouseLeftButtonDown += (s, e) => { e.Handled = true; LoadTab(id); };
            _navPanel.Children.Add(item);
        }

        private void SyncTopModeChip(SystemSnapshot snap)
        {
            bool isGaming = !snap.LiteWallRunning && !snap.TranslucentTbRunning;
            _topModeText.Text = isGaming ? "GAMING" : "STUDIO";
            _topModeText.Foreground = isGaming ? IosTheme.IosGreen : IosTheme.IosTeal;
            _topModeDot.Fill = isGaming ? IosTheme.IosGreen : IosTheme.IosTeal;
            _topModeChip.Background = new SolidColorBrush(isGaming ? Color.FromArgb(36, 48, 209, 88) : Color.FromArgb(32, 100, 210, 255));
        }

        private void LoadTab(string tabId)
        {
            bool changedTab = (_activeTab != tabId);
            _activeTab = tabId;
            BuildSidebar();
            var snap = SystemService.CaptureSnapshot();
            SyncTopModeChip(snap);

            if (changedTab)
            {
                _gamingExpanded = false;
                _expandedLabCats.Clear();
                if (_scroller != null) _scroller.ScrollToTop();
            }

            if (tabId == "boot")
            {
                _exploreSubTab = "uefi";
                tabId = "explore";
            }

            if (tabId == "dashboard")
            {
                _pageTitle.Text = "Tổng quan";
                _pageHost.Content = IosTheme.WrapCentered(BuildDashboardPage(snap), 1340);
            }
            else if (tabId == "explore")
            {
                _pageTitle.Text = "Hình nền & Khởi động";
                _pageHost.Content = IosTheme.WrapCentered(BuildExplorePage(snap), 1240);
            }
            else if (tabId == "theme")
            {
                _pageTitle.Text = "Giao diện & Màn hình";
                _pageHost.Content = IosTheme.WrapCentered(BuildThemePage(snap), 980);
            }
            else if (tabId == "system" || tabId == "procs" || tabId == "optimize")
            {
                _activeTab = "system";
                BuildSidebar();
                _pageTitle.Text = "Hiệu năng & Phần mềm";
                _pageHost.Content = IosTheme.WrapCentered(BuildSystemHubPage(snap), 1080);
            }
            else if (tabId == "lab")
            {
                _pageTitle.Text = "Tinh chỉnh Windows";
                _pageHost.Content = IosTheme.WrapCentered(BuildFeatureLabPage(), 1160);
            }
        }


        private void ToggleBrandWatermark(bool enable)
        {
            if (!enable)
            {
                if (_watermarkWindow != null)
                {
                    _watermarkWindow.Close();
                    _watermarkWindow = null;
                }
                ShowToast("Đã tắt lớp logo đè màn hình");
                return;
            }

            if (_watermarkWindow != null) return;
            var wm = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                SizeToContent = SizeToContent.WidthAndHeight
            };

            var pill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(140, 10, 14, 22)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 0, 229, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 7, 14, 7)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string markPng = AppPaths.BrandMarkPng;
            double iconPx = _wmSize == "S" ? 18 : (_wmSize == "L" ? 30 : 22);
            double fontPx = _wmSize == "S" ? 11 : (_wmSize == "L" ? 15 : 12.5);
            if (File.Exists(markPng))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(markPng, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    row.Children.Add(new Image { Source = bmp, Width = iconPx, Height = iconPx, Margin = new Thickness(0, 0, 8, 0) });
                }
                catch { }
            }
            row.Children.Add(new TextBlock { Text = "TRANHOA", FontFamily = IosTheme.UiFont, FontSize = fontPx, FontWeight = FontWeights.Light, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = "DEV", FontFamily = IosTheme.UiFont, FontSize = fontPx, FontWeight = FontWeights.Bold, Foreground = IosTheme.IosTeal, Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            pill.Child = row;
            wm.Content = pill;

            wm.SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(wm).Handle;
                int ex = GetWindowLong(h, GWL_EXSTYLE);
                SetWindowLong(h, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW);
            };
            wm.Loaded += (s, e) =>
            {
                double sw = SystemParameters.PrimaryScreenWidth;
                double sh = SystemParameters.PrimaryScreenHeight;
                wm.Left = (_wmCorner == "TL" || _wmCorner == "BL") ? 22 : (sw - wm.ActualWidth - 22);
                wm.Top  = (_wmCorner == "TL" || _wmCorner == "TR") ? 22 : (sh - wm.ActualHeight - 54);
            };
            wm.Show();
            _watermarkWindow = wm;
            ShowToast("Đã bật huy hiệu kính mờ TranHoaDev (click xuyên thấu)");
        }

        private void SetupSystemTray()
        {
            string icoPath = AppPaths.BrandIco;
            Drawing.Icon appIcon = File.Exists(icoPath) ? new Drawing.Icon(icoPath) : Drawing.SystemIcons.Application;

            var menu = new Forms.ContextMenu(new[]
            {
                new Forms.MenuItem("Mở TranHoaOS Studio", (s, e) => RestoreFromTray()),
                new Forms.MenuItem("-"),
                new Forms.MenuItem("Bật Gaming Mode (1s)", (s, e) => { Dispatcher.Invoke(() => { ApplyGamingModeState(true, false); if (IsVisible) LoadTab(_activeTab); }); }),
                new Forms.MenuItem("Về Studio Mode", (s, e) => { Dispatcher.Invoke(() => { ApplyGamingModeState(false, false); if (IsVisible) LoadTab(_activeTab); }); }),
                new Forms.MenuItem("-"),
                new Forms.MenuItem("Thoát hoàn toàn", (s, e) => { _forceExit = true; Close(); })
            });

            _trayIcon = new Forms.NotifyIcon
            {
                Icon = appIcon,
                Text = "TranHoaOS Studio — Auto Gaming & Control Center",
                ContextMenu = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();
        }

        private void HideToTray()
        {
            Hide();
            // Release visual tree & trim working set so background Tray footprint drops from ~85MB to ~8MB
            _pageHost.Content = null;
            _gameWatchTimer.Interval = TimeSpan.FromSeconds(6.0);
            SystemService.TrimOwnMemory();
            if (_trayIcon != null)
            {
                _trayIcon.ShowBalloonTip(1800, "TranHoaOS Studio", "Đang chạy nền ở khay hệ thống (tiết kiệm RAM tối đa).", Forms.ToolTipIcon.None);
            }
        }

        public void BringToFrontFromExternal()
        {
            RestoreFromTray();
        }

        private void RestoreFromTray()
        {
            _gameWatchTimer.Interval = TimeSpan.FromSeconds(3.0);
            ShowInTaskbar = true;
            ShowActivated = true;
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Show();
            Activate();
            Topmost = true;
            Topmost = false;
            LoadTab(_activeTab);
        }

        private void ApplyGamingModeState(bool enableGaming, bool isAuto)
        {
            if (enableGaming)
            {
                _widgets.SuspendForGaming();
                if (_watermarkWindow != null)
                {
                    _watermarkWasOnBeforeGaming = true;
                    _watermarkWindow.Close();
                    _watermarkWindow = null;
                }
                var res = GamingModeEngine.EnterGamingMode();
                _lastFreedRamMb = res.FreedRamMb;
                string prefix = isAuto ? "[Auto-Game] " : "";
                string extra = res.FreedRamMb > 0 ? (" • Giải phóng ~" + res.FreedRamMb + " MB RAM") : "";
                ShowToast(prefix + "Gaming Mode BẬT: tắt nền động, ẩn tiện ích, bật DND" + extra);
            }
            else
            {
                _lastFreedRamMb = 0;
                GamingModeEngine.ExitGamingMode();
                _widgets.RestoreAfterGaming();
                if (_watermarkWasOnBeforeGaming)
                {
                    _watermarkWasOnBeforeGaming = false;
                    ToggleBrandWatermark(true);
                }
                ShowToast((isAuto ? "[Auto-Game] " : "") + "Đã quay về Studio Mode");
            }
        }

        private StackPanel BuildBackupButtons()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(IosTheme.CreatePillButton("Xuất .zip", IosTheme.IosTeal, () =>
            {
                var dlg = new SaveFileDialog { Title = "Lưu Backup TranHoaOS Studio", Filter = "ZIP Backup|*.zip", FileName = "TranHoaOS_Backup_" + DateTime.Now.ToString("yyyyMMdd") + ".zip" };
                if (dlg.ShowDialog() == true)
                {
                    try { ShowToast(ProfileManager.ExportSettingsBackup(dlg.FileName)); }
                    catch (Exception ex) { ShowToast("Lỗi xuất: " + ex.Message); }
                }
            }, true));
            row.Children.Add(new Border { Width = 6 });
            row.Children.Add(IosTheme.CreatePillButton("Nhập .zip", IosTheme.BgPillInactive, () =>
            {
                var dlg = new OpenFileDialog { Title = "Chọn file Backup TranHoaOS (.zip)", Filter = "ZIP Backup|*.zip" };
                if (dlg.ShowDialog() == true)
                {
                    try { ShowToast(ProfileManager.ImportSettingsBackup(dlg.FileName)); LoadTab(_activeTab); }
                    catch (Exception ex) { ShowToast("Lỗi nhập: " + ex.Message); }
                }
            }, true));
            return row;
        }

        private void UpdateDashboardRings(SystemSnapshot snap)
        {
            SyncTopModeChip(snap);
            if (_cpuRing == null || _ramRing == null || _diskRing == null) return;
            string shortCpu = snap.CpuName.Replace("Intel(R) Core(TM) ", "").Replace("14th Gen ", "").Trim();
            _cpuRing.SetPercent(SystemService.GetCpuUsagePercent(), shortCpu);
            _ramRing.SetPercent(SystemService.GetRamLoadPercent(), snap.RamText.Split('(')[0].Trim());
            double diskPct; string diskSub;
            SystemService.GetDiskCStats(out diskPct, out diskSub);
            _diskRing.SetPercent(diskPct, diskSub);
            if (_netSpeedHeader != null)
                _netSpeedHeader.Text = ("Hệ thống • " + snap.ActivePowerPlan + " • " + ProcessStartupManager.SampleNetworkSpeed().FormatCompact()).ToUpperInvariant();
        }

        private int _autoThemeTicks;

        private void OnGameWatchTick(object sender, EventArgs e)
        {
            ThreadPool.QueueUserWorkItem(_ => PerformanceGovernor.Tick());
            if (++_autoThemeTicks >= 20) // every ~60s
            {
                _autoThemeTicks = 0;
                DisplayPowerService.CheckAutoThemeSchedule();
            }
            if (IsVisible && _activeTab == "dashboard")
            {
                UpdateDashboardRings(SystemService.CaptureSnapshot());
            }
            else if (IsVisible && _activeTab == "system" && _sysNetText != null)
            {
                _sysNetText.Text = ProcessStartupManager.SampleNetworkSpeed().FormatCompact();
            }
            else if (IsVisible && _activeTab == "theme" && _themeSubTab == "power" && _shutdownCountdownText != null)
            {
                UpdateShutdownCountdownLabel();
            }

            // Idle Animated Screensaver trigger
            try
            {
                var dpCfg = DisplayPowerService.LoadConfig();
                if (dpCfg.ScreensaverTimeoutMin > 0 && !AnimatedLockOverlay.IsActive && !DisplayPowerService.IsKeepAwakeEnabled)
                {
                    int idleSec = DisplayPowerService.GetIdleSeconds();
                    if (idleSec >= dpCfg.ScreensaverTimeoutMin * 60)
                    {
                        if (!dpCfg.PauseOnFullscreen || !DisplayPowerService.IsForegroundFullscreen())
                        {
                            AnimatedLockOverlay.Launch();
                        }
                    }
                }
            }
            catch { }

            if (!GamingModeEngine.IsAutoGamingEnabled()) return;
            string runningGame = GamingModeEngine.DetectRunningGame();

            if (!string.IsNullOrEmpty(runningGame) && !_autoGamingTriggered)
            {
                _autoGamingTriggered = true;
                ApplyGamingModeState(true, true);
                if (_activeTab == "dashboard") LoadTab("dashboard");
            }
            else if (string.IsNullOrEmpty(runningGame) && _autoGamingTriggered)
            {
                _autoGamingTriggered = false;
                ApplyGamingModeState(false, true);
                if (_activeTab == "dashboard") LoadTab("dashboard");
            }
        }

        private void ShowToast(string message)
        {
            _toastText.Text = message;
            _toastBanner.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }
    }
}
