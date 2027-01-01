using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace TranHoaOSStudio
{
    internal sealed class MaintenanceConfig
    {
        public bool AutoCleanEnabled { get; set; }
        public int IntervalDays { get; set; }
        public DateTime LastCleanUtc { get; set; }

        public MaintenanceConfig()
        {
            AutoCleanEnabled = true;
            IntervalDays = 7;
            LastCleanUtc = DateTime.MinValue;
        }
    }

    /// <summary>
    /// Handles Windows System Restore Point creation (pre-debloat safety)
    /// and scheduled 7-day automatic Temp / DirectX Shader Cache maintenance.
    /// </summary>
    internal static class MaintenanceService
    {
        private static readonly string ConfigPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TranHoaOSStudio", "maintenance.ini");

        public static MaintenanceConfig LoadConfig()
        {
            var cfg = new MaintenanceConfig();
            try
            {
                if (!File.Exists(ConfigPath)) return cfg;
                foreach (string line in File.ReadAllLines(ConfigPath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    int iv;
                    long ticks;
                    if (k == "AutoCleanEnabled") cfg.AutoCleanEnabled = !v.Equals("false", StringComparison.OrdinalIgnoreCase);
                    else if (k == "IntervalDays" && int.TryParse(v, out iv)) cfg.IntervalDays = Math.Max(1, Math.Min(30, iv));
                    else if (k == "LastCleanUtcTicks" && long.TryParse(v, out ticks)) cfg.LastCleanUtc = new DateTime(ticks, DateTimeKind.Utc);
                }
            }
            catch { }
            return cfg;
        }

        public static void SaveConfig(MaintenanceConfig cfg)
        {
            if (cfg == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                var sb = new StringBuilder();
                sb.AppendLine("AutoCleanEnabled=" + (cfg.AutoCleanEnabled ? "true" : "false"));
                sb.AppendLine("IntervalDays=" + cfg.IntervalDays);
                sb.AppendLine("LastCleanUtcTicks=" + cfg.LastCleanUtc.Ticks);
                File.WriteAllText(ConfigPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        public static string CreateRestorePoint(string description = "TranHoaOS Studio Backup")
        {
            try
            {
                string safeDesc = (description ?? "TranHoaOS Studio Backup").Replace("'", "''");
                string ps =
                    "Write-Host '=== TAO DIEM KHOI PHUC WINDOWS (SYSTEM RESTORE POINT) ===' -ForegroundColor Cyan; " +
                    "Enable-ComputerRestore -Drive 'C:\\' -ErrorAction SilentlyContinue; " +
                    "Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\SystemRestore' -Name 'SystemRestorePointCreationFrequency' -Value 0 -Type DWord -ErrorAction SilentlyContinue; " +
                    "Checkpoint-Computer -Description '" + safeDesc + "' -RestorePointType MODIFY_SETTINGS; " +
                    "Write-Host '[OK] Da tao Diem khoi phuc Windows an toan!' -ForegroundColor Green; " +
                    "Start-Sleep -Seconds 2";
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"",
                    Verb = "runas",
                    UseShellExecute = true
                };
                var p = Process.Start(psi);
                if (p != null) p.WaitForExit(30000);
                return "Đã tạo Điểm khôi phục Windows (System Restore Point)!";
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                return ex.NativeErrorCode == 1223 ? "Đã hủy cấp quyền Admin (UAC)." : ("Lỗi: " + ex.Message);
            }
            catch (Exception ex)
            {
                return "Lỗi tạo điểm khôi phục: " + ex.Message;
            }
        }

        public static string CheckAutoMaintenance()
        {
            try
            {
                var cfg = LoadConfig();
                if (!cfg.AutoCleanEnabled) return null;
                if (cfg.LastCleanUtc != DateTime.MinValue && (DateTime.UtcNow - cfg.LastCleanUtc).TotalDays < cfg.IntervalDays)
                    return null;

                string res = SoftwareManager.DeepCleanSystemJunk();
                cfg.LastCleanUtc = DateTime.UtcNow;
                SaveConfig(cfg);
                return "[Bảo trì định kỳ] " + res;
            }
            catch { return null; }
        }
    }
}
