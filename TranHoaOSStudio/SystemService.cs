using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace TranHoaOSStudio
{
    internal sealed class SystemSnapshot
    {
        public string CpuName { get; set; }
        public string RamText { get; set; }
        public int ProcessCount { get; set; }
        public bool LiteWallRunning { get; set; }
        public bool TranslucentTbRunning { get; set; }
        public bool TaskbarAutoHide { get; set; }
        public bool TaskbarDarkIcons { get; set; }
        public bool ClassicContextMenu { get; set; }
        public bool BootIntroStartup { get; set; }
        public bool LiteWallStartup { get; set; }
        public string ActivePowerPlan { get; set; }
    }

    internal static class SystemService
    {
        public static string LiteWallExe { get { return AppPaths.LiteWallExe; } }
        public static string BootIntroExe { get { return AppPaths.BootIntroExe; } }
        public static string DualBootDir { get { return AppPaths.DualBootDir; } }
        public static string WinOptDir { get { return AppPaths.WinOptDir; } }
        public static string WindhawkDir { get { return AppPaths.WindhawkDir; } }

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string StuckRectsKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3";
        private const string ClassicMenuKey = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32";

        private const uint ABM_GETSTATE = 0x00000004;
        private const uint ABM_SETSTATE = 0x0000000A;
        private const int ABS_AUTOHIDE = 0x00000001;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("shell32.dll")]
        private static extern uint SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string windowTitle);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        private const uint WM_COMMAND = 0x0111;
        private const int TOGGLE_DESKTOP_ICONS_CMD = 0x7402;

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr hMem);

        private static readonly Guid GuidBalanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        private static readonly Guid GuidHighPerf = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        private static readonly Guid GuidPowerSaver = new Guid("a1841308-3541-4fab-bc81-f71556f20b4a");

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        private static SystemSnapshot _cachedSnap;
        private static DateTime _cachedSnapAt = DateTime.MinValue;
        private static string _cachedCpuName;

        public static void TrimOwnMemory()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
                SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        public static SystemSnapshot CaptureSnapshot(bool forceRefresh = false)
        {
            if (!forceRefresh && _cachedSnap != null && (DateTime.UtcNow - _cachedSnapAt).TotalMilliseconds < 1200)
                return _cachedSnap;

            int procCount;
            HashSet<string> running = ProcessProbe.SnapshotNames(out procCount);
            if (_cachedCpuName == null) _cachedCpuName = ReadCpuName();
            var snap = new SystemSnapshot
            {
                CpuName = _cachedCpuName,
                RamText = ReadRamText(),
                ProcessCount = procCount,
                LiteWallRunning = running.Contains("LiteWall"),
                TranslucentTbRunning = running.Contains("TranslucentTB"),
                TaskbarAutoHide = GetTaskbarAutoHide(),
                TaskbarDarkIcons = GetSystemDarkTheme(),
                ClassicContextMenu = IsClassicContextMenuEnabled(),
                BootIntroStartup = HasRunEntry("TranHoaDevBootIntro"),
                LiteWallStartup = HasRunEntry("LiteWall"),
                ActivePowerPlan = GetActivePowerPlanName()
            };
            _cachedSnap = snap;
            _cachedSnapAt = DateTime.UtcNow;
            return snap;
        }

        public static void SetGamingMode(bool enableGaming)
        {
            if (enableGaming)
            {
                KillByName("LiteWall");
                KillByName("TranslucentTB");
                SetPowerPlan("ultimate");
            }
            else
            {
                if (File.Exists(LiteWallExe) && !ProcessProbe.IsRunning("LiteWall"))
                    Process.Start("explorer.exe", "\"" + LiteWallExe + "\"");
                LaunchTranslucentTB();
            }
        }

        public static void SetLiteWallRunning(bool run)
        {
            if (run)
            {
                if (File.Exists(LiteWallExe) && Process.GetProcessesByName("LiteWall").Length == 0)
                    Process.Start("explorer.exe", "\"" + LiteWallExe + "\"");
            }
            else
            {
                KillByName("LiteWall");
            }
        }

        public static bool GetDesktopIconsVisible()
        {
            IntPtr defView = FindDesktopShellDefView();
            if (defView == IntPtr.Zero) return true;
            IntPtr listView = FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView");
            return listView == IntPtr.Zero || IsWindowVisible(listView);
        }

        public static void SetDesktopIconsVisible(bool visible)
        {
            if (GetDesktopIconsVisible() == visible) return;
            IntPtr defView = FindDesktopShellDefView();
            if (defView != IntPtr.Zero)
                SendMessage(defView, WM_COMMAND, new IntPtr(TOGGLE_DESKTOP_ICONS_CMD), IntPtr.Zero);
        }

        private static IntPtr FindDesktopShellDefView()
        {
            IntPtr progman = FindWindow("Progman", null);
            IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero) return defView;

            IntPtr found = IntPtr.Zero;
            EnumWindows((h, _) =>
            {
                IntPtr dv = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (dv != IntPtr.Zero) { found = dv; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out ulong lpIdleTime, out ulong lpKernelTime, out ulong lpUserTime);

        private static ulong _prevIdle, _prevKernel, _prevUser;
        private static bool _hasCpuSample;

        public static double GetCpuUsagePercent()
        {
            ulong idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return 0;
            if (!_hasCpuSample)
            {
                _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
                _hasCpuSample = true;
                return 8.0; // Initial warm sample
            }
            ulong dIdle = idle - _prevIdle;
            ulong dKernel = kernel - _prevKernel;
            ulong dUser = user - _prevUser;
            _prevIdle = idle; _prevKernel = kernel; _prevUser = user;

            ulong total = dKernel + dUser;
            if (total == 0) return 0;
            double busy = (double)(total - dIdle) / total * 100.0;
            return Math.Max(0, Math.Min(100, busy));
        }

        public static void GetDiskCStats(out double usedPct, out string subtitle)
        {
            try
            {
                var d = new DriveInfo("C");
                double totalGb = d.TotalSize / (1024.0 * 1024.0 * 1024.0);
                double freeGb = d.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                usedPct = Math.Round((totalGb - freeGb) / totalGb * 100.0, 0);
                subtitle = string.Format("C:\\ trống {0:F0} GB", freeGb);
            }
            catch
            {
                usedPct = 0;
                subtitle = "NVMe C:\\";
            }
        }

        public static uint GetRamLoadPercent()
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            return GlobalMemoryStatusEx(ref m) ? m.dwMemoryLoad : 0;
        }

        public static List<KeyValuePair<string, string>> ScanDesktopGames()
        {
            var games = new List<KeyValuePair<string, string>>();
            string[] keywords = { "wuthering", "nghịch", "nghich", "steam", "level up", "valorant", "genshin", "league", "riot", "honkai", "epic" };
            string[] dirs = { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) };
            foreach (string d in dirs)
            {
                if (!Directory.Exists(d)) continue;
                foreach (string f in Directory.GetFiles(d, "*.lnk"))
                {
                    string name = Path.GetFileNameWithoutExtension(f);
                    string low = name.ToLowerInvariant();
                    foreach (string kw in keywords)
                    {
                        if (low.Contains(kw))
                        {
                            games.Add(new KeyValuePair<string, string>(name, f));
                            break;
                        }
                    }
                }
            }
            return games;
        }

        public static string GetCurrentDesktopMediaPath()
        {
            string cfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteWall", "config.ini");
            if (File.Exists(cfgPath))
            {
                foreach (string l in File.ReadAllLines(cfgPath, Encoding.UTF8))
                {
                    if (l.StartsWith("MediaPath=", StringComparison.OrdinalIgnoreCase))
                    {
                        string p = l.Substring(10).Trim();
                        if (File.Exists(p)) return p;
                    }
                }
            }
            string fallbackVideo = AppPaths.DefaultWallpaperMedia;
            if (!string.IsNullOrEmpty(fallbackVideo) && File.Exists(fallbackVideo)) return fallbackVideo;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false))
                {
                    string wp = k != null ? (k.GetValue("WallPaper") as string) : null;
                    if (!string.IsNullOrEmpty(wp) && File.Exists(wp)) return wp;
                }
            }
            catch { }
            return string.Empty;
        }

        public static string GetCurrentLockScreenPath()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP", false))
                {
                    string p = k != null ? (k.GetValue("LockScreenImagePath") as string) : null;
                    if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;
                }
            }
            catch { }
            string[] fallbacks =
            {
                @"C:\ProgramData\Win11Optimize\lockscreen_1920x1080.png",
                Path.Combine(AppPaths.DualBootDir, "assets", "splash_preview_1920x1080.png")
            };
            foreach (string f in fallbacks) if (File.Exists(f)) return f;
            return string.Empty;
        }

        public static string GetCurrentBootLogoPath()
        {
            // First check if active BootIntro video has a companion .jpg thumbnail
            string bootSel = GetBootIntroTheme();
            if (!string.IsNullOrEmpty(bootSel))
            {
                string vidPath = bootSel.StartsWith("video:", StringComparison.OrdinalIgnoreCase)
                    ? bootSel.Substring(6).Trim()
                    : Path.Combine(AppPaths.BootVideosDir, bootSel + ".webm");
                string thumb = vidPath + ".jpg";
                if (File.Exists(thumb)) return thumb;
            }

            string[] candidates =
            {
                Path.Combine(AppPaths.DualBootDir, "assets", "splash_preview_1920x1080.png"),
                Path.Combine(AppPaths.DualBootDir, "assets", "splash.bmp")
            };
            foreach (string f in candidates) if (File.Exists(f)) return f;
            return string.Empty;
        }

        public static bool GetLiteWallMuted()
        {
            string cfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteWall", "config.ini");
            if (!File.Exists(cfgPath)) return true;
            foreach (string l in File.ReadAllLines(cfgPath, Encoding.UTF8))
            {
                if (l.StartsWith("Muted=", StringComparison.OrdinalIgnoreCase))
                    return l.Substring(6).Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            return true;
        }

        public static void SetLiteWallMuted(bool muted)
        {
            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteWall");
            string cfgPath = Path.Combine(cfgDir, "config.ini");
            string mediaPath = AppPaths.DefaultWallpaperMedia;
            if (File.Exists(cfgPath))
            {
                foreach (string l in File.ReadAllLines(cfgPath, Encoding.UTF8))
                {
                    if (l.StartsWith("MediaPath=", StringComparison.OrdinalIgnoreCase))
                        mediaPath = l.Substring(10).Trim();
                }
            }
            ChangeLiteWallMedia(mediaPath, muted);
        }

        public static double GetLiteWallVolume()
        {
            string cfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteWall", "config.ini");
            if (!File.Exists(cfgPath)) return 0.35;
            foreach (string l in File.ReadAllLines(cfgPath, Encoding.UTF8))
            {
                if (l.StartsWith("Volume=", StringComparison.OrdinalIgnoreCase))
                {
                    double v;
                    if (double.TryParse(l.Substring(7).Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v))
                        return v;
                }
            }
            return 0.35;
        }

        public static void SetLiteWallVolume(double vol)
        {
            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteWall");
            string cfgPath = Path.Combine(cfgDir, "config.ini");
            string mediaPath = AppPaths.DefaultWallpaperMedia;
            if (File.Exists(cfgPath))
            {
                foreach (string l in File.ReadAllLines(cfgPath, Encoding.UTF8))
                {
                    if (l.StartsWith("MediaPath=", StringComparison.OrdinalIgnoreCase))
                        mediaPath = l.Substring(10).Trim();
                }
            }
            ChangeLiteWallMedia(mediaPath, vol <= 0.01, vol);
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

        private const uint SPI_SETDESKWALLPAPER = 0x0014;
        private const uint SPIF_UPDATEINIFILE = 0x01;
        private const uint SPIF_SENDCHANGE = 0x02;

        public static void SetStaticFallbackWallpaper(string mediaPath)
        {
            if (string.IsNullOrEmpty(mediaPath)) return;
            string imgPath = mediaPath;
            string ext = Path.GetExtension(mediaPath).ToLowerInvariant();
            if (ext == ".mp4" || ext == ".wmv" || ext == ".mov" || ext == ".webm")
            {
                string thumb = mediaPath + ".jpg";
                if (File.Exists(thumb)) imgPath = thumb;
                else return;
            }
            if (File.Exists(imgPath))
                SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, imgPath, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }

        public static bool GetLiteWallAutoPause()
        {
            string cfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteWall", "config.ini");
            if (!File.Exists(cfgPath)) return false;
            foreach (string l in File.ReadAllLines(cfgPath, Encoding.UTF8))
            {
                if (l.StartsWith("AutoPauseOnFullscreen=", StringComparison.OrdinalIgnoreCase))
                    return l.Substring(22).Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        private static bool TrySendLiteWallIpc(string jsonCommand)
        {
            try
            {
                using (var pipe = new System.IO.Pipes.NamedPipeClientStream(".", "tranhoadev_litewall_mpv", System.IO.Pipes.PipeDirection.Out))
                {
                    pipe.Connect(180);
                    byte[] data = Encoding.UTF8.GetBytes(jsonCommand + "\n");
                    pipe.Write(data, 0, data.Length);
                    pipe.Flush();
                    return true;
                }
            }
            catch { return false; }
        }

        private static bool IsVideoExtension(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".mp4" || ext == ".webm" || ext == ".mkv" || ext == ".wmv" || ext == ".mov" || ext == ".avi" || ext == ".m4v" || ext == ".gif";
        }

        private static string EscapeJsonString(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        public static void ChangeLiteWallMedia(string mediaPath, bool? overrideMuted = null, double? overrideVolume = null)
        {
            if (!File.Exists(mediaPath)) return;
            // Always update Windows static fallback wallpaper so Gaming Mode / exit NEVER leaves a black Desktop!
            SetStaticFallbackWallpaper(mediaPath);
            bool muted = overrideMuted.HasValue ? overrideMuted.Value : GetLiteWallMuted();
            double vol = overrideVolume.HasValue ? overrideVolume.Value : GetLiteWallVolume();
            bool autoPause = GetLiteWallAutoPause();

            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteWall");
            Directory.CreateDirectory(cfgDir);
            string cfgPath = Path.Combine(cfgDir, "config.ini");
            var sb = new StringBuilder();
            sb.AppendLine("# LiteWall Configuration");
            sb.AppendLine("MediaPath=" + mediaPath);
            sb.AppendLine("AutoPauseOnFullscreen=" + (autoPause ? "true" : "false"));
            sb.AppendLine("Muted=" + (muted ? "true" : "false"));
            sb.AppendLine("Volume=" + vol.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            File.WriteAllText(cfgPath, sb.ToString(), new UTF8Encoding(false));

            // 0ms Zero-Flicker IPC Hot-Reload if LiteWall + mpv are already running and target is video
            if (IsVideoExtension(mediaPath) && ProcessProbe.IsRunning("LiteWall") && ProcessProbe.IsRunning("mpv"))
            {
                int volPct = (int)Math.Round(Math.Max(0.0, Math.Min(1.0, vol)) * 100.0);
                bool ok1 = TrySendLiteWallIpc("{\"command\":[\"loadfile\",\"" + EscapeJsonString(mediaPath) + "\",\"replace\"]}");
                if (ok1)
                {
                    TrySendLiteWallIpc("{\"command\":[\"set_property\",\"mute\"," + ((muted || volPct <= 0) ? "true" : "false") + "]}");
                    TrySendLiteWallIpc("{\"command\":[\"set_property\",\"volume\"," + volPct + "]}");
                    TrySendLiteWallIpc("{\"command\":[\"set_property\",\"pause\",false]}");
                    return;
                }
            }

            // Fallback: cold start or switch between static image and video
            KillByName("LiteWall");
            Thread.Sleep(250);
            if (File.Exists(LiteWallExe))
                Process.Start("explorer.exe", "\"" + LiteWallExe + "\"");
        }

        public static void SetStartupEntry(string name, string exePath, bool enable)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key == null) return;
                if (enable)
                    key.SetValue(name, "\"" + exePath + "\"", RegistryValueKind.String);
                else if (key.GetValue(name) != null)
                    key.DeleteValue(name, false);
            }
        }

        public static bool HasRunEntry(string name)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey, false))
            {
                return key != null && key.GetValue(name) != null;
            }
        }

        public static bool IsInstantStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", false))
                {
                    if (key == null) return false;
                    object d = key.GetValue("StartupDelayInMSec");
                    object w = key.GetValue("WaitForIdleState");
                    return d != null && Convert.ToInt32(d) == 0 && w != null && Convert.ToInt32(w) == 0;
                }
            }
            catch { return false; }
        }

        public static string SetInstantStartupEnabled(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize"))
                {
                    if (key != null)
                    {
                        if (enable)
                        {
                            key.SetValue("StartupDelayInMSec", 0, RegistryValueKind.DWord);
                            key.SetValue("WaitForIdleState", 0, RegistryValueKind.DWord);
                        }
                        else
                        {
                            key.DeleteValue("StartupDelayInMSec", false);
                            key.DeleteValue("WaitForIdleState", false);
                        }
                    }
                }

                string studioExe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                string ps;
                if (enable)
                {
                    ps = "$trg = New-ScheduledTaskTrigger -AtLogOn -User \"$env:USERDOMAIN\\$env:USERNAME\"; " +
                         "$set = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds 0); " +
                         "Register-ScheduledTask -TaskName 'TranHoaDev_LiteWall_Instant' -Action (New-ScheduledTaskAction -Execute '" + LiteWallExe.Replace("'", "''") + "') -Trigger $trg -Settings $set -Force | Out-Null; " +
                         "Register-ScheduledTask -TaskName 'TranHoaDev_OSStudio_Instant' -Action (New-ScheduledTaskAction -Execute '" + studioExe.Replace("'", "''") + "' -Argument '--tray') -Trigger $trg -Settings $set -Force | Out-Null; " +
                         "$tb = Get-ChildItem \"$env:LOCALAPPDATA\\Packages\" -Filter '*TranslucentTB*' -ErrorAction SilentlyContinue | Select-Object -First 1; " +
                         "if ($tb) { Register-ScheduledTask -TaskName 'TranHoaDev_TranslucentTB_Instant' -Action (New-ScheduledTaskAction -Execute 'explorer.exe' -Argument \"shell:AppsFolder\\$($tb.Name)!TranslucentTB\") -Trigger $trg -Settings $set -Force | Out-Null }";
                }
                else
                {
                    ps = "Unregister-ScheduledTask -TaskName 'TranHoaDev_LiteWall_Instant','TranHoaDev_OSStudio_Instant','TranHoaDev_TranslucentTB_Instant' -Confirm:$false -ErrorAction SilentlyContinue";
                }

                RunHiddenCmd("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps.Replace("\"", "\\\"") + "\"");
                return enable
                    ? "Đã bật Khởi chạy tức thì 0 giây (AtLogOn + Bỏ chờ rảnh Explorer)!"
                    : "Đã tắt Khởi chạy tức thì 0 giây (về mặc định Windows).";
            }
            catch (Exception ex)
            {
                return "Lỗi cấu hình khởi chạy tức thì: " + ex.Message;
            }
        }

        public static string GetBootIntroTheme()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BootIntro", "theme.ini");
            if (File.Exists(p))
            {
                string v = File.ReadAllText(p, Encoding.UTF8).Trim();
                if (!string.IsNullOrEmpty(v)) return v;
            }
            return "hud_3";
        }

        public static void SetBootIntroTheme(string themeValue)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BootIntro");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "theme.ini"), themeValue, new UTF8Encoding(false));
        }

        public static int GetBootVideoVolume()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BootIntro", "volume.ini");
            int v;
            if (File.Exists(p) && int.TryParse(File.ReadAllText(p, Encoding.UTF8).Trim(), out v))
                return Math.Max(0, Math.Min(100, v));
            return 75;
        }

        public static void SetBootVideoVolume(int vol)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BootIntro");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "volume.ini"), Math.Max(0, Math.Min(100, vol)).ToString(), new UTF8Encoding(false));
        }

        public static List<KeyValuePair<string, string>> ListAllBootVideos()
        {
            var list = new List<KeyValuePair<string, string>>();
            string dir = AppPaths.BootVideosDir;
            if (!Directory.Exists(dir)) return list;
            foreach (string f in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".webm" && ext != ".mp4") continue;
                string key = Path.GetFileNameWithoutExtension(f);
                string label = key.Replace("_", " ");
                list.Add(new KeyValuePair<string, string>(key, label));
            }
            return list;
        }

        public static bool GetBrandOutroEnabled()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BootIntro", "outro.ini");
            if (!File.Exists(p)) return true;
            return File.ReadAllText(p, Encoding.UTF8).Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        public static void SetBrandOutroEnabled(bool enabled)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BootIntro");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "outro.ini"), enabled ? "true" : "false", new UTF8Encoding(false));
        }

        public static void StreamVideoPreview(string videoUrl)
        {
            string mpv = AppPaths.MpvExe;
            if (!File.Exists(mpv)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = mpv,
                    Arguments = "--ontop --autofit=960x540 --title=\"TranHoaOS Preview (ESC to close)\" --hwdec=auto --cache=yes --demuxer-max-bytes=64MiB --demuxer-readahead-secs=20 --loop-file=inf --network-timeout=15 --volume=70 \"" + videoUrl + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
            catch { }
        }

        public static void PreviewBootIntro()
        {
            if (File.Exists(BootIntroExe))
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + BootIntroExe + "\"") { UseShellExecute = true });
        }

        public static void SetTaskbarAutoHide(bool enable)
        {
            var abd = new APPBARDATA
            {
                cbSize = Marshal.SizeOf(typeof(APPBARDATA)),
                hWnd = FindWindow("Shell_TrayWnd", null),
                lParam = (IntPtr)(enable ? ABS_AUTOHIDE : 0)
            };
            SHAppBarMessage(ABM_SETSTATE, ref abd);

            using (var key = Registry.CurrentUser.OpenSubKey(StuckRectsKey, true))
            {
                if (key != null)
                {
                    var bytes = key.GetValue("Settings") as byte[];
                    if (bytes != null && bytes.Length > 8)
                    {
                        bytes[8] = enable ? (byte)(bytes[8] | 0x01) : (byte)(bytes[8] & ~0x01);
                        key.SetValue("Settings", bytes, RegistryValueKind.Binary);
                    }
                }
            }
        }

        public static bool GetTaskbarAutoHide()
        {
            var abd = new APPBARDATA
            {
                cbSize = Marshal.SizeOf(typeof(APPBARDATA)),
                hWnd = FindWindow("Shell_TrayWnd", null)
            };
            return (SHAppBarMessage(ABM_GETSTATE, ref abd) & 1) == 1;
        }

        public static void SetSystemDarkTheme(bool dark)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, true))
            {
                if (key != null)
                    key.SetValue("SystemUsesLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
            }
            RestartExplorer();
        }

        public static bool GetSystemDarkTheme()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, false))
            {
                if (key == null) return true;
                object v = key.GetValue("SystemUsesLightTheme");
                return v != null && Convert.ToInt32(v) == 0;
            }
        }

        public static void SetClassicContextMenu(bool enable)
        {
            if (enable)
            {
                using (var key = Registry.CurrentUser.CreateSubKey(ClassicMenuKey))
                {
                    if (key != null) key.SetValue("", "", RegistryValueKind.String);
                }
            }
            else
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", false);
            }
            RestartExplorer();
        }

        public static void SetTranslucentTbMode(string mode)
        {
            if (mode == "off")
            {
                KillByName("TranslucentTB");
                return;
            }

            string pkgRoot = FindTranslucentTbPackageDir();
            if (pkgRoot != null)
            {
                string roaming = Path.Combine(pkgRoot, "RoamingState");
                Directory.CreateDirectory(roaming);
                string accent = (mode == "clear") ? "clear" : "acrylic";
                string desktopColor = (mode == "clear") ? "#00000000" : "#66000000";
                string winColor = (mode == "clear") ? "#44000000" : "#88000000";

                string json = "{\n" +
                    "  \"$schema\": \"https://TranslucentTB.github.io/settings.schema.json\",\n" +
                    "  \"desktop_appearance\": { \"accent\": \"" + accent + "\", \"color\": \"" + desktopColor + "\", \"show_peek\": true, \"show_line\": false },\n" +
                    "  \"visible_window_appearance\": { \"enabled\": true, \"accent\": \"" + accent + "\", \"color\": \"" + winColor + "\", \"show_peek\": true, \"show_line\": false },\n" +
                    "  \"maximized_window_appearance\": { \"enabled\": true, \"accent\": \"" + accent + "\", \"color\": \"#99000000\", \"show_peek\": true, \"show_line\": false }\n" +
                    "}";
                File.WriteAllText(Path.Combine(roaming, "settings.json"), json, new UTF8Encoding(false));
            }

            KillByName("TranslucentTB");
            Thread.Sleep(300);
            LaunchTranslucentTB();
        }

        public static void LaunchTranslucentTB()
        {
            string pkgRoot = FindTranslucentTbPackageDir();
            if (pkgRoot == null) return;
            string pfn = Path.GetFileName(pkgRoot);
            Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + pfn + "!TranslucentTB") { UseShellExecute = true });
        }

        private static string FindTranslucentTbPackageDir()
        {
            string pkgs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
            if (!Directory.Exists(pkgs)) return null;
            foreach (string d in Directory.GetDirectories(pkgs, "*TranslucentTB*"))
                return d;
            return null;
        }

        public static void SetPowerPlan(string kind)
        {
            string guid = null;
            if (kind == "balanced") guid = GuidBalanced.ToString();
            else if (kind == "high") guid = GuidHighPerf.ToString();
            else if (kind == "ultimate")
            {
                string list = RunHiddenCmd("powercfg.exe", "/list");
                foreach (string line in list.Split('\n'))
                {
                    if (line.IndexOf("Ultimate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        line.IndexOf("Cao nh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        line.IndexOf("tối đa", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        guid = ExtractGuid(line);
                        break;
                    }
                }
                if (string.IsNullOrEmpty(guid)) guid = GuidHighPerf.ToString();
            }

            if (!string.IsNullOrEmpty(guid))
                RunHiddenCmd("powercfg.exe", "/setactive " + guid);
        }

        public static double CleanUserTempMb()
        {
            long freed = 0;
            string tmp = Path.GetTempPath();
            if (Directory.Exists(tmp))
            {
                foreach (string f in Directory.GetFiles(tmp))
                {
                    try { var fi = new FileInfo(f); long len = fi.Length; fi.Delete(); freed += len; } catch { }
                }
                foreach (string d in Directory.GetDirectories(tmp))
                {
                    try { Directory.Delete(d, true); } catch { }
                }
            }
            return Math.Round(freed / (1024.0 * 1024.0), 1);
        }

        public static bool RunElevatedPs1(string scriptPath, out string error)
        {
            error = null;
            if (!File.Exists(scriptPath))
            {
                error = "Không tìm thấy file script: " + Path.GetFileName(scriptPath);
                return false;
            }
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -NoExit -File \"" + scriptPath + "\"",
                    Verb = "runas",
                    UseShellExecute = true
                };
                Process.Start(psi);
                return true;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                error = ex.NativeErrorCode == 1223 ? "Bạn đã hủy cấp quyền Admin (UAC)." : ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool LaunchFile(string path, out string error)
        {
            error = null;
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                error = "Không tìm thấy file: " + Path.GetFileName(path);
                return false;
            }
            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static string UpdateBootLogoOnly(string sourceImagePath)
        {
            string pyScript = Path.Combine(DualBootDir, "prepare_boot_image.py");
            string assetsDir = Path.Combine(DualBootDir, "assets");
            if (!File.Exists(pyScript)) return "Không tìm thấy prepare_boot_image.py";

            RunHiddenCmd("python.exe", "\"" + pyScript + "\" \"" + sourceImagePath + "\" \"" + assetsDir + "\"");
            string applyPs1 = Path.Combine(DualBootDir, "5_Apply_TranHoaDev_BootLogo.ps1");
            string err;
            if (File.Exists(applyPs1) && RunElevatedPs1(applyPs1, out err))
                return "Đã tạo BMP 1920×1080 và mở UAC nạp vào UEFI!";
            return "Đã tạo ảnh Boot Logo UEFI (1920×1080 BMP)!";
        }

        public static string UpdateLockScreenOnly(string sourceImagePath)
        {
            if (!File.Exists(sourceImagePath)) return "Không tìm thấy file ảnh.";
            string destDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TranHoaOSStudio");
            Directory.CreateDirectory(destDir);
            string localLock = Path.Combine(destDir, "lockscreen_custom.png");

            // Convert cleanly to crisp PNG using System.Drawing (independent of Boot Logo!)
            try
            {
                using (var src = System.Drawing.Image.FromFile(sourceImagePath))
                using (var bmp = new System.Drawing.Bitmap(1920, 1080))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    double scale = Math.Max(1920.0 / src.Width, 1080.0 / src.Height);
                    int nw = (int)Math.Round(src.Width * scale);
                    int nh = (int)Math.Round(src.Height * scale);
                    int ox = (1920 - nw) / 2;
                    int oy = (1080 - nh) / 2;
                    g.DrawImage(src, ox, oy, nw, nh);
                    bmp.Save(localLock, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception ex) { return "Lỗi xử lý ảnh khóa: " + ex.Message; }

            // Apply independently to Windows PersonalizationCSP Lock Screen (does NOT touch Boot Logo!)
            string progDest = @"C:\ProgramData\Win11Optimize\lockscreen_1920x1080.png";
            string ps = "New-Item -ItemType Directory -Force -Path 'C:\\ProgramData\\Win11Optimize' | Out-Null; " +
                        "Copy-Item -LiteralPath '" + localLock.Replace("'", "''") + "' -Destination '" + progDest + "' -Force; " +
                        "$csp='HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\PersonalizationCSP'; " +
                        "if(-not(Test-Path $csp)){New-Item -Path $csp -Force|Out-Null}; " +
                        "Set-ItemProperty $csp -Name LockScreenImagePath -Value '" + progDest + "' -Type String; " +
                        "Set-ItemProperty $csp -Name LockScreenImageUrl -Value '" + progDest + "' -Type String; " +
                        "Set-ItemProperty $csp -Name LockScreenImageStatus -Value 1 -Type DWord;";
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"",
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                var p = Process.Start(psi);
                if (p != null) p.WaitForExit(10000);
                return "Đã đổi riêng Màn hình khóa thành công!";
            }
            catch
            {
                return "Đã hủy cấp quyền Admin (ảnh khóa chưa được ghi vào hệ thống).";
            }
        }

        public static string UpdateBootAndLockImage(string sourceImagePath)
        {
            return UpdateBootLogoOnly(sourceImagePath);
        }

        public static void RestartExplorer()
        {
            KillByName("explorer");
            Thread.Sleep(900);
            if (!ProcessProbe.IsRunning("explorer"))
                Process.Start("explorer.exe");
        }

        private static void KillByName(string name)
        {
            ProcessProbe.KillAll(name);
        }

        private static bool IsClassicContextMenuEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(ClassicMenuKey))
            {
                return k != null;
            }
        }

        private static string RunHiddenCmd(string file, string args)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = file,
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    string txt = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(8000);
                    return txt;
                }
            }
            catch (Exception ex) { return ex.Message; }
        }

        public static string GetActivePowerPlanKey()
        {
            IntPtr ptr = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out ptr) == 0 && ptr != IntPtr.Zero)
                {
                    Guid g = (Guid)Marshal.PtrToStructure(ptr, typeof(Guid));
                    if (g == GuidBalanced) return "balanced";
                    if (g == GuidHighPerf) return "high";
                    if (g == GuidPowerSaver) return "saver";
                    return "ultimate";
                }
            }
            catch { }
            finally
            {
                if (ptr != IntPtr.Zero) LocalFree(ptr);
            }
            return "high";
        }

        private static string GetActivePowerPlanName()
        {
            string k = GetActivePowerPlanKey();
            if (k == "balanced") return "Cân bằng (Balanced)";
            if (k == "high") return "Hiệu năng cao (High Performance)";
            if (k == "saver") return "Tiết kiệm pin (Power Saver)";
            return "Hiệu suất tối đa (Ultimate Performance)";
        }

        private static string ExtractGuid(string line)
        {
            int idx = line.IndexOf(':');
            if (idx < 0) return null;
            string rest = line.Substring(idx + 1).Trim();
            int sp = rest.IndexOf(' ');
            return sp > 0 ? rest.Substring(0, sp).Trim() : rest;
        }

        private static string _cpuNameCache;

        private static string ReadCpuName()
        {
            if (_cpuNameCache != null) return _cpuNameCache;
            string name = "x64 CPU";
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    if (k != null) name = (k.GetValue("ProcessorNameString") as string ?? "Intel Core").Trim();
                }
            }
            catch { }
            _cpuNameCache = name; // CPU model never changes during a session
            return name;
        }

        private static string ReadRamText()
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            if (GlobalMemoryStatusEx(ref m))
            {
                double total = m.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                double used = (m.ullTotalPhys - m.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
                return string.Format("{0:F1} / {1:F1} GB ({2}%)", used, total, m.dwMemoryLoad);
            }
            return "RAM OK";
        }
    }
}
