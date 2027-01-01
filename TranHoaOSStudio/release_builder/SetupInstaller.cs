using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TranHoaOSInstaller
{
    internal sealed class InstallerWindow : Window
    {
        private readonly string _installDir;
        private readonly CheckBox _chkStartup;
        private readonly CheckBox _chkDesktop;
        private readonly ProgressBar _progress;
        private readonly TextBlock _status;
        private readonly Button _btnInstall;
        private bool _installing;

        public InstallerWindow()
        {
            _installDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TranHoaOSStudio", "App");

            Title = "TranHoaOS Studio v3.1 — Trình cài đặt";
            Width = 480;
            Height = 330;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;

            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(18, 18, 23)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(48, 48, 60)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(26, 22, 26, 22)
            };
            card.MouseLeftButtonDown += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };

            var root = new StackPanel();

            // Header row with close button
            var hdr = new Grid();
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel();
            var brandRow = new StackPanel { Orientation = Orientation.Horizontal };
            brandRow.Children.Add(new TextBlock
            {
                Text = "TRANHOA",
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                FontSize = 20,
                FontWeight = FontWeights.Light,
                Foreground = Brushes.White
            });
            brandRow.Children.Add(new TextBlock
            {
                Text = "OS STUDIO",
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(10, 132, 255)),
                Margin = new Thickness(4, 0, 0, 0)
            });
            titleStack.Children.Add(brandRow);
            titleStack.Children.Add(new TextBlock
            {
                Text = "Windows 11 Control Center • Nền động 4K • Con trỏ • Gaming Mode",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 148, 160)),
                Margin = new Thickness(0, 4, 0, 0)
            });
            Grid.SetColumn(titleStack, 0);
            hdr.Children.Add(titleStack);

            var closeBtn = new Button
            {
                Content = "✕",
                Width = 28,
                Height = 28,
                Background = new SolidColorBrush(Color.FromRgb(34, 34, 42)),
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 192)),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Top
            };
            closeBtn.Click += (s, e) => { if (!_installing) Close(); };
            Grid.SetColumn(closeBtn, 1);
            hdr.Children.Add(closeBtn);
            root.Children.Add(hdr);

            // Install path info
            root.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 33)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 16, 0, 12),
                Child = new TextBlock
                {
                    Text = "Thư mục cài đặt: " + _installDir,
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(190, 190, 205)),
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            });

            _chkDesktop = new CheckBox
            {
                Content = "Tạo biểu tượng ngoài màn hình Desktop & Start Menu",
                IsChecked = true,
                Foreground = Brushes.White,
                FontSize = 12.5,
                Margin = new Thickness(2, 4, 0, 6)
            };
            _chkStartup = new CheckBox
            {
                Content = "Tự động khởi chạy mượt (0 giây) cùng Windows",
                IsChecked = true,
                Foreground = Brushes.White,
                FontSize = 12.5,
                Margin = new Thickness(2, 0, 0, 16)
            };
            root.Children.Add(_chkDesktop);
            root.Children.Add(_chkStartup);

            _progress = new ProgressBar
            {
                Height = 8,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Background = new SolidColorBrush(Color.FromRgb(38, 38, 48)),
                Foreground = new SolidColorBrush(Color.FromRgb(10, 132, 255)),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 8)
            };
            root.Children.Add(_progress);

            _status = new TextBlock
            {
                Text = "Sẵn sàng cài đặt (không cần quyền Admin, hỗ trợ Windows 10/11 x64).",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromRgb(152, 152, 166)),
                Margin = new Thickness(0, 0, 0, 14)
            };
            root.Children.Add(_status);

            _btnInstall = new Button
            {
                Content = "Cài đặt ngay",
                Height = 38,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Background = new SolidColorBrush(Color.FromRgb(10, 132, 255)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            _btnInstall.Click += (s, e) => BeginInstall();
            root.Children.Add(_btnInstall);

            card.Child = root;
            Content = card;
        }

        private void BeginInstall()
        {
            if (_installing) return;
            _installing = true;
            _btnInstall.IsEnabled = false;
            _chkDesktop.IsEnabled = false;
            _chkStartup.IsEnabled = false;
            bool doDesktop = _chkDesktop.IsChecked == true;
            bool doStartup = _chkStartup.IsChecked == true;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    SetUi(5, "Đang dừng tiến trình cũ (nếu có)...");
                    KillProcess("TranHoaOSStudio");
                    KillProcess("LiteWall");
                    KillProcess("mpv");
                    Thread.Sleep(350);

                    Directory.CreateDirectory(_installDir);
                    SetUi(15, "Đang giải nén TranHoaOS Studio & nhân 4K mpv...");

                    using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
                    {
                        if (res == null) throw new InvalidOperationException("Không tìm thấy gói dữ liệu nhúng payload.zip.");
                        using (var zip = new ZipArchive(res, ZipArchiveMode.Read))
                        {
                            int total = Math.Max(1, zip.Entries.Count);
                            int done = 0;
                            foreach (var entry in zip.Entries)
                            {
                                string targetPath = Path.Combine(_installDir, entry.FullName.Replace('/', '\\'));
                                if (string.IsNullOrEmpty(entry.Name))
                                {
                                    Directory.CreateDirectory(targetPath);
                                }
                                else
                                {
                                    Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
                                    using (var src = entry.Open())
                                    using (var dst = File.Create(targetPath))
                                        src.CopyTo(dst);
                                }
                                done++;
                                int pct = 15 + (int)(done * 70.0 / total);
                                SetUi(pct, "Đang giải nén: " + entry.Name);
                            }
                        }
                    }

                    string studioExe = Path.Combine(_installDir, "TranHoaOSStudio.exe");
                    string liteWallExe = Path.Combine(_installDir, "LiteWall.exe");
                    string icoPath = Path.Combine(_installDir, "brand", "TranHoaDev.ico");

                    if (doDesktop)
                    {
                        SetUi(88, "Đang tạo biểu tượng Desktop & Start Menu...");
                        CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "TranHoaOS Studio.lnk"), studioExe, _installDir, icoPath);
                        CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "TranHoaOS Studio.lnk"), studioExe, _installDir, icoPath);
                    }

                    if (doStartup)
                    {
                        SetUi(94, "Đang thiết lập khởi chạy 0 giây cùng Windows...");
                        string ps =
                            "$trg = New-ScheduledTaskTrigger -AtLogOn -User \"$env:USERDOMAIN\\$env:USERNAME\"; " +
                            "$set = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds 0); " +
                            "Register-ScheduledTask -TaskName 'TranHoaDev_LiteWall_Instant' -Action (New-ScheduledTaskAction -Execute '" + liteWallExe.Replace("'", "''") + "') -Trigger $trg -Settings $set -Force | Out-Null; " +
                            "Register-ScheduledTask -TaskName 'TranHoaDev_OSStudio_Instant' -Action (New-ScheduledTaskAction -Execute '" + studioExe.Replace("'", "''") + "' -Argument '--tray') -Trigger $trg -Settings $set -Force | Out-Null;";
                        RunHidden("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps.Replace("\"", "\\\"") + "\"");
                    }

                    SetUi(100, "Cài đặt hoàn tất! Đang mở TranHoaOS Studio...");
                    if (File.Exists(liteWallExe)) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + liteWallExe + "\""));
                    if (File.Exists(studioExe)) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + studioExe + "\""));

                    Thread.Sleep(1100);
                    Dispatcher.BeginInvoke(new Action(() => Close()));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _installing = false;
                        _btnInstall.IsEnabled = true;
                        _status.Text = "Lỗi cài đặt: " + ex.Message;
                        _status.Foreground = new SolidColorBrush(Color.FromRgb(255, 85, 105));
                    }));
                }
            });
        }

        private void SetUi(int pct, string msg)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _progress.Value = pct;
                _status.Text = msg;
            }));
        }

        private static void KillProcess(string name)
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try { p.Kill(); } catch { }
                    try { p.Dispose(); } catch { }
                }
            }
            catch { }
        }

        private static void RunHidden(string file, string args)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = file,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                    if (p != null) p.WaitForExit(10000);
            }
            catch { }
        }

        private static void CreateShortcut(string lnkPath, string targetExe, string workDir, string icoPath)
        {
            string ps = "$s = (New-Object -ComObject WScript.Shell).CreateShortcut('" + lnkPath.Replace("'", "''") + "'); " +
                        "$s.TargetPath = '" + targetExe.Replace("'", "''") + "'; " +
                        "$s.WorkingDirectory = '" + workDir.Replace("'", "''") + "'; " +
                        "$s.Description = 'TranHoaOS Studio — Windows 11 Control Center'; " +
                        (File.Exists(icoPath) ? ("$s.IconLocation = '" + icoPath.Replace("'", "''") + ",0'; ") : "") +
                        "$s.Save();";
            RunHidden("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps.Replace("\"", "\\\"") + "\"");
        }
    }

    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            var app = new Application();
            app.Run(new InstallerWindow());
        }
    }
}
