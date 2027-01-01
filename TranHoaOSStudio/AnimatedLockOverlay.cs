using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace TranHoaOSStudio
{
    /// <summary>
    /// Borderless fullscreen Animated Lock / Screensaver powered by hardware-accelerated mpv
    /// with a translucent iOS-style live clock & date overlay. Exits immediately on key press or mouse move.
    /// </summary>
    internal static class AnimatedLockOverlay
    {
        private static string MpvExe { get { return AppPaths.MpvExe; } }
        private static Process _mpvProc;
        private static Window _overlayWin;
        private static bool _active;

        public static bool IsActive { get { return _active; } }

        public static string Launch(string videoPathOverride = null)
        {
            if (_active) return "Màn hình chờ động đang chạy.";

            var cfg = DisplayPowerService.LoadConfig();
            string videoPath = !string.IsNullOrEmpty(videoPathOverride) ? videoPathOverride : cfg.ScreensaverVideoPath;
            if (string.IsNullOrEmpty(videoPath) || !File.Exists(videoPath))
            {
                // Auto fallback to currently active LiteWall live wallpaper video
                string curDesk = SystemService.GetCurrentDesktopMediaPath();
                if (!string.IsNullOrEmpty(curDesk) && File.Exists(curDesk))
                {
                    string ext = Path.GetExtension(curDesk).ToLowerInvariant();
                    if (ext == ".mp4" || ext == ".webm" || ext == ".wmv" || ext == ".mov" || ext == ".gif")
                        videoPath = curDesk;
                }
            }

            if (string.IsNullOrEmpty(videoPath) || !File.Exists(videoPath))
                return "Chưa chọn video cho Màn hình chờ động (hãy chọn 1 video 4K/GIF trước).";
            if (!File.Exists(MpvExe))
                return "Không tìm thấy mpv.exe để phát video nền chờ.";

            _active = true;
            try
            {
                _mpvProc = Process.Start(new ProcessStartInfo
                {
                    FileName = MpvExe,
                    Arguments = "--fs --loop-file=inf --hwdec=auto --no-audio --no-osc --no-osd-bar --panscan=1.0 --cursor-autohide=always --ontop \"" + videoPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
            catch (Exception ex)
            {
                _active = false;
                return "Lỗi khởi chạy màn hình chờ động: " + ex.Message;
            }

            try
            {
                ShowClockOverlayWindow(cfg.ShowClockOverlay);
            }
            catch
            {
                Stop();
            }

            return "Đang chạy Màn hình chờ động (nhấn phím hoặc di chuyển chuột để mở khóa).";
        }

        private static void ShowClockOverlayWindow(bool showClock)
        {
            var win = new Window
            {
                Title = "TranHoaOS Animated Lock",
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
                Topmost = true,
                ShowInTaskbar = false,
                Left = 0,
                Top = 0,
                Width = SystemParameters.PrimaryScreenWidth,
                Height = SystemParameters.PrimaryScreenHeight,
                Cursor = Cursors.None
            };

            var root = new Grid();
            var timeTxt = new TextBlock
            {
                FontFamily = IosTheme.UiFont,
                FontSize = 96,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 2, Opacity = 0.72 }
            };
            var dateTxt = new TextBlock
            {
                FontFamily = IosTheme.UiFont,
                FontSize = 22,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromArgb(230, 240, 244, 250)),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 16, ShadowDepth = 1, Opacity = 0.7 }
            };
            var hintTxt = new TextBlock
            {
                Text = "Nhấn phím bất kỳ hoặc di chuyển chuột để mở khóa",
                FontFamily = IosTheme.UiFont,
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromArgb(185, 228, 232, 240)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 38),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 12, ShadowDepth = 1, Opacity = 0.75 }
            };

            if (showClock)
            {
                var clockBox = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Top,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 72, 0, 0)
                };
                clockBox.Children.Add(timeTxt);
                clockBox.Children.Add(dateTxt);
                root.Children.Add(clockBox);
                root.Children.Add(hintTxt);
            }

            win.Content = root;

            Action updateClock = () =>
            {
                DateTime now = DateTime.Now;
                timeTxt.Text = now.ToString("HH:mm");
                string[] days = { "Chủ Nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy" };
                dateTxt.Text = days[(int)now.DayOfWeek] + ", " + now.ToString("dd/MM/yyyy");
            };
            updateClock();

            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += (s, e) =>
            {
                updateClock();
                try
                {
                    if (_mpvProc == null || _mpvProc.HasExited) Stop();
                }
                catch { Stop(); }
            };
            timer.Start();

            Point? startMouse = null;
            DateTime openedAt = DateTime.UtcNow;

            win.KeyDown += (s, e) => Stop();
            win.MouseDown += (s, e) => Stop();
            win.MouseMove += (s, e) =>
            {
                if ((DateTime.UtcNow - openedAt).TotalMilliseconds < 900) return;
                Point pt = e.GetPosition(win);
                if (!startMouse.HasValue) { startMouse = pt; return; }
                double dx = pt.X - startMouse.Value.X;
                double dy = pt.Y - startMouse.Value.Y;
                if ((dx * dx + dy * dy) >= 24 * 24) Stop();
            };
            win.Closed += (s, e) =>
            {
                timer.Stop();
                Stop();
            };

            _overlayWin = win;
            win.Show();
            win.Activate();
        }

        public static void Stop()
        {
            _active = false;
            try
            {
                if (_mpvProc != null && !_mpvProc.HasExited)
                    _mpvProc.Kill();
            }
            catch { }
            _mpvProc = null;

            if (_overlayWin != null)
            {
                var w = _overlayWin;
                _overlayWin = null;
                try { w.Close(); } catch { }
            }
        }
    }
}
