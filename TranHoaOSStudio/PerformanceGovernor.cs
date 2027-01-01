using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace TranHoaOSStudio
{
    internal sealed class GovernorStats
    {
        public bool Enabled { get; set; }
        public bool ProBalanceEnabled { get; set; }
        public bool ForegroundBoostEnabled { get; set; }
        public bool AutoRamReliefEnabled { get; set; }
        public int RestrainedCount { get; set; }
        public int TotalRestraints { get; set; }
        public int TotalRamTrims { get; set; }
        public string LastAction { get; set; }
        public string BoostedApp { get; set; }
    }

    /// <summary>
    /// Real-time OS Performance Governor implementing 3 proven algorithms:
    /// 1) ProBalance: Detects background CPU hogs (>22% total CPU) and applies BelowNormal + Win11 EcoQoS throttling.
    /// 2) Foreground Priority Boost: Smoothly elevates active foreground app to AboveNormal and restores previous app.
    /// 3) Adaptive RAM Pressure Relief: Hysteresis-guarded working-set trim when physical memory load >= 78%.
    /// </summary>
    internal static class PerformanceGovernor
    {
        private static readonly string ConfigPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TranHoaOSStudio", "governor.ini");

        private static readonly string AppRulesPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TranHoaOSStudio", "app_rules.ini");

        private static readonly Dictionary<string, string> _appRules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> ProtectedProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Idle", "Registry", "smss", "csrss", "wininit", "services", "lsass",
            "svchost", "dwm", "explorer", "audiodg", "MsMpEng", "NisSrv", "SecurityHealthService",
            "TranHoaOSStudio", "LiteWall", "mpv", "TranslucentTB", "vgc", "vgtray", "BEService", "EasyAntiCheat"
        };

        private static bool _enabled = true;
        private static bool _proBalance = true;
        private static bool _fgBoost = true;
        private static bool _autoRamRelief = true;

        private static int _lastBoostedPid = -1;
        private static string _lastBoostedName = "";
        private static readonly Dictionary<int, TimeSpan> _prevCpuTimes = new Dictionary<int, TimeSpan>();
        private static readonly HashSet<int> _restrainedPids = new HashSet<int>();
        private static DateTime _lastSampleUtc = DateTime.MinValue;
        private static DateTime _lastRamTrimUtc = DateTime.MinValue;
        private static int _totalRestraints;
        private static int _totalRamTrims;
        private static string _lastAction = "Đang theo dõi ổn định";

        // ===== Win32 P/Invoke =====

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetProcessInformation(IntPtr hProcess, int processInformationClass, ref PROCESS_POWER_THROTTLING_STATE processInformation, uint processInformationSize);

        [DllImport("psapi.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_POWER_THROTTLING_STATE
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }

        private const uint PROCESS_SET_INFORMATION = 0x0200;
        private const uint PROCESS_SET_QUOTA = 0x0100;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const int ProcessPowerThrottling = 4;
        private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;

        static PerformanceGovernor()
        {
            LoadConfig();
            LoadAppRules();
        }

        public static Dictionary<string, string> GetAppRules()
        {
            lock (_appRules) { return new Dictionary<string, string>(_appRules, StringComparer.OrdinalIgnoreCase); }
        }

        public static void SetAppRule(string procName, string mode)
        {
            if (string.IsNullOrWhiteSpace(procName)) return;
            string clean = Path.GetFileNameWithoutExtension(procName.Trim());
            if (string.IsNullOrWhiteSpace(clean)) return;
            lock (_appRules) { _appRules[clean] = mode; }
            SaveAppRules();
        }

        public static void RemoveAppRule(string procName)
        {
            if (string.IsNullOrWhiteSpace(procName)) return;
            lock (_appRules) { _appRules.Remove(procName.Trim()); }
            SaveAppRules();
        }

        private static void LoadAppRules()
        {
            try
            {
                if (!File.Exists(AppRulesPath)) return;
                lock (_appRules)
                {
                    _appRules.Clear();
                    foreach (string line in File.ReadAllLines(AppRulesPath, Encoding.UTF8))
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim();
                        if (!string.IsNullOrEmpty(k) && !string.IsNullOrEmpty(v))
                            _appRules[k] = v;
                    }
                }
            }
            catch { }
        }

        private static void SaveAppRules()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AppRulesPath));
                var sb = new StringBuilder();
                lock (_appRules)
                {
                    foreach (var kv in _appRules)
                        sb.AppendLine(kv.Key + "=" + kv.Value);
                }
                File.WriteAllText(AppRulesPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        public static void LoadConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath)) return;
                foreach (string line in File.ReadAllLines(ConfigPath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    bool b = !v.Equals("false", StringComparison.OrdinalIgnoreCase);
                    if (k == "Enabled") _enabled = b;
                    else if (k == "ProBalance") _proBalance = b;
                    else if (k == "ForegroundBoost") _fgBoost = b;
                    else if (k == "AutoRamRelief") _autoRamRelief = b;
                }
            }
            catch { }
        }

        private static void SaveConfig()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                var sb = new StringBuilder();
                sb.AppendLine("Enabled=" + (_enabled ? "true" : "false"));
                sb.AppendLine("ProBalance=" + (_proBalance ? "true" : "false"));
                sb.AppendLine("ForegroundBoost=" + (_fgBoost ? "true" : "false"));
                sb.AppendLine("AutoRamRelief=" + (_autoRamRelief ? "true" : "false"));
                File.WriteAllText(ConfigPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        public static void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            if (!enabled) RestoreAllManagedProcesses();
            else _lastAction = "Đã bật Điều phối Hiệu năng Tự động";
            SaveConfig();
        }

        public static void SetOptions(bool proBalance, bool fgBoost, bool autoRamRelief)
        {
            _proBalance = proBalance;
            _fgBoost = fgBoost;
            _autoRamRelief = autoRamRelief;
            if (!_proBalance) RestoreRestrained();
            if (!_fgBoost) RestoreForeground();
            SaveConfig();
        }

        public static GovernorStats GetStats()
        {
            return new GovernorStats
            {
                Enabled = _enabled,
                ProBalanceEnabled = _proBalance,
                ForegroundBoostEnabled = _fgBoost,
                AutoRamReliefEnabled = _autoRamRelief,
                RestrainedCount = _restrainedPids.Count,
                TotalRestraints = _totalRestraints,
                TotalRamTrims = _totalRamTrims,
                LastAction = _lastAction,
                BoostedApp = _lastBoostedName
            };
        }

        /// <summary>
        /// Periodic lightweight tick (safe to call every 3-6 seconds from background timer).
        /// </summary>
        public static void Tick()
        {
            if (!_enabled) return;

            int fgPid = GetForegroundPid();
            if (_fgBoost && fgPid > 4)
            {
                ApplyForegroundBoost(fgPid);
            }

            if (_proBalance)
            {
                RunProBalancePass(fgPid);
            }

            if (_autoRamRelief)
            {
                RunAdaptiveRamRelief(fgPid);
            }
        }

        private static int GetForegroundPid()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return -1;
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                return (int)pid;
            }
            catch { return -1; }
        }

        private static void ApplyForegroundBoost(int fgPid)
        {
            if (fgPid == _lastBoostedPid) return;
            RestoreForeground();

            try
            {
                using (var p = Process.GetProcessById(fgPid))
                {
                    if (ProtectedProcesses.Contains(p.ProcessName)) return;
                    if (_restrainedPids.Remove(fgPid))
                        SetEcoQoS(fgPid, false);
                    if (p.PriorityClass == ProcessPriorityClass.Normal || p.PriorityClass == ProcessPriorityClass.BelowNormal)
                    {
                        p.PriorityClass = ProcessPriorityClass.AboveNormal;
                        _lastBoostedPid = fgPid;
                        _lastBoostedName = p.ProcessName;
                    }
                }
            }
            catch { }
        }

        private static void RunProBalancePass(int fgPid)
        {
            DateTime now = DateTime.UtcNow;
            double elapsedMs = (_lastSampleUtc == DateTime.MinValue) ? 0 : (now - _lastSampleUtc).TotalMilliseconds;
            _lastSampleUtc = now;

            int cpuCount = Math.Max(1, Environment.ProcessorCount);
            var activePids = new HashSet<int>();

            Process[] procs;
            try { procs = Process.GetProcesses(); } catch { return; }

            try
            {
                foreach (var p in procs)
                {
                    try
                    {
                        int pid = p.Id;
                        if (pid <= 4) continue;
                        activePids.Add(pid);
                        string name = p.ProcessName;
                        if (ProtectedProcesses.Contains(name)) continue;

                        // Enforce user Per-App Priority Rule first (High / Normal / EcoQoS)
                        string ruleMode = null;
                        lock (_appRules) { _appRules.TryGetValue(name, out ruleMode); }
                        if (!string.IsNullOrEmpty(ruleMode))
                        {
                            if (ruleMode.Equals("High", StringComparison.OrdinalIgnoreCase))
                            {
                                SetEcoQoS(pid, false);
                                if (p.PriorityClass != ProcessPriorityClass.High)
                                    p.PriorityClass = ProcessPriorityClass.High;
                            }
                            else if (ruleMode.Equals("EcoQoS", StringComparison.OrdinalIgnoreCase))
                            {
                                if (p.PriorityClass != ProcessPriorityClass.BelowNormal)
                                    p.PriorityClass = ProcessPriorityClass.BelowNormal;
                                SetEcoQoS(pid, true);
                            }
                            else
                            {
                                SetEcoQoS(pid, false);
                                if (p.PriorityClass != ProcessPriorityClass.Normal)
                                    p.PriorityClass = ProcessPriorityClass.Normal;
                            }
                            continue;
                        }

                        TimeSpan cpuNow = p.TotalProcessorTime;
                        TimeSpan prev;
                        if (elapsedMs >= 1500 && _prevCpuTimes.TryGetValue(pid, out prev))
                        {
                            double cpuPct = ((cpuNow - prev).TotalMilliseconds / (elapsedMs * cpuCount)) * 100.0;
                            if (pid != fgPid && cpuPct >= 22.0)
                            {
                                if (!_restrainedPids.Contains(pid))
                                {
                                    if (p.PriorityClass == ProcessPriorityClass.Normal)
                                        p.PriorityClass = ProcessPriorityClass.BelowNormal;
                                    SetEcoQoS(pid, true);
                                    _restrainedPids.Add(pid);
                                    _totalRestraints++;
                                    _lastAction = "ProBalance: kìm nền " + name + " (" + Math.Round(cpuPct, 0) + "% CPU)";
                                }
                            }
                            else if (_restrainedPids.Contains(pid) && (pid == fgPid || cpuPct < 6.0))
                            {
                                SetEcoQoS(pid, false);
                                if (p.PriorityClass == ProcessPriorityClass.BelowNormal)
                                    p.PriorityClass = ProcessPriorityClass.Normal;
                                _restrainedPids.Remove(pid);
                            }
                        }
                        _prevCpuTimes[pid] = cpuNow;
                    }
                    catch { }
                    finally { try { p.Dispose(); } catch { } }
                }

                // Prune exited PIDs from maps
                var dead = new List<int>();
                foreach (int k in _prevCpuTimes.Keys) if (!activePids.Contains(k)) dead.Add(k);
                foreach (int d in dead) { _prevCpuTimes.Remove(d); _restrainedPids.Remove(d); }
            }
            catch { }
        }

        private static void RunAdaptiveRamRelief(int fgPid)
        {
            if ((DateTime.UtcNow - _lastRamTrimUtc).TotalSeconds < 60) return;

            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            if (!GlobalMemoryStatusEx(ref mem) || mem.dwMemoryLoad < 78) return;

            _lastRamTrimUtc = DateTime.UtcNow;
            int trimmed = 0;
            Process[] procs;
            try { procs = Process.GetProcesses(); } catch { return; }

            foreach (var p in procs)
            {
                try
                {
                    if (p.Id <= 4 || p.Id == fgPid) continue;
                    if (ProtectedProcesses.Contains(p.ProcessName)) continue;
                    if (p.WorkingSet64 < 60L * 1024L * 1024L) continue;

                    IntPtr h = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION, false, p.Id);
                    if (h != IntPtr.Zero)
                    {
                        try { if (EmptyWorkingSet(h)) trimmed++; }
                        finally { CloseHandle(h); }
                    }
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }

            if (trimmed > 0)
            {
                _totalRamTrims++;
                _lastAction = "Tự giải phóng RAM (" + mem.dwMemoryLoad + "% → nén " + trimmed + " app nền)";
            }
        }

        private static void SetEcoQoS(int pid, bool enable)
        {
            IntPtr h = OpenProcess(PROCESS_SET_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return;
            try
            {
                var state = new PROCESS_POWER_THROTTLING_STATE
                {
                    Version = 1,
                    ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                    StateMask = enable ? PROCESS_POWER_THROTTLING_EXECUTION_SPEED : 0
                };
                SetProcessInformation(h, ProcessPowerThrottling, ref state, (uint)Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE)));
            }
            catch { }
            finally { CloseHandle(h); }
        }

        private static void RestoreForeground()
        {
            if (_lastBoostedPid <= 4) return;
            try
            {
                using (var p = Process.GetProcessById(_lastBoostedPid))
                {
                    if (p.PriorityClass == ProcessPriorityClass.AboveNormal)
                        p.PriorityClass = ProcessPriorityClass.Normal;
                }
            }
            catch { }
            _lastBoostedPid = -1;
            _lastBoostedName = "";
        }

        private static void RestoreRestrained()
        {
            foreach (int pid in _restrainedPids)
            {
                try
                {
                    SetEcoQoS(pid, false);
                    using (var p = Process.GetProcessById(pid))
                    {
                        if (p.PriorityClass == ProcessPriorityClass.BelowNormal)
                            p.PriorityClass = ProcessPriorityClass.Normal;
                    }
                }
                catch { }
            }
            _restrainedPids.Clear();
        }

        public static void RestoreAllManagedProcesses()
        {
            RestoreForeground();
            RestoreRestrained();
        }
    }
}
