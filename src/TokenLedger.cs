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
            // Google Gemini public models
            cfg.Rules.Add(new ModelPriceRule("gemini-2.5-pro", 2.00, 0.20, 12.00));
            cfg.Rules.Add(new ModelPriceRule("pro", 2.00, 0.20, 12.00));
            cfg.Rules.Add(new ModelPriceRule("flash", 0.50, 0.05, 3.00));
            cfg.Rules.Add(new ModelPriceRule("gemini", 1.25, 0.125, 8.00));
            // OpenAI Codex / GPT public models
            cfg.Rules.Add(new ModelPriceRule("gpt-5", 2.50, 0.25, 15.00));
            cfg.Rules.Add(new ModelPriceRule("gpt-4", 2.50, 0.25, 10.00));
            cfg.Rules.Add(new ModelPriceRule("o3", 2.00, 0.50, 8.00));
            cfg.Rules.Add(new ModelPriceRule("o4", 1.10, 0.275, 4.40));
            cfg.Rules.Add(new ModelPriceRule("codex", 2.50, 0.25, 15.00));
            cfg.Rules.Add(new ModelPriceRule("gpt", 2.50, 0.25, 15.00));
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
            try
            {
                Directory.CreateDirectory(CacheStore.DataDir);
                if (File.Exists(PricingFilePath))
                {
                    string json = File.ReadAllText(PricingFilePath, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    PricingConfig loaded = ser.Deserialize<PricingConfig>(json);
                    if (loaded != null && loaded.Rules != null && loaded.Rules.Count > 0)
                    {
                        if (loaded.CodexMonthlyPlanUsd <= 0.0 && json.IndexOf("CodexMonthlyPlanUsd", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            loaded.CodexMonthlyPlanUsd = 200.0;
                            loaded.AntigravityMonthlyPlanUsd = 20.0;
                            SaveFormatted(loaded);
                        }
                        return loaded;
                    }
                }
                PricingConfig def = CreateDefault();
                SaveFormatted(def);
                return def;
            }
            catch
            {
                return CreateDefault();
            }
        }

        private static void SaveFormatted(PricingConfig cfg)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"Note\": \"USD per 1M tokens & monthly subscription fees for 30-day ROI calculation.\",");
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"CodexMonthlyPlanUsd\": {0:0.##},\r\n", cfg.CodexMonthlyPlanUsd);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"AntigravityMonthlyPlanUsd\": {0:0.##},\r\n", cfg.AntigravityMonthlyPlanUsd);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"ClaudeCodeMonthlyPlanUsd\": {0:0.##},\r\n", cfg.ClaudeCodeMonthlyPlanUsd);
            sb.AppendLine("  \"Rules\": [");
            for (int i = 0; i < cfg.Rules.Count; i++)
            {
                ModelPriceRule r = cfg.Rules[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "    {{ \"Pattern\": \"{0}\", \"InputPerM\": {1:0.###}, \"CacheReadPerM\": {2:0.###}, \"OutputPerM\": {3:0.###} }}{4}",
                    r.Pattern, r.InputPerM, r.CacheReadPerM, r.OutputPerM,
                    (i < cfg.Rules.Count - 1) ? "," : "");
                sb.AppendLine();
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            File.WriteAllText(PricingFilePath, sb.ToString(), new UTF8Encoding(false));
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

        private class CachedFileData
        {
            public long LastWriteTicks;
            public long FileLength;
            public string Title;
            public List<TurnEntry> Turns;
        }

        private class CycleBucket
        {
            public double MinPct = 999.0;
            public double MaxPct = -1.0;
            public double CostUsd = 0.0;
        }

        private const int MaxCacheEntries = 512;
        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, CachedFileData> FileCache =
            new Dictionary<string, CachedFileData>(StringComparer.OrdinalIgnoreCase);

        private static readonly Regex RxCreatedAt = new Regex("\"created_at\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Compiled);
        private static readonly Regex RxModel = new Regex("\"model\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Compiled);
        private static readonly Regex RxInTok = new Regex("\"input_tokens\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);
        private static readonly Regex RxCacheRead = new Regex("\"cache_read_tokens\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);
        private static readonly Regex RxOutTok = new Regex("\"output_tokens\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);
        private static readonly Regex RxUuid = new Regex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);

        private class FamilyAccumulator
        {
            public ModelFamilySummary Summary;
            public HashSet<string> Sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        private static void PutFileCache(string key, CachedFileData data)
        {
            lock (CacheLock)
            {
                if (FileCache.Count >= MaxCacheEntries && !FileCache.ContainsKey(key))
                {
                    FileCache.Clear();
                }
                FileCache[key] = data;
            }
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

                // 1. Codex
                if (enableCodex && snap.Codex != null && (snap.Codex.HasData || snap.Codex.IsDetected))
                {
                    snap.Codex.UsageStats = ScanCodex(
                        configuredCodexHome, snap.Codex, pricing, now,
                        rolling30dStart, rolling7dStart, day0Local,
                        daily7d, allBurners, chCodex, families, ref monthTokens, ref monthCost);
                }

                // 2. Antigravity (Gemini + Claude pools)
                if (enableAntigravity)
                {
                    ProviderUsageStats gemStats;
                    ProviderUsageStats claudeStats;
                    ScanAntigravity(
                        snap.Antigravity, snap.Claude, pricing, now,
                        rolling30dStart, rolling7dStart, day0Local,
                        daily7d, allBurners, chAgyGem, chAgyClaude, families, ref monthTokens, ref monthCost,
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
                        daily7d, allBurners, chClaudeCode, families, ref monthTokens, ref monthCost);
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

                // 4. Read-only CC-Switch extra channels (de-duplicated against Codex / Antigravity / native Claude Code)
                if (enableCcSwitch)
                {
                    bool hasNativeClaudeCode = chClaudeCode.TurnCount30d > 0;
                    ScanCcSwitchExtras(
                        rolling30dStart, rolling7dStart, now, day0Local,
                        hasNativeClaudeCode, daily7d, chClaudeCode, chExtra, families,
                        ref monthTokens, ref monthCost);
                }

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

                // Smart ROI plan denominator: only include monthly plan fees for active/detected providers.
                double activePlanTotal = 0.0;
                if (chCodex.Tokens30d > 0 || (snap.Codex != null && snap.Codex.HasData))
                {
                    activePlanTotal += pricing.CodexMonthlyPlanUsd;
                }
                if (chAgyGem.Tokens30d > 0 || chAgyClaude.Tokens30d > 0 || (snap.Antigravity != null && snap.Antigravity.HasData))
                {
                    activePlanTotal += pricing.AntigravityMonthlyPlanUsd;
                }
                if (chClaudeCode.Tokens30d > 0 && pricing.ClaudeCodeMonthlyPlanUsd > 0.0)
                {
                    activePlanTotal += pricing.ClaudeCodeMonthlyPlanUsd;
                }
                double planTotal = activePlanTotal > 0.0
                    ? activePlanTotal
                    : Math.Max(1.0, pricing.CodexMonthlyPlanUsd + pricing.AntigravityMonthlyPlanUsd + pricing.ClaudeCodeMonthlyPlanUsd);

                GlobalAnalytics ga = new GlobalAnalytics();
                ga.Rolling30dTokens = monthTokens;
                ga.Rolling30dCostUsd = monthCost;
                ga.MonthlyPlanTotalUsd = planTotal;
                ga.RoiMultiplier = monthCost / planTotal;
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
            map["other"] = MakeFam("other", L10n.T("Other Models", "其他模型"), "antigravity", "#64748B");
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
            long start5 = w5 != null ? ComputeWindowStart(w5, 5L * 3600L, nowUnix) : 0L;
            DateTime cutoffUtc = TimeFormatter.FromUnixSecondsLocal(rolling30dStart - 3600L).ToUniversalTime();

            WindowUsageStats s7 = new WindowUsageStats();
            WindowUsageStats s5 = w5 != null ? new WindowUsageStats() : null;

            Dictionary<long, CycleBucket> cycleBuckets = new Dictionary<long, CycleBucket>();
            double curMinPct = 999.0;
            double curMaxPct = -1.0;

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
                        if (e.ObservedUsedPct < cb.MinPct) cb.MinPct = e.ObservedUsedPct;
                        if (e.ObservedUsedPct > cb.MaxPct) cb.MaxPct = e.ObservedUsedPct;
                        cb.CostUsd += cost;
                    }

                    if (e.UnixSec >= rolling7dStart)
                    {
                        sess7dTokens += tot;
                        sess7dCost += cost;
                        sess7dTurns++;
                        long ctx = e.UncachedIn + e.CacheRead + e.CacheWrite;
                        if (ctx > sessMaxCtx) sessMaxCtx = ctx;
                    }

                    if (e.UnixSec >= start7)
                    {
                        Accumulate(s7, e, cost);
                        if (e.ObservedUsedPct >= 0.0)
                        {
                            if (e.ObservedUsedPct < curMinPct) curMinPct = e.ObservedUsedPct;
                            if (e.ObservedUsedPct > curMaxPct) curMaxPct = e.ObservedUsedPct;
                        }
                    }
                    if (s5 != null && e.UnixSec >= start5)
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

            double curDelta = (curMaxPct >= curMinPct && curMinPct < 900.0) ? (curMaxPct - curMinPct) : 0.0;
            if (curMinPct <= 2.0 && used7 >= 5.0 && s7.EquivalentCostUsd > 0.01)
            {
                s7.EstimatedCapUsd = s7.EquivalentCostUsd / (used7 / 100.0);
                s7.HasEstimate = true;
                s7.EstimateNote = L10n.IsZh
                    ? string.Format(CultureInfo.InvariantCulture, "按本周期已用 {0:0.#}% 推算", used7)
                    : string.Format(CultureInfo.InvariantCulture, "Est. from {0:0.#}% cycle burn", used7);
            }
            else if (curDelta >= 5.0 && s7.EquivalentCostUsd > 0.01)
            {
                s7.EstimatedCapUsd = s7.EquivalentCostUsd / (curDelta / 100.0);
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
                    CycleBucket cb = kv.Value;
                    double dp = (cb.MaxPct >= cb.MinPct && cb.MinPct < 900.0) ? (cb.MaxPct - cb.MinPct) : 0.0;
                    if (dp >= 5.0 && cb.CostUsd > 0.05)
                    {
                        sumDelta += dp;
                        sumCost += cb.CostUsd;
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
            long g5Start = ComputeWindowStart(g5w, 5L * 3600L, nowUnix);
            long c7Start = ComputeWindowStart(c7w, 7L * 86400L, nowUnix);
            long c5Start = ComputeWindowStart(c5w, 5L * 3600L, nowUnix);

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
                    if (cd.LastWriteTimeUtc < cutoffUtc) continue;
                    string trPath = Path.Combine(cd.FullName, @".system_generated\logs\transcript.jsonl");
                    if (!File.Exists(trPath)) continue;
                    FileInfo fi = new FileInfo(trPath);
                    if (fi.LastWriteTimeUtc < cutoffUtc) continue;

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
                        string lower = string.IsNullOrEmpty(e.Model) ? "" : e.Model.ToLowerInvariant();
                        bool isClaude = lower.Contains("claude");
                        ModelPriceRule rule = pricing.Match(e.Model, isClaude ? "claude" : "gemini");
                        double cost = ComputeCost(e, rule);
                        long tot = e.UncachedIn + e.CacheRead + e.CacheWrite + e.Output;

                        RecordDailyAnd30d(e.UnixSec, tot, cost, rolling30dStart, day0Local, daily7d, ref monthTokens, ref monthCost);
                        AddChannelAndFamily(
                            e.UnixSec, rolling30dStart, rolling7dStart,
                            e.UncachedIn, e.CacheRead, e.CacheWrite, e.Output, cost,
                            isClaude ? chAgyClaude : chAgyGem,
                            families,
                            ClassifyFamily(e.Model, isClaude ? "claude" : "gemini"),
                            isClaude ? L10n.T("Antigravity Pool", "反重力池") : "Antigravity");

                        if (e.UnixSec >= rolling7dStart)
                        {
                            if (isClaude) { convClaudeTokens += tot; convClaudeCost += cost; }
                            else { convGemTokens += tot; convGemCost += cost; }
                            convTurns7d++;
                            long ctx = e.UncachedIn + e.CacheRead + e.CacheWrite;
                            if (ctx > convMaxCtx) convMaxCtx = ctx;
                        }

                        if (isClaude)
                        {
                            if (e.UnixSec >= c7Start) Accumulate(c7, e, cost);
                            if (e.UnixSec >= c5Start) Accumulate(c5, e, cost);
                        }
                        else
                        {
                            if (e.UnixSec >= g7Start) Accumulate(g7, e, cost);
                            if (e.UnixSec >= g5Start) Accumulate(g5, e, cost);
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

        internal static List<TurnEntry> ParseClaudeCodeLines(string[] lines, out string title)
        {
            List<TurnEntry> list = new List<TurnEntry>();
            title = "";
            if (lines == null) return list;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 32 * 1024 * 1024;
            HashSet<string> seenMsgIds = new HashSet<string>(StringComparer.Ordinal);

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
                    object idObj;
                    if (msg.TryGetValue("id", out idObj) && idObj != null)
                    {
                        string mid = idObj.ToString();
                        if (mid.Length > 0 && !seenMsgIds.Add(mid)) continue;
                    }

                    Dictionary<string, object> usage = CodexProvider.GetDict(msg, "usage");
                    if (usage == null) continue;

                    double dIn, dCaR, dCaW, dOut;
                    long inTok = CodexProvider.TryGetDouble(usage, "input_tokens", out dIn) ? (long)Math.Round(dIn) : 0L;
                    long caR = CodexProvider.TryGetDouble(usage, "cache_read_input_tokens", out dCaR) ? (long)Math.Round(dCaR) : 0L;
                    long caW = CodexProvider.TryGetDouble(usage, "cache_creation_input_tokens", out dCaW) ? (long)Math.Round(dCaW) : 0L;
                    long outTok = CodexProvider.TryGetDouble(usage, "output_tokens", out dOut) ? (long)Math.Round(dOut) : 0L;
                    if (inTok + caR + caW + outTok <= 0) continue;

                    string model = "claude";
                    object mObj;
                    if (msg.TryGetValue("model", out mObj) && mObj != null && mObj.ToString().Length > 0)
                    {
                        model = mObj.ToString();
                    }

                    TurnEntry te = new TurnEntry();
                    te.UnixSec = TimeFormatter.ToUnixSeconds(parsedTs);
                    te.Model = model;
                    te.UncachedIn = inTok;
                    te.CacheRead = caR;
                    te.CacheWrite = caW;
                    te.Output = outTok;
                    te.ObservedUsedPct = -1.0;
                    list.Add(te);
                }
                catch
                {
                }
            }
            return list;
        }

        private static CachedFileData GetOrParseClaudeCodeFile(FileInfo fi)
        {
            string key = fi.FullName;
            long ticks = fi.LastWriteTimeUtc.Ticks;
            long len = fi.Length;

            lock (CacheLock)
            {
                CachedFileData hit;
                if (FileCache.TryGetValue(key, out hit) && hit.LastWriteTicks == ticks && hit.FileLength == len)
                {
                    return hit;
                }
            }

            List<TurnEntry> list = new List<TurnEntry>();
            string title = "";
            try
            {
                string[] lines = CodexProvider.ReadLinesShared(key);
                list = ParseClaudeCodeLines(lines, out title);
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
            PutFileCache(key, data);
            return data;
        }

        private static void ScanCcSwitchExtras(
            long rolling30dStart,
            long rolling7dStart,
            long nowUnix,
            DateTime day0Local,
            bool skipClaudeApp,
            List<DailySpendPoint> daily7d,
            ChannelBreakdown chClaudeCode,
            ChannelBreakdown chExtra,
            Dictionary<string, FamilyAccumulator> families,
            ref long monthTokens,
            ref double monthCost)
        {
            List<CcSwitchLogRow> rows = WinSqliteReader.ReadCcSwitchExtraLogs(rolling30dStart, skipClaudeApp);
            if (rows.Count == 0) return;

            HashSet<string> extraApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rows.Count; i++)
            {
                CcSwitchLogRow r = rows[i];
                if (r.CreatedAtUnix <= 0 || r.CreatedAtUnix > nowUnix + 60) continue;
                long tot = r.InputTokens + r.OutputTokens + r.CacheReadTokens + r.CacheCreationTokens;
                double cost = r.TotalCostUsd;
                if (tot <= 0 && cost <= 0.0) continue;

                RecordDailyAnd30d(r.CreatedAtUnix, tot, cost, rolling30dStart, day0Local, daily7d, ref monthTokens, ref monthCost);

                string appLower = string.IsNullOrEmpty(r.AppType) ? "other" : r.AppType.ToLowerInvariant();
                bool isClaudeApp = appLower == "claude";
                ChannelBreakdown targetCh = isClaudeApp ? chClaudeCode : chExtra;
                string famId = ClassifyFamily(r.Model, isClaudeApp ? "claude" : "other");
                string srcLbl = isClaudeApp ? "Claude Code" : r.AppType;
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
                    return hit;
                }
            }

            List<TurnEntry> list = new List<TurnEntry>();
            string title = "";
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 8 * 1024 * 1024;

                using (FileStream fs = new FileStream(key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                {
                    string line;
                    int lineIdx = 0;
                    while ((line = sr.ReadLine()) != null)
                    {
                        lineIdx++;
                        if (title.Length == 0 && lineIdx <= 5 && line.IndexOf("\"USER_INPUT\"", StringComparison.Ordinal) >= 0)
                        {
                            try
                            {
                                Dictionary<string, object> obj = ser.DeserializeObject(line) as Dictionary<string, object>;
                                object cObj;
                                if (obj != null && obj.TryGetValue("content", out cObj) && cObj != null)
                                {
                                    title = CleanTitle(cObj.ToString());
                                }
                            }
                            catch
                            {
                            }
                        }

                        if (line.IndexOf("\"input_tokens\"", StringComparison.Ordinal) < 0) continue;

                        Match mTime = RxCreatedAt.Match(line);
                        if (!mTime.Success) continue;
                        DateTime parsed;
                        if (!DateTime.TryParse(
                            mTime.Groups[1].Value,
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                            out parsed))
                        {
                            continue;
                        }

                        Match mModel = RxModel.Match(line);
                        if (!mModel.Success) continue;

                        long inTok = MatchLong(RxInTok, line);
                        long caTok = MatchLong(RxCacheRead, line);
                        long outTok = MatchLong(RxOutTok, line);
                        if (inTok + caTok + outTok <= 0) continue;

                        TurnEntry te = new TurnEntry();
                        te.UnixSec = TimeFormatter.ToUnixSeconds(parsed);
                        te.Model = mModel.Groups[1].Value;
                        te.UncachedIn = inTok;
                        te.CacheRead = caTok;
                        te.Output = outTok;
                        te.ObservedUsedPct = -1.0;
                        list.Add(te);
                    }
                }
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
            PutFileCache(key, data);
            return data;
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
                    return hit;
                }
            }

            List<TurnEntry> list = new List<TurnEntry>();
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 32 * 1024 * 1024;
                string sessionModel = "codex";

                long prevTotal = -1L;
                long prevIn = 0L;
                long prevCache = 0L;
                long prevOut = 0L;

                using (FileStream fs = new FileStream(key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        if (line.IndexOf("\"model\"", StringComparison.Ordinal) >= 0 && sessionModel == "codex")
                        {
                            Match mm = RxModel.Match(line);
                            if (mm.Success && !string.IsNullOrEmpty(mm.Groups[1].Value))
                            {
                                sessionModel = mm.Groups[1].Value;
                            }
                        }

                        if (line.IndexOf("\"total_token_usage\"", StringComparison.Ordinal) < 0) continue;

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

                            Dictionary<string, object> payload = CodexProvider.GetDict(root, "payload");
                            Dictionary<string, object> info = CodexProvider.GetDict(payload, "info");
                            Dictionary<string, object> total = CodexProvider.GetDict(info, "total_token_usage");
                            if (total == null) continue;

                            double dTot, dIn, dCa, dOut;
                            if (!CodexProvider.TryGetDouble(total, "total_tokens", out dTot)) continue;
                            long curTot = (long)Math.Round(dTot);
                            if (curTot == prevTotal) continue;

                            long curIn = CodexProvider.TryGetDouble(total, "input_tokens", out dIn) ? (long)Math.Round(dIn) : 0L;
                            long curCa = CodexProvider.TryGetDouble(total, "cached_input_tokens", out dCa) ? (long)Math.Round(dCa) : 0L;
                            long curOut = CodexProvider.TryGetDouble(total, "output_tokens", out dOut) ? (long)Math.Round(dOut) : 0L;

                            long deltaIn, deltaCa, deltaOut;
                            if (prevTotal >= 0 && curTot > prevTotal)
                            {
                                deltaIn = Math.Max(0L, curIn - prevIn);
                                deltaCa = Math.Max(0L, curCa - prevCache);
                                deltaOut = Math.Max(0L, curOut - prevOut);
                            }
                            else
                            {
                                deltaIn = curIn;
                                deltaCa = curCa;
                                deltaOut = curOut;
                            }
                            prevTotal = curTot;
                            prevIn = curIn;
                            prevCache = curCa;
                            prevOut = curOut;

                            double obsUsed = -1.0;
                            long obsReset = 0L;
                            Dictionary<string, object> rl = CodexProvider.GetDict(payload, "rate_limits");
                            Dictionary<string, object> rlPrim = CodexProvider.GetDict(rl, "primary");
                            if (rlPrim != null)
                            {
                                double upVal, rsVal;
                                if (CodexProvider.TryGetDouble(rlPrim, "used_percent", out upVal)) obsUsed = upVal;
                                if (CodexProvider.TryGetDouble(rlPrim, "resets_at", out rsVal)) obsReset = (long)Math.Round(rsVal);
                            }

                            TurnEntry te = new TurnEntry();
                            te.UnixSec = TimeFormatter.ToUnixSeconds(parsedTs);
                            te.Model = sessionModel;
                            te.UncachedIn = Math.Max(0L, deltaIn - deltaCa);
                            te.CacheRead = deltaCa;
                            te.Output = deltaOut;
                            te.ObservedUsedPct = obsUsed;
                            te.ObservedResetUnix = obsReset;
                            list.Add(te);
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

            CachedFileData data = new CachedFileData
            {
                LastWriteTicks = ticks,
                FileLength = len,
                Title = "",
                Turns = list
            };
            PutFileCache(key, data);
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

        private static long MatchLong(Regex rx, string line)
        {
            Match m = rx.Match(line);
            if (!m.Success) return 0L;
            long val;
            return long.TryParse(m.Groups[1].Value, out val) ? val : 0L;
        }
    }
}
