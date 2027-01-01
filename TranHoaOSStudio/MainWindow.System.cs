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
        private UIElement BuildSoftwareManagerPanel(StackPanel stack, SolidColorBrush inactiveBg)
        {
            // 1. Top Actions Card: Update All (Winget), Deep Junk Clean, Rescan
            var topCard = new StackPanel();
            var topBtns = new StackPanel { Orientation = Orientation.Horizontal };
            topBtns.Children.Add(IosTheme.CreatePillButton("Cập nhật tất cả (Winget)", IosTheme.IosBlue, () =>
            {
                ShowToast(SoftwareManager.RunWingetUpgradeAll());
            }, true));
            topBtns.Children.Add(new Border { Width = 6 });
            topBtns.Children.Add(IosTheme.CreatePillButton("Dọn rác & Cache", IosTheme.IosOrange, () =>
            {
                ShowToast("Đang quét & dọn rác Temp / Shader Cache...");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string res = SoftwareManager.DeepCleanSystemJunk();
                    Dispatcher.BeginInvoke(new Action(() => ShowToast(res)));
                });
            }, true));
            topBtns.Children.Add(new Border { Width = 6 });
            topBtns.Children.Add(IosTheme.CreatePillButton("Quét lại", IosTheme.IosGreen, () =>
            {
                _softWin32Cache = null;
                _softStoreCache = null;
                _softSystemCache = null;
                _softLoading = false;
                LoadTab("system");
            }, true));
            topCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE74C", IosTheme.IosPurple, "Quản lý Phần mềm Chuyên sâu",
                "Gỡ cài đặt tận gốc • Quét rác AppData còn sót • Cập nhật & Cài nhanh qua Winget",
                topBtns, false));
            stack.Children.Add(IosTheme.CreateCard(topCard));

            // 2. Filter & Search Card
            var filterCard = new StackPanel();
            var searchBox = new IosSearchBox("Tìm phần mềm đã cài (VD: Chrome, Adobe, Game, Store...)", _softQuery);
            searchBox.QueryChanged += q => { _softQuery = q ?? ""; LoadTab("system"); };
            filterCard.Children.Add(searchBox);

            var fWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var fDefs = new[]
            {
                new[] { "win32",    "Phần mềm EXE / Win32" },
                new[] { "sysbloat", "Ứng dụng Hệ thống (Gỡ Bloat)" },
                new[] { "store",    "Microsoft Store" },
                new[] { "services", "Dịch vụ nền (Services)" },
                new[] { "install",  "Cài nhanh Winget" }
            };
            foreach (var fd in fDefs)
            {
                string fk = fd[0];
                bool act = _softFilter == fk;
                Brush actBg = fk == "install" ? IosTheme.IosGreen : (fk == "sysbloat" ? IosTheme.IosPink : (fk == "services" ? IosTheme.IosOrange : IosTheme.IosBlue));
                var pill = IosTheme.CreatePillButton(fd[1], act ? actBg : inactiveBg, () =>
                {
                    _softFilter = fk;
                    LoadTab("system");
                }, true);
                pill.Margin = new Thickness(0, 0, 6, 4);
                fWrap.Children.Add(pill);
            }
            filterCard.Children.Add(fWrap);
            stack.Children.Add(IosTheme.CreateCard(filterCard, new Thickness(14, 12, 14, 10)));

            // Mode: Windows Background Services Optimizer
            if (_softFilter == "services")
            {
                var svcs = SoftwareManager.ScanBackgroundServices();
                var svcCard = new StackPanel();
                for (int i = 0; i < svcs.Count; i++)
                {
                    var sv = svcs[i];
                    string sName = sv.ServiceName;
                    bool isDis = sv.IsDisabled;
                    var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    right.Children.Add(IosTheme.CreateStatusChip(
                        isDis ? "Đã tắt" : sv.Status,
                        isDis ? IosTheme.IosGreen : (sv.Status == "Running" ? IosTheme.IosOrange : IosTheme.TextSecondary),
                        isDis ? Color.FromArgb(36, 48, 209, 88) : Color.FromArgb(30, 255, 159, 10)));
                    right.Children.Add(new Border { Width = 8 });
                    right.Children.Add(IosTheme.CreatePillButton(
                        isDis ? "Bật lại (Admin)" : "Tắt hẳn (Admin)",
                        isDis ? inactiveBg : IosTheme.IosPink,
                        () =>
                        {
                            ShowToast(SoftwareManager.SetServiceDisabled(sName, !isDis));
                            LoadTab("system");
                        }, true));

                    svcCard.Children.Add(IosTheme.CreateSettingRow(
                        "\uE713", sv.RecommendedDisable ? IosTheme.IosOrange : IosTheme.IosBlue,
                        sv.DisplayName + " (" + sv.ServiceName + ")",
                        sv.Description,
                        right, i < svcs.Count - 1));
                }
                stack.Children.Add(IosTheme.CreateCard(svcCard));
                return stack;
            }

            // Mode: Quick Winget Essential Software Installer
            if (_softFilter == "install")
            {
                var presetCard = new StackPanel();
                var presets = SoftwareManager.GetEssentialApps();
                for (int i = 0; i < presets.Count; i++)
                {
                    var pr = presets[i];
                    string wid = pr.WingetId;
                    string wname = pr.Name;
                    presetCard.Children.Add(IosTheme.CreateSettingRow(
                        "\uE896", IosTheme.IosGreen, pr.Name, pr.Category + " • " + pr.WingetId,
                        IosTheme.CreatePillButton("Cài đặt 1 chạm", IosTheme.IosBlue, () => ShowToast(SoftwareManager.InstallWithWinget(wid, wname)), true),
                        i < presets.Count - 1));
                }
                stack.Children.Add(IosTheme.CreateCard(presetCard));
                return stack;
            }

            // Mode: Installed Win32, System Bloatware Appx, or Store Apps (async scan)
            bool needLoad = (_softFilter == "win32" && _softWin32Cache == null) ||
                            (_softFilter == "store" && _softStoreCache == null) ||
                            (_softFilter == "sysbloat" && _softSystemCache == null);
            if (needLoad && !_softLoading)
            {
                _softLoading = true;
                string mode = _softFilter;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    List<InstalledAppItem> scanned;
                    if (mode == "store") scanned = SoftwareManager.ScanStoreAppxApps();
                    else if (mode == "sysbloat") scanned = SoftwareManager.ScanSystemBloatApps();
                    else scanned = SoftwareManager.ScanInstalledWin32Apps();
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (mode == "store") _softStoreCache = scanned;
                        else if (mode == "sysbloat") _softSystemCache = scanned;
                        else _softWin32Cache = scanned;
                        _softLoading = false;
                        if (_activeTab == "system" && _systemSubTab == "software")
                            LoadTab("system");
                    }));
                });
            }

            if (needLoad)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "Đang quét danh sách phần mềm trên máy...",
                    Foreground = IosTheme.TextSecondary,
                    FontSize = 13,
                    Margin = new Thickness(6, 10, 0, 10)
                });
                return stack;
            }

            var sourceList = (_softFilter == "store" ? _softStoreCache : (_softFilter == "sysbloat" ? _softSystemCache : _softWin32Cache)) ?? new List<InstalledAppItem>();
            if (_softFilter == "sysbloat")
            {
                var batchBar = new Grid();
                batchBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                batchBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                batchBar.Children.Add(new TextBlock
                {
                    Text = "Đã lọc bảo vệ an toàn các thành phần lõi Windows (Store, Terminal, Paint, Photos, Security). Có thể gỡ vĩnh viễn các ứng dụng thừa bên dưới:",
                    Foreground = IosTheme.TextSecondary,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 12, 0)
                });
                var batchBtns = new StackPanel { Orientation = Orientation.Horizontal };
                batchBtns.Children.Add(IosTheme.CreatePillButton("Tạo Điểm khôi phục", IosTheme.IosBlue, () =>
                {
                    ShowToast(MaintenanceService.CreateRestorePoint("TranHoaOS Pre-Debloat"));
                }, true));
                batchBtns.Children.Add(new Border { Width = 6 });
                batchBtns.Children.Add(IosTheme.CreatePillButton("Gỡ sạch Bloatware (Admin)", IosTheme.IosPink, () =>
                {
                    ShowToast(SoftwareManager.RemoveAllSafeSystemBloatBatch(_softSystemCache));
                    _softSystemCache = null;
                    LoadTab("system");
                }, true));
                Grid.SetColumn(batchBtns, 1);
                batchBar.Children.Add(batchBtns);
                stack.Children.Add(IosTheme.CreateCard(batchBar, new Thickness(14, 10, 14, 10)));
            }
            var filtered = sourceList;
            if (!string.IsNullOrWhiteSpace(_softQuery))
            {
                string kw = _softQuery.Trim().ToLowerInvariant();
                filtered = sourceList.Where(a =>
                    (a.Name ?? "").ToLowerInvariant().Contains(kw) ||
                    (a.Publisher ?? "").ToLowerInvariant().Contains(kw)).ToList();
            }

            stack.Children.Add(new TextBlock
            {
                Text = "Tìm thấy " + filtered.Count + " / " + sourceList.Count + " phần mềm",
                Foreground = IosTheme.TextSecondary,
                FontSize = 12,
                Margin = new Thickness(4, 2, 0, 8)
            });

            var appCard = new StackPanel();
            int showMax = Math.Min(filtered.Count, 50);
            for (int i = 0; i < showMax; i++)
            {
                var app = filtered[i];
                string meta = (string.IsNullOrEmpty(app.Version) ? "" : ("v" + app.Version + " • "))
                    + app.Publisher
                    + (app.SizeMb > 0.5 ? string.Format(" • {0:F0} MB", app.SizeMb) : "");

                var btns = new StackPanel { Orientation = Orientation.Horizontal };
                if (!string.IsNullOrEmpty(app.InstallLocation) && Directory.Exists(app.InstallLocation))
                {
                    string loc = app.InstallLocation;
                    btns.Children.Add(IosTheme.CreatePillButton("Thư mục", inactiveBg, () =>
                    {
                        string err;
                        if (!SystemService.LaunchFile(loc, out err)) ShowToast(err);
                    }, true));
                    btns.Children.Add(new Border { Width = 5 });
                }
                btns.Children.Add(IosTheme.CreatePillButton("Dọn rác sót", IosTheme.IosOrange, () =>
                {
                    ShowToast(SoftwareManager.DeepCleanLeftovers(app));
                }, true));
                btns.Children.Add(new Border { Width = 5 });
                btns.Children.Add(IosTheme.CreatePillButton(app.Kind == "SystemAppx" ? "Gỡ vĩnh viễn (Admin)" : "Gỡ cài đặt", IosTheme.IosPink, () =>
                {
                    if (app.Kind == "SystemAppx")
                    {
                        ShowToast(SoftwareManager.RemoveSystemAppxPermanently(app));
                        _softSystemCache = null;
                        LoadTab("system");
                    }
                    else
                    {
                        ShowToast(SoftwareManager.UninstallApp(app));
                    }
                }, true));

                appCard.Children.Add(IosTheme.CreateSettingRow(
                    app.Kind == "Store" ? "\uE719" : "\uE74C",
                    app.Kind == "Store" ? IosTheme.IosTeal : IosTheme.IosBlue,
                    app.Name, meta, btns, i < showMax - 1));
            }
            if (showMax == 0)
            {
                appCard.Children.Add(new TextBlock
                {
                    Text = "Không có phần mềm nào khớp từ khóa.",
                    Foreground = IosTheme.TextSecondary,
                    Margin = new Thickness(12)
                });
            }
            stack.Children.Add(IosTheme.CreateCard(appCard));
            return stack;
        }


        private UIElement BuildSystemHubPage(SystemSnapshot snap)
        {
            var stack = new StackPanel();
            var inactiveBg = IosTheme.BgPillInactive;

            // Top Compact Telemetry & Quick RAM Trim Strip
            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var leftInfo = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var netChip = IosTheme.CreateStatusChip(ProcessStartupManager.SampleNetworkSpeed().FormatCompact(), IosTheme.IosTeal, Color.FromArgb(30, 100, 210, 255));
            _sysNetText = (TextBlock)netChip.Child;
            netChip.Margin = new Thickness(0, 0, 8, 0);
            leftInfo.Children.Add(netChip);

            var ramChip = IosTheme.CreateStatusChip("RAM: " + snap.RamText.Split('(')[0].Trim(), IosTheme.TextPrimary, Color.FromArgb(30, 255, 255, 255));
            ramChip.Margin = new Thickness(0, 0, 8, 0);
            leftInfo.Children.Add(ramChip);

            leftInfo.Children.Add(new TextBlock
            {
                Text = "Ctrl+M nén nhanh",
                FontFamily = IosTheme.UiFont,
                FontSize = 11.5,
                Foreground = IosTheme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(leftInfo, 0);
            topGrid.Children.Add(leftInfo);

            var trimAllBtn = IosTheme.CreatePillButton("Giải phóng RAM", IosTheme.IosGreen, () =>
            {
                var feats = _allFeatures ?? FeatureCatalog.BuildAll100Features();
                var trim = feats.Find(f => f.Source == "MemReduct");
                if (trim != null) ShowToast(trim.Execute(true));
                LoadTab("system");
            }, true);
            Grid.SetColumn(trimAllBtn, 1);
            topGrid.Children.Add(trimAllBtn);
            stack.Children.Add(IosTheme.CreateCard(topGrid, new Thickness(14, 10, 14, 10)));

            // Segmented Control: Tiến trình RAM | Phần mềm & Gỡ sạch | Khởi động (Startup) | Luật App • Bảo trì • Backup
            stack.Children.Add(new IosSegmentedControl(new[]
            {
                new KeyValuePair<string, string>("procs", "Tiến trình RAM"),
                new KeyValuePair<string, string>("software", "Phần mềm & Bloatware"),
                new KeyValuePair<string, string>("startup", "Khởi động (Startup)"),
                new KeyValuePair<string, string>("power", "Luật App • Bảo trì • Backup")
            }, _systemSubTab, key => { _systemSubTab = key; LoadTab("system"); }));

            if (_systemSubTab == "software")
            {
                return BuildSoftwareManagerPanel(stack, inactiveBg);
            }

            if (_systemSubTab == "procs")
            {
                var procs = ProcessStartupManager.GetTopRamProcessGroups(12);
                double maxMb = procs.Count > 0 ? Math.Max(1.0, procs[0].RamMb) : 1.0;
                var procCard = new StackPanel();
                for (int i = 0; i < procs.Count; i++)
                {
                    var p = procs[i];
                    string pName = p.Name;
                    Brush sevBrush = p.RamMb > 800 ? IosTheme.IosPink : (p.RamMb > 300 ? IosTheme.IosOrange : IosTheme.IosBlue);
                    string ramFmt = p.RamMb >= 1024 ? string.Format("{0:F2} GB", p.RamMb / 1024.0) : string.Format("{0:F0} MB", p.RamMb);

                    var outer = new Grid();
                    outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                    var row = new Grid { Margin = new Thickness(0, 9, 0, 9) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });

                    var nameRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    nameRow.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = sevBrush, Margin = new Thickness(2, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
                    nameRow.Children.Add(new TextBlock
                    {
                        Text = p.Name,
                        FontFamily = IosTheme.UiFont,
                        FontSize = 13.5,
                        FontWeight = FontWeights.Medium,
                        Foreground = IosTheme.TextPrimary,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 8, 0)
                    });
                    if (p.Count > 1)
                    {
                        var cntChip = IosTheme.CreateStatusChip(p.Count + "x", IosTheme.TextSecondary, Color.FromArgb(30, 255, 255, 255));
                        cntChip.Margin = new Thickness(0, 0, 6, 0);
                        nameRow.Children.Add(cntChip);
                    }
                    if (p.IsProtected)
                    {
                        nameRow.Children.Add(IosTheme.CreateStatusChip("Hệ thống", IosTheme.TextMuted, Color.FromArgb(24, 255, 255, 255)));
                    }
                    Grid.SetColumn(nameRow, 0);
                    row.Children.Add(nameRow);

                    // Visual RAM Bar + Readout
                    var barCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
                    barCol.Children.Add(new TextBlock
                    {
                        Text = ramFmt,
                        FontFamily = IosTheme.UiFont,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = sevBrush,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Margin = new Thickness(0, 0, 0, 4)
                    });
                    var barTrack = new Border
                    {
                        Height = 5,
                        CornerRadius = new CornerRadius(2.5),
                        Background = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    };
                    double ratio = Math.Max(0.06, Math.Min(1.0, p.RamMb / maxMb));
                    barTrack.Child = new Border
                    {
                        Height = 5,
                        CornerRadius = new CornerRadius(2.5),
                        Background = sevBrush,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = 144 * ratio
                    };
                    barCol.Children.Add(barTrack);
                    Grid.SetColumn(barCol, 1);
                    row.Children.Add(barCol);

                    var act = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    act.Children.Add(IosTheme.CreatePillButton("Nén RAM", IosTheme.IosBlue, () =>
                    {
                        ShowToast(ProcessStartupManager.TrimProcessGroup(pName));
                        LoadTab("system");
                    }, true));
                    if (!p.IsProtected)
                    {
                        act.Children.Add(new Border { Width = 6 });
                        act.Children.Add(IosTheme.CreatePillButton("Dừng", new SolidColorBrush(Color.FromRgb(180, 48, 64)), () =>
                        {
                            ShowToast(ProcessStartupManager.KillProcessGroupSafely(pName));
                            LoadTab("system");
                        }, true));
                    }
                    Grid.SetColumn(act, 2);
                    row.Children.Add(act);

                    Grid.SetRow(row, 0);
                    outer.Children.Add(row);
                    if (i < procs.Count - 1)
                    {
                        var div = new Border { Height = 1, Background = IosTheme.Hairline };
                        Grid.SetRow(div, 1);
                        outer.Children.Add(div);
                    }
                    procCard.Children.Add(outer);
                }
                stack.Children.Add(IosTheme.CreateCard(procCard));
                return stack;
            }

            if (_systemSubTab == "startup")
            {
                var startups = ProcessStartupManager.GetStartupEntries();
                var stCard = new StackPanel();
                for (int i = 0; i < startups.Count; i++)
                {
                    var st = startups[i];
                    string sName = st.Name;
                    UIElement rightCtrl;
                    if (st.Scope == "HKCU")
                    {
                        var tog = new IosToggleSwitch(st.IsEnabled);
                        tog.Toggled += on => ShowToast(ProcessStartupManager.SetHkcuStartupEnabled(sName, on));
                        rightCtrl = tog;
                    }
                    else
                    {
                        bool isEn = st.IsEnabled;
                        var hklmRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                        hklmRow.Children.Add(IosTheme.CreateStatusChip(isEn ? "HKLM • Đang bật" : "HKLM • Đã tắt", isEn ? IosTheme.IosOrange : IosTheme.IosGreen, Color.FromArgb(28, 255, 255, 255)));
                        hklmRow.Children.Add(new Border { Width = 8 });
                        hklmRow.Children.Add(IosTheme.CreatePillButton(isEn ? "Tắt (Admin)" : "Bật (Admin)", isEn ? IosTheme.IosPink : inactiveBg, () =>
                        {
                            ShowToast(ProcessStartupManager.SetHklmStartupEnabled(sName, !isEn));
                            LoadTab("system");
                        }, true));
                        rightCtrl = hklmRow;
                    }
                    var row = IosTheme.CreateSettingRow(
                        "\uE7E8", st.Scope == "HKCU" ? IosTheme.IosGreen : IosTheme.IosPurple,
                        FormatStartupDisplayName(st.Name),
                        st.Scope + "  •  " + FormatStartupShortPath(st.Command),
                        rightCtrl,
                        i < startups.Count - 1);
                    row.ToolTip = st.Name + "\n" + st.Command;
                    stCard.Children.Add(row);
                }
                if (startups.Count == 0)
                    stCard.Children.Add(new TextBlock { Text = "Không có ứng dụng khởi động nào.", FontFamily = IosTheme.UiFont, Foreground = IosTheme.TextSecondary, Margin = new Thickness(6, 12, 6, 12) });
                stack.Children.Add(IosTheme.CreateCard(stCard));
                return stack;
            }

            // SUB-TAB 4: Per-App Priority Rules, Auto Maintenance, Restore Point, Power & Backup
            stack.Children.Add(IosTheme.CreateSectionHeader("Luật ưu tiên hiệu năng theo từng ứng dụng (Per-App Rules)"));
            var rulesCard = new StackPanel();
            var rulesHdrBtns = new StackPanel { Orientation = Orientation.Horizontal };
            rulesHdrBtns.Children.Add(IosTheme.CreatePillButton("+ Thêm .EXE", IosTheme.IosBlue, () =>
            {
                var dlg = new OpenFileDialog { Title = "Chọn file .exe để gán luật ưu tiên", Filter = "Executable (*.exe)|*.exe" };
                if (dlg.ShowDialog() == true)
                {
                    string procName = Path.GetFileNameWithoutExtension(dlg.FileName);
                    PerformanceGovernor.SetAppRule(procName, "High");
                    ShowToast("Đã gán ưu tiên High cho: " + procName + ".exe");
                    LoadTab("system");
                }
            }, true));
            var appRules = PerformanceGovernor.GetAppRules();
            rulesCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE945", IosTheme.IosBlue,
                "Điều phối độ ưu tiên tự động theo ứng dụng (" + appRules.Count + " luật)",
                "Tự ép High (render/code/game), Normal, hoặc EcoQoS (tiết kiệm nhân) mỗi khi ứng dụng chạy",
                rulesHdrBtns, appRules.Count > 0));

            int rIdx = 0;
            foreach (var kv in appRules)
            {
                string rApp = kv.Key;
                string rMode = kv.Value;
                var rBtns = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var m in new[] { "High", "Normal", "EcoQoS" })
                {
                    string mm = m;
                    Brush mBg = (rMode == mm) ? (mm == "High" ? IosTheme.IosOrange : (mm == "EcoQoS" ? IosTheme.IosTeal : IosTheme.IosBlue)) : inactiveBg;
                    var mb = IosTheme.CreatePillButton(mm, mBg, () =>
                    {
                        PerformanceGovernor.SetAppRule(rApp, mm);
                        ShowToast(rApp + ".exe → " + mm);
                        LoadTab("system");
                    }, true);
                    mb.Margin = new Thickness(0, 0, 4, 0);
                    rBtns.Children.Add(mb);
                }
                rBtns.Children.Add(new Border { Width = 4 });
                rBtns.Children.Add(IosTheme.CreatePillButton("Xóa", IosTheme.IosPink, () =>
                {
                    PerformanceGovernor.RemoveAppRule(rApp);
                    ShowToast("Đã xóa luật: " + rApp);
                    LoadTab("system");
                }, true));
                rulesCard.Children.Add(IosTheme.CreateSettingRow("\uE74C", IosTheme.IosPurple, rApp + ".exe", "Chế độ: " + rMode, rBtns, rIdx < appRules.Count - 1));
                rIdx++;
            }
            stack.Children.Add(IosTheme.CreateCard(rulesCard));

            // Power Plan & 7-Day Auto Maintenance
            var optCard = new StackPanel();
            string curKey = SystemService.GetActivePowerPlanKey();
            var pwrBtns = new StackPanel { Orientation = Orientation.Horizontal };
            pwrBtns.Children.Add(IosTheme.CreatePillButton("Ultimate", curKey == "ultimate" ? IosTheme.IosOrange : inactiveBg, () => { SystemService.SetPowerPlan("ultimate"); ShowToast("Đã bật Hiệu suất tối đa (Ultimate)"); LoadTab("system"); }, true));
            pwrBtns.Children.Add(new Border { Width = 6 });
            pwrBtns.Children.Add(IosTheme.CreatePillButton("High", curKey == "high" ? IosTheme.IosBlue : inactiveBg, () => { SystemService.SetPowerPlan("high"); ShowToast("Đã bật Hiệu năng cao (High)"); LoadTab("system"); }, true));
            pwrBtns.Children.Add(new Border { Width = 6 });
            pwrBtns.Children.Add(IosTheme.CreatePillButton("Balanced", curKey == "balanced" ? IosTheme.IosGreen : inactiveBg, () => { SystemService.SetPowerPlan("balanced"); ShowToast("Đã về Cân bằng (Balanced)"); LoadTab("system"); }, true));
            optCard.Children.Add(IosTheme.CreateSettingRow("\uE945", IosTheme.IosOrange, "Chế độ nguồn CPU", "Đang dùng: " + snap.ActivePowerPlan, pwrBtns, true));

            var maintCfg = MaintenanceService.LoadConfig();
            var maintRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            maintRight.Children.Add(IosTheme.CreatePillButton("Dọn ngay", IosTheme.IosGreen, () =>
            {
                ShowToast("Đang dọn rác Temp & Shader Cache...");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string res = SoftwareManager.DeepCleanSystemJunk();
                    maintCfg.LastCleanUtc = DateTime.UtcNow;
                    MaintenanceService.SaveConfig(maintCfg);
                    Dispatcher.BeginInvoke(new Action(() => ShowToast(res)));
                });
            }, true));
            maintRight.Children.Add(new Border { Width = 10 });
            var maintToggle = new IosToggleSwitch(maintCfg.AutoCleanEnabled);
            maintToggle.Toggled += on =>
            {
                var c = MaintenanceService.LoadConfig();
                c.AutoCleanEnabled = on;
                MaintenanceService.SaveConfig(c);
                ShowToast(on ? "Tự động bảo trì định kỳ mỗi 7 ngày: BẬT" : "Tự động bảo trì định kỳ: TẮT");
            };
            maintRight.Children.Add(maintToggle);
            string lastCleanStr = maintCfg.LastCleanUtc == DateTime.MinValue ? "Chưa chạy" : maintCfg.LastCleanUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
            optCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE74D", IosTheme.IosGreen,
                "Tự động bảo trì & dọn rác định kỳ (7 ngày)",
                "Lần dọn gần nhất: " + lastCleanStr + " • Dọn %TEMP%, INetCache, D3DSCache",
                maintRight, false));
            stack.Children.Add(IosTheme.CreateCard(optCard));

            stack.Children.Add(IosTheme.CreateSectionHeader("An toàn, Điểm khôi phục & Sao lưu (Admin)"));
            var sysCard = new StackPanel();
            sysCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE81C", IosTheme.IosGreen,
                "Tạo Điểm khôi phục Windows (System Restore Point)",
                "Khuyên chạy trước khi gỡ Bloatware hệ thống hoặc tắt Dịch vụ nền",
                IosTheme.CreatePillButton("Tạo ngay (Admin)", IosTheme.IosGreen, () => ShowToast(MaintenanceService.CreateRestorePoint("TranHoaOS Manual Restore")), true),
                true));
            sysCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE713", IosTheme.IosBlue,
                "Tối ưu sâu Windows 11 (Telemetry, HAGS, Edge nền)",
                null,
                IosTheme.CreatePillButton("Chạy tối ưu", IosTheme.IosBlue, () =>
                {
                    string err;
                    if (!SystemService.RunElevatedPs1(Path.Combine(SystemService.WinOptDir, "1_Apply_Deep_System_Optimize.ps1"), out err))
                        ShowToast(err);
                }, true),
                true));
            sysCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE74E", IosTheme.IosTeal,
                "Sao lưu / Khôi phục cấu hình TranHoaOS (.zip)",
                null,
                BuildBackupButtons(),
                true));
            sysCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE777", IosTheme.IosBlue,
                "Kiểm tra cập nhật TranHoaOS Studio (" + AutoUpdater.CurrentVersion + ")",
                "Kiểm tra & tải bản cài đặt mới nhất trực tiếp từ GitHub Releases",
                IosTheme.CreatePillButton("Kiểm tra ngay", IosTheme.IosBlue, () =>
                {
                    ShowToast("Đang kiểm tra phiên bản mới...");
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        var res = AutoUpdater.CheckForUpdate();
                        Dispatcher.BeginInvoke(new Action(() => ShowToast(res.Message)));
                        if (res.HasUpdate && !string.IsNullOrEmpty(res.DownloadUrl))
                        {
                            string dlMsg = AutoUpdater.DownloadAndLaunchUpdate(res.DownloadUrl, res.LatestVersion);
                            Dispatcher.BeginInvoke(new Action(() => ShowToast(dlMsg)));
                        }
                    });
                }, true),
                true));
            sysCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE7A7", IosTheme.IosPink,
                "Khôi phục toàn bộ Windows về mặc định gốc",
                null,
                IosTheme.CreatePillButton("Khôi phục", inactiveBg, () =>
                {
                    string err;
                    if (!SystemService.RunElevatedPs1(Path.Combine(SystemService.WinOptDir, "2_Restore_Windows_Defaults.ps1"), out err))
                        ShowToast(err);
                }, true),
                false));
            stack.Children.Add(IosTheme.CreateCard(sysCard));

            return stack;
        }

    }
}
