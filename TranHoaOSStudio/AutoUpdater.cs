using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace TranHoaOSStudio
{
    internal sealed class UpdateCheckResult
    {
        public bool HasUpdate { get; set; }
        public string LatestVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string Message { get; set; }
    }

    /// <summary>
    /// Lightweight GitHub Releases Auto-Updater for TranHoaOS Studio.
    /// Reads optional custom repo from %LOCALAPPDATA%\TranHoaOSStudio\updater.ini.
    /// </summary>
    internal static class AutoUpdater
    {
        public const string CurrentVersion = "v3.1.0";
        private const string DefaultRepo = "hoaptdt2005-glitch/TranHoaOS-Studio";

        private static string GetRepoSlug()
        {
            try
            {
                string p = Path.Combine(AppPaths.LocalDataDir, "updater.ini");
                if (File.Exists(p))
                {
                    string s = File.ReadAllText(p, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(s) && s.Contains("/")) return s;
                }
            }
            catch { }
            return DefaultRepo;
        }

        public static UpdateCheckResult CheckForUpdate()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
                string repo = GetRepoSlug();
                using (var wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers["User-Agent"] = "TranHoaOSStudio/" + CurrentVersion;
                    wc.Headers["Accept"] = "application/vnd.github+json";
                    string json = wc.DownloadString("https://api.github.com/repos/" + repo + "/releases/latest");
                    var ser = new JavaScriptSerializer();
                    var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (root == null) return new UpdateCheckResult { Message = "Không đọc được thông tin phiên bản." };

                    string tag = root.ContainsKey("tag_name") && root["tag_name"] != null ? root["tag_name"].ToString().Trim() : CurrentVersion;
                    string dlUrl = null;
                    var assets = root.ContainsKey("assets") ? root["assets"] as object[] : null;
                    if (assets != null)
                    {
                        foreach (object ao in assets)
                        {
                            var a = ao as Dictionary<string, object>;
                            if (a == null) continue;
                            string name = a.ContainsKey("name") && a["name"] != null ? a["name"].ToString() : "";
                            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            {
                                dlUrl = a.ContainsKey("browser_download_url") && a["browser_download_url"] != null ? a["browser_download_url"].ToString() : null;
                                break;
                            }
                        }
                    }

                    bool newer = IsVersionNewer(tag, CurrentVersion);
                    return new UpdateCheckResult
                    {
                        HasUpdate = newer && !string.IsNullOrEmpty(dlUrl),
                        LatestVersion = tag,
                        DownloadUrl = dlUrl,
                        Message = newer
                            ? ("Có bản mới " + tag + "! Đang tải bộ cài cập nhật...")
                            : ("Bạn đang dùng phiên bản mới nhất (" + CurrentVersion + ").")
                    };
                }
            }
            catch (WebException ex)
            {
                var resp = ex.Response as HttpWebResponse;
                if (resp != null && resp.StatusCode == HttpStatusCode.NotFound)
                    return new UpdateCheckResult { Message = "Bạn đang dùng bản mới nhất " + CurrentVersion + " (chưa có release mới hơn)." };
                return new UpdateCheckResult { Message = "Không thể kết nối kiểm tra cập nhật: " + ex.Message };
            }
            catch (Exception ex)
            {
                return new UpdateCheckResult { Message = "Lỗi kiểm tra cập nhật: " + ex.Message };
            }
        }

        public static string DownloadAndLaunchUpdate(string url, string tag)
        {
            if (string.IsNullOrEmpty(url)) return "Không có link tải bản cập nhật.";
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
                string tmpExe = Path.Combine(Path.GetTempPath(), "TranHoaOS_Studio_Setup_" + tag + ".exe");
                using (var wc = new WebClient())
                {
                    wc.Headers["User-Agent"] = "TranHoaOSStudio/" + CurrentVersion;
                    wc.DownloadFile(url, tmpExe);
                }
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + tmpExe + "\""));
                return "Đã tải xong bản " + tag + " và mở trình cập nhật!";
            }
            catch (Exception ex)
            {
                return "Lỗi tải bản cập nhật: " + ex.Message;
            }
        }

        private static bool IsVersionNewer(string remoteTag, string localTag)
        {
            Version vr, vl;
            if (Version.TryParse((remoteTag ?? "").TrimStart('v', 'V'), out vr) &&
                Version.TryParse((localTag ?? "").TrimStart('v', 'V'), out vl))
                return vr > vl;
            return false;
        }
    }
}
