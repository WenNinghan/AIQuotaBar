using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AIQuotaBar
{
    public class ModelPriceRule
    {
        public string Pattern { get; set; }
        public double InputPerM { get; set; }
        public double CacheReadPerM { get; set; }
        public double OutputPerM { get; set; }

        public ModelPriceRule()
        {
            Pattern = "";
        }

        public ModelPriceRule(string pattern, double inputPerM, double cacheReadPerM, double outputPerM)
        {
            Pattern = pattern;
            InputPerM = inputPerM;
            CacheReadPerM = cacheReadPerM;
            OutputPerM = outputPerM;
        }
    }

    public class PricingConfig
    {
        public string Note { get; set; }
        public double CodexMonthlyPlanUsd { get; set; }
        public double AntigravityMonthlyPlanUsd { get; set; }
        public double ClaudeCodeMonthlyPlanUsd { get; set; }
        public List<ModelPriceRule> Rules { get; set; }

        public PricingConfig()
        {
            Note = "USD per 1M tokens & monthly subscription fees for 30-day ROI calculation.";
            CodexMonthlyPlanUsd = 200.0;
            AntigravityMonthlyPlanUsd = 20.0;
            ClaudeCodeMonthlyPlanUsd = 0.0;
            Rules = new List<ModelPriceRule>();
        }

        public static PricingConfig CreateDefault()
        {
            PricingConfig cfg = new PricingConfig();
            // Anthropic Claude public models
            cfg.Rules.Add(new ModelPriceRule("opus", 5.00, 0.50, 25.00));
            cfg.Rules.Add(new ModelPriceRule("sonnet", 3.00, 0.30, 15.00));
            cfg.Rules.Add(new ModelPriceRule("haiku", 1.00, 0.10, 5.00));
            cfg.Rules.Add(new ModelPriceRule("claude", 3.00, 0.30, 15.00));
            // OpenAI Codex / GPT / o-series public models (MUST precede generic Gemini "pro" rule)
            cfg.Rules.Add(new ModelPriceRule("gpt-5-pro", 15.00, 1.50, 120.00));
            cfg.Rules.Add(new ModelPriceRule("o3-pro", 20.00, 5.00, 80.00));
            cfg.Rules.Add(new ModelPriceRule("gpt-5", 2.50, 0.25, 15.00));
            cfg.Rules.Add(new ModelPriceRule("gpt-4", 2.50, 0.25, 10.00));
            cfg.Rules.Add(new ModelPriceRule("o3", 2.00, 0.50, 8.00));
            cfg.Rules.Add(new ModelPriceRule("o4", 1.10, 0.275, 4.40));
            cfg.Rules.Add(new ModelPriceRule("codex", 2.50, 0.25, 15.00));
            cfg.Rules.Add(new ModelPriceRule("gpt", 2.50, 0.25, 15.00));
            // Google Gemini public models
            cfg.Rules.Add(new ModelPriceRule("gemini-2.5-pro", 2.00, 0.20, 12.00));
            cfg.Rules.Add(new ModelPriceRule("pro", 2.00, 0.20, 12.00));
            cfg.Rules.Add(new ModelPriceRule("flash", 0.50, 0.05, 3.00));
            cfg.Rules.Add(new ModelPriceRule("gemini", 1.25, 0.125, 8.00));
            // Fallback
            cfg.Rules.Add(new ModelPriceRule("*", 2.00, 0.20, 10.00));
            return cfg;
        }

        public ModelPriceRule Match(string modelName, string defaultFamily)
        {
            string m = string.IsNullOrEmpty(modelName) ? "" : modelName.ToLowerInvariant();
            if (Rules != null)
            {
                for (int i = 0; i < Rules.Count; i++)
                {
                    ModelPriceRule r = Rules[i];
                    if (r == null || string.IsNullOrEmpty(r.Pattern)) continue;
                    string p = r.Pattern.ToLowerInvariant();
                    if (p == "*") continue;
                    if (m.Length > 0 && m.Contains(p)) return r;
                }
                if (!string.IsNullOrEmpty(defaultFamily))
                {
                    string fam = defaultFamily.ToLowerInvariant();
                    for (int i = 0; i < Rules.Count; i++)
                    {
                        ModelPriceRule r = Rules[i];
                        if (r != null && !string.IsNullOrEmpty(r.Pattern) && r.Pattern.ToLowerInvariant() == fam)
                        {
                            return r;
                        }
                    }
                }
                for (int i = 0; i < Rules.Count; i++)
                {
                    ModelPriceRule r = Rules[i];
                    if (r != null && r.Pattern == "*") return r;
                }
            }
            return new ModelPriceRule("*", 2.0, 0.2, 10.0);
        }

        public static string PricingFilePath
        {
            get { return Path.Combine(CacheStore.DataDir, "pricing.json"); }
        }

        public static PricingConfig LoadOrCreate()
        {
            return LoadOrCreateFromPath(PricingFilePath);
        }

        internal static PricingConfig LoadOrCreateFromPath(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    PricingConfig loaded = ser.Deserialize<PricingConfig>(json);
                    if (loaded != null && loaded.Rules != null && loaded.Rules.Count > 0)
                    {
                        bool missingCodex = json.IndexOf("\"CodexMonthlyPlanUsd\"", StringComparison.OrdinalIgnoreCase) < 0;
                        bool missingAgy = json.IndexOf("\"AntigravityMonthlyPlanUsd\"", StringComparison.OrdinalIgnoreCase) < 0;
                        bool missingCc = json.IndexOf("\"ClaudeCodeMonthlyPlanUsd\"", StringComparison.OrdinalIgnoreCase) < 0;
                        if (missingCodex || missingAgy || missingCc)
                        {
                            if (missingCodex) loaded.CodexMonthlyPlanUsd = 200.0;
                            if (missingAgy) loaded.AntigravityMonthlyPlanUsd = 20.0;
                            if (missingCc) loaded.ClaudeCodeMonthlyPlanUsd = 0.0;
                            SaveFormatted(loaded, path);
                        }
                        return loaded;
                    }
                }
                PricingConfig def = CreateDefault();
                SaveFormatted(def, path);
                return def;
            }
            catch
            {
                return CreateDefault();
            }
        }

        internal static void SaveFormatted(PricingConfig cfg, string path)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            string noteVal = string.IsNullOrEmpty(cfg.Note)
                ? "USD per 1M tokens & monthly subscription fees for 30-day ROI calculation."
                : cfg.Note;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            sb.Append("  \"Note\": ").Append(ser.Serialize(noteVal)).AppendLine(",");
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"CodexMonthlyPlanUsd\": {0:0.##},\r\n", cfg.CodexMonthlyPlanUsd);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"AntigravityMonthlyPlanUsd\": {0:0.##},\r\n", cfg.AntigravityMonthlyPlanUsd);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"ClaudeCodeMonthlyPlanUsd\": {0:0.##},\r\n", cfg.ClaudeCodeMonthlyPlanUsd);
            sb.AppendLine("  \"Rules\": [");
            for (int i = 0; i < cfg.Rules.Count; i++)
            {
                ModelPriceRule r = cfg.Rules[i];
                if (r == null) continue;
                string patJson = ser.Serialize(r.Pattern ?? "");
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "    {{ \"Pattern\": {0}, \"InputPerM\": {1:0.###}, \"CacheReadPerM\": {2:0.###}, \"OutputPerM\": {3:0.###} }}{4}",
                    patJson, r.InputPerM, r.CacheReadPerM, r.OutputPerM,
                    (i < cfg.Rules.Count - 1) ? "," : "");
                sb.AppendLine();
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            CacheStore.WriteTextAtomic(path, sb.ToString());
        }
    }

    public class DailySpendPoint
    {
        public string DateLabel { get; set; }
        public double CostUsd { get; set; }
        public long TotalTokens { get; set; }

        public DailySpendPoint()
        {
            DateLabel = "";
        }
    }

    public class SessionBurner
    {
        public string ProviderId { get; set; }
        public string Title { get; set; }
        public long TotalTokens { get; set; }
        public double EquivalentCostUsd { get; set; }
        public long MaxContextTokens { get; set; }
        public bool HasContextBloat { get; set; }
        public int TurnCount { get; set; }

        public SessionBurner()
        {
            ProviderId = "antigravity";
            Title = "";
        }
    }

    public class ChannelBreakdown
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Subtitle { get; set; }
        public string AccentHex { get; set; }
        public long Tokens30d { get; set; }
        public double CostUsd30d { get; set; }
        public long Tokens7d { get; set; }
        public double CostUsd7d { get; set; }
        public long Uncached7d { get; set; }
        public long CacheRead7d { get; set; }
        public long CacheWrite7d { get; set; }
        public long Output7d { get; set; }
        public int TurnCount30d { get; set; }

        public ChannelBreakdown()
        {
            Id = "";
            DisplayName = "";
            Subtitle = "";
            AccentHex = "#64748B";
        }

        public double GetCacheHitPercent7d()
        {
            long totalIn = Uncached7d + CacheRead7d + CacheWrite7d;
            if (totalIn <= 0) return 0.0;
            return (CacheRead7d * 100.0) / totalIn;
        }
    }

    public class ModelFamilySummary
    {
        public string FamilyId { get; set; }
        public string DisplayName { get; set; }
        public string SourcesLabel { get; set; }
        public string IconId { get; set; }
        public string AccentHex { get; set; }
        public long Tokens7d { get; set; }
        public double CostUsd7d { get; set; }
        public long Tokens30d { get; set; }
        public double CostUsd30d { get; set; }
        public long Uncached7d { get; set; }
        public long CacheRead7d { get; set; }
        public long Output7d { get; set; }

        public ModelFamilySummary()
        {
            FamilyId = "";
            DisplayName = "";
            SourcesLabel = "";
            IconId = "antigravity";
            AccentHex = "#64748B";
        }

        public double GetCacheHitPercent7d()
        {
            long totalIn = Uncached7d + CacheRead7d;
            if (totalIn <= 0) return 0.0;
            return (CacheRead7d * 100.0) / totalIn;
        }
    }

    public class GlobalAnalytics
    {
        public long Rolling30dTokens { get; set; }
        public double Rolling30dCostUsd { get; set; }
        public double Subscription30dCostUsd { get; set; }
        public double PaygApi30dCostUsd { get; set; }
        public double MonthlyPlanTotalUsd { get; set; }
        public double RoiMultiplier { get; set; }
        public List<DailySpendPoint> Daily7d { get; set; }
        public List<SessionBurner> TopBurners7d { get; set; }
        public List<ChannelBreakdown> Channels { get; set; }
        public List<ModelFamilySummary> Families { get; set; }
        public ChannelBreakdown ClaudeCodeChannel { get; set; }
        public ChannelBreakdown ExtraToolsChannel { get; set; }

        public GlobalAnalytics()
        {
            Daily7d = new List<DailySpendPoint>();
            TopBurners7d = new List<SessionBurner>();
            Channels = new List<ChannelBreakdown>();
            Families = new List<ModelFamilySummary>();
        }

        public double ComputeAverageCacheHit7d()
        {
            long cr = 0L;
            long totalIn = 0L;
            if (Families != null)
            {
                for (int i = 0; i < Families.Count; i++)
                {
                    cr += Families[i].CacheRead7d;
                    totalIn += Families[i].Uncached7d + Families[i].CacheRead7d;
                }
            }
            if (totalIn <= 0) return 0.0;
            return (cr * 100.0) / totalIn;
        }
    }

    public class WindowUsageStats
    {
        public long UncachedInputTokens { get; set; }
        public long CacheReadTokens { get; set; }
        public long CacheWriteTokens { get; set; }
        public long OutputTokens { get; set; }
        public long TotalTokens { get; set; }
        public double EquivalentCostUsd { get; set; }
        public double UsedPercent { get; set; }
        public double EstimatedCapUsd { get; set; }
        public bool HasEstimate { get; set; }
        public string EstimateNote { get; set; }
        public int TurnCount { get; set; }

        public WindowUsageStats()
        {
            EstimateNote = "";
        }

        public double GetCacheHitPercent()
        {
            long totalIn = UncachedInputTokens + CacheReadTokens + CacheWriteTokens;
            if (totalIn <= 0) return 0.0;
            return (CacheReadTokens * 100.0) / totalIn;
        }

        public void FinalizeEstimate(double usedPercent)
        {
            TotalTokens = UncachedInputTokens + CacheReadTokens + CacheWriteTokens + OutputTokens;
            UsedPercent = usedPercent;
            if (usedPercent >= 5.0 && EquivalentCostUsd > 0.01)
            {
                EstimatedCapUsd = EquivalentCostUsd / (usedPercent / 100.0);
                HasEstimate = true;
                EstimateNote = L10n.IsZh
                    ? string.Format(CultureInfo.InvariantCulture, "按本周期已用 {0:0.#}% 推算", usedPercent)
                    : string.Format(CultureInfo.InvariantCulture, "Est. from {0:0.#}% cycle burn", usedPercent);
            }
            else
            {
                EstimatedCapUsd = 0.0;
                HasEstimate = false;
                EstimateNote = "";
            }
        }

        public WindowUsageStats Clone()
        {
            WindowUsageStats c = new WindowUsageStats();
            c.UncachedInputTokens = UncachedInputTokens;
            c.CacheReadTokens = CacheReadTokens;
            c.CacheWriteTokens = CacheWriteTokens;
            c.OutputTokens = OutputTokens;
            c.TotalTokens = TotalTokens;
            c.EquivalentCostUsd = EquivalentCostUsd;
            c.UsedPercent = UsedPercent;
            c.EstimatedCapUsd = EstimatedCapUsd;
            c.HasEstimate = HasEstimate;
            c.EstimateNote = EstimateNote;
            c.TurnCount = TurnCount;
            return c;
        }
    }

    public class ProviderUsageStats
    {
        public WindowUsageStats FiveHour { get; set; }
        public WindowUsageStats Weekly { get; set; }
        public bool HasAny { get; set; }

        public ProviderUsageStats Clone()
        {
            ProviderUsageStats c = new ProviderUsageStats();
            c.HasAny = HasAny;
            if (FiveHour != null) c.FiveHour = FiveHour.Clone();
            if (Weekly != null) c.Weekly = Weekly.Clone();
            return c;
        }
    }

    public static class TokenFormatter
    {
        public static string FormatTokens(long tokens)
        {
            if (tokens <= 0) return "0";
            if (tokens >= 1000000000L)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:0.##}B", tokens / 1000000000.0);
            }
            if (tokens >= 1000000L)
            {
                double m = tokens / 1000000.0;
                return string.Format(CultureInfo.InvariantCulture, m >= 100.0 ? "{0:0.#}M" : "{0:0.##}M", m);
            }
            if (tokens >= 1000L)
            {
                double k = tokens / 1000.0;
                return string.Format(CultureInfo.InvariantCulture, k >= 100.0 ? "{0:0}K" : "{0:0.#}K", k);
            }
            return tokens.ToString(CultureInfo.InvariantCulture);
        }

        public static string FormatUsd(double usd)
        {
            if (usd < 0.0) usd = 0.0;
            if (usd >= 100.0) return string.Format(CultureInfo.InvariantCulture, "${0:0}", Math.Round(usd));
            if (usd >= 10.0) return string.Format(CultureInfo.InvariantCulture, "${0:0.#}", usd);
            return string.Format(CultureInfo.InvariantCulture, "${0:0.##}", usd);
        }
    }

    public static class TokenLedgerService
    {
        internal class TurnEntry
        {
            public long UnixSec;
            public string Model;
            public long UncachedIn;
            public long CacheRead;
            public long CacheWrite;
            public long Output;
            public double ObservedUsedPct;
            public long ObservedResetUnix;
        }

        internal class CachedFileData
        {
            public long LastWriteTicks;
            public long FileLength;
            public long LastAccessedTicks;
            public string Title;
            public List<TurnEntry> Turns;
        }

        private struct CycleSample
        {
            public long UnixSec;
            public double Pct;
            public double CostUsd;
        }

        private class CycleBucket
        {
            public List<CycleSample> Samples = new List<CycleSample>();

            public void Add(long unixSec, double pct, double costUsd)
            {
                Samples.Add(new CycleSample { UnixSec = unixSec, Pct = pct, CostUsd = costUsd });
            }

            // Computes delta% and cost strictly EXCLUDING the fencepost turn that established MinPct.
            public void ComputeDelta(out double minPct, out double maxPct, out double deltaPct, out double deltaCostUsd)
            {
                minPct = 999.0;
                maxPct = -1.0;
                deltaPct = 0.0;
                deltaCostUsd = 0.0;
                if (Samples.Count == 0) return;

                Samples.Sort(delegate(CycleSample a, CycleSample b)
                {
                    int cmp = a.UnixSec.CompareTo(b.UnixSec);
                    return cmp != 0 ? cmp : a.Pct.CompareTo(b.Pct);
                });

                int minIdx = 0;
                for (int i = 0; i < Samples.Count; i++)
                {
                    if (Samples[i].Pct < minPct)
                    {
                        minPct = Samples[i].Pct;
                        minIdx = i;
                    }
                    if (Samples[i].Pct > maxPct)
                    {
                        maxPct = Samples[i].Pct;
                    }
                }
                deltaPct = (maxPct >= minPct && minPct < 900.0) ? (maxPct - minPct) : 0.0;
                // Exclude the baseline fencepost sample at minIdx (and any earlier samples) from delta cost.
                for (int i = minIdx + 1; i < Samples.Count; i++)
                {
                    deltaCostUsd += Samples[i].CostUsd;
                }
            }
        }

        private const int MaxCacheEntries = 512;
        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, CachedFileData> FileCache =
            new Dictionary<string, CachedFileData>(StringComparer.OrdinalIgnoreCase);

        private static readonly Regex RxUuid = new Regex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);

        private class FamilyAccumulator
        {
            public ModelFamilySummary Summary;
            public HashSet<string> Sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        private static void PutFileCache(string key, CachedFileData data)
        {
            data.LastAccessedTicks = DateTime.UtcNow.Ticks;
            lock (CacheLock)
            {
                if (FileCache.Count >= MaxCacheEntries && !FileCache.ContainsKey(key))
                {
                    // Evict oldest 25% least-recently-used entries instead of flushing everything.
                    List<KeyValuePair<string, long>> order = new List<KeyValuePair<string, long>>(FileCache.Count);
                    foreach (KeyValuePair<string, CachedFileData> kv in FileCache)
                    {
                        order.Add(new KeyValuePair<string, long>(kv.Key, kv.Value.LastAccessedTicks));
                    }
                    order.Sort(delegate(KeyValuePair<string, long> a, KeyValuePair<string, long> b)
                    {
                        return a.Value.CompareTo(b.Value);
                    });
                    int evictCount = Math.Max(1, order.Count / 4);
                    for (int i = 0; i < evictCount; i++)
                    {
                        FileCache.Remove(order[i].Key);
                    }
                }
                FileCache[key] = data;
            }
        }

        internal static void EvictStaleCacheEntries(DateTime cutoffUtc, HashSet<string> activePaths)
        {
            long cutoffTicks = cutoffUtc.Ticks;
            lock (CacheLock)
            {
                if (FileCache.Count == 0) return;
                List<string> stale = new List<string>();
                foreach (KeyValuePair<string, CachedFileData> kv in FileCache)
                {
                    if (kv.Value.LastWriteTicks < cutoffTicks ||
                        (activePaths != null && !activePaths.Contains(kv.Key) && !File.Exists(kv.Key)))
                    {
                        stale.Add(kv.Key);
                    }
                }
                for (int i = 0; i < stale.Count; i++)
                {
                    FileCache.Remove(stale[i]);
                }
            }
        }

        internal static int GetFileCacheCount()
        {
            lock (CacheLock) { return FileCache.Count; }
        }

        internal static void ClearFileCacheForTests()
        {
            lock (CacheLock) { FileCache.Clear(); }
        }

        public static void EnrichSnapshot(
            QuotaSnapshot snap,
            string configuredCodexHome,
            string configuredClaudeDir,
            bool enableCodex,
            bool enableAntigravity,
            bool enableClaudeCode,
            bool enableCcSwitch,
            bool redactTitles)
        {
            if (snap == null) return;
            try
            {
                PricingConfig pricing = PricingConfig.LoadOrCreate();
                long now = TimeFormatter.NowUnix();

                DateTime todayLocal = DateTime.Now.Date;
                DateTime day0Local = todayLocal.AddDays(-6);
                List<DailySpendPoint> daily7d = new List<DailySpendPoint>();
                for (int d = 0; d < 7; d++)
                {
                    DailySpendPoint pt = new DailySpendPoint();
                    pt.DateLabel = day0Local.AddDays(d).ToString("MM/dd", CultureInfo.InvariantCulture);
                    daily7d.Add(pt);
                }

                long rolling30dStart = now - 30L * 86400L;
                long rolling7dStart = now - 7L * 86400L;
                long monthTokens = 0L;
                double monthCost = 0.0;
                List<SessionBurner> allBurners = new List<SessionBurner>();

                ChannelBreakdown chCodex = MakeChannel("codex", "Codex", L10n.T("OpenAI Plan", "OpenAI 订阅"), "#10A37F");
                ChannelBreakdown chAgyGem = MakeChannel("antigravity", "Antigravity", L10n.T("Gemini Pool", "Gemini 池"), "#7C3AED");
                ChannelBreakdown chAgyClaude = MakeChannel("claude", L10n.T("Claude (AGY)", "Claude (反重力)"), L10n.T("Antigravity Pool", "反重力池"), "#D97757");
                ChannelBreakdown chClaudeCode = MakeChannel("claude_code", "Claude Code", L10n.T("Local CLI / API", "自接 / API"), "#EA580C");
                ChannelBreakdown chExtra = MakeChannel("other", L10n.T("Other Tools", "其他工具"), L10n.T("CC-Switch", "CC-Switch 补齐"), "#64748B");

                Dictionary<string, FamilyAccumulator> families = InitFamilyMap();
                HashSet<string> activeCachePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> nativeClaudeFingerprints = new HashSet<string>(StringComparer.Ordinal);

                // 1. Codex (decoupled from snap.Codex.HasData so 30d/7d/Top3 ledger always populates)
                if (enableCodex && snap.Codex != null)
                {
                    snap.Codex.UsageStats = ScanCodex(
                        configuredCodexHome, snap.Codex, pricing, now,
                        rolling30dStart, rolling7dStart, day0Local,
                        daily7d, allBurners, chCodex, families, activeCachePaths, ref monthTokens, ref monthCost);
                    if (chCodex.Tokens30d > 0 || chCodex.TurnCount30d > 0)
                    {
                        snap.Codex.IsDetected = true;
                    }
                }

                // 2. Antigravity (Gemini + Claude/GPT pools)
                if (enableAntigravity)
                {
                    ProviderUsageStats gemStats;
                    ProviderUsageStats claudeStats;
                    ScanAntigravity(
                        snap.Antigravity, snap.Claude, pricing, now,
                        rolling30dStart, rolling7dStart, day0Local,
                        daily7d, allBurners, chAgyGem, chAgyClaude, families, activeCachePaths, ref monthTokens, ref monthCost,
                        out gemStats, out claudeStats);
                    if (snap.Antigravity != null) snap.Antigravity.UsageStats = gemStats;
                    if (snap.Claude != null) snap.Claude.UsageStats = claudeStats;
                }

                // 3. Native Claude Code (~/.claude/projects or CLAUDE_CONFIG_DIR)
                if (enableClaudeCode)
                {
                    ProviderUsageStats ccStats = ScanClaudeCode(
                        configuredClaudeDir, pricing, now,
                        rolling30dStart, rolling7dStart, day0Local,
                        daily7d, allBurners, chClaudeCode, families, activeCachePaths, nativeClaudeFingerprints, ref monthTokens, ref monthCost);
                    if (snap.ClaudeCode != null)
                    {
                        snap.ClaudeCode.UsageStats = ccStats;
                        if (ccStats.HasAny || chClaudeCode.Tokens30d > 0)
                        {
                            snap.ClaudeCode.HasData = true;
                            snap.ClaudeCode.IsDetected = true;
                            snap.ClaudeCode.IsCached = false;
                            snap.ClaudeCode.FetchedAtUnix = now;
                            snap.ClaudeCode.StatusMessage = L10n.T("Live local logs", "本地实时日志");
                        }
                    }
                }

                // 4. Read-only CC-Switch extra channels (granular fingerprint de-dup against native Claude Code)
                if (enableCcSwitch)
                {
                    ScanCcSwitchExtras(
                        rolling30dStart, rolling7dStart, now, day0Local,
                        pricing, nativeClaudeFingerprints, daily7d, chClaudeCode, chExtra, families,
                        ref monthTokens, ref monthCost);
                }

                // Evict stale or deleted entries from FileCache so memory stays bounded during multi-week runs.
                DateTime evictCutoffUtc = TimeFormatter.FromUnixSecondsLocal(rolling30dStart - 86400L).ToUniversalTime();
                EvictStaleCacheEntries(evictCutoffUtc, activeCachePaths);

                // Top 3 Burners across all native tools
                allBurners.Sort(delegate(SessionBurner a, SessionBurner b)
                {
                    return b.EquivalentCostUsd.CompareTo(a.EquivalentCostUsd);
                });
                List<SessionBurner> top3 = new List<SessionBurner>();
                for (int i = 0; i < Math.Min(3, allBurners.Count); i++)
                {
                    SessionBurner sb = allBurners[i];
                    if (redactTitles)
                    {
                        sb.Title = FormatRedactedTitle(sb.ProviderId, i + 1);
                    }
                    top3.Add(sb);
                }

                // Build ordered non-zero Channel list for the mix bar
                List<ChannelBreakdown> channels = new List<ChannelBreakdown>();
                ChannelBreakdown[] allCh = new ChannelBreakdown[] { chAgyGem, chCodex, chAgyClaude, chClaudeCode, chExtra };
                for (int i = 0; i < allCh.Length; i++)
                {
                    if (allCh[i].Tokens30d > 0 || allCh[i].CostUsd30d > 0.001)
                    {
                        channels.Add(allCh[i]);
                    }
                }
                channels.Sort(delegate(ChannelBreakdown a, ChannelBreakdown b)
                {
                    return b.CostUsd30d.CompareTo(a.CostUsd30d);
                });

                // Build ordered non-zero Model Families
                List<ModelFamilySummary> famList = new List<ModelFamilySummary>();
                foreach (KeyValuePair<string, FamilyAccumulator> kv in families)
                {
                    ModelFamilySummary fs = kv.Value.Summary;
                    if (fs.Tokens30d > 0 || fs.CostUsd30d > 0.001)
                    {
                        List<string> srcs = new List<string>(kv.Value.Sources);
                        fs.SourcesLabel = string.Join(" + ", srcs.ToArray());
                        famList.Add(fs);
                    }
                }
                famList.Sort(delegate(ModelFamilySummary a, ModelFamilySummary b)
                {
                    return b.CostUsd30d.CompareTo(a.CostUsd30d);
                });

                // Subscription ROI: ONLY include subscription-plan pools in numerator & denominator;
                // exclude pay-as-you-go API channels (Claude Code when plan == 0, CC-Switch extra tools).
                bool codexActive = chCodex.Tokens30d > 0 || (snap.Codex != null && snap.Codex.HasData);
                bool agyActive = chAgyGem.Tokens30d > 0 || chAgyClaude.Tokens30d > 0 || (snap.Antigravity != null && snap.Antigravity.HasData);
                double subValue30d;
                double payg30d;
                double planTotal;
                double roiMult;
                ComputeSubscriptionRoi(
                    chCodex.CostUsd30d,
                    chAgyGem.CostUsd30d,
                    chAgyClaude.CostUsd30d,
                    chClaudeCode.CostUsd30d,
                    chExtra.CostUsd30d,
                    pricing,
                    codexActive,
                    agyActive,
                    out subValue30d,
                    out payg30d,
                    out planTotal,
                    out roiMult);

                GlobalAnalytics ga = new GlobalAnalytics();
                ga.Rolling30dTokens = monthTokens;
                ga.Rolling30dCostUsd = monthCost;
                ga.Subscription30dCostUsd = subValue30d;
                ga.PaygApi30dCostUsd = payg30d;
                ga.MonthlyPlanTotalUsd = planTotal;
                ga.RoiMultiplier = roiMult;
                ga.Daily7d = daily7d;
                ga.TopBurners7d = top3;
                ga.Channels = channels;
                ga.Families = famList;
                ga.ClaudeCodeChannel = (chClaudeCode.Tokens30d > 0 || chClaudeCode.CostUsd30d > 0.001) ? chClaudeCode : null;
                ga.ExtraToolsChannel = (chExtra.Tokens30d > 0 || chExtra.CostUsd30d > 0.001) ? chExtra : null;
                snap.Analytics = ga;
            }
            catch
            {
            }
        }

        internal static void ComputeSubscriptionRoi(
            double codex30d,
            double agyGem30d,
            double agyClaude30d,
            double claudeCode30d,
            double extra30d,
            PricingConfig pricing,
            bool codexActive,
            bool agyActive,
            out double subscriptionValue30d,
            out double paygApiCost30d,
            out double planTotalUsd,
            out double roiMultiplier)
        {
            if (pricing == null) pricing = PricingConfig.CreateDefault();
            subscriptionValue30d = 0.0;
            paygApiCost30d = extra30d;
            double activePlan = 0.0;

            if (pricing.CodexMonthlyPlanUsd > 0.0)
            {
                subscriptionValue30d += codex30d;
                if (codexActive || codex30d > 0.0) activePlan += pricing.CodexMonthlyPlanUsd;
            }
            else
            {
                paygApiCost30d += codex30d;
            }

            if (pricing.AntigravityMonthlyPlanUsd > 0.0)
            {
                subscriptionValue30d += agyGem30d + agyClaude30d;
                if (agyActive || agyGem30d > 0.0 || agyClaude30d > 0.0) activePlan += pricing.AntigravityMonthlyPlanUsd;
            }
            else
            {
                paygApiCost30d += agyGem30d + agyClaude30d;
            }

            // Claude Code is pay-as-you-go API by default unless user sets ClaudeCodeMonthlyPlanUsd > 0.
            if (pricing.ClaudeCodeMonthlyPlanUsd > 0.0)
            {
                subscriptionValue30d += claudeCode30d;
                if (claudeCode30d > 0.0) activePlan += pricing.ClaudeCodeMonthlyPlanUsd;
            }
            else
            {
                paygApiCost30d += claudeCode30d;
            }

            double configuredSum = pricing.CodexMonthlyPlanUsd + pricing.AntigravityMonthlyPlanUsd + pricing.ClaudeCodeMonthlyPlanUsd;
            planTotalUsd = activePlan > 0.0 ? activePlan : (configuredSum > 0.0 ? configuredSum : 0.0);
            roiMultiplier = planTotalUsd > 0.0 ? (subscriptionValue30d / planTotalUsd) : 0.0;
        }

        public static string FormatRedactedTitle(string providerId, int rank)
        {
            string label = "AI";
            if (providerId == "codex") label = "Codex";
            else if (providerId == "antigravity") label = "Antigravity";
            else if (providerId == "claude" || providerId == "claude_code") label = "Claude";
            return L10n.IsZh
                ? string.Format("{0} 会话 #{1}", label, rank)
                : string.Format(CultureInfo.InvariantCulture, "{0} Session #{1}", label, rank);
        }

        private static ChannelBreakdown MakeChannel(string id, string name, string sub, string hex)
        {
            ChannelBreakdown c = new ChannelBreakdown();
            c.Id = id;
            c.DisplayName = name;
            c.Subtitle = sub;
            c.AccentHex = hex;
            return c;
        }

        private static Dictionary<string, FamilyAccumulator> InitFamilyMap()
        {
            Dictionary<string, FamilyAccumulator> map = new Dictionary<string, FamilyAccumulator>(StringComparer.OrdinalIgnoreCase);
            map["gemini"] = MakeFam("gemini", L10n.T("Gemini Family", "Gemini 家族"), "antigravity", "#7C3AED");
            map["gpt"] = MakeFam("gpt", L10n.T("GPT / Codex Family", "GPT / Codex 家族"), "codex", "#10A37F");
            map["claude"] = MakeFam("claude", L10n.T("Claude Family", "Claude 家族"), "claude", "#D97757");
            map["other"] = MakeFam("other", L10n.T("Other Models", "其他模型"), "other", "#64748B");
            return map;
        }

        private static FamilyAccumulator MakeFam(string id, string name, string iconId, string hex)
        {
            FamilyAccumulator fa = new FamilyAccumulator();
            fa.Summary = new ModelFamilySummary
            {
                FamilyId = id,
                DisplayName = name,
                IconId = iconId,
                AccentHex = hex
            };
            return fa;
        }

        internal static string ClassifyFamily(string modelName, string defaultFamily)
        {
            string m = string.IsNullOrEmpty(modelName) ? "" : modelName.ToLowerInvariant();
            if (m.Contains("claude") || m.Contains("opus") || m.Contains("sonnet") || m.Contains("haiku")) return "claude";
            if (m.Contains("gemini") || m.Contains("gemma")) return "gemini";
            if (m.Contains("gpt") || m.Contains("codex") || m.StartsWith("o1") || m.StartsWith("o3") || m.StartsWith("o4")) return "gpt";
            if (!string.IsNullOrEmpty(defaultFamily)) return defaultFamily;
            return "other";
        }

        private static void AddChannelAndFamily(
            long unixSec, long rolling30dStart, long rolling7dStart,
            long uncachedIn, long cacheRead, long cacheWrite, long output, double cost,
            ChannelBreakdown ch, Dictionary<string, FamilyAccumulator> families,
            string familyId, string sourceLabel)
        {
            long tot = uncachedIn + cacheRead + cacheWrite + output;
            if (unixSec >= rolling30dStart)
            {
                ch.Tokens30d += tot;
                ch.CostUsd30d += cost;
                ch.TurnCount30d++;
            }
            if (unixSec >= rolling7dStart)
            {
                ch.Tokens7d += tot;
                ch.CostUsd7d += cost;
                ch.Uncached7d += uncachedIn;
                ch.CacheRead7d += cacheRead;
                ch.CacheWrite7d += cacheWrite;
                ch.Output7d += output;
            }

            FamilyAccumulator fa;
            if (!families.TryGetValue(familyId, out fa)) fa = families["other"];
            if (unixSec >= rolling30dStart)
            {
                fa.Summary.Tokens30d += tot;
                fa.Summary.CostUsd30d += cost;
                if (!string.IsNullOrEmpty(sourceLabel)) fa.Sources.Add(sourceLabel);
            }
            if (unixSec >= rolling7dStart)
            {
                fa.Summary.Tokens7d += tot;
                fa.Summary.CostUsd7d += cost;
                fa.Summary.Uncached7d += uncachedIn + cacheWrite;
                fa.Summary.CacheRead7d += cacheRead;
                fa.Summary.Output7d += output;
            }
        }

        private static long ComputeWindowStart(QuotaWindow w, long defaultDurationSec, long nowUnix)
        {
            if (w != null && w.HasResetTime && w.ResetAtUnix > 0)
            {
                long dur = w.WindowMinutes > 0 ? (long)w.WindowMinutes * 60L : defaultDurationSec;
                long start = w.ResetAtUnix - dur;
                if (start > 0 && start <= nowUnix) return start;
            }
            return nowUnix - defaultDurationSec;
        }

        private static void RecordDailyAnd30d(
            long unixSec, long totTokens, double cost,
            long rolling30dStart, DateTime day0Local,
            List<DailySpendPoint> daily7d,
            ref long monthTokens, ref double monthCost)
        {
            if (unixSec >= rolling30dStart)
            {
                monthTokens += totTokens;
                monthCost += cost;
            }
            DateTime localDay = TimeFormatter.FromUnixSecondsLocal(unixSec).Date;
            int idx = (int)(localDay - day0Local).TotalDays;
            if (idx >= 0 && idx < 7)
            {
                daily7d[idx].CostUsd += cost;
                daily7d[idx].TotalTokens += totTokens;
            }
        }

        private static Dictionary<string, string> LoadCodexTitles(string configuredCodexHome)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<string> sessionDirs = CodexProvider.GetCandidateSessionDirs(configuredCodexHome);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            for (int i = 0; i < sessionDirs.Count; i++)
            {
                try
                {
                    DirectoryInfo parent = Directory.GetParent(sessionDirs[i]);
                    if (parent == null) continue;
                    string idxPath = Path.Combine(parent.FullName, "session_index.jsonl");
                    if (!File.Exists(idxPath)) continue;
                    using (FileStream fs = new FileStream(idxPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            if (line.Length < 10) continue;
                            try
                            {
                                Dictionary<string, object> obj = ser.DeserializeObject(line) as Dictionary<string, object>;
                                if (obj == null) continue;
                                object idObj, nameObj;
                                if (obj.TryGetValue("id", out idObj) && obj.TryGetValue("thread_name", out nameObj) && idObj != null && nameObj != null)
                                {
                                    string id = idObj.ToString().Trim();
                                    string name = CleanTitle(nameObj.ToString());
                                    if (id.Length > 0 && name.Length > 0) map[id] = name;
                                }
                            }
                            catch
                            {
                            }
                        }
                    }
                }
                catch
                {
                }
            }
            return map;
        }

        private static ProviderUsageStats ScanCodex(
            string configuredCodexHome,
            ProviderQuota codex,
            PricingConfig pricing,
            long nowUnix,
            long rolling30dStart,
            long rolling7dStart,
            DateTime day0Local,
            List<DailySpendPoint> daily7d,
            List<SessionBurner> allBurners,
            ChannelBreakdown chCodex,
            Dictionary<string, FamilyAccumulator> families,
            HashSet<string> activeCachePaths,
            ref long monthTokens,
            ref double monthCost)
        {
            ProviderUsageStats res = new ProviderUsageStats();
            QuotaWindow w7 = (codex.SecondaryWindow != null && codex.SecondaryWindow.WindowMinutes >= 9000)
                ? codex.SecondaryWindow
                : codex.PrimaryWindow;
            QuotaWindow w5 = (codex.PrimaryWindow != null && codex.PrimaryWindow.WindowMinutes < 9000)
                ? codex.PrimaryWindow
                : null;

            long start7 = ComputeWindowStart(w7, 7L * 86400L, nowUnix);
            long end7 = (w7 != null && w7.HasResetTime && w7.ResetAtUnix > 0 && w7.ResetAtUnix < nowUnix)
                ? w7.ResetAtUnix
                : (nowUnix + 60);
            long start5 = w5 != null ? ComputeWindowStart(w5, 5L * 3600L, nowUnix) : 0L;
            long end5 = (w5 != null && w5.HasResetTime && w5.ResetAtUnix > 0 && w5.ResetAtUnix < nowUnix)
                ? w5.ResetAtUnix
                : (nowUnix + 60);
            DateTime cutoffUtc = TimeFormatter.FromUnixSecondsLocal(rolling30dStart - 3600L).ToUniversalTime();

            WindowUsageStats s7 = new WindowUsageStats();
            WindowUsageStats s5 = w5 != null ? new WindowUsageStats() : null;

            Dictionary<long, CycleBucket> cycleBuckets = new Dictionary<long, CycleBucket>();
            CycleBucket curBucket = new CycleBucket();

            Dictionary<string, string> titles = LoadCodexTitles(configuredCodexHome);
            List<string> dirs = CodexProvider.GetCandidateSessionDirs(configuredCodexHome);
            List<FileInfo> files = new List<FileInfo>();
            for (int i = 0; i < dirs.Count; i++)
            {
                CollectRecentJsonl(dirs[i], cutoffUtc, files);
            }

            long cal21dStart = nowUnix - 21L * 86400L;

            for (int i = 0; i < files.Count; i++)
            {
                if (activeCachePaths != null) activeCachePaths.Add(files[i].FullName);
                CachedFileData cfd = GetOrParseCodexFile(files[i]);
                List<TurnEntry> turns = cfd.Turns;
                long sess7dTokens = 0L;
                double sess7dCost = 0.0;
                long sessMaxCtx = 0L;
                int sess7dTurns = 0;

                for (int t = 0; t < turns.Count; t++)
                {
                    TurnEntry e = turns[t];
                    if (e.UnixSec > nowUnix + 60) continue;
                    ModelPriceRule rule = pricing.Match(e.Model, "codex");
                    double cost = ComputeCost(e, rule);
                    long tot = e.UncachedIn + e.CacheRead + e.CacheWrite + e.Output;

                    RecordDailyAnd30d(e.UnixSec, tot, cost, rolling30dStart, day0Local, daily7d, ref monthTokens, ref monthCost);
                    AddChannelAndFamily(e.UnixSec, rolling30dStart, rolling7dStart, e.UncachedIn, e.CacheRead, e.CacheWrite, e.Output, cost, chCodex, families, ClassifyFamily(e.Model, "gpt"), "Codex");

                    if (e.UnixSec >= cal21dStart && e.ObservedResetUnix > 0 && e.ObservedUsedPct >= 0.0)
                    {
                        long key = (long)(Math.Round(e.ObservedResetUnix / 600.0) * 600.0);
                        CycleBucket cb;
                        if (!cycleBuckets.TryGetValue(key, out cb))
                        {
                            cb = new CycleBucket();
                            cycleBuckets[key] = cb;
                        }
                        cb.Add(e.UnixSec, e.ObservedUsedPct, cost);
                    }

                    if (e.UnixSec >= rolling7dStart)
                    {
                        sess7dTokens += tot;
                        sess7dCost += cost;
                        sess7dTurns++;
                        long ctx = e.UncachedIn + e.CacheRead + e.CacheWrite;
                        if (ctx > sessMaxCtx) sessMaxCtx = ctx;
                    }

                    if (e.UnixSec >= start7 && e.UnixSec <= end7)
                    {
                        Accumulate(s7, e, cost);
                        if (e.ObservedUsedPct >= 0.0)
                        {
                            curBucket.Add(e.UnixSec, e.ObservedUsedPct, cost);
                        }
                    }
                    if (s5 != null && e.UnixSec >= start5 && e.UnixSec <= end5)
                    {
                        Accumulate(s5, e, cost);
                    }
                }

                if (sess7dCost > 0.05)
                {
                    string title = ResolveCodexFileTitle(files[i].Name, titles);
                    SessionBurner sb = new SessionBurner();
                    sb.ProviderId = "codex";
                    sb.Title = title;
                    sb.TotalTokens = sess7dTokens;
                    sb.EquivalentCostUsd = sess7dCost;
                    sb.MaxContextTokens = sessMaxCtx;
                    sb.HasContextBloat = sessMaxCtx >= 120000L;
                    sb.TurnCount = sess7dTurns;
                    allBurners.Add(sb);
                }
            }

            double used7 = w7 != null ? w7.UsedPercent : 0.0;
            s7.TotalTokens = s7.UncachedInputTokens + s7.CacheReadTokens + s7.CacheWriteTokens + s7.OutputTokens;
            s7.UsedPercent = used7;

            double curMinPct, curMaxPct, curDelta, curDeltaCost;
            curBucket.ComputeDelta(out curMinPct, out curMaxPct, out curDelta, out curDeltaCost);

            // If we have local delta samples and off-machine usage caused used7 >> curDelta, prefer local delta calibration.
            if (curMinPct <= 2.0 && curDelta >= 5.0 && (used7 - curDelta) > 5.0 && curDeltaCost > 0.01)
            {
                s7.EstimatedCapUsd = curDeltaCost / (curDelta / 100.0);
                s7.HasEstimate = true;
                s7.EstimateNote = L10n.IsZh
                    ? string.Format(CultureInfo.InvariantCulture, "按本机增量 +{0:0.#}% 推算", curDelta)
                    : string.Format(CultureInfo.InvariantCulture, "Calibrated on +{0:0.#}% local delta", curDelta);
            }
            else if (curMinPct <= 2.0 && used7 >= 5.0 && s7.EquivalentCostUsd > 0.01)
            {
                s7.EstimatedCapUsd = s7.EquivalentCostUsd / (used7 / 100.0);
                s7.HasEstimate = true;
                s7.EstimateNote = L10n.IsZh
                    ? string.Format(CultureInfo.InvariantCulture, "按本周期已用 {0:0.#}% 推算", used7)
                    : string.Format(CultureInfo.InvariantCulture, "Est. from {0:0.#}% cycle burn", used7);
            }
            else if (curDelta >= 5.0 && curDeltaCost > 0.01)
            {
                s7.EstimatedCapUsd = curDeltaCost / (curDelta / 100.0);
                s7.HasEstimate = true;
                s7.EstimateNote = L10n.IsZh
                    ? string.Format(CultureInfo.InvariantCulture, "按本机增量 +{0:0.#}% 推算", curDelta)
                    : string.Format(CultureInfo.InvariantCulture, "Calibrated on +{0:0.#}% local delta", curDelta);
            }
            else
            {
                double sumDelta = 0.0;
                double sumCost = 0.0;
                foreach (KeyValuePair<long, CycleBucket> kv in cycleBuckets)
                {
                    double bMin, bMax, dp, dc;
                    kv.Value.ComputeDelta(out bMin, out bMax, out dp, out dc);
                    if (dp >= 5.0 && dc > 0.05)
                    {
                        sumDelta += dp;
                        sumCost += dc;
                    }
                }
                if (sumDelta >= 5.0 && sumCost > 0.05)
                {
                    s7.EstimatedCapUsd = sumCost / (sumDelta / 100.0);
                    s7.HasEstimate = true;
                    s7.EstimateNote = L10n.IsZh
                        ? string.Format(CultureInfo.InvariantCulture, "由近期本机增量 ({0:0}%) 校准", sumDelta)
                        : string.Format(CultureInfo.InvariantCulture, "Calibrated from {0:0}% recent delta", sumDelta);
                }
                else
                {
                    s7.HasEstimate = false;
                    s7.EstimateNote = L10n.T("Collecting local delta samples", "本机增量样本不足");
                }
            }

            res.Weekly = s7;
            if (s5 != null && w5 != null)
            {
                if (w5.UsedPercent <= 0.05)
                {
                    s5 = new WindowUsageStats();
                    s5.UsedPercent = 0.0;
                }
                else
                {
                    s5.FinalizeEstimate(w5.UsedPercent);
                }
                res.FiveHour = s5;
            }
            res.HasAny = s7.TotalTokens > 0 || s7.HasEstimate || (s5 != null && s5.TotalTokens > 0);
            return res;
        }

        private static string ResolveCodexFileTitle(string fileName, Dictionary<string, string> titles)
        {
            MatchCollection ms = RxUuid.Matches(fileName);
            for (int i = ms.Count - 1; i >= 0; i--)
            {
                string id = ms[i].Value;
                string name;
                if (titles.TryGetValue(id, out name) && !string.IsNullOrEmpty(name))
                {
                    return name;
                }
            }
            return L10n.T("Codex Session", "Codex 对话");
        }

        private static void ScanAntigravity(
            ProviderQuota gemini,
            ProviderQuota claude,
            PricingConfig pricing,
            long nowUnix,
            long rolling30dStart,
            long rolling7dStart,
            DateTime day0Local,
            List<DailySpendPoint> daily7d,
            List<SessionBurner> allBurners,
            ChannelBreakdown chAgyGem,
            ChannelBreakdown chAgyClaude,
            Dictionary<string, FamilyAccumulator> families,
            HashSet<string> activeCachePaths,
            ref long monthTokens,
            ref double monthCost,
            out ProviderUsageStats outGemini,
            out ProviderUsageStats outClaude)
        {
            outGemini = new ProviderUsageStats();
            outClaude = new ProviderUsageStats();

            QuotaWindow g5w = (gemini != null) ? gemini.PrimaryWindow : null;
            QuotaWindow g7w = (gemini != null) ? gemini.SecondaryWindow : null;
            QuotaWindow c5w = (claude != null) ? claude.PrimaryWindow : null;
            QuotaWindow c7w = (claude != null) ? claude.SecondaryWindow : null;

            long g7Start = ComputeWindowStart(g7w, 7L * 86400L, nowUnix);
            long g7End = (g7w != null && g7w.HasResetTime && g7w.ResetAtUnix > 0 && g7w.ResetAtUnix < nowUnix) ? g7w.ResetAtUnix : (nowUnix + 60);
            long g5Start = ComputeWindowStart(g5w, 5L * 3600L, nowUnix);
            long g5End = (g5w != null && g5w.HasResetTime && g5w.ResetAtUnix > 0 && g5w.ResetAtUnix < nowUnix) ? g5w.ResetAtUnix : (nowUnix + 60);
            long c7Start = ComputeWindowStart(c7w, 7L * 86400L, nowUnix);
            long c7End = (c7w != null && c7w.HasResetTime && c7w.ResetAtUnix > 0 && c7w.ResetAtUnix < nowUnix) ? c7w.ResetAtUnix : (nowUnix + 60);
            long c5Start = ComputeWindowStart(c5w, 5L * 3600L, nowUnix);
            long c5End = (c5w != null && c5w.HasResetTime && c5w.ResetAtUnix > 0 && c5w.ResetAtUnix < nowUnix) ? c5w.ResetAtUnix : (nowUnix + 60);

            long earliest = Math.Min(rolling30dStart, Math.Min(g7Start, c7Start));
            DateTime cutoffUtc = TimeFormatter.FromUnixSecondsLocal(earliest - 3600L).ToUniversalTime();

            WindowUsageStats g7 = new WindowUsageStats();
            WindowUsageStats g5 = new WindowUsageStats();
            WindowUsageStats c7 = new WindowUsageStats();
            WindowUsageStats c5 = new WindowUsageStats();

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] brainRoots = new string[]
            {
                Path.Combine(userProfile, @".gemini\antigravity\brain"),
                Path.Combine(userProfile, @".gemini\antigravity-ide\brain"),
                Path.Combine(userProfile, @".gemini\antigravity-cli\brain")
            };

            for (int r = 0; r < brainRoots.Length; r++)
            {
                if (!Directory.Exists(brainRoots[r])) continue;
                DirectoryInfo rootDi = new DirectoryInfo(brainRoots[r]);
                DirectoryInfo[] convDirs;
                try { convDirs = rootDi.GetDirectories(); }
                catch { continue; }

                for (int d = 0; d < convDirs.Length; d++)
                {
                    DirectoryInfo cd = convDirs[d];
                    // Do NOT prune by grandparent directory LastWriteTimeUtc: NTFS does not update
                    // grandparent mtime when a deeply nested transcript.jsonl file is appended.
                    string trPath = Path.Combine(cd.FullName, @".system_generated\logs\transcript.jsonl");
                    if (!File.Exists(trPath)) continue;
                    FileInfo fi = new FileInfo(trPath);
                    if (fi.LastWriteTimeUtc < cutoffUtc) continue;

                    if (activeCachePaths != null) activeCachePaths.Add(fi.FullName);
                    CachedFileData cfd = GetOrParseAntigravityFile(fi);
                    List<TurnEntry> turns = cfd.Turns;

                    long convGemTokens = 0L;
                    double convGemCost = 0.0;
                    long convClaudeTokens = 0L;
                    double convClaudeCost = 0.0;
                    long convMaxCtx = 0L;
                    int convTurns7d = 0;

                    for (int t = 0; t < turns.Count; t++)
                    {
                        TurnEntry e = turns[t];
                        if (e.UnixSec > nowUnix + 60) continue;
                        // Align with Antigravity's two quota pools: Gemini pool vs non-Gemini (Claude & GPT) pool.
                        string familyId = ClassifyFamily(e.Model, "gemini");
                        bool isClaudePool = familyId != "gemini";
                        ModelPriceRule rule = pricing.Match(e.Model, isClaudePool ? (familyId == "gpt" ? "gpt" : "claude") : "gemini");
                        double cost = ComputeCost(e, rule);
                        long tot = e.UncachedIn + e.CacheRead + e.CacheWrite + e.Output;

                        RecordDailyAnd30d(e.UnixSec, tot, cost, rolling30dStart, day0Local, daily7d, ref monthTokens, ref monthCost);
                        AddChannelAndFamily(
                            e.UnixSec, rolling30dStart, rolling7dStart,
                            e.UncachedIn, e.CacheRead, e.CacheWrite, e.Output, cost,
                            isClaudePool ? chAgyClaude : chAgyGem,
                            families,
                            familyId,
                            isClaudePool ? L10n.T("Antigravity Pool", "反重力池") : "Antigravity");

                        if (e.UnixSec >= rolling7dStart)
                        {
                            if (isClaudePool) { convClaudeTokens += tot; convClaudeCost += cost; }
                            else { convGemTokens += tot; convGemCost += cost; }
                            convTurns7d++;
                            long ctx = e.UncachedIn + e.CacheRead + e.CacheWrite;
                            if (ctx > convMaxCtx) convMaxCtx = ctx;
                        }

                        if (isClaudePool)
                        {
                            if (e.UnixSec >= c7Start && e.UnixSec <= c7End) Accumulate(c7, e, cost);
                            if (e.UnixSec >= c5Start && e.UnixSec <= c5End) Accumulate(c5, e, cost);
                        }
                        else
                        {
                            if (e.UnixSec >= g7Start && e.UnixSec <= g7End) Accumulate(g7, e, cost);
                            if (e.UnixSec >= g5Start && e.UnixSec <= g5End) Accumulate(g5, e, cost);
                        }
                    }

                    double totalConvCost = convGemCost + convClaudeCost;
                    if (totalConvCost > 0.05)
                    {
                        SessionBurner sb = new SessionBurner();
                        sb.ProviderId = (convClaudeCost > convGemCost) ? "claude" : "antigravity";
                        sb.Title = string.IsNullOrEmpty(cfd.Title) ? L10n.T("Antigravity Session", "Antigravity 对话") : cfd.Title;
                        sb.TotalTokens = convGemTokens + convClaudeTokens;
                        sb.EquivalentCostUsd = totalConvCost;
                        sb.MaxContextTokens = convMaxCtx;
                        sb.HasContextBloat = convMaxCtx >= 120000L;
                        sb.TurnCount = convTurns7d;
                        allBurners.Add(sb);
                    }
                }
            }

            bool g5Full = (g5w != null && g5w.UsedPercent <= 0.05 && (!g5w.HasResetTime || g5w.ResetAtUnix <= 0));
            bool c5Full = (c5w != null && c5w.UsedPercent <= 0.05 && (!c5w.HasResetTime || c5w.ResetAtUnix <= 0));

            g7.FinalizeEstimate(g7w != null ? g7w.UsedPercent : 0.0);
            if (g5Full) { g5 = new WindowUsageStats(); g5.UsedPercent = 0.0; }
            else { g5.FinalizeEstimate(g5w != null ? g5w.UsedPercent : 0.0); }

            c7.FinalizeEstimate(c7w != null ? c7w.UsedPercent : 0.0);
            if (c5Full) { c5 = new WindowUsageStats(); c5.UsedPercent = 0.0; }
            else { c5.FinalizeEstimate(c5w != null ? c5w.UsedPercent : 0.0); }

            outGemini.Weekly = g7;
            outGemini.FiveHour = g5;
            outGemini.HasAny = g7.TotalTokens > 0 || g5.TotalTokens > 0;

            outClaude.Weekly = c7;
            outClaude.FiveHour = c5;
            outClaude.HasAny = c7.TotalTokens > 0 || c5.TotalTokens > 0;
        }

        internal static void AddClaudeFingerprint(HashSet<string> fps, long unixSec, long inTok, long outTok, long caR, long caW)
        {
            if (fps == null) return;
            long bucket = unixSec / 30L;
            string tail = string.Format(CultureInfo.InvariantCulture, ":{0}:{1}:{2}:{3}", inTok, outTok, caR, caW);
            fps.Add((bucket - 1).ToString(CultureInfo.InvariantCulture) + tail);
            fps.Add(bucket.ToString(CultureInfo.InvariantCulture) + tail);
            fps.Add((bucket + 1).ToString(CultureInfo.InvariantCulture) + tail);
        }

        internal static bool IsCcSwitchClaudeDuplicate(HashSet<string> nativeFps, CcSwitchLogRow r)
        {
            if (nativeFps == null || nativeFps.Count == 0 || r == null) return false;
            long bucket = r.CreatedAtUnix / 30L;
            string key = string.Format(
                CultureInfo.InvariantCulture,
                "{0}:{1}:{2}:{3}:{4}",
                bucket, r.InputTokens, r.OutputTokens, r.CacheReadTokens, r.CacheCreationTokens);
            return nativeFps.Contains(key);
        }

        internal static string NormalizeCcSwitchAppType(string appType, string dataSource)
        {
            string a = string.IsNullOrEmpty(appType) ? "" : appType.Trim().ToLowerInvariant();
            string ds = string.IsNullOrEmpty(dataSource) ? "" : dataSource.Trim().ToLowerInvariant();
            if (a == "agy" || a == "antigravity" || a == "gemini" || ds == "agy_session" || ds == "antigravity_session")
            {
                return "agy";
            }
            if (a == "codex" || a == "openai-codex" || ds == "codex_session")
            {
                return "codex";
            }
            if (a == "claude" || a == "claude_code" || a == "claude-code" || a == "claudecode" || ds == "claude_session" || ds == "claude_code_session")
            {
                return "claude";
            }
            return a.Length > 0 ? a : "other";
        }

        private static ProviderUsageStats ScanClaudeCode(
            string configuredClaudeDir,
            PricingConfig pricing,
            long nowUnix,
            long rolling30dStart,
            long rolling7dStart,
            DateTime day0Local,
            List<DailySpendPoint> daily7d,
            List<SessionBurner> allBurners,
            ChannelBreakdown chClaudeCode,
            Dictionary<string, FamilyAccumulator> families,
            HashSet<string> activeCachePaths,
            HashSet<string> nativeClaudeFingerprints,
            ref long monthTokens,
            ref double monthCost)
        {
            ProviderUsageStats res = new ProviderUsageStats();
            WindowUsageStats s7 = new WindowUsageStats();
            WindowUsageStats s5 = new WindowUsageStats();
            long rolling5hStart = nowUnix - 5L * 3600L;

            List<string> projDirs = ClaudeCodeProvider.GetCandidateProjectDirs(configuredClaudeDir);
            DateTime cutoffUtc = TimeFormatter.FromUnixSecondsLocal(rolling30dStart - 3600L).ToUniversalTime();
            List<FileInfo> files = new List<FileInfo>();

            for (int i = 0; i < projDirs.Count; i++)
            {
                CollectRecentJsonl(projDirs[i], cutoffUtc, files);
            }

            for (int i = 0; i < files.Count; i++)
            {
                if (activeCachePaths != null) activeCachePaths.Add(files[i].FullName);
                CachedFileData cfd = GetOrParseClaudeCodeFile(files[i]);
                List<TurnEntry> turns = cfd.Turns;
                long sess7dTokens = 0L;
                double sess7dCost = 0.0;
                long sessMaxCtx = 0L;
                int sess7dTurns = 0;

                for (int t = 0; t < turns.Count; t++)
                {
                    TurnEntry e = turns[t];
                    if (e.UnixSec > nowUnix + 60) continue;
                    AddClaudeFingerprint(nativeClaudeFingerprints, e.UnixSec, e.UncachedIn, e.Output, e.CacheRead, e.CacheWrite);

                    ModelPriceRule rule = pricing.Match(e.Model, "claude");
                    double cost = ComputeCost(e, rule);
                    long tot = e.UncachedIn + e.CacheRead + e.CacheWrite + e.Output;

                    RecordDailyAnd30d(e.UnixSec, tot, cost, rolling30dStart, day0Local, daily7d, ref monthTokens, ref monthCost);
                    AddChannelAndFamily(
                        e.UnixSec, rolling30dStart, rolling7dStart,
                        e.UncachedIn, e.CacheRead, e.CacheWrite, e.Output, cost,
                        chClaudeCode, families,
                        ClassifyFamily(e.Model, "claude"),
                        "Claude Code");

                    if (e.UnixSec >= rolling7dStart)
                    {
                        Accumulate(s7, e, cost);
                        sess7dTokens += tot;
                        sess7dCost += cost;
                        sess7dTurns++;
                        long ctx = e.UncachedIn + e.CacheRead + e.CacheWrite;
                        if (ctx > sessMaxCtx) sessMaxCtx = ctx;
                    }
                    if (e.UnixSec >= rolling5hStart)
                    {
                        Accumulate(s5, e, cost);
                    }
                }

                if (sess7dCost > 0.05)
                {
                    SessionBurner sb = new SessionBurner();
                    sb.ProviderId = "claude_code";
                    sb.Title = string.IsNullOrEmpty(cfd.Title) ? L10n.T("Claude Code Session", "Claude Code 对话") : cfd.Title;
                    sb.TotalTokens = sess7dTokens;
                    sb.EquivalentCostUsd = sess7dCost;
                    sb.MaxContextTokens = sessMaxCtx;
                    sb.HasContextBloat = sessMaxCtx >= 120000L;
                    sb.TurnCount = sess7dTurns;
                    allBurners.Add(sb);
                }
            }

            s7.TotalTokens = s7.UncachedInputTokens + s7.CacheReadTokens + s7.CacheWriteTokens + s7.OutputTokens;
            s5.TotalTokens = s5.UncachedInputTokens + s5.CacheReadTokens + s5.CacheWriteTokens + s5.OutputTokens;
            res.Weekly = s7;
            res.FiveHour = s5;
            res.HasAny = s7.TotalTokens > 0 || s5.TotalTokens > 0;
            return res;
        }

        // Deduplicates streaming Claude Code chunks by message.id, keeping the LAST/MAX cumulative
        // token counts (especially final output_tokens) rather than keeping only the first chunk.
        internal static List<TurnEntry> ParseClaudeCodeLines(string[] lines, out string title)
        {
            List<TurnEntry> list = new List<TurnEntry>();
            title = "";
            if (lines == null) return list;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 32 * 1024 * 1024;
            Dictionary<string, TurnEntry> byMsgId = new Dictionary<string, TurnEntry>(StringComparer.Ordinal);

            for (int idx = 0; idx < lines.Length; idx++)
            {
                string line = lines[idx];
                if (string.IsNullOrEmpty(line)) continue;
                int lineIdx = idx + 1;
                if (title.Length == 0 && lineIdx <= 12 && line.IndexOf("\"user\"", StringComparison.Ordinal) >= 0)
                {
                    try
                    {
                        Dictionary<string, object> uo = ser.DeserializeObject(line) as Dictionary<string, object>;
                        Dictionary<string, object> umsg = CodexProvider.GetDict(uo, "message");
                        object uc;
                        if (umsg != null && umsg.TryGetValue("content", out uc) && uc is string)
                        {
                            title = CleanTitle((string)uc);
                        }
                    }
                    catch
                    {
                    }
                }

                if (line.IndexOf("\"usage\"", StringComparison.Ordinal) < 0) continue;

                try
                {
                    Dictionary<string, object> root = ser.DeserializeObject(line) as Dictionary<string, object>;
                    if (root == null) continue;
                    object tsObj;
                    if (!root.TryGetValue("timestamp", out tsObj) || tsObj == null) continue;
                    DateTime parsedTs;
                    if (!DateTime.TryParse(
                        tsObj.ToString(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out parsedTs))
                    {
                        continue;
                    }

                    Dictionary<string, object> msg = CodexProvider.GetDict(root, "message");
                    if (msg == null) continue;

                    Dictionary<string, object> usage = CodexProvider.GetDict(msg, "usage");
                    if (usage == null) continue;

                    double dIn, dCaR, dCaW, dOut;
                    long inTok = CodexProvider.TryGetDouble(usage, "input_tokens", out dIn) ? Math.Max(0L, (long)Math.Round(dIn)) : 0L;
                    long caR = CodexProvider.TryGetDouble(usage, "cache_read_input_tokens", out dCaR) ? Math.Max(0L, (long)Math.Round(dCaR)) : 0L;
                    long caW = CodexProvider.TryGetDouble(usage, "cache_creation_input_tokens", out dCaW) ? Math.Max(0L, (long)Math.Round(dCaW)) : 0L;
                    long outTok = CodexProvider.TryGetDouble(usage, "output_tokens", out dOut) ? Math.Max(0L, (long)Math.Round(dOut)) : 0L;
                    if (inTok + caR + caW + outTok <= 0) continue;

                    string model = "claude";
                    object mObj;
                    if (msg.TryGetValue("model", out mObj) && mObj != null && mObj.ToString().Length > 0)
                    {
                        model = mObj.ToString();
                    }

                    long unixSec = TimeFormatter.ToUnixSeconds(parsedTs);
                    string mid = "";
                    object idObj;
                    if (msg.TryGetValue("id", out idObj) && idObj != null)
                    {
                        mid = idObj.ToString();
                    }

                    TurnEntry existing;
                    if (mid.Length > 0 && byMsgId.TryGetValue(mid, out existing))
                    {
                        if (unixSec >= existing.UnixSec) existing.UnixSec = unixSec;
                        if (inTok > existing.UncachedIn) existing.UncachedIn = inTok;
                        if (caR > existing.CacheRead) existing.CacheRead = caR;
                        if (caW > existing.CacheWrite) existing.CacheWrite = caW;
                        if (outTok > existing.Output) existing.Output = outTok;
                        if (model != "claude") existing.Model = model;
                        continue;
                    }

                    TurnEntry te = new TurnEntry();
                    te.UnixSec = unixSec;
                    te.Model = model;
                    te.UncachedIn = inTok;
                    te.CacheRead = caR;
                    te.CacheWrite = caW;
                    te.Output = outTok;
                    te.ObservedUsedPct = -1.0;
                    list.Add(te);
                    if (mid.Length > 0)
                    {
                        byMsgId[mid] = te;
                    }
                }
                catch
                {
                }
            }
            return list;
        }

        internal static CachedFileData GetOrParseClaudeCodeFile(FileInfo fi)
        {
            string key = fi.FullName;
            long ticks = fi.LastWriteTimeUtc.Ticks;
            long len = fi.Length;

            lock (CacheLock)
            {
                CachedFileData hit;
                if (FileCache.TryGetValue(key, out hit) && hit.LastWriteTicks == ticks && hit.FileLength == len)
                {
                    hit.LastAccessedTicks = DateTime.UtcNow.Ticks;
                    return hit;
                }
            }

            List<TurnEntry> list = new List<TurnEntry>();
            string title = "";
            bool readOk = false;
            try
            {
                string[] lines = CodexProvider.ReadLinesShared(key);
                list = ParseClaudeCodeLines(lines, out title);
                readOk = true;
            }
            catch
            {
            }

            if (title.Length == 0 && fi.Directory != null)
            {
                title = CleanTitle(fi.Directory.Name);
            }
            CachedFileData data = new CachedFileData
            {
                LastWriteTicks = ticks,
                FileLength = len,
                Title = title,
                Turns = list
            };
            // Never poison FileCache on transient IO errors.
            if (readOk)
            {
                PutFileCache(key, data);
            }
            return data;
        }

        private static void ScanCcSwitchExtras(
            long rolling30dStart,
            long rolling7dStart,
            long nowUnix,
            DateTime day0Local,
            PricingConfig pricing,
            HashSet<string> nativeClaudeFingerprints,
            List<DailySpendPoint> daily7d,
            ChannelBreakdown chClaudeCode,
            ChannelBreakdown chExtra,
            Dictionary<string, FamilyAccumulator> families,
            ref long monthTokens,
            ref double monthCost)
        {
            // Read all non-agy/non-codex rows (including claude) and deduplicate granularly per-turn.
            List<CcSwitchLogRow> rows = WinSqliteReader.ReadCcSwitchExtraLogs(rolling30dStart, false);
            if (rows.Count == 0) return;

            HashSet<string> extraApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rows.Count; i++)
            {
                CcSwitchLogRow r = rows[i];
                if (r.CreatedAtUnix <= 0 || r.CreatedAtUnix > nowUnix + 60) continue;

                string normApp = NormalizeCcSwitchAppType(r.AppType, r.DataSource);
                if (normApp == "agy" || normApp == "codex") continue;

                bool isClaudeApp = normApp == "claude";
                if (isClaudeApp && IsCcSwitchClaudeDuplicate(nativeClaudeFingerprints, r))
                {
                    continue;
                }

                long tot = r.InputTokens + r.OutputTokens + r.CacheReadTokens + r.CacheCreationTokens;
                double cost = r.TotalCostUsd;
                if (tot <= 0 && cost <= 0.0) continue;

                // Fallback to pricing.json when proxy log left total_cost_usd unset (<= 0).
                if (cost <= 0.0 && tot > 0 && pricing != null)
                {
                    ModelPriceRule rule = pricing.Match(r.Model, isClaudeApp ? "claude" : "other");
                    TurnEntry tmp = new TurnEntry
                    {
                        UncachedIn = r.InputTokens,
                        CacheRead = r.CacheReadTokens,
                        CacheWrite = r.CacheCreationTokens,
                        Output = r.OutputTokens
                    };
                    cost = ComputeCost(tmp, rule);
                }

                RecordDailyAnd30d(r.CreatedAtUnix, tot, cost, rolling30dStart, day0Local, daily7d, ref monthTokens, ref monthCost);

                ChannelBreakdown targetCh = isClaudeApp ? chClaudeCode : chExtra;
                string famId = ClassifyFamily(r.Model, isClaudeApp ? "claude" : "other");
                string srcLbl = isClaudeApp ? "Claude Code" : (string.IsNullOrEmpty(r.AppType) ? "Other" : r.AppType);
                if (!isClaudeApp && !string.IsNullOrEmpty(r.AppType))
                {
                    extraApps.Add(r.AppType);
                }

                AddChannelAndFamily(
                    r.CreatedAtUnix, rolling30dStart, rolling7dStart,
                    r.InputTokens, r.CacheReadTokens, r.CacheCreationTokens, r.OutputTokens, cost,
                    targetCh, families, famId, srcLbl);
            }

            if (extraApps.Count > 0)
            {
                List<string> names = new List<string>(extraApps);
                names.Sort(StringComparer.OrdinalIgnoreCase);
                chExtra.Subtitle = string.Join(" · ", names.ToArray());
            }
        }

        internal static double ComputeCost(TurnEntry e, ModelPriceRule rule)
        {
            double inCost = (e.UncachedIn / 1000000.0) * rule.InputPerM;
            double caCost = (e.CacheRead / 1000000.0) * rule.CacheReadPerM;
            double cwCost = (e.CacheWrite / 1000000.0) * (rule.InputPerM * 1.25);
            double outCost = (e.Output / 1000000.0) * rule.OutputPerM;
            return inCost + caCost + cwCost + outCost;
        }

        private static void Accumulate(WindowUsageStats s, TurnEntry e, double cost)
        {
            s.UncachedInputTokens += e.UncachedIn;
            s.CacheReadTokens += e.CacheRead;
            s.CacheWriteTokens += e.CacheWrite;
            s.OutputTokens += e.Output;
            s.EquivalentCostUsd += cost;
            s.TurnCount++;
        }

        private static void CollectRecentJsonl(string dir, DateTime cutoffUtc, List<FileInfo> results)
        {
            try
            {
                DirectoryInfo di = new DirectoryInfo(dir);
                FileInfo[] files = di.GetFiles("*.jsonl");
                for (int i = 0; i < files.Length; i++)
                {
                    if (files[i].LastWriteTimeUtc >= cutoffUtc)
                    {
                        results.Add(files[i]);
                    }
                }
                DirectoryInfo[] subs = di.GetDirectories();
                for (int i = 0; i < subs.Length; i++)
                {
                    CollectRecentJsonl(subs[i].FullName, cutoffUtc, results);
                }
            }
            catch
            {
            }
        }

        private static bool TryGetStrictJsonLong(Dictionary<string, object> dict, string key, out long value)
        {
            value = 0L;
            if (dict == null) return false;
            object obj;
            if (!dict.TryGetValue(key, out obj) || obj == null) return false;
            if (obj is int) { value = (int)obj; return true; }
            if (obj is long) { value = (long)obj; return true; }
            if (obj is double) { value = (long)Math.Round((double)obj); return true; }
            if (obj is decimal) { value = (long)Math.Round((decimal)obj); return true; }
            return false;
        }

        private static string GetJsonString(Dictionary<string, object> dict, string key)
        {
            if (dict == null) return "";
            object obj;
            if (dict.TryGetValue(key, out obj) && obj is string)
            {
                return (string)obj;
            }
            return "";
        }

        private static bool IsRejectedAntigravityEventType(string evType)
        {
            if (string.IsNullOrEmpty(evType)) return false;
            string u = evType.Trim().ToUpperInvariant();
            return u == "USER_INPUT"
                || u == "USER_MESSAGE"
                || u == "TOOL_CALL"
                || u == "TOOL_RESULT"
                || u == "TOOL_OUTPUT"
                || u == "COMMAND_OUTPUT"
                || u == "SYSTEM"
                || u == "ERROR"
                || u == "ARTIFACT"
                || u == "GENERIC"
                || u == "NOTIFICATION";
        }

        private static bool IsAcceptedAntigravityEventType(string evType)
        {
            if (string.IsNullOrEmpty(evType)) return false;
            string u = evType.Trim().ToUpperInvariant();
            return u == "PLANNER_RESPONSE"
                || u == "MODEL_RESPONSE"
                || u == "ASSISTANT_RESPONSE"
                || u == "LLM_RESPONSE"
                || u == "CHECKPOINT"
                || u == "USAGE";
        }

        private static void ProcessAntigravityLine(
            string line,
            int lineIdx,
            JavaScriptSerializer ser,
            ref string title,
            ref string lastModel,
            List<TurnEntry> list)
        {
            if (string.IsNullOrEmpty(line)) return;

            bool maybeTitle = title.Length == 0 && lineIdx <= 8 && line.IndexOf("\"USER_INPUT\"", StringComparison.Ordinal) >= 0;
            bool maybeUsage = line.IndexOf("\"input_tokens\"", StringComparison.Ordinal) >= 0
                || line.IndexOf("\"output_tokens\"", StringComparison.Ordinal) >= 0
                || line.IndexOf("\"usage\"", StringComparison.Ordinal) >= 0;
            if (!maybeTitle && !maybeUsage) return;

            Dictionary<string, object> root;
            try
            {
                root = ser.DeserializeObject(line) as Dictionary<string, object>;
            }
            catch
            {
                return;
            }
            if (root == null) return;

            string evType = GetJsonString(root, "type");
            if (string.IsNullOrEmpty(evType)) evType = GetJsonString(root, "event_type");

            if (maybeTitle && string.Equals(evType, "USER_INPUT", StringComparison.OrdinalIgnoreCase))
            {
                string cStr = GetJsonString(root, "content");
                if (!string.IsNullOrEmpty(cStr))
                {
                    title = CleanTitle(cStr);
                }
                return;
            }

            if (!maybeUsage) return;

            // Strictly reject non-model event types (user input, tool outputs, errors, generic logs)
            // so arbitrary JSON text in tool output or prompts can NEVER forge usage turns.
            if (IsRejectedAntigravityEventType(evType)) return;

            string role = GetJsonString(root, "role").Trim().ToLowerInvariant();
            if (role == "user" || role == "tool" || role == "system") return;

            // Locate structured token container: nested usage / metadata.usage first, then top-level response fields.
            Dictionary<string, object> meta = CodexProvider.GetDict(root, "metadata");
            Dictionary<string, object> usageDict = CodexProvider.GetDict(root, "usage");
            if (usageDict == null && meta != null)
            {
                usageDict = CodexProvider.GetDict(meta, "usage");
            }

            Dictionary<string, object> tokSource = usageDict;
            if (tokSource == null)
            {
                // Top-level token fields are only trusted on known model response events (or untyped events that have top-level model + numeric tokens).
                long probeIn, probeOut;
                bool hasTopNumeric = TryGetStrictJsonLong(root, "input_tokens", out probeIn)
                    || TryGetStrictJsonLong(root, "output_tokens", out probeOut);
                if (!hasTopNumeric) return;
                if (!IsAcceptedAntigravityEventType(evType) && string.IsNullOrEmpty(GetJsonString(root, "model")))
                {
                    return;
                }
                tokSource = root;
            }

            string tsStr = GetJsonString(root, "created_at");
            if (string.IsNullOrEmpty(tsStr)) tsStr = GetJsonString(root, "timestamp");
            if (string.IsNullOrEmpty(tsStr) && meta != null) tsStr = GetJsonString(meta, "created_at");
            if (string.IsNullOrEmpty(tsStr)) return;

            DateTime parsed;
            if (!DateTime.TryParse(
                tsStr,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out parsed))
            {
                return;
            }

            string model = GetJsonString(root, "model");
            if (string.IsNullOrEmpty(model) && meta != null) model = GetJsonString(meta, "model");
            if (string.IsNullOrEmpty(model) && usageDict != null) model = GetJsonString(usageDict, "model");
            if (!string.IsNullOrEmpty(model))
            {
                lastModel = model;
            }
            else if (IsAcceptedAntigravityEventType(evType))
            {
                model = !string.IsNullOrEmpty(lastModel) ? lastModel : "gemini";
            }
            else
            {
                return;
            }

            long inTok = 0L, caRead = 0L, caWrite = 0L, outTok = 0L, tmpVal;
            if (TryGetStrictJsonLong(tokSource, "input_tokens", out tmpVal) && tmpVal > 0) inTok = tmpVal;
            if (TryGetStrictJsonLong(tokSource, "cache_read_tokens", out tmpVal) && tmpVal > 0) caRead = tmpVal;
            else if (TryGetStrictJsonLong(tokSource, "cache_read_input_tokens", out tmpVal) && tmpVal > 0) caRead = tmpVal;

            if (TryGetStrictJsonLong(tokSource, "cache_creation_tokens", out tmpVal) && tmpVal > 0) caWrite = tmpVal;
            else if (TryGetStrictJsonLong(tokSource, "cache_creation_input_tokens", out tmpVal) && tmpVal > 0) caWrite = tmpVal;

            if (TryGetStrictJsonLong(tokSource, "output_tokens", out tmpVal) && tmpVal > 0) outTok = tmpVal;

            if (inTok + caRead + caWrite + outTok <= 0) return;

            TurnEntry te = new TurnEntry();
            te.UnixSec = TimeFormatter.ToUnixSeconds(parsed);
            te.Model = model;
            te.UncachedIn = inTok;
            te.CacheRead = caRead;
            te.CacheWrite = caWrite;
            te.Output = outTok;
            te.ObservedUsedPct = -1.0;
            list.Add(te);
        }

        internal static List<TurnEntry> ParseAntigravityLines(string[] lines, out string title)
        {
            List<TurnEntry> list = new List<TurnEntry>();
            title = "";
            if (lines == null) return list;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 16 * 1024 * 1024;
            string lastModel = "";
            for (int i = 0; i < lines.Length; i++)
            {
                ProcessAntigravityLine(lines[i], i + 1, ser, ref title, ref lastModel, list);
            }
            return list;
        }

        private static CachedFileData GetOrParseAntigravityFile(FileInfo fi)
        {
            string key = fi.FullName;
            long ticks = fi.LastWriteTimeUtc.Ticks;
            long len = fi.Length;

            lock (CacheLock)
            {
                CachedFileData hit;
                if (FileCache.TryGetValue(key, out hit) && hit.LastWriteTicks == ticks && hit.FileLength == len)
                {
                    hit.LastAccessedTicks = DateTime.UtcNow.Ticks;
                    return hit;
                }
            }

            List<TurnEntry> list = new List<TurnEntry>();
            string title = "";
            string lastModel = "";
            bool readOk = false;
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 16 * 1024 * 1024;

                using (FileStream fs = new FileStream(key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                {
                    string line;
                    int lineIdx = 0;
                    while ((line = sr.ReadLine()) != null)
                    {
                        lineIdx++;
                        ProcessAntigravityLine(line, lineIdx, ser, ref title, ref lastModel, list);
                    }
                }
                readOk = true;
            }
            catch
            {
            }

            CachedFileData data = new CachedFileData
            {
                LastWriteTicks = ticks,
                FileLength = len,
                Title = title,
                Turns = list
            };
            if (readOk)
            {
                PutFileCache(key, data);
            }
            return data;
        }

        private static void TryExtractWeeklyCodexRateLimit(Dictionary<string, object> rl, out double obsUsed, out long obsReset)
        {
            obsUsed = -1.0;
            obsReset = 0L;
            if (rl == null) return;

            Dictionary<string, object> prim = CodexProvider.GetDict(rl, "primary");
            Dictionary<string, object> sec = CodexProvider.GetDict(rl, "secondary");

            Dictionary<string, object> chosen = null;
            double wmPrim = 0.0, wmSec = 0.0;
            bool hasWmPrim = prim != null && CodexProvider.TryGetDouble(prim, "window_minutes", out wmPrim);
            bool hasWmSec = sec != null && CodexProvider.TryGetDouble(sec, "window_minutes", out wmSec);

            if (hasWmSec && wmSec >= 9000.0)
            {
                chosen = sec;
            }
            else if (hasWmPrim && wmPrim >= 9000.0)
            {
                chosen = prim;
            }
            else if (!hasWmPrim && prim != null && sec == null)
            {
                // Legacy single-window Codex schema without window_minutes defaults to 7d.
                chosen = prim;
            }

            if (chosen != null)
            {
                double upVal, rsVal;
                if (CodexProvider.TryGetDouble(chosen, "used_percent", out upVal)) obsUsed = upVal;
                if (CodexProvider.TryGetDouble(chosen, "resets_at", out rsVal) && rsVal > 0) obsReset = (long)Math.Round(rsVal);
            }
        }

        private static void ProcessCodexLine(
            string line,
            JavaScriptSerializer ser,
            ref string sessionModel,
            ref long prevTotal,
            ref long prevIn,
            ref long prevCache,
            ref long prevCacheWrite,
            ref long prevOut,
            List<TurnEntry> list)
        {
            if (string.IsNullOrEmpty(line)) return;

            bool hasModelKey = line.IndexOf("\"model\"", StringComparison.Ordinal) >= 0;
            bool hasUsageKey = line.IndexOf("\"total_token_usage\"", StringComparison.Ordinal) >= 0;
            if (!hasModelKey && !hasUsageKey) return;

            Dictionary<string, object> root;
            try
            {
                root = ser.DeserializeObject(line) as Dictionary<string, object>;
            }
            catch
            {
                return;
            }
            if (root == null) return;

            Dictionary<string, object> payload = CodexProvider.GetDict(root, "payload");

            // Track mid-session model switches structurally (session_meta, turn_context, or top-level/payload model).
            if (hasModelKey)
            {
                string evType = GetJsonString(root, "type");
                if (string.IsNullOrEmpty(evType) || evType == "session_meta" || evType == "turn_context" || evType == "event_msg")
                {
                    string m = GetJsonString(payload, "model");
                    if (string.IsNullOrEmpty(m)) m = GetJsonString(root, "model");
                    if (!string.IsNullOrEmpty(m))
                    {
                        sessionModel = m;
                    }
                }
            }

            if (!hasUsageKey) return;

            object tsObj;
            if (!root.TryGetValue("timestamp", out tsObj) || tsObj == null) return;
            DateTime parsedTs;
            if (!DateTime.TryParse(
                tsObj.ToString(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out parsedTs))
            {
                return;
            }

            Dictionary<string, object> info = CodexProvider.GetDict(payload, "info");
            Dictionary<string, object> total = CodexProvider.GetDict(info, "total_token_usage");
            if (total == null) return;

            double dTot, dIn, dCa, dCw, dOut;
            if (!CodexProvider.TryGetDouble(total, "total_tokens", out dTot)) return;
            long curTot = (long)Math.Round(dTot);
            if (curTot == prevTotal) return;

            long curIn = CodexProvider.TryGetDouble(total, "input_tokens", out dIn) ? Math.Max(0L, (long)Math.Round(dIn)) : 0L;
            long curCa = CodexProvider.TryGetDouble(total, "cached_input_tokens", out dCa) ? Math.Max(0L, (long)Math.Round(dCa)) : 0L;
            long curCw = CodexProvider.TryGetDouble(total, "cache_write_input_tokens", out dCw) ? Math.Max(0L, (long)Math.Round(dCw)) : 0L;
            long curOut = CodexProvider.TryGetDouble(total, "output_tokens", out dOut) ? Math.Max(0L, (long)Math.Round(dOut)) : 0L;

            long deltaIn = 0L, deltaCa = 0L, deltaCw = 0L, deltaOut = 0L;
            if (prevTotal < 0)
            {
                deltaIn = curIn;
                deltaCa = curCa;
                deltaCw = curCw;
                deltaOut = curOut;
            }
            else if (curTot > prevTotal)
            {
                deltaIn = Math.Max(0L, curIn - prevIn);
                deltaCa = Math.Max(0L, curCa - prevCache);
                deltaCw = Math.Max(0L, curCw - prevCacheWrite);
                deltaOut = Math.Max(0L, curOut - prevOut);
            }
            else
            {
                // Non-monotonic cumulative counter (curTot < prevTotal due to replay/compaction/reset):
                // use last_token_usage if available & bounded, otherwise reset baseline without double-counting.
                Dictionary<string, object> lastUsage = CodexProvider.GetDict(info, "last_token_usage");
                double dLastTot;
                if (lastUsage != null && CodexProvider.TryGetDouble(lastUsage, "total_tokens", out dLastTot))
                {
                    long lastTot = (long)Math.Round(dLastTot);
                    if (lastTot > 0 && lastTot <= curTot)
                    {
                        deltaIn = CodexProvider.TryGetDouble(lastUsage, "input_tokens", out dIn) ? Math.Max(0L, (long)Math.Round(dIn)) : 0L;
                        deltaCa = CodexProvider.TryGetDouble(lastUsage, "cached_input_tokens", out dCa) ? Math.Max(0L, (long)Math.Round(dCa)) : 0L;
                        deltaCw = CodexProvider.TryGetDouble(lastUsage, "cache_write_input_tokens", out dCw) ? Math.Max(0L, (long)Math.Round(dCw)) : 0L;
                        deltaOut = CodexProvider.TryGetDouble(lastUsage, "output_tokens", out dOut) ? Math.Max(0L, (long)Math.Round(dOut)) : 0L;
                    }
                }
                prevTotal = curTot;
                prevIn = curIn;
                prevCache = curCa;
                prevCacheWrite = curCw;
                prevOut = curOut;
                if (deltaIn + deltaCa + deltaCw + deltaOut <= 0)
                {
                    return;
                }
            }

            prevTotal = curTot;
            prevIn = curIn;
            prevCache = curCa;
            prevCacheWrite = curCw;
            prevOut = curOut;

            double obsUsed;
            long obsReset;
            TryExtractWeeklyCodexRateLimit(CodexProvider.GetDict(payload, "rate_limits"), out obsUsed, out obsReset);

            TurnEntry te = new TurnEntry();
            te.UnixSec = TimeFormatter.ToUnixSeconds(parsedTs);
            te.Model = sessionModel;
            te.UncachedIn = Math.Max(0L, deltaIn - deltaCa - deltaCw);
            te.CacheRead = deltaCa;
            te.CacheWrite = deltaCw;
            te.Output = deltaOut;
            te.ObservedUsedPct = obsUsed;
            te.ObservedResetUnix = obsReset;
            list.Add(te);
        }

        internal static List<TurnEntry> ParseCodexLines(string[] lines)
        {
            List<TurnEntry> list = new List<TurnEntry>();
            if (lines == null) return list;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 32 * 1024 * 1024;
            string sessionModel = "codex";
            long prevTotal = -1L, prevIn = 0L, prevCache = 0L, prevCacheWrite = 0L, prevOut = 0L;

            for (int i = 0; i < lines.Length; i++)
            {
                ProcessCodexLine(lines[i], ser, ref sessionModel, ref prevTotal, ref prevIn, ref prevCache, ref prevCacheWrite, ref prevOut, list);
            }
            return list;
        }

        private static CachedFileData GetOrParseCodexFile(FileInfo fi)
        {
            string key = fi.FullName;
            long ticks = fi.LastWriteTimeUtc.Ticks;
            long len = fi.Length;

            lock (CacheLock)
            {
                CachedFileData hit;
                if (FileCache.TryGetValue(key, out hit) && hit.LastWriteTicks == ticks && hit.FileLength == len)
                {
                    hit.LastAccessedTicks = DateTime.UtcNow.Ticks;
                    return hit;
                }
            }

            List<TurnEntry> list = new List<TurnEntry>();
            bool readOk = false;
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 32 * 1024 * 1024;
                string sessionModel = "codex";
                long prevTotal = -1L, prevIn = 0L, prevCache = 0L, prevCacheWrite = 0L, prevOut = 0L;

                using (FileStream fs = new FileStream(key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        ProcessCodexLine(line, ser, ref sessionModel, ref prevTotal, ref prevIn, ref prevCache, ref prevCacheWrite, ref prevOut, list);
                    }
                }
                readOk = true;
            }
            catch
            {
            }

            CachedFileData data = new CachedFileData
            {
                LastWriteTicks = ticks,
                FileLength = len,
                Title = "",
                Turns = list
            };
            if (readOk)
            {
                PutFileCache(key, data);
            }
            return data;
        }

        private static string CleanTitle(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Replace("<USER_REQUEST>", "").Replace("</USER_REQUEST>", "");
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            s = RxUuid.Replace(s, "").Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            s = s.Trim(':', '-', ' ', '\t', '"', '\'');
            if (s.Length > 24) s = s.Substring(0, 23) + "…";
            return s;
        }
    }
}
