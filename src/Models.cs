using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AIQuotaBar
{
    public class QuotaWindow
    {
        public string Label { get; set; }
        public string ShortLabel { get; set; }
        public int WindowMinutes { get; set; }
        public double RemainingPercent { get; set; }
        public double UsedPercent { get; set; }
        public long ResetAtUnix { get; set; }
        public bool HasResetTime { get; set; }

        public QuotaWindow()
        {
            Label = "";
            ShortLabel = "";
        }

        public double GetDisplayPercent(bool showRemaining)
        {
            double val = showRemaining ? RemainingPercent : UsedPercent;
            if (val < 0.0) val = 0.0;
            if (val > 100.0) val = 100.0;
            return val;
        }

        public string GetLocalizedLabel()
        {
            if (WindowMinutes > 0) return L10n.WindowLabel(WindowMinutes);
            return Label;
        }

        public string GetLocalizedShortLabel()
        {
            if (WindowMinutes > 0) return L10n.WindowShort(WindowMinutes);
            return ShortLabel;
        }
    }

    public class ProviderQuota
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string PoolTag { get; set; }
        public string AccentHex { get; set; }
        public string TrackHex { get; set; }
        public QuotaWindow PrimaryWindow { get; set; }
        public QuotaWindow SecondaryWindow { get; set; }
        public long FetchedAtUnix { get; set; }
        public bool IsCached { get; set; }
        public bool HasData { get; set; }
        public bool IsDetected { get; set; }
        public bool IsTelemetryOnly { get; set; }
        public string StatusMessage { get; set; }
        public ProviderUsageStats UsageStats { get; set; }

        public ProviderQuota()
        {
            Id = "";
            DisplayName = "";
            PoolTag = "";
            AccentHex = "#0E9F7F";
            TrackHex = "#E5E7EB";
            StatusMessage = "";
        }

        // The window that runs out first (lowest remaining) is what actually limits usage.
        // On a tie (e.g. both 0% or both 100%), prefer the longer-horizon window (or later reset).
        public QuotaWindow GetBottleneck()
        {
            if (PrimaryWindow == null) return SecondaryWindow;
            if (SecondaryWindow == null) return PrimaryWindow;
            double diff = SecondaryWindow.RemainingPercent - PrimaryWindow.RemainingPercent;
            if (Math.Abs(diff) < 0.001)
            {
                if (SecondaryWindow.WindowMinutes != PrimaryWindow.WindowMinutes)
                {
                    return SecondaryWindow.WindowMinutes > PrimaryWindow.WindowMinutes ? SecondaryWindow : PrimaryWindow;
                }
                return SecondaryWindow.ResetAtUnix > PrimaryWindow.ResetAtUnix ? SecondaryWindow : PrimaryWindow;
            }
            return diff < 0.0 ? SecondaryWindow : PrimaryWindow;
        }

        public QuotaWindow GetOtherWindow(QuotaWindow w)
        {
            if (w == null) return null;
            if (w == PrimaryWindow) return SecondaryWindow;
            return PrimaryWindow;
        }

        public ProviderQuota Clone()
        {
            ProviderQuota copy = new ProviderQuota();
            copy.Id = Id;
            copy.DisplayName = DisplayName;
            copy.PoolTag = PoolTag;
            copy.AccentHex = AccentHex;
            copy.TrackHex = TrackHex;
            copy.FetchedAtUnix = FetchedAtUnix;
            copy.IsCached = IsCached;
            copy.HasData = HasData;
            copy.IsDetected = IsDetected;
            copy.IsTelemetryOnly = IsTelemetryOnly;
            copy.StatusMessage = StatusMessage;
            if (PrimaryWindow != null)
            {
                copy.PrimaryWindow = new QuotaWindow
                {
                    Label = PrimaryWindow.Label,
                    ShortLabel = PrimaryWindow.ShortLabel,
                    WindowMinutes = PrimaryWindow.WindowMinutes,
                    RemainingPercent = PrimaryWindow.RemainingPercent,
                    UsedPercent = PrimaryWindow.UsedPercent,
                    ResetAtUnix = PrimaryWindow.ResetAtUnix,
                    HasResetTime = PrimaryWindow.HasResetTime
                };
            }
            if (SecondaryWindow != null)
            {
                copy.SecondaryWindow = new QuotaWindow
                {
                    Label = SecondaryWindow.Label,
                    ShortLabel = SecondaryWindow.ShortLabel,
                    WindowMinutes = SecondaryWindow.WindowMinutes,
                    RemainingPercent = SecondaryWindow.RemainingPercent,
                    UsedPercent = SecondaryWindow.UsedPercent,
                    ResetAtUnix = SecondaryWindow.ResetAtUnix,
                    HasResetTime = SecondaryWindow.HasResetTime
                };
            }
            if (UsageStats != null)
            {
                copy.UsageStats = UsageStats.Clone();
            }
            return copy;
        }
    }

    public class AppSettings
    {
        public bool ShowRemaining { get; set; }
        public bool ShowTaskbarStrip { get; set; }
        public int RefreshIntervalSeconds { get; set; }
        public string Language { get; set; }
        public bool HideUninstalledProviders { get; set; }
        public bool PrivacyMode { get; set; }
        public bool PersistConversationTitles { get; set; }
        public bool EnableCodex { get; set; }
        public bool EnableAntigravity { get; set; }
        public bool EnableClaudeCode { get; set; }
        public bool EnableCcSwitch { get; set; }
        public string AgyPath { get; set; }
        public string CodexHome { get; set; }
        public string ClaudeConfigDir { get; set; }
        public double CustomLeftDip { get; set; }

        public AppSettings()
        {
            ShowRemaining = true;
            ShowTaskbarStrip = true;
            RefreshIntervalSeconds = 300;
            Language = "auto";
            HideUninstalledProviders = true;
            PrivacyMode = false;
            PersistConversationTitles = false;
            EnableCodex = true;
            EnableAntigravity = true;
            EnableClaudeCode = true;
            EnableCcSwitch = true;
            AgyPath = "";
            CodexHome = "";
            ClaudeConfigDir = "";
            CustomLeftDip = -1.0;
        }
    }

    public class QuotaSnapshot
    {
        public ProviderQuota Codex { get; set; }
        public ProviderQuota Antigravity { get; set; }
        public ProviderQuota Claude { get; set; }
        public ProviderQuota ClaudeCode { get; set; }
        public GlobalAnalytics Analytics { get; set; }
        public long LastUpdatedUnix { get; set; }

        public QuotaSnapshot()
        {
            Codex = CreateDefaultCodex();
            Antigravity = CreateDefaultAntigravity();
            Claude = CreateDefaultClaude();
            ClaudeCode = CreateDefaultClaudeCode();
            Analytics = new GlobalAnalytics();
        }

        public static ProviderQuota CreateDefaultCodex()
        {
            ProviderQuota q = new ProviderQuota();
            q.Id = "codex";
            q.DisplayName = "Codex";
            q.PoolTag = "";
            q.AccentHex = "#0E9F7F";
            q.TrackHex = "#E5E7EB";
            q.StatusMessage = L10n.T("Waiting to sync", "等待读取");
            return q;
        }

        public static ProviderQuota CreateDefaultAntigravity()
        {
            ProviderQuota q = new ProviderQuota();
            q.Id = "antigravity";
            q.DisplayName = "Antigravity";
            q.PoolTag = L10n.T("Gemini Pool", "Gemini 池");
            q.AccentHex = "#7C3AED";
            q.TrackHex = "#E5E7EB";
            q.StatusMessage = L10n.T("Waiting to sync", "等待读取");
            return q;
        }

        public static ProviderQuota CreateDefaultClaude()
        {
            ProviderQuota q = new ProviderQuota();
            q.Id = "claude";
            q.DisplayName = "Claude";
            q.PoolTag = L10n.T("Antigravity Pool", "反重力池");
            q.AccentHex = "#D97757";
            q.TrackHex = "#E5E7EB";
            q.StatusMessage = L10n.T("Waiting to sync", "等待读取");
            return q;
        }

        public static ProviderQuota CreateDefaultClaudeCode()
        {
            ProviderQuota q = new ProviderQuota();
            q.Id = "claude_code";
            q.DisplayName = "Claude Code";
            q.PoolTag = L10n.T("Local CLI", "本地 CLI");
            q.AccentHex = "#EA580C";
            q.TrackHex = "#E5E7EB";
            q.IsTelemetryOnly = true;
            q.StatusMessage = L10n.T("No local sessions found", "未找到本地会话");
            return q;
        }

        public List<ProviderQuota> AsList()
        {
            List<ProviderQuota> list = new List<ProviderQuota>();
            if (Codex != null) list.Add(Codex);
            if (Antigravity != null) list.Add(Antigravity);
            if (Claude != null) list.Add(Claude);
            return list;
        }

        // Auto-detect visible providers: hides uninstalled tools cleanly so Codex-only or
        // Claude-Code-only users never see broken Antigravity cards.
        public List<ProviderQuota> GetVisibleProviders(AppSettings settings)
        {
            bool hideMissing = settings == null || settings.HideUninstalledProviders;
            bool enCodex = settings == null || settings.EnableCodex;
            bool enAgy = settings == null || settings.EnableAntigravity;
            bool enCc = settings == null || settings.EnableClaudeCode;

            List<ProviderQuota> list = new List<ProviderQuota>();
            if (enCodex && Codex != null && (!hideMissing || Codex.HasData || Codex.IsDetected))
            {
                list.Add(Codex);
            }
            if (enAgy && Antigravity != null && (!hideMissing || Antigravity.HasData || Antigravity.IsDetected))
            {
                list.Add(Antigravity);
            }
            if (enAgy && Claude != null && (!hideMissing || Claude.HasData || Claude.IsDetected))
            {
                list.Add(Claude);
            }
            if (enCc && ClaudeCode != null && (ClaudeCode.HasData || (!hideMissing && ClaudeCode.IsDetected)))
            {
                list.Add(ClaudeCode);
            }
            return list;
        }
    }

    public static class CacheStore
    {
        public static string BaseDir
        {
            get
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(exeDir))
                {
                    exeDir = Environment.CurrentDirectory;
                }
                return exeDir.TrimEnd('\\');
            }
        }

        public static string DataDir
        {
            get { return Path.Combine(BaseDir, "data"); }
        }

        public static string CacheFilePath
        {
            get { return Path.Combine(DataDir, "cache.json"); }
        }

        public static string SettingsFilePath
        {
            get { return Path.Combine(DataDir, "settings.json"); }
        }

        public static AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    AppSettings loaded = ser.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        if (loaded.AgyPath == null) loaded.AgyPath = "";
                        if (loaded.CodexHome == null) loaded.CodexHome = "";
                        if (loaded.ClaudeConfigDir == null) loaded.ClaudeConfigDir = "";
                        if (string.IsNullOrEmpty(loaded.Language)) loaded.Language = "auto";
                        if (loaded.RefreshIntervalSeconds < 30) loaded.RefreshIntervalSeconds = 300;
                        // Backfill v2 boolean defaults when upgrading from v1.x settings.json
                        if (json.IndexOf("HideUninstalledProviders", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            loaded.HideUninstalledProviders = true;
                        }
                        if (json.IndexOf("EnableCodex", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            loaded.EnableCodex = true;
                            loaded.EnableAntigravity = true;
                            loaded.EnableClaudeCode = true;
                            loaded.EnableCcSwitch = true;
                        }
                        return loaded;
                    }
                }
            }
            catch
            {
            }
            return new AppSettings();
        }

        public static void WriteTextAtomic(string path, string content)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string tmpPath = path + ".tmp." + System.Diagnostics.Process.GetCurrentProcess().Id + "." + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (StreamWriter sw = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    sw.Write(content);
                    sw.Flush();
                    fs.Flush(true);
                }
                if (File.Exists(path))
                {
                    File.Replace(tmpPath, path, null, true);
                }
                else
                {
                    File.Move(tmpPath, path);
                }
            }
            catch
            {
                try
                {
                    if (File.Exists(tmpPath)) File.Delete(tmpPath);
                }
                catch
                {
                }
                throw;
            }
        }

        public static void SaveSettings(AppSettings settings)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(settings);
                WriteTextAtomic(SettingsFilePath, json);
            }
            catch
            {
            }
        }

        public static QuotaSnapshot LoadCache()
        {
            try
            {
                if (File.Exists(CacheFilePath))
                {
                    string json = File.ReadAllText(CacheFilePath, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    QuotaSnapshot snap = ser.Deserialize<QuotaSnapshot>(json);
                    if (snap != null)
                    {
                        if (snap.Codex == null) snap.Codex = QuotaSnapshot.CreateDefaultCodex();
                        if (snap.Antigravity == null) snap.Antigravity = QuotaSnapshot.CreateDefaultAntigravity();
                        if (snap.Claude == null) snap.Claude = QuotaSnapshot.CreateDefaultClaude();
                        if (snap.ClaudeCode == null) snap.ClaudeCode = QuotaSnapshot.CreateDefaultClaudeCode();
                        if (snap.Analytics == null) snap.Analytics = new GlobalAnalytics();
                        if (snap.Codex.HasData) { snap.Codex.IsCached = true; snap.Codex.IsDetected = true; }
                        if (snap.Antigravity.HasData) { snap.Antigravity.IsCached = true; snap.Antigravity.IsDetected = true; }
                        if (snap.Claude.HasData) { snap.Claude.IsCached = true; snap.Claude.IsDetected = true; }
                        if (snap.ClaudeCode.HasData) { snap.ClaudeCode.IsCached = true; snap.ClaudeCode.IsDetected = true; }
                        return snap;
                    }
                }
            }
            catch
            {
            }
            return new QuotaSnapshot();
        }

        public static void SaveCache(QuotaSnapshot snapshot)
        {
            SaveCache(snapshot, false);
        }

        public static void SaveCache(QuotaSnapshot snapshot, bool persistConversationTitles)
        {
            if (snapshot == null) return;
            List<string> savedTitles = null;
            List<SessionBurner> burners = (snapshot.Analytics != null) ? snapshot.Analytics.TopBurners7d : null;
            try
            {
                Directory.CreateDirectory(DataDir);
                // By default, never persist raw conversation prompt titles to cache.json on disk.
                if (!persistConversationTitles && burners != null && burners.Count > 0)
                {
                    savedTitles = new List<string>(burners.Count);
                    for (int i = 0; i < burners.Count; i++)
                    {
                        savedTitles.Add(burners[i].Title);
                        burners[i].Title = TokenLedgerService.FormatRedactedTitle(burners[i].ProviderId, i + 1);
                    }
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(snapshot);
                WriteTextAtomic(CacheFilePath, json);
            }
            catch
            {
            }
            finally
            {
                if (savedTitles != null && burners != null)
                {
                    for (int i = 0; i < savedTitles.Count && i < burners.Count; i++)
                    {
                        burners[i].Title = savedTitles[i];
                    }
                }
            }
        }
    }
}
