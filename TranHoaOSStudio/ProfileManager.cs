using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;

namespace TranHoaOSStudio
{
    /// <summary>
    /// Manages 1-Click Smart Profiles (Studio / Gaming / Focus / Eco),
    /// App Accent Theme persistence, and portable ZIP Settings Backup/Restore.
    /// </summary>
    internal static class ProfileManager
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern uint SetThreadExecutionState(uint esFlags);

        private const uint ES_CONTINUOUS = 0x80000000;
        private const uint ES_DISPLAY_REQUIRED = 0x00000002;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;

        private static string AppDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TranHoaOSStudio"); }
        }

        private static string AccentFile { get { return Path.Combine(AppDir, "accent.ini"); } }
        private static string ProfileFile { get { return Path.Combine(AppDir, "profile.ini"); } }

        public static string GetActiveProfile()
        {
            if (!File.Exists(ProfileFile)) return "studio";
            return File.ReadAllText(ProfileFile, Encoding.UTF8).Trim().ToLowerInvariant();
        }

        public static void SaveActiveProfile(string profileId)
        {
            Directory.CreateDirectory(AppDir);
            File.WriteAllText(ProfileFile, profileId, new UTF8Encoding(false));
        }

        public static string ApplyProfile(string profileId, DesktopWidgetManager widgets, Action<bool> onGamingSwitch)
        {
            SaveActiveProfile(profileId);
            if (profileId == "gaming")
            {
                SetThreadExecutionState(ES_CONTINUOUS);
                onGamingSwitch(true);
                return "Profile GAMING: Tắt nền động/tiện ích, bật DND & Ultimate Performance.";
            }
            if (profileId == "focus")
            {
                onGamingSwitch(false);
                SystemService.SetLiteWallRunning(false); // Calm static desktop for deep work/coding
                SystemService.SetPowerPlan("high");
                SetThreadExecutionState(ES_CONTINUOUS | ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED);
                if (widgets != null) widgets.SetEnabled("clock", true);
                return "Profile FOCUS / CODE: Màn hình tĩnh tập trung, Anti-Sleep BẬT, High Performance.";
            }
            if (profileId == "eco")
            {
                SystemService.SetLiteWallRunning(false);
                SystemService.SetTranslucentTbMode("off");
                if (widgets != null) widgets.SuspendForGaming();
                SystemService.SetPowerPlan("balanced");
                SetThreadExecutionState(ES_CONTINUOUS);
                return "Profile ECO / YÊN TĨNH: Tắt nền động & kính mờ, chuyển Balanced mát máy.";
            }

            // Default: Studio
            SetThreadExecutionState(ES_CONTINUOUS);
            onGamingSwitch(false);
            SystemService.SetPowerPlan("ultimate");
            return "Profile STUDIO: Bật trọn bộ LiteWall 4K, TranslucentTB kính mờ & Tiện ích.";
        }

        public static string GetAccentKey()
        {
            if (!File.Exists(AccentFile)) return "blue";
            return File.ReadAllText(AccentFile, Encoding.UTF8).Trim().ToLowerInvariant();
        }

        public static void SetAccentKey(string key)
        {
            Directory.CreateDirectory(AppDir);
            File.WriteAllText(AccentFile, key, new UTF8Encoding(false));
            ApplyAccentToTheme(key);
        }

        public static void ApplyAccentToTheme(string key)
        {
            Color c = Color.FromRgb(10, 132, 255); // iOS Blue
            if (key == "cyan") c = Color.FromRgb(0, 212, 255);
            else if (key == "emerald") c = Color.FromRgb(48, 209, 88);
            else if (key == "purple") c = Color.FromRgb(191, 90, 242);
            else if (key == "crimson") c = Color.FromRgb(255, 55, 95);
            IosTheme.IosBlue = new SolidColorBrush(c);
        }

        public static string ExportSettingsBackup(string destinationZip)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string stage = Path.Combine(Path.GetTempPath(), "TranHoaOS_Backup_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                CopyDirIfExists(Path.Combine(local, "TranHoaOSStudio"), Path.Combine(stage, "TranHoaOSStudio"));
                CopyDirIfExists(Path.Combine(local, "LiteWall"), Path.Combine(stage, "LiteWall"));
                CopyDirIfExists(Path.Combine(local, "BootIntro"), Path.Combine(stage, "BootIntro"));

                if (File.Exists(destinationZip)) File.Delete(destinationZip);
                ZipFile.CreateFromDirectory(stage, destinationZip, CompressionLevel.Optimal, false);
                return "Đã xuất toàn bộ cài đặt ra: " + Path.GetFileName(destinationZip);
            }
            finally
            {
                try { Directory.Delete(stage, true); } catch { }
            }
        }

        public static string ImportSettingsBackup(string sourceZip)
        {
            if (!File.Exists(sourceZip)) return "Không tìm thấy file backup.";
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string stage = Path.Combine(Path.GetTempPath(), "TranHoaOS_Restore_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                ZipFile.ExtractToDirectory(sourceZip, stage);
                CopyDirIfExists(Path.Combine(stage, "TranHoaOSStudio"), Path.Combine(local, "TranHoaOSStudio"));
                CopyDirIfExists(Path.Combine(stage, "LiteWall"), Path.Combine(local, "LiteWall"));
                CopyDirIfExists(Path.Combine(stage, "BootIntro"), Path.Combine(local, "BootIntro"));
                return "Đã khôi phục toàn bộ cài đặt từ: " + Path.GetFileName(sourceZip);
            }
            finally
            {
                try { Directory.Delete(stage, true); } catch { }
            }
        }

        private static void CopyDirIfExists(string src, string dst)
        {
            if (!Directory.Exists(src)) return;
            Directory.CreateDirectory(dst);
            foreach (string f in Directory.GetFiles(src))
            {
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            }
        }
    }
}
