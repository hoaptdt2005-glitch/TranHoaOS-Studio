using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace TranHoaOSStudio
{
    internal sealed class CursorPackItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string Source { get; set; }
        public string DownloadUrl { get; set; }
        public string ThumbUrl { get; set; }
        public string MetaText { get; set; }
        public string AccentHex { get; set; }
        public bool IsLocal { get; set; }
        public string LocalDir { get; set; }
    }

    internal static class CursorThemeManager
    {
        private const uint SPI_SETCURSORS = 0x0057;
        private const uint SPI_SETCURSORSIZE = 0x2029;
        private const uint SPIF_UPDATEINIFILE = 0x01;
        private const uint SPIF_SENDCHANGE = 0x02;
        private const string CursorsRegPath = @"Control Panel\Cursors";
        private const string AccessRegPath = @"Software\Microsoft\Accessibility";

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr LoadImage(IntPtr hInst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static string CursorsRootDir
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TranHoaOSStudio", "Cursors");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, List<CursorPackItem>> _queryCache = new Dictionary<string, List<CursorPackItem>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Tuple<string, string, string>[] GitHubRepos = new[]
        {
            Tuple.Create("ful1e5/apple_cursor",    "macOS",     "#E5E5EA"),
            Tuple.Create("ful1e5/Bibata_Cursor",   "Bibata",    "#FF9F0A"),
            Tuple.Create("ful1e5/Google_Cursor",   "GoogleDot", "#4285F4"),
            Tuple.Create("ful1e5/BreezeX_Cursor",  "BreezeX",   "#00E5FF"),
            Tuple.Create("alvatip/Nordzy-cursors", "Nordzy",    "#88C0D0")
        };

        public static string GetActiveSchemeName()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(CursorsRegPath, false))
                {
                    if (key == null) return "Windows Mặc định";
                    string name = key.GetValue("") as string;
                    if (!string.IsNullOrWhiteSpace(name)) return name;
                    string arrow = key.GetValue("Arrow") as string;
                    if (string.IsNullOrEmpty(arrow)) return "Windows Mặc định";
                    return Path.GetFileName(Path.GetDirectoryName(arrow));
                }
            }
            catch { return "Windows Mặc định"; }
        }

        public static int GetCursorBaseSize()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(CursorsRegPath, false))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("CursorBaseSize");
                        if (v != null) return Convert.ToInt32(v);
                    }
                }
            }
            catch { }
            return 32;
        }

        public static void SetCursorBaseSize(int sizePx)
        {
            int clamped = Math.Max(32, Math.Min(128, sizePx));
            int accessLevel = Math.Max(1, Math.Min(15, ((clamped - 32) / 16) + 1));
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(CursorsRegPath))
                {
                    if (key != null)
                        key.SetValue("CursorBaseSize", clamped, RegistryValueKind.DWord);
                }
                using (var akey = Registry.CurrentUser.CreateSubKey(AccessRegPath))
                {
                    if (akey != null)
                        akey.SetValue("CursorSize", accessLevel, RegistryValueKind.DWord);
                }
                // Official Win10/11 live cursor resize API (SPI_SETCURSORSIZE = 0x2029)
                SystemParametersInfo(SPI_SETCURSORSIZE, 0, new IntPtr(clamped), SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
                SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            }
            catch { }
        }

        public static List<CursorPackItem> ListLocalPacks()
        {
            var list = new List<CursorPackItem>();
            if (!Directory.Exists(CursorsRootDir)) return list;
            foreach (string dir in Directory.GetDirectories(CursorsRootDir))
            {
                string id = Path.GetFileName(dir);
                if (FindCursorFiles(dir).Count == 0) continue;
                list.Add(new CursorPackItem
                {
                    Id = id,
                    Name = PrettyPackName(id),
                    Category = "Đã tải",
                    Source = "Trên máy",
                    MetaText = FindCursorFiles(dir).Count + " con trỏ • " + FormatDirSize(dir),
                    AccentHex = GuessAccent(id),
                    IsLocal = true,
                    LocalDir = dir
                });
            }
            return list.OrderBy(x => x.Name).ToList();
        }

        public static List<CursorPackItem> FetchByCategoryOrSearch(string category, string searchQuery, bool forceRefresh = false)
        {
            string normSearch = (searchQuery ?? "").Trim();
            string cacheKey = string.IsNullOrEmpty(normSearch) ? ("cat:" + (category ?? "hot")) : ("q:" + normSearch.ToLowerInvariant());

            if (!forceRefresh)
            {
                lock (CacheLock)
                {
                    List<CursorPackItem> cached;
                    if (_queryCache.TryGetValue(cacheKey, out cached) && cached.Count > 0)
                        return SyncLocalFlags(cached);
                }
            }

            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            var results = new List<CursorPackItem>();

            if (!string.IsNullOrEmpty(normSearch))
            {
                // Live search directly on rw-designer.com cursor library!
                results.AddRange(FetchRwDesignerSets(normSearch, "Tìm kiếm", 24));
            }
            else if (category == "minimal")
            {
                results.AddRange(FetchGitHubPacks());
            }
            else if (category == "neon")
            {
                results.AddRange(FetchRwDesignerSets("neon", "Neon / RGB", 16));
                results.AddRange(FetchRwDesignerSets("rgb", "Neon / RGB", 12));
            }
            else if (category == "anime")
            {
                results.AddRange(FetchRwDesignerSets("anime", "Anime", 16));
                results.AddRange(FetchRwDesignerSets("genshin", "Anime", 10));
            }
            else if (category == "gaming")
            {
                results.AddRange(FetchRwDesignerSets("gaming", "Gaming", 14));
                results.AddRange(FetchRwDesignerSets("cyberpunk", "Gaming", 10));
            }
            else if (category == "cute")
            {
                results.AddRange(FetchRwDesignerSets("cute", "Cute", 14));
                results.AddRange(FetchRwDesignerSets("pixel", "Pixel", 10));
            }
            else
            {
                // "hot": curated blend of top Neon/RGB, Anime, Gaming from RW-Designer + macOS/Bibata from GitHub
                results.AddRange(FetchRwDesignerSets("neon", "Neon / RGB", 10));
                results.AddRange(FetchRwDesignerSets("anime", "Anime", 8));
                results.AddRange(FetchRwDesignerSets("gaming", "Gaming", 8));
                results.AddRange(FetchGitHubPacks().Take(6));
            }

            // Deduplicate by Id
            var dedup = new List<CursorPackItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var it in results)
            {
                if (seen.Add(it.Id))
                    dedup.Add(it);
            }

            if (dedup.Count > 0)
            {
                lock (CacheLock) { _queryCache[cacheKey] = dedup; }
            }
            return SyncLocalFlags(dedup);
        }

        private static List<CursorPackItem> FetchRwDesignerSets(string keyword, string categoryLabel, int maxItems)
        {
            var list = new List<CursorPackItem>();
            try
            {
                string url = "https://www.rw-designer.com/cursor-library?search=" + Uri.EscapeDataString(keyword);
                using (var wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers["User-Agent"] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/125.0.0.0 Safari/537.36";
                    string html = wc.DownloadString(url);

                    // Match each cursor-set card: href="/cursor-set/<slug>" ... <img src="/cursor-teaser/<slug>.png" ... <span class="setname">Title</span>
                    var rx = new Regex(
                        "<a\\s+class=\"item\"\\s+href=\"/cursor-set/([a-zA-Z0-9\\-_]+)\"[^>]*>\\s*<img\\s+src=\"([^\"]+)\"[^>]*>\\s*<span\\s+class=\"setname\">([^<]+)</span>",
                        RegexOptions.IgnoreCase | RegexOptions.Singleline);

                    foreach (Match m in rx.Matches(html))
                    {
                        string slug = m.Groups[1].Value.Trim();
                        string thumbRel = m.Groups[2].Value.Trim();
                        string title = WebUtility.HtmlDecode(m.Groups[3].Value.Trim());
                        if (string.IsNullOrEmpty(slug) || string.IsNullOrEmpty(title)) continue;

                        string thumbUrl = thumbRel.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                            ? thumbRel
                            : ("https://www.rw-designer.com" + thumbRel);

                        list.Add(new CursorPackItem
                        {
                            Id = "rw_" + slug,
                            Name = title.Replace(" Cursors", "").Replace(" Cursor Set", "").Trim(),
                            Category = categoryLabel,
                            Source = "RW-Designer",
                            ThumbUrl = thumbUrl,
                            DownloadUrl = "https://www.rw-designer.com/cursor-downloadset/" + slug + ".zip",
                            MetaText = categoryLabel + " • RW-Designer",
                            AccentHex = GuessAccent(title + " " + categoryLabel)
                        });
                        if (list.Count >= maxItems) break;
                    }
                }
            }
            catch { }
            return list;
        }

        private static List<CursorPackItem> FetchGitHubPacks()
        {
            var results = new List<CursorPackItem>();
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            foreach (var src in GitHubRepos)
            {
                try
                {
                    using (var wc = new WebClient())
                    {
                        wc.Encoding = Encoding.UTF8;
                        wc.Headers["User-Agent"] = "TranHoaOSStudio/2.0";
                        wc.Headers["Accept"] = "application/vnd.github+json";
                        string json = wc.DownloadString("https://api.github.com/repos/" + src.Item1 + "/releases/latest");
                        var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                        if (root == null) continue;

                        string tag = root.ContainsKey("tag_name") && root["tag_name"] != null ? root["tag_name"].ToString() : "latest";
                        var assets = root.ContainsKey("assets") ? root["assets"] as object[] : null;
                        if (assets == null) continue;

                        int added = 0;
                        foreach (object ao in assets)
                        {
                            var a = ao as Dictionary<string, object>;
                            if (a == null) continue;
                            string fname = a.ContainsKey("name") && a["name"] != null ? a["name"].ToString() : "";
                            string url = a.ContainsKey("browser_download_url") && a["browser_download_url"] != null ? a["browser_download_url"].ToString() : "";
                            long size = a.ContainsKey("size") && a["size"] != null ? Convert.ToInt64(a["size"]) : 0;

                            if (!fname.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                            if (fname.IndexOf("windows", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            if (fname.IndexOf("Right-Windows", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            if (fname.IndexOf("lefthand", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                            string id = Path.GetFileNameWithoutExtension(fname);
                            results.Add(new CursorPackItem
                            {
                                Id = id,
                                Name = PrettyPackName(id),
                                Category = src.Item2,
                                Source = "GitHub",
                                DownloadUrl = url,
                                ThumbUrl = null,
                                MetaText = src.Item2 + " • " + FormatBytes(size) + " • " + tag,
                                AccentHex = GuessAccent(id) == "#0A84FF" ? src.Item3 : GuessAccent(id)
                            });
                            added++;
                            if (added >= 4) break;
                        }
                    }
                }
                catch { }
            }
            return results;
        }

        private static List<CursorPackItem> SyncLocalFlags(List<CursorPackItem> items)
        {
            var copy = new List<CursorPackItem>(items.Count);
            foreach (var it in items)
            {
                string local = Path.Combine(CursorsRootDir, SanitizeId(it.Id));
                bool hasLocal = Directory.Exists(local) && FindCursorFiles(local).Count > 0;
                copy.Add(new CursorPackItem
                {
                    Id = it.Id,
                    Name = it.Name,
                    Category = it.Category,
                    Source = it.Source,
                    DownloadUrl = it.DownloadUrl,
                    ThumbUrl = it.ThumbUrl,
                    MetaText = it.MetaText,
                    AccentHex = it.AccentHex,
                    IsLocal = hasLocal,
                    LocalDir = hasLocal ? local : null
                });
            }
            return copy;
        }

        public static string DownloadAndApply(CursorPackItem item, Action<int> onProgress = null)
        {
            if (item == null) return "Chưa chọn gói con trỏ.";
            string destDir = item.IsLocal && !string.IsNullOrEmpty(item.LocalDir)
                ? item.LocalDir
                : Path.Combine(CursorsRootDir, SanitizeId(item.Id));

            if (!Directory.Exists(destDir) || FindCursorFiles(destDir).Count == 0)
            {
                if (string.IsNullOrEmpty(item.DownloadUrl))
                    return "Không có link tải hợp lệ.";

                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
                string tmpZip = Path.Combine(CursorsRootDir, SanitizeId(item.Id) + ".zip.part");
                try
                {
                    if (File.Exists(tmpZip)) File.Delete(tmpZip);
                    using (var wc = new WebClient())
                    {
                        wc.Headers["User-Agent"] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/125.0.0.0 Safari/537.36";
                        if (onProgress != null)
                        {
                            var done = new System.Threading.ManualResetEventSlim(false);
                            Exception dlErr = null;
                            wc.DownloadProgressChanged += (s, e) => onProgress(e.ProgressPercentage);
                            wc.DownloadFileCompleted += (s, e) => { dlErr = e.Error; done.Set(); };
                            wc.DownloadFileAsync(new Uri(item.DownloadUrl), tmpZip);
                            done.Wait(60000);
                            if (dlErr != null) throw dlErr;
                        }
                        else
                        {
                            wc.DownloadFile(item.DownloadUrl, tmpZip);
                        }
                    }

                    if (Directory.Exists(destDir)) Directory.Delete(destDir, true);
                    Directory.CreateDirectory(destDir);
                    ZipFile.ExtractToDirectory(tmpZip, destDir);
                }
                catch (Exception ex)
                {
                    return "Lỗi tải gói con trỏ: " + ex.Message;
                }
                finally
                {
                    try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                }
            }

            return ApplyCursorFolder(destDir, item.Name);
        }

        public static string ImportLocalZip(string zipPath)
        {
            if (string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath))
                return "Không tìm thấy file .zip.";

            string id = SanitizeId(Path.GetFileNameWithoutExtension(zipPath));
            string destDir = Path.Combine(CursorsRootDir, id);
            try
            {
                if (Directory.Exists(destDir)) Directory.Delete(destDir, true);
                Directory.CreateDirectory(destDir);
                ZipFile.ExtractToDirectory(zipPath, destDir);
                if (FindCursorFiles(destDir).Count == 0)
                {
                    Directory.Delete(destDir, true);
                    return "File .zip không chứa file con trỏ (.cur / .ani).";
                }
                return ApplyCursorFolder(destDir, PrettyPackName(id));
            }
            catch (Exception ex)
            {
                return "Lỗi giải nén gói con trỏ: " + ex.Message;
            }
        }

        public static string DeleteLocalPack(CursorPackItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.LocalDir) || !Directory.Exists(item.LocalDir))
                return "Gói chưa tải trên máy.";
            try
            {
                Directory.Delete(item.LocalDir, true);
                return "Đã xóa gói con trỏ: " + item.Name;
            }
            catch (Exception ex)
            {
                return "Không thể xóa (đang được dùng? Hãy khôi phục mặc định trước): " + ex.Message;
            }
        }

        public static string ApplyCursorFolder(string rootDir, string schemeDisplayName)
        {
            if (!Directory.Exists(rootDir)) return "Thư mục con trỏ không tồn tại.";
            string targetDir = SelectBestVariantFolder(rootDir, GetCursorBaseSize());
            var files = Directory.GetFiles(targetDir)
                .Where(f => f.EndsWith(".cur", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".ani", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (files.Count == 0)
                return "Không tìm thấy file .cur/.ani trong gói này.";

            var mapping = MapCursorRoles(targetDir, files);
            if (!mapping.ContainsKey("Arrow"))
                mapping["Arrow"] = files[0];

            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(CursorsRegPath))
                {
                    if (key == null) return "Không mở được Registry Cursors.";
                    key.SetValue("", schemeDisplayName ?? Path.GetFileName(rootDir), RegistryValueKind.String);
                    key.SetValue("Scheme Source", 1, RegistryValueKind.DWord);

                    string[] allRoles = {
                        "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam",
                        "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW",
                        "SizeAll", "UpArrow", "Hand", "Pin", "Person"
                    };
                    foreach (string role in allRoles)
                    {
                        string file;
                        if (mapping.TryGetValue(role, out file) && File.Exists(file))
                            key.SetValue(role, file, RegistryValueKind.ExpandString);
                        else
                            key.SetValue(role, "", RegistryValueKind.ExpandString);
                    }
                }

                SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
                return "Đã áp dụng con trỏ: " + schemeDisplayName + " (" + mapping.Count + " trạng thái)!";
            }
            catch (Exception ex)
            {
                return "Lỗi áp dụng con trỏ: " + ex.Message;
            }
        }

        public static string ResetToDefault()
        {
            try
            {
                string sysCur = @"%SystemRoot%\cursors\";
                var defaults = new Dictionary<string, string>
                {
                    { "Arrow",       sysCur + "aero_arrow.cur" },
                    { "Help",        sysCur + "aero_helpsel.cur" },
                    { "AppStarting", sysCur + "aero_working.ani" },
                    { "Wait",        sysCur + "aero_busy.ani" },
                    { "Crosshair",   "" },
                    { "IBeam",       "" },
                    { "NWPen",       sysCur + "aero_pen.cur" },
                    { "No",          sysCur + "aero_unavail.cur" },
                    { "SizeNS",      sysCur + "aero_ns.cur" },
                    { "SizeWE",      sysCur + "aero_ew.cur" },
                    { "SizeNWSE",    sysCur + "aero_nwse.cur" },
                    { "SizeNESW",    sysCur + "aero_nesw.cur" },
                    { "SizeAll",     sysCur + "aero_move.cur" },
                    { "UpArrow",     sysCur + "aero_up.cur" },
                    { "Hand",        sysCur + "aero_link.cur" },
                    { "Pin",         sysCur + "aero_pin.cur" },
                    { "Person",      sysCur + "aero_person.cur" }
                };

                using (var key = Registry.CurrentUser.CreateSubKey(CursorsRegPath))
                {
                    if (key != null)
                    {
                        key.SetValue("", "Windows Default", RegistryValueKind.String);
                        key.SetValue("Scheme Source", 2, RegistryValueKind.DWord);
                        key.SetValue("CursorBaseSize", 32, RegistryValueKind.DWord);
                        foreach (var kv in defaults)
                            key.SetValue(kv.Key, kv.Value, RegistryValueKind.ExpandString);
                    }
                }
                SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
                return "Đã khôi phục con trỏ Windows 11 mặc định!";
            }
            catch (Exception ex)
            {
                return "Lỗi khôi phục con trỏ: " + ex.Message;
            }
        }

        public static ImageSource LoadCursorPreview(string packDir)
        {
            if (string.IsNullOrEmpty(packDir) || !Directory.Exists(packDir)) return null;
            try
            {
                string folder = SelectBestVariantFolder(packDir, 48);
                var files = Directory.GetFiles(folder, "*.cur").Concat(Directory.GetFiles(folder, "*.ani")).ToArray();
                if (files.Length == 0) return null;
                string arrow = files.FirstOrDefault(f =>
                {
                    string n = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                    return n == "pointer" || n == "arrow" || n == "normal" || n.Contains("normal") || n.Contains("arrow") || n.Contains("pointer");
                }) ?? files[0];

                IntPtr hIcon = LoadImage(IntPtr.Zero, arrow, 2 /* IMAGE_CURSOR */, 48, 48, 0x0010 /* LR_LOADFROMFILE */);
                if (hIcon == IntPtr.Zero) return null;
                try
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
            catch { return null; }
        }

        private static string SelectBestVariantFolder(string rootDir, int desiredSize)
        {
            var subDirs = Directory.GetDirectories(rootDir, "*", SearchOption.AllDirectories)
                .Where(d => Directory.GetFiles(d, "*.cur").Length > 0 || Directory.GetFiles(d, "*.ani").Length > 0)
                .ToList();

            if (Directory.GetFiles(rootDir, "*.cur").Length > 0 || Directory.GetFiles(rootDir, "*.ani").Length > 0)
                subDirs.Insert(0, rootDir);

            if (subDirs.Count == 0) return rootDir;
            if (subDirs.Count == 1) return subDirs[0];

            string pref = desiredSize >= 60 ? "extra" : (desiredSize >= 44 ? "large" : "regular");
            string match = subDirs.FirstOrDefault(d => Path.GetFileName(d).IndexOf(pref, StringComparison.OrdinalIgnoreCase) >= 0);
            if (match != null) return match;

            match = subDirs.FirstOrDefault(d => Path.GetFileName(d).IndexOf("regular", StringComparison.OrdinalIgnoreCase) >= 0);
            return match ?? subDirs[0];
        }

        private static Dictionary<string, string> MapCursorRoles(string folder, List<string> files)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            Func<string[], string> findBy = keys =>
            {
                foreach (string k in keys)
                {
                    string hit = files.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).Equals(k, StringComparison.OrdinalIgnoreCase));
                    if (hit != null) return hit;
                }
                foreach (string k in keys)
                {
                    string hit = files.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (hit != null) return hit;
                }
                return null;
            };

            var rules = new Dictionary<string, string[]>
            {
                { "Arrow",       new[] { "pointer", "normal", "arrow", "default", "select", "left_ptr" } },
                { "Help",        new[] { "help", "helpsel", "question" } },
                { "AppStarting", new[] { "work", "working", "appstarting", "progress", "background" } },
                { "Wait",        new[] { "busy", "wait", "watch", "loading" } },
                { "Crosshair",   new[] { "cross", "precision", "crosshair" } },
                { "IBeam",       new[] { "text", "ibeam", "beam", "xterm" } },
                { "NWPen",       new[] { "handwriting", "pen", "nwpen", "write" } },
                { "No",          new[] { "unavailiable", "unavailable", "unavail", "no", "not-allowed", "forbidden" } },
                { "SizeNS",      new[] { "vert", "vertical", "ns", "sizens", "v_double" } },
                { "SizeWE",      new[] { "horz", "horizontal", "ew", "we", "sizewe", "h_double" } },
                { "SizeNWSE",    new[] { "dng1", "dgn1", "nwse", "sizenwse", "diag1", "diagonal1", "diagonal 1" } },
                { "SizeNESW",    new[] { "dng2", "dgn2", "nesw", "sizenesw", "diag2", "diagonal2", "diagonal 2" } },
                { "SizeAll",     new[] { "move", "sizeall", "fleur", "all" } },
                { "UpArrow",     new[] { "alternate", "alt", "up", "uparrow" } },
                { "Hand",        new[] { "link", "hand", "pointer_hand" } },
                { "Pin",         new[] { "pin", "location" } },
                { "Person",      new[] { "person" } }
            };

            foreach (var r in rules)
            {
                string f = findBy(r.Value);
                if (!string.IsNullOrEmpty(f))
                    map[r.Key] = f;
            }
            return map;
        }

        private static List<string> FindCursorFiles(string dir)
        {
            try
            {
                return Directory.GetFiles(dir, "*.cur", SearchOption.AllDirectories)
                    .Concat(Directory.GetFiles(dir, "*.ani", SearchOption.AllDirectories))
                    .ToList();
            }
            catch { return new List<string>(); }
        }

        private static string SanitizeId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "cursor_pack";
            var sb = new StringBuilder();
            foreach (char c in id)
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }

        private static string PrettyPackName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Cursor Pack";
            string s = id.Replace("rw_", "").Replace("-Windows", "").Replace("_windows", "").Replace("-windows", "")
                         .Replace("_", " ").Replace("-", " ").Trim();
            return s;
        }

        private static string GuessAccent(string id)
        {
            string l = (id ?? "").ToLowerInvariant();
            if (l.Contains("neon") || l.Contains("cyan") || l.Contains("cyber")) return "#00E5FF";
            if (l.Contains("amber") || l.Contains("orange")) return "#FF9F0A";
            if (l.Contains("ice") || l.Contains("white") || l.Contains("light")) return "#E5E5EA";
            if (l.Contains("blue")) return "#0A84FF";
            if (l.Contains("red") || l.Contains("rose") || l.Contains("pink") || l.Contains("anime")) return "#FF375F";
            if (l.Contains("green") || l.Contains("mint") || l.Contains("rgb")) return "#30D158";
            if (l.Contains("yellow") || l.Contains("gold")) return "#FFD60A";
            if (l.Contains("purple") || l.Contains("violet") || l.Contains("gaming")) return "#BF5AF2";
            return "#0A84FF";
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "Web";
            if (bytes >= 1048576) return (bytes / 1048576.0).ToString("F1") + " MB";
            return Math.Max(1, bytes / 1024) + " KB";
        }

        private static string FormatDirSize(string dir)
        {
            try
            {
                long total = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
                return FormatBytes(total);
            }
            catch { return "Local"; }
        }
    }
}
