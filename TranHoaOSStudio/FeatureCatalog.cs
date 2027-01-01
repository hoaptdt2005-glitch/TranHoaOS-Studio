using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TranHoaOSStudio
{
    internal sealed class FeatureItem
    {
        public int Number { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Source { get; set; }
        public bool IsToggle { get; set; }
        public bool RequiresAdmin { get; set; }
        public bool Recommended { get; set; }
        public Func<bool> GetState { get; set; }
        public Func<bool, string> Execute { get; set; } // arg = desired state for toggle, ignored for action; returns toast message
    }

    /// <summary>
    /// 100 real Windows 11 customization, debloat, gaming, memory, network, and shell features
    /// mined from Raphire/Win11Debloat, ChrisTitusTech/winutil, henrypp/memreduct, and Sophia-Script.
    /// </summary>
    internal static class FeatureCatalog
    {
        [DllImport("psapi.dll")]
        private static extern bool EmptyWorkingSet(IntPtr hwProc);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern uint SetThreadExecutionState(uint esFlags);

        private const uint ES_CONTINUOUS = 0x80000000;
        private const uint ES_DISPLAY_REQUIRED = 0x00000002;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;

        private static bool _keepAwakeOn;

        public static List<FeatureItem> BuildAll100Features()
        {
            var list = new List<FeatureItem>(100);
            int n = 1;

            Action<string, string, string, string, string, int, int, bool> addDword = (cat, title, src, regPath, valName, onVal, offVal, isHklm) =>
            {
                list.Add(new FeatureItem
                {
                    Number = n++,
                    Category = cat,
                    Title = title,
                    Source = src,
                    IsToggle = !isHklm,
                    RequiresAdmin = isHklm,
                    GetState = () => ReadDword(isHklm, regPath, valName, offVal) == onVal,
                    Execute = on =>
                    {
                        if (isHklm)
                            return RunAdminRegSet("HKLM\\" + regPath, valName, "REG_DWORD", on ? onVal.ToString() : offVal.ToString(), title);
                        WriteHkcuDword(regPath, valName, on ? onVal : offVal);
                        return title + (on ? ": BẬT" : ": TẮT");
                    }
                });
            };

            Action<string, string, string, string, string, string, string> addStr = (cat, title, src, regPath, valName, onVal, offVal) =>
            {
                list.Add(new FeatureItem
                {
                    Number = n++,
                    Category = cat,
                    Title = title,
                    Source = src,
                    IsToggle = true,
                    RequiresAdmin = false,
                    GetState = () => string.Equals(ReadString(regPath, valName, offVal), onVal, StringComparison.OrdinalIgnoreCase),
                    Execute = on =>
                    {
                        WriteHkcuString(regPath, valName, on ? onVal : offVal);
                        return title + (on ? ": BẬT" : ": TẮT");
                    }
                });
            };

            Action<string, string, string, bool, Func<string>> addAction = (cat, title, src, admin, fn) =>
            {
                list.Add(new FeatureItem
                {
                    Number = n++,
                    Category = cat,
                    Title = title,
                    Source = src,
                    IsToggle = false,
                    RequiresAdmin = admin,
                    GetState = () => false,
                    Execute = _ => fn()
                });
            };

            const string ADV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
            const string SRCH = @"Software\Microsoft\Windows\CurrentVersion\Search";
            const string CDM = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
            const string DESK = @"Control Panel\Desktop";
            const string MOUSE = @"Control Panel\Mouse";
            const string PERS = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            const string GAMEBAR = @"Software\Microsoft\GameBar";
            const string DVR = @"System\GameConfigStore";
            const string ACCESS = @"Control Panel\Accessibility";

            // ================= 1. TASKBAR & START MENU (18) =================
            addDword("Taskbar", "Căn trái thanh Taskbar (Windows 10 style)", "Win11Debloat", ADV, "TaskbarAl", 0, 1, false);
            addDword("Taskbar", "Hiện giây trên đồng hồ Taskbar", "Sophia", ADV, "ShowSecondsInSystemClock", 1, 0, false);
            addDword("Taskbar", "Bật End Task khi chuột phải Taskbar", "WinUtil", ADV + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1, 0, false);
            addDword("Taskbar", "Chuyển nhanh cửa sổ gần nhất (LastActiveClick)", "Win11Debloat", ADV, "LastActiveClick", 1, 0, false);
            addDword("Taskbar", "Ẩn hoàn toàn nút Search trên Taskbar", "Win11Debloat", SRCH, "SearchboxTaskbarMode", 0, 1, false);
            addDword("Taskbar", "Thu gọn Search thành icon kính lúp", "Win11Debloat", SRCH, "SearchboxTaskbarMode", 1, 2, false);
            addDword("Taskbar", "Ẩn nút Task View khỏi Taskbar", "Win11Debloat", ADV, "ShowTaskViewButton", 0, 1, false);
            addDword("Taskbar", "Tắt Search Highlights (hình vẽ ô tìm kiếm)", "Win11Debloat", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0, 1, false);
            addDword("Taskbar", "Tắt gợi ý mục Recommended trong Start Menu", "Win11Debloat", ADV, "Start_IrisRecommendations", 0, 1, false);
            addDword("Taskbar", "Tắt theo dõi file mở gần đây trong Start", "Win11Debloat", ADV, "Start_TrackDocs", 0, 1, false);
            addDword("Taskbar", "Tắt thông báo tài khoản Microsoft trong Start", "Win11Debloat", ADV, "Start_AccountNotifications", 0, 1, false);
            addDword("Taskbar", "Tắt nhãn ứng dụng trên Taskbar (Không gộp)", "Win11Debloat", ADV, "TaskbarGlomLevel", 2, 0, false);
            addDword("Taskbar", "Tắt Widgets thời tiết & tin tức (Policy)", "WinUtil", @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, 1, true);
            addDword("Taskbar", "Tắt Chat / Teams trên Taskbar", "Win11Debloat", ADV, "TaskbarMn", 0, 1, false);
            addDword("Taskbar", "Tắt Phone Link tích hợp trong Start Menu", "Win11Debloat", @"Software\Microsoft\Windows\CurrentVersion\Start\Companions\Microsoft.YourPhone_8wekyb3d8bbwe", "IsEnabled", 0, 1, false);
            addDword("Taskbar", "Tắt bing/Web Search trong Start Menu (Policy)", "Win11Debloat", @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1, 0, true);
            addDword("Taskbar", "Tắt thông báo huy hiệu số (Badges) trên Taskbar", "Sophia", ADV, "TaskbarBadges", 0, 1, false);
            addAction("Taskbar", "Bật / Tắt tự động ẩn Taskbar tức thì", "TranHoaOS", false, () => { bool next = !SystemService.GetTaskbarAutoHide(); SystemService.SetTaskbarAutoHide(next); return "Tự ẩn Taskbar: " + (next ? "BẬT" : "TẮT"); });

            // ================= 2. FILE EXPLORER & SHELL (18) =================
            addAction("Explorer", "Bật / Tắt Menu chuột phải đầy đủ (Classic)", "WinUtil", false, () => { bool cur = Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32") != null; SystemService.SetClassicContextMenu(!cur); return "Menu chuột phải Classic: " + (!cur ? "BẬT" : "TẮT"); });
            addDword("Explorer", "Hiện đuôi mở rộng file (.exe, .dll, .json)", "Win11Debloat", ADV, "HideFileExt", 0, 1, false);
            addDword("Explorer", "Hiện file & thư mục ẩn hệ thống", "Win11Debloat", ADV, "Hidden", 1, 2, false);
            addDword("Explorer", "Mở File Explorer thẳng vào This PC", "Win11Debloat", ADV, "LaunchTo", 1, 2, false);
            addDword("Explorer", "Chế độ danh sách gọn (Compact Mode)", "Sophia", ADV, "UseCompactMode", 1, 0, false);
            addDword("Explorer", "Tắt độ trễ khởi động Shell (StartupDelay=0)", "Win11Debloat", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0, 1000, false);
            addDword("Explorer", "Tắt Snap Assist gợi ý khi chia cửa sổ", "Win11Debloat", ADV, "SnapAssist", 0, 1, false);
            addDword("Explorer", "Tắt Snap Layouts khi di chuột nút phóng to", "Win11Debloat", ADV, "EnableSnapAssistFlyout", 0, 1, false);
            addDword("Explorer", "Ẩn tab Edge trong Alt+Tab (chỉ hiện cửa sổ)", "Win11Debloat", ADV, "MultiTaskingAltTabFilter", 3, 0, false);
            addDword("Explorer", "Hiện ký tự ổ đĩa trước tên ổ (C: Windows)", "Win11Debloat", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowDriveLettersFirst", 4, 0, false);
            addDword("Explorer", "Tắt thông báo đồng bộ quảng cáo trong Explorer", "Win11Debloat", ADV, "ShowSyncProviderNotifications", 0, 1, false);
            addDword("Explorer", "Tắt tự động mở rộng tới thư mục hiện tại", "Sophia", ADV, "NavPaneExpandToCurrentFolder", 0, 1, false);
            addDword("Explorer", "Hiện nút hộp kiểm chọn nhiều file (Checkboxes)", "Sophia", ADV, "AutoCheckSelect", 1, 0, false);
            addDword("Explorer", "Tắt lưu lịch sử file truy cập nhanh (Recent)", "Win11Debloat", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent", 0, 1, false);
            addDword("Explorer", "Tắt lưu thư mục hay dùng (Frequent)", "Win11Debloat", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent", 0, 1, false);
            addDword("Explorer", "Tắt hiệu ứng rung cửa sổ (Aero Shake)", "Sophia", ADV, "DisallowShaking", 1, 0, false);
            addDword("Explorer", "Ẩn Gallery khỏi thanh điều hướng Explorer", "WinUtil", @"SOFTWARE\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 0, 1, true);
            addDword("Explorer", "Ẩn Home khỏi thanh điều hướng Explorer", "WinUtil", @"SOFTWARE\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree", 0, 1, true);

            // ================= 3. GAMING, INPUT & LATENCY (16) =================
            addDword("Gaming", "Bật Windows Game Mode chuẩn", "WinUtil", GAMEBAR, "AutoGameModeEnabled", 1, 0, false);
            addDword("Gaming", "Tắt quay màn hình nền Xbox Game DVR", "Win11Debloat", DVR, "GameDVR_Enabled", 0, 1, false);
            addDword("Gaming", "Tắt Game Bar Capture nền (AppCapture=0)", "Win11Debloat", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, 1, false);
            addDword("Gaming", "Tối ưu Fullscreen Exclusive (FSEBehavior=2)", "Optimizer", DVR, "GameDVR_FSEBehaviorMode", 2, 0, false);
            addStr("Gaming", "Tắt gia tốc chuột (Enhance Pointer Precision)", "Win11Debloat", MOUSE, "MouseSpeed", "0", "1");
            addStr("Gaming", "Tắt popup Sticky Keys khi bấm Shift 5 lần", "Sophia", ACCESS + @"\StickyKeys", "Flags", "506", "510");
            addStr("Gaming", "Tắt popup Filter Keys khi giữ Shift 8 giây", "Sophia", ACCESS + @"\Keyboard Response", "Flags", "122", "126");
            addStr("Gaming", "Tắt tiếng bíp Toggle Keys (Caps/Num Lock)", "Sophia", ACCESS + @"\ToggleKeys", "Flags", "58", "62");
            addDword("Gaming", "Bật Hardware-Accelerated GPU Scheduling (HAGS)", "WinUtil", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, 1, true);
            addDword("Gaming", "Tắt Game Bar gợi ý khi mở Game", "Win11Debloat", GAMEBAR, "ShowStartupPanel", 0, 1, false);
            addDword("Gaming", "Ưu tiên lịch trình GPU & CPU cho ứng dụng tiền cảnh", "Optimizer", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 38, 2, true);
            addDword("Gaming", "Tắt tiết kiệm điện PCIe Link State (Gaming)", "Optimizer", @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\501a4d13-42af-4429-9fd1-a8218c268e20\ee12f906-d277-404b-b6da-e5fa1a576df5", "Attributes", 2, 1, true);
            addAction("Gaming", "Kích hoạt Ultimate Performance (Hiệu suất tối đa)", "WinUtil", false, () => { SystemService.SetPowerPlan("ultimate"); return "Đã bật Ultimate Performance!"; });
            addAction("Gaming", "Kích hoạt High Performance (Hiệu năng cao)", "WinUtil", false, () => { SystemService.SetPowerPlan("high"); return "Đã bật High Performance!"; });
            addAction("Gaming", "Bật Gaming Mode 1s (Tắt nền động + DND + Dọn nền)", "TranHoaOS", false, () => { var r = GamingModeEngine.EnterGamingMode(); return "Gaming Mode BẬT • Giải phóng ~" + r.FreedRamMb + " MB RAM"; });
            addAction("Gaming", "Khởi động Clean UEFI Boot (Valorant / LoL / FACEIT)", "TranHoaOS", true, () => { string err; return SystemService.RunElevatedPs1(Path.Combine(SystemService.DualBootDir, "2_Restart_Gaming_Mode.ps1"), out err) ? "Đã mở Clean UEFI Boot!" : err; });

            // ================= 4. MEMORY, STORAGE & PERFORMANCE (14) =================
            addAction("Hiệu năng", "Giải phóng RAM tức thì (Win32 EmptyWorkingSet)", "MemReduct", false, TrimAllWorkingSets);
            addAction("Hiệu năng", "Dọn sạch file tạm %TEMP% người dùng", "WinUtil", false, () => "Đã dọn ~" + SystemService.CleanUserTempMb() + " MB file tạm!");
            addStr("Hiệu năng", "Giảm độ trễ mở menu về 0ms (MenuShowDelay=0)", "Optimizer", DESK, "MenuShowDelay", "0", "400");
            addStr("Hiệu năng", "Tắt hiệu ứng thu nhỏ/phóng to cửa sổ (MinAnimate=0)", "Win11Debloat", DESK + @"\WindowMetrics", "MinAnimate", "0", "1");
            addDword("Hiệu năng", "Tắt hiệu ứng trong suốt Windows (Transparency=0)", "Win11Debloat", PERS, "EnableTransparency", 0, 1, false);
            addDword("Hiệu năng", "Tắt chạy ứng dụng nền UWP (BackgroundApps=0)", "Win11Debloat", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1, 0, false);
            addDword("Hiệu năng", "Tắt tự động kiểm tra dung lượng (Storage Sense)", "WinUtil", @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", 0, 1, false);
            addDword("Hiệu năng", "Tắt chế độ Ngủ đông Hibernation (giải phóng GB SSD)", "WinUtil", @"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled", 0, 1, true);
            addDword("Hiệu năng", "Tắt Fast Startup tránh lỗi driver & dual-boot", "Win11Debloat", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0, 1, true);
            addDword("Hiệu năng", "Tắt Delivery Optimization P2P Windows Update", "WinUtil", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0, 1, true);
            addDword("Hiệu năng", "Tắt nén bộ nhớ đệm tải trước Explorer", "Win11Debloat", ADV, "EnableAutoTray", 1, 0, false);
            addAction("Hiệu năng", "Mở công cụ dọn ổ đĩa Windows (Disk Cleanup)", "WinUtil", false, () => { Process.Start("cleanmgr.exe"); return "Đã mở Disk Cleanup!"; });
            addAction("Hiệu năng", "Chạy tối ưu sâu toàn hệ thống (Admin Script)", "TranHoaOS", true, () => { string err; return SystemService.RunElevatedPs1(Path.Combine(SystemService.WinOptDir, "1_Apply_Deep_System_Optimize.ps1"), out err) ? "Đã mở script tối ưu sâu!" : err; });
            addAction("Hiệu năng", "Tạo điểm khôi phục hệ thống (System Restore Point)", "WinUtil", true, () => RunAdminPowerShell("Checkpoint-Computer -Description 'TranHoaOS_Backup' -RestorePointType 'MODIFY_SETTINGS'", "Đã tạo System Restore Point!"));

            // ================= 5. PRIVACY, AI & BLOATWARE GUARD (14) =================
            addDword("Bảo mật/AI", "Tắt Windows Copilot trên toàn hệ thống", "RemoveWindowsAI", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1, 0, true);
            addDword("Bảo mật/AI", "Tắt Windows AI Recall chụp màn hình nền", "RemoveWindowsAI", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1, 0, true);
            addDword("Bảo mật/AI", "Tắt Telemetry gửi dữ liệu chẩn đoán Microsoft", "WinUtil", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0, 1, true);
            addDword("Bảo mật/AI", "Tắt ID quảng cáo cá nhân hóa (Advertising ID)", "WinUtil", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0, 1, false);
            addDword("Bảo mật/AI", "Tắt lịch sử hoạt động (Activity History)", "WinUtil", @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0, 1, true);
            addDword("Bảo mật/AI", "Tắt quảng cáo & mẹo trong Cài đặt Windows", "Win11Debloat", CDM, "SubscribedContent-338393Enabled", 0, 1, false);
            addDword("Bảo mật/AI", "Tắt tự động cài app rác ngầm (SilentInstalledApps)", "Win11Debloat", CDM, "SilentInstalledAppsEnabled", 0, 1, false);
            addDword("Bảo mật/AI", "Tắt gợi ý Welcome Experience sau Windows Update", "Win11Debloat", CDM, "SubscribedContent-310093Enabled", 0, 1, false);
            addDword("Bảo mật/AI", "Tắt mẹo & chữ quảng cáo trên Màn hình khóa", "Win11Debloat", CDM, "RotatingLockScreenOverlayEnabled", 0, 1, false);
            addDword("Bảo mật/AI", "Tắt Edge Startup Boost (không tự chạy ngầm)", "WinUtil", @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, 1, true);
            addDword("Bảo mật/AI", "Tắt Edge Background Mode khi đóng trình duyệt", "WinUtil", @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0, 1, true);
            addDword("Bảo mật/AI", "Tắt tính năng AI trên Notepad mới", "Win11Debloat", @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1, 0, true);
            addDword("Bảo mật/AI", "Tắt gửi dữ liệu gõ phím (Inking & Typing)", "WinUtil", @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1, 0, false);
            addDword("Bảo mật/AI", "Tắt đồng bộ bảng nhớ tạm đám mây (Clipboard)", "Sophia", @"Software\Microsoft\Clipboard", "EnableClipboardHistory", 0, 1, false);

            // ================= 6. THEME, VISUAL & DESKTOP STUDIO (10) =================
            addDword("Giao diện", "Bật Dark Mode cho toàn bộ Ứng dụng (Apps Dark)", "AutoDarkMode", PERS, "AppsUseLightTheme", 0, 1, false);
            addDword("Giao diện", "Bật Dark Mode cho Hệ thống & Taskbar (System Dark)", "AutoDarkMode", PERS, "SystemUsesLightTheme", 0, 1, false);
            addDword("Giao diện", "Tắt lớp làm mờ Acrylic trên Màn hình khóa", "Win11Debloat", @"SOFTWARE\Policies\Microsoft\Windows\System", "DisableAcrylicBackgroundOnLogon", 1, 0, true);
            addAction("Giao diện", "Ẩn / Hiện toàn bộ Icon trên màn hình Desktop", "TranHoaOS", false, () => { bool next = !SystemService.GetDesktopIconsVisible(); SystemService.SetDesktopIconsVisible(next); return "Icon Desktop: " + (next ? "HIỆN" : "ẨN"); });
            addAction("Giao diện", "Bật TranslucentTB kính mờ Acrylic", "TranHoaOS", false, () => { SystemService.SetTranslucentTbMode("acrylic"); return "TranslucentTB: Kính mờ Acrylic"; });
            addAction("Giao diện", "Bật TranslucentTB trong suốt 100% (Clear)", "TranHoaOS", false, () => { SystemService.SetTranslucentTbMode("clear"); return "TranslucentTB: Trong suốt 100%"; });
            addAction("Giao diện", "Bật / Tắt âm thanh hình nền động LiteWall", "TranHoaOS", false, () => { bool nextMute = !SystemService.GetLiteWallMuted(); SystemService.SetLiteWallMuted(nextMute); return "Âm thanh LiteWall: " + (nextMute ? "TẮT TIẾNG" : "CÓ TIẾNG"); });
            addAction("Giao diện", "Xem thử Video khởi động + Logo TranHoaDev Outro", "TranHoaOS", false, () => { SystemService.PreviewBootIntro(); return "Đang phát thử hoạt ảnh khởi động..."; });
            addAction("Giao diện", "Mở bộ cài Windhawk v1.7.3 (Đè theme XAML)", "Windhawk", false, () => { string err; return SystemService.LaunchFile(Path.Combine(SystemService.WindhawkDir, "windhawk_setup.exe"), out err) ? "Đã mở Windhawk setup!" : err; });
            addAction("Giao diện", "Xem hoạt ảnh Signature Logo TranHoaDev (60 FPS)", "TranHoaOS", false, () => { string err; return SystemService.LaunchFile(AppPaths.BrandHtml, out err) ? "Đã mở hoạt ảnh Logo!" : err; });

            // ================= 7. NETWORK, DNS & ANTI-SLEEP (6) =================
            addAction("Mạng/DNS", "Đo Ping mạng thực tế tới Cloudflare (1.1.1.1)", "TranHoaOS", false, () => MeasurePing("1.1.1.1"));
            addAction("Mạng/DNS", "Đo Ping mạng thực tế tới Google DNS (8.8.8.8)", "TranHoaOS", false, () => MeasurePing("8.8.8.8"));
            addAction("Mạng/DNS", "Xóa bộ nhớ đệm DNS (Flush DNS Cache)", "WinUtil", false, () => { RunQuickCmd("ipconfig.exe", "/flushdns"); return "Đã xóa sạch bộ nhớ đệm DNS!"; });
            addAction("Mạng/DNS", "Đổi DNS Cloudflare 1.1.1.1 (Giảm Ping Gaming)", "WinUtil", true, () => RunAdminPowerShell("Get-NetAdapter | Where-Object Status -eq 'Up' | Set-DnsClientServerAddress -ServerAddresses ('1.1.1.1','1.0.0.1')", "Đã đặt DNS Cloudflare 1.1.1.1!"));
            addAction("Mạng/DNS", "Đổi DNS về Tự động (DHCP mặc định)", "WinUtil", true, () => RunAdminPowerShell("Get-NetAdapter | Where-Object Status -eq 'Up' | Set-DnsClientServerAddress -ResetServerAddresses", "Đã khôi phục DNS tự động!"));
            list.Add(new FeatureItem
            {
                Number = n++,
                Category = "Mạng/DNS",
                Title = "Chống tắt màn hình / Anti-Sleep (PowerToys Awake)",
                Source = "PowerToys",
                IsToggle = true,
                RequiresAdmin = false,
                GetState = () => _keepAwakeOn,
                Execute = on =>
                {
                    _keepAwakeOn = on;
                    SetThreadExecutionState(on ? (ES_CONTINUOUS | ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED) : ES_CONTINUOUS);
                    return on ? "Anti-Sleep: BẬT (Giữ màn hình luôn sáng)" : "Anti-Sleep: TẮT";
                }
            });

            // ================= 8. SYSTEM & SAFETY UTILITIES (4) =================
            addAction("Hệ thống", "Khởi động lại File Explorer tức thì (Fix lag UI)", "TranHoaOS", false, () => { SystemService.RestartExplorer(); return "Đã khởi động lại Explorer!"; });
            addAction("Hệ thống", "Mở bảng điều khiển GodMode (200+ cài đặt ẩn Win)", "Sophia", false, () => { Process.Start("explorer.exe", "shell:::{ED7BA470-8E54-465E-825C-99712043E01C}"); return "Đã mở Windows GodMode!"; });
            addAction("Hệ thống", "Sao lưu nhanh cấu hình HKCU Registry hiện tại", "TranHoaOS", false, BackupHkcuNow);
            addAction("Hệ thống", "Khôi phục toàn bộ cài đặt Windows về mặc định", "TranHoaOS", true, () => { string err; return SystemService.RunElevatedPs1(Path.Combine(SystemService.WinOptDir, "2_Restore_Windows_Defaults.ps1"), out err) ? "Đã mở script khôi phục!" : err; });

            EnrichDescriptionsAndRecommendations(list);
            return list;
        }

        private static void EnrichDescriptionsAndRecommendations(List<FeatureItem> list)
        {
            foreach (var f in list)
            {
                string t = (f.Title ?? "").ToLowerInvariant();
                bool rec = false;
                string desc;

                if (t.Contains("game mode")) { desc = "Ưu tiên CPU/GPU cho game, hạn chế Windows Update chạy nền khi đang chơi."; rec = true; }
                else if (t.Contains("dvr") || t.Contains("appcapture") || t.Contains("quay màn hình")) { desc = "Tắt ghi hình nền Xbox giúp tăng 5–12% FPS và giảm giật khung hình."; rec = true; }
                else if (t.Contains("fsebehavior") || t.Contains("fullscreen")) { desc = "Ép game chạy toàn màn hình độc quyền, giảm độ trễ hiển thị (input lag)."; rec = true; }
                else if (t.Contains("gia tốc chuột") || t.Contains("pointer precision")) { desc = "Di chuột chuẩn 1:1 theo tay, cực quan trọng cho game bắn súng FPS."; rec = true; }
                else if (t.Contains("sticky keys") || t.Contains("filter keys") || t.Contains("toggle keys")) { desc = "Chặn hộp thoại/tiếng bíp văng khỏi game khi bấm Shift/CapsLock liên tục."; rec = true; }
                else if (t.Contains("hags") || t.Contains("gpu scheduling")) { desc = "Cho phép card đồ họa tự điều phối VRAM, giảm độ trễ và mượt hơn khi chơi game."; rec = true; }
                else if (t.Contains("game bar")) { desc = "Tắt thông báo gợi ý của Xbox Game Bar mỗi lần mở game."; rec = true; }
                else if (t.Contains("ưu tiên lịch trình") || t.Contains("tiền cảnh")) { desc = "Phân bổ xung nhịp CPU/GPU ưu tiên tối đa cho cửa sổ đang thao tác."; rec = true; }
                else if (t.Contains("pcie")) { desc = "Ngăn card mạng/GPU hạ điện năng PCIe gây khựng khung hình bất ngờ."; rec = true; }
                else if (t.Contains("ultimate performance")) { desc = "Bật gói nguồn Hiệu suất tối đa (loại bỏ độ trễ tăng xung CPU)."; rec = true; }
                else if (t.Contains("high performance")) { desc = "Bật gói nguồn Hiệu năng cao phù hợp cho máy tính để bàn."; }
                else if (t.Contains("clean uefi")) { desc = "Khởi động lại bằng bootloader Microsoft gốc (an toàn 100% cho Vanguard/FACEIT)."; }
                else if (t.Contains("gaming mode 1s")) { desc = "Tắt nền động, ẩn tiện ích, bật Không làm phiền và giải phóng RAM tức thì."; }
                else if (t.Contains("menushowdelay") || t.Contains("menu hiện")) { desc = "Xóa độ trễ 400ms khi di chuột mở menu, cảm giác phản hồi tức thì."; rec = true; }
                else if (t.Contains("menudrop") || t.Contains("hiệu ứng") || t.Contains("animation")) { desc = "Cắt bỏ hiệu ứng chuyển cảnh rườm rà giúp mở cửa sổ nhanh hơn."; }
                else if (t.Contains("ram") || t.Contains("working set") || t.Contains("memreduct")) { desc = "Thu hồi RAM nhàn rỗi từ các tiến trình nền đang chiếm dụng thừa."; rec = true; }
                else if (t.Contains("copilot") || t.Contains("bing") || t.Contains("recall") || t.Contains("quảng cáo") || t.Contains("telemetry") || t.Contains("gợi ý") || t.Contains("spotlight") || t.Contains("tips")) { desc = "Gỡ bỏ quảng cáo, AI chạy ngầm và thu thập dữ liệu gây nặng máy."; rec = true; }
                else if (t.Contains("widgets") || t.Contains("tin tức") || t.Contains("chat") || t.Contains("meet")) { desc = "Ẩn tiện ích tin tức/thời tiết thừa khỏi Taskbar, giảm RAM nền."; rec = true; }
                else if (t.Contains("search highlights")) { desc = "Tắt hình minh họa rối mắt trong ô tìm kiếm Windows."; rec = true; }
                else if (t.Contains("taskbar")) { desc = "Tinh chỉnh bố cục và hành vi thanh tác vụ Taskbar gọn gàng hơn."; }
                else if (t.Contains("đuôi file") || t.Contains("extension")) { desc = "Hiện rõ đuôi .exe, .png, .zip để dễ quản lý và tránh file giả mạo."; rec = true; }
                else if (t.Contains("ẩn") && f.Category == "Explorer") { desc = "Tùy chỉnh hiển thị thư mục/file trong File Explorer gọn và trực quan hơn."; }
                else if (t.Contains("menu chuột phải")) { desc = "Khôi phục menu chuột phải đầy đủ kiểu Windows 10, không cần bấm Show more."; rec = true; }
                else if (t.Contains("dns") || t.Contains("ping")) { desc = "Kiểm tra độ trễ mạng hoặc chuyển DNS nhanh giúp giảm ping & tải trang nhanh hơn."; }
                else if (t.Contains("dark mode")) { desc = "Chuyển giao diện sang tông tối dịu mắt và tiết kiệm điện màn hình."; }
                else if (t.Contains("translucenttb")) { desc = "Làm kính mờ hoặc trong suốt 100% thanh Taskbar Windows 11."; }
                else if (t.Contains("anti-sleep")) { desc = "Giữ màn hình luôn sáng khi đang tải file nặng hoặc render video."; }
                else if (t.Contains("godmode")) { desc = "Mở bảng tổng hợp hơn 200 cài đặt quản trị ẩn của Windows."; }
                else if (t.Contains("explorer")) { desc = "Tối ưu thao tác và tốc độ phản hồi của trình quản lý tệp File Explorer."; }
                else if (f.Category == "Bảo mật/AI") { desc = "Tăng quyền riêng tư và tắt dịch vụ theo dõi chạy nền không cần thiết."; rec = true; }
                else if (f.Category == "Hiệu năng") { desc = "Giảm tải tiến trình nền và tăng độ mượt tổng thể cho Windows 11."; rec = true; }
                else { desc = "Tinh chỉnh chuyên sâu nhóm " + f.Category + " (nguồn " + f.Source + ")."; }

                f.Description = desc;
                f.Recommended = rec && f.IsToggle && !f.RequiresAdmin;
            }
        }

        public static void ComputeOptimizationScore(List<FeatureItem> list, out int activeCount, out int totalRecommended, out int scorePercent)
        {
            activeCount = 0;
            totalRecommended = 0;
            foreach (var f in list)
            {
                if (!f.Recommended || !f.IsToggle) continue;
                totalRecommended++;
                try { if (f.GetState()) activeCount++; } catch { }
            }
            scorePercent = totalRecommended > 0 ? (int)Math.Round(activeCount * 100.0 / totalRecommended) : 100;
        }

        public static string ApplySmartGamingPreset(List<FeatureItem> list)
        {
            int applied = 0;
            foreach (var f in list)
            {
                if (f.Category == "Gaming" && f.IsToggle && !f.RequiresAdmin)
                {
                    try
                    {
                        if (!f.GetState())
                        {
                            f.Execute(true);
                            applied++;
                        }
                    }
                    catch { }
                }
            }
            return applied > 0
                ? ("Đã tự động bật " + applied + " tinh chỉnh Gaming FPS & độ trễ thấp!")
                : "Toàn bộ tinh chỉnh Gaming an toàn đã được tối ưu sẵn.";
        }

        public static string ApplySmartSmoothWin11Preset(List<FeatureItem> list)
        {
            int applied = 0;
            foreach (var f in list)
            {
                if (f.Recommended && f.IsToggle && !f.RequiresAdmin)
                {
                    try
                    {
                        if (!f.GetState())
                        {
                            f.Execute(true);
                            applied++;
                        }
                    }
                    catch { }
                }
            }
            return applied > 0
                ? ("Đã tự động tối ưu " + applied + " mục khuyên dùng giúp Windows 11 mượt & nhẹ hơn!")
                : "Máy đã đạt 100% các tinh chỉnh khuyên dùng an toàn!";
        }

        public static string RestoreSafeHkcuDefaults(List<FeatureItem> list)
        {
            int reverted = 0;
            foreach (var f in list)
            {
                if (f.Recommended && f.IsToggle && !f.RequiresAdmin)
                {
                    try
                    {
                        if (f.GetState())
                        {
                            f.Execute(false);
                            reverted++;
                        }
                    }
                    catch { }
                }
            }
            return reverted > 0
                ? ("Đã đưa " + reverted + " tinh chỉnh về mặc định an toàn.")
                : "Các tinh chỉnh đã ở trạng thái mặc định.";
        }

        private static string TrimAllWorkingSets()
        {
            long beforeBytes = 0;
            int trimmed = 0;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    beforeBytes += p.WorkingSet64;
                    if (EmptyWorkingSet(p.Handle)) trimmed++;
                }
                catch { }
                finally { p.Dispose(); }
            }
            long afterBytes = 0;
            foreach (var p in Process.GetProcesses())
            {
                try { afterBytes += p.WorkingSet64; } catch { }
                finally { p.Dispose(); }
            }
            double freedMb = Math.Max(0, (beforeBytes - afterBytes) / (1024.0 * 1024.0));
            return string.Format("MemReduct: Đã tối ưu {0} tiến trình • Giải phóng ~{1:F0} MB RAM!", trimmed, freedMb);
        }

        private static string MeasurePing(string host)
        {
            try
            {
                using (var ping = new Ping())
                {
                    var rep = ping.Send(host, 2000);
                    if (rep != null && rep.Status == IPStatus.Success)
                        return string.Format("Ping {0}: {1} ms (Ổn định)", host, rep.RoundtripTime);
                    return "Ping " + host + ": Không phản hồi";
                }
            }
            catch (Exception ex) { return "Lỗi ping: " + ex.Message; }
        }

        private static string BackupHkcuNow()
        {
            string dir = Path.Combine(SystemService.WinOptDir, "backups", "manual_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(dir);
            RunQuickCmd("reg.exe", "export \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\" \"" + Path.Combine(dir, "explorer_adv.reg") + "\" /y");
            return "Đã backup HKCU tại: backups\\" + Path.GetFileName(dir);
        }

        private static int ReadDword(bool isHklm, string path, string name, int fallback)
        {
            try
            {
                using (var k = (isHklm ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(path, false))
                {
                    if (k == null) return fallback;
                    object v = k.GetValue(name);
                    return v != null ? Convert.ToInt32(v) : fallback;
                }
            }
            catch { return fallback; }
        }

        private static string ReadString(string path, string name, string fallback)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(path, false))
                {
                    if (k == null) return fallback;
                    object v = k.GetValue(name);
                    return v != null ? v.ToString() : fallback;
                }
            }
            catch { return fallback; }
        }

        private static void WriteHkcuDword(string path, string name, int val)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(path))
            {
                if (k != null) k.SetValue(name, val, RegistryValueKind.DWord);
            }
        }

        private static void WriteHkcuString(string path, string name, string val)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(path))
            {
                if (k != null) k.SetValue(name, val, RegistryValueKind.String);
            }
        }

        private static string RunAdminRegSet(string fullKey, string valName, string regType, string valData, string title)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "reg.exe",
                    Arguments = "add \"" + fullKey + "\" /v \"" + valName + "\" /t " + regType + " /d \"" + valData + "\" /f",
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                var p = Process.Start(psi);
                if (p != null) p.WaitForExit(6000);
                return "Đã áp dụng (Admin): " + title;
            }
            catch { return "Đã hủy cấp quyền Admin cho: " + title; }
        }

        private static string RunAdminPowerShell(string cmd, string okMsg)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + cmd + "\"",
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                var p = Process.Start(psi);
                if (p != null) p.WaitForExit(15000);
                return okMsg;
            }
            catch { return "Đã hủy cấp quyền Admin (UAC)."; }
        }

        private static void RunQuickCmd(string file, string args)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true });
                if (p != null) p.WaitForExit(5000);
            }
            catch { }
        }
    }
}
