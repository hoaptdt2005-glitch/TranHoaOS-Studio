using System;
using System.IO;
using System.Linq;

namespace TranHoaOSStudio
{
    /// <summary>
    /// Portable path resolver: works identically in dev layout (sibling folders)
    /// and standalone installed/portable release layout (all assets under AppDir).
    /// Zero hardcoded usernames or drive letters.
    /// </summary>
    internal static class AppPaths
    {
        public static readonly string AppDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        public static readonly string ParentDir = Directory.GetParent(AppDir) != null
            ? Directory.GetParent(AppDir).FullName
            : AppDir;

        public static readonly string LocalDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TranHoaOSStudio");

        private static string ResolveFile(params string[] candidates)
        {
            foreach (string c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
            }
            return candidates[0];
        }

        private static string ResolveDir(params string[] candidates)
        {
            foreach (string c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && Directory.Exists(c)) return c;
            }
            Directory.CreateDirectory(candidates[0]);
            return candidates[0];
        }

        public static string LiteWallExe
        {
            get
            {
                return ResolveFile(
                    Path.Combine(AppDir, "LiteWall.exe"),
                    Path.Combine(AppDir, "LiteWall", "LiteWall.exe"),
                    Path.Combine(ParentDir, "LiteWall", "LiteWall.exe"));
            }
        }

        public static string MpvExe
        {
            get
            {
                return ResolveFile(
                    Path.Combine(AppDir, "mpv", "mpv.exe"),
                    Path.Combine(AppDir, "BootIntro", "mpv", "mpv.exe"),
                    Path.Combine(ParentDir, "BootIntro", "mpv", "mpv.exe"));
            }
        }

        public static string BootIntroExe
        {
            get
            {
                return ResolveFile(
                    Path.Combine(AppDir, "BootIntro", "BootIntro.exe"),
                    Path.Combine(ParentDir, "BootIntro", "BootIntro.exe"));
            }
        }

        public static string DualBootDir
        {
            get
            {
                return ResolveDir(
                    Path.Combine(AppDir, "DualBootLogo"),
                    Path.Combine(ParentDir, "DualBootLogo"));
            }
        }

        public static string WinOptDir
        {
            get
            {
                return ResolveDir(
                    Path.Combine(AppDir, "Win11Optimize"),
                    Path.Combine(ParentDir, "Win11Optimize"));
            }
        }

        public static string WindhawkDir
        {
            get
            {
                return ResolveDir(
                    Path.Combine(AppDir, "Windhawk"),
                    Path.Combine(ParentDir, "Windhawk"));
            }
        }

        public static string BrandDir
        {
            get { return ResolveDir(Path.Combine(AppDir, "brand")); }
        }

        public static string BrandMarkPng { get { return Path.Combine(BrandDir, "TranHoaDev_mark.png"); } }
        public static string BrandIco { get { return Path.Combine(BrandDir, "TranHoaDev.ico"); } }
        public static string BrandHtml { get { return Path.Combine(BrandDir, "TranHoaDev_Signature_Brand.html"); } }

        public static string WallpapersDir
        {
            get
            {
                string portable = Path.Combine(AppDir, "wallpapers");
                string dev = Path.Combine(ParentDir, "LiteWall", "wallpapers");
                if (Directory.Exists(portable)) return portable;
                if (Directory.Exists(dev)) return dev;
                string userDir = Path.Combine(LocalDataDir, "Wallpapers");
                Directory.CreateDirectory(userDir);
                return userDir;
            }
        }

        public static string BootVideosDir
        {
            get
            {
                return ResolveDir(
                    Path.Combine(AppDir, "BootIntro", "videos"),
                    Path.Combine(ParentDir, "BootIntro", "videos"),
                    Path.Combine(LocalDataDir, "BootVideos"));
            }
        }

        public static string DefaultWallpaperMedia
        {
            get
            {
                try
                {
                    if (Directory.Exists(WallpapersDir))
                    {
                        var vids = Directory.GetFiles(WallpapersDir, "*.mp4")
                            .Concat(Directory.GetFiles(WallpapersDir, "*.webm"))
                            .ToArray();
                        if (vids.Length > 0) return vids[0];
                    }
                }
                catch { }
                return "";
            }
        }
    }
}
