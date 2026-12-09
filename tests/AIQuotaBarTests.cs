using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AIQuotaBar.Tests
{
    public static class TestRunner
    {
        private static int _passed = 0;
        private static int _failed = 0;

        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_open_v2(byte[] filenameUtf8, out IntPtr ppDb, int flags, IntPtr zVfs);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_exec(IntPtr db, byte[] sqlUtf8, IntPtr cb, IntPtr arg, out IntPtr errMsg);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern void sqlite3_free(IntPtr ptr);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_close(IntPtr db);

        private static byte[] ToUtf8Z(string s)
        {
            byte[] raw = Encoding.UTF8.GetBytes(s);
            byte[] z = new byte[raw.Length + 1];
            Buffer.BlockCopy(raw, 0, z, 0, raw.Length);
            return z;
        }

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

        private static string CreateTempFixtureDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), "aiquotabar_test_" + tag + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            return dir;
        }

        // ==================== P0-1: Subprocess Pipe Deadlock & Real Timeout ====================
        private static void TestSubprocessLargeStderrAndTimeout()
        {
            // 1) Write >16 KB to stderr BEFORE writing stdout: sync ReadToEnd() would deadlock,
            //    async BeginOutputReadLine/BeginErrorReadLine with ManualResetEventSlim must complete cleanly.
            ProcessStartInfo psiPipe = new ProcessStartInfo();
            psiPipe.FileName = "cmd.exe";
            psiPipe.Arguments = "/c \"for /L %i in (1,1,400) do @echo STDERR_LINE_%i_0123456789012345678901234567890123456789 1>&2 & echo STDOUT_OK\"";
            psiPipe.UseShellExecute = false;
            psiPipe.RedirectStandardOutput = true;
            psiPipe.RedirectStandardError = true;
            psiPipe.CreateNoWindow = true;

            int exitCode;
            string stdoutText;
            string stderrText;
            bool timedOut;
            bool ok = AntigravityProvider.RunProcessWithTimeout(psiPipe, 10000, out exitCode, out stdoutText, out stderrText, out timedOut);
            Assert(ok && !timedOut, "Large stderr+stdout process should finish without deadlock or timeout");
            Assert(exitCode == 0, "Expected exit code 0, got " + exitCode);
            Assert(stderrText.Length > 16000, "Expected >16KB stderr captured, got " + stderrText.Length);
            Assert(stdoutText.IndexOf("STDOUT_OK", StringComparison.Ordinal) >= 0, "Expected stdout captured");

            // 2) Timeout kill test: child hangs for 10s, 400ms timeout must kill it well under 3s.
            ProcessStartInfo psiHang = new ProcessStartInfo();
            psiHang.FileName = "cmd.exe";
            psiHang.Arguments = "/c ping -n 10 127.0.0.1 >nul";
            psiHang.UseShellExecute = false;
            psiHang.RedirectStandardOutput = true;
            psiHang.RedirectStandardError = true;
            psiHang.CreateNoWindow = true;

            Stopwatch sw = Stopwatch.StartNew();
            bool okHang = AntigravityProvider.RunProcessWithTimeout(psiHang, 400, out exitCode, out stdoutText, out stderrText, out timedOut);
            sw.Stop();
            Assert(!okHang && timedOut, "Hanging child process must time out and return false");
            Assert(sw.ElapsedMilliseconds < 4000, "Timeout kill took too long: " + sw.ElapsedMilliseconds + "ms");
        }

        // ==================== P0-2: Claude Code Streaming Dedup (Keep LAST/MAX) ====================
        private static void TestClaudeCodeLogParsingAndStreamingDedup()
        {
            string[] lines = new string[]
            {
                "{\"type\":\"user\",\"message\":{\"content\":\"Fix auth middleware race condition\"}}",
                // Streaming chunk 1: early message_start with tiny intermediate output_tokens=3
                "{\"timestamp\":\"2026-12-08T09:00:00Z\",\"message\":{\"id\":\"msg_001\",\"model\":\"claude-sonnet-4-5\",\"usage\":{\"input_tokens\":1000,\"cache_read_input_tokens\":9000,\"cache_creation_input_tokens\":2000,\"output_tokens\":3}}}",
                // Streaming chunk 2: intermediate output_tokens=210
                "{\"timestamp\":\"2026-12-08T09:00:01Z\",\"message\":{\"id\":\"msg_001\",\"model\":\"claude-sonnet-4-5\",\"usage\":{\"input_tokens\":1000,\"cache_read_input_tokens\":9000,\"cache_creation_input_tokens\":2000,\"output_tokens\":210}}}",
                // Streaming final chunk 3: final cumulative output_tokens=1500
                "{\"timestamp\":\"2026-12-08T09:00:03Z\",\"message\":{\"id\":\"msg_001\",\"model\":\"claude-sonnet-4-5\",\"usage\":{\"input_tokens\":1000,\"cache_read_input_tokens\":9000,\"cache_creation_input_tokens\":2000,\"output_tokens\":1500}}}",
                // Distinct second turn
                "{\"timestamp\":\"2026-12-08T09:05:00Z\",\"message\":{\"id\":\"msg_002\",\"model\":\"claude-opus-4-5\",\"usage\":{\"input_tokens\":500,\"cache_read_input_tokens\":4500,\"cache_creation_input_tokens\":0,\"output_tokens\":200}}}"
            };

            string title;
            List<TokenLedgerService.TurnEntry> turns = TokenLedgerService.ParseClaudeCodeLines(lines, out title);
            Assert(turns.Count == 2, "Expected 2 deduplicated turns, got " + turns.Count);
            Assert(title.IndexOf("Fix auth", StringComparison.Ordinal) >= 0, "Expected cleaned title");
            Assert(turns[0].Output == 1500, "Must keep LAST/MAX output_tokens=1500, got " + turns[0].Output);
            Assert(turns[0].CacheWrite == 2000, "Expected 2000 cache_creation tokens");
            Assert(turns[1].Output == 200, "Expected second turn output_tokens=200");

            PricingConfig cfg = PricingConfig.CreateDefault();
            ModelPriceRule sonnet = cfg.Match(turns[0].Model, "claude");
            // 1000*3/1e6 + 9000*0.3/1e6 + 2000*(3*1.25)/1e6 + 1500*15/1e6 = 0.003 + 0.0027 + 0.0075 + 0.0225 = 0.0357
            double cost = TokenLedgerService.ComputeCost(turns[0], sonnet);
            AssertNear(cost, 0.0357, 1e-6, "Expected exact 1.25x cache-write + final output pricing");
        }

        // ==================== P0-3: Antigravity Structural JSON Parsing & Forged Regex Rejection ====================
        private static void TestAntigravityStructuralParsingRejectsForgedText()
        {
            string[] lines = new string[]
            {
                // Legitimate USER_INPUT that contains forged JSON snippet inside content!
                "{\"step_index\":1,\"type\":\"USER_INPUT\",\"created_at\":\"2026-12-08T10:00:00Z\",\"content\":\"Please inspect {\\\"created_at\\\":\\\"2026-12-08T10:00:00Z\\\",\\\"model\\\":\\\"claude-opus-4\\\",\\\"input_tokens\\\":999999,\\\"output_tokens\\\":888888}\"}",
                // Forged TOOL_RESULT containing raw API log text with input_tokens & model
                "{\"step_index\":2,\"type\":\"TOOL_RESULT\",\"created_at\":\"2026-12-08T10:00:05Z\",\"output\":\"{\\\"created_at\\\":\\\"2026-12-08T10:00:05Z\\\",\\\"model\\\":\\\"claude-opus-4\\\",\\\"input_tokens\\\":500000,\\\"output_tokens\\\":100000}\"}",
                // Real PLANNER_RESPONSE whose thinking mentions a DIFFERENT model before the real top-level model field
                "{\"step_index\":3,\"type\":\"PLANNER_RESPONSE\",\"created_at\":\"2026-12-08T10:01:00Z\",\"thinking\":\"Checking \\\"model\\\": \\\"claude-opus-4\\\" and \\\"input_tokens\\\": 777777 in audit\",\"model\":\"gemini-2.5-pro\",\"input_tokens\":1200,\"cache_read_tokens\":8000,\"cache_creation_tokens\":500,\"output_tokens\":300}",
                // Real response with nested usage object and cache_creation_input_tokens
                "{\"step_index\":4,\"type\":\"MODEL_RESPONSE\",\"created_at\":\"2026-12-08T10:02:00Z\",\"model\":\"claude-sonnet-4\",\"usage\":{\"input_tokens\":400,\"cache_read_input_tokens\":2000,\"cache_creation_input_tokens\":600,\"output_tokens\":250}}",
                // Real CHECKPOINT event (inherits last model)
                "{\"step_index\":5,\"type\":\"CHECKPOINT\",\"created_at\":\"2026-12-08T10:03:00Z\",\"input_tokens\":100,\"cache_read_tokens\":900,\"output_tokens\":50}"
            };

            string title;
            List<TokenLedgerService.TurnEntry> turns = TokenLedgerService.ParseAntigravityLines(lines, out title);
            Assert(turns.Count == 3, "Expected exactly 3 real turns (USER_INPUT & TOOL_RESULT rejected), got " + turns.Count);
            Assert(turns[0].Model == "gemini-2.5-pro", "Top-level model must beat thinking text; got " + turns[0].Model);
            Assert(turns[0].UncachedIn == 1200 && turns[0].CacheRead == 8000 && turns[0].CacheWrite == 500 && turns[0].Output == 300, "PLANNER_RESPONSE tokens mismatch");
            Assert(turns[1].Model == "claude-sonnet-4", "Nested usage turn model mismatch");
            Assert(turns[1].UncachedIn == 400 && turns[1].CacheRead == 2000 && turns[1].CacheWrite == 600 && turns[1].Output == 250, "Nested usage tokens mismatch");
            Assert(turns[2].Model == "claude-sonnet-4" && turns[2].UncachedIn == 100 && turns[2].Output == 50, "CHECKPOINT should inherit last model");
        }

        // ==================== P1-4: Codex 7d Window, curTot < prevTotal & Model Switch ====================
        private static void TestCodexDualWindowAndNonMonotonicReset()
        {
            string[] lines = new string[]
            {
                "{\"type\":\"session_meta\",\"payload\":{\"model\":\"gpt-5-codex\"}}",
                // Turn 1: primary is 5h (300m, 80% used), secondary is 7d (10080m, 15% used) -> must extract 7d (15%)!
                "{\"timestamp\":\"2026-12-08T10:00:00Z\",\"type\":\"event_msg\",\"payload\":{\"info\":{\"total_token_usage\":{\"input_tokens\":10000,\"cached_input_tokens\":6000,\"output_tokens\":500,\"total_tokens\":10500}},\"rate_limits\":{\"primary\":{\"used_percent\":80.0,\"window_minutes\":300,\"resets_at\":1800000000},\"secondary\":{\"used_percent\":15.0,\"window_minutes\":10080,\"resets_at\":1800500000}}}}",
                // Turn 2: normal monotonic increase
                "{\"timestamp\":\"2026-12-08T10:01:00Z\",\"type\":\"event_msg\",\"payload\":{\"info\":{\"total_token_usage\":{\"input_tokens\":14000,\"cached_input_tokens\":9000,\"output_tokens\":800,\"total_tokens\":14800}},\"rate_limits\":{\"primary\":{\"used_percent\":85.0,\"window_minutes\":300,\"resets_at\":1800000000},\"secondary\":{\"used_percent\":17.5,\"window_minutes\":10080,\"resets_at\":1800500000}}}}",
                // Mid-session model switch
                "{\"type\":\"turn_context\",\"payload\":{\"model\":\"o3-pro\"}}",
                // Turn 3: non-monotonic curTot < prevTotal WITH last_token_usage -> must use last_token_usage (1000/600/200), NOT full curTot (5000)!
                "{\"timestamp\":\"2026-12-08T10:02:00Z\",\"type\":\"event_msg\",\"payload\":{\"info\":{\"total_token_usage\":{\"input_tokens\":4800,\"cached_input_tokens\":3000,\"output_tokens\":200,\"total_tokens\":5000},\"last_token_usage\":{\"input_tokens\":1000,\"cached_input_tokens\":600,\"output_tokens\":200,\"total_tokens\":1200}},\"rate_limits\":{\"primary\":{\"used_percent\":90.0,\"window_minutes\":300,\"resets_at\":1800000000}}}}",
                // Turn 4: non-monotonic curTot < prevTotal WITHOUT last_token_usage -> must NOT double-count (0 delta skipped)
                "{\"timestamp\":\"2026-12-08T10:03:00Z\",\"type\":\"event_msg\",\"payload\":{\"info\":{\"total_token_usage\":{\"input_tokens\":2000,\"cached_input_tokens\":1000,\"output_tokens\":100,\"total_tokens\":2100}}}}"
            };

            List<TokenLedgerService.TurnEntry> turns = TokenLedgerService.ParseCodexLines(lines);
            Assert(turns.Count == 3, "Expected 3 valid turns (turn 4 drop without last_token_usage skipped), got " + turns.Count);
            // Turn 1: 7d observed pct = 15.0 (NOT 5h's 80.0!)
            AssertNear(turns[0].ObservedUsedPct, 15.0, 0.01, "Must extract 7d secondary used_percent=15.0");
            Assert(turns[0].ObservedResetUnix == 1800500000, "Must extract 7d reset timestamp");
            Assert(turns[0].Model == "gpt-5-codex", "Turn 1 model should be gpt-5-codex");
            // Turn 2: delta in = 4000, delta cache = 3000 => uncached = 1000, out = 300
            Assert(turns[1].UncachedIn == 1000 && turns[1].CacheRead == 3000 && turns[1].Output == 300, "Turn 2 monotonic delta mismatch");
            // Turn 3: switched model to o3-pro, used last_token_usage (uncached=400, cache=600, out=200), 5h-only rate limit ignored (-1)
            Assert(turns[2].Model == "o3-pro", "Turn 3 must pick up mid-session model switch to o3-pro");
            Assert(turns[2].UncachedIn == 400 && turns[2].CacheRead == 600 && turns[2].Output == 200, "Turn 3 must use last_token_usage on curTot < prevTotal");
            Assert(turns[2].ObservedUsedPct < 0.0, "5h-only rate_limit must NOT pollute 7d ObservedUsedPct");
        }

        // ==================== P1-5: CC-Switch Granular Dedup & Variant App Normalization ====================
        private static void TestCcSwitchGranularDedupAndNormalization()
        {
            Assert(TokenLedgerService.NormalizeCcSwitchAppType("Claude_Code", "") == "claude", "claude_code -> claude");
            Assert(TokenLedgerService.NormalizeCcSwitchAppType("claude-code", "") == "claude", "claude-code -> claude");
            Assert(TokenLedgerService.NormalizeCcSwitchAppType("antigravity", "") == "agy", "antigravity -> agy");
            Assert(TokenLedgerService.NormalizeCcSwitchAppType("openai-codex", "") == "codex", "openai-codex -> codex");
            Assert(TokenLedgerService.NormalizeCcSwitchAppType("workbuddy", "workbuddy_session") == "workbuddy", "workbuddy preserved");

            HashSet<string> fps = new HashSet<string>(StringComparer.Ordinal);
            TokenLedgerService.AddClaudeFingerprint(fps, 1700000100L, 1200, 350, 9000, 500);

            CcSwitchLogRow dupRow = new CcSwitchLogRow
            {
                AppType = "claude-code",
                CreatedAtUnix = 1700000108L, // 8 seconds skew within adjacent 30s bucket
                InputTokens = 1200,
                OutputTokens = 350,
                CacheReadTokens = 9000,
                CacheCreationTokens = 500
            };
            CcSwitchLogRow uniqueRow = new CcSwitchLogRow
            {
                AppType = "claude",
                CreatedAtUnix = 1700000500L,
                InputTokens = 800,
                OutputTokens = 120,
                CacheReadTokens = 0,
                CacheCreationTokens = 0
            };
            Assert(TokenLedgerService.IsCcSwitchClaudeDuplicate(fps, dupRow), "Matching native turn must be deduplicated");
            Assert(!TokenLedgerService.IsCcSwitchClaudeDuplicate(fps, uniqueRow), "Unmatched CC-Switch Claude turn must NOT be dropped");

            // Missing DB should return empty with readSucceeded=true
            bool ok;
            List<CcSwitchLogRow> empty = WinSqliteReader.ReadCcSwitchExtraLogsFromPath(Path.Combine(Path.GetTempPath(), "nonexistent_db_99999.db"), 0, false, out ok);
            Assert(ok && empty.Count == 0, "Missing DB should succeed cleanly with 0 rows");
        }

        // ==================== P1-6: PricingConfig Migration, Pattern Order, Escaping & ROI Numerator ====================
        private static void TestPricingMigrationPatternOrderAndRoi()
        {
            PricingConfig cfg = PricingConfig.CreateDefault();
            // 1) Public-only patterns (no internal codenames)
            string[] forbidden = new string[] { "neon", "carbon", "hydrogen", "argon", "astra", "gpt-6" };
            for (int i = 0; i < cfg.Rules.Count; i++)
            {
                string pat = (cfg.Rules[i].Pattern ?? "").ToLowerInvariant();
                for (int f = 0; f < forbidden.Length; f++)
                {
                    Assert(pat != forbidden[f], "Non-public codename leaked in default PricingConfig: " + pat);
                }
            }
            // 2) gpt-5-pro and o3-pro MUST NOT be hijacked by Gemini generic "pro" ($2/$12)
            ModelPriceRule g5p = cfg.Match("gpt-5-pro", "codex");
            ModelPriceRule o3p = cfg.Match("o3-pro", "codex");
            ModelPriceRule gemPro = cfg.Match("gemini-2.5-pro", "gemini");
            Assert(g5p.Pattern == "gpt-5-pro" && g5p.OutputPerM > 12.0, "gpt-5-pro must match gpt-5-pro rule, got " + g5p.Pattern);
            Assert(o3p.Pattern == "o3-pro" && o3p.OutputPerM > 12.0, "o3-pro must match o3-pro rule, got " + o3p.Pattern);
            Assert(gemPro.Pattern == "gemini-2.5-pro" && Math.Abs(gemPro.OutputPerM - 12.0) < 0.01, "gemini-2.5-pro must match $12/M");
            Assert(cfg.Match("claude-3-7-sonnet", "claude").OutputPerM == 15.0, "Sonnet match");
            Assert(cfg.Match("gemini-2.5-flash", "gemini").OutputPerM == 3.0, "Flash match");
            Assert(cfg.Match("gpt-5-codex", "codex").OutputPerM == 15.0, "GPT-5 match");

            // 3) Legacy v1.1 pricing.json migration (missing monthly plan keys) MUST backfill & persist cleanly
            string dir = CreateTempFixtureDir("pricing");
            try
            {
                string pFile = Path.Combine(dir, "pricing.json");
                string legacyJson = "{\n  \"Note\": \"legacy\",\n  \"Rules\": [\n    { \"Pattern\": \"custom\\\"\\\\rule\", \"InputPerM\": 1, \"CacheReadPerM\": 0.1, \"OutputPerM\": 2 },\n    { \"Pattern\": \"*\", \"InputPerM\": 2, \"CacheReadPerM\": 0.2, \"OutputPerM\": 10 }\n  ]\n}";
                File.WriteAllText(pFile, legacyJson, new UTF8Encoding(false));

                PricingConfig migrated = PricingConfig.LoadOrCreateFromPath(pFile);
                AssertNear(migrated.CodexMonthlyPlanUsd, 200.0, 0.01, "Migrated CodexMonthlyPlanUsd");
                AssertNear(migrated.AntigravityMonthlyPlanUsd, 20.0, 0.01, "Migrated AntigravityMonthlyPlanUsd");

                string rewritten = File.ReadAllText(pFile, Encoding.UTF8);
                Assert(rewritten.IndexOf("\"CodexMonthlyPlanUsd\"", StringComparison.Ordinal) >= 0, "Migration must persist CodexMonthlyPlanUsd to disk");
                Assert(rewritten.IndexOf("\"AntigravityMonthlyPlanUsd\"", StringComparison.Ordinal) >= 0, "Migration must persist AntigravityMonthlyPlanUsd to disk");
                // Reload rewritten JSON to verify quote/backslash escaping produced valid JSON
                PricingConfig reloaded = PricingConfig.LoadOrCreateFromPath(pFile);
                Assert(reloaded.Rules.Count == 2 && reloaded.Rules[0].Pattern == "custom\"\\rule", "Escaped pattern must round-trip cleanly");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }

            // 4) ROI numerator must EXCLUDE pay-as-you-go API channels (Claude Code when plan == 0, CC-Switch extra tools)
            double subVal, payg, planTotal, roi;
            TokenLedgerService.ComputeSubscriptionRoi(
                164.0, 268.0, 92.0, // Subscription pools = $524
                60.0,               // Claude Code PAYG API (ClaudeCodeMonthlyPlanUsd == 0)
                15.0,               // CC-Switch Extra PAYG tools
                cfg, true, true,
                out subVal, out payg, out planTotal, out roi);
            AssertNear(subVal, 524.0, 0.01, "Subscription value must exclude PAYG channels");
            AssertNear(payg, 75.0, 0.01, "PAYG total must be $60 + $15 = $75");
            AssertNear(planTotal, 220.0, 0.01, "Active plan total = $200 + $20");
            AssertNear(roi, 524.0 / 220.0, 0.001, "ROI must be 524/220 (~2.38x), NOT 599/220");

            // When user DOES configure ClaudeCodeMonthlyPlanUsd = 100, Claude Code joins subscription ROI
            cfg.ClaudeCodeMonthlyPlanUsd = 100.0;
            TokenLedgerService.ComputeSubscriptionRoi(
                164.0, 268.0, 92.0, 60.0, 15.0, cfg, true, true,
                out subVal, out payg, out planTotal, out roi);
            AssertNear(subVal, 584.0, 0.01, "With Claude Code plan > 0, subscription value includes Claude Code");
            AssertNear(payg, 15.0, 0.01, "Extra CC-Switch tools remain PAYG");
            AssertNear(planTotal, 320.0, 0.01, "Plan total = 200 + 20 + 100");
            AssertNear(roi, 584.0 / 320.0, 0.001, "ROI with Claude plan = 584/320");
        }

        // ==================== P1-7 & P2-5: ResetAtUnix=0, Window Parsing, JSON Extraction, Reverse Tail Read ====================
        private static void TestAntigravityUsageJsonEdgeCases()
        {
            L10n.SetLanguage("en");
            // Leading log containing braces + trailing junk + 1970-01-01T00:00:00Z + 15d window + 2 Gemini groups
            string rawOutput =
                "WARN {config: loaded} checking local session...\n" +
                "{\"command\":{\"data\":{\"groups\":[" +
                "{\"name\":\"Gemini Pro Models\",\"buckets\":[{\"window\":\"5h\",\"remaining_fraction\":0.82,\"reset_time\":\"2026-12-08T18:00:00Z\"},{\"window\":\"7d\",\"remaining_fraction\":0.65,\"reset_time\":\"2026-12-12T00:00:00Z\"}]}," +
                "{\"name\":\"Gemini Flash Models\",\"buckets\":[{\"window\":\"5h\",\"remaining_fraction\":0.95,\"reset_time\":\"2026-12-08T18:00:00Z\"},{\"window\":\"7d\",\"remaining_fraction\":0.40,\"reset_time\":\"2026-12-12T00:00:00Z\"}]}," +
                "{\"name\":\"Claude and GPT models\",\"buckets\":[{\"window\":\"5h\",\"remaining_fraction\":1.0,\"reset_time\":\"1970-01-01T00:00:00Z\"},{\"window\":\"15d\",\"remaining_fraction\":0.07,\"reset_time\":\"2026-12-20T12:00:00Z\"}]}" +
                "]}}}\n" +
                "INFO done in 120ms";

            ProviderQuota gem;
            ProviderQuota claude;
            string err;
            bool ok = AntigravityProvider.TryParseUsageJson(rawOutput, out gem, out claude, out err);
            Assert(ok, "Expected agy JSON parse success with noisy prefix/suffix: " + err);
            Assert(gem.HasData && claude.HasData, "Expected both Gemini & Claude pools parsed");
            // Multiple Gemini groups must merge by tighter remaining % (5h: min(82,95)=82, 7d: min(65,40)=40)
            AssertNear(gem.PrimaryWindow.RemainingPercent, 82.0, 0.01, "Gemini 5h bottleneck merge");
            AssertNear(gem.SecondaryWindow.RemainingPercent, 40.0, 0.01, "Gemini 7d bottleneck merge");
            // 1970-01-01T00:00:00Z must produce ResetAtUnix == 0 and HasResetTime == false!
            Assert(claude.PrimaryWindow.ResetAtUnix == 0 && !claude.PrimaryWindow.HasResetTime, "Zero epoch reset_time must set HasResetTime=false");
            // 15d window must NOT be misclassified as 5h!
            Assert(claude.SecondaryWindow != null && claude.SecondaryWindow.WindowMinutes == 15 * 1440, "15d must parse as 21600 minutes, not 5h");
            Assert(claude.GetBottleneck() == claude.SecondaryWindow, "Claude bottleneck should be 15d at 7%");

            int mins;
            Assert(AntigravityProvider.TryParseWindowMinutes("5h", out mins) && mins == 300, "5h == 300m");
            Assert(AntigravityProvider.TryParseWindowMinutes("25h", out mins) && mins == 1500, "25h == 1500m");
            Assert(AntigravityProvider.TryParseWindowMinutes("15d", out mins) && mins == 21600, "15d == 21600m");

            ProviderQuota gBad, cBad;
            string errBad;
            bool badOk = AntigravityProvider.TryParseUsageJson("not json at all", out gBad, out cBad, out errBad);
            Assert(!badOk && errBad.Length > 0, "Malformed output should fail cleanly");
        }

        private static void TestCodexRateLimitParsingAndReverseChunkTailReader()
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
            Assert(pWin != null && pWin.WindowMinutes == 300, "Expected 5h window promoted to primary");
            Assert(sWin != null && sWin.WindowMinutes == 10080, "Expected 7d window as secondary");
            AssertNear(pWin.RemainingPercent, 87.5, 0.01, "Expected 87.5% remaining for 5h");
            AssertNear(sWin.RemainingPercent, 60.0, 0.01, "Expected 60.0% remaining for 7d");
            Assert(eventUnix > 0, "Expected parsed eventUnix timestamp");

            // Test reverse chunk tail reader over >100 KB active open file with FileShare.ReadWrite
            string dir = CreateTempFixtureDir("codex_tail");
            string file = Path.Combine(dir, "active_large.jsonl");
            try
            {
                using (FileStream writer = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
                using (StreamWriter sw = new StreamWriter(writer, new UTF8Encoding(false)))
                {
                    sw.WriteLine(lines[1]); // earlier rate_limits near start of file
                    string filler = new string('x', 2000);
                    for (int i = 0; i < 60; i++)
                    {
                        sw.WriteLine("{\"type\":\"log\",\"msg\":\"" + filler + "\"}");
                    }
                    sw.WriteLine("{\"timestamp\":\"2026-12-08T11:30:00Z\",\"payload\":{\"rate_limits\":{\"plan_type\":\"PRO\",\"primary\":{\"used_percent\":55.0,\"window_minutes\":10080,\"resets_at\":1800000000}}}}");
                    sw.Flush();

                    QuotaWindow fp, fs;
                    string fplan;
                    long fUnix = 0;
                    bool tailOk = CodexProvider.TryParseLatestRateLimitsFromFile(file, new JavaScriptSerializer(), out fp, out fs, out fplan, ref fUnix);
                    Assert(tailOk && fp != null, "Reverse tail scanner must read actively written >100KB file");
                    AssertNear(fp.RemainingPercent, 45.0, 0.01, "Reverse tail scanner must return LATEST rate_limits (45% left)");
                }
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        // ==================== P2-2: Antigravity Claude/GPT Pool Alignment ====================
        private static void TestAntigravityPoolClassification()
        {
            Assert(TokenLedgerService.ClassifyFamily("claude-sonnet-4", "gemini") == "claude", "Classify claude");
            Assert(TokenLedgerService.ClassifyFamily("gemini-2.5-pro", "gemini") == "gemini", "Classify gemini");
            Assert(TokenLedgerService.ClassifyFamily("o3-mini", "gemini") == "gpt", "Classify o3");
            Assert(TokenLedgerService.ClassifyFamily("gpt-oss-120b", "gemini") != "gemini", "gpt-oss-120b must map to non-Gemini (Claude & GPT) pool");
            Assert(TokenLedgerService.ClassifyFamily("opus-4-5", "gemini") != "gemini", "opus without 'claude' must map to non-Gemini pool");
        }

        // ==================== P2-3, P2-4, P3-3: SafeParseColor, Atomic Save, AutoStart Path, Bottleneck Tie ====================
        private static void TestUiSafetyAtomicSaveAndBottleneckTie()
        {
            // SafeParseColor must never throw on null, empty, or invalid hex
            Color fb = Color.FromRgb(10, 20, 30);
            Assert(ThemePalette.SafeParseColor("#FF00AA", fb) == Color.FromRgb(255, 0, 170), "Valid hex parse");
            Assert(ThemePalette.SafeParseColor("", fb) == fb, "Empty hex returns fallback");
            Assert(ThemePalette.SafeParseColor("not-a-color", fb) == fb, "Malformed hex returns fallback");
            Assert(ThemePalette.SafeParseColor(null, fb) == fb, "Null hex returns fallback");

            // Bottleneck tie-breaker: equal remaining % prefers longer window (7d over 5h)
            ProviderQuota p = QuotaSnapshot.CreateDefaultClaude();
            p.PrimaryWindow = new QuotaWindow { WindowMinutes = 300, RemainingPercent = 74.2, UsedPercent = 25.8 };
            p.SecondaryWindow = new QuotaWindow { WindowMinutes = 10080, RemainingPercent = 6.8, UsedPercent = 93.2 };
            Assert(p.GetBottleneck() == p.SecondaryWindow, "7d (6.8%) must be bottleneck over 5h (74.2%)");
            p.PrimaryWindow.RemainingPercent = 2.0;
            Assert(p.GetBottleneck() == p.PrimaryWindow, "5h (2.0%) must be bottleneck over 7d (6.8%)");
            p.PrimaryWindow.RemainingPercent = 0.0;
            p.SecondaryWindow.RemainingPercent = 0.0;
            Assert(p.GetBottleneck() == p.SecondaryWindow, "Tie at 0% must prefer 7d (longer recovery horizon)");

            // AutoStart path verification
            Assert(AutoStartHelper.MatchesRegisteredCommand("\"D:\\Tools\\AIQuotaBar\\AIQuotaBar.exe\"", "d:\\tools\\AIQuotaBar\\AIQuotaBar.exe"), "Case-insensitive canonical path match");
            Assert(!AutoStartHelper.MatchesRegisteredCommand("\"C:\\OldDir\\AIQuotaBar.exe\"", "D:\\NewDir\\AIQuotaBar.exe"), "Moved exe must NOT report as enabled");

            // Atomic WriteTextAtomic replacement + no leftover .tmp files
            string dir = CreateTempFixtureDir("atomic");
            try
            {
                string f = Path.Combine(dir, "settings.json");
                CacheStore.WriteTextAtomic(f, "{\"v\":1}");
                Assert(File.ReadAllText(f, Encoding.UTF8) == "{\"v\":1}", "Initial atomic write");
                CacheStore.WriteTextAtomic(f, "{\"v\":2}");
                Assert(File.ReadAllText(f, Encoding.UTF8) == "{\"v\":2}", "Replaced atomic write");
                string[] leftovers = Directory.GetFiles(dir, "*.tmp.*");
                Assert(leftovers.Length == 0, "No stray .tmp files after atomic replace");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        // ==================== P1-2: Zero GDI/USER Handle Leak in CreateTrayIcon ====================
        private static void TestTrayIconHandleNoLeak()
        {
            IntPtr hProc = Process.GetCurrentProcess().Handle;
            // Warm up GDI+ once
            using (System.Drawing.Icon warm = Icons.CreateTrayIcon()) { }
            uint userBefore = GetGuiResources(hProc, 1); // GR_USEROBJECTS
            uint gdiBefore = GetGuiResources(hProc, 0);  // GR_GDIOBJECTS

            for (int i = 0; i < 60; i++)
            {
                using (System.Drawing.Icon ico = Icons.CreateTrayIcon())
                {
                    Assert(ico != null && ico.Width == 32, "Valid 32x32 tray icon");
                }
            }
            GC.Collect();
            GC.WaitForPendingFinalizers();

            uint userAfter = GetGuiResources(hProc, 1);
            uint gdiAfter = GetGuiResources(hProc, 0);
            Assert(userAfter <= userBefore + 4, string.Format("USER handle leak detected: before={0}, after={1}", userBefore, userAfter));
            Assert(gdiAfter <= gdiBefore + 4, string.Format("GDI handle leak detected: before={0}, after={1}", gdiBefore, gdiAfter));
        }

        // ==================== P1-5: Real WAL SQLite DB Read + SQLITE_DONE + UTF-8 Column Bytes ====================
        private static void TestWinSqliteReaderRealWalDb()
        {
            string dir = CreateTempFixtureDir("waldb");
            string dbPath = Path.Combine(dir, "cc-switch.db");
            try
            {
                IntPtr db = IntPtr.Zero;
                // SQLITE_OPEN_READWRITE (2) | SQLITE_OPEN_CREATE (4)
                int rc = sqlite3_open_v2(ToUtf8Z(dbPath), out db, 6, IntPtr.Zero);
                Assert(rc == 0 && db != IntPtr.Zero, "Failed to create test SQLite DB, rc=" + rc);
                try
                {
                    string ddl =
                        "PRAGMA journal_mode=WAL;" +
                        "CREATE TABLE proxy_request_logs (" +
                        "app_type TEXT, model TEXT, input_tokens INTEGER, output_tokens INTEGER, " +
                        "cache_read_tokens INTEGER, cache_creation_tokens INTEGER, total_cost_usd REAL, " +
                        "created_at INTEGER, data_source TEXT);" +
                        "INSERT INTO proxy_request_logs VALUES ('agy','gemini-2.5-pro',100,50,0,0,0.01,1700000100,'agy_session');" +
                        "INSERT INTO proxy_request_logs VALUES ('antigravity','gemini-2.5-pro',100,50,0,0,0.01,1700000101,'antigravity_session');" +
                        "INSERT INTO proxy_request_logs VALUES ('codex','gpt-5',100,50,0,0,0.01,1700000102,'codex_session');" +
                        "INSERT INTO proxy_request_logs VALUES ('claude-code','claude-sonnet-4',2000,400,5000,0,0.0,1700000200,'proxy');" +
                        "INSERT INTO proxy_request_logs VALUES ('workbuddy','claude-opus-4-测试',1000,200,0,0,0.05,1700000300,'workbuddy_session');";
                    IntPtr errPtr;
                    int execRc = sqlite3_exec(db, ToUtf8Z(ddl), IntPtr.Zero, IntPtr.Zero, out errPtr);
                    if (errPtr != IntPtr.Zero) sqlite3_free(errPtr);
                    Assert(execRc == 0, "Failed to seed WAL test DB, rc=" + execRc);
                }
                finally
                {
                    sqlite3_close(db);
                }

                bool ok;
                List<CcSwitchLogRow> rows = WinSqliteReader.ReadCcSwitchExtraLogsFromPath(dbPath, 1700000000L, false, out ok);
                Assert(ok, "WAL DB read must succeed");
                Assert(rows.Count == 2, "Must filter out agy/antigravity/codex and return 2 rows (claude-code + workbuddy), got " + rows.Count);
                Assert(rows[0].AppType == "claude-code" && rows[0].InputTokens == 2000, "Row 0 mismatch");
                Assert(rows[1].AppType == "workbuddy" && rows[1].Model == "claude-opus-4-测试", "UTF-8 sqlite3_column_bytes mismatch: " + rows[1].Model);
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        // ==================== P1-1 & P2-3: PopupWindow Single-Window Alert, No Contradictory Subtitle & Malformed Accent ====================
        private static void TestPopupWindowResilienceAndTabSwitch()
        {
            L10n.SetLanguage("en");
            QuotaSnapshot snap = Program.BuildDemoSnapshot();
            // Trigger single-window critical Codex (10% left, SecondaryWindow == null)
            snap.Codex.PrimaryWindow.RemainingPercent = 10.0;
            snap.Codex.PrimaryWindow.UsedPercent = 90.0;
            snap.Codex.SecondaryWindow = null;
            // Trigger Claude w7.HasEstimate == false with UsedPercent = 0.4% (must not show contradictory est subtitle)
            snap.Claude.UsageStats.Weekly.FinalizeEstimate(0.4);
            // Inject malformed AccentHex to verify SafeParseColor protects UI
            snap.Analytics.Channels[0].AccentHex = "INVALID_HEX";
            snap.Analytics.Families[0].AccentHex = "";

            AppSettings settings = new AppSettings();
            PopupWindow pw = new PopupWindow();
            pw.PreviewMode = true;
            pw.UpdateData(snap, settings, false, false);
            pw.SetActiveTab(1);
            pw.SetStatsGroupByModel(true);
            pw.SetStatsGroupByModel(false);
            pw.SetActiveTab(0);
            Assert(pw.ActiveTab == 0, "Expected tab back on 0");
            pw.Close();
        }

        // ==================== P1-9: FileCache Eviction & Non-Caching of Transient IO Failures ====================
        private static void TestFileCacheEvictionAndNonPoisoning()
        {
            TokenLedgerService.ClearFileCacheForTests();
            string dir = CreateTempFixtureDir("cache_evict");
            try
            {
                string fPath = Path.Combine(dir, "session.jsonl");
                File.WriteAllText(fPath, "{\"timestamp\":\"2026-12-08T10:00:00Z\",\"message\":{\"id\":\"m1\",\"model\":\"claude-sonnet-4\",\"usage\":{\"input_tokens\":100,\"output_tokens\":50}}}\n", new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(fPath, DateTime.UtcNow.AddDays(-40));
                FileInfo fi = new FileInfo(fPath);

                // Hold an exclusive lock (FileShare.None) to induce a transient IOException
                using (FileStream exclusiveLock = new FileStream(fPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    TokenLedgerService.CachedFileData failed = TokenLedgerService.GetOrParseClaudeCodeFile(fi);
                    Assert(failed.Turns.Count == 0, "Locked file should return 0 turns on IO error");
                    Assert(TokenLedgerService.GetFileCacheCount() == 0, "Transient IOException must NOT poison FileCache");
                }

                // After lock releases, re-reading must succeed and populate cache
                TokenLedgerService.CachedFileData okData = TokenLedgerService.GetOrParseClaudeCodeFile(fi);
                Assert(okData.Turns.Count == 1 && okData.Turns[0].Output == 50, "Retry after transient lock must parse 1 turn");
                Assert(TokenLedgerService.GetFileCacheCount() == 1, "Successful read should populate FileCache");

                // Eviction must drop entries older than 30d cutoff
                TokenLedgerService.EvictStaleCacheEntries(DateTime.UtcNow.AddDays(-30), new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                Assert(TokenLedgerService.GetFileCacheCount() == 0, "Stale cache entry (>30d) must be evicted cleanly");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        // ==================== Existing v2.0 Tests (Preserved) ====================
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

        private static void TestPrivacyTitleRedactionAndDiskSanitization()
        {
            L10n.SetLanguage("en");
            string en = TokenLedgerService.FormatRedactedTitle("claude_code", 2);
            Assert(en == "Claude Session #2", "Expected EN redacted title, got " + en);

            L10n.SetLanguage("zh");
            string zh = TokenLedgerService.FormatRedactedTitle("codex", 1);
            Assert(zh == "Codex 会话 #1", "Expected ZH redacted title, got " + zh);

            // Default AppSettings must have PersistConversationTitles == false
            AppSettings def = new AppSettings();
            Assert(!def.PersistConversationTitles, "PersistConversationTitles must default to false");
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
            string tmpDir = CreateTempFixtureDir("burncard");
            string outPng = Path.Combine(tmpDir, "test_burn_card.png");
            try
            {
                QuotaSnapshot demo = Program.BuildDemoSnapshot();
                AssertNear(demo.Analytics.RoiMultiplier, 524.0 / 220.0, 0.001, "Demo ROI must exclude PAYG Claude Code ($60)");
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
                try { Directory.Delete(tmpDir, true); } catch { }
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Console.WriteLine("Running AIQuotaBar Test Suite...");
            RunTest("Subprocess async pipe (>16KB stderr) & real timeout kill (P0-1)", TestSubprocessLargeStderrAndTimeout);
            RunTest("Claude Code streaming dedup keeps LAST/MAX output_tokens (P0-2)", TestClaudeCodeLogParsingAndStreamingDedup);
            RunTest("Antigravity structural JSON rejects forged text & tracks cache_creation (P0-3)", TestAntigravityStructuralParsingRejectsForgedText);
            RunTest("Codex 7d secondary extraction, curTot < prevTotal & model switch (P1-4)", TestCodexDualWindowAndNonMonotonicReset);
            RunTest("CC-Switch granular dedup & variant app_type normalization (P1-5)", TestCcSwitchGranularDedupAndNormalization);
            RunTest("WinSqliteReader real WAL SQLite DB, SQLITE_DONE & UTF-8 bytes (P1-5/P3-2)", TestWinSqliteReaderRealWalDb);
            RunTest("PopupWindow single-window alert, malformed AccentHex & tab switch (P1-1/P2-3)", TestPopupWindowResilienceAndTabSwitch);
            RunTest("FileCache stale eviction & clean state (P1-9)", TestFileCacheEvictionAndNonPoisoning);
            RunTest("PricingConfig migration, gpt-5-pro/o3-pro order, JSON escaping & ROI (P1-6)", TestPricingMigrationPatternOrderAndRoi);
            RunTest("Antigravity ResetAtUnix=0, 15d window, noisy JSON & bottleneck merge (P1-7/P2-5)", TestAntigravityUsageJsonEdgeCases);
            RunTest("Codex rate_limits & FileShare.ReadWrite reverse tail reader (P1-7)", TestCodexRateLimitParsingAndReverseChunkTailReader);
            RunTest("Antigravity Claude/GPT pool classification alignment (P2-2)", TestAntigravityPoolClassification);
            RunTest("SafeParseColor, atomic file replace, AutoStart path & bottleneck tie (P2-3/P2-4/P3-3)", TestUiSafetyAtomicSaveAndBottleneckTie);
            RunTest("CreateTrayIcon zero GDI/USER handle leak over 60 iterations (P1-2)", TestTrayIconHandleNoLeak);
            RunTest("WindowUsageStats estimate & CacheWrite accounting", TestWindowUsageStatsEstimateAndCacheHit);
            RunTest("Auto-detect visible providers & toggles", TestAutoDetectVisibleProviders);
            RunTest("Privacy mode title redaction & PersistConversationTitles default (P2-1)", TestPrivacyTitleRedactionAndDiskSanitization);
            RunTest("Bilingual L10n & TimeFormatter (EN/ZH)", TestBilingualLocalization);
            RunTest("Token & USD formatting boundaries", TestTokenAndUsdFormatting);
            RunTest("BurnCardExporter 1200x630 PNG rendering & clean demo ROI", TestBurnCardExporterRendersValidPng);

            Console.WriteLine(string.Format("Summary: {0} passed, {1} failed", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }
    }
}
