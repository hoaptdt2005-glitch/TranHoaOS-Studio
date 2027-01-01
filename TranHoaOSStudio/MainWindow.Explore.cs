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
        private UIElement BuildExplorePage(SystemSnapshot snap)
        {
            var stack = new StackPanel();
            var inactiveBg = IosTheme.BgPillInactive;

            // 4-Column Live Current Screens Preview (Desktop / Lock Screen / Screensaver / Boot Screen)
            var previewGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            string deskPath = SystemService.GetCurrentDesktopMediaPath();
            string lockPath = SystemService.GetCurrentLockScreenPath();
            var ssCfgTop = DisplayPowerService.LoadConfig();
            string ssPreviewPath = !string.IsNullOrEmpty(ssCfgTop.ScreensaverVideoPath) && File.Exists(ssCfgTop.ScreensaverVideoPath)
                ? ssCfgTop.ScreensaverVideoPath
                : deskPath;
            string ssSubText = (ssCfgTop.ScreensaverTimeoutMin > 0 ? (ssCfgTop.ScreensaverTimeoutMin + "p • ") : "Tắt • ")
                + (string.IsNullOrEmpty(ssPreviewPath) ? "Chưa chọn" : Path.GetFileName(ssPreviewPath));
            string bootPath = SystemService.GetCurrentBootLogoPath();
            bool bootVidEnabled = SystemService.HasRunEntry("TranHoaDevBootIntro");
            string bootVid  = SystemService.GetBootIntroTheme();
            string uefiPreview = Path.Combine(AppPaths.DualBootDir, "assets", "splash_preview_1920x1080.png");
            string bootPreviewPath = (!bootVidEnabled && File.Exists(uefiPreview)) ? uefiPreview : bootPath;
            if (bootVidEnabled && bootVid.StartsWith("video:", StringComparison.OrdinalIgnoreCase))
            {
                string vidFile = bootVid.Substring(6);
                if (File.Exists(vidFile + ".jpg")) bootPreviewPath = vidFile + ".jpg";
                else if (File.Exists(vidFile + ".png")) bootPreviewPath = vidFile + ".png";
            }

            var cDesk = BuildCurrentScreenCard(
                "Màn hình chính",
                string.IsNullOrEmpty(deskPath) ? "Chưa chọn" : Path.GetFileName(deskPath),
                deskPath,
                "Đổi",
                IosTheme.IosBlue,
                () =>
                {
                    var dlg = new OpenFileDialog { Title = "Chọn ảnh/video Màn hình chính", Filter = "Media|*.mp4;*.wmv;*.mov;*.png;*.jpg;*.jpeg" };
                    if (dlg.ShowDialog() == true) { SystemService.ChangeLiteWallMedia(dlg.FileName); ShowToast("Đã đổi màn hình chính!"); LoadTab("explore"); }
                });
            var cLock = BuildCurrentScreenCard(
                "Màn hình khóa",
                string.IsNullOrEmpty(lockPath) ? "Windows Spotlight" : Path.GetFileName(lockPath),
                lockPath,
                "Đổi",
                IosTheme.IosTeal,
                () =>
                {
                    var dlg = new OpenFileDialog { Title = "Chọn ảnh hoặc video cho Màn hình khóa & Màn hình chờ động", Filter = "Ảnh & Video|*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.webm;*.gif" };
                    if (dlg.ShowDialog() == true)
                    {
                        string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
                        if (ext == ".mp4" || ext == ".webm" || ext == ".gif")
                            ShowToast(DisplayPowerService.ApplyVideoAsLockAndScreensaver(dlg.FileName));
                        else
                            ShowToast(SystemService.UpdateLockScreenOnly(dlg.FileName));
                        LoadTab("explore");
                    }
                });
            var cSs = BuildCurrentScreenCard(
                "Màn hình chờ",
                ssSubText,
                ssPreviewPath,
                "Chạy thử",
                IosTheme.IosGreen,
                () => ShowToast(AnimatedLockOverlay.Launch()));
            var cBoot = BuildCurrentScreenCard(
                bootVidEnabled ? "Khởi động (Video)" : "Khởi động (UEFI)",
                bootVidEnabled
                    ? (bootVid.StartsWith("video:") ? Path.GetFileName(bootVid.Substring(6)) : bootVid.Replace("_", " ").ToUpperInvariant())
                    : "TranHoaDev UEFI Logo",
                bootPreviewPath,
                bootVidEnabled ? "Demo" : "Nạp UEFI",
                IosTheme.IosPurple,
                () =>
                {
                    if (bootVidEnabled) SystemService.PreviewBootIntro();
                    else
                    {
                        string err;
                        if (!SystemService.RunElevatedPs1(Path.Combine(SystemService.DualBootDir, "5_Apply_TranHoaDev_BootLogo.ps1"), out err))
                            ShowToast(err);
                        else
                            ShowToast("Đang nạp Logo TranHoaDev vào UEFI...");
                    }
                });

            Grid.SetColumn(cDesk, 0);
            Grid.SetColumn(cLock, 2);
            Grid.SetColumn(cSs, 4);
            Grid.SetColumn(cBoot, 6);
            previewGrid.Children.Add(cDesk);
            previewGrid.Children.Add(cLock);
            previewGrid.Children.Add(cSs);
            previewGrid.Children.Add(cBoot);
            stack.Children.Add(previewGrid);

            // Segmented Control Row + Quick "+ Chọn từ máy"
            var segRow = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            segRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (_exploreSubTab == "screensaver") _exploreSubTab = "litewall";
            var seg = new IosSegmentedControl(new[]
            {
                new KeyValuePair<string, string>("online", "Khám phá Online"),
                new KeyValuePair<string, string>("local", "Đã tải về máy"),
                new KeyValuePair<string, string>("litewall", "Cài đặt Phát & Chờ"),
                new KeyValuePair<string, string>("uefi", "Khóa & UEFI")
            }, _exploreSubTab, key =>
            {
                _exploreSubTab = key;
                if (key == "local") _exploreSource = "local";
                else if (key == "online" && _exploreSource == "local") _exploreSource = "home";
                LoadTab("explore");
            });
            Grid.SetColumn(seg, 0);
            segRow.Children.Add(seg);

            var pickLocalBtn = IosTheme.CreatePillButton("+ Chọn ảnh / Video", IosTheme.IosGreen, () =>
            {
                var dlg = new OpenFileDialog
                {
                    Title = "Chọn Ảnh hoặc Video nền động từ máy",
                    Filter = "Media (*.mp4;*.wmv;*.mov;*.png;*.jpg;*.jpeg)|*.mp4;*.wmv;*.mov;*.png;*.jpg;*.jpeg|All Files|*.*"
                };
                if (dlg.ShowDialog() == true)
                {
                    SystemService.ChangeLiteWallMedia(dlg.FileName);
                    ShowToast("Đã áp dụng: " + Path.GetFileName(dlg.FileName));
                    LoadTab("explore");
                }
            }, true);
            pickLocalBtn.Margin = new Thickness(0, 0, 0, 14);
            Grid.SetColumn(pickLocalBtn, 1);
            segRow.Children.Add(pickLocalBtn);
            stack.Children.Add(segRow);

            // SUB-TAB 4: Lock Screen & UEFI Boot Logo (consolidated from old Boot tab)
            if (_exploreSubTab == "uefi")
            {
                stack.Children.Add(BuildBootPage(snap));
                return stack;
            }

            // SUB-TAB 3: Merged LiteWall Engine + Animated Screensaver Settings
            if (_exploreSubTab == "litewall")
            {
                var lwCard = new StackPanel();
                var runToggle = new IosToggleSwitch(snap.LiteWallRunning);
                runToggle.Toggled += on => { SystemService.SetLiteWallRunning(on); ShowToast(on ? "LiteWall 4K: BẬT" : "LiteWall 4K: TẮT"); SyncTopModeChip(SystemService.CaptureSnapshot()); };
                lwCard.Children.Add(IosTheme.CreateSettingRow("\uE768", IosTheme.IosPink, "Chạy hình nền động LiteWall 4K", null, runToggle, true));

                var audioToggle = new IosToggleSwitch(!SystemService.GetLiteWallMuted());
                audioToggle.Toggled += on => { SystemService.SetLiteWallMuted(!on); ShowToast(on ? "Âm thanh nền động: BẬT" : "Âm thanh nền động: TẮT"); };
                lwCard.Children.Add(IosTheme.CreateSettingRow("\uE767", IosTheme.IosOrange, "Âm thanh Video nền động", null, audioToggle, true));

                var startToggle = new IosToggleSwitch(snap.LiteWallStartup);
                startToggle.Toggled += on => { SystemService.SetStartupEntry("LiteWall", SystemService.LiteWallExe, on); ShowToast(on ? "LiteWall tự chạy: BẬT" : "LiteWall tự chạy: TẮT"); };
                lwCard.Children.Add(IosTheme.CreateSettingRow("\uE7E8", IosTheme.IosGreen, "Khởi động cùng Windows", null, startToggle, true));

                var extRow = new StackPanel { Orientation = Orientation.Horizontal };
                extRow.Children.Add(IosTheme.CreatePillButton("MoeWalls ↗", inactiveBg, () => { string err; SystemService.LaunchFile("https://moewalls.com/", out err); }, true));
                extRow.Children.Add(new Border { Width = 6 });
                extRow.Children.Add(IosTheme.CreatePillButton("Pinterest ↗", inactiveBg, () => { string err; SystemService.LaunchFile("https://www.pinterest.com/search/pins/?q=4k%20wallpaper", out err); }, true));
                lwCard.Children.Add(IosTheme.CreateSettingRow("\uE774", IosTheme.IosBlue, "Kho nền động bên ngoài", null, extRow, false));

                stack.Children.Add(IosTheme.CreateCard(lwCard));
                stack.Children.Add(IosTheme.CreateSectionHeader("Màn hình chờ động (Screensaver)"));
                stack.Children.Add(BuildScreensaverSettingsCard(inactiveBg, "explore"));
                return stack;
            }

            // SUB-TAB 2: Local Downloaded Library
            if (_exploreSubTab == "local")
            {
                var localItems = OnlineCatalog.ListLocalDownloadedLibrary();
                _currentCatalogItems = localItems;
                var localWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                for (int i = 0; i < localItems.Count; i++)
                    localWrap.Children.Add(BuildCatalogCard(localItems[i], i));

                if (localItems.Count == 0)
                {
                    stack.Children.Add(IosTheme.CreateCard(new TextBlock
                    {
                        Text = "Chưa có ảnh hoặc video nào được tải về máy.",
                        FontFamily = IosTheme.UiFont,
                        FontSize = 13,
                        Foreground = IosTheme.TextSecondary,
                        Margin = new Thickness(6, 14, 6, 14)
                    }));
                }
                else
                {
                    stack.Children.Add(IosTheme.CreateSectionHeader("Thư viện trên máy (" + localItems.Count + " mục)"));
                    stack.Children.Add(localWrap);
                }
                return stack;
            }

            // SUB-TAB 1: Online 4K & Boot Video Explorer
            var filterCard = new StackPanel();
            var searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var searchBox = new IosSearchBox("Tìm hình nền 4K, Anime, Cyberpunk, Boot Video...", _exploreQuery);
            Grid.SetColumn(searchBox, 0);
            searchGrid.Children.Add(searchBox);

            var resultsWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            var statusLbl = new TextBlock
            {
                Text = "Đang tải...",
                FontFamily = IosTheme.UiFont,
                FontSize = 12,
                Foreground = IosTheme.TextSecondary,
                Margin = new Thickness(4, 2, 0, 8)
            };

            var pageBar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 4) };
            var pageLbl = new TextBlock
            {
                Text = "Trang " + _explorePage,
                FontFamily = IosTheme.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = IosTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 14, 0)
            };

            Action<string, int> runSearch = null;
            runSearch = (q, pg) =>
            {
                _exploreQuery = (q ?? "").Trim();
                _explorePage = Math.Max(1, pg);
                searchBox.Text = _exploreQuery;
                pageLbl.Text = "Trang " + _explorePage;
                resultsWrap.Children.Clear();

                if (!string.IsNullOrEmpty(_exploreQuery))
                    TasteTracker.RecordInterest(_exploreQuery);

                string src = _exploreSource;
                if (src == "home" && !string.IsNullOrEmpty(_exploreQuery))
                    src = "wallhaven";

                int targetPage = _explorePage;
                string targetQ = _exploreQuery;
                statusLbl.Text = string.IsNullOrEmpty(targetQ)
                    ? ("Đang tải trang " + targetPage + "...")
                    : ("Đang tìm \"" + targetQ + "\" • Trang " + targetPage + "...");

                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        List<CatalogItem> items;
                        if (src == "home") items = OnlineCatalog.FetchHomeFeed(targetPage);
                        else if (src == "live4k") items = OnlineCatalog.SearchLiveWallpapers4K(targetQ, targetPage);
                        else if (src == "konachan") items = OnlineCatalog.SearchKonachan(targetQ, targetPage);
                        else if (src == "nasa") items = OnlineCatalog.SearchNasaSpace(targetQ, targetPage);
                        else if (src == "bing") items = OnlineCatalog.FetchBingUhdDaily(8);
                        else if (src == "bootvideo") items = OnlineCatalog.SearchSteamDeckRepo(targetQ, targetPage);
                        else items = OnlineCatalog.SearchWallhaven(targetQ, targetPage, "latest");

                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _currentCatalogItems = items;
                            resultsWrap.Children.Clear();
                            statusLbl.Text = items.Count > 0
                                ? ("Trang " + targetPage + "  •  " + items.Count + " kết quả  •  Bấm ảnh để xem trước phóng to")
                                : "Không có kết quả ở trang này.";

                            for (int i = 0; i < items.Count; i++)
                                resultsWrap.Children.Add(BuildCatalogCard(items[i], i));
                        }));
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.BeginInvoke(new Action(() => statusLbl.Text = "Lỗi kết nối kho: " + ex.Message));
                    }
                });
            };

            searchBox.QuerySubmitted += q => runSearch(q, 1);
            var goBtn = IosTheme.CreatePillButton("Tìm", IosTheme.IosBlue, () => runSearch(searchBox.Text, 1));
            goBtn.Height = 36;
            goBtn.CornerRadius = new CornerRadius(10);
            goBtn.Padding = new Thickness(16, 0, 16, 0);
            ((TextBlock)goBtn.Child).VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(goBtn, 2);
            searchGrid.Children.Add(goBtn);
            filterCard.Children.Add(searchGrid);

            // Source pills
            var srcRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var sources = new[]
            {
                new[] { "home",      "Mới & Hot",      "blue" },
                new[] { "live4k",    "🎬 Nền động 4K", "green" },
                new[] { "wallhaven", "Wallhaven 4K",   "blue" },
                new[] { "konachan",  "Konachan Anime", "pink" },
                new[] { "nasa",      "🌌 NASA 4K",     "teal" },
                new[] { "bing",      "Bing UHD",       "teal" },
                new[] { "bootvideo", "Video Boot",     "purple" }
            };
            foreach (var s in sources)
            {
                string sk = s[0];
                string sl = s[1];
                Brush activeCol = s[2] == "green" ? IosTheme.IosGreen : (s[2] == "pink" ? IosTheme.IosPink : (s[2] == "teal" ? IosTheme.IosTeal : (s[2] == "purple" ? IosTheme.IosPurple : IosTheme.IosBlue)));
                var b = IosTheme.CreatePillButton(sl, _exploreSource == sk ? activeCol : inactiveBg, () =>
                {
                    _exploreSource = sk;
                    _explorePage = 1;
                    if (sk == "home" || sk == "bing") _exploreQuery = "";
                    LoadTab("explore");
                }, true);
                b.Margin = new Thickness(0, 2, 6, 2);
                srcRow.Children.Add(b);
            }

            // Divider dot + Personalized quick tags
            srcRow.Children.Add(new TextBlock
            {
                Text = "•",
                Foreground = IosTheme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 10, 0)
            });
            foreach (string tag in TasteTracker.GetTopRecommendations(5))
            {
                string t = tag;
                var chip = IosTheme.CreatePillButton(t, new SolidColorBrush(Color.FromRgb(36, 36, 44)), () => runSearch(t, 1), true);
                chip.Margin = new Thickness(0, 2, 6, 2);
                srcRow.Children.Add(chip);
            }
            filterCard.Children.Add(srcRow);
            stack.Children.Add(IosTheme.CreateCard(filterCard, new Thickness(14, 12, 14, 12)));

            stack.Children.Add(statusLbl);
            stack.Children.Add(resultsWrap);

            pageBar.Children.Add(IosTheme.CreatePillButton("← Trang trước", inactiveBg, () => { if (_explorePage > 1) runSearch(_exploreQuery, _explorePage - 1); }, true));
            pageBar.Children.Add(pageLbl);
            pageBar.Children.Add(IosTheme.CreatePillButton("Trang sau →", IosTheme.IosBlue, () => runSearch(_exploreQuery, _explorePage + 1), true));
            stack.Children.Add(pageBar);

            runSearch(_exploreQuery, _explorePage);
            return stack;
        }

        private Border BuildCurrentScreenCard(string title, string subtitle, string mediaPath, string btnText, Brush btnBg, Action onClick)
        {
            var col = new StackPanel();
            var frame = new Border
            {
                Height = 116,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromRgb(14, 16, 22)),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 0, 8)
            };

            var visualGrid = new Grid();
            bool isVid = !string.IsNullOrEmpty(mediaPath) &&
                (mediaPath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                 mediaPath.EndsWith(".wmv", StringComparison.OrdinalIgnoreCase) ||
                 mediaPath.EndsWith(".mov", StringComparison.OrdinalIgnoreCase));

            if (isVid && File.Exists(mediaPath))
            {
                var me = new MediaElement
                {
                    Source = new Uri(mediaPath, UriKind.Absolute),
                    LoadedBehavior = MediaState.Manual,
                    UnloadedBehavior = MediaState.Manual,
                    IsMuted = true,
                    Stretch = Stretch.UniformToFill
                };
                me.Loaded += (s, e) => { try { me.Play(); } catch { } };
                me.MediaEnded += (s, e) => { me.Position = TimeSpan.FromMilliseconds(1); me.Play(); };
                me.Unloaded += (s, e) => { try { me.Stop(); me.Close(); } catch { } };
                visualGrid.Children.Add(me);

                visualGrid.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(175, 0, 0, 0)),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 2, 7, 2),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(7),
                    Child = new TextBlock { Text = "● LIVE 4K", FontFamily = IosTheme.UiFont, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = IosTheme.IosGreen }
                });
            }
            else if (!string.IsNullOrEmpty(mediaPath) && File.Exists(mediaPath))
            {
                try
                {
                    byte[] raw = File.ReadAllBytes(mediaPath);
                    using (var ms = new MemoryStream(raw))
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.StreamSource = ms;
                        bmp.DecodePixelWidth = 480;
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.EndInit();
                        bmp.Freeze();
                        var img = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        visualGrid.Children.Add(img);
                    }
                }
                catch (Exception ex)
                {
                    visualGrid.Children.Add(new TextBlock
                    {
                        Text = "Lỗi ảnh: " + ex.Message,
                        FontSize = 10,
                        Foreground = IosTheme.TextSecondary,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(8)
                    });
                }
            }
            else
            {
                visualGrid.Children.Add(new TextBlock
                {
                    Text = "Chưa có ảnh",
                    FontFamily = IosTheme.UiFont,
                    FontSize = 11.5,
                    Foreground = IosTheme.TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            frame.Child = visualGrid;
            col.Children.Add(frame);

            var foot = new Grid();
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            txt.Children.Add(new TextBlock { Text = title, FontFamily = IosTheme.UiFont, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = IosTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis });
            txt.Children.Add(new TextBlock { Text = subtitle, FontFamily = IosTheme.UiFont, FontSize = 10.5, Foreground = IosTheme.TextSecondary, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(txt, 0);
            foot.Children.Add(txt);

            var btn = IosTheme.CreatePillButton(btnText, btnBg, onClick);
            Grid.SetColumn(btn, 1);
            foot.Children.Add(btn);
            col.Children.Add(foot);

            return new Border
            {
                Background = IosTheme.BgCard,
                BorderBrush = IosTheme.Hairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10),
                Child = col
            };
        }

        private Border BuildCatalogCard(CatalogItem item, int itemIndex)
        {
            var card = new Border
            {
                Width = 228,
                Background = IosTheme.BgCard,
                BorderBrush = IosTheme.Hairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(0, 0, 12, 12),
                Padding = new Thickness(10)
            };

            var col = new StackPanel();
            var imgBox = new Border
            {
                Height = 114,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromRgb(16, 16, 20)),
                ClipToBounds = true,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 0, 8)
            };
            var imgOverlayGrid = new Grid();
            if (!string.IsNullOrEmpty(item.ThumbUrl))
            {
                var img = new Image { Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                imgOverlayGrid.Children.Add(img);

                if (File.Exists(item.ThumbUrl))
                {
                    try
                    {
                        byte[] raw = File.ReadAllBytes(item.ThumbUrl);
                        using (var ms = new MemoryStream(raw))
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.StreamSource = ms;
                            bmp.DecodePixelWidth = 320;
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.EndInit();
                            bmp.Freeze();
                            img.Source = bmp;
                        }
                    }
                    catch { }
                }
                else
                {
                    string thumbUrl = item.ThumbUrl;
                    BitmapImage cached = TryGetCachedThumb(thumbUrl);
                    if (cached != null)
                    {
                        img.Source = cached;
                    }
                    else
                    {
                        ThreadPool.QueueUserWorkItem(_ =>
                        {
                            try
                            {
                                using (var wc = new System.Net.WebClient())
                                {
                                    wc.Headers[System.Net.HttpRequestHeader.UserAgent] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) TranHoaOSStudio/2.0";
                                    byte[] bytes = wc.DownloadData(thumbUrl);
                                    var bmp = StoreCachedThumb(thumbUrl, bytes, 320);
                                    if (bmp != null)
                                        Dispatcher.BeginInvoke(new Action(() => img.Source = bmp));
                                }
                            }
                            catch { }
                        });
                    }
                }
            }
            else if (item.Kind == "local_livewall")
            {
                imgOverlayGrid.Children.Add(new TextBlock
                {
                    Text = "🎬 VIDEO 4K",
                    FontFamily = IosTheme.UiFont,
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = IosTheme.IosGreen,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            bool isImageKind = (item.Kind == "wallpaper" || item.Kind == "local_wallpaper");
            var hoverBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(165, 0, 0, 0)),
                Opacity = 0,
                Child = new TextBlock
                {
                    Text = isImageKind ? "🔍 Xem trước" : "▶ Phát thử",
                    FontFamily = IosTheme.UiFont,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            imgOverlayGrid.Children.Add(hoverBadge);
            imgBox.Child = imgOverlayGrid;
            imgBox.MouseEnter += (s, e) => hoverBadge.Opacity = 1;
            imgBox.MouseLeave += (s, e) => hoverBadge.Opacity = 0;
            imgBox.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                if (isImageKind) ShowImagePreviewModal(itemIndex);
                else if (item.Kind == "online_livewall") PreviewOnlineLiveWallpaper(item);
                else { ShowToast("Đang phát xem trước trực tiếp..."); SystemService.StreamVideoPreview(item.PreviewUrl); }
            };
            col.Children.Add(imgBox);

            col.Children.Add(new TextBlock
            {
                Text = item.Title,
                FontFamily = IosTheme.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = IosTheme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            col.Children.Add(new TextBlock
            {
                Text = item.Source + " • " + item.Meta,
                FontFamily = IosTheme.UiFont,
                FontSize = 10.5,
                Foreground = IosTheme.TextSecondary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 8)
            });

            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            if (item.Kind == "local_wallpaper" || item.Kind == "local_livewall")
            {
                actions.Children.Add(IosTheme.CreatePillButton("Đặt nền", IosTheme.IosBlue, () =>
                {
                    SystemService.ChangeLiteWallMedia(item.DownloadUrl);
                    ShowToast("Đã đổi màn hình chính: " + item.Title);
                    LoadTab("explore");
                }, true));
                if (item.Kind == "local_wallpaper")
                {
                    actions.Children.Add(new Border { Width = 5 });
                    actions.Children.Add(IosTheme.CreatePillButton("Khóa", IosTheme.BgPillInactive, () =>
                    {
                        ShowToast(SystemService.UpdateLockScreenOnly(item.DownloadUrl));
                        LoadTab("explore");
                    }, true));
                }
                else if (item.Kind == "local_livewall")
                {
                    actions.Children.Add(new Border { Width = 5 });
                    actions.Children.Add(IosTheme.CreatePillButton("Màn chờ", IosTheme.IosTeal, () =>
                    {
                        ShowToast(DisplayPowerService.ApplyVideoAsLockAndScreensaver(item.DownloadUrl));
                        LoadTab("explore");
                    }, true));
                }
                actions.Children.Add(new Border { Width = 5 });
                actions.Children.Add(IosTheme.CreatePillButton("Xóa", new SolidColorBrush(Color.FromRgb(175, 46, 62)), () =>
                {
                    ShowToast(OnlineCatalog.DeleteLocalItem(item));
                    LoadTab("explore");
                }, true));
            }
            else if (item.Kind == "local_bootvideo")
            {
                actions.Children.Add(IosTheme.CreatePillButton("Đặt Boot", IosTheme.IosPurple, () =>
                {
                    SystemService.SetBootIntroTheme("video:" + item.DownloadUrl);
                    ShowToast("Đã đặt Video Boot: " + item.Title);
                    LoadTab("explore");
                }, true));
                actions.Children.Add(new Border { Width = 5 });
                actions.Children.Add(IosTheme.CreatePillButton("Xóa", new SolidColorBrush(Color.FromRgb(175, 46, 62)), () =>
                {
                    ShowToast(OnlineCatalog.DeleteLocalItem(item));
                    LoadTab("explore");
                }, true));
            }
            else if (item.Kind == "online_livewall")
            {
                actions.Children.Add(IosTheme.CreatePillButton("Xem trước", IosTheme.BgPillInactive, () => PreviewOnlineLiveWallpaper(item), true));
                actions.Children.Add(new Border { Width = 5 });
                actions.Children.Add(IosTheme.CreatePillButton("Nền 4K", IosTheme.IosGreen, () => DownloadAndSetOnlineLiveWall(item, false), true));
                actions.Children.Add(new Border { Width = 5 });
                actions.Children.Add(IosTheme.CreatePillButton("Chờ", IosTheme.IosTeal, () => DownloadAndSetOnlineLiveWall(item, true), true));
            }
            else if (item.Kind == "wallpaper")
            {
                actions.Children.Add(IosTheme.CreatePillButton("Đặt nền", IosTheme.IosBlue, () => DownloadAndSetWallpaper(item)));
                actions.Children.Add(new Border { Width = 6 });
                actions.Children.Add(IosTheme.CreatePillButton("Khóa", new SolidColorBrush(Color.FromRgb(54, 54, 62)), () => DownloadAndSetLockScreen(item)));
            }
            else
            {
                actions.Children.Add(IosTheme.CreatePillButton("Xem trước", new SolidColorBrush(Color.FromRgb(54, 54, 62)), () =>
                {
                    ShowToast("Đang phát xem trước trực tiếp...");
                    SystemService.StreamVideoPreview(item.PreviewUrl);
                }));
                actions.Children.Add(new Border { Width = 6 });
                actions.Children.Add(IosTheme.CreatePillButton("Tải & Cài", IosTheme.IosPurple, () =>
                {
                    ShowToast("Đang tải Video Boot: " + item.Title + "...");
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try
                        {
                            string saved = OnlineCatalog.DownloadToFolder(
                                item.DownloadUrl,
                                AppPaths.BootVideosDir,
                                item.Id + ".webm");
                            if (!string.IsNullOrEmpty(item.ThumbUrl))
                            {
                                try { OnlineCatalog.DownloadToFolder(item.ThumbUrl, AppPaths.BootVideosDir, item.Id + ".webm.jpg"); } catch { }
                            }
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                SystemService.SetBootIntroTheme("video:" + saved);
                                ShowToast("Đã cài Video Boot! Đang phát thử...");
                                LoadTab(_activeTab);
                                SystemService.PreviewBootIntro();
                            }));
                        }
                        catch (Exception ex) { Dispatcher.BeginInvoke(new Action(() => ShowToast("Lỗi tải video: " + ex.Message))); }
                    });
                }));
            }

            col.Children.Add(actions);
            card.Child = col;
            return card;
        }

        private void PreviewOnlineLiveWallpaper(CatalogItem item)
        {
            ShowToast("Đang nạp bản xem trước siêu nhanh (luồng nhẹ)...");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string previewUrl = OnlineCatalog.ResolveArchivePreviewUrl(item.Id);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (string.IsNullOrEmpty(previewUrl)) ShowToast("Mục này không có file MP4 trực tiếp.");
                        else { ShowToast("Đang phát xem trước (có đệm cache)..."); SystemService.StreamVideoPreview(previewUrl); }
                    }));
                }
                catch (Exception ex) { Dispatcher.BeginInvoke(new Action(() => ShowToast("Lỗi phát thử: " + ex.Message))); }
            });
        }

        private void DownloadAndSetOnlineLiveWall(CatalogItem item, bool asScreensaver = false)
        {
            ShowToast((asScreensaver ? "Đang tải Video Màn hình chờ 4K: " : "Đang tải Video nền động 4K: ") + item.Title + "...");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string mp4Url = OnlineCatalog.ResolveArchiveMp4Url(item.Id);
                    if (string.IsNullOrEmpty(mp4Url))
                    {
                        Dispatcher.BeginInvoke(new Action(() => ShowToast("Không tìm thấy file MP4 trong mục này.")));
                        return;
                    }
                    string safeId = item.Id.Replace("/", "_").Replace("\\", "_");
                    string saved = OnlineCatalog.DownloadToFolder(
                        mp4Url,
                        AppPaths.WallpapersDir,
                        "live4k_" + safeId + ".mp4",
                        (pct, rec, tot) =>
                        {
                            string mb = tot > 0
                                ? string.Format(" ({0:F1}/{1:F1} MB)", rec / 1048576.0, tot / 1048576.0)
                                : "";
                            Dispatcher.BeginInvoke(new Action(() => ShowToast("Đang tải Video 4K (đa luồng)... " + pct + "%" + mb)));
                        });
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (asScreensaver)
                        {
                            ShowToast(DisplayPowerService.ApplyVideoAsLockAndScreensaver(saved));
                        }
                        else
                        {
                            SystemService.ChangeLiteWallMedia(saved);
                            ShowToast("Đã tải & đặt Nền động 4K: " + item.Title);
                        }
                        LoadTab(_activeTab);
                    }));
                }
                catch (Exception ex) { Dispatcher.BeginInvoke(new Action(() => ShowToast("Lỗi tải nền động: " + ex.Message))); }
            });
        }

        private void DownloadAndSetWallpaper(CatalogItem item)
        {
            if (!string.IsNullOrEmpty(_exploreQuery)) TasteTracker.RecordInterest(_exploreQuery);
            ShowToast("Đang tải ảnh gốc " + item.Title + "...");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string ext = Path.GetExtension(item.DownloadUrl);
                    if (string.IsNullOrEmpty(ext) || ext.Length > 5) ext = ".jpg";
                    string saved = OnlineCatalog.DownloadToFolder(
                        item.DownloadUrl,
                        AppPaths.WallpapersDir,
                        item.Id + ext);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        SystemService.ChangeLiteWallMedia(saved);
                        ShowToast("Đã đặt hình nền 4K: " + item.Id + ext);
                    }));
                }
                catch (Exception ex) { Dispatcher.BeginInvoke(new Action(() => ShowToast("Lỗi tải: " + ex.Message))); }
            });
        }

        private void DownloadAndSetLockScreen(CatalogItem item)
        {
            ShowToast("Đang tải ảnh Màn hình khóa...");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string ext = Path.GetExtension(item.DownloadUrl);
                    if (string.IsNullOrEmpty(ext) || ext.Length > 5) ext = ".jpg";
                    string saved = OnlineCatalog.DownloadToFolder(
                        item.DownloadUrl,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TranHoaOSStudio"),
                        "lock_" + item.Id + ext);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ShowToast(SystemService.UpdateLockScreenOnly(saved));
                        LoadTab(_activeTab);
                    }));
                }
                catch (Exception ex) { Dispatcher.BeginInvoke(new Action(() => ShowToast("Lỗi: " + ex.Message))); }
            });
        }

        private void DownloadAndSetBoot(CatalogItem item)
        {
            ShowToast("Đang tải & xử lý riêng ảnh Boot Logo UEFI...");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string ext = Path.GetExtension(item.DownloadUrl);
                    if (string.IsNullOrEmpty(ext) || ext.Length > 5) ext = ".jpg";
                    string saved = OnlineCatalog.DownloadToFolder(
                        item.DownloadUrl,
                        Path.Combine(AppPaths.DualBootDir, "assets"),
                        item.Id + ext);
                    SystemService.UpdateBootLogoOnly(saved);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ShowToast("Đã cập nhật ảnh Boot Logo 1920×1080 BMP! Vào tab Khởi động bấm Cập nhật UEFI.");
                        LoadTab(_activeTab);
                    }));
                }
                catch (Exception ex) { Dispatcher.BeginInvoke(new Action(() => ShowToast("Lỗi: " + ex.Message))); }
            });
        }

        private void ShowImagePreviewModal(int startIndex)
        {
            if (_currentCatalogItems == null || _currentCatalogItems.Count == 0) return;
            int idx = Math.Max(0, Math.Min(startIndex, _currentCatalogItems.Count - 1));

            var modal = new Window
            {
                Title = "Xem trước ảnh 4K",
                Width = 980,
                Height = 640,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                WindowStyle = WindowStyle.None,
                Background = IosTheme.BgCanvas
            };
            modal.SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(modal).Handle;
                int pref = DWMWCP_ROUND;
                DwmSetWindowAttribute(h, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            };

            var outer = new Border
            {
                Background = IosTheme.BgCanvas,
                BorderBrush = new SolidColorBrush(Color.FromRgb(64, 64, 74)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var head = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var headTitle = new TextBlock
            {
                FontFamily = IosTheme.UiFont,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = IosTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            head.Children.Add(headTitle);
            var closeBtn = IosTheme.CreatePillButton("Đóng (ESC)", new SolidColorBrush(Color.FromRgb(56, 56, 64)), () => modal.Close());
            Grid.SetColumn(closeBtn, 1);
            head.Children.Add(closeBtn);
            Grid.SetRow(head, 0);
            grid.Children.Add(head);

            var imgHost = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromRgb(14, 14, 18)),
                ClipToBounds = true
            };
            var imgStack = new Grid();
            var loadingText = new TextBlock
            {
                Text = "Đang tải ảnh xem trước độ phân giải cao...",
                FontFamily = IosTheme.UiFont,
                FontSize = 13,
                Foreground = IosTheme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var previewImg = new Image { Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(previewImg, BitmapScalingMode.HighQuality);
            imgStack.Children.Add(loadingText);
            imgStack.Children.Add(previewImg);
            imgHost.Child = imgStack;
            Grid.SetRow(imgHost, 1);
            grid.Children.Add(imgHost);

            Action<int> loadAt = newIdx =>
            {
                idx = (newIdx + _currentCatalogItems.Count) % _currentCatalogItems.Count;
                var cur = _currentCatalogItems[idx];
                headTitle.Text = string.Format("({0}/{1})  {2}  •  {3}  •  {4}", idx + 1, _currentCatalogItems.Count, cur.Title, cur.Source, cur.Meta);
                previewImg.Source = null;
                loadingText.Text = "Đang tải ảnh gốc HD/4K sắc nét...";
                loadingText.Visibility = Visibility.Visible;

                string fullUrl = cur.DownloadUrl;
                int expectedIdx = idx;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        byte[] bytes;
                        if (File.Exists(fullUrl))
                        {
                            bytes = File.ReadAllBytes(fullUrl);
                        }
                        else
                        {
                            using (var wc = new System.Net.WebClient())
                            {
                                wc.Headers[System.Net.HttpRequestHeader.UserAgent] = "Mozilla/5.0 TranHoaOSStudio/1.0";
                                bytes = wc.DownloadData(fullUrl);
                            }
                        }
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.StreamSource = new MemoryStream(bytes);
                        bmp.DecodePixelWidth = 1440; // Crisp Full-HD+ decode even for 10K images, low RAM
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.EndInit();
                        bmp.Freeze();
                        modal.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (idx == expectedIdx)
                            {
                                previewImg.Source = bmp;
                                loadingText.Visibility = Visibility.Collapsed;
                            }
                        }));
                    }
                    catch
                    {
                        modal.Dispatcher.BeginInvoke(new Action(() => loadingText.Text = "Không tải được ảnh xem trước."));
                    }
                });
            };

            var foot = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var navBtns = new StackPanel { Orientation = Orientation.Horizontal };
            navBtns.Children.Add(IosTheme.CreatePillButton("← Ảnh trước", new SolidColorBrush(Color.FromRgb(50, 50, 58)), () => loadAt(idx - 1)));
            navBtns.Children.Add(new Border { Width = 8 });
            navBtns.Children.Add(IosTheme.CreatePillButton("Ảnh sau →", new SolidColorBrush(Color.FromRgb(50, 50, 58)), () => loadAt(idx + 1)));
            Grid.SetColumn(navBtns, 0);
            foot.Children.Add(navBtns);

            var actBtns = new StackPanel { Orientation = Orientation.Horizontal };
            actBtns.Children.Add(IosTheme.CreatePillButton("Nền chính", IosTheme.IosBlue, () =>
            {
                var cur = _currentCatalogItems[idx];
                modal.Close();
                if (cur.Kind == "local_wallpaper" && File.Exists(cur.DownloadUrl))
                {
                    SystemService.ChangeLiteWallMedia(cur.DownloadUrl);
                    ShowToast("Đã đổi màn hình chính: " + cur.Title);
                    LoadTab("explore");
                }
                else DownloadAndSetWallpaper(cur);
            }));
            actBtns.Children.Add(new Border { Width = 6 });
            actBtns.Children.Add(IosTheme.CreatePillButton("Màn hình khóa", IosTheme.IosTeal, () =>
            {
                var cur = _currentCatalogItems[idx];
                modal.Close();
                if (cur.Kind == "local_wallpaper" && File.Exists(cur.DownloadUrl))
                {
                    ShowToast(SystemService.UpdateLockScreenOnly(cur.DownloadUrl));
                    LoadTab("explore");
                }
                else DownloadAndSetLockScreen(cur);
            }));
            actBtns.Children.Add(new Border { Width = 6 });
            actBtns.Children.Add(IosTheme.CreatePillButton("Boot Logo UEFI", IosTheme.IosPurple, () =>
            {
                var cur = _currentCatalogItems[idx];
                modal.Close();
                if (cur.Kind == "local_wallpaper" && File.Exists(cur.DownloadUrl))
                {
                    ShowToast(SystemService.UpdateBootLogoOnly(cur.DownloadUrl));
                    LoadTab("explore");
                }
                else DownloadAndSetBoot(cur);
            }));
            Grid.SetColumn(actBtns, 2);
            foot.Children.Add(actBtns);

            Grid.SetRow(foot, 2);
            grid.Children.Add(foot);

            outer.Child = grid;
            modal.Content = outer;
            modal.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) modal.Close();
                else if (e.Key == Key.Left) loadAt(idx - 1);
                else if (e.Key == Key.Right) loadAt(idx + 1);
            };
            loadAt(idx);
            modal.ShowDialog();
        }


        private UIElement BuildBootPage(SystemSnapshot snap)
        {
            var stack = new StackPanel();
            var inactiveBg = IosTheme.BgPillInactive;

            var uefiCard = new StackPanel();
            var instantToggle = new IosToggleSwitch(SystemService.IsInstantStartupEnabled());
            instantToggle.Toggled += on => ShowToast(SystemService.SetInstantStartupEnabled(on));
            uefiCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE945", IosTheme.IosOrange, "Khởi chạy tức thì 0 giây (Bỏ độ trễ Win 11)",
                "Tắt chờ rảnh Explorer + Task AtLogOn cho LiteWall, Studio & Taskbar",
                instantToggle, true));

            uefiCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE72E", IosTheme.IosTeal, "Ảnh Màn hình khóa Windows (Lock Screen)", null,
                IosTheme.CreatePillButton("Chọn ảnh / video...", IosTheme.IosTeal, () =>
                {
                    var dlg = new OpenFileDialog { Title = "Chọn ảnh hoặc video trích khung hình cho Màn hình khóa", Filter = "Ảnh & Video|*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.webm;*.gif" };
                    if (dlg.ShowDialog() == true)
                    {
                        string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
                        ShowToast((ext == ".mp4" || ext == ".webm" || ext == ".gif")
                            ? DisplayPowerService.ApplyVideoAsLockAndScreensaver(dlg.FileName)
                            : SystemService.UpdateLockScreenOnly(dlg.FileName));
                    }
                }, true), true));
            uefiCard.Children.Add(IosTheme.CreateSettingRow(
                "\uEB9F", IosTheme.IosPurple, "Ảnh Boot Logo UEFI (1920×1080 BMP)", null,
                IosTheme.CreatePillButton("Chọn ảnh...", IosTheme.IosPurple, () =>
                {
                    var dlg = new OpenFileDialog { Title = "Chọn ảnh UEFI Boot Logo", Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp" };
                    if (dlg.ShowDialog() == true) ShowToast(SystemService.UpdateBootLogoOnly(dlg.FileName));
                }, true), true));
            uefiCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE777", IosTheme.IosGreen, "Nạp nhanh Logo TranHoaDev vào UEFI (HackBGRT)",
                "Hiển thị ngay đầu tiên trước màn hình nhập mật khẩu Windows",
                IosTheme.CreatePillButton("Nạp Logo UEFI", IosTheme.IosGreen, () =>
                {
                    string err;
                    if (!SystemService.RunElevatedPs1(Path.Combine(SystemService.DualBootDir, "5_Apply_TranHoaDev_BootLogo.ps1"), out err)) ShowToast(err);
                    else ShowToast("Đang nạp Logo vào phân vùng EFI...");
                }, true), true));
            uefiCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE943", IosTheme.IosBlue, "Cài mới / Sửa trình nạp HackBGRT Dual-Boot", null,
                IosTheme.CreatePillButton("Cài HackBGRT", inactiveBg, () =>
                {
                    string err;
                    if (!SystemService.RunElevatedPs1(Path.Combine(SystemService.DualBootDir, "1_Install_DualBootLogo.ps1"), out err)) ShowToast(err);
                }, true), true));
            uefiCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE74D", IosTheme.IosPink, "Gỡ HackBGRT về mặc định gốc", null,
                IosTheme.CreatePillButton("Gỡ bỏ", inactiveBg, () =>
                {
                    string err;
                    if (!SystemService.RunElevatedPs1(Path.Combine(SystemService.DualBootDir, "4_Uninstall_Restore_Original.ps1"), out err)) ShowToast(err);
                }, true), false));
            stack.Children.Add(IosTheme.CreateCard(uefiCard));

            return stack;
        }


        private UIElement BuildScreensaverSettingsCard(SolidColorBrush inactiveBg, string reloadTab)
        {
            var cfg = DisplayPowerService.LoadConfig();
            var ssCard = new StackPanel();
            var ssTimeWrap = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 480 };
            foreach (int m in new[] { 0, 1, 2, 3, 5, 10, 15, 30 })
            {
                int mins = m;
                string lbl = mins == 0 ? "Tắt" : (mins + " phút");
                var pill = IosTheme.CreatePillButton(lbl, cfg.ScreensaverTimeoutMin == mins ? IosTheme.IosBlue : inactiveBg, () =>
                {
                    var c = DisplayPowerService.LoadConfig();
                    c.ScreensaverTimeoutMin = mins;
                    DisplayPowerService.SaveConfig(c);
                    ShowToast(mins == 0 ? "Đã tắt tự động về Màn hình chờ động" : ("Tự về Màn hình chờ động sau " + mins + " phút không thao tác"));
                    LoadTab(reloadTab);
                }, true);
                pill.Margin = new Thickness(0, 2, 5, 2);
                ssTimeWrap.Children.Add(pill);
            }
            ssCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE823", IosTheme.IosTeal, "Thời gian tự về Màn hình chờ động",
                "Phát video 4K/GIF toàn màn hình kèm đồng hồ iOS khi máy rảnh",
                ssTimeWrap, true));

            var pauseFsToggle = new IosToggleSwitch(cfg.PauseOnFullscreen);
            pauseFsToggle.Toggled += on =>
            {
                var c = DisplayPowerService.LoadConfig();
                c.PauseOnFullscreen = on;
                DisplayPowerService.SaveConfig(c);
                ShowToast(on ? "Tạm dừng màn hình chờ khi chơi game/xem phim Fullscreen: BẬT" : "Tạm dừng khi Fullscreen: TẮT");
            };
            ssCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE7FC", IosTheme.IosGreen, "Tự tạm dừng khi đang Fullscreen / Chơi game",
                null, pauseFsToggle, true));

            var ssClockToggle = new IosToggleSwitch(cfg.ShowClockOverlay);
            ssClockToggle.Toggled += on =>
            {
                var c = DisplayPowerService.LoadConfig();
                c.ShowClockOverlay = on;
                DisplayPowerService.SaveConfig(c);
                ShowToast(on ? "Hiện đồng hồ & ngày giờ trên Màn hình chờ: BẬT" : "Ẩn đồng hồ (chỉ phát video toàn màn hình)");
            };
            ssCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE917", IosTheme.IosPurple, "Hiện đồng hồ & ngày giờ kiểu iOS",
                null, ssClockToggle, true));

            string curSsFile = string.IsNullOrEmpty(cfg.ScreensaverVideoPath) ? "Dùng chung Video Nền chính" : Path.GetFileName(cfg.ScreensaverVideoPath);
            var ssActionBtns = new StackPanel { Orientation = Orientation.Horizontal };
            ssActionBtns.Children.Add(IosTheme.CreatePillButton("Chọn Video/GIF...", inactiveBg, () =>
            {
                var dlg = new OpenFileDialog { Title = "Chọn Video/GIF cho Màn hình chờ & Khóa động", Filter = "Video & GIF|*.mp4;*.webm;*.wmv;*.mov;*.gif" };
                if (dlg.ShowDialog() == true)
                {
                    ShowToast(DisplayPowerService.ApplyVideoAsLockAndScreensaver(dlg.FileName));
                    LoadTab(reloadTab);
                }
            }, true));
            ssActionBtns.Children.Add(new Border { Width = 6 });
            ssActionBtns.Children.Add(IosTheme.CreatePillButton("Chạy ngay", IosTheme.IosBlue, () => ShowToast(AnimatedLockOverlay.Launch()), true));
            ssCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE714", IosTheme.IosBlue, "Video Màn hình chờ: " + curSsFile,
                null, ssActionBtns, false));

            return IosTheme.CreateCard(ssCard);
        }

    }
}
