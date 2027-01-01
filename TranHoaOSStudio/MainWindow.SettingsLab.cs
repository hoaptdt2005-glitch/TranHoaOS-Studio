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
        private UIElement BuildFeatureLabPage()
        {
            if (_allFeatures == null) _allFeatures = FeatureCatalog.BuildAll100Features();

            var stack = new StackPanel();
            var inactiveBg = IosTheme.BgPillInactive;

            // Smart Auto-Optimizer Header Card (Score + 1-Click Presets)
            int actRec, totRec, scorePct;
            FeatureCatalog.ComputeOptimizationScore(_allFeatures, out actRec, out totRec, out scorePct);
            var optBar = new Grid();
            optBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            optBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var scoreStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var scoreTitleTxt = new TextBlock
            {
                Text = "Điểm tối ưu tự động: " + scorePct + " / 100",
                FontFamily = IosTheme.UiFont,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = scorePct >= 80 ? IosTheme.IosGreen : (scorePct >= 50 ? IosTheme.IosBlue : IosTheme.IosOrange)
            };
            var scoreSubTxt = new TextBlock
            {
                Text = "Đang bật " + actRec + "/" + totRec + " tinh chỉnh khuyên dùng an toàn • Chọn gói tự động hoặc gạt từng mục bên dưới",
                FontFamily = IosTheme.UiFont,
                FontSize = 11.5,
                Foreground = IosTheme.TextSecondary,
                Margin = new Thickness(0, 2, 0, 0)
            };
            Action refreshScoreInPlace = () =>
            {
                int a, t, p;
                FeatureCatalog.ComputeOptimizationScore(_allFeatures, out a, out t, out p);
                scoreTitleTxt.Text = "Điểm tối ưu tự động: " + p + " / 100";
                scoreTitleTxt.Foreground = p >= 80 ? IosTheme.IosGreen : (p >= 50 ? IosTheme.IosBlue : IosTheme.IosOrange);
                scoreSubTxt.Text = "Đang bật " + a + "/" + t + " tinh chỉnh khuyên dùng an toàn • Chọn gói tự động hoặc gạt từng mục bên dưới";
            };
            scoreStack.Children.Add(scoreTitleTxt);
            scoreStack.Children.Add(scoreSubTxt);
            Grid.SetColumn(scoreStack, 0);
            optBar.Children.Add(scoreStack);

            var presetBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            presetBtns.Children.Add(IosTheme.CreatePillButton("Tự tối ưu Mượt Win 11", IosTheme.IosGreen, () =>
            {
                ShowToast(FeatureCatalog.ApplySmartSmoothWin11Preset(_allFeatures));
                LoadTab("lab");
            }, true));
            presetBtns.Children.Add(new Border { Width = 6 });
            presetBtns.Children.Add(IosTheme.CreatePillButton("Tự tối ưu Gaming", IosTheme.IosBlue, () =>
            {
                ShowToast(FeatureCatalog.ApplySmartGamingPreset(_allFeatures));
                LoadTab("lab");
            }, true));
            presetBtns.Children.Add(new Border { Width = 6 });
            presetBtns.Children.Add(IosTheme.CreatePillButton("Về mặc định", inactiveBg, () =>
            {
                ShowToast(FeatureCatalog.RestoreSafeHkcuDefaults(_allFeatures));
                LoadTab("lab");
            }, true));
            Grid.SetColumn(presetBtns, 1);
            optBar.Children.Add(presetBtns);
            stack.Children.Add(IosTheme.CreateCard(optBar, new Thickness(16, 12, 16, 12)));

            // Top Filter & Search Card
            var filterStack = new StackPanel();

            var topSearchRow = new Grid();
            topSearchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topSearchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            topSearchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _labSearchBox = new IosSearchBox("Tìm trong 100 tính năng (VD: FPS, chuột, RAM, DNS, Copilot, quảng cáo...)", _labQuery);
            Grid.SetColumn(_labSearchBox, 0);
            topSearchRow.Children.Add(_labSearchBox);

            var modeSeg = new IosSegmentedControl(new[]
            {
                new KeyValuePair<string, string>("all", "Tất cả"),
                new KeyValuePair<string, string>("rec", "Khuyên dùng"),
                new KeyValuePair<string, string>("active", "Đang bật"),
                new KeyValuePair<string, string>("admin", "Admin")
            }, _labFilterMode, key =>
            {
                _labFilterMode = key;
                LoadTab("lab");
            });
            modeSeg.Margin = new Thickness(0);
            Grid.SetColumn(modeSeg, 2);
            topSearchRow.Children.Add(modeSeg);
            filterStack.Children.Add(topSearchRow);

            var cats = new[] { "Tất cả", "Taskbar", "Explorer", "Gaming", "Hiệu năng", "Bảo mật/AI", "Giao diện", "Mạng/DNS", "Hệ thống" };
            var catCounts = new Dictionary<string, int>();
            catCounts["Tất cả"] = _allFeatures.Count;
            foreach (var f in _allFeatures)
            {
                int c;
                catCounts.TryGetValue(f.Category, out c);
                catCounts[f.Category] = c + 1;
            }

            var catWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var listHost = new StackPanel();
            var countLbl = new TextBlock
            {
                FontFamily = IosTheme.UiFont,
                FontSize = 11.5,
                Foreground = IosTheme.TextSecondary,
                Margin = new Thickness(6, 0, 0, 10)
            };

            Func<FeatureItem, Action, Border> buildFeatureTile = (f, onToggled) =>
            {
                var tile = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(23, 23, 27)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(40, 40, 46)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(4),
                    ToolTip = string.Format("#{0:D2} • {1}\n{2}\nNguồn: {3}", f.Number, f.Category, f.Description ?? "", f.Source)
                };

                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var numLbl = new TextBlock
                {
                    Text = string.Format("{0:D2}", f.Number),
                    FontFamily = IosTheme.UiFont,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = f.Recommended ? IosTheme.IosGreen : IosTheme.TextMuted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Width = 22
                };
                Grid.SetColumn(numLbl, 0);
                g.Children.Add(numLbl);

                var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 10, 0) };
                var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
                titleRow.Children.Add(new TextBlock
                {
                    Text = f.Title,
                    FontFamily = IosTheme.UiFont,
                    FontSize = 12.2,
                    FontWeight = FontWeights.Medium,
                    Foreground = IosTheme.TextPrimary,
                    TextWrapping = TextWrapping.Wrap
                });
                infoStack.Children.Add(titleRow);
                if (!string.IsNullOrEmpty(f.Description))
                {
                    infoStack.Children.Add(new TextBlock
                    {
                        Text = f.Description,
                        FontFamily = IosTheme.UiFont,
                        FontSize = 11,
                        Foreground = IosTheme.TextSecondary,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }
                Grid.SetColumn(infoStack, 1);
                g.Children.Add(infoStack);

                UIElement rightCtrl;
                if (f.IsToggle)
                {
                    var tog = new IosToggleSwitch(f.GetState());
                    tog.Toggled += on =>
                    {
                        try
                        {
                            ShowToast(f.Execute(on));
                            refreshScoreInPlace();
                            if (onToggled != null) onToggled();
                        }
                        catch (Exception ex) { ShowToast("Lỗi: " + ex.Message); }
                    };
                    rightCtrl = tog;
                }
                else
                {
                    string btnLabel = f.RequiresAdmin ? "Admin" : "Chạy";
                    Brush btnBg = f.RequiresAdmin ? IosTheme.IosOrange : IosTheme.IosBlue;
                    rightCtrl = IosTheme.CreatePillButton(btnLabel, btnBg, () =>
                    {
                        try { ShowToast(f.Execute(true)); }
                        catch (Exception ex) { ShowToast("Lỗi: " + ex.Message); }
                    }, true);
                }
                Grid.SetColumn(rightCtrl, 2);
                g.Children.Add(rightCtrl);

                tile.Child = g;
                tile.MouseEnter += (s, e) => tile.BorderBrush = new SolidColorBrush(Color.FromRgb(64, 64, 74));
                tile.MouseLeave += (s, e) => tile.BorderBrush = new SolidColorBrush(Color.FromRgb(40, 40, 46));
                return tile;
            };

            Action renderList = null;
            renderList = () =>
            {
                listHost.Children.Clear();
                string q = (_labQuery ?? "").Trim().ToLowerInvariant();
                var matched = new List<FeatureItem>();
                foreach (var f in _allFeatures)
                {
                    if (_labCategory != "Tất cả" && f.Category != _labCategory) continue;
                    if (_labFilterMode == "rec" && !f.Recommended) continue;
                    if (_labFilterMode == "active" && (!f.IsToggle || !f.GetState())) continue;
                    if (_labFilterMode == "admin" && !f.RequiresAdmin) continue;
                    if (!string.IsNullOrEmpty(q) &&
                        f.Title.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0 &&
                        (f.Description ?? "").ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0 &&
                        f.Source.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0 &&
                        f.Category.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0)
                        continue;
                    matched.Add(f);
                }

                bool groupedMode = (_labCategory == "Tất cả" && string.IsNullOrEmpty(q) && _labFilterMode == "all");
                countLbl.Text = groupedMode
                    ? string.Format("{0} tính năng chia theo 8 nhóm  •  Bấm vào từng nhóm để mở rộng / thu gọn", matched.Count)
                    : string.Format("Hiển thị {0} / {1} tính năng phù hợp", matched.Count, _allFeatures.Count);

                if (matched.Count == 0)
                {
                    listHost.Children.Add(IosTheme.CreateCard(new TextBlock
                    {
                        Text = "Không tìm thấy tính năng phù hợp với bộ lọc hiện tại.",
                        FontFamily = IosTheme.UiFont,
                        FontSize = 13,
                        Foreground = IosTheme.TextSecondary,
                        Margin = new Thickness(6, 14, 6, 14)
                    }));
                    return;
                }

                if (groupedMode)
                {
                    for (int ci = 1; ci < cats.Length; ci++)
                    {
                        string catName = cats[ci];
                        var groupItems = matched.FindAll(x => x.Category == catName);
                        if (groupItems.Count == 0) continue;

                        int activeCount = 0;
                        foreach (var gi in groupItems) { if (gi.IsToggle && gi.GetState()) activeCount++; }

                        bool isExp = _expandedLabCats.Contains(catName);
                        Brush catCol = GetLabCategoryBrush(catName);
                        string catGlyph = GetLabCategoryGlyph(catName);

                        var groupStack = new StackPanel();
                        var headRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                        var activeChip = IosTheme.CreateStatusChip(activeCount + " đang bật", IosTheme.IosGreen, Color.FromArgb(36, 48, 209, 88));
                        activeChip.Margin = new Thickness(0, 0, 8, 0);
                        activeChip.Visibility = activeCount > 0 ? Visibility.Visible : Visibility.Collapsed;
                        headRight.Children.Add(activeChip);

                        var totalChip = IosTheme.CreateStatusChip(groupItems.Count + " mục", IosTheme.TextSecondary, Color.FromArgb(36, 255, 255, 255));
                        totalChip.Margin = new Thickness(0, 0, 10, 0);
                        headRight.Children.Add(totalChip);
                        headRight.Children.Add(new TextBlock
                        {
                            Text = isExp ? "▴" : "▾",
                            FontFamily = IosTheme.UiFont,
                            FontSize = 14,
                            Foreground = IosTheme.TextSecondary,
                            VerticalAlignment = VerticalAlignment.Center
                        });

                        var headRow = IosTheme.CreateSettingRow(catGlyph, catCol, catName, null, headRight, isExp);
                        headRow.Cursor = Cursors.Hand;
                        string capturedCat = catName;
                        headRow.MouseLeftButtonDown += (s, e) =>
                        {
                            e.Handled = true;
                            if (_expandedLabCats.Contains(capturedCat)) _expandedLabCats.Remove(capturedCat);
                            else _expandedLabCats.Add(capturedCat);
                            LoadTab("lab");
                        };
                        groupStack.Children.Add(headRow);

                        if (isExp)
                        {
                            var capturedGroup = groupItems;
                            var capturedChip = activeChip;
                            Action refreshGroupCount = () =>
                            {
                                int cntNow = 0;
                                foreach (var gi in capturedGroup) { if (gi.IsToggle && gi.GetState()) cntNow++; }
                                ((TextBlock)capturedChip.Child).Text = cntNow + " đang bật";
                                capturedChip.Visibility = cntNow > 0 ? Visibility.Visible : Visibility.Collapsed;
                            };
                            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 8) };
                            foreach (var gi in groupItems)
                                grid.Children.Add(buildFeatureTile(gi, refreshGroupCount));
                            groupStack.Children.Add(grid);
                        }

                        listHost.Children.Add(IosTheme.CreateCard(groupStack));
                    }
                }
                else
                {
                    Action onFlatToggle = _labFilterMode == "active" ? (Action)(() => renderList()) : null;
                    var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
                    foreach (var f in matched)
                        grid.Children.Add(buildFeatureTile(f, onFlatToggle));
                    listHost.Children.Add(IosTheme.CreateCard(grid, new Thickness(10, 10, 10, 10)));
                }
            };

            foreach (string c in cats)
            {
                string ck = c;
                int cnt = catCounts.ContainsKey(ck) ? catCounts[ck] : 0;
                string pillLabel = ck == "Tất cả" ? "Tất cả (100)" : (ck + " (" + cnt + ")");
                var pill = IosTheme.CreatePillButton(pillLabel, _labCategory == ck ? IosTheme.IosGreen : inactiveBg, () =>
                {
                    _labCategory = ck;
                    LoadTab("lab");
                }, true);
                pill.Margin = new Thickness(0, 2, 6, 2);
                catWrap.Children.Add(pill);
            }
            filterStack.Children.Add(catWrap);
            stack.Children.Add(IosTheme.CreateCard(filterStack, new Thickness(14, 12, 14, 12)));

            _labSearchBox.QueryChanged += txt => { _labQuery = txt; renderList(); };
            stack.Children.Add(countLbl);
            stack.Children.Add(listHost);
            renderList();
            return stack;
        }

        private static Brush GetLabCategoryBrush(string cat)
        {
            if (cat == "Gaming") return IosTheme.IosGreen;
            if (cat == "Hiệu năng") return IosTheme.IosOrange;
            if (cat == "Bảo mật/AI") return IosTheme.IosPink;
            if (cat == "Giao diện") return IosTheme.IosPurple;
            if (cat == "Mạng/DNS") return IosTheme.IosTeal;
            if (cat == "Explorer") return IosTheme.IosOrange;
            return IosTheme.IosBlue;
        }

        private static string GetLabCategoryGlyph(string cat)
        {
            if (cat == "Taskbar") return "\uE75B";
            if (cat == "Explorer") return "\uE8B7";
            if (cat == "Gaming") return "\uE7FC";
            if (cat == "Hiệu năng") return "\uE945";
            if (cat == "Bảo mật/AI") return "\uE72E";
            if (cat == "Giao diện") return "\uE790";
            if (cat == "Mạng/DNS") return "\uE774";
            return "\uE713";
        }

        private static string FormatStartupDisplayName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "App";
            if (rawName.StartsWith("GoogleChromeAutoLaunch_", StringComparison.OrdinalIgnoreCase)) return "Google Chrome";
            if (rawName.StartsWith("MicrosoftEdgeAutoLaunch_", StringComparison.OrdinalIgnoreCase)) return "Microsoft Edge";
            if (rawName.Equals("TranHoaDevBootIntro", StringComparison.OrdinalIgnoreCase)) return "TranHoaDev BootIntro";
            if (rawName.Length > 34) return rawName.Substring(0, 32) + "…";
            return rawName;
        }

        private static string FormatStartupShortPath(string command)
        {
            if (string.IsNullOrEmpty(command)) return "";
            string trimmed = command.Trim();
            string exe = trimmed;
            if (trimmed.StartsWith("\""))
            {
                int endQ = trimmed.IndexOf('"', 1);
                if (endQ > 1) exe = trimmed.Substring(1, endQ - 1);
            }
            else
            {
                int sp = trimmed.IndexOf(' ');
                if (sp > 0) exe = trimmed.Substring(0, sp);
            }
            try { return Path.GetFileName(exe); } catch { return exe; }
        }

    }
}
