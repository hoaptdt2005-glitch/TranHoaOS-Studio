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
        private UIElement BuildDashboardPage(SystemSnapshot snap)
        {
            var stack = new StackPanel();

            bool isGaming = !snap.LiteWallRunning && !snap.TranslucentTbRunning;
            bool isAuto = GamingModeEngine.IsAutoGamingEnabled();
            string runningGame = GamingModeEngine.DetectRunningGame();

            // Single Unified Expandable iOS Gaming Mode Card
            var inactiveProf = new SolidColorBrush(Color.FromRgb(42, 42, 52));
            string curProf = ProfileManager.GetActiveProfile();
            var dpCfgDash = DisplayPowerService.LoadConfig();
            bool dashLight = DisplayPowerService.GetIsWindowsLightTheme();

            // ================= ROW 1: 2-COLUMN HERO BENTO (62% Left Hero | 38% Right Actions) =================
            var heroGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.62, GridUnitType.Star) });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            // LEFT HERO CARD: Active 4K Wallpaper Backdrop + Status + Smart Profiles + Gaming Drawer
            var heroCard = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderBrush = new SolidColorBrush(Color.FromRgb(54, 54, 68)),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Background = new LinearGradientBrush(Color.FromRgb(24, 28, 42), Color.FromRgb(16, 16, 22), 135)
            };
            var heroLayers = new Grid();

            // Backdrop image via ImageBrush so it NEVER stretches card height vertically!
            string deskMedia = SystemService.GetCurrentDesktopMediaPath();
            string heroImgPath = (!string.IsNullOrEmpty(deskMedia) && File.Exists(deskMedia + ".jpg"))
                ? (deskMedia + ".jpg")
                : ((!string.IsNullOrEmpty(deskMedia) && File.Exists(deskMedia) && !deskMedia.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) ? deskMedia : null);
            if (!string.IsNullOrEmpty(heroImgPath))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 640;
                    bmp.UriSource = new Uri(heroImgPath, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    heroCard.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill, Opacity = 0.28 };
                }
                catch { }
            }
            // Dark glass scrim for crisp readability
            heroLayers.Children.Add(new Border
            {
                Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(170, 14, 16, 24), 0.0),
                        new GradientStop(Color.FromArgb(232, 14, 14, 20), 0.72),
                        new GradientStop(Color.FromArgb(245, 16, 16, 22), 1.0)
                    }, 90)
            });

            var heroContent = new StackPanel { Margin = new Thickness(20, 16, 20, 14) };

            // Hero Header: Greeting + Mode Status Pill + Expandable Gaming Settings Button
            var heroTop = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            heroTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            heroTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var heroTitleStack = new StackPanel();
            string greeting = DateTime.Now.Hour < 12 ? "Chào buổi sáng" : (DateTime.Now.Hour < 18 ? "Chào buổi chiều" : "Chào buổi tối");
            heroTitleStack.Children.Add(new TextBlock
            {
                Text = greeting + " • TranHoaOS Studio",
                FontFamily = IosTheme.UiFont,
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            });
            heroTitleStack.Children.Add(new TextBlock
            {
                Text = snap.CpuName + "  •  " + snap.ProcessCount + " tiến trình đang chạy",
                FontFamily = IosTheme.UiFont,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(178, 182, 196)),
                Margin = new Thickness(0, 3, 0, 0)
            });
            Grid.SetColumn(heroTitleStack, 0);
            heroTop.Children.Add(heroTitleStack);

            var heroRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            string pillLabel = isGaming
                ? (!string.IsNullOrEmpty(runningGame) ? runningGame.ToUpperInvariant() : "GAMING")
                : (isAuto ? "AUTO GAMING" : "STUDIO");
            bool greenState = isGaming || isAuto;
            var statusPill = new Border
            {
                Background = new SolidColorBrush(greenState ? Color.FromArgb(46, 48, 209, 88) : Color.FromArgb(46, 100, 210, 255)),
                BorderBrush = new SolidColorBrush(greenState ? Color.FromArgb(110, 48, 209, 88) : Color.FromArgb(110, 100, 210, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 5, 10, 5),
                Cursor = Cursors.Hand,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new Ellipse { Width = 7, Height = 7, Fill = greenState ? IosTheme.IosGreen : IosTheme.IosTeal, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock
                        {
                            Text = isGaming && _lastFreedRamMb > 0 ? (pillLabel + " • -" + _lastFreedRamMb + " MB") : pillLabel,
                            FontFamily = IosTheme.UiFont,
                            FontSize = 11,
                            FontWeight = FontWeights.Bold,
                            Foreground = greenState ? IosTheme.IosGreen : IosTheme.IosTeal
                        },
                        new TextBlock
                        {
                            Text = _gamingExpanded ? "  ▴" : "  ▾",
                            FontFamily = IosTheme.UiFont,
                            FontSize = 11,
                            Foreground = Brushes.White
                        }
                    }
                }
            };
            statusPill.MouseLeftButtonDown += (s, e) => { e.Handled = true; _gamingExpanded = !_gamingExpanded; LoadTab("dashboard"); };
            heroRight.Children.Add(statusPill);
            Grid.SetColumn(heroRight, 1);
            heroTop.Children.Add(heroRight);
            heroContent.Children.Add(heroTop);

            // Smart Profiles Bar integrated right inside Hero Card (clean typography, zero mixed emojis)
            var profGrid = new Grid { Margin = new Thickness(0, 2, 0, 12) };
            for (int i = 0; i < 4; i++) profGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var profDefs = new[]
            {
                new[] { "studio", "Studio", "blue" },
                new[] { "gaming", "Gaming", "green" },
                new[] { "focus",  "Focus",  "purple" },
                new[] { "eco",    "Eco",    "teal" }
            };
            for (int i = 0; i < profDefs.Length; i++)
            {
                string pk = profDefs[i][0];
                string pl = profDefs[i][1];
                Brush activeB = profDefs[i][2] == "green" ? IosTheme.IosGreen : (profDefs[i][2] == "purple" ? IosTheme.IosPurple : (profDefs[i][2] == "teal" ? IosTheme.IosTeal : IosTheme.IosBlue));
                var pb = IosTheme.CreatePillButton(pl, curProf == pk ? activeB : new SolidColorBrush(Color.FromArgb(190, 38, 38, 48)), () =>
                {
                    string msg = ProfileManager.ApplyProfile(pk, _widgets, gOn => ApplyGamingModeState(gOn, false));
                    ShowToast(msg);
                    LoadTab("dashboard");
                });
                pb.HorizontalAlignment = HorizontalAlignment.Stretch;
                ((TextBlock)pb.Child).HorizontalAlignment = HorizontalAlignment.Center;
                pb.Margin = new Thickness(i == 0 ? 0 : 5, 0, i == 3 ? 0 : 5, 0);
                Grid.SetColumn(pb, i);
                profGrid.Children.Add(pb);
            }
            heroContent.Children.Add(profGrid);

            // Adaptive Performance Governor Strip (ProBalance + Foreground Boost + Auto RAM Relief)
            var gov = PerformanceGovernor.GetStats();
            var govStrip = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(195, 22, 24, 34)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(46, 50, 66)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(12, 8, 12, 8)
            };
            var govGrid = new Grid();
            govGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            govGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var govInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            govInfo.Children.Add(new TextBlock
            {
                Text = "Điều phối hiệu năng tự động",
                FontFamily = IosTheme.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            });
            string govSub = gov.Enabled
                ? (gov.LastAction + " • Kìm nền: " + gov.TotalRestraints + " • Nén RAM: " + gov.TotalRamTrims)
                : "Đang tắt (ProBalance • Ưu tiên cửa sổ • Tự xả RAM)";
            govInfo.Children.Add(new TextBlock
            {
                Text = govSub,
                FontFamily = IosTheme.UiFont,
                FontSize = 11,
                Foreground = IosTheme.TextSecondary,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(govInfo, 0);
            govGrid.Children.Add(govInfo);

            var govRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            govRight.Children.Add(IosTheme.CreatePillButton("ProBalance", gov.ProBalanceEnabled && gov.Enabled ? IosTheme.IosTeal : inactiveProf, () =>
            {
                PerformanceGovernor.SetOptions(!gov.ProBalanceEnabled, gov.ForegroundBoostEnabled, gov.AutoRamReliefEnabled);
                ShowToast("ProBalance (EcoQoS kìm tiến trình nền): " + (!gov.ProBalanceEnabled ? "BẬT" : "TẮT"));
                LoadTab("dashboard");
            }, true));
            govRight.Children.Add(new Border { Width = 5 });
            govRight.Children.Add(IosTheme.CreatePillButton("Ưu tiên App", gov.ForegroundBoostEnabled && gov.Enabled ? IosTheme.IosBlue : inactiveProf, () =>
            {
                PerformanceGovernor.SetOptions(gov.ProBalanceEnabled, !gov.ForegroundBoostEnabled, gov.AutoRamReliefEnabled);
                ShowToast("Tự ưu tiên cửa sổ đang mở: " + (!gov.ForegroundBoostEnabled ? "BẬT" : "TẮT"));
                LoadTab("dashboard");
            }, true));
            govRight.Children.Add(new Border { Width = 5 });
            govRight.Children.Add(IosTheme.CreatePillButton("Tự xả RAM", gov.AutoRamReliefEnabled && gov.Enabled ? IosTheme.IosGreen : inactiveProf, () =>
            {
                PerformanceGovernor.SetOptions(gov.ProBalanceEnabled, gov.ForegroundBoostEnabled, !gov.AutoRamReliefEnabled);
                ShowToast("Tự nén RAM khi >78%: " + (!gov.AutoRamReliefEnabled ? "BẬT" : "TẮT"));
                LoadTab("dashboard");
            }, true));
            govRight.Children.Add(new Border { Width = 8 });
            var govToggle = new IosToggleSwitch(gov.Enabled);
            govToggle.Toggled += on =>
            {
                PerformanceGovernor.SetEnabled(on);
                ShowToast(on ? "Đã bật Điều phối hiệu năng tự động" : "Đã tắt Điều phối hiệu năng tự động");
                LoadTab("dashboard");
            };
            govRight.Children.Add(govToggle);
            Grid.SetColumn(govRight, 1);
            govGrid.Children.Add(govRight);
            govStrip.Child = govGrid;
            heroContent.Children.Add(govStrip);

            if (_gamingExpanded)
            {
                var drawer = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(210, 20, 20, 28)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(48, 48, 60)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(12, 4, 12, 4),
                    Margin = new Thickness(0, 12, 0, 0)
                };
                var dStack = new StackPanel();
                var manualToggle = new IosToggleSwitch(isGaming);
                manualToggle.Toggled += on => { ApplyGamingModeState(on, false); LoadTab("dashboard"); };
                dStack.Children.Add(IosTheme.CreateSettingRow("\uE768", IosTheme.IosGreen, "Kích hoạt Gaming Mode ngay (1s)", null, manualToggle, true));

                var autoRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                autoRight.Children.Add(IosTheme.CreatePillButton("+ Thêm Game", inactiveProf, () =>
                {
                    var dlg = new OpenFileDialog { Title = "Chọn file .exe Game", Filter = "Executable (*.exe)|*.exe" };
                    if (dlg.ShowDialog() == true)
                    {
                        string added = GamingModeEngine.AddCustomGameFromExe(dlg.FileName);
                        if (!string.IsNullOrEmpty(added)) { ShowToast("Đã thêm: " + added + ".exe"); LoadTab("dashboard"); }
                    }
                }, true));
                autoRight.Children.Add(new Border { Width = 10 });
                var autoToggle = new IosToggleSwitch(isAuto);
                autoToggle.Toggled += on => { GamingModeEngine.SetAutoGamingEnabled(on); ShowToast(on ? "Auto Gaming: BẬT" : "Auto Gaming: TẮT"); LoadTab("dashboard"); };
                autoRight.Children.Add(autoToggle);
                dStack.Children.Add(IosTheme.CreateSettingRow("\uE945", IosTheme.IosBlue, "Tự động khi mở Game (" + GamingModeEngine.GetTrackedGameCount() + ")", null, autoRight, true));

                dStack.Children.Add(IosTheme.CreateSettingRow(
                    "\uE7E8", IosTheme.IosPink, "Clean Boot (Anti-Cheat UEFI)", null,
                    IosTheme.CreatePillButton("Restart Clean", IosTheme.IosPink, () =>
                    {
                        string err;
                        if (!SystemService.RunElevatedPs1(Path.Combine(SystemService.DualBootDir, "2_Restart_Gaming_Mode.ps1"), out err)) ShowToast(err);
                    }, true), false));
                drawer.Child = dStack;
                heroContent.Children.Add(drawer);
            }

            heroLayers.Children.Add(heroContent);
            heroCard.Child = heroLayers;
            Grid.SetColumn(heroCard, 0);
            heroGrid.Children.Add(heroCard);

            // RIGHT COLUMN: Chơi game nhanh + Tối ưu 1 chạm
            var rightCol = new StackPanel();

            var games = SystemService.ScanDesktopGames();
            var gameBox = new StackPanel();
            var gameHdr = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            gameHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gameHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            gameHdr.Children.Add(new TextBlock { Text = "CHƠI GAME NHANH", FontFamily = IosTheme.UiFont, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = IosTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center });
            var addGameMini = IosTheme.CreatePillButton("+ Game", inactiveProf, () =>
            {
                var dlg = new OpenFileDialog { Title = "Chọn file .exe Game", Filter = "Executable (*.exe)|*.exe" };
                if (dlg.ShowDialog() == true)
                {
                    string added = GamingModeEngine.AddCustomGameFromExe(dlg.FileName);
                    if (!string.IsNullOrEmpty(added)) { ShowToast("Đã thêm: " + added + ".exe"); LoadTab("dashboard"); }
                }
            }, true);
            Grid.SetColumn(addGameMini, 1);
            gameHdr.Children.Add(addGameMini);
            gameBox.Children.Add(gameHdr);

            var gameWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            if (games.Count > 0)
            {
                foreach (var g in games)
                {
                    string gName = g.Key;
                    string gPath = g.Value;
                    var gb = IosTheme.CreatePillButton(gName, new SolidColorBrush(Color.FromRgb(42, 46, 58)), () =>
                    {
                        ApplyGamingModeState(true, false);
                        string err;
                        if (!SystemService.LaunchFile(gPath, out err)) ShowToast(err);
                        else ShowToast("Đang mở " + gName + "...");
                        LoadTab("dashboard");
                    }, true);
                    gb.Margin = new Thickness(0, 2, 6, 4);
                    gameWrap.Children.Add(gb);
                }
            }
            else
            {
                gameWrap.Children.Add(new TextBlock { Text = "Bấm + Game để thêm lối tắt chơi nhanh", FontSize = 11.5, Foreground = IosTheme.TextSecondary });
            }
            gameBox.Children.Add(gameWrap);
            var gameCard = IosTheme.CreateCard(gameBox, new Thickness(14, 11, 14, 10));
            gameCard.Margin = new Thickness(0, 0, 0, 10);
            rightCol.Children.Add(gameCard);

            // Quick Boost & Cleanup Card
            var boostBox = new StackPanel();
            boostBox.Children.Add(new TextBlock { Text = "TỐI ƯU & DỌN NHANH", FontFamily = IosTheme.UiFont, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = IosTheme.TextSecondary, Margin = new Thickness(0, 0, 0, 8) });
            var boostRow = new Grid();
            boostRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            boostRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            boostRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var ramBtn = IosTheme.CreatePillButton("Nén RAM", IosTheme.IosGreen, () =>
            {
                var feats = _allFeatures ?? FeatureCatalog.BuildAll100Features();
                var trim = feats.Find(f => f.Source == "MemReduct");
                if (trim != null) ShowToast(trim.Execute(true));
                LoadTab("dashboard");
            }, true);
            ramBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            ((TextBlock)ramBtn.Child).HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(ramBtn, 0);
            boostRow.Children.Add(ramBtn);

            var junkBtn = IosTheme.CreatePillButton("Dọn rác", IosTheme.IosOrange, () =>
            {
                ShowToast("Đang dọn rác & Shader Cache...");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string res = SoftwareManager.DeepCleanSystemJunk();
                    Dispatcher.BeginInvoke(new Action(() => ShowToast(res)));
                });
            }, true);
            junkBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            ((TextBlock)junkBtn.Child).HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(junkBtn, 2);
            boostRow.Children.Add(junkBtn);
            boostBox.Children.Add(boostRow);

            var boostCard = IosTheme.CreateCard(boostBox, new Thickness(14, 11, 14, 12));
            boostCard.Margin = new Thickness(0);
            rightCol.Children.Add(boostCard);

            Grid.SetColumn(rightCol, 2);
            heroGrid.Children.Add(rightCol);
            stack.Children.Add(heroGrid);

            // ================= ROW 2: TELEMETRY RINGS BENTO CARD =================
            var teleInner = new StackPanel();
            var teleHdr = new Grid { Margin = new Thickness(6, 0, 6, 8) };
            teleHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            teleHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _netSpeedHeader = new TextBlock
            {
                Text = "HỆ THỐNG • " + snap.ActivePowerPlan.ToUpperInvariant() + " • " + ProcessStartupManager.SampleNetworkSpeed().FormatCompact(),
                FontFamily = IosTheme.UiFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = IosTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_netSpeedHeader, 0);
            teleHdr.Children.Add(_netSpeedHeader);

            var openProcsBtn = IosTheme.CreatePillButton("Quản lý Phần mềm →", inactiveProf, () => { _systemSubTab = "software"; LoadTab("system"); }, true);
            Grid.SetColumn(openProcsBtn, 1);
            teleHdr.Children.Add(openProcsBtn);
            teleInner.Children.Add(teleHdr);

            var ringGrid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            ringGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ringGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ringGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _cpuRing = new IosRingGauge("CPU", Color.FromRgb(0, 229, 255), Color.FromRgb(10, 132, 255));
            _ramRing = new IosRingGauge("RAM", Color.FromRgb(191, 90, 242), Color.FromRgb(255, 55, 95));
            _diskRing = new IosRingGauge("Ổ đĩa NVMe", Color.FromRgb(48, 209, 88), Color.FromRgb(255, 159, 10));

            UpdateDashboardRings(snap);

            Grid.SetColumn(_cpuRing, 0);
            Grid.SetColumn(_ramRing, 1);
            Grid.SetColumn(_diskRing, 2);
            ringGrid.Children.Add(_cpuRing);
            ringGrid.Children.Add(_ramRing);
            ringGrid.Children.Add(_diskRing);
            teleInner.Children.Add(ringGrid);
            stack.Children.Add(IosTheme.CreateCard(teleInner, new Thickness(16, 14, 16, 16)));

            // ================= ROW 3: 4-COLUMN APPLE CONTROL CENTER QUICK TILES =================
            var quickGrid = new Grid();
            for (int qi = 0; qi < 4; qi++)
            {
                quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (qi < 3) quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            }

            Func<string, Brush, string, string, StackPanel> makeTileHeader = (glyph, bg, title, sub) =>
            {
                var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12), VerticalAlignment = VerticalAlignment.Center };
                h.Children.Add(IosTheme.CreateIconBadge(glyph, bg, 26));
                var ts = new StackPanel { Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                ts.Children.Add(new TextBlock { Text = title, Foreground = IosTheme.TextPrimary, FontFamily = IosTheme.UiFont, FontSize = 13, FontWeight = FontWeights.SemiBold });
                if (!string.IsNullOrEmpty(sub))
                    ts.Children.Add(new TextBlock { Text = sub, Foreground = IosTheme.TextSecondary, FontFamily = IosTheme.UiFont, FontSize = 10.5 });
                h.Children.Add(ts);
                return h;
            };

            // Tile 1: Độ sáng màn hình (Live IosSlider)
            int curBrDash = DisplayPowerService.GetBrightness();
            var t0 = new StackPanel();
            var brSubTxt = new TextBlock { Text = curBrDash + "% (" + DisplayPowerService.LastBrightnessBackend + ")", Foreground = IosTheme.TextSecondary, FontFamily = IosTheme.UiFont, FontSize = 10.5 };
            var t0Hdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            t0Hdr.Children.Add(IosTheme.CreateIconBadge("\uE706", IosTheme.IosOrange, 26));
            var t0Ts = new StackPanel { Margin = new Thickness(9, 0, 0, 0) };
            t0Ts.Children.Add(new TextBlock { Text = "Độ sáng", Foreground = IosTheme.TextPrimary, FontFamily = IosTheme.UiFont, FontSize = 13, FontWeight = FontWeights.SemiBold });
            t0Ts.Children.Add(brSubTxt);
            t0Hdr.Children.Add(t0Ts);
            t0.Children.Add(t0Hdr);
            var dashBrSlider = new IosSlider(10, 100, curBrDash, 210, Color.FromRgb(255, 159, 10));
            dashBrSlider.HorizontalAlignment = HorizontalAlignment.Left;
            dashBrSlider.ValueChanged += val =>
            {
                int v = (int)Math.Round(val);
                DisplayPowerService.SetBrightnessAsync(v);
                brSubTxt.Text = v + "% (" + DisplayPowerService.LastBrightnessBackend + ")";
            };
            t0.Children.Add(dashBrSlider);
            var card0 = IosTheme.CreateCard(t0, new Thickness(14, 13, 14, 13));
            card0.Margin = new Thickness(0);
            Grid.SetColumn(card0, 0);
            quickGrid.Children.Add(card0);

            // Tile 2: Sáng / Tối
            var t1 = new StackPanel();
            t1.Children.Add(makeTileHeader("\uE793", IosTheme.IosBlue, "Sáng / Tối",
                dpCfgDash.AutoThemeEnabled ? string.Format("Lịch {0:D2}:{1:D2}–{2:D2}:{3:D2}", dpCfgDash.LightStartHour, dpCfgDash.LightStartMinute, dpCfgDash.DarkStartHour, dpCfgDash.DarkStartMinute) : "Thủ công"));
            var t1Btns = new StackPanel { Orientation = Orientation.Horizontal };
            t1Btns.Children.Add(IosTheme.CreatePillButton("Sáng", dashLight ? IosTheme.IosOrange : inactiveProf, () =>
            {
                var c = DisplayPowerService.LoadConfig();
                ShowToast(DisplayPowerService.ApplyWindowsTheme(true, c.AutoThemeAffectApps, c.AutoThemeAffectSystem));
                LoadTab("dashboard");
            }, true));
            t1Btns.Children.Add(new Border { Width = 6 });
            t1Btns.Children.Add(IosTheme.CreatePillButton("Tối", !dashLight ? IosTheme.IosPurple : inactiveProf, () =>
            {
                var c = DisplayPowerService.LoadConfig();
                ShowToast(DisplayPowerService.ApplyWindowsTheme(false, c.AutoThemeAffectApps, c.AutoThemeAffectSystem));
                LoadTab("dashboard");
            }, true));
            t1.Children.Add(t1Btns);
            var card1 = IosTheme.CreateCard(t1, new Thickness(14, 13, 14, 13));
            card1.Margin = new Thickness(0);
            Grid.SetColumn(card1, 2);
            quickGrid.Children.Add(card1);

            // Tile 3: Bảo vệ mắt
            var t2 = new StackPanel();
            string[] eyeShort = { "Tắt", "Nhẹ", "Vừa", "Ấm" };
            t2.Children.Add(makeTileHeader("\uE708", IosTheme.IosPurple, "Bảo vệ mắt", "Ánh sáng xanh: " + eyeShort[Math.Max(0, Math.Min(3, dpCfgDash.NightWarmthLevel))]));
            var t2Btns = new StackPanel { Orientation = Orientation.Horizontal };
            for (int ei = 0; ei < eyeShort.Length; ei++)
            {
                int lv = ei;
                var eb = IosTheme.CreatePillButton(eyeShort[lv], dpCfgDash.NightWarmthLevel == lv ? IosTheme.IosOrange : inactiveProf, () =>
                {
                    ShowToast(DisplayPowerService.SetNightWarmth(lv));
                    LoadTab("dashboard");
                }, true);
                eb.Margin = new Thickness(0, 0, 4, 0);
                t2Btns.Children.Add(eb);
            }
            t2.Children.Add(t2Btns);
            var card2 = IosTheme.CreateCard(t2, new Thickness(14, 13, 14, 13));
            card2.Margin = new Thickness(0);
            Grid.SetColumn(card2, 4);
            quickGrid.Children.Add(card2);

            // Tile 4: Nền động 4K
            var t3 = new StackPanel();
            bool mutedNow = SystemService.GetLiteWallMuted();
            t3.Children.Add(makeTileHeader("\uE714", IosTheme.IosGreen, "Nền động 4K", snap.LiteWallRunning ? "144Hz GPU mượt" : "Đang tạm dừng"));
            var t3Btns = new StackPanel { Orientation = Orientation.Horizontal };
            t3Btns.Children.Add(IosTheme.CreatePillButton(snap.LiteWallRunning ? "Đang phát" : "Bật lại", snap.LiteWallRunning ? IosTheme.IosGreen : inactiveProf, () =>
            {
                ApplyGamingModeState(snap.LiteWallRunning, false);
                LoadTab("dashboard");
            }, true));
            t3Btns.Children.Add(new Border { Width = 6 });
            t3Btns.Children.Add(IosTheme.CreatePillButton(mutedNow ? "Tắt tiếng" : "Có tiếng", mutedNow ? inactiveProf : IosTheme.IosBlue, () =>
            {
                SystemService.SetLiteWallMuted(!mutedNow);
                ShowToast(!mutedNow ? "Đã tắt tiếng nền động" : "Đã bật tiếng nền động");
                LoadTab("dashboard");
            }, true));
            t3.Children.Add(t3Btns);
            var card3 = IosTheme.CreateCard(t3, new Thickness(14, 13, 14, 13));
            card3.Margin = new Thickness(0);
            Grid.SetColumn(card3, 6);
            quickGrid.Children.Add(card3);

            stack.Children.Add(quickGrid);

            return stack;
        }

    }
}
