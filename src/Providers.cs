using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace AIQuotaBar
{
    public static class TimeFormatter
    {
        private static readonly DateTime UnixEpochUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static long NowUnix()
        {
            return (long)(DateTime.UtcNow - UnixEpochUtc).TotalSeconds;
        }

        public static long ToUnixSeconds(DateTime utcTime)
        {
            return (long)(utcTime.ToUniversalTime() - UnixEpochUtc).TotalSeconds;
        }

        public static DateTime FromUnixSecondsLocal(long unixSeconds)
        {
            return UnixEpochUtc.AddSeconds(unixSeconds).ToLocalTime();
        }

        public static string FormatPercent(double pct)
        {
            double clamped = pct;
            if (clamped < 0.0) clamped = 0.0;
            if (clamped > 100.0) clamped = 100.0;
            double rounded = Math.Round(clamped, 1);
            if (Math.Abs(rounded - Math.Round(rounded)) < 0.05)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:0}%", Math.Round(rounded));
            }
            return string.Format(CultureInfo.InvariantCulture, "{0:0.#}%", rounded);
        }

        public static string FormatCacheBadge(long fetchedAtUnix)
        {
            if (fetchedAtUnix <= 0)
            {
                return L10n.T("Cached", "缓存");
            }
            long diff = NowUnix() - fetchedAtUnix;
            if (diff < 60)
            {
                return L10n.T("Cached · just now", "缓存 · 刚刚");
            }
            long mins = diff / 60;
            if (mins < 60)
            {
                return L10n.IsZh
                    ? string.Format("缓存 · {0}分钟前", mins)
                    : string.Format(CultureInfo.InvariantCulture, "Cached · {0}m ago", mins);
            }
            long hours = mins / 60;
            if (hours < 24)
            {
                return L10n.IsZh
                    ? string.Format("缓存 · {0}小时前", hours)
                    : string.Format(CultureInfo.InvariantCulture, "Cached · {0}h ago", hours);
            }
            long days = hours / 24;
            return L10n.IsZh
                ? string.Format("缓存 · {0}天前", days)
                : string.Format(CultureInfo.InvariantCulture, "Cached · {0}d ago", days);
        }

        public static string FormatResetDisplay(long resetAtUnix, int windowMinutes)
        {
            if (resetAtUnix <= 0)
            {
                return L10n.T("Unknown", "未知");
            }
            DateTime localReset = FromUnixSecondsLocal(resetAtUnix);
            DateTime nowLocal = DateTime.Now;
            TimeSpan diff = localReset - nowLocal;

            string timePart;
            if (localReset.Date == nowLocal.Date)
            {
                timePart = localReset.ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            else if (windowMinutes >= 9000 && diff.TotalDays > 0 && diff.TotalDays <= 6.5)
            {
                timePart = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1}",
                    L10n.WeekdayShort(localReset.DayOfWeek),
                    localReset.ToString("HH:mm", CultureInfo.InvariantCulture));
            }
            else
            {
                timePart = localReset.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
            }

            if (diff.TotalSeconds <= 0)
            {
                return string.Format("{0} ({1})", timePart, L10n.T("Reset", "已重置"));
            }

            int totalMins = (int)Math.Ceiling(diff.TotalMinutes);
            int days = totalMins / (60 * 24);
            int hours = (totalMins % (60 * 24)) / 60;
            int mins = totalMins % 60;

            string dur;
            if (days > 0)
            {
                dur = string.Format(CultureInfo.InvariantCulture, "{0}d{1}h", days, hours);
            }
            else if (hours > 0)
            {
                dur = string.Format(CultureInfo.InvariantCulture, "{0}h{1}m", hours, mins);
            }
            else
            {
                dur = string.Format(CultureInfo.InvariantCulture, "{0}m", mins);
            }

            return string.Format(CultureInfo.InvariantCulture, "{0} ({1})", timePart, dur);
        }

        public static string FormatTaskbarResetLine(QuotaWindow w, bool isCached)
        {
            if (w == null || !w.HasResetTime || w.ResetAtUnix <= 0)
            {
                return isCached ? L10n.T("Cached", "缓存") : "";
            }
            DateTime localReset = FromUnixSecondsLocal(w.ResetAtUnix);
            DateTime nowLocal = DateTime.Now;
            string clock = localReset.ToString("HH:mm", CultureInfo.InvariantCulture);
            string text;
            if (localReset <= nowLocal)
            {
                text = L10n.T("Reset", "已重置");
            }
            else if (localReset.Date == nowLocal.Date)
            {
                text = isCached ? clock : (L10n.IsZh ? clock + " 重置" : "Resets " + clock);
            }
            else if ((localReset - nowLocal).TotalDays <= 6.5)
            {
                text = L10n.WeekdayShort(localReset.DayOfWeek) + " " + clock;
            }
            else
            {
                text = localReset.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
            }
            return isCached ? (L10n.T("Cached ", "缓存 ") + text) : text;
        }
    }

    public static class CodexProvider
    {
        public static ProviderQuota Fetch(ProviderQuota fallback, string configuredCodexHome)
        {
            ProviderQuota q = QuotaSnapshot.CreateDefaultCodex();
            try
            {
                List<string> sessionDirs = GetCandidateSessionDirs(configuredCodexHome);
                if (sessionDirs.Count == 0)
                {
                    q.IsDetected = false;
                    return BuildFallback(fallback, q, L10n.T("No Codex session logs found", "未找到 Codex 会话日志"));
                }
                q.IsDetected = true;

                List<FileInfo> files = new List<FileInfo>();
                for (int d = 0; d < sessionDirs.Count; d++)
                {
                    CollectJsonlFiles(sessionDirs[d], files);
                }
                if (files.Count == 0)
                {
                    return BuildFallback(fallback, q, L10n.T("No Codex sessions yet", "暂无 Codex 会话记录"));
                }

                files.Sort(delegate(FileInfo a, FileInfo b)
                {
                    return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc);
                });

                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 32 * 1024 * 1024;

                int limit = Math.Min(100, files.Count);
                for (int i = 0; i < limit; i++)
                {
                    FileInfo fi = files[i];
                    QuotaWindow foundPrimary = null;
                    QuotaWindow foundSecondary = null;
                    string planType = "";
                    long eventUnix = TimeFormatter.ToUnixSeconds(fi.LastWriteTimeUtc);

                    try
                    {
                        if (TryParseLatestRateLimitsFromFile(fi.FullName, ser, out foundPrimary, out foundSecondary, out planType, ref eventUnix))
                        {
                            q.PrimaryWindow = foundPrimary;
                            q.SecondaryWindow = foundSecondary;
                            q.HasData = true;
                            q.IsDetected = true;
                            q.FetchedAtUnix = eventUnix > 0 ? eventUnix : TimeFormatter.ToUnixSeconds(fi.LastWriteTimeUtc);
                            if (!string.IsNullOrEmpty(planType))
                            {
                                q.PoolTag = FormatPlanTag(planType);
                            }

                            long nowUnix = TimeFormatter.NowUnix();
                            bool isExpired = foundPrimary != null && foundPrimary.HasResetTime && foundPrimary.ResetAtUnix <= nowUnix;
                            q.IsCached = isExpired;
                            q.StatusMessage = isExpired ? L10n.T("Past reset window", "会话已过重置点") : L10n.T("Live", "实时");
                            return q;
                        }
                    }
                    catch
                    {
                        // Skip individual locked/corrupt file and continue scanning older sessions.
                    }
                }

                return BuildFallback(fallback, q, L10n.T("No rate_limits in recent logs", "日志中未包含 rate_limits"));
            }
            catch (Exception ex)
            {
                return BuildFallback(fallback, q, L10n.T("Read error: ", "读取失败: ") + ex.Message);
            }
        }

        internal static string[] ReadLinesShared(string path)
        {
            List<string> list = new List<string>();
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    list.Add(line);
                }
            }
            return list.ToArray();
        }

        internal static List<string> GetCandidateSessionDirs(string configuredCodexHome)
        {
            List<string> homes = new List<string>();
            AddIfNotEmpty(homes, configuredCodexHome);
            AddIfNotEmpty(homes, Environment.GetEnvironmentVariable("CODEX_HOME"));
            AddIfNotEmpty(homes, Environment.GetEnvironmentVariable("CODEX_HOME", EnvironmentVariableTarget.User));
            AddIfNotEmpty(homes, Environment.GetEnvironmentVariable("CODEX_HOME", EnvironmentVariableTarget.Machine));
            AddIfNotEmpty(homes, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex"));

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> dirs = new List<string>();
            for (int i = 0; i < homes.Count; i++)
            {
                string sess = Path.Combine(homes[i].Trim(), "sessions");
                if (Directory.Exists(sess) && seen.Add(sess))
                {
                    dirs.Add(sess);
                }
            }
            return dirs;
        }

        private static void AddIfNotEmpty(List<string> list, string val)
        {
            if (!string.IsNullOrEmpty(val) && val.Trim().Length > 0)
            {
                list.Add(val.Trim());
            }
        }

        private static string FormatPlanTag(string planType)
        {
            string s = planType.Trim();
            if (s.Length == 0) return "";
            if (s.Length == 1) return s.ToUpperInvariant();
            return char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
        }

        private static ProviderQuota BuildFallback(ProviderQuota fallback, ProviderQuota emptyDefault, string reason)
        {
            if (fallback != null && fallback.HasData)
            {
                ProviderQuota cached = fallback.Clone();
                cached.IsCached = true;
                cached.IsDetected = true;
                cached.StatusMessage = reason;
                return cached;
            }
            emptyDefault.StatusMessage = reason;
            return emptyDefault;
        }

        private static void CollectJsonlFiles(string rootDir, List<FileInfo> results)
        {
            try
            {
                DirectoryInfo di = new DirectoryInfo(rootDir);
                FileInfo[] files = di.GetFiles("*.jsonl");
                for (int i = 0; i < files.Length; i++)
                {
                    results.Add(files[i]);
                }
                DirectoryInfo[] subs = di.GetDirectories();
                for (int i = 0; i < subs.Length; i++)
                {
                    CollectJsonlFiles(subs[i].FullName, results);
                }
            }
            catch
            {
            }
        }

        // Reverse chunk scanner: reads from EOF backwards with FileShare.ReadWrite so multi-MB
        // active Codex JSONL files are scanned with O(tail) memory and zero write-lock contention.
        internal static bool TryParseLatestRateLimitsFromFile(
            string path,
            JavaScriptSerializer ser,
            out QuotaWindow primaryWin,
            out QuotaWindow secondaryWin,
            out string planType,
            ref long eventUnix)
        {
            primaryWin = null;
            secondaryWin = null;
            planType = "";
            if (ser == null)
            {
                ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 32 * 1024 * 1024;
            }

            const int chunkSize = 65536;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long pos = fs.Length;
                if (pos <= 0) return false;

                // Accumulate bytes in reverse chunks; split on '\n' so we never decode mid-UTF8-sequence.
                byte[] carry = new byte[0];
                byte[] buf = new byte[chunkSize];

                while (pos > 0)
                {
                    int toRead = (int)Math.Min(chunkSize, pos);
                    pos -= toRead;
                    fs.Seek(pos, SeekOrigin.Begin);
                    int read = 0;
                    while (read < toRead)
                    {
                        int n = fs.Read(buf, read, toRead - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    if (read <= 0) break;

                    byte[] combined = new byte[read + carry.Length];
                    Buffer.BlockCopy(buf, 0, combined, 0, read);
                    if (carry.Length > 0)
                    {
                        Buffer.BlockCopy(carry, 0, combined, read, carry.Length);
                    }

                    int lineEnd = combined.Length;
                    for (int i = combined.Length - 1; i >= 0; i--)
                    {
                        if (combined[i] == (byte)'\n')
                        {
                            int lineStart = i + 1;
                            int lineLen = lineEnd - lineStart;
                            if (lineLen > 0)
                            {
                                string line = Encoding.UTF8.GetString(combined, lineStart, lineLen).TrimEnd('\r');
                                if (TryParseRateLimitsLine(line, ser, out primaryWin, out secondaryWin, out planType, ref eventUnix))
                                {
                                    return true;
                                }
                            }
                            lineEnd = i;
                        }
                    }

                    carry = new byte[lineEnd];
                    if (lineEnd > 0)
                    {
                        Buffer.BlockCopy(combined, 0, carry, 0, lineEnd);
                    }
                }

                if (carry.Length > 0)
                {
                    string firstLine = Encoding.UTF8.GetString(carry, 0, carry.Length).TrimEnd('\r');
                    if (firstLine.Length > 0 && firstLine[0] == '\uFEFF') firstLine = firstLine.Substring(1);
                    if (TryParseRateLimitsLine(firstLine, ser, out primaryWin, out secondaryWin, out planType, ref eventUnix))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        internal static bool TryParseLatestRateLimitsFromLines(
            string[] lines,
            JavaScriptSerializer ser,
            out QuotaWindow primaryWin,
            out QuotaWindow secondaryWin,
            out string planType,
            ref long eventUnix)
        {
            primaryWin = null;
            secondaryWin = null;
            planType = "";
            if (lines == null || lines.Length == 0) return false;
            if (ser == null)
            {
                ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 32 * 1024 * 1024;
            }

            for (int idx = lines.Length - 1; idx >= 0; idx--)
            {
                if (TryParseRateLimitsLine(lines[idx], ser, out primaryWin, out secondaryWin, out planType, ref eventUnix))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryParseRateLimitsLine(
            string line,
            JavaScriptSerializer ser,
            out QuotaWindow primaryWin,
            out QuotaWindow secondaryWin,
            out string planType,
            ref long eventUnix)
        {
            primaryWin = null;
            secondaryWin = null;
            planType = "";
            if (string.IsNullOrEmpty(line) || line.IndexOf("\"rate_limits\"", StringComparison.Ordinal) < 0)
            {
                return false;
            }

            try
            {
                Dictionary<string, object> root = ser.DeserializeObject(line) as Dictionary<string, object>;
                if (root == null) return false;

                object tsObj;
                if (root.TryGetValue("timestamp", out tsObj) && tsObj != null)
                {
                    DateTime parsedTs;
                    if (DateTime.TryParse(tsObj.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out parsedTs))
                    {
                        eventUnix = TimeFormatter.ToUnixSeconds(parsedTs);
                    }
                }

                object payloadObj;
                if (!root.TryGetValue("payload", out payloadObj)) return false;
                Dictionary<string, object> payload = payloadObj as Dictionary<string, object>;
                if (payload == null) return false;

                object rlObj;
                if (!payload.TryGetValue("rate_limits", out rlObj)) return false;
                Dictionary<string, object> rl = rlObj as Dictionary<string, object>;
                if (rl == null) return false;

                object ptObj;
                if (rl.TryGetValue("plan_type", out ptObj) && ptObj != null)
                {
                    planType = ptObj.ToString();
                }

                QuotaWindow pWin = ParseCodexWindow(GetDict(rl, "primary"));
                QuotaWindow sWin = ParseCodexWindow(GetDict(rl, "secondary"));
                if (pWin != null || sWin != null)
                {
                    // Ensure 5h is primary when both exist
                    if (pWin != null && sWin != null && pWin.WindowMinutes > sWin.WindowMinutes)
                    {
                        primaryWin = sWin;
                        secondaryWin = pWin;
                    }
                    else
                    {
                        primaryWin = pWin != null ? pWin : sWin;
                        secondaryWin = pWin != null ? sWin : null;
                    }
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static QuotaWindow ParseCodexWindow(Dictionary<string, object> dict)
        {
            if (dict == null) return null;

            double usedPct = 0.0;
            if (!TryGetDouble(dict, "used_percent", out usedPct))
            {
                return null;
            }
            if (usedPct < 0.0) usedPct = 0.0;
            if (usedPct > 100.0) usedPct = 100.0;

            int windowMins = 10080;
            double wmDouble = 0.0;
            if (TryGetDouble(dict, "window_minutes", out wmDouble))
            {
                windowMins = (int)Math.Round(wmDouble);
            }

            long resetsAt = 0;
            double resetDouble = 0.0;
            bool hasReset = TryGetDouble(dict, "resets_at", out resetDouble) && resetDouble > 0;
            if (hasReset)
            {
                resetsAt = (long)Math.Round(resetDouble);
            }

            QuotaWindow w = new QuotaWindow();
            w.WindowMinutes = windowMins;
            w.UsedPercent = usedPct;
            w.RemainingPercent = 100.0 - usedPct;
            w.ResetAtUnix = resetsAt;
            w.HasResetTime = hasReset;
            w.Label = L10n.WindowLabel(windowMins);
            w.ShortLabel = L10n.WindowShort(windowMins);
            return w;
        }

        internal static Dictionary<string, object> GetDict(Dictionary<string, object> parent, string key)
        {
            if (parent == null) return null;
            object val;
            if (parent.TryGetValue(key, out val))
            {
                return val as Dictionary<string, object>;
            }
            return null;
        }

        internal static bool TryGetDouble(Dictionary<string, object> parent, string key, out double val)
        {
            val = 0.0;
            if (parent == null) return false;
            object obj;
            if (!parent.TryGetValue(key, out obj) || obj == null) return false;
            try
            {
                val = Convert.ToDouble(obj, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public static class ClaudeCodeProvider
    {
        public static List<string> GetCandidateProjectDirs(string configuredClaudeDir)
        {
            List<string> homes = new List<string>();
            if (!string.IsNullOrEmpty(configuredClaudeDir) && configuredClaudeDir.Trim().Length > 0)
            {
                homes.Add(configuredClaudeDir.Trim());
            }
            string envProc = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
            if (!string.IsNullOrEmpty(envProc) && envProc.Trim().Length > 0) homes.Add(envProc.Trim());
            string envUser = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR", EnvironmentVariableTarget.User);
            if (!string.IsNullOrEmpty(envUser) && envUser.Trim().Length > 0) homes.Add(envUser.Trim());
            homes.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude"));

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> dirs = new List<string>();
            for (int i = 0; i < homes.Count; i++)
            {
                string proj = Path.Combine(homes[i], "projects");
                if (Directory.Exists(proj) && seen.Add(proj))
                {
                    dirs.Add(proj);
                }
            }
            return dirs;
        }

        public static ProviderQuota CreateDetectedShell(string configuredClaudeDir)
        {
            ProviderQuota q = QuotaSnapshot.CreateDefaultClaudeCode();
            List<string> dirs = GetCandidateProjectDirs(configuredClaudeDir);
            q.IsDetected = dirs.Count > 0;
            q.IsTelemetryOnly = true;
            if (q.IsDetected)
            {
                q.StatusMessage = L10n.T("Scanning local Claude Code logs", "正在读取 Claude Code 本地日志");
            }
            return q;
        }
    }

    public static class AntigravityProvider
    {
        public static string ResolveAgyPath(string configuredPath)
        {
            if (!string.IsNullOrEmpty(configuredPath) && File.Exists(configuredPath))
            {
                return configuredPath;
            }

            // Search PATH (Process + User + Machine)
            string[] pathEnvs = new string[]
            {
                Environment.GetEnvironmentVariable("PATH"),
                Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User),
                Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine)
            };
            for (int p = 0; p < pathEnvs.Length; p++)
            {
                if (string.IsNullOrEmpty(pathEnvs[p])) continue;
                string[] dirs = pathEnvs[p].Split(';');
                for (int i = 0; i < dirs.Length; i++)
                {
                    string d = dirs[i].Trim().Trim('"');
                    if (string.IsNullOrEmpty(d)) continue;
                    try
                    {
                        string candidate = Path.Combine(d, "agy.exe");
                        if (File.Exists(candidate)) return candidate;
                    }
                    catch
                    {
                    }
                }
            }

            // Default official install path
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string defaultAgy = Path.Combine(localAppData, @"agy\bin\agy.exe");
            if (File.Exists(defaultAgy)) return defaultAgy;

            return "";
        }

        public static void FetchBoth(
            string agyPath,
            ProviderQuota fallbackGemini,
            ProviderQuota fallbackClaude,
            out ProviderQuota outGemini,
            out ProviderQuota outClaude)
        {
            outGemini = QuotaSnapshot.CreateDefaultAntigravity();
            outClaude = QuotaSnapshot.CreateDefaultClaude();

            string resolvedAgy = ResolveAgyPath(agyPath);
            if (string.IsNullOrEmpty(resolvedAgy) || !File.Exists(resolvedAgy))
            {
                outGemini.IsDetected = false;
                outClaude.IsDetected = false;
                string notFound = L10n.T("agy.exe not found (Antigravity CLI optional)", "未找到 agy.exe（Antigravity CLI 可选）");
                outGemini = UseFallback(fallbackGemini, outGemini, notFound);
                outClaude = UseFallback(fallbackClaude, outClaude, notFound);
                return;
            }

            outGemini.IsDetected = true;
            outClaude.IsDetected = true;

            try
            {
                string tmpDir = Path.Combine(CacheStore.DataDir, "tmp");
                if (!Directory.Exists(tmpDir))
                {
                    Directory.CreateDirectory(tmpDir);
                }

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = resolvedAgy;
                psi.Arguments = "usage --json";
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                psi.EnvironmentVariables["TEMP"] = tmpDir;
                psi.EnvironmentVariables["TMP"] = tmpDir;

                int exitCode;
                string stdoutText;
                string stderrText;
                bool timedOut;
                if (!RunProcessWithTimeout(psi, 25000, out exitCode, out stdoutText, out stderrText, out timedOut))
                {
                    string errMsg = timedOut
                        ? L10n.T("Query timed out (25s)", "查询超时")
                        : L10n.T("Failed to launch agy", "启动 agy 失败");
                    outGemini = UseFallback(fallbackGemini, outGemini, errMsg);
                    outClaude = UseFallback(fallbackClaude, outClaude, errMsg);
                    return;
                }

                if (exitCode != 0 || string.IsNullOrEmpty(stdoutText.Trim()))
                {
                    string err = string.IsNullOrEmpty(stderrText.Trim())
                        ? L10n.T("agy returned empty output", "agy 返回空输出")
                        : stderrText.Trim();
                    outGemini = UseFallback(fallbackGemini, outGemini, err);
                    outClaude = UseFallback(fallbackClaude, outClaude, err);
                    return;
                }

                ProviderQuota parsedGem;
                ProviderQuota parsedClaude;
                string parseErr;
                if (!TryParseUsageJson(stdoutText, out parsedGem, out parsedClaude, out parseErr))
                {
                    outGemini = UseFallback(fallbackGemini, outGemini, parseErr);
                    outClaude = UseFallback(fallbackClaude, outClaude, parseErr);
                    return;
                }

                parsedGem.IsDetected = true;
                parsedClaude.IsDetected = true;
                outGemini = parsedGem.HasData
                    ? parsedGem
                    : UseFallback(fallbackGemini, parsedGem, L10n.T("Gemini pool missing in output", "未返回 Gemini 池数据"));
                outClaude = parsedClaude.HasData
                    ? parsedClaude
                    : UseFallback(fallbackClaude, parsedClaude, L10n.T("Claude pool missing in output", "未返回 Claude 池数据"));
            }
            catch (Exception ex)
            {
                string err = L10n.T("Error: ", "异常: ") + ex.Message;
                outGemini = UseFallback(fallbackGemini, outGemini, err);
                outClaude = UseFallback(fallbackClaude, outClaude, err);
            }
        }

        private static readonly Regex RxWindowDur = new Regex(@"^\s*(\d+)\s*(m|min|mins|minute|minutes|h|hr|hrs|hour|hours|d|day|days|w|wk|week|weeks)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        internal static bool RunProcessWithTimeout(
            ProcessStartInfo psi,
            int timeoutMs,
            out int exitCode,
            out string stdoutText,
            out string stderrText,
            out bool timedOut)
        {
            exitCode = -1;
            stdoutText = "";
            stderrText = "";
            timedOut = false;

            StringBuilder stdoutSb = new StringBuilder();
            StringBuilder stderrSb = new StringBuilder();
            object outLock = new object();
            object errLock = new object();

            using (ManualResetEventSlim outDone = new ManualResetEventSlim(false))
            using (ManualResetEventSlim errDone = new ManualResetEventSlim(false))
            using (Process proc = new Process())
            {
                proc.StartInfo = psi;
                proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data == null)
                    {
                        try { outDone.Set(); } catch { }
                    }
                    else
                    {
                        lock (outLock) { stdoutSb.AppendLine(e.Data); }
                    }
                };
                proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data == null)
                    {
                        try { errDone.Set(); } catch { }
                    }
                    else
                    {
                        lock (errLock) { stderrSb.AppendLine(e.Data); }
                    }
                };

                if (!proc.Start())
                {
                    return false;
                }

                // Begin async reads on both pipes BEFORE WaitForExit to prevent stdout/stderr deadlock.
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                if (!proc.WaitForExit(timeoutMs))
                {
                    timedOut = true;
                    try { proc.Kill(); } catch { }
                    try { proc.WaitForExit(1000); } catch { }
                    lock (outLock) { stdoutText = stdoutSb.ToString(); }
                    lock (errLock) { stderrText = stderrSb.ToString(); }
                    return false;
                }

                // Bounded drain of async pipe callbacks (never hangs even if a grandchild inherited handles).
                outDone.Wait(2000);
                errDone.Wait(2000);
                exitCode = proc.ExitCode;
            }

            lock (outLock) { stdoutText = stdoutSb.ToString(); }
            lock (errLock) { stderrText = stderrSb.ToString(); }
            return true;
        }

        private static Dictionary<string, object> ExtractUsageRootJson(string stdoutText, JavaScriptSerializer ser)
        {
            if (string.IsNullOrEmpty(stdoutText)) return null;
            int len = stdoutText.Length;
            for (int i = 0; i < len; i++)
            {
                if (stdoutText[i] != '{') continue;
                int end = FindBalancedJsonObjectEnd(stdoutText, i);
                if (end < i) continue;
                string candidate = stdoutText.Substring(i, end - i + 1);
                try
                {
                    Dictionary<string, object> obj = ser.DeserializeObject(candidate) as Dictionary<string, object>;
                    if (obj != null && obj.ContainsKey("command"))
                    {
                        return obj;
                    }
                }
                catch
                {
                }
                i = end;
            }
            // Fallback: try first balanced JSON object even if schema differs
            int first = stdoutText.IndexOf('{');
            if (first >= 0)
            {
                int end = FindBalancedJsonObjectEnd(stdoutText, first);
                if (end >= first)
                {
                    try
                    {
                        return ser.DeserializeObject(stdoutText.Substring(first, end - first + 1)) as Dictionary<string, object>;
                    }
                    catch
                    {
                    }
                }
            }
            return null;
        }

        private static int FindBalancedJsonObjectEnd(string text, int start)
        {
            int depth = 0;
            bool inStr = false;
            bool esc = false;
            for (int i = start; i < text.Length; i++)
            {
                char c = text[i];
                if (inStr)
                {
                    if (esc) esc = false;
                    else if (c == '\\') esc = true;
                    else if (c == '"') inStr = false;
                }
                else
                {
                    if (c == '"') inStr = true;
                    else if (c == '{') depth++;
                    else if (c == '}')
                    {
                        depth--;
                        if (depth == 0) return i;
                    }
                }
            }
            return -1;
        }

        internal static bool TryParseUsageJson(
            string stdoutText,
            out ProviderQuota outGemini,
            out ProviderQuota outClaude,
            out string error)
        {
            outGemini = QuotaSnapshot.CreateDefaultAntigravity();
            outClaude = QuotaSnapshot.CreateDefaultClaude();
            error = "";

            if (string.IsNullOrEmpty(stdoutText))
            {
                error = L10n.T("Empty output", "空输出");
                return false;
            }

            if (stdoutText.IndexOf('{') < 0)
            {
                error = L10n.T("Non-JSON output from agy", "agy 输出非 JSON");
                return false;
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 16 * 1024 * 1024;
            Dictionary<string, object> root = ExtractUsageRootJson(stdoutText, ser);
            if (root == null)
            {
                error = L10n.T("JSON parse failed", "JSON 解析失败");
                return false;
            }

            Dictionary<string, object> cmd = CodexProvider.GetDict(root, "command");
            Dictionary<string, object> data = CodexProvider.GetDict(cmd, "data");
            if (data == null)
            {
                error = L10n.T("Missing command.data", "缺少 command.data");
                return false;
            }

            object groupsObj;
            if (!data.TryGetValue("groups", out groupsObj) || !(groupsObj is object[]))
            {
                error = L10n.T("Missing groups", "缺少 groups");
                return false;
            }

            long nowUnix = TimeFormatter.NowUnix();
            QuotaWindow gem5h = null, gem7d = null;
            QuotaWindow cl5h = null, cl7d = null;
            object[] groups = (object[])groupsObj;
            for (int i = 0; i < groups.Length; i++)
            {
                Dictionary<string, object> grp = groups[i] as Dictionary<string, object>;
                if (grp == null) continue;
                string gName = GetString(grp, "name");
                string lower = gName.ToLowerInvariant();

                QuotaWindow win5h = null;
                QuotaWindow win7d = null;
                ParseGroupBuckets(grp, out win5h, out win7d);

                if (lower.Contains("gemini"))
                {
                    gem5h = PickTighterWindow(gem5h, win5h);
                    gem7d = PickTighterWindow(gem7d, win7d);
                }
                else if (lower.Contains("claude") || lower.Contains("gpt"))
                {
                    cl5h = PickTighterWindow(cl5h, win5h);
                    cl7d = PickTighterWindow(cl7d, win7d);
                }
            }
            ApplyWindows(outGemini, gem5h, gem7d, nowUnix);
            ApplyWindows(outClaude, cl5h, cl7d, nowUnix);
            return true;
        }

        private static QuotaWindow PickTighterWindow(QuotaWindow existing, QuotaWindow candidate)
        {
            if (candidate == null) return existing;
            if (existing == null) return candidate;
            return candidate.RemainingPercent < existing.RemainingPercent ? candidate : existing;
        }

        private static void ApplyWindows(ProviderQuota target, QuotaWindow win5h, QuotaWindow win7d, long nowUnix)
        {
            if (win5h == null && win7d == null) return;
            target.PrimaryWindow = win5h != null ? win5h : win7d;
            target.SecondaryWindow = win5h != null ? win7d : null;
            target.HasData = true;
            target.IsDetected = true;
            target.IsCached = false;
            target.FetchedAtUnix = nowUnix;
            target.StatusMessage = L10n.T("Live", "实时");
        }

        internal static bool TryParseWindowMinutes(string windowStr, out int minutes)
        {
            minutes = 0;
            if (string.IsNullOrEmpty(windowStr)) return false;
            Match m = RxWindowDur.Match(windowStr);
            if (!m.Success) return false;
            int n;
            if (!int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n <= 0)
            {
                return false;
            }
            string unit = m.Groups[2].Value.ToLowerInvariant();
            if (unit.StartsWith("m")) minutes = n;
            else if (unit.StartsWith("h")) minutes = n * 60;
            else if (unit.StartsWith("d")) minutes = n * 1440;
            else if (unit.StartsWith("w")) minutes = n * 10080;
            else return false;
            return minutes > 0;
        }

        private static void ParseGroupBuckets(Dictionary<string, object> grp, out QuotaWindow win5h, out QuotaWindow win7d)
        {
            win5h = null;
            win7d = null;
            object bucketsObj;
            if (!grp.TryGetValue("buckets", out bucketsObj) || !(bucketsObj is object[]))
            {
                return;
            }
            object[] buckets = (object[])bucketsObj;
            for (int i = 0; i < buckets.Length; i++)
            {
                Dictionary<string, object> b = buckets[i] as Dictionary<string, object>;
                if (b == null) continue;

                string windowStr = GetString(b, "window").Trim().ToLowerInvariant();
                double remFrac = 0.0;
                if (!CodexProvider.TryGetDouble(b, "remaining_fraction", out remFrac))
                {
                    continue;
                }
                double remPct = remFrac * 100.0;
                if (remPct < 0.0) remPct = 0.0;
                if (remPct > 100.0) remPct = 100.0;

                string resetStr = GetString(b, "reset_time");
                long resetUnix = 0;
                bool hasReset = false;
                if (!string.IsNullOrEmpty(resetStr))
                {
                    DateTime parsedReset;
                    if (DateTime.TryParse(resetStr, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out parsedReset))
                    {
                        resetUnix = TimeFormatter.ToUnixSeconds(parsedReset);
                        hasReset = resetUnix > 0;
                    }
                }

                int parsedMins;
                bool isShortWindow;
                if (TryParseWindowMinutes(windowStr, out parsedMins))
                {
                    isShortWindow = parsedMins < 1440;
                }
                else
                {
                    isShortWindow = (windowStr == "5h" || windowStr == "5hr" || windowStr == "5_hours" || windowStr == "5 hours");
                    parsedMins = isShortWindow ? 300 : 10080;
                }

                QuotaWindow w = new QuotaWindow();
                w.WindowMinutes = parsedMins;
                w.RemainingPercent = remPct;
                w.UsedPercent = 100.0 - remPct;
                w.ResetAtUnix = hasReset ? resetUnix : 0;
                w.HasResetTime = hasReset;
                w.Label = L10n.WindowLabel(parsedMins);
                w.ShortLabel = L10n.WindowShort(parsedMins);

                if (isShortWindow)
                {
                    win5h = PickTighterWindow(win5h, w);
                }
                else
                {
                    win7d = PickTighterWindow(win7d, w);
                }
            }
        }

        private static ProviderQuota UseFallback(ProviderQuota fallback, ProviderQuota emptyDefault, string reason)
        {
            if (fallback != null && fallback.HasData)
            {
                ProviderQuota cached = fallback.Clone();
                cached.IsCached = true;
                cached.IsDetected = true;
                cached.StatusMessage = reason;
                return cached;
            }
            emptyDefault.StatusMessage = reason;
            return emptyDefault;
        }

        private static string GetString(Dictionary<string, object> d, string key)
        {
            if (d == null) return "";
            object val;
            if (d.TryGetValue(key, out val) && val != null)
            {
                return val.ToString();
            }
            return "";
        }
    }
}
