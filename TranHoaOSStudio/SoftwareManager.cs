using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace TranHoaOSStudio
{
    internal sealed class InstalledAppItem
    {
        public string Name { get; set; }
        public string Version { get; set; }
        public string Publisher { get; set; }
        public string InstallLocation { get; set; }
        public string UninstallString { get; set; }
        public string QuietUninstallString { get; set; }
        public string RegistryPath { get; set; }
        public string Kind { get; set; } // "Win32" or "Store"
        public string AppxFullName { get; set; }
        public double SizeMb { get; set; }
    }

    internal sealed class QuickAppPreset
    {
        public string Name { get; set; }
        public string WingetId { get; set; }
        public string Category { get; set; }
    }

    internal sealed class ServiceControlItem
    {
        public string ServiceName { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string Status { get; set; } // Running / Stopped
        public bool IsDisabled { get; set; }
        public bool RecommendedDisable { get; set; }
    }

    internal static class SoftwareManager
    {
        private static readonly string[] CoreSystemProtectedAppx =
        {
            "Microsoft.WindowsStore", "Microsoft.DesktopAppInstaller", "Microsoft.StorePurchaseApp",
            "Microsoft.SecHealthUI", "Microsoft.Windows.ShellExperienceHost", "Microsoft.Windows.StartMenuExperienceHost",
            "Microsoft.LockApp", "Microsoft.VCLibs", "Microsoft.UI.Xaml", "Microsoft.NET", "Microsoft.WindowsAppRuntime",
            "Microsoft.WindowsTerminal", "Microsoft.WindowsCalculator", "Microsoft.ScreenSketch",
            "Microsoft.WindowsNotepad", "Microsoft.Paint", "Microsoft.Windows.Photos"
        };

        private static readonly Dictionary<string, string> KnownBloatDescriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Clipchamp.Clipchamp",             "Trình sửa video Clipchamp mặc định (nặng nền)" },
            { "Microsoft.BingNews",              "Tin tức Microsoft News (chạy nền + quảng cáo)" },
            { "Microsoft.BingWeather",           "Thời tiết MSN Weather (chạy nền)" },
            { "Microsoft.BingSearch",            "Tích hợp tìm kiếm Bing vào Windows Search" },
            { "Microsoft.Copilot",               "Trợ lý AI Copilot chạy ngầm" },
            { "Microsoft.GetHelp",               "Ứng dụng trợ giúp Get Help của Microsoft" },
            { "Microsoft.Getstarted",            "Mẹo sử dụng Windows Tips (hiện thông báo thừa)" },
            { "Microsoft.MicrosoftOfficeHub",    "Quảng cáo gói Microsoft 365 / Office Hub" },
            { "Microsoft.MicrosoftSolitaireCollection", "Trò chơi xếp bài Solitaire kèm quảng cáo" },
            { "Microsoft.MicrosoftStickyNotes",  "Ghi chú Sticky Notes mặc định" },
            { "Microsoft.OutlookForWindows",     "Trình mail Outlook mới (WebView2 nặng RAM)" },
            { "Microsoft.People",                "Danh bạ Microsoft People ít dùng" },
            { "Microsoft.PowerAutomateDesktop",  "Tự động hóa Power Automate (ngốn RAM nền)" },
            { "Microsoft.Todos",                 "Ứng dụng ghi việc Microsoft To Do" },
            { "Microsoft.WindowsFeedbackHub",    "Thu thập phản hồi & gửi báo cáo về Microsoft" },
            { "Microsoft.WindowsMaps",           "Bản đồ Windows Maps (tải nền MapsBroker)" },
            { "Microsoft.WindowsSoundRecorder",  "Trình ghi âm mặc định" },
            { "Microsoft.YourPhone",             "Liên kết điện thoại Phone Link (chạy nền liên tục)" },
            { "Microsoft.ZuneMusic",             "Trình phát nhạc Media Player / Groove cũ" },
            { "Microsoft.ZuneVideo",             "Phim & TV Microsoft (Films & TV)" },
            { "MicrosoftTeams",                  "Microsoft Teams bản cá nhân tích hợp sẵn" },
            { "MSTeams",                         "Microsoft Teams (tự khởi chạy nền)" },
            { "MicrosoftCorporationII.QuickAssist", "Hỗ trợ từ xa Quick Assist" },
            { "Microsoft.XboxGamingOverlay",     "Xbox Game Bar Overlay (tắt để tăng FPS nếu không dùng)" },
            { "Microsoft.GamingApp",             "Ứng dụng Xbox PC App" }
        };
        private static readonly string[] ProtectedNames =
        {
            "windows", "microsoft", "system32", "nvidia", "intel", "amd", "realtek", "tranhoa"
        };

        public static List<QuickAppPreset> GetEssentialApps()
        {
            return new List<QuickAppPreset>
            {
                new QuickAppPreset { Name = "7-Zip",         WingetId = "7zip.7zip",                  Category = "Tiện ích" },
                new QuickAppPreset { Name = "Everything",    WingetId = "voidtools.Everything",       Category = "Tìm kiếm" },
                new QuickAppPreset { Name = "VLC Media",     WingetId = "VideoLAN.VLC",               Category = "Media" },
                new QuickAppPreset { Name = "Notepad++",     WingetId = "Notepad++.Notepad++",        Category = "Code" },
                new QuickAppPreset { Name = "VS Code",       WingetId = "Microsoft.VisualStudioCode", Category = "Code" },
                new QuickAppPreset { Name = "Git",           WingetId = "Git.Git",                    Category = "Code" },
                new QuickAppPreset { Name = "Discord",       WingetId = "Discord.Discord",            Category = "Gaming" },
                new QuickAppPreset { Name = "OBS Studio",    WingetId = "OBSProject.OBSStudio",       Category = "Media" },
                new QuickAppPreset { Name = "CPU-Z",         WingetId = "CPUID.CPU-Z",                Category = "Phần cứng" },
                new QuickAppPreset { Name = "HWMonitor",     WingetId = "CPUID.HWMonitor",            Category = "Phần cứng" }
            };
        }

        public static List<InstalledAppItem> ScanInstalledWin32Apps()
        {
            var results = new List<InstalledAppItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var roots = new[]
            {
                Tuple.Create(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
                Tuple.Create(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
                Tuple.Create(Registry.CurrentUser,  @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
            };

            foreach (var r in roots)
            {
                try
                {
                    using (var baseKey = r.Item1.OpenSubKey(r.Item2, false))
                    {
                        if (baseKey == null) continue;
                        foreach (string subName in baseKey.GetSubKeyNames())
                        {
                            try
                            {
                                using (var sk = baseKey.OpenSubKey(subName, false))
                                {
                                    if (sk == null) continue;
                                    string display = sk.GetValue("DisplayName") as string;
                                    if (string.IsNullOrWhiteSpace(display)) continue;

                                    object sysComp = sk.GetValue("SystemComponent");
                                    if (sysComp != null && Convert.ToInt32(sysComp) == 1) continue;

                                    string uninst = sk.GetValue("UninstallString") as string;
                                    string quiet = sk.GetValue("QuietUninstallString") as string;
                                    if (string.IsNullOrWhiteSpace(uninst) && string.IsNullOrWhiteSpace(quiet)) continue;

                                    string dedupKey = display.Trim().ToLowerInvariant();
                                    if (!seen.Add(dedupKey)) continue;

                                    double sizeMb = 0;
                                    object estSize = sk.GetValue("EstimatedSize");
                                    if (estSize != null)
                                    {
                                        try { sizeMb = Convert.ToDouble(estSize) / 1024.0; } catch { }
                                    }

                                    results.Add(new InstalledAppItem
                                    {
                                        Name = display.Trim(),
                                        Version = (sk.GetValue("DisplayVersion") as string ?? "").Trim(),
                                        Publisher = (sk.GetValue("Publisher") as string ?? "Không rõ").Trim(),
                                        InstallLocation = (sk.GetValue("InstallLocation") as string ?? "").Trim().Trim('"'),
                                        UninstallString = (uninst ?? "").Trim(),
                                        QuietUninstallString = (quiet ?? "").Trim(),
                                        RegistryPath = r.Item1.Name + "\\" + r.Item2 + "\\" + subName,
                                        Kind = "Win32",
                                        SizeMb = sizeMb
                                    });
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }

            return results.OrderByDescending(x => x.SizeMb).ThenBy(x => x.Name).ToList();
        }

        public static List<InstalledAppItem> ScanStoreAppxApps()
        {
            var list = new List<InstalledAppItem>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"Get-AppxPackage | Where-Object { -not $_.IsFramework -and $_.NonRemovable -eq $false -and $_.SignatureKind -eq 'Store' } | Sort-Object Name | ForEach-Object { $_.Name + '|' + $_.Version + '|' + $_.PackageFullName + '|' + $_.InstallLocation }\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return list;
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(8000);
                    foreach (string line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = line.Split('|');
                        if (parts.Length < 4) continue;
                        list.Add(new InstalledAppItem
                        {
                            Name = parts[0].Trim(),
                            Version = parts[1].Trim(),
                            Publisher = "Microsoft Store",
                            AppxFullName = parts[2].Trim(),
                            InstallLocation = parts[3].Trim(),
                            Kind = "Store",
                            SizeMb = 0
                        });
                    }
                }
            }
            catch { }
            return list;
        }

        public static List<InstalledAppItem> ScanSystemBloatApps()
        {
            var list = new List<InstalledAppItem>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"Get-AppxPackage | Where-Object { -not $_.IsFramework -and -not $_.IsResourcePackage -and $_.NonRemovable -eq $false } | Sort-Object Name | ForEach-Object { $_.Name + '|' + $_.Version + '|' + $_.PackageFullName + '|' + $_.InstallLocation }\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return list;
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(10000);
                    foreach (string line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = line.Split('|');
                        if (parts.Length < 4) continue;
                        string pkgName = parts[0].Trim();

                        // Protect core Windows components so OS/Store/Terminal can NEVER break
                        if (CoreSystemProtectedAppx.Any(prot => pkgName.StartsWith(prot, StringComparison.OrdinalIgnoreCase)))
                            continue;
                        if (pkgName.IndexOf("DirectX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            pkgName.IndexOf("Codec", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            pkgName.IndexOf("Extension", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            pkgName.IndexOf("TranslucentTB", StringComparison.OrdinalIgnoreCase) >= 0)
                            continue;

                        string desc;
                        if (!KnownBloatDescriptions.TryGetValue(pkgName, out desc))
                            desc = "Ứng dụng tích hợp Windows (có thể gỡ an toàn)";

                        list.Add(new InstalledAppItem
                        {
                            Name = pkgName,
                            Version = parts[1].Trim(),
                            Publisher = desc,
                            AppxFullName = parts[2].Trim(),
                            InstallLocation = parts[3].Trim(),
                            Kind = "SystemAppx",
                            SizeMb = 0
                        });
                    }
                }
            }
            catch { }
            // Put known bloatware at the top
            return list.OrderByDescending(x => KnownBloatDescriptions.ContainsKey(x.Name)).ThenBy(x => x.Name).ToList();
        }

        public static string RemoveSystemAppxPermanently(InstalledAppItem app)
        {
            if (app == null || string.IsNullOrEmpty(app.AppxFullName)) return "Không tìm thấy gói ứng dụng.";
            try
            {
                string full = app.AppxFullName.Replace("'", "''");
                string shortName = app.Name.Replace("'", "''");
                string ps =
                    "Remove-AppxPackage -Package '" + full + "' -ErrorAction SilentlyContinue; " +
                    "Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -eq '" + shortName + "' } | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue";
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"",
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                var p = Process.Start(psi);
                if (p != null) p.WaitForExit(20000);
                return "Đã gỡ tận gốc ứng dụng hệ thống: " + app.Name;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                return ex.NativeErrorCode == 1223 ? "Đã hủy quyền Admin (UAC)." : ("Lỗi gỡ: " + ex.Message);
            }
            catch (Exception ex) { return "Lỗi gỡ ứng dụng hệ thống: " + ex.Message; }
        }

        public static string RemoveAllSafeSystemBloatBatch(List<InstalledAppItem> systemApps)
        {
            if (systemApps == null || systemApps.Count == 0) return "Không phát hiện bloatware hệ thống nào!";
            var targets = systemApps.Where(a =>
                KnownBloatDescriptions.ContainsKey(a.Name) &&
                !a.Name.Equals("Microsoft.YourPhone", StringComparison.OrdinalIgnoreCase) &&
                !a.Name.Equals("Microsoft.XboxGamingOverlay", StringComparison.OrdinalIgnoreCase)).ToList();

            if (targets.Count == 0) return "Máy đã sạch hoàn toàn các ứng dụng hệ thống thừa!";

            var sb = new StringBuilder();
            foreach (var t in targets)
            {
                string full = t.AppxFullName.Replace("'", "''");
                string sn = t.Name.Replace("'", "''");
                sb.Append("Remove-AppxPackage -Package '").Append(full).Append("' -ErrorAction SilentlyContinue; ");
                sb.Append("Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -eq '").Append(sn).Append("' } | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue; ");
            }
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + sb.ToString() + "\"",
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                var p = Process.Start(psi);
                if (p != null) p.WaitForExit(45000);
                return "Đã gỡ sạch vĩnh viễn " + targets.Count + " ứng dụng hệ thống thừa!";
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                return ex.NativeErrorCode == 1223 ? "Đã hủy quyền Admin (UAC)." : ("Lỗi: " + ex.Message);
            }
            catch (Exception ex) { return "Lỗi gỡ hàng loạt: " + ex.Message; }
        }

        public static List<ServiceControlItem> ScanBackgroundServices()
        {
            var defs = new[]
            {
                Tuple.Create("DiagTrack",      "Connected User Experiences (Telemetry)", "Thu thập dữ liệu chẩn đoán gửi về Microsoft (khuyên tắt)", true),
                Tuple.Create("dmwappushservice","WAP Push Telemetry Routing",            "Dịch vụ đẩy telemetry nền của Windows (khuyên tắt)", true),
                Tuple.Create("SysMain",        "SysMain (Superfetch)",                   "Tải trước ứng dụng vào RAM — trên ổ SSD NVMe nên tắt để giảm ghi ổ & RAM", true),
                Tuple.Create("WerSvc",         "Windows Error Reporting",                "Tự ghi & gửi báo cáo crash về Microsoft (khuyên tắt)", true),
                Tuple.Create("MapsBroker",     "Downloaded Maps Manager",                "Tải bản đồ nền cho Windows Maps (khuyên tắt)", true),
                Tuple.Create("Fax",            "Windows Fax Service",                    "Dịch vụ gửi Fax lỗi thời (khuyên tắt)", true),
                Tuple.Create("RemoteRegistry", "Remote Registry",                        "Cho phép sửa Registry từ xa (tắt để tăng bảo mật)", true),
                Tuple.Create("RetailDemo",     "Retail Demo Service",                    "Chế độ trưng bày cửa hàng (khuyên tắt)", true),
                Tuple.Create("WSearch",        "Windows Search Indexing",                "Lập chỉ mục tìm kiếm file nền (tắt nếu dùng Everything Search)", false),
                Tuple.Create("Spooler",        "Print Spooler (Máy in)",                 "Dịch vụ in ấn nền (tắt nếu máy không dùng máy in)", false)
            };

            var list = new List<ServiceControlItem>();
            foreach (var d in defs)
            {
                string status = "Stopped";
                bool isDisabled = false;
                try
                {
                    using (var rk = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + d.Item1, false))
                    {
                        if (rk == null) continue;
                        object st = rk.GetValue("Start");
                        if (st != null && Convert.ToInt32(st) == 4) isDisabled = true;
                    }
                    var sc = new System.ServiceProcess.ServiceController(d.Item1);
                    status = sc.Status.ToString();
                    sc.Dispose();
                }
                catch { continue; }

                list.Add(new ServiceControlItem
                {
                    ServiceName = d.Item1,
                    DisplayName = d.Item2,
                    Description = d.Item3,
                    Status = status,
                    IsDisabled = isDisabled,
                    RecommendedDisable = d.Item4
                });
            }
            return list;
        }

        public static string SetServiceDisabled(string serviceName, bool disable)
        {
            try
            {
                string safe = (serviceName ?? "").Replace("'", "''");
                string ps = disable
                    ? ("Stop-Service -Name '" + safe + "' -Force -ErrorAction SilentlyContinue; Set-Service -Name '" + safe + "' -StartupType Disabled")
                    : ("Set-Service -Name '" + safe + "' -StartupType Manual; Start-Service -Name '" + safe + "' -ErrorAction SilentlyContinue");
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"",
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                var p = Process.Start(psi);
                if (p != null) p.WaitForExit(12000);
                return "Dịch vụ " + serviceName + (disable ? ": Đã TẮT (Disabled)" : ": Đã BẬT lại");
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                return ex.NativeErrorCode == 1223 ? "Đã hủy quyền Admin (UAC)." : ("Lỗi: " + ex.Message);
            }
            catch (Exception ex) { return "Lỗi dịch vụ: " + ex.Message; }
        }

        public static string UninstallApp(InstalledAppItem app)
        {
            if (app == null) return "Chưa chọn phần mềm.";
            try
            {
                if (app.Kind == "Store" && !string.IsNullOrEmpty(app.AppxFullName))
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"Remove-AppxPackage -Package '" + app.AppxFullName.Replace("'", "''") + "'\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (var p = Process.Start(psi))
                        if (p != null) p.WaitForExit(20000);
                    return "Đã gỡ ứng dụng Store: " + app.Name;
                }

                string cmd = !string.IsNullOrEmpty(app.UninstallString) ? app.UninstallString : app.QuietUninstallString;
                if (string.IsNullOrEmpty(cmd)) return "Phần mềm không có trình gỡ cài đặt.";

                string exe, args;
                SplitCommandLine(cmd, out exe, out args);

                var startInfo = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = args,
                    UseShellExecute = true
                };
                Process.Start(startInfo);
                return "Đã mở trình gỡ cài đặt: " + app.Name;
            }
            catch (Exception ex)
            {
                return "Lỗi gỡ phần mềm: " + ex.Message;
            }
        }

        public static string DeepCleanLeftovers(InstalledAppItem app)
        {
            if (app == null || string.IsNullOrWhiteSpace(app.Name)) return "Chưa chọn phần mềm.";
            string token = app.Name.Split(' ')[0].Trim();
            if (token.Length < 4 || ProtectedNames.Any(p => token.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0))
                return "Tên quá ngắn hoặc thuộc thành phần hệ thống — bỏ qua để đảm bảo an toàn.";

            int removedDirs = 0;
            long freedBytes = 0;
            var targets = new List<string>();

            if (!string.IsNullOrEmpty(app.InstallLocation) && Directory.Exists(app.InstallLocation))
            {
                string low = app.InstallLocation.ToLowerInvariant();
                if (!low.Contains("\\windows\\") && !low.EndsWith("program files") && !low.EndsWith("program files (x86)"))
                    targets.Add(app.InstallLocation);
            }

            string[] userRoots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            };
            foreach (string root in userRoots)
            {
                try
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string d in Directory.GetDirectories(root))
                    {
                        string dn = Path.GetFileName(d);
                        if (dn.Equals(app.Name, StringComparison.OrdinalIgnoreCase) ||
                            dn.Equals(token, StringComparison.OrdinalIgnoreCase))
                        {
                            targets.Add(d);
                        }
                    }
                }
                catch { }
            }

            foreach (string dir in targets.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    long sz = GetDirSizeSafe(dir);
                    Directory.Delete(dir, true);
                    removedDirs++;
                    freedBytes += sz;
                }
                catch { }
            }

            if (removedDirs == 0)
                return "Không phát hiện thư mục rác còn sót (hoặc phần mềm đang chạy).";
            return string.Format("Đã dọn sạch {0} thư mục rác ({1:F1} MB) của {2}!", removedDirs, freedBytes / 1048576.0, app.Name);
        }

        public static string RunWingetUpgradeAll()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoExit -NoProfile -Command \"Write-Host '=== DANG CAP NHAT TAT CA PHAN MEM (WINGET) ===' -ForegroundColor Cyan; winget upgrade --all --accept-source-agreements --accept-package-agreements\"",
                    UseShellExecute = true
                });
                return "Đang mở tiến trình cập nhật toàn bộ phần mềm qua Winget...";
            }
            catch (Exception ex) { return "Lỗi chạy Winget: " + ex.Message; }
        }

        public static string InstallWithWinget(string wingetId, string displayName)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoExit -NoProfile -Command \"Write-Host '=== CAI DAT NHANH: " + displayName + " ===' -ForegroundColor Green; winget install --id " + wingetId + " -e --accept-source-agreements --accept-package-agreements\"",
                    UseShellExecute = true
                });
                return "Đang tải & cài đặt " + displayName + " qua Winget...";
            }
            catch (Exception ex) { return "Lỗi Winget: " + ex.Message; }
        }

        public static string DeepCleanSystemJunk()
        {
            long freed = 0;
            int filesRemoved = 0;
            string[] junkDirs =
            {
                Path.GetTempPath(),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\INetCache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"D3DSCache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"CrashDumps")
            };

            foreach (string dir in junkDirs)
            {
                if (!Directory.Exists(dir)) continue;
                try
                {
                    foreach (string f in Directory.GetFiles(dir))
                    {
                        try
                        {
                            long len = new FileInfo(f).Length;
                            File.Delete(f);
                            freed += len;
                            filesRemoved++;
                        }
                        catch { }
                    }
                    foreach (string sub in Directory.GetDirectories(dir))
                    {
                        try
                        {
                            long sz = GetDirSizeSafe(sub);
                            Directory.Delete(sub, true);
                            freed += sz;
                            filesRemoved++;
                        }
                        catch { }
                    }
                }
                catch { }
            }

            return string.Format("Đã dọn sạch {0} mục rác/cache ({1:F1} MB giải phóng)!", filesRemoved, freed / 1048576.0);
        }

        private static void SplitCommandLine(string cmd, out string exe, out string args)
        {
            cmd = (cmd ?? "").Trim();
            if (cmd.StartsWith("\""))
            {
                int end = cmd.IndexOf('"', 1);
                if (end > 1)
                {
                    exe = cmd.Substring(1, end - 1);
                    args = cmd.Substring(end + 1).Trim();
                    return;
                }
            }
            int sp = cmd.IndexOf(' ');
            if (sp > 0)
            {
                exe = cmd.Substring(0, sp);
                args = cmd.Substring(sp + 1).Trim();
            }
            else
            {
                exe = cmd;
                args = "";
            }
        }

        private static long GetDirSizeSafe(string dir)
        {
            long sum = 0;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try { sum += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
            return sum;
        }
    }
}
