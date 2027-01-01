using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace TranHoaOSStudio
{
    internal sealed class DisplayPowerConfig
    {
        public int ScreensaverTimeoutMin { get; set; } // 0 = Off
        public string ScreensaverVideoPath { get; set; }
        public bool PauseOnFullscreen { get; set; }
        public bool ShowClockOverlay { get; set; }
        public int NightWarmthLevel { get; set; } // 0 = Off, 1 = Mild, 2 = Medium, 3 = Warm
        public int SoftwareBrightnessPct { get; set; } // 35..100 fallback
        public bool AutoThemeEnabled { get; set; }
        public int LightStartHour { get; set; }
        public int LightStartMinute { get; set; }
        public int DarkStartHour { get; set; }
        public int DarkStartMinute { get; set; }
        public bool AutoThemeAffectApps { get; set; }
        public bool AutoThemeAffectSystem { get; set; }
        public bool AutoNightEyeCare { get; set; } // Auto-enable blue light filter in Dark/Night mode (default true)
        public int NightEyeCarePreset { get; set; } // 1=5000K, 2=4200K (default), 3=3400K
        public string DayWallpaperPath { get; set; }
        public string NightWallpaperPath { get; set; }

        public DisplayPowerConfig()
        {
            ScreensaverTimeoutMin = 0;
            ScreensaverVideoPath = "";
            PauseOnFullscreen = true;
            ShowClockOverlay = true;
            NightWarmthLevel = 0;
            SoftwareBrightnessPct = 100;
            AutoThemeEnabled = false;
            LightStartHour = 6;
            LightStartMinute = 0;
            DarkStartHour = 18;
            DarkStartMinute = 0;
            AutoThemeAffectApps = true;
            AutoThemeAffectSystem = false;
            AutoNightEyeCare = true;
            NightEyeCarePreset = 2;
            DayWallpaperPath = "";
            NightWallpaperPath = "";
        }
    }

    internal sealed class PowerTimeouts
    {
        public int DisplayAcMin { get; set; }
        public int DisplayDcMin { get; set; }
        public int SleepAcMin { get; set; }
        public int SleepDcMin { get; set; }
    }

    internal static class DisplayPowerService
    {
        private static readonly string ConfigDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TranHoaOSStudio");

        private static readonly string ConfigPath = Path.Combine(ConfigDir, "display_power.ini");
        private static string MpvExe { get { return AppPaths.MpvExe; } }

        private static bool _keepAwake;
        private static DateTime _shutdownTargetUtc = DateTime.MinValue;
        private static string _lastBrightnessBackend = "Auto";
        private static int _cachedBrightness = -1;
        private static int _pendingBrightness = -1;
        private static int _brightnessWorkerRunning;
        private static PowerTimeouts _cachedPowerTimeouts;
        private static DateTime _powerTimeoutsAt = DateTime.MinValue;

        public static string LastBrightnessBackend { get { return _lastBrightnessBackend; } }
        public static bool IsKeepAwakeEnabled { get { return _keepAwake; } }

        // ===== Win32 P/Invoke =====

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        private struct RAMP
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)]
            public ushort[] Red;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)]
            public ushort[] Green;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)]
            public ushort[] Blue;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool SetDeviceGammaRamp(IntPtr hDC, ref RAMP lpRamp);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, [In] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern uint SetThreadExecutionState(uint esFlags);

        private const uint ES_CONTINUOUS = 0x80000000;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;
        private const uint ES_DISPLAY_REQUIRED = 0x00000002;
        private const uint MONITOR_DEFAULTTOPRIMARY = 1;
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        // ===== Config Persistence =====

        public static DisplayPowerConfig LoadConfig()
        {
            var cfg = new DisplayPowerConfig();
            if (!File.Exists(ConfigPath)) return cfg;
            try
            {
                foreach (string line in File.ReadAllLines(ConfigPath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    int iv;
                    if (k == "ScreensaverTimeoutMin" && int.TryParse(v, out iv)) cfg.ScreensaverTimeoutMin = Math.Max(0, iv);
                    else if (k == "ScreensaverVideoPath") cfg.ScreensaverVideoPath = v;
                    else if (k == "PauseOnFullscreen") cfg.PauseOnFullscreen = !v.Equals("false", StringComparison.OrdinalIgnoreCase);
                    else if (k == "ShowClockOverlay") cfg.ShowClockOverlay = !v.Equals("false", StringComparison.OrdinalIgnoreCase);
                    else if (k == "NightWarmthLevel" && int.TryParse(v, out iv)) cfg.NightWarmthLevel = Math.Max(0, Math.Min(3, iv));
                    else if (k == "SoftwareBrightnessPct" && int.TryParse(v, out iv)) cfg.SoftwareBrightnessPct = Math.Max(35, Math.Min(100, iv));
                    else if (k == "AutoThemeEnabled") cfg.AutoThemeEnabled = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    else if (k == "LightStartHour" && int.TryParse(v, out iv)) cfg.LightStartHour = Math.Max(0, Math.Min(23, iv));
                    else if (k == "LightStartMinute" && int.TryParse(v, out iv)) cfg.LightStartMinute = Math.Max(0, Math.Min(59, iv));
                    else if (k == "DarkStartHour" && int.TryParse(v, out iv)) cfg.DarkStartHour = Math.Max(0, Math.Min(23, iv));
                    else if (k == "DarkStartMinute" && int.TryParse(v, out iv)) cfg.DarkStartMinute = Math.Max(0, Math.Min(59, iv));
                    else if (k == "AutoThemeAffectApps") cfg.AutoThemeAffectApps = !v.Equals("false", StringComparison.OrdinalIgnoreCase);
                    else if (k == "AutoThemeAffectSystem") cfg.AutoThemeAffectSystem = !v.Equals("false", StringComparison.OrdinalIgnoreCase);
                    else if (k == "AutoNightEyeCare") cfg.AutoNightEyeCare = !v.Equals("false", StringComparison.OrdinalIgnoreCase);
                    else if (k == "NightEyeCarePreset" && int.TryParse(v, out iv)) cfg.NightEyeCarePreset = Math.Max(1, Math.Min(3, iv));
                    else if (k == "DayWallpaperPath") cfg.DayWallpaperPath = v;
                    else if (k == "NightWallpaperPath") cfg.NightWallpaperPath = v;
                }
            }
            catch { }
            return cfg;
        }

        public static void SaveConfig(DisplayPowerConfig cfg)
        {
            if (cfg == null) return;
            try
            {
                Directory.CreateDirectory(ConfigDir);
                var sb = new StringBuilder();
                sb.AppendLine("ScreensaverTimeoutMin=" + cfg.ScreensaverTimeoutMin);
                sb.AppendLine("ScreensaverVideoPath=" + (cfg.ScreensaverVideoPath ?? ""));
                sb.AppendLine("PauseOnFullscreen=" + (cfg.PauseOnFullscreen ? "true" : "false"));
                sb.AppendLine("ShowClockOverlay=" + (cfg.ShowClockOverlay ? "true" : "false"));
                sb.AppendLine("NightWarmthLevel=" + cfg.NightWarmthLevel);
                sb.AppendLine("SoftwareBrightnessPct=" + cfg.SoftwareBrightnessPct);
                sb.AppendLine("AutoThemeEnabled=" + (cfg.AutoThemeEnabled ? "true" : "false"));
                sb.AppendLine("LightStartHour=" + cfg.LightStartHour);
                sb.AppendLine("LightStartMinute=" + cfg.LightStartMinute);
                sb.AppendLine("DarkStartHour=" + cfg.DarkStartHour);
                sb.AppendLine("DarkStartMinute=" + cfg.DarkStartMinute);
                sb.AppendLine("AutoThemeAffectApps=" + (cfg.AutoThemeAffectApps ? "true" : "false"));
                sb.AppendLine("AutoThemeAffectSystem=" + (cfg.AutoThemeAffectSystem ? "true" : "false"));
                sb.AppendLine("AutoNightEyeCare=" + (cfg.AutoNightEyeCare ? "true" : "false"));
                sb.AppendLine("NightEyeCarePreset=" + cfg.NightEyeCarePreset);
                sb.AppendLine("DayWallpaperPath=" + (cfg.DayWallpaperPath ?? ""));
                sb.AppendLine("NightWallpaperPath=" + (cfg.NightWallpaperPath ?? ""));
                File.WriteAllText(ConfigPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        // ===== Auto Light / Dark Mode by Time of Day =====

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

        private const string PersonalizeReg = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        public static bool GetIsWindowsLightTheme()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(PersonalizeReg, false))
                {
                    if (key == null) return false;
                    object v = key.GetValue("AppsUseLightTheme");
                    return v != null && Convert.ToInt32(v) == 1;
                }
            }
            catch { return false; }
        }

        public static string ApplyWindowsTheme(bool isLight, bool affectApps = true, bool affectSystem = true)
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(PersonalizeReg))
                {
                    if (key != null)
                    {
                        int val = isLight ? 1 : 0;
                        if (affectApps) key.SetValue("AppsUseLightTheme", val, Microsoft.Win32.RegistryValueKind.DWord);
                        if (affectSystem) key.SetValue("SystemUsesLightTheme", val, Microsoft.Win32.RegistryValueKind.DWord);
                    }
                }
                // Broadcast WM_SETTINGCHANGE asynchronously so UI thread NEVER freezes!
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        UIntPtr res;
                        SendMessageTimeout(new IntPtr(0xFFFF), 0x001A /* WM_SETTINGCHANGE */, UIntPtr.Zero, "ImmersiveColorSet", 0x0002, 400, out res);
                    }
                    catch { }
                });

                // Auto-sync Night Eye-Care (Blue Light Filter) & Day/Night Wallpaper with Dark/Light mode
                var cfg = LoadConfig();
                string targetWall = isLight ? cfg.DayWallpaperPath : cfg.NightWallpaperPath;
                if (!string.IsNullOrEmpty(targetWall) && File.Exists(targetWall))
                {
                    string curWall = SystemService.GetCurrentDesktopMediaPath();
                    if (!string.Equals(curWall, targetWall, StringComparison.OrdinalIgnoreCase))
                        SystemService.ChangeLiteWallMedia(targetWall);
                }
                if (cfg.AutoNightEyeCare)
                {
                    if (!isLight)
                    {
                        int lvl = cfg.NightWarmthLevel > 0 ? cfg.NightWarmthLevel : (cfg.NightEyeCarePreset > 0 ? cfg.NightEyeCarePreset : 2);
                        SetNightWarmth(lvl);
                        return "Nền Tối + Bảo vệ mắt";
                    }
                    else if (cfg.NightWarmthLevel > 0)
                    {
                        SetNightWarmth(0);
                        return "Nền Sáng";
                    }
                }
                return isLight ? "Nền Sáng" : "Nền Tối";
            }
            catch (Exception ex)
            {
                return "Lỗi đổi giao diện Sáng/Tối: " + ex.Message;
            }
        }

        public static void CheckAutoThemeSchedule()
        {
            try
            {
                var cfg = LoadConfig();
                if (!cfg.AutoThemeEnabled) return;
                int nowMin = DateTime.Now.Hour * 60 + DateTime.Now.Minute;
                int lightMin = cfg.LightStartHour * 60 + cfg.LightStartMinute;
                int darkMin = cfg.DarkStartHour * 60 + cfg.DarkStartMinute;

                bool shouldBeLight;
                if (lightMin < darkMin)
                    shouldBeLight = (nowMin >= lightMin && nowMin < darkMin);
                else if (lightMin > darkMin)
                    shouldBeLight = (nowMin >= lightMin || nowMin < darkMin);
                else
                    return;

                bool needThemeChange = GetIsWindowsLightTheme() != shouldBeLight;
                bool needEyeCareSync = cfg.AutoNightEyeCare && ((!shouldBeLight && cfg.NightWarmthLevel == 0) || (shouldBeLight && cfg.NightWarmthLevel > 0));
                if (needThemeChange || needEyeCareSync)
                    ApplyWindowsTheme(shouldBeLight, cfg.AutoThemeAffectApps, cfg.AutoThemeAffectSystem);
            }
            catch { }
        }

        // ===== Brightness (WMI -> DDC/CI -> Gamma fallback) =====

        public static int GetBrightness()
        {
            if (_cachedBrightness >= 10) return _cachedBrightness;

            // 1. WMI (Laptop / eDP internal panel)
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        int val = Convert.ToInt32(obj["CurrentBrightness"]);
                        _lastBrightnessBackend = "WMI";
                        _cachedBrightness = Math.Max(0, Math.Min(100, val));
                        return _cachedBrightness;
                    }
                }
            }
            catch { }

            // 2. DDC/CI (External desktop monitor)
            try
            {
                IntPtr hMon = MonitorFromWindow(GetDesktopWindow(), MONITOR_DEFAULTTOPRIMARY);
                uint count;
                if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                {
                    var mons = new PHYSICAL_MONITOR[count];
                    if (GetPhysicalMonitorsFromHMONITOR(hMon, count, mons))
                    {
                        try
                        {
                            uint minB, curB, maxB;
                            if (GetMonitorBrightness(mons[0].hPhysicalMonitor, out minB, out curB, out maxB) && maxB > minB)
                            {
                                _lastBrightnessBackend = "DDC/CI";
                                _cachedBrightness = (int)Math.Round(((double)(curB - minB) / (maxB - minB)) * 100.0);
                                return _cachedBrightness;
                            }
                        }
                        finally { DestroyPhysicalMonitors(count, mons); }
                    }
                }
            }
            catch { }

            // 3. Software Gamma fallback
            _lastBrightnessBackend = "Gamma";
            _cachedBrightness = LoadConfig().SoftwareBrightnessPct;
            return _cachedBrightness;
        }

        public static void SetBrightnessAsync(int percent)
        {
            int pct = Math.Max(10, Math.Min(100, percent));
            _cachedBrightness = pct;
            _pendingBrightness = pct;
            if (System.Threading.Interlocked.CompareExchange(ref _brightnessWorkerRunning, 1, 0) != 0)
                return;

            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    while (true)
                    {
                        int target = System.Threading.Interlocked.Exchange(ref _pendingBrightness, -1);
                        if (target < 0) break;
                        SetBrightness(target);
                    }
                }
                finally
                {
                    System.Threading.Interlocked.Exchange(ref _brightnessWorkerRunning, 0);
                    if (_pendingBrightness >= 0) SetBrightnessAsync(_pendingBrightness);
                }
            });
        }

        public static string SetBrightness(int percent)
        {
            int pct = Math.Max(10, Math.Min(100, percent));
            _cachedBrightness = pct;

            // 1. Try WMI first
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                using (var results = searcher.Get())
                {
                    bool any = false;
                    foreach (ManagementObject obj in results)
                    {
                        obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)pct });
                        any = true;
                    }
                    if (any)
                    {
                        _lastBrightnessBackend = "WMI";
                        return "Đã chỉnh độ sáng màn hình: " + pct + "% (WMI)";
                    }
                }
            }
            catch { }

            // 2. Try DDC/CI
            try
            {
                IntPtr hMon = MonitorFromWindow(GetDesktopWindow(), MONITOR_DEFAULTTOPRIMARY);
                uint count;
                if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                {
                    var mons = new PHYSICAL_MONITOR[count];
                    if (GetPhysicalMonitorsFromHMONITOR(hMon, count, mons))
                    {
                        try
                        {
                            uint minB, curB, maxB;
                            if (GetMonitorBrightness(mons[0].hPhysicalMonitor, out minB, out curB, out maxB) && maxB > minB)
                            {
                                uint target = minB + (uint)Math.Round((maxB - minB) * (pct / 100.0));
                                if (SetMonitorBrightness(mons[0].hPhysicalMonitor, target))
                                {
                                    _lastBrightnessBackend = "DDC/CI";
                                    return "Đã chỉnh độ sáng màn hình: " + pct + "% (DDC/CI)";
                                }
                            }
                        }
                        finally { DestroyPhysicalMonitors(count, mons); }
                    }
                }
            }
            catch { }

            // 3. Software Gamma Ramp fallback (safe 35..100%)
            int safePct = Math.Max(35, pct);
            var cfg = LoadConfig();
            cfg.SoftwareBrightnessPct = safePct;
            SaveConfig(cfg);
            ApplyGammaRamp(safePct, cfg.NightWarmthLevel);
            _lastBrightnessBackend = "Gamma";
            return "Đã chỉnh độ sáng (Gamma phần mềm): " + safePct + "%";
        }

        // ===== Night Light / Blue-Light Filter =====

        public static string SetNightWarmth(int level)
        {
            int lv = Math.Max(0, Math.Min(3, level));
            var cfg = LoadConfig();
            cfg.NightWarmthLevel = lv;
            SaveConfig(cfg);
            int br = (_lastBrightnessBackend == "Gamma") ? cfg.SoftwareBrightnessPct : 100;
            ApplyGammaRamp(br, lv);
            string[] names = { "Tắt (Màu gốc)", "Nhẹ (5000K)", "Vừa (4200K)", "Ấm (3400K)" };
            return "Lọc ánh sáng xanh: " + names[lv];
        }

        public static void ApplySavedVisualState()
        {
            var cfg = LoadConfig();
            if (cfg.NightWarmthLevel > 0 || (_lastBrightnessBackend == "Gamma" && cfg.SoftwareBrightnessPct < 100))
            {
                int br = (_lastBrightnessBackend == "Gamma") ? cfg.SoftwareBrightnessPct : 100;
                ApplyGammaRamp(br, cfg.NightWarmthLevel);
            }
        }

        private static void ApplyGammaRamp(int brightnessPct, int warmthLevel)
        {
            double br = Math.Max(0.35, Math.Min(1.0, brightnessPct / 100.0));
            double rMul = 1.0, gMul = 1.0, bMul = 1.0;
            if (warmthLevel == 1) { gMul = 0.93; bMul = 0.82; }
            else if (warmthLevel == 2) { gMul = 0.86; bMul = 0.68; }
            else if (warmthLevel == 3) { gMul = 0.78; bMul = 0.52; }

            var ramp = new RAMP
            {
                Red = new ushort[256],
                Green = new ushort[256],
                Blue = new ushort[256]
            };

            for (int i = 0; i < 256; i++)
            {
                double baseVal = i * 256.0 * br;
                ramp.Red[i] = (ushort)Math.Max(0, Math.Min(65535, (int)Math.Round(baseVal * rMul)));
                ramp.Green[i] = (ushort)Math.Max(0, Math.Min(65535, (int)Math.Round(baseVal * gMul)));
                ramp.Blue[i] = (ushort)Math.Max(0, Math.Min(65535, (int)Math.Round(baseVal * bMul)));
            }

            IntPtr hdc = GetDC(IntPtr.Zero);
            if (hdc != IntPtr.Zero)
            {
                try { SetDeviceGammaRamp(hdc, ref ramp); }
                finally { ReleaseDC(IntPtr.Zero, hdc); }
            }
        }

        // ===== Keep Awake (Caffeine) =====

        public static string SetKeepAwake(bool enable)
        {
            _keepAwake = enable;
            if (enable)
                SetThreadExecutionState(ES_CONTINUOUS | ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED);
            else
                SetThreadExecutionState(ES_CONTINUOUS);
            return enable
                ? "Giữ sáng màn hình: BẬT (chống tắt màn hình & ngủ tự động)"
                : "Giữ sáng màn hình: TẮT (theo cấu hình nguồn Windows)";
        }

        // ===== Windows Power Timeouts (Display Off & Sleep) =====

        public static PowerTimeouts GetPowerTimeouts()
        {
            if (_cachedPowerTimeouts != null && (DateTime.UtcNow - _powerTimeoutsAt).TotalSeconds < 30)
                return _cachedPowerTimeouts;
            var pt = new PowerTimeouts { DisplayAcMin = 10, DisplayDcMin = 5, SleepAcMin = 30, SleepDcMin = 15 };
            try
            {
                string dispOut = RunCapture("powercfg.exe", "/query SCHEME_CURRENT SUB_VIDEO VIDEOIDLE");
                int ac, dc;
                if (TryParsePowerCfgSeconds(dispOut, out ac, out dc))
                {
                    pt.DisplayAcMin = ac / 60;
                    pt.DisplayDcMin = dc / 60;
                }
                string sleepOut = RunCapture("powercfg.exe", "/query SCHEME_CURRENT SUB_SLEEP STANDBYIDLE");
                if (TryParsePowerCfgSeconds(sleepOut, out ac, out dc))
                {
                    pt.SleepAcMin = ac / 60;
                    pt.SleepDcMin = dc / 60;
                }
            }
            catch { }
            _cachedPowerTimeouts = pt;
            _powerTimeoutsAt = DateTime.UtcNow;
            return pt;
        }

        public static string SetDisplayTimeoutMinutes(int minutes)
        {
            int m = Math.Max(0, minutes);
            _cachedPowerTimeouts = null;
            RunHidden("powercfg.exe", "/change monitor-timeout-ac " + m);
            RunHidden("powercfg.exe", "/change monitor-timeout-dc " + m);
            return m == 0
                ? "Đã đặt thời gian tắt màn hình: Không bao giờ"
                : ("Đã đặt tự tắt màn hình sau " + m + " phút");
        }

        public static string SetSleepTimeoutMinutes(int minutes)
        {
            int m = Math.Max(0, minutes);
            _cachedPowerTimeouts = null;
            RunHidden("powercfg.exe", "/change standby-timeout-ac " + m);
            RunHidden("powercfg.exe", "/change standby-timeout-dc " + m);
            return m == 0
                ? "Đã đặt tự động ngủ (Sleep): Không bao giờ"
                : ("Đã đặt tự động ngủ sau " + m + " phút");
        }

        // ===== Shutdown Timer =====

        public static string ScheduleShutdownMinutes(int minutes)
        {
            int m = Math.Max(1, minutes);
            int sec = m * 60;
            // Clear any existing timer first so Windows does not return code 1190
            RunHidden("shutdown.exe", "/a");
            RunHidden("shutdown.exe", "/s /t " + sec);
            _shutdownTargetUtc = DateTime.UtcNow.AddSeconds(sec);
            return "Đã hẹn giờ tắt hẳn máy tính sau " + m + " phút!";
        }

        public static string CancelShutdown()
        {
            RunHidden("shutdown.exe", "/a");
            _shutdownTargetUtc = DateTime.MinValue;
            return "Đã hủy lịch hẹn giờ tắt máy tính.";
        }

        public static int GetShutdownRemainingSeconds()
        {
            if (_shutdownTargetUtc == DateTime.MinValue) return 0;
            int rem = (int)Math.Ceiling((_shutdownTargetUtc - DateTime.UtcNow).TotalSeconds);
            if (rem <= 0)
            {
                _shutdownTargetUtc = DateTime.MinValue;
                return 0;
            }
            return rem;
        }

        // ===== Idle & Fullscreen Detection for Animated Screensaver =====

        public static int GetIdleSeconds()
        {
            var lii = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            if (!GetLastInputInfo(ref lii)) return 0;
            uint tick = (uint)Environment.TickCount;
            uint diffMs = tick - lii.dwTime;
            return (int)(diffMs / 1000);
        }

        public static bool IsForegroundFullscreen()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == GetDesktopWindow() || fg == GetShellWindow()) return false;
                RECT wr;
                if (!GetWindowRect(fg, out wr)) return false;
                IntPtr hMon = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (!GetMonitorInfo(hMon, ref mi)) return false;

                int w = wr.Right - wr.Left;
                int h = wr.Bottom - wr.Top;
                int mw = mi.rcMonitor.Right - mi.rcMonitor.Left;
                int mh = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
                return w >= mw - 2 && h >= mh - 2;
            }
            catch { return false; }
        }

        // ===== Extract Frame from Video for Windows Lock Screen =====

        public static string ApplyVideoAsLockAndScreensaver(string videoPath)
        {
            if (string.IsNullOrEmpty(videoPath) || !File.Exists(videoPath))
                return "Không tìm thấy file video.";

            var cfg = LoadConfig();
            cfg.ScreensaverVideoPath = videoPath;
            if (cfg.ScreensaverTimeoutMin <= 0) cfg.ScreensaverTimeoutMin = 5;
            SaveConfig(cfg);

            string frameOut = ExtractFirstFramePng(videoPath);
            if (!string.IsNullOrEmpty(frameOut) && File.Exists(frameOut))
            {
                string lockMsg = SystemService.UpdateLockScreenOnly(frameOut);
                return "Đã đặt Video làm Màn hình chờ động (" + cfg.ScreensaverTimeoutMin + " phút) & trích ảnh khóa Windows! (" + lockMsg + ")";
            }

            return "Đã đặt Video làm Màn hình chờ động (" + cfg.ScreensaverTimeoutMin + " phút)!";
        }

        public static string ExtractFirstFramePng(string videoPath)
        {
            if (!File.Exists(MpvExe) || !File.Exists(videoPath)) return null;
            string outDir = Path.Combine(ConfigDir, "lock_frame_tmp");
            try
            {
                if (Directory.Exists(outDir))
                {
                    foreach (string f in Directory.GetFiles(outDir))
                    {
                        try { File.Delete(f); } catch { }
                    }
                }
                Directory.CreateDirectory(outDir);

                var psi = new ProcessStartInfo
                {
                    FileName = MpvExe,
                    Arguments = "--no-audio --start=1 --frames=1 --vo=image --vo-image-format=png --vo-image-outdir=\"" + outDir + "\" \"" + videoPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(12000);
                }

                string[] pngs = Directory.GetFiles(outDir, "*.png");
                if (pngs.Length > 0) return pngs[0];
            }
            catch { }
            return null;
        }

        // ===== Helpers =====

        private static bool TryParsePowerCfgSeconds(string output, out int acSec, out int dcSec)
        {
            acSec = 0;
            dcSec = 0;
            if (string.IsNullOrEmpty(output)) return false;
            var matches = Regex.Matches(output, @"0x([0-9a-fA-F]{8})");
            if (matches.Count < 2) return false;
            acSec = int.Parse(matches[matches.Count - 2].Groups[1].Value, NumberStyles.HexNumber);
            dcSec = int.Parse(matches[matches.Count - 1].Groups[1].Value, NumberStyles.HexNumber);
            return true;
        }

        private static void RunHidden(string exe, string args)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                if (p != null) p.WaitForExit(4000);
            }
            catch { }
        }

        private static string RunCapture(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return "";
                    string txt = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(4000);
                    return txt;
                }
            }
            catch { return ""; }
        }
    }
}
