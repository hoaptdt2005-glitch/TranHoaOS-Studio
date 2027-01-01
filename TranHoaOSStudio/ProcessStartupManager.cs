using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TranHoaOSStudio
{
    internal sealed class ProcessGroupInfo
    {
        public string Name { get; set; }
        public int Count { get; set; }
        public double RamMb { get; set; }
        public bool IsProtected { get; set; }
    }

    internal sealed class StartupEntryInfo
    {
        public string Name { get; set; }
        public string Command { get; set; }
        public string Scope { get; set; } // "HKCU" or "HKLM"
        public bool IsEnabled { get; set; }
    }

    internal sealed class NetworkSpeedSample
    {
        public double DownKBps { get; set; }
        public double UpKBps { get; set; }

        public string FormatCompact()
        {
            return string.Format("↓ {0}  ↑ {1}", FormatRate(DownKBps), FormatRate(UpKBps));
        }

        private static string FormatRate(double kbps)
        {
            if (kbps >= 1024.0) return string.Format("{0:F1} MB/s", kbps / 1024.0);
            return string.Format("{0:F0} KB/s", kbps);
        }
    }

    /// <summary>
    /// Live Process RAM Analyzer, Safe Process Trimmer/Killer, Startup Apps Controller,
    /// and Real-Time Network Bandwidth Monitor.
    /// </summary>
    internal static class ProcessStartupManager
    {
        [DllImport("psapi.dll")]
        private static extern bool EmptyWorkingSet(IntPtr hwProc);

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        private static readonly HashSet<string> ProtectedProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Idle", "Registry", "smss", "csrss", "wininit", "services", "lsass",
            "svchost", "dwm", "explorer", "winlogon", "fontdrvhost", "MsMpEng", "NisSrv",
            "SecurityHealthService", "TranHoaOSStudio", "Memory Compression", "SearchHost",
            "StartMenuExperienceHost", "ShellExperienceHost", "TextInputHost", "ctfmon"
        };

        private static long _prevRx, _prevTx;
        private static DateTime _prevNetTime = DateTime.MinValue;

        public static List<ProcessGroupInfo> GetTopRamProcessGroups(int limit = 12)
        {
            var map = new Dictionary<string, ProcessGroupInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    string name = p.ProcessName;
                    double mb = p.WorkingSet64 / (1024.0 * 1024.0);
                    ProcessGroupInfo info;
                    if (!map.TryGetValue(name, out info))
                    {
                        info = new ProcessGroupInfo
                        {
                            Name = name,
                            Count = 0,
                            RamMb = 0,
                            IsProtected = ProtectedProcesses.Contains(name)
                        };
                        map[name] = info;
                    }
                    info.Count++;
                    info.RamMb += mb;
                }
                catch { }
                finally { p.Dispose(); }
            }

            return map.Values
                .OrderByDescending(x => x.RamMb)
                .Take(limit)
                .ToList();
        }

        public static string TrimProcessGroup(string processName)
        {
            int count = 0;
            long before = 0, after = 0;
            foreach (var p in Process.GetProcessesByName(processName))
            {
                try
                {
                    before += p.WorkingSet64;
                    if (EmptyWorkingSet(p.Handle)) count++;
                    p.Refresh();
                    after += p.WorkingSet64;
                }
                catch { }
                finally { p.Dispose(); }
            }
            double saved = Math.Max(0, (before - after) / (1024.0 * 1024.0));
            return string.Format("Đã nén RAM {0} ({1} tiến trình) • Tiết kiệm ~{2:F0} MB", processName, count, saved);
        }

        public static string KillProcessGroupSafely(string processName)
        {
            if (ProtectedProcesses.Contains(processName))
                return "Không thể tắt tiến trình hệ thống quan trọng: " + processName;

            int killed = 0;
            foreach (var p in Process.GetProcessesByName(processName))
            {
                try { p.Kill(); killed++; } catch { } finally { p.Dispose(); }
            }
            return killed > 0
                ? string.Format("Đã dừng {0} ({1} tiến trình).", processName, killed)
                : ("Không dừng được " + processName + " (có thể cần quyền Admin).");
        }

        public static List<StartupEntryInfo> GetStartupEntries()
        {
            var list = new List<StartupEntryInfo>();
            ReadRunKey(Registry.CurrentUser, "HKCU", list);
            ReadRunKey(Registry.LocalMachine, "HKLM", list);
            return list.OrderBy(x => x.Scope).ThenBy(x => x.Name).ToList();
        }

        private static void ReadRunKey(RegistryKey hive, string scope, List<StartupEntryInfo> target)
        {
            try
            {
                using (var run = hive.OpenSubKey(RunKey, false))
                {
                    if (run == null) return;
                    using (var approved = hive.OpenSubKey(ApprovedKey, false))
                    {
                        foreach (string name in run.GetValueNames())
                        {
                            string cmd = Convert.ToString(run.GetValue(name)) ?? "";
                            bool enabled = true;
                            if (approved != null)
                            {
                                var bytes = approved.GetValue(name) as byte[];
                                if (bytes != null && bytes.Length > 0 && (bytes[0] & 0x01) == 0x01)
                                    enabled = false;
                            }
                            target.Add(new StartupEntryInfo
                            {
                                Name = name,
                                Command = cmd,
                                Scope = scope,
                                IsEnabled = enabled
                            });
                        }
                    }
                }
            }
            catch { }
        }

        public static string SetHkcuStartupEnabled(string name, bool enable)
        {
            try
            {
                using (var approved = Registry.CurrentUser.CreateSubKey(ApprovedKey))
                {
                    if (approved == null) return "Không truy cập được StartupApproved.";
                    byte[] val = enable
                        ? new byte[] { 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }
                        : new byte[] { 0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
                    approved.SetValue(name, val, RegistryValueKind.Binary);
                    return "Startup " + name + (enable ? ": BẬT" : ": TẮT");
                }
            }
            catch (Exception ex) { return "Lỗi Startup: " + ex.Message; }
        }

        public static string SetHklmStartupEnabled(string name, bool enable)
        {
            try
            {
                string bytesExpr = enable ? "2,0,0,0,0,0,0,0,0,0,0,0" : "3,0,0,0,0,0,0,0,0,0,0,0";
                string safeName = (name ?? "").Replace("'", "''");
                string ps =
                    "$p='HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run'; " +
                    "if(-not(Test-Path $p)){New-Item -Path $p -Force|Out-Null}; " +
                    "Set-ItemProperty -Path $p -Name '" + safeName + "' -Value ([byte[]](" + bytesExpr + ")) -Type Binary";
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"",
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                var proc = Process.Start(psi);
                if (proc != null) proc.WaitForExit(10000);
                return "Startup hệ thống " + name + (enable ? ": BẬT" : ": TẮT");
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                return ex.NativeErrorCode == 1223 ? "Đã hủy cấp quyền Admin (UAC)." : ("Lỗi: " + ex.Message);
            }
            catch (Exception ex) { return "Lỗi Startup HKLM: " + ex.Message; }
        }

        public static NetworkSpeedSample SampleNetworkSpeed()
        {
            long rx = 0, tx = 0;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                        continue;
                    var stats = ni.GetIPv4Statistics();
                    rx += stats.BytesReceived;
                    tx += stats.BytesSent;
                }
            }
            catch { }

            DateTime now = DateTime.UtcNow;
            var sample = new NetworkSpeedSample();
            if (_prevNetTime != DateTime.MinValue)
            {
                double sec = (now - _prevNetTime).TotalSeconds;
                if (sec > 0.2)
                {
                    sample.DownKBps = Math.Max(0, (rx - _prevRx) / 1024.0 / sec);
                    sample.UpKBps = Math.Max(0, (tx - _prevTx) / 1024.0 / sec);
                }
            }
            _prevRx = rx;
            _prevTx = tx;
            _prevNetTime = now;
            return sample;
        }
    }
}
