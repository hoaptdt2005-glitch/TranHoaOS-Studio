using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Application = System.Windows.Application;

namespace LiteWall
{
    internal sealed class WallpaperWindow : Window
    {
        private static readonly string MpvExe = ResolveMpvExe();
        private const string MpvPipeName = "tranhoadev_litewall_mpv";

        private static string ResolveMpvExe()
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string parentDir = Directory.GetParent(appDir) != null ? Directory.GetParent(appDir).FullName : appDir;
            string[] candidates =
            {
                Path.Combine(appDir, "mpv", "mpv.exe"),
                Path.Combine(parentDir, "mpv", "mpv.exe"),
                Path.Combine(parentDir, "BootIntro", "mpv", "mpv.exe")
            };
            foreach (string c in candidates)
                if (File.Exists(c)) return c;
            return candidates[0];
        }

        private readonly System.Windows.Controls.Image _image;
        private readonly DispatcherTimer _fsTimer;
        private readonly DispatcherTimer _watchdogTimer;
        private readonly LiteWallConfig _config;
        private Process _mpvProc;
        private IntPtr _mpvHwnd;
        private IntPtr _hwnd;
        private bool _fsPaused;
        private bool _isVideo;

        public WallpaperWindow(LiteWallConfig config)
        {
            _config = config;

            Title = "LiteWall";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Background = System.Windows.Media.Brushes.Black;
            Left = 0;
            Top = 0;
            Width = Screen.PrimaryScreen.Bounds.Width;
            Height = Screen.PrimaryScreen.Bounds.Height;

            var root = new Grid { Background = System.Windows.Media.Brushes.Black };
            _image = new System.Windows.Controls.Image
            {
                Stretch = Stretch.UniformToFill,
                Visibility = Visibility.Collapsed
            };
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
            root.Children.Add(_image);
            Content = root;

            _fsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _fsTimer.Tick += OnFullscreenCheckTick;

            _watchdogTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _watchdogTimer.Tick += OnWatchdogTick;

            SystemEvents.SessionSwitch += OnSessionSwitch;

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closing += OnClosing;
        }

