using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SteelStructureSuite.Services.Settings
{
    /// <summary>单个 Release 的展示信息（纯文本条目）。</summary>
    public sealed class NoticeUpdateInfo
    {
        public string Version = "";
        public string ReleasedAt = "";
        public string Title = "";
        public List<string> Notes = new List<string>();
        public string DownloadUrl = "";
        public string NotesUrl = "";
    }

    public sealed class NoticeConfig
    {
        public string AppName = "";
        public string ProductSlug = "";
        public string Repo = "";
        public string Subtitle = "";
        public string Description = "";
        public string CurrentVersion = "";
        public string GiteeUrl = "";
        public string BaiduUrl = "https://pan.baidu.com/s/1iJSH0z4QNAA484NPdoNZqA?pwd=dnwm";
        public string LicenseName = "GPL-3.0 License";
        public string LicenseUrl = "https://www.gnu.org/licenses/gpl-3.0.html";
        public string Author = "zly258 (zhangly1403)";
        public string Email = "zhangly1403@qq.com";
        public string QrPath = "";
        public string SponsorUrl = "https://ifdian.net/order/create?user_id=3db8e630e6dc11f1b37452540025c377";
        public string CreatorUrl = "https://ifdian.net/a/zhangly1403";
    }

    /// <summary>
    /// 启动提示服务核心纯逻辑（无 WPF / CAD 宿主依赖，兼容 net48 / net8，可供无头单元测试直接链接编译）。
    /// </summary>
    public static partial class StartupNotice
    {
        public const string SponsorDontShowKey = "sponsor_dont_show";
        public const string UpdateCheckEnabledKey = "update_check_enabled";
        public const string LastSponsorShownKey = "last_sponsor_shown_utc";
        public const string LastCheckKey = "last_update_check_utc";
        public const string SkippedVersionKey = "skipped_version";
        public const string LastNotifiedVersionKey = "last_update_notified_version";
        public const string LastNotifiedUtcKey = "last_update_notified_utc";

        internal const long SponsorIntervalSeconds = 7L * 86400L;
        internal const long CheckCacheSeconds = 24L * 3600L;
        internal const long UpdateRepromptSeconds = 24L * 3600L;

        public static NoticeConfig Config = new NoticeConfig();
        private static readonly object SyncRoot = new object();

        /// <summary>仅供无头单元测试重定向状态目录，避免读写用户真实 %AppData%。</summary>
        internal static string StateFolderOverride { get; set; }

        // ---------- 状态读写（所有调用均在 SyncRoot 锁内执行） ----------
        private static string StateFolder
        {
            get
            {
                if (!string.IsNullOrEmpty(StateFolderOverride))
                    return StateFolderOverride;
                string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(root, string.IsNullOrEmpty(Config.ProductSlug) ? Config.AppName : Config.ProductSlug);
            }
        }

        private static string StateFile { get { return Path.Combine(StateFolder, "startup-notice.json"); } }

        private static Dictionary<string, string> LoadStateUnlocked()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string file = StateFile;
                if (!File.Exists(file)) return map;
                string json = File.ReadAllText(file, Encoding.UTF8);
                foreach (Match m in Regex.Matches(json, "\"([^\"]+)\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
                {
                    map[m.Groups[1].Value] = Unescape(m.Groups[2].Value);
                }
            }
            catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[StartupNotice.Core] " + exSilent1.Message); }
            return map;
        }

        private static void SaveStateUnlocked(Dictionary<string, string> map)
        {
            try
            {
                string folder = StateFolder;
                string file = StateFile;
                Directory.CreateDirectory(folder);
                var sb = new StringBuilder();
                sb.Append("{\n");
                bool first = true;
                foreach (var kv in map)
                {
                    if (!first) sb.Append(",\n");
                    first = false;
                    sb.Append("  \"").Append(Escape(kv.Key)).Append("\": \"").Append(Escape(kv.Value ?? "")).Append('"');
                }
                sb.Append("\n}\n");
                string content = sb.ToString();
                var encoding = new UTF8Encoding(false);
                string tempFile = file + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
                File.WriteAllText(tempFile, content, encoding);
                if (File.Exists(file))
                {
                    // 多开 CAD 并发写入时使用 File.Replace 原子替换（短重试），失败再回退 File.Copy。
                    bool replaced = false;
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        try
                        {
                            File.Replace(tempFile, file, null, ignoreMetadataErrors: true);
                            replaced = true;
                            break;
                        }
                        catch (IOException)
                        {
                            System.Threading.Thread.Sleep(20);
                        }
                    }
                    if (!replaced)
                    {
                        File.Copy(tempFile, file, true);
                        try { File.Delete(tempFile); } catch (System.Exception exSilent2) { System.Diagnostics.Trace.TraceWarning("[StartupNotice.Core] " + exSilent2.Message); }
                    }
                }
                else
                {
                    File.Move(tempFile, file);
                }
            }
            catch
            {
                try { File.Delete(StateFile + ".tmp"); } catch (System.Exception exSilent3) { System.Diagnostics.Trace.TraceWarning("[StartupNotice.Core] " + exSilent3.Message); }
            }
        }

        private static string Escape(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
        }

        private static string Unescape(string s)
        {
            if (s == null) return "";
            return s.Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        private static string GetStr(Dictionary<string, string> map, string key, string fallback)
        {
            string v;
            return map.TryGetValue(key, out v) && v != null ? v : fallback;
        }

        private static bool GetBool(Dictionary<string, string> map, string key, bool fallback)
        {
            string v = GetStr(map, key, null);
            if (v == null) return fallback;
            return v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1";
        }

        private static long GetLong(Dictionary<string, string> map, string key)
        {
            long n;
            return long.TryParse(GetStr(map, key, "0"), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        public static string GetStateFilePath()
        {
            lock (SyncRoot)
            {
                return StateFile;
            }
        }

        public static long GetLastCheckUtc()
        {
            lock (SyncRoot)
            {
                return GetLong(LoadStateUnlocked(), LastCheckKey);
            }
        }

        public static bool UpdateCheckEnabled
        {
            get
            {
                lock (SyncRoot)
                {
                    return GetBool(LoadStateUnlocked(), UpdateCheckEnabledKey, true);
                }
            }
            set
            {
                lock (SyncRoot)
                {
                    var map = LoadStateUnlocked();
                    map[UpdateCheckEnabledKey] = value ? "true" : "false";
                    if (value) map[LastCheckKey] = "0";
                    SaveStateUnlocked(map);
                }
            }
        }

        public static bool SponsorDontShow
        {
            get
            {
                lock (SyncRoot)
                {
                    return GetBool(LoadStateUnlocked(), SponsorDontShowKey, false);
                }
            }
            set
            {
                lock (SyncRoot)
                {
                    var map = LoadStateUnlocked();
                    map[SponsorDontShowKey] = value ? "true" : "false";
                    if (!value) map[LastSponsorShownKey] = "0";
                    SaveStateUnlocked(map);
                }
            }
        }

        /// <summary>供“跳过此版本”在更新窗口外直接记录。</summary>
        public static void SkipVersion(string version)
        {
            if (string.IsNullOrWhiteSpace(version)) return;
            lock (SyncRoot)
            {
                var map = LoadStateUnlocked();
                map[SkippedVersionKey] = version.Trim();
                SaveStateUnlocked(map);
            }
        }

        /// <summary>
        /// 解析支付宝赞助二维码图片的实际路径：优先使用显式配置路径，其次依次查找
        /// AutoCAD / 开发输出目录布局（Resources\alipay_qr.png）、
        /// ZWCAD 安装布局（SteelStructureSuite\Resources\alipay_qr.png）及历史兼容路径。
        /// </summary>
        public static string ResolveQrImagePath(string explicitQrPath, params string[] baseDirs)
        {
            if (!string.IsNullOrWhiteSpace(explicitQrPath) && File.Exists(explicitQrPath))
                return explicitQrPath;

            if (baseDirs == null || baseDirs.Length == 0)
                return "";

            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rawDir in baseDirs)
            {
                if (string.IsNullOrWhiteSpace(rawDir)) continue;
                string baseDir = rawDir.Trim();
                if (!visited.Add(baseDir)) continue;

                string[] candidates =
                {
                    Path.Combine(baseDir, "Resources", "alipay_qr.png"),
                    Path.Combine(baseDir, "SteelStructureSuite", "Resources", "alipay_qr.png"),
                    Path.Combine(baseDir, "alipay_qr.png"),
                    Path.Combine(baseDir, "assets", "alipay_qr.png"),
                };
                foreach (string cand in candidates)
                {
                    if (File.Exists(cand)) return cand;
                }
            }

            return "";
        }

        // ---------- 版本比较与 Release 解析 ----------
        private static readonly Regex SemVerRe = new Regex(@"^\s*[vV]?(\d+(?:\.\d+)*)(?:-([0-9A-Za-z.\-]+))?", RegexOptions.Compiled);

        private static int[] ParseNumeric(string text, out string pre)
        {
            pre = null;
            if (string.IsNullOrEmpty(text)) return null;
            Match m = SemVerRe.Match(text);
            if (!m.Success) return null;
            string[] parts = m.Groups[1].Value.Split('.');
            int[] nums = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out nums[i])) return null;
            }
            if (m.Groups[2].Success) pre = m.Groups[2].Value;
            return nums;
        }

        public static bool IsNewerVersion(string remote, string local)
        {
            string rp, lp;
            int[] r = ParseNumeric(remote, out rp);
            int[] l = ParseNumeric(local, out lp);
            if (r == null || l == null) return false;
            int n = Math.Max(r.Length, l.Length);
            for (int i = 0; i < n; i++)
            {
                int rv = i < r.Length ? r[i] : 0;
                int lv = i < l.Length ? l[i] : 0;
                if (rv != lv) return rv > lv;
            }
            if (rp == null && lp == null) return false;
            if (rp == null) return true;
            if (lp == null) return false;
            return string.CompareOrdinal(rp, lp) > 0;
        }

        private static string NormalizeVersion(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return "";
            string t = tag.Trim();
            if (t.StartsWith("v", StringComparison.OrdinalIgnoreCase)) t = t.Substring(1);
            return t;
        }

        /// <summary>提取顶层 JSON 字符串字段（不依赖第三方 JSON 库）。</summary>
        internal static string ExtractTopLevelString(string json, string field)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int depth = 0;
            int i = 0;
            while (i < json.Length)
            {
                char ch = json[i];
                if (ch == '{' || ch == '[') { depth++; i++; continue; }
                if (ch == '}' || ch == ']') { depth--; i++; continue; }
                if (ch != '"') { i++; continue; }
                i++;
                var sb = new StringBuilder();
                while (i < json.Length)
                {
                    char c = json[i];
                    if (c == '\\' && i + 1 < json.Length)
                    {
                        char e = json[i + 1];
                        if (e == 'n') sb.Append('\n');
                        else if (e == 'r') sb.Append('\r');
                        else if (e == 't') sb.Append('\t');
                        else if (e == 'u' && i + 5 < json.Length)
                        {
                            int code;
                            if (int.TryParse(json.Substring(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                sb.Append((char)code);
                            i += 4;
                        }
                        else sb.Append(e);
                        i += 2;
                        continue;
                    }
                    if (c == '"')
                    {
                        i++;
                        break;
                    }
                    sb.Append(c);
                    i++;
                }
                string token = sb.ToString();
                if (depth == 1)
                {
                    int j = i;
                    while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
                    if (j < json.Length && json[j] == ':')
                    {
                        if (string.Equals(token, field, StringComparison.Ordinal))
                        {
                            j++;
                            while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
                            if (j < json.Length && json[j] == '"')
                            {
                                // 解析值字符串
                                j++;
                                var val = new StringBuilder();
                                while (j < json.Length)
                                {
                                    char vc = json[j];
                                    if (vc == '\\' && j + 1 < json.Length)
                                    {
                                        char ve = json[j + 1];
                                        if (ve == 'n') val.Append('\n');
                                        else if (ve == 'r') val.Append('\r');
                                        else if (ve == 't') val.Append('\t');
                                        else if (ve == 'u' && j + 5 < json.Length)
                                        {
                                            int code;
                                            if (int.TryParse(json.Substring(j + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                                val.Append((char)code);
                                            j += 4;
                                        }
                                        else val.Append(ve);
                                        j += 2;
                                        continue;
                                    }
                                    if (vc == '"') break;
                                    val.Append(vc);
                                    j++;
                                }
                                return val.ToString();
                            }
                            return null;
                        }
                    }
                }
            }
            return null;
        }

        private static readonly Regex HtmlTagRe = new Regex(@"<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex MdLinkRe = new Regex(@"\[([^\]]+)\]\([^)]+\)", RegexOptions.Compiled);
        private static readonly Regex MdDecoRe = new Regex(@"[`*_~]+", RegexOptions.Compiled);
        private static readonly Regex BulletRe = new Regex(@"^[-•+]\s+", RegexOptions.Compiled);
        private static readonly Regex NumRe = new Regex(@"^\d+[.)]\s+", RegexOptions.Compiled);
        private static readonly Regex SpaceRe = new Regex(@"\s+", RegexOptions.Compiled);

        public static List<string> CleanReleaseNotes(string body)
        {
            var notes = new List<string>();
            if (string.IsNullOrEmpty(body)) return notes;
            string text = WebUtility.HtmlDecode(HtmlTagRe.Replace(body, ""));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("```")) continue;
                bool onlyTable = true;
                foreach (char ch in line)
                {
                    if (ch != '|' && ch != '-' && ch != ':' && ch != ' ') { onlyTable = false; break; }
                }
                if (onlyTable) continue;
                line = line.TrimStart('#').Trim();
                line = MdLinkRe.Replace(line, "$1");
                line = MdDecoRe.Replace(line, "");
                line = BulletRe.Replace(line, "");
                line = NumRe.Replace(line, "");
                line = SpaceRe.Replace(line, " ").Trim();
                if (line.Length < 4) continue;
                if (line == "---" || line == "***") continue;
                if (line.IndexOf("简体中文", StringComparison.Ordinal) >= 0 &&
                    line.IndexOf("English", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (line.StartsWith("|") || line.Split('|').Length >= 3) continue;
                if (line.Equals("简体中文", StringComparison.OrdinalIgnoreCase) ||
                    line.Equals("English", StringComparison.OrdinalIgnoreCase)) continue;
                if (!seen.Add(line)) continue;
                notes.Add(line);
                if (notes.Count >= 60) break;
            }
            return notes;
        }

        internal static bool ShouldShowSponsor(Dictionary<string, string> map, long now)
        {
            if (GetBool(map, SponsorDontShowKey, false)) return false;
            long last = GetLong(map, LastSponsorShownKey);
            if (last == 0) return true;
            return (now - last) >= SponsorIntervalSeconds || now < last;
        }

        public static bool ShouldShowSponsorNow()
        {
            lock (SyncRoot)
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                return ShouldShowSponsor(LoadStateUnlocked(), now);
            }
        }

        internal static bool ShouldFetchOnStartup(long now)
        {
            lock (SyncRoot)
            {
                var map = LoadStateUnlocked();
                bool updateEnabled = GetBool(map, UpdateCheckEnabledKey, true);
                if (!updateEnabled) return false;
                long lastCheck = GetLong(map, LastCheckKey);
                return lastCheck == 0 || (now - lastCheck) >= CheckCacheSeconds || now < lastCheck;
            }
        }

        /// <summary>
        /// 网络检查结束后在 SyncRoot 锁内重新加载最新状态并合并写入，
        /// 防止网络耗时期间 UI 线程对开关/跳过版本的修改被旧快照覆盖。
        /// </summary>
        internal static void EvaluateStartupAfterFetch(
            bool needFetch,
            bool fetchOk,
            NoticeUpdateInfo fetchedUpdate,
            long now,
            out NoticeUpdateInfo showUpdate,
            out bool showSponsor)
        {
            lock (SyncRoot)
            {
                var map = LoadStateUnlocked();
                bool dirty = false;

                bool updateEnabled = GetBool(map, UpdateCheckEnabledKey, true);
                bool sponsorDue = ShouldShowSponsor(map, now);

                NoticeUpdateInfo update = fetchedUpdate;
                if (needFetch)
                {
                    if (fetchOk)
                    {
                        map[LastCheckKey] = now.ToString(CultureInfo.InvariantCulture);
                        dirty = true;
                    }
                    if (update != null && updateEnabled)
                    {
                        string skipped = GetStr(map, SkippedVersionKey, "");
                        string lastVer = GetStr(map, LastNotifiedVersionKey, "");
                        long lastUtc = GetLong(map, LastNotifiedUtcKey);
                        bool skip = !string.IsNullOrEmpty(skipped) &&
                                    skipped.Trim().Equals(update.Version, StringComparison.OrdinalIgnoreCase);
                        bool throttled = lastVer == update.Version && (now - lastUtc) < UpdateRepromptSeconds && now >= lastUtc;
                        if (skip || throttled) update = null;
                    }
                    else
                    {
                        update = null;
                    }

                    if (update != null)
                    {
                        map[LastNotifiedVersionKey] = update.Version;
                        map[LastNotifiedUtcKey] = now.ToString(CultureInfo.InvariantCulture);
                        dirty = true;
                    }
                }
                else
                {
                    update = null;
                }

                bool updateDue = update != null && updateEnabled;
                if (sponsorDue)
                {
                    map[LastSponsorShownKey] = now.ToString(CultureInfo.InvariantCulture);
                    dirty = true;
                }

                if (dirty)
                {
                    SaveStateUnlocked(map);
                }

                showUpdate = updateDue ? update : null;
                showSponsor = sponsorDue;
            }
        }

        internal static void RecordCheckResult(bool ok, long now)
        {
            if (!ok) return;
            lock (SyncRoot)
            {
                var map = LoadStateUnlocked();
                map[LastCheckKey] = now.ToString(CultureInfo.InvariantCulture);
                SaveStateUnlocked(map);
            }
        }
    }
}
