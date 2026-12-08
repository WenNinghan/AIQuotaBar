using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media.Imaging;

namespace AIQuotaBar.Tests
{
    public static class TestRunner
    {
        private static int _passed = 0;
        private static int _failed = 0;

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception("Assertion failed: " + message);
            }
        }

        private static void AssertNear(double actual, double expected, double tol, string message)
        {
            if (Math.Abs(actual - expected) > tol)
            {
                throw new Exception(string.Format("Assertion failed: {0} (expected {1}, got {2})", message, expected, actual));
            }
        }

        private static void RunTest(string name, Action body)
        {
            try
            {
                body();
                _passed++;
                Console.WriteLine("  [PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("  [FAIL] " + name + " -> " + ex.Message);
            }
        }

        private static void TestCodexRateLimitParsingAndWindowOrdering()
        {
            L10n.SetLanguage("en");
            string[] lines = new string[]
            {
                "{\"type\":\"session_meta\",\"payload\":{\"id\":\"abc\"}}",
                "{\"timestamp\":\"2026-12-08T10:00:00Z\",\"payload\":{\"rate_limits\":{\"plan_type\":\"PRO\",\"primary\":{\"used_percent\":40.0,\"window_minutes\":10080,\"resets_at\":1800000000},\"secondary\":{\"used_percent\":12.5,\"window_minutes\":300,\"resets_at\":1799500000}}}}"
            };
            QuotaWindow pWin;
            QuotaWindow sWin;
            string plan;
            long eventUnix = 0;
            bool ok = CodexProvider.TryParseLatestRateLimitsFromLines(lines, new JavaScriptSerializer(), out pWin, out sWin, out plan, ref eventUnix);
            Assert(ok, "Expected rate_limits parse success");
            Assert(plan == "PRO", "Expected plan_type PRO");
            // 5h window should be normalized as primary even when JSON listed 7d first
            Assert(pWin != null && pWin.WindowMinutes == 300, "Expected 5h window promoted to primary");
            Assert(sWin != null && sWin.WindowMinutes == 10080, "Expected 7d window as secondary");
            AssertNear(pWin.RemainingPercent, 87.5, 0.01, "Expected 87.5% remaining for 5h");
            AssertNear(sWin.RemainingPercent, 60.0, 0.01, "Expected 60.0% remaining for 7d");
            Assert(eventUnix > 0, "Expected parsed eventUnix timestamp");
        }

        private static void TestCodexSharedFileReadNoLock()
        {
            string tmpDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixture_tmp");
            Directory.CreateDirectory(tmpDir);
            string file = Path.Combine(tmpDir, "active_session.jsonl");
            try
            {
                using (FileStream writer = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
                using (StreamWriter sw = new StreamWriter(writer, new UTF8Encoding(false)))
                {
                    sw.WriteLine("{\"line\":1}");
                    sw.WriteLine("{\"line\":2}");
                    sw.Flush();

                    // While writer still holds write handle open, ReadLinesShared must succeed without IOException
                    string[] lines = CodexProvider.ReadLinesShared(file);
                    Assert(lines.Length == 2, "Expected 2 lines read from actively open JSONL");
                }
            }
            finally
            {
                try { File.Delete(file); } catch { }
            }
        }

        private static void TestAntigravityUsageJsonParser()
        {
            L10n.SetLanguage("en");
            string rawOutput =
                "INFO checking local session...\n" +
                "{\"command\":{\"data\":{\"groups\":[" +
                "{\"name\":\"Gemini Models\",\"buckets\":[{\"window\":\"5h\",\"remaining_fraction\":0.82,\"reset_time\":\"2026-12-08T18:00:00Z\"},{\"window\":\"7d\",\"remaining_fraction\":0.65,\"reset_time\":\"2026-12-12T00:00:00Z\"}]}," +
                "{\"name\":\"Claude and GPT models\",\"buckets\":[{\"window\":\"5h\",\"remaining_fraction\":0.74,\"reset_time\":\"2026-12-08T17:00:00Z\"},{\"window\":\"7d\",\"remaining_fraction\":0.07,\"reset_time\":\"2026-12-10T12:00:00Z\"}]}" +
                "]}}}";

            ProviderQuota gem;
            ProviderQuota claude;
            string err;
            bool ok = AntigravityProvider.TryParseUsageJson(rawOutput, out gem, out claude, out err);
            Assert(ok, "Expected agy JSON parse success: " + err);
            Assert(gem.HasData && claude.HasData, "Expected both Gemini & Claude pools parsed");
            AssertNear(gem.PrimaryWindow.RemainingPercent, 82.0, 0.01, "Gemini 5h");
            AssertNear(gem.SecondaryWindow.RemainingPercent, 65.0, 0.01, "Gemini 7d");
            AssertNear(claude.SecondaryWindow.RemainingPercent, 7.0, 0.01, "Claude 7d");
            Assert(claude.GetBottleneck() == claude.SecondaryWindow, "Claude bottleneck should be 7d at 7%");

            ProviderQuota gBad, cBad;
            string errBad;
            bool badOk = AntigravityProvider.TryParseUsageJson("not json at all", out gBad, out cBad, out errBad);
            Assert(!badOk && errBad.Length > 0, "Malformed output should fail cleanly");
        }

        private static void TestClaudeCodeLogParsingAndDeduplication()
        {
            string[] lines = new string[]
            {
                "{\"type\":\"user\",\"message\":{\"content\":\"Fix auth middleware race condition\"}}",
                "{\"timestamp\":\"2026-12-08T09:00:00Z\",\"message\":{\"id\":\"msg_001\",\"model\":\"claude-sonnet-4-5\",\"usage\":{\"input_tokens\":1000,\"cache_read_input_tokens\":9000,\"cache_creation_input_tokens\":2000,\"output_tokens\":500}}}",
                // Duplicate message id (streaming chunk replay) must be ignored
                "{\"timestamp\":\"2026-12-08T09:00:01Z\",\"message\":{\"id\":\"msg_001\",\"model\":\"claude-sonnet-4-5\",\"usage\":{\"input_tokens\":1000,\"cache_read_input_tokens\":9000,\"cache_creation_input_tokens\":2000,\"output_tokens\":500}}}",
                "{\"timestamp\":\"2026-12-08T09:05:00Z\",\"message\":{\"id\":\"msg_002\",\"model\":\"claude-opus-4-5\",\"usage\":{\"input_tokens\":500,\"cache_read_input_tokens\":4500,\"cache_creation_input_tokens\":0,\"output_tokens\":200}}}"
            };

            string title;
            List<TokenLedgerService.TurnEntry> turns = TokenLedgerService.ParseClaudeCodeLines(lines, out title);
            Assert(turns.Count == 2, "Expected 2 deduplicated turns, got " + turns.Count);
            Assert(title.IndexOf("Fix auth", StringComparison.Ordinal) >= 0, "Expected cleaned title");
            Assert(turns[0].CacheWrite == 2000, "Expected 2000 cache_creation tokens");

            PricingConfig cfg = PricingConfig.CreateDefault();
            ModelPriceRule sonnet = cfg.Match(turns[0].Model, "claude");
            // 1000*3/1e6 + 9000*0.3/1e6 + 2000*(3*1.25)/1e6 + 500*15/1e6 = 0.003 + 0.0027 + 0.0075 + 0.0075 = 0.0207
            double cost = TokenLedgerService.ComputeCost(turns[0], sonnet);
            AssertNear(cost, 0.0207, 1e-6, "Expected exact 1.25x cache-write pricing");
        }

        private static void TestPricingConfigCleanPublicModels()
        {
            PricingConfig cfg = PricingConfig.CreateDefault();
            string[] forbidden = new string[] { "neon", "carbon", "hydrogen", "argon", "astra", "gpt-6" };
            for (int i = 0; i < cfg.Rules.Count; i++)
            {
                string pat = (cfg.Rules[i].Pattern ?? "").ToLowerInvariant();
                for (int f = 0; f < forbidden.Length; f++)
                {
                    Assert(pat != forbidden[f], "Non-public codename leaked in default PricingConfig: " + pat);
                }
            }
            Assert(cfg.Match("claude-3-7-sonnet", "claude").OutputPerM == 15.0, "Sonnet match");
            Assert(cfg.Match("gemini-2.5-flash", "gemini").OutputPerM == 3.0, "Flash match");
            Assert(cfg.Match("gpt-5-codex", "codex").OutputPerM == 15.0, "GPT-5 match");
            Assert(TokenLedgerService.ClassifyFamily("claude-sonnet-4", "other") == "claude", "Classify claude");
            Assert(TokenLedgerService.ClassifyFamily("gemini-2.5-pro", "other") == "gemini", "Classify gemini");
            Assert(TokenLedgerService.ClassifyFamily("o3-mini", "other") == "gpt", "Classify o3");
        }

        private static void TestQuotaBottleneckSelection()
        {
            ProviderQuota p = QuotaSnapshot.CreateDefaultClaude();
            p.PrimaryWindow = new QuotaWindow { WindowMinutes = 300, RemainingPercent = 74.2, UsedPercent = 25.8 };
            p.SecondaryWindow = new QuotaWindow { WindowMinutes = 10080, RemainingPercent = 6.8, UsedPercent = 93.2 };
            Assert(p.GetBottleneck() == p.SecondaryWindow, "7d (6.8%) must be bottleneck over 5h (74.2%)");

            p.PrimaryWindow.RemainingPercent = 2.0;
            Assert(p.GetBottleneck() == p.PrimaryWindow, "5h (2.0%) must be bottleneck over 7d (6.8%)");
        }

        private static void TestWindowUsageStatsEstimateAndCacheHit()
        {
            L10n.SetLanguage("en");
            WindowUsageStats st = new WindowUsageStats
            {
                UncachedInputTokens = 1000000L,
                CacheReadTokens = 8000000L,
                CacheWriteTokens = 1000000L,
                OutputTokens = 500000L,
                EquivalentCostUsd = 25.0
            };
            st.FinalizeEstimate(25.0);
            Assert(st.TotalTokens == 10500000L, "TotalTokens must include CacheWriteTokens");
            Assert(st.HasEstimate, "Expected valid estimate at 25% burn");
            AssertNear(st.EstimatedCapUsd, 100.0, 0.01, "Expected ~$100 cap");
            AssertNear(st.GetCacheHitPercent(), 80.0, 0.01, "Expected 80% cache hit over total input");
        }

        private static void TestAutoDetectVisibleProviders()
        {
            QuotaSnapshot snap = new QuotaSnapshot();
            snap.Codex.IsDetected = true;
            snap.Codex.HasData = true;
            snap.Antigravity.IsDetected = false;
            snap.Antigravity.HasData = false;
            snap.Claude.IsDetected = false;
            snap.Claude.HasData = false;
            snap.ClaudeCode.IsDetected = true;
            snap.ClaudeCode.HasData = true;

            AppSettings settings = new AppSettings();
            settings.HideUninstalledProviders = true;

            List<ProviderQuota> vis = snap.GetVisibleProviders(settings);
            Assert(vis.Count == 2, "Expected only Codex + ClaudeCode visible when agy not installed, got " + vis.Count);
            Assert(vis[0].Id == "codex" && vis[1].Id == "claude_code", "Expected Codex and ClaudeCode");

            settings.EnableCodex = false;
            List<ProviderQuota> vis2 = snap.GetVisibleProviders(settings);
            Assert(vis2.Count == 1 && vis2[0].Id == "claude_code", "Disabling Codex should hide it");
        }

        private static void TestPrivacyTitleRedaction()
        {
            L10n.SetLanguage("en");
            string en = TokenLedgerService.FormatRedactedTitle("claude_code", 2);
            Assert(en == "Claude Session #2", "Expected EN redacted title, got " + en);

            L10n.SetLanguage("zh");
            string zh = TokenLedgerService.FormatRedactedTitle("codex", 1);
            Assert(zh == "Codex 会话 #1", "Expected ZH redacted title, got " + zh);
        }

        private static void TestBilingualLocalization()
        {
            L10n.SetLanguage("en");
            Assert(!L10n.IsZh, "Expected English mode");
            Assert(L10n.WindowLabel(300) == "5-Hour", "EN 5h label");
            Assert(L10n.WindowLabel(10080) == "7-Day", "EN 7d label");
            Assert(TimeFormatter.FormatCacheBadge(TimeFormatter.NowUnix() - 120).StartsWith("Cached", StringComparison.Ordinal), "EN cache badge");

            L10n.SetLanguage("zh");
            Assert(L10n.IsZh, "Expected Chinese mode");
            Assert(L10n.WindowLabel(300) == "5 小时", "ZH 5h label");
            Assert(L10n.WindowLabel(10080) == "7 天", "ZH 7d label");
            Assert(TimeFormatter.FormatCacheBadge(TimeFormatter.NowUnix() - 120).StartsWith("缓存", StringComparison.Ordinal), "ZH cache badge");
        }

        private static void TestTokenAndUsdFormatting()
        {
            Assert(TokenFormatter.FormatTokens(0) == "0", "0 tokens");
            Assert(TokenFormatter.FormatTokens(1500) == "1.5K", "1.5K tokens");
            Assert(TokenFormatter.FormatTokens(144400000) == "144.4M", "144.4M tokens");
            Assert(TokenFormatter.FormatTokens(1680000000) == "1.68B", "1.68B tokens");
            Assert(TokenFormatter.FormatUsd(584.2) == "$584", "$584");
            Assert(TokenFormatter.FormatUsd(28.44) == "$28.4", "$28.4");
            Assert(TokenFormatter.FormatUsd(4.25) == "$4.25", "$4.25");
        }

        private static void TestBurnCardExporterRendersValidPng()
        {
            L10n.SetLanguage("en");
            string tmpDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixture_tmp");
            Directory.CreateDirectory(tmpDir);
            string outPng = Path.Combine(tmpDir, "test_burn_card.png");
            try
            {
                QuotaSnapshot demo = Program.BuildDemoSnapshot();
                BurnCardExporter.ExportBurnCard(demo, outPng, true);
                Assert(File.Exists(outPng), "Burn card PNG not written");
                byte[] bytes = File.ReadAllBytes(outPng);
                Assert(bytes.Length > 20000, "Burn card PNG unexpectedly tiny: " + bytes.Length);
                Assert(bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47, "Invalid PNG header");

                using (FileStream fs = File.OpenRead(outPng))
                {
                    BitmapDecoder dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    Assert(dec.Frames[0].PixelWidth == 1200 && dec.Frames[0].PixelHeight == 630,
                        string.Format("Expected 1200x630 PNG, got {0}x{1}", dec.Frames[0].PixelWidth, dec.Frames[0].PixelHeight));
                }
            }
            finally
            {
                try { File.Delete(outPng); } catch { }
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Console.WriteLine("Running AIQuotaBar v2.0 Test Suite...");
            RunTest("Codex rate_limits parsing & 5h/7d ordering", TestCodexRateLimitParsingAndWindowOrdering);
            RunTest("Codex active-session FileShare.ReadWrite", TestCodexSharedFileReadNoLock);
            RunTest("Antigravity agy JSON parser & malformed guard", TestAntigravityUsageJsonParser);
            RunTest("Claude Code JSONL dedup & 1.25x cache-write pricing", TestClaudeCodeLogParsingAndDeduplication);
            RunTest("PricingConfig public models & zero internal codenames", TestPricingConfigCleanPublicModels);
            RunTest("Quota bottleneck-first window selection", TestQuotaBottleneckSelection);
            RunTest("WindowUsageStats estimate & CacheWrite accounting", TestWindowUsageStatsEstimateAndCacheHit);
            RunTest("Auto-detect visible providers & toggles", TestAutoDetectVisibleProviders);
            RunTest("Privacy mode title redaction (EN/ZH)", TestPrivacyTitleRedaction);
            RunTest("Bilingual L10n & TimeFormatter (EN/ZH)", TestBilingualLocalization);
            RunTest("Token & USD formatting boundaries", TestTokenAndUsdFormatting);
            RunTest("BurnCardExporter 1200x630 PNG rendering", TestBurnCardExporterRendersValidPng);

            Console.WriteLine(string.Format("Summary: {0} passed, {1} failed", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }
    }
}