        private void AttachActiveHandle()
        {
            var bounds = Screen.PrimaryScreen.Bounds;
            try
            {
                if (_isVideo)
                {
                    if (_mpvHwnd != IntPtr.Zero)
                        Win32DesktopHost.AttachToDesktop(_mpvHwnd, bounds.Width, bounds.Height);
                }
                else if (_hwnd != IntPtr.Zero)
                {
                    Win32DesktopHost.AttachToDesktop(_hwnd, bounds.Width, bounds.Height);
                }
            }
            catch { }
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            LoadMedia(_config.MediaPath);
            _fsTimer.Start();
            _watchdogTimer.Start();
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.SessionLogon)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    AttachActiveHandle();
                    if (_isVideo && !_fsPaused)
                    {
                        if (_mpvProc == null || _mpvProc.HasExited)
                            StartMpv(_config.MediaPath);
                        else
                            SendMpvPause(false);
                    }
                }));
            }
        }

        private void OnWatchdogTick(object sender, EventArgs e)
        {
            if (_isVideo)
            {
                if (_mpvProc == null || _mpvProc.HasExited)
                {
                    StartMpv(_config.MediaPath);
                }
                else
                {
                    if (_mpvHwnd != IntPtr.Zero && !Win32DesktopHost.IsAttachedToValidWorker(_mpvHwnd))
                        AttachActiveHandle();

                    // Only send unpause if mpv actually got paused while not fullscreen-paused (zero periodic stutter)
                    if (!_fsPaused && IsMpvPaused())
                        SendMpvPause(false);
                }
            }
            else if (_hwnd != IntPtr.Zero && !Win32DesktopHost.IsAttachedToValidWorker(_hwnd))
            {
                AttachActiveHandle();
            }
        }

        private void StopMpv()
        {
            _mpvHwnd = IntPtr.Zero;
            if (_mpvProc != null)
            {
                try
                {
                    if (!_mpvProc.HasExited)
                        _mpvProc.Kill();
                }
                catch { }
                try { _mpvProc.Dispose(); } catch { }
                _mpvProc = null;
            }
        }

        private void StartMpv(string path)
        {
            StopMpv();
            if (string.IsNullOrEmpty(path) || !File.Exists(path) || !File.Exists(MpvExe))
                return;

            var bounds = Screen.PrimaryScreen.Bounds;
            int vol = (int)Math.Round(Math.Max(0.0, Math.Min(1.0, _config.Volume)) * 100.0);
            string audioArgs = (_config.Muted || vol <= 0)
                ? "--mute=yes"
                : ("--mute=no --volume=" + vol);

            // Launch standalone borderless mpv with 144Hz-ready display-resample + oversample interpolation
            // Low-footprint local playback flags (--cache=no --demuxer-max-bytes=8MiB --vd-lavc-threads=2) cut RAM & threads >50%
            string args = "--no-config --pause=no --cursor-autohide=no --no-taskbar-progress --force-window=yes --no-border --geometry=" + bounds.Width + "x" + bounds.Height + "+0+0" +
                          " --loop-file=inf --no-osc --no-osd-bar --keepaspect=yes --panscan=1.0" +
                          " --cache=no --demuxer-max-bytes=8MiB --demuxer-max-back-bytes=2MiB --vd-lavc-threads=2 --ad-lavc-threads=1" +
                          " --vo=gpu --gpu-api=d3d11 --d3d11-flip=no --d3d11-sync-interval=1 --hwdec=d3d11va" +
                          " --video-sync=display-resample --interpolation --tscale=oversample" +
                          " --no-input-default-bindings --no-input-builtin-bindings --no-input-media-keys --no-input-cursor --input-vo-keyboard=no" +
                          " --input-ipc-server=\\\\.\\pipe\\" + MpvPipeName + " " + audioArgs +
                          " \"" + path + "\"";

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = MpvExe,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                _mpvProc = Process.Start(psi);
                if (_mpvProc == null) return;
                Win32DesktopHost.BindChildToProcessLifetime(_mpvProc.Handle);

                // Wait for mpv's native D3D11 window handle to appear (typically 150-400ms)
                IntPtr mh = IntPtr.Zero;
                for (int i = 0; i < 60 && !_mpvProc.HasExited; i++)
                {
                    _mpvProc.Refresh();
                    mh = _mpvProc.MainWindowHandle;
                    if (mh != IntPtr.Zero) break;
                    Thread.Sleep(50);
                }

                if (mh != IntPtr.Zero)
                {
                    _mpvHwnd = mh;
                    Win32DesktopHost.AttachToDesktop(_mpvHwnd, bounds.Width, bounds.Height);
                    Win32DesktopHost.TrimProcessMemory();
                }
            }
            catch { }
        }

        private static bool IsMpvPaused()
        {
            try
            {
                using (var pipe = new NamedPipeClientStream(".", MpvPipeName, PipeDirection.InOut))
                {
                    pipe.Connect(120);
                    var sw = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
                    var sr = new StreamReader(pipe, Encoding.UTF8);
                    sw.WriteLine("{\"command\":[\"get_property\",\"pause\"]}");
                    string resp = sr.ReadLine();
                    return resp != null && resp.IndexOf("\"data\":true", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        private static void SendMpvPause(bool pause)
        {
            try
            {
                using (var pipe = new NamedPipeClientStream(".", MpvPipeName, PipeDirection.Out))
                {
                    pipe.Connect(150);
                    string cmd = "{\"command\":[\"set_property\",\"pause\"," + (pause ? "true" : "false") + "]}\n";
                    byte[] data = Encoding.UTF8.GetBytes(cmd);
                    pipe.Write(data, 0, data.Length);
                    pipe.Flush();
                }
            }
            catch { }
        }

        private void LoadMedia(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return;

            string ext = Path.GetExtension(path).ToLowerInvariant();
            _isVideo = (ext == ".mp4" || ext == ".webm" || ext == ".mkv" || ext == ".wmv" || ext == ".mov" || ext == ".avi" || ext == ".m4v" || ext == ".gif");

            StopMpv();

            if (_isVideo)
            {
                _image.Visibility = Visibility.Collapsed;
                // Keep WPF host hidden so standalone mpv renders directly inside WorkerW
                Hide();
                StartMpv(path);
            }
            else
            {
                Show();
                AttachActiveHandle();
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                _image.Source = bmp;
                _image.Visibility = Visibility.Visible;
            }
        }

        private void OnFullscreenCheckTick(object sender, EventArgs e)
        {
            if (!_isVideo)
                return;

            if (!_config.AutoPauseOnFullscreen)
            {
                if (_fsPaused)
                {
                    _fsPaused = false;
                    SendMpvPause(false);
                }
                return;
            }

            IntPtr ignoreHwnd = _mpvHwnd != IntPtr.Zero ? _mpvHwnd : _hwnd;
            bool fsNow = FullscreenMonitor.IsFullscreenAppActive(ignoreHwnd);
            if (fsNow && !_fsPaused)
            {
                _fsPaused = true;
                SendMpvPause(true);
            }
            else if (!fsNow && _fsPaused)
            {
                _fsPaused = false;
                SendMpvPause(false);
            }
        }

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            _watchdogTimer.Stop();
            _fsTimer.Stop();
            StopMpv();
            Win32DesktopHost.RefreshDesktopWallpaper();
        }
    }

    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, @"Global\TranHoaDev_LiteWall_SingleInstance", out createdNew))
            {
                if (!createdNew)
                    return;

                // Wait until Explorer shell is ready on cold boot before attaching to WorkerW
                for (int i = 0; i < 60 && !Win32DesktopHost.IsShellReady(); i++)
                    Thread.Sleep(250);

                string defaultMedia = FindDefaultMedia();
                var cfg = ConfigStore.Load(defaultMedia);
                if (args.Length > 0 && File.Exists(args[0]))
                {
                    cfg.MediaPath = args[0];
                    ConfigStore.Save(cfg);
                }

                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var win = new WallpaperWindow(cfg);
                win.Show();
                app.Run();
            }
        }

        private static string FindDefaultMedia()
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string[] dirs =
            {
                Path.Combine(appDir, "wallpapers"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TranHoaOSStudio", "Wallpapers")
            };
            foreach (string d in dirs)
            {
                if (!Directory.Exists(d)) continue;
                string[] mp4s = Directory.GetFiles(d, "*.mp4");
                if (mp4s.Length > 0) return mp4s[0];
                string[] webms = Directory.GetFiles(d, "*.webm");
                if (webms.Length > 0) return webms[0];
            }
            return "";
        }
    }
}
