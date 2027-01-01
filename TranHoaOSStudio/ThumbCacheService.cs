using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;

namespace TranHoaOSStudio
{
    /// <summary>
    /// 2-Tier Thumbnail Cache (L1 In-Memory LRU + L2 Persistent Disk Cache in LocalAppData).
    /// Eliminates redundant network thumbnail downloads across tab switches and app restarts.
    /// </summary>
    internal static class ThumbCacheService
    {
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, BitmapImage> MemCache = new Dictionary<string, BitmapImage>(StringComparer.OrdinalIgnoreCase);
        private static readonly Queue<string> MemOrder = new Queue<string>();
        private const int MaxMemItems = 100;

        private static readonly string DiskDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TranHoaOSStudio", "ThumbCache");

        public static BitmapImage TryGet(string url, int decodeWidth = 320)
        {
            if (string.IsNullOrEmpty(url)) return null;
            lock (Sync)
            {
                BitmapImage mem;
                if (MemCache.TryGetValue(url, out mem)) return mem;
            }

            // L2 Disk Cache lookup
            try
            {
                string path = GetDiskPath(url);
                if (File.Exists(path))
                {
                    if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays > 14)
                    {
                        try { File.Delete(path); } catch { }
                        return null;
                    }
                    byte[] bytes = File.ReadAllBytes(path);
                    BitmapImage bmp = DecodeBytes(bytes, decodeWidth);
                    if (bmp != null)
                    {
                        PutMemory(url, bmp);
                        return bmp;
                    }
                }
            }
            catch { }
            return null;
        }

        public static BitmapImage StoreAndDecode(string url, byte[] rawBytes, int decodeWidth = 320)
        {
            if (string.IsNullOrEmpty(url) || rawBytes == null || rawBytes.Length < 64) return null;
            BitmapImage bmp = DecodeBytes(rawBytes, decodeWidth);
            if (bmp == null) return null;

            PutMemory(url, bmp);
            try
            {
                Directory.CreateDirectory(DiskDir);
                string path = GetDiskPath(url);
                if (!File.Exists(path))
                    File.WriteAllBytes(path, rawBytes);
            }
            catch { }
            return bmp;
        }

        public static void PruneDiskCacheIfOversized()
        {
            try
            {
                if (!Directory.Exists(DiskDir)) return;
                var files = new DirectoryInfo(DiskDir).GetFiles("*.img");
                long total = 0;
                foreach (var f in files) total += f.Length;
                if (total <= 30L * 1024L * 1024L) return;

                Array.Sort(files, (a, b) => a.LastAccessTimeUtc.CompareTo(b.LastAccessTimeUtc));
                foreach (var f in files)
                {
                    if (total <= 20L * 1024L * 1024L) break;
                    try { total -= f.Length; f.Delete(); } catch { }
                }
            }
            catch { }
        }

        private static BitmapImage DecodeBytes(byte[] bytes, int decodeWidth)
        {
            try
            {
                using (var ms = new MemoryStream(bytes))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = ms;
                    if (decodeWidth > 0) bmp.DecodePixelWidth = decodeWidth;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { return null; }
        }

        private static void PutMemory(string url, BitmapImage bmp)
        {
            lock (Sync)
            {
                if (MemCache.ContainsKey(url)) return;
                if (MemCache.Count >= MaxMemItems && MemOrder.Count > 0)
                    MemCache.Remove(MemOrder.Dequeue());
                MemCache[url] = bmp;
                MemOrder.Enqueue(url);
            }
        }

        private static string GetDiskPath(string url)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(url));
                var sb = new StringBuilder(24);
                for (int i = 0; i < 12; i++) sb.Append(hash[i].ToString("x2"));
                return Path.Combine(DiskDir, sb.ToString() + ".img");
            }
        }
    }
}
