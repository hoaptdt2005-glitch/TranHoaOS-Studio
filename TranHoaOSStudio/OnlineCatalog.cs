using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace TranHoaOSStudio
{
    internal sealed class CatalogItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Meta { get; set; }
        public string Source { get; set; }
        public string ThumbUrl { get; set; }
        public string PreviewUrl { get; set; }
        public string DownloadUrl { get; set; }
        public string Kind { get; set; } // "wallpaper" or "bootvideo"
    }

    /// <summary>
    /// Tracks user's most-viewed/downloaded styles locally to power personalized Home Feed recommendations.
    /// </summary>
    internal static class TasteTracker
    {
        private static string TastePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TranHoaOSStudio",
                    "taste.ini");
            }
        }

        public static void RecordInterest(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return;
            string clean = tag.Trim().ToLowerInvariant();
            if (clean.Length < 2 || clean.Length > 32) return;

            var counts = LoadCounts();
            int cur;
            counts[clean] = counts.TryGetValue(clean, out cur) ? (cur + 1) : 1;
            SaveCounts(counts);
        }

        public static List<string> GetTopRecommendations(int maxCount = 5)
        {
            var counts = LoadCounts();
            var top = counts.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).Take(maxCount).ToList();
            string[] defaults = { "cyberpunk", "dark minimal", "anime", "scifi", "nature 4k", "hacker" };
            foreach (string d in defaults)
            {
                if (top.Count >= maxCount) break;
                if (!top.Contains(d)) top.Add(d);
            }
            return top;
        }

        private static Dictionary<string, int> LoadCounts()
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(TastePath)) return map;
            foreach (string line in File.ReadAllLines(TastePath, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                int v;
                if (int.TryParse(line.Substring(eq + 1).Trim(), out v))
                    map[line.Substring(0, eq).Trim()] = v;
            }
            return map;
        }

        private static void SaveCounts(Dictionary<string, int> map)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(TastePath));
            var lines = map.OrderByDescending(kv => kv.Value).Take(20).Select(kv => kv.Key + "=" + kv.Value).ToArray();
            File.WriteAllLines(TastePath, lines, new UTF8Encoding(false));
        }
    }

    internal sealed class ArchiveVideoUrls
    {
        public string PreviewUrl { get; set; }
        public string DownloadUrl { get; set; }
    }

    internal static class OnlineCatalog
    {
        private static readonly Dictionary<string, ArchiveVideoUrls> ArchiveCache =
            new Dictionary<string, ArchiveVideoUrls>(StringComparer.OrdinalIgnoreCase);
        private static readonly object ArchiveCacheLock = new object();

        static OnlineCatalog()
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
            ServicePointManager.DefaultConnectionLimit = 16;
            ServicePointManager.Expect100Continue = false;
        }

        /// <summary>
        /// Default Home Feed: Latest trending 4K wallpapers (NO forced 'anime' query!) + Bing UHD Daily.
        /// </summary>
        public static List<CatalogItem> FetchHomeFeed(int page = 1)
        {
            var items = new List<CatalogItem>();
            if (page == 1)
            {
                try { items.AddRange(FetchBingUhdDaily(4)); } catch { }
            }
            try { items.AddRange(SearchWallhaven("", page, "hot")); } catch { }
            return items;
        }

        public static List<CatalogItem> SearchWallhaven(string query, int page = 1, string sorting = "toplist")
        {
            var results = new List<CatalogItem>();
            int safePage = Math.Max(1, page);
            string qPart = string.IsNullOrWhiteSpace(query)
                ? ""
                : ("q=" + Uri.EscapeDataString(query.Trim()) + "&");
            string sortVal = string.IsNullOrWhiteSpace(query) ? sorting : "relevance";
            string url = "https://wallhaven.cc/api/v1/search?" + qPart + "ratios=16x9&purity=100&sorting=" + sortVal + "&page=" + safePage;

            string json = FetchJson(url);
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("data")) return results;

            var data = root["data"] as object[];
            if (data == null) return results;

            for (int i = 0; i < data.Length; i++)
            {
                var d = data[i] as Dictionary<string, object>;
                if (d == null) continue;
                var thumbs = d.ContainsKey("thumbs") ? d["thumbs"] as Dictionary<string, object> : null;
                string id = GetStr(d, "id");
                string res = GetStr(d, "resolution");
                string path = GetStr(d, "path");
                string small = thumbs != null ? GetStr(thumbs, "small") : "";
                string large = thumbs != null ? GetStr(thumbs, "large") : "";

                if (!string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(small))
                {
                    results.Add(new CatalogItem
                    {
                        Id = "wh_" + id,
                        Title = "Wallhaven #" + id,
                        Meta = res + "  •  16:9",
                        Source = "Wallhaven 4K",
                        ThumbUrl = small,
                        PreviewUrl = !string.IsNullOrEmpty(large) ? large : path,
                        DownloadUrl = path,
                        Kind = "wallpaper"
                    });
                }
            }
            return results;
        }

        public static List<CatalogItem> SearchKonachan(string query, int page = 1)
        {
            var results = new List<CatalogItem>();
            int safePage = Math.Max(1, page);
            string tags = "rating:safe width:>=1920";
            if (!string.IsNullOrWhiteSpace(query))
                tags += " " + query.Trim().Replace(' ', '_');

            string url = "https://konachan.net/post.json?limit=24&page=" + safePage + "&tags=" + Uri.EscapeDataString(tags);
            string json = FetchJson(url);
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var arr = ser.DeserializeObject(json) as object[];
            if (arr == null) return results;

            for (int i = 0; i < arr.Length; i++)
            {
                var p = arr[i] as Dictionary<string, object>;
                if (p == null) continue;
                string id = GetStr(p, "id");
                string w = GetStr(p, "width");
                string h = GetStr(p, "height");
                string thumb = GetStr(p, "preview_url");
                string sample = GetStr(p, "sample_url");
                string full = GetStr(p, "file_url");
                if (string.IsNullOrEmpty(full) || string.IsNullOrEmpty(thumb)) continue;

                results.Add(new CatalogItem
                {
                    Id = "kc_" + id,
                    Title = "Konachan Art #" + id,
                    Meta = w + "x" + h + "  •  Anime HD/4K",
                    Source = "Konachan 4K",
                    ThumbUrl = thumb,
                    PreviewUrl = !string.IsNullOrEmpty(sample) ? sample : full,
                    DownloadUrl = full,
                    Kind = "wallpaper"
                });
            }
            return results;
        }

        public static List<CatalogItem> FetchBingUhdDaily(int count = 8)
        {
            var results = new List<CatalogItem>();
            string url = "https://www.bing.com/HPImageArchive.aspx?format=js&idx=0&n=" + count + "&mkt=en-US";
            string json = FetchJson(url);
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("images")) return results;

            var imgs = root["images"] as object[];
            if (imgs == null) return results;

            for (int i = 0; i < imgs.Length; i++)
            {
                var im = imgs[i] as Dictionary<string, object>;
                if (im == null) continue;
                string urlBase = GetStr(im, "urlbase");
                string title = GetStr(im, "title");
                string date = GetStr(im, "startdate");
                if (string.IsNullOrEmpty(urlBase)) continue;

                string thumb = "https://www.bing.com" + urlBase + "_640x360.jpg";
                string preview = "https://www.bing.com" + urlBase + "_1920x1080.jpg";
                string uhd = "https://www.bing.com" + urlBase + "_UHD.jpg";

                results.Add(new CatalogItem
                {
                    Id = "bing_" + date,
                    Title = string.IsNullOrEmpty(title) ? ("Bing UHD " + date) : title,
                    Meta = "3840x2160 UHD  •  Mới hôm nay",
                    Source = "Bing UHD Daily",
                    ThumbUrl = thumb,
                    PreviewUrl = preview,
                    DownloadUrl = uhd,
                    Kind = "wallpaper"
                });
            }
            return results;
        }

        public static List<CatalogItem> SearchLiveWallpapers4K(string query, int page = 1)
        {
            var results = new List<CatalogItem>();
            int safePage = Math.Max(1, page);
            string qExpr = "mediatype:movies AND (title:(\"live wallpaper\") OR title:(\"animated wallpaper\") OR title:(\"wallpaper engine\") OR subject:(\"live wallpaper\"))";
            if (!string.IsNullOrWhiteSpace(query))
                qExpr += " AND (" + query.Trim() + ")";

            string url = "https://archive.org/advancedsearch.php?q=" + Uri.EscapeDataString(qExpr)
                       + "&fl[]=identifier&fl[]=title&sort[]=downloads+desc&rows=24&page=" + safePage + "&output=json";

            string json = FetchJson(url);
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("response")) return results;

            var resp = root["response"] as Dictionary<string, object>;
            var docs = (resp != null && resp.ContainsKey("docs")) ? resp["docs"] as object[] : null;
            if (docs == null) return results;

            for (int i = 0; i < docs.Length; i++)
            {
                var d = docs[i] as Dictionary<string, object>;
                if (d == null) continue;
                string id = GetStr(d, "identifier");
                string title = GetStr(d, "title");
                if (string.IsNullOrEmpty(id)) continue;

                results.Add(new CatalogItem
                {
                    Id = id,
                    Title = string.IsNullOrEmpty(title) ? id : title,
                    Meta = "MP4 Live Wallpaper • HD/4K",
                    Source = "Nền động 4K",
                    ThumbUrl = "https://archive.org/services/img/" + Uri.EscapeDataString(id),
                    PreviewUrl = id,
                    DownloadUrl = id,
                    Kind = "online_livewall"
                });
            }
            return results;
        }

        public static ArchiveVideoUrls ResolveArchiveUrls(string identifier)
        {
            if (string.IsNullOrEmpty(identifier)) return null;
            lock (ArchiveCacheLock)
            {
                ArchiveVideoUrls cached;
                if (ArchiveCache.TryGetValue(identifier, out cached)) return cached;
            }

            string url = "https://archive.org/metadata/" + Uri.EscapeDataString(identifier) + "/files";
            string json = FetchJson(url);
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("result")) return null;

            var files = root["result"] as object[];
            if (files == null) return null;

            string bestMp4 = null;
            long bestScore = -1;
            string lightIa = null;
            string smallestMp4 = null;
            long smallestSize = long.MaxValue;

            foreach (var obj in files)
            {
                var f = obj as Dictionary<string, object>;
                if (f == null) continue;
                string name = GetStr(f, "name");
                if (!name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) continue;

                long size = 0;
                long.TryParse(GetStr(f, "size"), out size);

                if (name.EndsWith(".ia.mp4", StringComparison.OrdinalIgnoreCase))
                {
                    if (lightIa == null) lightIa = name;
                    continue;
                }

                if (size > 0 && size < smallestSize)
                {
                    smallestSize = size;
                    smallestMp4 = name;
                }

                long score = size;
                if (name.IndexOf("4K", StringComparison.OrdinalIgnoreCase) >= 0) score += 200000000;
                else if (name.IndexOf("1080", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("FHD", StringComparison.OrdinalIgnoreCase) >= 0) score += 100000000;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMp4 = name;
                }
            }

            string dlFile = bestMp4 ?? lightIa;
            if (string.IsNullOrEmpty(dlFile)) return null;
            string pvFile = lightIa ?? smallestMp4 ?? dlFile;
            string prefix = "https://archive.org/download/" + Uri.EscapeDataString(identifier) + "/";

            var res = new ArchiveVideoUrls
            {
                PreviewUrl = prefix + Uri.EscapeDataString(pvFile),
                DownloadUrl = prefix + Uri.EscapeDataString(dlFile)
            };
            lock (ArchiveCacheLock) { ArchiveCache[identifier] = res; }
            return res;
        }

        public static string ResolveArchivePreviewUrl(string identifier)
        {
            var r = ResolveArchiveUrls(identifier);
            return r != null ? r.PreviewUrl : null;
        }

        public static string ResolveArchiveMp4Url(string identifier)
        {
            var r = ResolveArchiveUrls(identifier);
            return r != null ? r.DownloadUrl : null;
        }

        public static List<CatalogItem> SearchSteamDeckRepo(string query, int page = 1)
        {
            var results = new List<CatalogItem>();
            int safePage = Math.Max(1, page);
            string url = string.IsNullOrWhiteSpace(query)
                ? ("https://steamdeckrepo.com/api/posts?sort=date&page=" + safePage)
                : ("https://steamdeckrepo.com/api/posts?search=" + Uri.EscapeDataString(query.Trim()) + "&sort=likes&page=" + safePage);

            string json = FetchJson(url);
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("posts")) return results;

            var posts = root["posts"] as object[];
            if (posts == null) return results;

            for (int i = 0; i < posts.Length; i++)
            {
                var p = posts[i] as Dictionary<string, object>;
                if (p == null) continue;
                string id = GetStr(p, "id");
                string title = GetStr(p, "title");
                string likes = GetStr(p, "likes");
                string video = GetStr(p, "video");
                string thumb = GetStr(p, "thumbnail");

                if (!string.IsNullOrEmpty(video))
                {
                    results.Add(new CatalogItem
                    {
                        Id = "sdr_" + id,
                        Title = string.IsNullOrEmpty(title) ? ("Boot Video #" + id) : title,
                        Meta = likes + " likes  •  WebM Studio",
                        Source = "SteamDeckRepo",
                        ThumbUrl = thumb,
                        PreviewUrl = video,
                        DownloadUrl = video,
                        Kind = "bootvideo"
                    });
                }
            }
            return results;
        }

        /// <summary>
        /// Lists all locally downloaded wallpapers (LiteWall\wallpapers) and Boot Videos (BootIntro\videos)
        /// so the user can apply or delete them directly inside the app.
        /// </summary>
        public static List<CatalogItem> ListLocalDownloadedLibrary()
        {
            var results = new List<CatalogItem>();

            string wallDir = AppPaths.WallpapersDir;
            if (Directory.Exists(wallDir))
            {
                foreach (string f in Directory.GetFiles(wallDir))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".bmp" && ext != ".mp4" && ext != ".wmv" && ext != ".mov")
                        continue;
                    var fi = new FileInfo(f);
                    bool isVid = (ext == ".mp4" || ext == ".wmv" || ext == ".mov");
                    string vidThumb = f + ".jpg";
                    results.Add(new CatalogItem
                    {
                        Id = Path.GetFileNameWithoutExtension(f),
                        Title = Path.GetFileName(f),
                        Meta = string.Format("{0:F1} MB  •  {1}", fi.Length / (1024.0 * 1024.0), isVid ? "Video Nền động" : "Ảnh 4K"),
                        Source = "Đã tải (Nền)",
                        ThumbUrl = isVid ? (File.Exists(vidThumb) ? vidThumb : "") : f,
                        PreviewUrl = f,
                        DownloadUrl = f,
                        Kind = isVid ? "local_livewall" : "local_wallpaper"
                    });
                }
            }

            string bootDir = AppPaths.BootVideosDir;
            if (Directory.Exists(bootDir))
            {
                foreach (string f in Directory.GetFiles(bootDir))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".webm" && ext != ".mp4") continue;
                    var fi = new FileInfo(f);
                    string thumb = f + ".jpg";
                    results.Add(new CatalogItem
                    {
                        Id = Path.GetFileNameWithoutExtension(f),
                        Title = Path.GetFileNameWithoutExtension(f).Replace("_", " "),
                        Meta = string.Format("{0:F1} MB  •  Video Boot", fi.Length / (1024.0 * 1024.0)),
                        Source = "Đã tải (Boot)",
                        ThumbUrl = File.Exists(thumb) ? thumb : "",
                        PreviewUrl = f,
                        DownloadUrl = f,
                        Kind = "local_bootvideo"
                    });
                }
            }

            return results;
        }

        public static string DeleteLocalItem(CatalogItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.DownloadUrl)) return "Không tìm thấy file.";
            try
            {
                if (File.Exists(item.DownloadUrl)) File.Delete(item.DownloadUrl);
                string thumb = item.DownloadUrl + ".jpg";
                if (File.Exists(thumb)) File.Delete(thumb);
                return "Đã xóa: " + item.Title;
            }
            catch (Exception ex)
            {
                return "Không xóa được (đang được phát): " + ex.Message;
            }
        }

        public static List<CatalogItem> SearchNasaSpace(string query, int page = 1)
        {
            var results = new List<CatalogItem>();
            int safePage = Math.Max(1, page);
            string q = string.IsNullOrWhiteSpace(query) ? "nebula galaxy space" : query.Trim();
            string url = "https://images-api.nasa.gov/search?q=" + Uri.EscapeDataString(q) + "&media_type=image&page=" + safePage;

            string json = FetchJson(url);
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = ser.DeserializeObject(json) as Dictionary<string, object>;
            var col = (root != null && root.ContainsKey("collection")) ? root["collection"] as Dictionary<string, object> : null;
            var items = (col != null && col.ContainsKey("items")) ? col["items"] as object[] : null;
            if (items == null) return results;

            int limit = Math.Min(24, items.Length);
            for (int i = 0; i < limit; i++)
            {
                var it = items[i] as Dictionary<string, object>;
                if (it == null) continue;
                var dataArr = it.ContainsKey("data") ? it["data"] as object[] : null;
                var linkArr = it.ContainsKey("links") ? it["links"] as object[] : null;
                if (dataArr == null || dataArr.Length == 0 || linkArr == null || linkArr.Length == 0) continue;

                var d0 = dataArr[0] as Dictionary<string, object>;
                var l0 = linkArr[0] as Dictionary<string, object>;
                if (d0 == null || l0 == null) continue;

                string id = GetStr(d0, "nasa_id");
                string title = GetStr(d0, "title");
                string thumb = GetStr(l0, "href");
                if (string.IsNullOrEmpty(thumb)) continue;
                // NASA ~orig.jpg or ~large.jpg provides crisp HD/4K photo
                string full = thumb.Replace("~thumb.jpg", "~large.jpg");

                results.Add(new CatalogItem
                {
                    Id = "nasa_" + id.Replace("/", "_").Replace(" ", "_"),
                    Title = string.IsNullOrEmpty(title) ? ("NASA " + id) : title,
                    Meta = "NASA Deep Space HD/4K",
                    Source = "NASA Space",
                    ThumbUrl = thumb,
                    PreviewUrl = full,
                    DownloadUrl = full,
                    Kind = "wallpaper"
                });
            }
            return results;
        }

        public static string DownloadToFolder(string url, string folder, string fileName, Action<int, long, long> onProgress = null)
        {
            Directory.CreateDirectory(folder);
            string dest = Path.Combine(folder, fileName);
            if (File.Exists(dest) && new FileInfo(dest).Length > 10240)
                return dest;

            string tmp = dest + ".part";
            bool multiOk = false;

            // Try 6-connection parallel HTTP Range download for files >= 2 MB (3-5x faster on archive.org)
            try
            {
                long totalLen = -1;
                bool acceptRanges = false;
                string finalUrl = url;
                var headReq = (HttpWebRequest)WebRequest.Create(url);
                headReq.Method = "HEAD";
                headReq.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) TranHoaOSStudio/2.0";
                headReq.AllowAutoRedirect = true;
                headReq.Timeout = 10000;
                using (var headResp = (HttpWebResponse)headReq.GetResponse())
                {
                    totalLen = headResp.ContentLength;
                    string ar = headResp.Headers["Accept-Ranges"] ?? "";
                    acceptRanges = ar.IndexOf("bytes", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (headResp.ResponseUri != null) finalUrl = headResp.ResponseUri.AbsoluteUri;
                }

                if (acceptRanges && totalLen >= 2 * 1024 * 1024)
                {
                    DownloadMultiPart(finalUrl, tmp, totalLen, 6, onProgress);
                    multiOk = true;
                }
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }

            if (!multiOk)
            {
                using (var wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) TranHoaOSStudio/2.0";
                    if (onProgress != null)
                    {
                        int lastPct = -1;
                        wc.DownloadProgressChanged += (s, e) =>
                        {
                            if (e.ProgressPercentage != lastPct && (e.ProgressPercentage % 4 == 0 || e.ProgressPercentage == 100))
                            {
                                lastPct = e.ProgressPercentage;
                                onProgress(e.ProgressPercentage, e.BytesReceived, e.TotalBytesToReceive);
                            }
                        };
                        var done = new System.Threading.ManualResetEventSlim(false);
                        Exception err = null;
                        wc.DownloadFileCompleted += (s, e) => { err = e.Error; done.Set(); };
                        wc.DownloadFileAsync(new Uri(url), tmp);
                        done.Wait();
                        if (err != null) { try { File.Delete(tmp); } catch { } throw err; }
                    }
                    else
                    {
                        wc.DownloadFile(url, tmp);
                    }
                }
            }

            if (File.Exists(dest)) File.Delete(dest);
            File.Move(tmp, dest);
            return dest;
        }

        private static void DownloadMultiPart(string url, string destTmp, long totalLen, int parts, Action<int, long, long> onProgress)
        {
            long chunkSize = totalLen / parts;
            long received = 0;
            int lastPct = -1;
            object progLock = new object();
            string[] partFiles = new string[parts];
            Exception firstErr = null;
            var threads = new System.Threading.Thread[parts];

            for (int i = 0; i < parts; i++)
            {
                int idx = i;
                long start = idx * chunkSize;
                long end = (idx == parts - 1) ? (totalLen - 1) : (start + chunkSize - 1);
                partFiles[idx] = destTmp + ".c" + idx;

                threads[idx] = new System.Threading.Thread(() =>
                {
                    try
                    {
                        var req = (HttpWebRequest)WebRequest.Create(url);
                        req.Method = "GET";
                        req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) TranHoaOSStudio/2.0";
                        req.AllowAutoRedirect = true;
                        req.Timeout = 20000;
                        req.ReadWriteTimeout = 25000;
                        req.AddRange(start, end);

                        using (var resp = (HttpWebResponse)req.GetResponse())
                        using (var rs = resp.GetResponseStream())
                        using (var fs = new FileStream(partFiles[idx], FileMode.Create, FileAccess.Write, FileShare.None, 65536))
                        {
                            byte[] buf = new byte[65536];
                            int n;
                            while ((n = rs.Read(buf, 0, buf.Length)) > 0)
                            {
                                if (firstErr != null) return;
                                fs.Write(buf, 0, n);
                                long nowRec = System.Threading.Interlocked.Add(ref received, n);
                                if (onProgress != null)
                                {
                                    int pct = (int)Math.Min(100, (nowRec * 100L) / totalLen);
                                    lock (progLock)
                                    {
                                        if (pct != lastPct && (pct % 3 == 0 || pct == 100))
                                        {
                                            lastPct = pct;
                                            onProgress(pct, nowRec, totalLen);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Threading.Interlocked.CompareExchange(ref firstErr, ex, null);
                    }
                }) { IsBackground = true };
                threads[idx].Start();
            }

            for (int i = 0; i < parts; i++) threads[i].Join();

            if (firstErr != null)
            {
                for (int i = 0; i < parts; i++) { try { if (File.Exists(partFiles[i])) File.Delete(partFiles[i]); } catch { } }
                throw firstErr;
            }

            using (var outFs = new FileStream(destTmp, FileMode.Create, FileAccess.Write, FileShare.None, 131072))
            {
                byte[] buf = new byte[131072];
                for (int i = 0; i < parts; i++)
                {
                    using (var inFs = new FileStream(partFiles[i], FileMode.Open, FileAccess.Read, FileShare.Read, 131072))
                    {
                        int n;
                        while ((n = inFs.Read(buf, 0, buf.Length)) > 0) outFs.Write(buf, 0, n);
                    }
                    try { File.Delete(partFiles[i]); } catch { }
                }
            }
        }

        private static string FetchJson(string url)
        {
            using (var wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) TranHoaOSStudio/1.0";
                return wc.DownloadString(url);
            }
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            object v;
            return (d.TryGetValue(key, out v) && v != null) ? v.ToString() : string.Empty;
        }
    }
}
