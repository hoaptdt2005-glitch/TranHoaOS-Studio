using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TranHoaOSStudio
{
    internal sealed class WidgetState
    {
        public bool Enabled { get; set; }
        public double Left { get; set; }
        public double Top { get; set; }
        public double Scale { get; set; }
        public double Opacity { get; set; }

        public WidgetState(double left, double top, double scale = 1.0, double opacity = 0.88)
        {
            Left = left;
            Top = top;
            Scale = scale;
            Opacity = opacity;
        }
    }

    /// <summary>
    /// Native lightweight iOS/macOS Sonoma-style Desktop Widgets (Clock, System Monitor, Brand Badge).
    /// Supports live drag-and-drop positioning, customizable scale/opacity, persistent coordinates,
    /// and automatic hide/restore during Gaming Mode.
    /// </summary>
    internal sealed class DesktopWidgetManager
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        private readonly Dictionary<string, Window> _windows = new Dictionary<string, Window>();
        private readonly Dictionary<string, WidgetState> _states = new Dictionary<string, WidgetState>();
        private readonly List<string> _hiddenForGaming = new List<string>();
        private readonly DispatcherTimer _updateTimer;

        private TextBlock _clockTimeTxt;
        private TextBlock _clockDateTxt;
        private TextBlock _sysRamTxt;
        private TextBlock _sysProcTxt;
        private Border _sysRamBar;

        private static string ConfigPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TranHoaOSStudio",
                    "widgets.ini");
            }
        }

        public DesktopWidgetManager()
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;

            _states["clock"] = new WidgetState(sw - 340, 42, 1.0, 0.90);
            _states["sysmon"] = new WidgetState(sw - 340, 186, 1.0, 0.88);
            _states["brand"] = new WidgetState(sw - 220, sh - 96, 1.0, 0.88);

            LoadStates();

            _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            _updateTimer.Tick += (s, e) => RefreshWidgetContent();
            _updateTimer.Start();

            // Restore enabled widgets on startup
            foreach (var kv in _states)
            {
                if (kv.Value.Enabled)
                    ShowWidget(kv.Key);
            }
        }

        public bool IsEnabled(string id)
        {
            WidgetState st;
            return _states.TryGetValue(id, out st) && st.Enabled;
        }

        public WidgetState GetState(string id)
        {
            return _states[id];
        }

        public void SetEnabled(string id, bool enable)
        {
            if (!_states.ContainsKey(id)) return;
            _states[id].Enabled = enable;
            SaveStates();
            if (enable) ShowWidget(id);
            else CloseWidget(id);
        }

        public void UpdateTransform(string id, double scale, double opacity)
        {
            if (!_states.ContainsKey(id)) return;
            _states[id].Scale = scale;
            _states[id].Opacity = opacity;
            SaveStates();
            if (_states[id].Enabled)
            {
                CloseWidget(id);
                ShowWidget(id);
            }
        }

        public void SuspendForGaming()
        {
            _hiddenForGaming.Clear();
            foreach (var kv in _states)
            {
                if (kv.Value.Enabled && _windows.ContainsKey(kv.Key))
                {
                    _hiddenForGaming.Add(kv.Key);
                    CloseWidget(kv.Key);
                }
            }
        }

        public void RestoreAfterGaming()
        {
            foreach (string id in _hiddenForGaming)
            {
                if (_states.ContainsKey(id) && _states[id].Enabled)
                    ShowWidget(id);
            }
            _hiddenForGaming.Clear();
        }

        public void CloseAll()
        {
            _updateTimer.Stop();
            foreach (string k in new List<string>(_windows.Keys))
                CloseWidget(k);
        }

        private void ShowWidget(string id)
        {
            CloseWidget(id);
            var st = _states[id];

            var win = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                ShowActivated = false,
                SizeToContent = SizeToContent.WidthAndHeight,
                Left = st.Left,
                Top = st.Top,
                Opacity = st.Opacity,
                Cursor = Cursors.SizeAll,
                ToolTip = "Kéo thả để di chuyển vị trí widget trên Desktop"
            };

            UIElement body = BuildWidgetBody(id);
            var scaleWrap = new Border
            {
                LayoutTransform = new ScaleTransform(st.Scale, st.Scale),
                Child = body
            };
            win.Content = scaleWrap;

            win.SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(win).Handle;
                int ex = GetWindowLong(h, GWL_EXSTYLE);
                SetWindowLong(h, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW);
                // Keep widget pinned smoothly on Desktop layer (behind open app windows!)
                SetWindowPos(h, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            };
            win.Activated += (s, e) =>
            {
                var h = new WindowInteropHelper(win).Handle;
                SetWindowPos(h, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            };
            win.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ChangedButton == MouseButton.Left)
                {
                    try
                    {
                        win.DragMove();
                        st.Left = win.Left;
                        st.Top = win.Top;
                        SaveStates();
                    }
                    catch { }
                }
            };

            win.Show();
            _windows[id] = win;
            RefreshWidgetContent();
        }

        private void CloseWidget(string id)
        {
            Window w;
            if (_windows.TryGetValue(id, out w))
            {
                try { w.Close(); } catch { }
                _windows.Remove(id);
            }
        }

        private UIElement BuildWidgetBody(string id)
        {
            var glass = new SolidColorBrush(Color.FromArgb(165, 14, 18, 28));
            var border = new SolidColorBrush(Color.FromArgb(95, 120, 210, 255));

            if (id == "clock")
            {
                var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                _clockTimeTxt = new TextBlock
                {
                    Text = DateTime.Now.ToString("HH:mm"),
                    FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"),
                    FontSize = 54,
                    FontWeight = FontWeights.Light,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                _clockDateTxt = new TextBlock
                {
                    Text = DateTime.Now.ToString("dddd, dd/MM/yyyy"),
                    FontFamily = IosTheme.UiFont,
                    FontSize = 13,
                    Foreground = IosTheme.IosTeal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, -4, 0, 0)
                };
                sp.Children.Add(_clockTimeTxt);
                sp.Children.Add(_clockDateTxt);

                return new Border
                {
                    Width = 280,
                    Background = glass,
                    BorderBrush = border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(18),
                    Padding = new Thickness(20, 14, 20, 16),
                    Child = sp
                };
            }

            if (id == "sysmon")
            {
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = "SYSTEM MONITOR",
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = IosTheme.IosTeal,
                    Margin = new Thickness(0, 0, 0, 8)
                });
                _sysRamTxt = new TextBlock
                {
                    Text = "RAM: --",
                    FontFamily = IosTheme.UiFont,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White
                };
                sp.Children.Add(_sysRamTxt);

                var track = new Border
                {
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
                    Margin = new Thickness(0, 6, 0, 8)
                };
                _sysRamBar = new Border
                {
                    Height = 6,
                    Width = 90,
                    CornerRadius = new CornerRadius(3),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Background = new LinearGradientBrush(Color.FromRgb(0, 229, 255), Color.FromRgb(48, 209, 88), 0)
                };
                track.Child = _sysRamBar;
                sp.Children.Add(track);

                _sysProcTxt = new TextBlock
                {
                    Text = "Tiến trình: --",
                    FontFamily = IosTheme.UiFont,
                    FontSize = 11.5,
                    Foreground = IosTheme.TextSecondary
                };
                sp.Children.Add(_sysProcTxt);

                return new Border
                {
                    Width = 280,
                    Background = glass,
                    BorderBrush = border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(18, 13, 18, 14),
                    Child = sp
                };
            }

            // Default: TranHoaDev Brand Badge
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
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
                    row.Children.Add(new Image { Source = bmp, Width = 24, Height = 24, Margin = new Thickness(0, 0, 8, 0) });
                }
                catch { }
            }
            row.Children.Add(new TextBlock { Text = "TRANHOA", FontFamily = IosTheme.UiFont, FontSize = 13, FontWeight = FontWeights.Light, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = "DEV", FontFamily = IosTheme.UiFont, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = IosTheme.IosTeal, Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });

            return new Border
            {
                Background = glass,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(13, 8, 15, 8),
                Child = row
            };
        }

        private void RefreshWidgetContent()
        {
            if (_windows.ContainsKey("clock") && _clockTimeTxt != null)
            {
                _clockTimeTxt.Text = DateTime.Now.ToString("HH:mm");
                _clockDateTxt.Text = DateTime.Now.ToString("dddd, dd/MM/yyyy");
            }
            if (_windows.ContainsKey("sysmon") && _sysRamTxt != null)
            {
                var snap = SystemService.CaptureSnapshot();
                _sysRamTxt.Text = "RAM: " + snap.RamText;
                _sysProcTxt.Text = snap.ProcessCount + " tiến trình  •  " + snap.ActivePowerPlan;
                double pct = SystemService.GetRamLoadPercent() / 100.0;
                _sysRamBar.Width = Math.Max(12, Math.Min(242, 242.0 * pct));
            }
        }

        private void LoadStates()
        {
            if (!File.Exists(ConfigPath)) return;
            foreach (string line in File.ReadAllLines(ConfigPath, Encoding.UTF8))
            {
                string[] parts = line.Split('|');
                if (parts.Length < 6) continue;
                string id = parts[0].Trim();
                if (!_states.ContainsKey(id)) continue;
                bool en; double l, t, sc, op;
                if (bool.TryParse(parts[1], out en) &&
                    double.TryParse(parts[2], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out l) &&
                    double.TryParse(parts[3], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out t) &&
                    double.TryParse(parts[4], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out sc) &&
                    double.TryParse(parts[5], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out op))
                {
                    _states[id].Enabled = en;
                    _states[id].Left = l;
                    _states[id].Top = t;
                    _states[id].Scale = sc;
                    _states[id].Opacity = op;
                }
            }
        }

        private void SaveStates()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
            var lines = new List<string>();
            foreach (var kv in _states)
            {
                var s = kv.Value;
                lines.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0}|{1}|{2:F0}|{3:F0}|{4:F2}|{5:F2}", kv.Key, s.Enabled, s.Left, s.Top, s.Scale, s.Opacity));
            }
            File.WriteAllLines(ConfigPath, lines.ToArray(), new UTF8Encoding(false));
        }
    }
}
