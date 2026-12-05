using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace AIQuotaBar
{
    public class QuotaAppController
    {
        private readonly Application _app;
        private AppSettings _settings;
        private QuotaSnapshot _snapshot;
        private bool _isRefreshing;

        private TaskbarStripWindow _stripWindow;
        private PopupWindow _popupWindow;
        private Forms.NotifyIcon _notifyIcon;
        private Forms.ToolStripMenuItem _miStripToggle;
        private Forms.ToolStripMenuItem _miModeToggle;
        private Forms.ToolStripMenuItem _miAutoStartToggle;
        private DispatcherTimer _refreshTimer;
        private DispatcherTimer _uiTickTimer;

        public QuotaAppController(Application app)
        {
            _app = app;
        }

        public void Start()
        {
            _settings = CacheStore.LoadSettings();
            _snapshot = CacheStore.LoadCache();

            _popupWindow = new PopupWindow();
            _popupWindow.ToggleModeRequested += OnToggleMode;
            _popupWindow.RefreshRequested += delegate { TriggerRefreshAsync(); };
            _popupWindow.ToggleAutoStartRequested += OnToggleAutoStart;
            _popupWindow.ExitRequested += ShutdownApp;

            _stripWindow = new TaskbarStripWindow();
            _stripWindow.StripClicked += TogglePopupFromStrip;
            _stripWindow.RefreshRequested += delegate { TriggerRefreshAsync(); };
            _stripWindow.ToggleModeRequested += OnToggleMode;
            _stripWindow.ResetPositionRequested += OnResetPosition;
            _stripWindow.HideStripRequested += delegate { SetTaskbarStripVisible(false); };
            _stripWindow.ExitRequested += ShutdownApp;
            _stripWindow.PositionChanged += OnStripPositionChanged;

            SetupTrayIcon();
            SyncAllViews();

            if (_settings.ShowTaskbarStrip)
            {
                _stripWindow.Show();
                _stripWindow.Reposition();
            }

            _refreshTimer = new DispatcherTimer();
            _refreshTimer.Interval = TimeSpan.FromSeconds(_settings.RefreshIntervalSeconds);
            _refreshTimer.Tick += delegate { TriggerRefreshAsync(); };
            _refreshTimer.Start();

            _uiTickTimer = new DispatcherTimer();
            _uiTickTimer.Interval = TimeSpan.FromSeconds(30);
            _uiTickTimer.Tick += delegate { SyncAllViews(); };
            _uiTickTimer.Start();

            TriggerRefreshAsync();
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            // light/dark or accent change -> re-theme
            _app.Dispatcher.BeginInvoke(new Action(SyncAllViews));
        }

        private void SetupTrayIcon()
        {
            _notifyIcon = new Forms.NotifyIcon();
            _notifyIcon.Icon = Icons.CreateTrayIcon();
            _notifyIcon.Text = "AIQuotaBar - Codex / Antigravity / Claude";
            _notifyIcon.Visible = true;

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();

            Forms.ToolStripMenuItem miOpen = new Forms.ToolStripMenuItem("显示额度面板");
            miOpen.Click += delegate { ShowPopupNearTray(); };

            Forms.ToolStripMenuItem miRefresh = new Forms.ToolStripMenuItem("立即刷新");
            miRefresh.Click += delegate { TriggerRefreshAsync(); };

            _miModeToggle = new Forms.ToolStripMenuItem("显示: 剩余");
            _miModeToggle.Click += delegate { OnToggleMode(); };

            _miStripToggle = new Forms.ToolStripMenuItem("显示任务栏常驻条");
            _miStripToggle.Checked = _settings.ShowTaskbarStrip;
            _miStripToggle.Click += delegate { SetTaskbarStripVisible(!_settings.ShowTaskbarStrip); };

            _miAutoStartToggle = new Forms.ToolStripMenuItem("开机自启");
            _miAutoStartToggle.Checked = AutoStartHelper.IsEnabled();
            _miAutoStartToggle.Click += delegate { OnToggleAutoStart(); };

            Forms.ToolStripMenuItem miExit = new Forms.ToolStripMenuItem("退出");
            miExit.Click += delegate { ShutdownApp(); };

            menu.Items.Add(miOpen);
            menu.Items.Add(miRefresh);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_miModeToggle);
            menu.Items.Add(_miStripToggle);
            menu.Items.Add(_miAutoStartToggle);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(miExit);

            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.MouseClick += delegate(object s, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left)
                {
                    TogglePopupFromStrip();
                }
            };
        }

        private void TogglePopupFromStrip()
        {
            if (_popupWindow.IsVisible)
            {
                _popupWindow.Hide();
                return;
            }
            if (_popupWindow.RecentlyHidden())
            {
                return;
            }
            SyncAllViews();
            if (_settings.ShowTaskbarStrip && _stripWindow.IsVisible)
            {
                _popupWindow.ShowAboveAnchor(_stripWindow.GetAnchorRectDip());
            }
            else
            {
                ShowPopupNearTray();
            }
        }

        private void ShowPopupNearTray()
        {
            SyncAllViews();
            Rect anchor = (_settings.ShowTaskbarStrip && _stripWindow.IsVisible)
                ? _stripWindow.GetAnchorRectDip()
                : Win32Helper.GetTaskbarDockRect(_popupWindow, 356, 48, _settings.CustomLeftDip);
            _popupWindow.ShowAboveAnchor(anchor);
        }

        private void OnStripPositionChanged(double newLeftDip)
        {
            _settings.CustomLeftDip = newLeftDip;
            CacheStore.SaveSettings(_settings);
        }

        private void OnResetPosition()
        {
            _settings.CustomLeftDip = -1.0;
            CacheStore.SaveSettings(_settings);
            _stripWindow.UpdateData(_snapshot, _settings);
            _stripWindow.Reposition();
        }

        private void SetTaskbarStripVisible(bool visible)
        {
            _settings.ShowTaskbarStrip = visible;
            CacheStore.SaveSettings(_settings);
            if (_miStripToggle != null) _miStripToggle.Checked = visible;

            if (visible)
            {
                _stripWindow.Show();
                _stripWindow.Reposition();
            }
            else
            {
                _stripWindow.Hide();
            }
        }

        private void OnToggleMode()
        {
            _settings.ShowRemaining = !_settings.ShowRemaining;
            CacheStore.SaveSettings(_settings);
            SyncAllViews();
        }

        private void OnToggleAutoStart()
        {
            bool next = !AutoStartHelper.IsEnabled();
            string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
            AutoStartHelper.SetEnabled(next, exePath);
            SyncAllViews();
        }

        private void SyncAllViews()
        {
            bool autoStart = AutoStartHelper.IsEnabled();
            _popupWindow.UpdateData(_snapshot, _settings, _isRefreshing, autoStart);
            _stripWindow.UpdateData(_snapshot, _settings);

            if (_miModeToggle != null)
            {
                _miModeToggle.Text = _settings.ShowRemaining ? "当前显示: 剩余（点击切已用）" : "当前显示: 已用（点击切剩余）";
            }
            if (_miAutoStartToggle != null)
            {
                _miAutoStartToggle.Checked = autoStart;
            }
            if (_miStripToggle != null)
            {
                _miStripToggle.Checked = _settings.ShowTaskbarStrip;
            }
            if (_notifyIcon != null)
            {
                string tip = BuildTrayTooltip();
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                _notifyIcon.Text = tip;
            }
        }

        private string BuildTrayTooltip()
        {
            return string.Format("Codex {0} | AGY {1} | Claude {2}",
                NeckText(_snapshot.Codex), NeckText(_snapshot.Antigravity), NeckText(_snapshot.Claude));
        }

        // bottleneck value, e.g. "13%周"
        private string NeckText(ProviderQuota p)
        {
            QuotaWindow neck = p.HasData ? p.GetBottleneck() : null;
            if (neck == null) return "--";
            string v = string.Format("{0:0}%", Math.Round(neck.GetDisplayPercent(_settings.ShowRemaining)));
            return p.SecondaryWindow != null ? v + neck.ShortLabel : v;
        }

        private void TriggerRefreshAsync()
        {
            if (_isRefreshing) return;
            _isRefreshing = true;
            SyncAllViews();

            QuotaSnapshot baseSnap = _snapshot;
            string agyPath = _settings.AgyPath;
            string codexHome = _settings.CodexHome;
            string claudeDir = _settings.ClaudeConfigDir;

            ThreadPool.QueueUserWorkItem(delegate
            {
                QuotaSnapshot fresh = RefreshAll(baseSnap, agyPath, codexHome, claudeDir);
                _app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _snapshot = fresh;
                    _isRefreshing = false;
                    CacheStore.SaveCache(_snapshot);
                    SyncAllViews();
                }));
            });
        }

        public static QuotaSnapshot RefreshAll(QuotaSnapshot previous, string agyPath, string codexHome, string claudeDir)
        {
            QuotaSnapshot next = new QuotaSnapshot();
            next.Codex = CodexProvider.Fetch(previous != null ? previous.Codex : null, codexHome);

            ProviderQuota gem;
            ProviderQuota claude;
            AntigravityProvider.FetchBoth(
                agyPath,
                previous != null ? previous.Antigravity : null,
                previous != null ? previous.Claude : null,
                out gem,
                out claude);

            next.Antigravity = gem;
            next.Claude = claude;
            next.LastUpdatedUnix = TimeFormatter.NowUnix();
            TokenLedgerService.EnrichSnapshot(next, codexHome, claudeDir);
            return next;
        }

        private void ShutdownApp()
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            if (_stripWindow != null) _stripWindow.Shutdown();
            if (_refreshTimer != null) _refreshTimer.Stop();
            if (_uiTickTimer != null) _uiTickTimer.Stop();
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            _app.Shutdown();
        }
    }

    public static class Program
    {
        private static Mutex _singleInstanceMutex;

        private static void Trace(string dir, string msg)
        {
            try { File.AppendAllText(Path.Combine(dir, "preview_trace.txt"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n"); } catch { }
        }

        // Renders the popup and taskbar strip offscreen to PNG for visual checking or README showcase.
        private static int RenderPreview(string dir, bool useDemoData)
        {
            Directory.CreateDirectory(dir);
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            AppSettings s = useDemoData ? new AppSettings() : CacheStore.LoadSettings();
            QuotaSnapshot snap = useDemoData ? BuildDemoSnapshot() : CacheStore.LoadCache();
            if (!useDemoData && !snap.Codex.HasData && !snap.Antigravity.HasData)
            {
                snap = QuotaAppController.RefreshAll(snap, s.AgyPath, s.CodexHome, s.ClaudeConfigDir);
            }

            PopupWindow pw = new PopupWindow();
            pw.PreviewMode = true;
            pw.UpdateData(snap, s, false, useDemoData ? true : AutoStartHelper.IsEnabled());
            pw.Left = -10000;
            pw.Top = -10000;
            pw.Show();
            pw.UpdateLayout();
            Color popupBg = useDemoData ? Color.FromArgb(0, 0, 0, 0) : ThemePalette.ForApps().SolidBackground;
            SaveElementPng((FrameworkElement)pw.Content, popupBg, Path.Combine(dir, "popup.png"));
            pw.SetActiveTab(1);
            pw.UpdateLayout();
            SaveElementPng((FrameworkElement)pw.Content, popupBg, Path.Combine(dir, "popup_stats.png"));
            if (useDemoData)
            {
                pw.SetStatsGroupByModel(true);
                pw.UpdateLayout();
                SaveElementPng((FrameworkElement)pw.Content, popupBg, Path.Combine(dir, "popup_models.png"));
            }
            pw.Close();

            ThemePalette tp = ThemePalette.ForTaskbar();
            Color tbBg = tp.IsLight ? Color.FromRgb(236, 239, 245) : Color.FromRgb(28, 28, 28);
            TaskbarStripWindow sw = new TaskbarStripWindow();
            sw.PreviewMode = true;
            sw.Left = -10000;
            sw.Top = -10000;
            sw.Show();
            sw.UpdateData(snap, s);
            sw.UpdateLayout();
            SaveElementPng((FrameworkElement)sw.Content, tbBg, Path.Combine(dir, "strip.png"));
            sw.SetHoverPreview(1);
            sw.UpdateLayout();
            SaveElementPng((FrameworkElement)sw.Content, tbBg, Path.Combine(dir, "strip_hover.png"));
            sw.Shutdown();
            sw.Close();

            Console.WriteLine("Preview written to " + dir);
            return 0;
        }

        private static QuotaSnapshot BuildDemoSnapshot()
        {
            long now = TimeFormatter.NowUnix();
            QuotaSnapshot snap = new QuotaSnapshot();
            snap.LastUpdatedUnix = now;

            snap.Codex.PoolTag = "Pro";
            snap.Codex.HasData = true;
            snap.Codex.IsCached = false;
            snap.Codex.FetchedAtUnix = now;
            snap.Codex.PrimaryWindow = new QuotaWindow
            {
                Label = "7 天",
                ShortLabel = "周",
                WindowMinutes = 10080,
                RemainingPercent = 72.0,
                UsedPercent = 28.0,
                ResetAtUnix = now + 4 * 86400 + 18 * 3600,
                HasResetTime = true
            };
            snap.Codex.UsageStats = MakeDemoStats(
                14200000L, 128500000L, 1650000L, 92.4, 28.0,
                0L, 0L, 0L, 0.0, 0.0, false);

            snap.Antigravity.PoolTag = "Gemini 池";
            snap.Antigravity.HasData = true;
            snap.Antigravity.IsCached = false;
            snap.Antigravity.FetchedAtUnix = now;
            snap.Antigravity.PrimaryWindow = new QuotaWindow
            {
                Label = "5 小时",
                ShortLabel = "5h",
                WindowMinutes = 300,
                RemainingPercent = 86.4,
                UsedPercent = 13.6,
                ResetAtUnix = now + 2 * 3600 + 35 * 60,
                HasResetTime = true
            };
            snap.Antigravity.SecondaryWindow = new QuotaWindow
            {
                Label = "7 天",
                ShortLabel = "周",
                WindowMinutes = 10080,
                RemainingPercent = 68.5,
                UsedPercent = 31.5,
                ResetAtUnix = now + 3 * 86400 + 14 * 3600,
                HasResetTime = true
            };
            snap.Antigravity.UsageStats = MakeDemoStats(
                48200000L, 462000000L, 3850000L, 128.6, 31.5,
                6100000L, 58400000L, 480000L, 15.8, 13.6, true);

            snap.Claude.PoolTag = "反重力池";
            snap.Claude.HasData = true;
            snap.Claude.IsCached = false;
            snap.Claude.FetchedAtUnix = now;
            snap.Claude.PrimaryWindow = new QuotaWindow
            {
                Label = "5 小时",
                ShortLabel = "5h",
                WindowMinutes = 300,
                RemainingPercent = 74.2,
                UsedPercent = 25.8,
                ResetAtUnix = now + 1 * 3600 + 48 * 60,
                HasResetTime = true
            };
            snap.Claude.SecondaryWindow = new QuotaWindow
            {
                Label = "7 天",
                ShortLabel = "周",
                WindowMinutes = 10080,
                RemainingPercent = 6.8,
                UsedPercent = 93.2,
                ResetAtUnix = now + 2 * 86400 + 19 * 3600,
                HasResetTime = true
            };
            snap.Claude.UsageStats = MakeDemoStats(
                4200000L, 38600000L, 620000L, 55.8, 93.2,
                920000L, 8400000L, 135000L, 12.2, 25.8, true);

            GlobalAnalytics ga = new GlobalAnalytics();
            ga.Rolling30dTokens = 1680000000L;
            ga.Rolling30dCostUsd = 584.0;
            ga.MonthlyPlanTotalUsd = 220.0;
            ga.RoiMultiplier = 584.0 / 220.0;
            double[] demoDaily = new double[] { 42.5, 68.0, 31.2, 86.4, 54.8, 92.1, 48.6 };
            long[] demoToks = new long[] { 140000000L, 210000000L, 98000000L, 285000000L, 175000000L, 310000000L, 162000000L };
            DateTime d0 = DateTime.Now.Date.AddDays(-6);
            for (int i = 0; i < 7; i++)
            {
                ga.Daily7d.Add(new DailySpendPoint
                {
                    DateLabel = d0.AddDays(i).ToString("MM/dd", System.Globalization.CultureInfo.InvariantCulture),
                    CostUsd = demoDaily[i],
                    TotalTokens = demoToks[i]
                });
            }
            ga.TopBurners7d.Add(new SessionBurner
            {
                ProviderId = "antigravity",
                Title = "科研绘图与自动实验重构",
                TotalTokens = 214500000L,
                EquivalentCostUsd = 58.4,
                MaxContextTokens = 168000L,
                HasContextBloat = true,
                TurnCount = 412
            });
            ga.TopBurners7d.Add(new SessionBurner
            {
                ProviderId = "codex",
                Title = "前端工程化与单测补全",
                TotalTokens = 112000000L,
                EquivalentCostUsd = 41.2,
                MaxContextTokens = 94000L,
                HasContextBloat = false,
                TurnCount = 138
            });
            ga.TopBurners7d.Add(new SessionBurner
            {
                ProviderId = "claude",
                Title = "系统架构深度评审与调试",
                TotalTokens = 28600000L,
                EquivalentCostUsd = 34.6,
                MaxContextTokens = 142000L,
                HasContextBloat = true,
                TurnCount = 52
            });
            ChannelBreakdown dGem = new ChannelBreakdown
            {
                Id = "antigravity", DisplayName = "Antigravity", Subtitle = "Gemini 池", AccentHex = "#7C3AED",
                Tokens30d = 1040000000L, CostUsd30d = 268.0, Tokens7d = 514100000L, CostUsd7d = 129.0
            };
            ChannelBreakdown dCodex = new ChannelBreakdown
            {
                Id = "codex", DisplayName = "Codex", Subtitle = "OpenAI 订阅", AccentHex = "#10A37F",
                Tokens30d = 460000000L, CostUsd30d = 164.0, Tokens7d = 144400000L, CostUsd7d = 92.4
            };
            ChannelBreakdown dClAgy = new ChannelBreakdown
            {
                Id = "claude", DisplayName = "Claude (反重力)", Subtitle = "反重力池", AccentHex = "#D97757",
                Tokens30d = 112000000L, CostUsd30d = 92.0, Tokens7d = 43420000L, CostUsd7d = 55.8
            };
            ChannelBreakdown dClCode = new ChannelBreakdown
            {
                Id = "claude_code", DisplayName = "Claude Code", Subtitle = "自接 / API", AccentHex = "#EA580C",
                Tokens30d = 68000000L, CostUsd30d = 60.0, Tokens7d = 21800000L, CostUsd7d = 28.4,
                Uncached7d = 1400000L, CacheRead7d = 18900000L, CacheWrite7d = 1150000L, Output7d = 350000L, TurnCount30d = 186
            };
            ga.Channels.Add(dGem);
            ga.Channels.Add(dCodex);
            ga.Channels.Add(dClAgy);
            ga.Channels.Add(dClCode);
            ga.ClaudeCodeChannel = dClCode;

            ga.Families.Add(new ModelFamilySummary
            {
                FamilyId = "gemini", DisplayName = "Gemini 家族", SourcesLabel = "反重力", IconId = "antigravity", AccentHex = "#7C3AED",
                Tokens7d = 514100000L, CostUsd7d = 129.0, Tokens30d = 1040000000L, CostUsd30d = 268.0,
                Uncached7d = 48200000L, CacheRead7d = 462000000L, Output7d = 3850000L
            });
            ga.Families.Add(new ModelFamilySummary
            {
                FamilyId = "gpt", DisplayName = "GPT / Codex 家族", SourcesLabel = "Codex", IconId = "codex", AccentHex = "#10A37F",
                Tokens7d = 144400000L, CostUsd7d = 92.4, Tokens30d = 460000000L, CostUsd30d = 164.0,
                Uncached7d = 14200000L, CacheRead7d = 128500000L, Output7d = 1650000L
            });
            ga.Families.Add(new ModelFamilySummary
            {
                FamilyId = "claude", DisplayName = "Claude 家族", SourcesLabel = "反重力池 + Claude Code", IconId = "claude", AccentHex = "#D97757",
                Tokens7d = 65220000L, CostUsd7d = 84.2, Tokens30d = 180000000L, CostUsd30d = 152.0,
                Uncached7d = 6750000L, CacheRead7d = 57500000L, Output7d = 970000L
            });
            snap.Analytics = ga;

            return snap;
        }

        private static ProviderUsageStats MakeDemoStats(
            long w7In, long w7Ca, long w7Out, double w7Cost, double w7Used,
            long w5In, long w5Ca, long w5Out, double w5Cost, double w5Used,
            bool has5h)
        {
            ProviderUsageStats st = new ProviderUsageStats();
            st.Weekly = new WindowUsageStats
            {
                UncachedInputTokens = w7In,
                CacheReadTokens = w7Ca,
                OutputTokens = w7Out,
                EquivalentCostUsd = w7Cost
            };
            st.Weekly.FinalizeEstimate(w7Used);
            if (has5h)
            {
                st.FiveHour = new WindowUsageStats
                {
                    UncachedInputTokens = w5In,
                    CacheReadTokens = w5Ca,
                    OutputTokens = w5Out,
                    EquivalentCostUsd = w5Cost
                };
                st.FiveHour.FinalizeEstimate(w5Used);
            }
            st.HasAny = true;
            return st;
        }

        private static void SaveElementPng(FrameworkElement el, Color background, string path)
        {
            double w = Math.Max(1.0, el.ActualWidth);
            double h = Math.Max(1.0, el.ActualHeight);
            const double scale = 2.0;
            RenderTargetBitmap rtb = new RenderTargetBitmap((int)Math.Ceiling(w * scale), (int)Math.Ceiling(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                if (background.A > 0)
                {
                    dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, w, h));
                }
                dc.DrawRectangle(new VisualBrush(el), null, new Rect(0, 0, w, h));
            }
            rtb.Render(dv);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(path))
            {
                enc.Save(fs);
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0] == "--dump-data")
            {
                AppSettings settings = CacheStore.LoadSettings();
                QuotaSnapshot prev = CacheStore.LoadCache();
                QuotaSnapshot snap = QuotaAppController.RefreshAll(prev, settings.AgyPath, settings.CodexHome, settings.ClaudeConfigDir);
                CacheStore.SaveCache(snap);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(snap);
                string dumpPath = Path.Combine(CacheStore.DataDir, "last_dump.json");
                File.WriteAllText(dumpPath, json, new UTF8Encoding(false));
                Console.WriteLine(json);
                return 0;
            }

            if (args != null && args.Length > 0 && (args[0] == "--render-preview" || args[0] == "--render-demo"))
            {
                bool demo = args[0] == "--render-demo";
                string dir = args.Length > 1 ? args[1] : Path.Combine(CacheStore.BaseDir, "docs", "assets");
                try
                {
                    return RenderPreview(dir, demo);
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "preview_error.txt"), ex.ToString(), new UTF8Encoding(false));
                    return 2;
                }
            }

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, @"Local\AIQuotaBar_SingleInstance", out createdNew);
            if (!createdNew)
            {
                return 0;
            }

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                QuotaAppController controller = new QuotaAppController(app);
                controller.Start();
                return app.Run();
            }
            finally
            {
                if (_singleInstanceMutex != null)
                {
                    try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                    _singleInstanceMutex.Dispose();
                }
            }
        }
    }
}
