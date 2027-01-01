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
        private UIElement BuildThemePage(SystemSnapshot snap)
        {
            var stack = new StackPanel();
            var inactiveBg = IosTheme.BgPillInactive;
            if (_themeSubTab == "brand") _themeSubTab = "taskbar";

            stack.Children.Add(new IosSegmentedControl(new[]
            {
                new KeyValuePair<string, string>("desktop", "Desktop & Widgets"),
                new KeyValuePair<string, string>("cursors", "Con trỏ chuột"),
                new KeyValuePair<string, string>("power", "Ánh sáng & Sáng/Tối"),
                new KeyValuePair<string, string>("taskbar", "Taskbar & Giao diện")
            }, _themeSubTab, key => { _themeSubTab = key; LoadTab("theme"); }));

            if (_themeSubTab == "cursors")
            {
                return BuildCursorsPanel(stack, inactiveBg);
            }

            if (_themeSubTab == "power")
            {
                return BuildDisplayPowerPanel(stack, inactiveBg);
            }

            if (_themeSubTab == "desktop")
            {
                var deskCard = new StackPanel();

                var iconsToggle = new IosToggleSwitch(SystemService.GetDesktopIconsVisible());
                iconsToggle.Toggled += on =>
                {
                    SystemService.SetDesktopIconsVisible(on);
                    ShowToast(on ? "Đã HIỆN toàn bộ icon trên màn hình chính" : "Đã ẨN sạch icon trên màn hình chính");
                };
                deskCard.Children.Add(IosTheme.CreateSettingRow("\uE7F4", IosTheme.IosBlue, "Hiển thị Icon App trên màn hình chính", null, iconsToggle, true));

                deskCard.Children.Add(BuildWidgetControlRow("clock", "\uE823", IosTheme.IosTeal, "Tiện ích Đồng hồ kính mờ iOS", inactiveBg, true));
                deskCard.Children.Add(BuildWidgetControlRow("sysmon", "\uE9D9", IosTheme.IosGreen, "Tiện ích Giám sát RAM / CPU", inactiveBg, true));
                deskCard.Children.Add(BuildWidgetControlRow("brand", "\uE734", IosTheme.IosPurple, "Tiện ích Logo TranHoaDev", inactiveBg, false));
                stack.Children.Add(IosTheme.CreateCard(deskCard));
                return stack;
            }

            // Merged SUB-TAB: Taskbar, Context Menu & Studio Accent Color
            var tbCard = new StackPanel();
            var hideToggle = new IosToggleSwitch(snap.TaskbarAutoHide);
            hideToggle.Toggled += on => { SystemService.SetTaskbarAutoHide(on); ShowToast(on ? "Tự ẩn Taskbar: BẬT" : "Tự ẩn Taskbar: TẮT"); };
            tbCard.Children.Add(IosTheme.CreateSettingRow("\uE75B", IosTheme.IosBlue, "Tự động ẩn Taskbar", null, hideToggle, true));

            var darkToggle = new IosToggleSwitch(snap.TaskbarDarkIcons);
            darkToggle.Toggled += on => { SystemService.SetSystemDarkTheme(on); ShowToast(on ? "Taskbar Dark: BẬT" : "Taskbar Light"); };
            tbCard.Children.Add(IosTheme.CreateSettingRow("\uE708", IosTheme.IosPurple, "Chữ & Icon Taskbar màu trắng", null, darkToggle, true));

            var ctxToggle = new IosToggleSwitch(snap.ClassicContextMenu);
            ctxToggle.Toggled += on => { SystemService.SetClassicContextMenu(on); ShowToast(on ? "Menu chuột phải đầy đủ: BẬT" : "Menu Win 11"); };
            tbCard.Children.Add(IosTheme.CreateSettingRow("\uE700", IosTheme.IosOrange, "Menu chuột phải đầy đủ", null, ctxToggle, true));

            var ttbBtns = new StackPanel { Orientation = Orientation.Horizontal };
            ttbBtns.Children.Add(IosTheme.CreatePillButton("Kính mờ", IosTheme.IosTeal, () => { SystemService.SetTranslucentTbMode("acrylic"); ShowToast("TranslucentTB: Kính mờ"); }, true));
            ttbBtns.Children.Add(new Border { Width = 6 });
            ttbBtns.Children.Add(IosTheme.CreatePillButton("Trong suốt", IosTheme.IosBlue, () => { SystemService.SetTranslucentTbMode("clear"); ShowToast("TranslucentTB: Trong suốt"); }, true));
            ttbBtns.Children.Add(new Border { Width = 6 });
            ttbBtns.Children.Add(IosTheme.CreatePillButton("Tắt", inactiveBg, () => { SystemService.SetTranslucentTbMode("off"); ShowToast("Đã tắt TranslucentTB"); }, true));
            tbCard.Children.Add(IosTheme.CreateSettingRow("\uE790", IosTheme.IosTeal, "TranslucentTB", null, ttbBtns, true));

            string curAcc = ProfileManager.GetAccentKey();
            var accRow = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var ac in new[]
            {
                new { K = "blue",    L = "Blue",    C = Color.FromRgb(10, 132, 255) },
                new { K = "cyan",    L = "Cyan",    C = Color.FromRgb(0, 212, 255) },
                new { K = "emerald", L = "Emerald", C = Color.FromRgb(48, 209, 88) },
                new { K = "purple",  L = "Purple",  C = Color.FromRgb(191, 90, 242) },
                new { K = "crimson", L = "ROG",     C = Color.FromRgb(255, 55, 95) }
            })
            {
                string ak = ac.K;
                var b = IosTheme.CreatePillButton(ac.L, curAcc == ak ? new SolidColorBrush(ac.C) : inactiveBg, () =>
                {
                    ProfileManager.SetAccentKey(ak);
                    ShowToast("Đã đổi màu chủ đạo: " + ac.L);
                    LoadTab("theme");
                }, true);
                b.Margin = new Thickness(0, 0, 5, 0);
                accRow.Children.Add(b);
            }
            tbCard.Children.Add(IosTheme.CreateSettingRow("\uE790", IosTheme.IosBlue, "Màu chủ đạo TranHoaOS Studio", null, accRow, false));
            stack.Children.Add(IosTheme.CreateCard(tbCard));

            return stack;
        }

        private Grid BuildWidgetControlRow(string widgetId, string glyph, Brush iconBg, string title, Brush inactiveBg, bool divider)
        {
            var st = _widgets.GetState(widgetId);
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            foreach (var sz in new[] { new { L = "S", V = 0.82 }, new { L = "M", V = 1.0 }, new { L = "L", V = 1.22 } })
            {
                double val = sz.V;
                bool active = Math.Abs(st.Scale - val) < 0.05;
                right.Children.Add(IosTheme.CreatePillButton(sz.L, active ? IosTheme.IosBlue : inactiveBg, () =>
                {
                    _widgets.UpdateTransform(widgetId, val, st.Opacity);
                    LoadTab("theme");
                }));
                right.Children.Add(new Border { Width = 4 });
            }
            right.Children.Add(new Border { Width = 8 });

            var tog = new IosToggleSwitch(st.Enabled);
            tog.Toggled += on =>
            {
                _widgets.SetEnabled(widgetId, on);
                ShowToast(on ? ("Đã bật " + title + " (kéo thả trực tiếp trên Desktop)") : ("Đã tắt " + title));
            };
            right.Children.Add(tog);

            return IosTheme.CreateSettingRow(glyph, iconBg, title, null, right, divider);
        }

        private UIElement BuildCursorsPanel(StackPanel stack, SolidColorBrush inactiveBg)
        {
            string activeScheme = CursorThemeManager.GetActiveSchemeName();
            int curSize = CursorThemeManager.GetCursorBaseSize();

            // 1. Top Control Card: Active Theme, Size, Import, Refresh, Reset
            var topCard = new StackPanel();
            var topBtns = new StackPanel { Orientation = Orientation.Horizontal };
            topBtns.Children.Add(IosTheme.CreatePillButton("+ Nhập .ZIP", IosTheme.IosBlue, () =>
            {
                var dlg = new OpenFileDialog { Title = "Chọn gói con trỏ chuột (.zip)", Filter = "Cursor Pack (*.zip)|*.zip" };
                if (dlg.ShowDialog() == true)
                {
                    ShowToast(CursorThemeManager.ImportLocalZip(dlg.FileName));
                    _cursorItems = null;
                    LoadTab("theme");
                }
            }, true));
            topBtns.Children.Add(new Border { Width = 6 });
            topBtns.Children.Add(IosTheme.CreatePillButton("Cập nhật kho", IosTheme.IosGreen, () =>
            {
                _cursorItems = null;
                _cursorLoading = false;
                ShowToast("Đang đồng bộ kho con trỏ mới nhất từ GitHub...");
                LoadTab("theme");
            }, true));
            topBtns.Children.Add(new Border { Width = 6 });
            topBtns.Children.Add(IosTheme.CreatePillButton("Mặc định Win 11", inactiveBg, () =>
            {
                ShowToast(CursorThemeManager.ResetToDefault());
                LoadTab("theme");
            }, true));
            topCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE8B0", IosTheme.IosTeal,
                "Con trỏ đang dùng: " + activeScheme,
                "Nguồn trực tiếp: RW-Designer (hàng nghìn bộ Anime/RGB/Gaming) + GitHub",
                topBtns, true));

            var sizeWrap = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var sz in new[] {
                new { L = "Nhỏ (32px)", V = 32 },
                new { L = "Vừa (48px)", V = 48 },
                new { L = "Lớn (64px)", V = 64 },
                new { L = "Rất lớn (80px)", V = 80 }
            })
            {
                int v = sz.V;
                bool active = Math.Abs(curSize - v) <= 8;
                sizeWrap.Children.Add(IosTheme.CreatePillButton(sz.L, active ? IosTheme.IosBlue : inactiveBg, () =>
                {
                    CursorThemeManager.SetCursorBaseSize(v);
                    ShowToast("Đã đổi cỡ con trỏ: " + sz.L);
                    LoadTab("theme");
                }, true));
                sizeWrap.Children.Add(new Border { Width = 6 });
            }
            topCard.Children.Add(IosTheme.CreateSettingRow("\uE740", IosTheme.IosPurple, "Kích thước con trỏ chuột", null, sizeWrap, false));
            stack.Children.Add(IosTheme.CreateCard(topCard));

            // 2. Live Web Search & Category Filter Bar
            var filterCard = new StackPanel();
            var searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var searchBox = new IosSearchBox("Tìm trực tiếp trên web (VD: genshin, naruto, rgb, neon, sword, cyberpunk, cat)...", _cursorSearch);
            string pendingQuery = _cursorSearch;
            searchBox.QueryChanged += q => { pendingQuery = q ?? ""; };
            searchBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    _cursorSearch = pendingQuery.Trim();
                    _cursorLoadedKey = "";
                    _cursorItems = null;
                    LoadTab("theme");
                }
            };
            Grid.SetColumn(searchBox, 0);
            searchGrid.Children.Add(searchBox);

            var searchBtn = IosTheme.CreatePillButton("Tìm web", IosTheme.IosBlue, () =>
            {
                _cursorSearch = pendingQuery.Trim();
                _cursorLoadedKey = "";
                _cursorItems = null;
                LoadTab("theme");
            }, true);
            searchBtn.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(searchBtn, 1);
            searchGrid.Children.Add(searchBtn);
            filterCard.Children.Add(searchGrid);

            var catWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var cats = new[]
            {
                new[] { "hot",     "Nổi bật" },
                new[] { "neon",    "Neon / RGB" },
                new[] { "anime",   "Anime" },
                new[] { "gaming",  "Gaming" },
                new[] { "cute",    "Cute / Pixel" },
                new[] { "minimal", "macOS / Bibata" },
                new[] { "local",   "Đã tải" }
            };
            foreach (var c in cats)
            {
                string ck = c[0];
                string cl = c[1];
                bool isAct = string.IsNullOrEmpty(_cursorSearch) && _cursorCategory.Equals(ck, StringComparison.OrdinalIgnoreCase);
                var pill = IosTheme.CreatePillButton(cl, isAct ? (ck == "local" ? IosTheme.IosGreen : IosTheme.IosBlue) : inactiveBg, () =>
                {
                    _cursorSearch = "";
                    _cursorCategory = ck;
                    _cursorLoadedKey = "";
                    _cursorItems = null;
                    LoadTab("theme");
                }, true);
                pill.Margin = new Thickness(0, 0, 6, 4);
                catWrap.Children.Add(pill);
            }
            filterCard.Children.Add(catWrap);
            stack.Children.Add(IosTheme.CreateCard(filterCard, new Thickness(14, 12, 14, 10)));

            // 3. Load Online Catalog asynchronously for active category or live web search
            string reqKey = _cursorCategory + "|" + _cursorSearch;
            if (_cursorCategory != "local" && (_cursorItems == null || _cursorLoadedKey != reqKey) && !_cursorLoading)
            {
                _cursorLoading = true;
                string capCat = _cursorCategory;
                string capSearch = _cursorSearch;
                string capKey = reqKey;
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    var fetched = CursorThemeManager.FetchByCategoryOrSearch(capCat, capSearch, false);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _cursorItems = fetched;
                        _cursorLoadedKey = capKey;
                        _cursorLoading = false;
                        if (_activeTab == "theme" && _themeSubTab == "cursors")
                            LoadTab("theme");
                    }));
                });
            }

            if (_cursorLoading && _cursorCategory != "local" && (_cursorItems == null || _cursorLoadedKey != reqKey))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrEmpty(_cursorSearch)
                        ? "Đang tải trực tiếp kho con trỏ từ RW-Designer & GitHub..."
                        : ("Đang tìm \"" + _cursorSearch + "\" trực tiếp trên RW-Designer..."),
                    Foreground = IosTheme.TextSecondary,
                    FontSize = 13,
                    Margin = new Thickness(6, 12, 6, 12),
                    TextWrapping = TextWrapping.Wrap
                });
                return stack;
            }

            var localPacks = CursorThemeManager.ListLocalPacks();
            List<CursorPackItem> displayList = (_cursorCategory == "local")
                ? localPacks
                : (_cursorItems ?? new List<CursorPackItem>());

            stack.Children.Add(new TextBlock
            {
                Text = "Hiển thị " + displayList.Count + " bộ con trỏ chuột (có ảnh xem trước thực tế) • Đã tải sẵn: " + localPacks.Count + " bộ",
                Foreground = IosTheme.TextSecondary,
                FontSize = 12,
                Margin = new Thickness(4, 2, 0, 8)
            });

            if (displayList.Count == 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "Không tìm thấy bộ con trỏ nào. Thử từ khóa tiếng Anh (VD: neon, anime, sword, rgb, genshin) hoặc bấm \"+ Nhập .ZIP\".",
                    Foreground = IosTheme.TextSecondary,
                    FontSize = 13,
                    Margin = new Thickness(4, 8, 0, 8)
                });
                return stack;
            }

            var gridWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var item in displayList)
                gridWrap.Children.Add(BuildCursorPackCard(item, inactiveBg));
            stack.Children.Add(gridWrap);
            return stack;
        }

        private UIElement BuildCursorPackCard(CursorPackItem item, SolidColorBrush inactiveBg)
        {
            Color accentColor = Color.FromRgb(10, 132, 255);
            try { accentColor = (Color)ColorConverter.ConvertFromString(item.AccentHex ?? "#0A84FF"); } catch { }

            var card = new Border
            {
                Width = 222,
                Margin = new Thickness(0, 0, 12, 12),
                Background = IosTheme.BgCard,
                BorderBrush = new SolidColorBrush(Color.FromRgb(42, 42, 50)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12)
            };

            var col = new StackPanel();

            // Visual preview box (real .cur icon if local, else crisp styled pointer badge)
            var previewBox = new Border
            {
                Height = 76,
                CornerRadius = new CornerRadius(10),
                Background = new LinearGradientBrush(
                    Color.FromArgb(46, accentColor.R, accentColor.G, accentColor.B),
                    Color.FromRgb(22, 22, 28),
                    45),
                BorderBrush = new SolidColorBrush(Color.FromArgb(70, accentColor.R, accentColor.G, accentColor.B)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var previewGrid = new Grid();
            ImageSource realCur = item.IsLocal ? CursorThemeManager.LoadCursorPreview(item.LocalDir) : null;
            if (realCur != null)
            {
                previewGrid.Children.Add(new System.Windows.Controls.Image
                {
                    Source = realCur,
                    Width = 48,
                    Height = 48,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            else if (!string.IsNullOrEmpty(item.ThumbUrl))
            {
                var remoteImg = new System.Windows.Controls.Image
                {
                    Stretch = Stretch.Uniform,
                    MaxHeight = 62,
                    MaxWidth = 188,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(remoteImg, BitmapScalingMode.HighQuality);
                previewGrid.Children.Add(remoteImg);
                string url = item.ThumbUrl;
                BitmapImage cached = TryGetCachedThumb(url);
                if (cached != null)
                {
                    remoteImg.Source = cached;
                }
                else
                {
                    System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try
                        {
                            using (var wc = new System.Net.WebClient())
                            {
                                wc.Headers["User-Agent"] = "Mozilla/5.0";
                                byte[] bytes = wc.DownloadData(url);
                                var bmp = StoreCachedThumb(url, bytes, 0);
                                if (bmp != null)
                                    Dispatcher.BeginInvoke(new Action(() => remoteImg.Source = bmp));
                            }
                        }
                        catch { }
                    });
                }
            }
            else
            {
                var ptrPath = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 4,2 L 4,28 L 10.5,22 L 15,31 L 19,29 L 14.5,20 L 23,20 Z"),
                    Fill = new SolidColorBrush(accentColor),
                    Stroke = Brushes.White,
                    StrokeThickness = 1.6,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    RenderTransform = new ScaleTransform(1.25, 1.25),
                    RenderTransformOrigin = new Point(0.5, 0.5)
                };
                previewGrid.Children.Add(ptrPath);
            }

            // Category / Local badge top-right
            var badge = new Border
            {
                Background = item.IsLocal ? IosTheme.IosGreen : new SolidColorBrush(Color.FromArgb(190, 28, 28, 36)),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 2, 6, 2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 6, 6, 0),
                Child = new TextBlock
                {
                    Text = item.IsLocal ? "Sẵn trên máy" : item.Category,
                    Foreground = Brushes.White,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold
                }
            };
            previewGrid.Children.Add(badge);
            previewBox.Child = previewGrid;
            col.Children.Add(previewBox);

            // Title & Meta
            col.Children.Add(new TextBlock
            {
                Text = item.Name,
                Foreground = IosTheme.TextPrimary,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            col.Children.Add(new TextBlock
            {
                Text = item.MetaText ?? (item.Category + " • " + item.Source),
                Foreground = IosTheme.TextSecondary,
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 10),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            // Action Buttons
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
            Border applyBtn = null;
            applyBtn = IosTheme.CreatePillButton(
                item.IsLocal ? "Áp dụng" : "Tải & Áp dụng",
                item.IsLocal ? IosTheme.IosGreen : IosTheme.IosBlue,
                () =>
                {
                    var lbl = applyBtn.Child as TextBlock;
                    if (lbl != null) lbl.Text = item.IsLocal ? "Đang áp dụng..." : "Đang tải 0%...";
                    System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                    {
                        string msg = CursorThemeManager.DownloadAndApply(item, pct =>
                        {
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                if (lbl != null) lbl.Text = "Đang tải " + pct + "%...";
                            }));
                        });
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            ShowToast(msg);
                            if (_cursorItems != null)
                            {
                                var found = _cursorItems.FirstOrDefault(x => x.Id == item.Id);
                                if (found != null)
                                {
                                    found.IsLocal = true;
                                    found.LocalDir = Path.Combine(CursorThemeManager.CursorsRootDir, item.Id);
                                }
                            }
                            LoadTab("theme");
                        }));
                    });
                }, true);
            btnRow.Children.Add(applyBtn);

            if (item.IsLocal)
            {
                btnRow.Children.Add(new Border { Width = 6 });
                btnRow.Children.Add(IosTheme.CreatePillButton("Xóa", IosTheme.IosPink, () =>
                {
                    ShowToast(CursorThemeManager.DeleteLocalPack(item));
                    _cursorItems = null;
                    LoadTab("theme");
                }, true));
            }
            col.Children.Add(btnRow);
            card.Child = col;
            return card;
        }

        private UIElement BuildDisplayPowerPanel(StackPanel stack, SolidColorBrush inactiveBg)
        {
            var cfg = DisplayPowerService.LoadConfig();
            int curBr = DisplayPowerService.GetBrightness();
            var pt = DisplayPowerService.GetPowerTimeouts();

            // CARD 1: Độ sáng màn hình, Lọc ánh sáng xanh & Giữ sáng
            var displayCard = new StackPanel();

            var brRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var brValTxt = new TextBlock
            {
                Text = curBr + "% (" + DisplayPowerService.LastBrightnessBackend + ")",
                FontFamily = IosTheme.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = IosTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                MinWidth = 86,
                TextAlignment = TextAlignment.Right
            };
            var brSlider = new IosSlider(10, 100, curBr, 180, Color.FromRgb(255, 159, 10));
            brSlider.Margin = new Thickness(0, 0, 10, 0);
            brSlider.ValueChanged += val =>
            {
                int v = (int)Math.Round(val);
                DisplayPowerService.SetBrightnessAsync(v);
                brValTxt.Text = v + "% (" + DisplayPowerService.LastBrightnessBackend + ")";
            };

            brRight.Children.Add(brValTxt);
            brRight.Children.Add(brSlider);
            foreach (int preset in new[] { 30, 50, 75, 100 })
            {
                int pv = preset;
                var pb = IosTheme.CreatePillButton(pv + "%", Math.Abs(curBr - pv) <= 4 ? IosTheme.IosBlue : inactiveBg, () =>
                {
                    brSlider.Value = pv;
                    DisplayPowerService.SetBrightnessAsync(pv);
                    brValTxt.Text = pv + "% (" + DisplayPowerService.LastBrightnessBackend + ")";
                    ShowToast("Độ sáng: " + pv + "%");
                }, true);
                pb.Margin = new Thickness(0, 0, 4, 0);
                brRight.Children.Add(pb);
            }
            displayCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE706", IosTheme.IosOrange, "Độ sáng màn hình", null,
                brRight, true));

            // Night Light / Blue Light Filter
            var nightBtns = new StackPanel { Orientation = Orientation.Horizontal };
            string[] nightLabels = { "Tắt", "Nhẹ", "Vừa", "Ấm" };
            for (int i = 0; i < nightLabels.Length; i++)
            {
                int lv = i;
                var nb = IosTheme.CreatePillButton(nightLabels[lv], cfg.NightWarmthLevel == lv ? IosTheme.IosOrange : inactiveBg, () =>
                {
                    if (lv > 0)
                    {
                        var c = DisplayPowerService.LoadConfig();
                        c.NightEyeCarePreset = lv;
                        DisplayPowerService.SaveConfig(c);
                    }
                    ShowToast(DisplayPowerService.SetNightWarmth(lv));
                    LoadTab("theme");
                }, true);
                nb.Margin = new Thickness(0, 0, 5, 0);
                nightBtns.Children.Add(nb);
            }
            displayCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE708", IosTheme.IosPurple, "Lọc ánh sáng xanh",
                cfg.AutoNightEyeCare ? "Tự bật khi vào chế độ Tối" : null,
                nightBtns, true));

            // Sáng / Tối + Compact Pro Schedule Panel
            var autoThemeRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            bool isLightNow = DisplayPowerService.GetIsWindowsLightTheme();
            autoThemeRight.Children.Add(IosTheme.CreatePillButton("Sáng", isLightNow ? IosTheme.IosOrange : inactiveBg, () =>
            {
                var c = DisplayPowerService.LoadConfig();
                ShowToast(DisplayPowerService.ApplyWindowsTheme(true, c.AutoThemeAffectApps, c.AutoThemeAffectSystem));
                LoadTab("theme");
            }, true));
            autoThemeRight.Children.Add(new Border { Width = 6 });
            autoThemeRight.Children.Add(IosTheme.CreatePillButton("Tối", !isLightNow ? IosTheme.IosPurple : inactiveBg, () =>
            {
                var c = DisplayPowerService.LoadConfig();
                ShowToast(DisplayPowerService.ApplyWindowsTheme(false, c.AutoThemeAffectApps, c.AutoThemeAffectSystem));
                LoadTab("theme");
            }, true));
            autoThemeRight.Children.Add(new Border { Width = 10 });
            var autoThemeToggle = new IosToggleSwitch(cfg.AutoThemeEnabled);
            autoThemeToggle.Toggled += on =>
            {
                var c = DisplayPowerService.LoadConfig();
                c.AutoThemeEnabled = on;
                DisplayPowerService.SaveConfig(c);
                if (on) DisplayPowerService.CheckAutoThemeSchedule();
                ShowToast(on
                    ? string.Format("Hẹn giờ: Sáng {0:D2}:{1:D2} → Tối {2:D2}:{3:D2}", c.LightStartHour, c.LightStartMinute, c.DarkStartHour, c.DarkStartMinute)
                    : "Đã tắt hẹn giờ Sáng / Tối");
                LoadTab("theme");
            };
            autoThemeRight.Children.Add(autoThemeToggle);
            displayCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE793", IosTheme.IosBlue, "Sáng / Tối",
                cfg.AutoThemeEnabled
                    ? string.Format("Lịch tự động: {0:D2}:{1:D2} – {2:D2}:{3:D2}", cfg.LightStartHour, cfg.LightStartMinute, cfg.DarkStartHour, cfg.DarkStartMinute)
                    : null,
                autoThemeRight, true));

            if (cfg.AutoThemeEnabled)
            {
                Func<string, int, int, Action<int, int>, UIElement> makeCompactTime = (label, h, m, onSave) =>
                {
                    var box = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    box.Children.Add(new TextBlock
                    {
                        Text = label,
                        Foreground = IosTheme.TextSecondary,
                        FontFamily = IosTheme.UiFont,
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 6, 0)
                    });
                    Action<int> stepMin = delta =>
                    {
                        int total = ((h * 60 + m + delta) % 1440 + 1440) % 1440;
                        onSave(total / 60, total % 60);
                    };
                    box.Children.Add(IosTheme.CreatePillButton("−", inactiveBg, () => stepMin(-15), true));
                    var tb = new TextBox
                    {
                        Text = string.Format("{0:D2}:{1:D2}", h, m),
                        Width = 52,
                        Height = 25,
                        Margin = new Thickness(4, 0, 4, 0),
                        Background = new SolidColorBrush(Color.FromRgb(22, 22, 28)),
                        Foreground = Brushes.White,
                        BorderBrush = new SolidColorBrush(Color.FromRgb(56, 56, 68)),
                        BorderThickness = new Thickness(1),
                        FontFamily = IosTheme.UiFont,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        HorizontalContentAlignment = HorizontalAlignment.Center,
                        VerticalContentAlignment = VerticalAlignment.Center
                    };
                    Action commitText = () =>
                    {
                        var parts = (tb.Text ?? "").Trim().Split(':');
                        int nh, nm;
                        if (parts.Length == 2 && int.TryParse(parts[0], out nh) && int.TryParse(parts[1], out nm) && nh >= 0 && nh <= 23 && nm >= 0 && nm <= 59)
                        {
                            if (nh != h || nm != m) onSave(nh, nm);
                        }
                        else tb.Text = string.Format("{0:D2}:{1:D2}", h, m);
                    };
                    tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) { commitText(); e.Handled = true; } };
                    tb.LostFocus += (s, e) => commitText();
                    box.Children.Add(tb);
                    box.Children.Add(IosTheme.CreatePillButton("+", inactiveBg, () => stepMin(15), true));
                    return box;
                };

                var schedInset = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(26, 26, 32)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(44, 44, 54)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 6, 0, 10)
                };
                var schedGrid = new Grid();
                schedGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                schedGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                schedGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var timePair = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                timePair.Children.Add(makeCompactTime("Sáng", cfg.LightStartHour, cfg.LightStartMinute, (nh, nm) =>
                {
                    var c = DisplayPowerService.LoadConfig();
                    c.LightStartHour = nh; c.LightStartMinute = nm;
                    DisplayPowerService.SaveConfig(c);
                    DisplayPowerService.CheckAutoThemeSchedule();
                    LoadTab("theme");
                }));
                timePair.Children.Add(new TextBlock
                {
                    Text = "→",
                    Foreground = IosTheme.TextSecondary,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 10, 0)
                });
                timePair.Children.Add(makeCompactTime("Tối", cfg.DarkStartHour, cfg.DarkStartMinute, (nh, nm) =>
                {
                    var c = DisplayPowerService.LoadConfig();
                    c.DarkStartHour = nh; c.DarkStartMinute = nm;
                    DisplayPowerService.SaveConfig(c);
                    DisplayPowerService.CheckAutoThemeSchedule();
                    LoadTab("theme");
                }));
                Grid.SetColumn(timePair, 0);
                schedGrid.Children.Add(timePair);

                var optsRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                optsRow.Children.Add(IosTheme.CreatePillButton("Ứng dụng", cfg.AutoThemeAffectApps ? IosTheme.IosBlue : inactiveBg, () =>
                {
                    var c = DisplayPowerService.LoadConfig();
                    c.AutoThemeAffectApps = !c.AutoThemeAffectApps;
                    DisplayPowerService.SaveConfig(c);
                    LoadTab("theme");
                }, true));
                optsRow.Children.Add(new Border { Width = 5 });
                optsRow.Children.Add(IosTheme.CreatePillButton("Hệ thống", cfg.AutoThemeAffectSystem ? IosTheme.IosBlue : inactiveBg, () =>
                {
                    var c = DisplayPowerService.LoadConfig();
                    c.AutoThemeAffectSystem = !c.AutoThemeAffectSystem;
                    DisplayPowerService.SaveConfig(c);
                    LoadTab("theme");
                }, true));
                optsRow.Children.Add(new Border { Width = 5 });
                optsRow.Children.Add(IosTheme.CreatePillButton("Bảo vệ mắt", cfg.AutoNightEyeCare ? IosTheme.IosOrange : inactiveBg, () =>
                {
                    var c = DisplayPowerService.LoadConfig();
                    c.AutoNightEyeCare = !c.AutoNightEyeCare;
                    DisplayPowerService.SaveConfig(c);
                    if (c.AutoNightEyeCare) DisplayPowerService.CheckAutoThemeSchedule();
                    ShowToast("Tự bật lọc ánh sáng xanh ban đêm: " + (c.AutoNightEyeCare ? "BẬT" : "TẮT"));
                    LoadTab("theme");
                }, true));
                Grid.SetColumn(optsRow, 2);
                schedGrid.Children.Add(optsRow);

                schedInset.Child = schedGrid;
                displayCard.Children.Add(schedInset);

                // Day / Night Wallpaper Auto-Sync Row
                var dnWallBtns = new StackPanel { Orientation = Orientation.Horizontal };
                string dayLbl = string.IsNullOrEmpty(cfg.DayWallpaperPath) ? "Nền Ngày: Chưa đặt" : ("Ngày: " + Path.GetFileNameWithoutExtension(cfg.DayWallpaperPath));
                if (dayLbl.Length > 20) dayLbl = dayLbl.Substring(0, 19) + "…";
                string nightLbl = string.IsNullOrEmpty(cfg.NightWallpaperPath) ? "Nền Đêm: Chưa đặt" : ("Đêm: " + Path.GetFileNameWithoutExtension(cfg.NightWallpaperPath));
                if (nightLbl.Length > 20) nightLbl = nightLbl.Substring(0, 19) + "…";

                dnWallBtns.Children.Add(IosTheme.CreatePillButton(dayLbl, !string.IsNullOrEmpty(cfg.DayWallpaperPath) ? IosTheme.IosOrange : inactiveBg, () =>
                {
                    var dlg = new OpenFileDialog { Title = "Chọn Video/Ảnh nền Ban Ngày", Filter = "Media|*.mp4;*.webm;*.mov;*.png;*.jpg;*.jpeg" };
                    if (dlg.ShowDialog() == true)
                    {
                        var c = DisplayPowerService.LoadConfig();
                        c.DayWallpaperPath = dlg.FileName;
                        DisplayPowerService.SaveConfig(c);
                        ShowToast("Đã lưu nền Ban Ngày: " + Path.GetFileName(dlg.FileName));
                        LoadTab("theme");
                    }
                }, true));
                dnWallBtns.Children.Add(new Border { Width = 6 });
                dnWallBtns.Children.Add(IosTheme.CreatePillButton(nightLbl, !string.IsNullOrEmpty(cfg.NightWallpaperPath) ? IosTheme.IosPurple : inactiveBg, () =>
                {
                    var dlg = new OpenFileDialog { Title = "Chọn Video/Ảnh nền Ban Đêm", Filter = "Media|*.mp4;*.webm;*.mov;*.png;*.jpg;*.jpeg" };
                    if (dlg.ShowDialog() == true)
                    {
                        var c = DisplayPowerService.LoadConfig();
                        c.NightWallpaperPath = dlg.FileName;
                        DisplayPowerService.SaveConfig(c);
                        ShowToast("Đã lưu nền Ban Đêm: " + Path.GetFileName(dlg.FileName));
                        LoadTab("theme");
                    }
                }, true));
                displayCard.Children.Add(IosTheme.CreateSettingRow("\uEB9F", IosTheme.IosTeal, "Hình nền Ngày / Đêm tự động", null, dnWallBtns, true));
            }

            // Keep Awake (Caffeine)
            var awakeToggle = new IosToggleSwitch(DisplayPowerService.IsKeepAwakeEnabled);
            awakeToggle.Toggled += on => ShowToast(DisplayPowerService.SetKeepAwake(on));
            displayCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE7E8", IosTheme.IosGreen, "Giữ sáng màn hình (Keep Awake)", null,
                awakeToggle, false));

            stack.Children.Add(IosTheme.CreateSectionHeader("Ánh sáng & Bảo vệ mắt"));
            stack.Children.Add(IosTheme.CreateCard(displayCard));

            // CARD 2: Tắt màn hình Windows, Tự động ngủ & Hẹn giờ tắt hẳn máy tính
            var powerCard = new StackPanel();

            var dispOffWrap = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 480 };
            foreach (int m in new[] { 1, 3, 5, 10, 15, 30, 0 })
            {
                int mins = m;
                string lbl = mins == 0 ? "Không bao giờ" : (mins + "p");
                var pill = IosTheme.CreatePillButton(lbl, pt.DisplayAcMin == mins ? IosTheme.IosBlue : inactiveBg, () =>
                {
                    ShowToast(DisplayPowerService.SetDisplayTimeoutMinutes(mins));
                    LoadTab("theme");
                }, true);
                pill.Margin = new Thickness(0, 2, 5, 2);
                dispOffWrap.Children.Add(pill);
            }
            powerCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE7F4", IosTheme.IosBlue, "Thời gian tự tắt màn hình (Windows)",
                "Hiện tại: " + (pt.DisplayAcMin == 0 ? "Không bao giờ" : (pt.DisplayAcMin + " phút")) + " (áp dụng cả cắm sạc & pin)",
                dispOffWrap, true));

            var sleepWrap = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 480 };
            foreach (int m in new[] { 10, 15, 30, 60, 0 })
            {
                int mins = m;
                string lbl = mins == 0 ? "Không bao giờ" : (mins + "p");
                var pill = IosTheme.CreatePillButton(lbl, pt.SleepAcMin == mins ? IosTheme.IosPurple : inactiveBg, () =>
                {
                    ShowToast(DisplayPowerService.SetSleepTimeoutMinutes(mins));
                    LoadTab("theme");
                }, true);
                pill.Margin = new Thickness(0, 2, 5, 2);
                sleepWrap.Children.Add(pill);
            }
            powerCard.Children.Add(IosTheme.CreateSettingRow(
                "\uE708", IosTheme.IosPurple, "Thời gian tự động ngủ (Sleep)",
                "Hiện tại: " + (pt.SleepAcMin == 0 ? "Không bao giờ" : (pt.SleepAcMin + " phút")),
                sleepWrap, true));

            // Shutdown Timer
            _shutdownCountdownText = new TextBlock
            {
                FontFamily = IosTheme.UiFont,
                FontSize = 11.5,
                Foreground = IosTheme.IosPink,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 0)
            };
            UpdateShutdownCountdownLabel();

            var shutWrap = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 480 };
            foreach (int m in new[] { 15, 30, 45, 60, 90, 120 })
            {
                int mins = m;
                var pill = IosTheme.CreatePillButton(mins + "p", inactiveBg, () =>
                {
                    ShowToast(DisplayPowerService.ScheduleShutdownMinutes(mins));
                    UpdateShutdownCountdownLabel();
                }, true);
                pill.Margin = new Thickness(0, 2, 5, 2);
                shutWrap.Children.Add(pill);
            }
            var cancelShut = IosTheme.CreatePillButton("Hủy hẹn giờ", new SolidColorBrush(Color.FromRgb(175, 46, 62)), () =>
            {
                ShowToast(DisplayPowerService.CancelShutdown());
                UpdateShutdownCountdownLabel();
            }, true);
            cancelShut.Margin = new Thickness(4, 2, 0, 2);
            shutWrap.Children.Add(cancelShut);

            var shutRowHost = new StackPanel();
            shutRowHost.Children.Add(IosTheme.CreateSettingRow(
                "\uE7E8", IosTheme.IosPink, "Hẹn giờ tắt hẳn máy tính (Shutdown)",
                "Đặt lịch tắt hoàn toàn Windows, có thể hủy bất kỳ lúc nào",
                shutWrap, false));
            _shutdownCountdownText.Margin = new Thickness(44, 0, 12, 8);
            shutRowHost.Children.Add(_shutdownCountdownText);
            powerCard.Children.Add(shutRowHost);

            stack.Children.Add(IosTheme.CreateSectionHeader("Quản lý Nguồn & Hẹn giờ Tắt máy"));
            stack.Children.Add(IosTheme.CreateCard(powerCard));

            return stack;
        }


        private void UpdateShutdownCountdownLabel()
        {
            if (_shutdownCountdownText == null) return;
            int rem = DisplayPowerService.GetShutdownRemainingSeconds();
            if (rem <= 0)
            {
                _shutdownCountdownText.Text = "Chưa đặt lịch hẹn giờ tắt máy.";
                _shutdownCountdownText.Foreground = IosTheme.TextSecondary;
            }
            else
            {
                var ts = TimeSpan.FromSeconds(rem);
                _shutdownCountdownText.Text = string.Format("Đang đếm ngược tắt máy: còn {0:D2}:{1:D2}:{2:D2}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
                _shutdownCountdownText.Foreground = IosTheme.IosPink;
            }
        }

    }
}
