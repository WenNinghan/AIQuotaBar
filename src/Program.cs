using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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
        private System.Drawing.Icon _trayIcon;
        private Forms.ContextMenuStrip _trayMenu;
        private Forms.ToolStripMenuItem _miOpen;
        private Forms.ToolStripMenuItem _miRefresh;
        private Forms.ToolStripMenuItem _miModeToggle;
        private Forms.ToolStripMenuItem _miStripToggle;
        private Forms.ToolStripMenuItem _miExportCard;
        private Forms.ToolStripMenuItem _miLangToggle;
        private Forms.ToolStripMenuItem _miPrivacyToggle;
        private Forms.ToolStripMenuItem _miAutoStartToggle;
        private Forms.ToolStripMenuItem _miExit;
        private DispatcherTimer _refreshTimer;
        private DispatcherTimer _uiTickTimer;

        public QuotaAppController(Application app)
        {
            _app = app;
        }

        public void Start()
        {
            _settings = CacheStore.LoadSettings();
            L10n.SetLanguage(_settings.Language);
            _snapshot = CacheStore.LoadCache();

            _popupWindow = new PopupWindow();
            _popupWindow.ToggleModeRequested += OnToggleMode;
            _popupWindow.RefreshRequested += delegate { TriggerRefreshAsync(); };
            _popupWindow.ToggleAutoStartRequested += OnToggleAutoStart;
            _popupWindow.ToggleLanguageRequested += OnToggleLanguage;
            _popupWindow.ExportCardRequested += OnExportBurnCard;
            _popupWindow.ExitRequested += ShutdownApp;

            _stripWindow = new TaskbarStripWindow();
            _stripWindow.StripClicked += TogglePopupFromStrip;
            _stripWindow.RefreshRequested += delegate { TriggerRefreshAsync(); };
            _stripWindow.ToggleModeRequested += OnToggleMode;
            _stripWindow.ToggleLanguageRequested += OnToggleLanguage;
            _stripWindow.ExportCardRequested += OnExportBurnCard;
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
            _uiTickTimer.Tick += delegate { SyncPeriodicTick(); };
            _uiTickTimer.Start();

            TriggerRefreshAsync();
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            _app.Dispatcher.BeginInvoke(new Action(SyncAllViews));
        }

        private void SetupTrayIcon()
        {
            _notifyIcon = new Forms.NotifyIcon();
            _trayIcon = Icons.CreateTrayIcon();
            _notifyIcon.Icon = _trayIcon;
            _notifyIcon.Text = "AIQuotaBar";
            _notifyIcon.Visible = true;

            _trayMenu = new Forms.ContextMenuStrip();
            Forms.ContextMenuStrip menu = _trayMenu;

            _miOpen = new Forms.ToolStripMenuItem();
            _miOpen.Click += delegate { ShowPopupNearTray(); };

            _miRefresh = new Forms.ToolStripMenuItem();
            _miRefresh.Click += delegate { TriggerRefreshAsync(); };

            _miExportCard = new Forms.ToolStripMenuItem();
            _miExportCard.Click += delegate { OnExportBurnCard(); };

            _miModeToggle = new Forms.ToolStripMenuItem();
            _miModeToggle.Click += delegate { OnToggleMode(); };

            _miStripToggle = new Forms.ToolStripMenuItem();
            _miStripToggle.Checked = _settings.ShowTaskbarStrip;
            _miStripToggle.Click += delegate { SetTaskbarStripVisible(!_settings.ShowTaskbarStrip); };

            _miLangToggle = new Forms.ToolStripMenuItem();
            _miLangToggle.Click += delegate { OnToggleLanguage(); };

            _miPrivacyToggle = new Forms.ToolStripMenuItem();
            _miPrivacyToggle.Checked = _settings.PrivacyMode;
            _miPrivacyToggle.Click += delegate { OnTogglePrivacy(); };

            _miAutoStartToggle = new Forms.ToolStripMenuItem();
            _miAutoStartToggle.Checked = AutoStartHelper.IsEnabled(GetCurrentExePath());
            _miAutoStartToggle.Click += delegate { OnToggleAutoStart(); };

            _miExit = new Forms.ToolStripMenuItem();
            _miExit.Click += delegate { ShutdownApp(); };

            menu.Items.Add(_miOpen);
            menu.Items.Add(_miRefresh);
            menu.Items.Add(_miExportCard);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_miModeToggle);
            menu.Items.Add(_miStripToggle);
            menu.Items.Add(_miLangToggle);
            menu.Items.Add(_miPrivacyToggle);
            menu.Items.Add(_miAutoStartToggle);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_miExit);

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
            SyncPopupNow();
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
            SyncPopupNow();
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
            _stripWindow.ProbeGapAsync();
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

        private void OnToggleLanguage()
        {
            string nextLang = L10n.IsZh ? "en" : "zh";
            _settings.Language = nextLang;
            L10n.SetLanguage(nextLang);
            CacheStore.SaveSettings(_settings);
            SyncAllViews();
            TriggerRefreshAsync();
        }

        private void OnTogglePrivacy()
        {
            _settings.PrivacyMode = !_settings.PrivacyMode;
            CacheStore.SaveSettings(_settings);
            SyncAllViews();
            TriggerRefreshAsync();
        }

        private void OnExportBurnCard()
        {
            try
            {
                string exportsDir = Path.Combine(CacheStore.DataDir, "exports");
                Directory.CreateDirectory(exportsDir);
                string defaultName = "AIQuotaBar-BurnCard-" + DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".png";

                SaveFileDialog dlg = new SaveFileDialog();
                dlg.Title = L10n.T("Export 30-Day AI Burn & ROI Card", "导出近 30 天 AI 算力回本战报卡");
                dlg.Filter = "PNG Image (*.png)|*.png";
                dlg.InitialDirectory = exportsDir;
                dlg.FileName = defaultName;
                if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.FileName))
                {
                    bool dark = !Win32Helper.IsAppsLightTheme() || true; // dark obsidian social card by default
                    string saved = BurnCardExporter.ExportBurnCard(_snapshot, dlg.FileName, dark);
                    try
                    {
                        using (Process p = Process.Start("explorer.exe", "/select,\"" + saved + "\""))
                        {
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        private static string GetCurrentExePath()
        {
            try { return System.Reflection.Assembly.GetExecutingAssembly().Location; }
            catch { return ""; }
        }

        private void OnToggleAutoStart()
        {
            string exePath = GetCurrentExePath();
            bool next = !AutoStartHelper.IsEnabled(exePath);
            AutoStartHelper.SetEnabled(next, exePath);
            SyncAllViews();
        }

        // Periodic 30-second countdown refresh: skip rebuilding hidden PopupWindow (and avoid
        // disturbing scrolling/tooltips on the visible Stats tab when data hasn't changed).
        private void SyncPeriodicTick()
        {
            bool autoStart = AutoStartHelper.IsEnabled(GetCurrentExePath());
            if (_popupWindow != null && _popupWindow.IsVisible && _popupWindow.ActiveTab == 0)
            {
                _popupWindow.UpdateData(_snapshot, _settings, _isRefreshing, autoStart);
            }
            if (_stripWindow != null)
            {
                _stripWindow.UpdateData(_snapshot, _settings);
            }
            UpdateTrayMenuAndTooltip(autoStart);
        }

        private void SyncAllViews()
        {
            bool autoStart = AutoStartHelper.IsEnabled(GetCurrentExePath());
            if (_popupWindow != null && _popupWindow.IsVisible)
            {
                _popupWindow.UpdateData(_snapshot, _settings, _isRefreshing, autoStart);
            }
            if (_stripWindow != null)
            {
                _stripWindow.UpdateData(_snapshot, _settings);
            }
            UpdateTrayMenuAndTooltip(autoStart);
        }

        private void SyncPopupNow()
        {
            if (_popupWindow != null)
            {
                _popupWindow.UpdateData(_snapshot, _settings, _isRefreshing, AutoStartHelper.IsEnabled(GetCurrentExePath()));
            }
        }

        private void UpdateTrayMenuAndTooltip(bool autoStart)
        {

            if (_miOpen != null) _miOpen.Text = L10n.T("Open Dashboard", "显示额度面板");
            if (_miRefresh != null) _miRefresh.Text = L10n.T("Refresh Now", "立即刷新");
            if (_miExportCard != null) _miExportCard.Text = L10n.T("Export 30-Day Burn Card (PNG)…", "导出 30 天战报卡 (PNG)…");
            if (_miModeToggle != null)
            {
                _miModeToggle.Text = _settings.ShowRemaining
                    ? L10n.T("Display: Remaining (click for Used)", "当前显示: 剩余（点击切已用）")
                    : L10n.T("Display: Used (click for Remaining)", "当前显示: 已用（点击切剩余）");
            }
            if (_miStripToggle != null)
            {
                _miStripToggle.Text = L10n.T("Show Taskbar Strip", "显示任务栏常驻条");
                _miStripToggle.Checked = _settings.ShowTaskbarStrip;
            }
            if (_miLangToggle != null)
            {
                _miLangToggle.Text = L10n.IsZh ? "Language: 中文 → English" : "Language: English → 中文";
            }
            if (_miPrivacyToggle != null)
            {
                _miPrivacyToggle.Text = L10n.T("Privacy Mode (Redact Titles)", "隐私模式（隐藏会话标题）");
                _miPrivacyToggle.Checked = _settings.PrivacyMode;
            }
            if (_miAutoStartToggle != null)
            {
                _miAutoStartToggle.Text = L10n.T("Launch at Startup", "开机自启");
                _miAutoStartToggle.Checked = autoStart;
            }
            if (_miExit != null) _miExit.Text = L10n.T("Exit", "退出");

            if (_notifyIcon != null)
            {
                string tip = BuildTrayTooltip();
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                _notifyIcon.Text = tip;
            }
        }

        private string BuildTrayTooltip()
        {
            List<ProviderQuota> visible = _snapshot.GetVisibleProviders(_settings);
            if (visible.Count == 0) return "AIQuotaBar";
            List<string> parts = new List<string>();
            for (int i = 0; i < visible.Count; i++)
            {
                ProviderQuota p = visible[i];
                if (p.IsTelemetryOnly)
                {
                    double cost7 = (p.UsageStats != null && p.UsageStats.Weekly != null) ? p.UsageStats.Weekly.EquivalentCostUsd : 0.0;
                    parts.Add("CC " + TokenFormatter.FormatUsd(cost7));
                }
                else
                {
                    string lbl = p.Id == "antigravity" ? "AGY" : p.DisplayName;
                    parts.Add(lbl + " " + NeckText(p));
                }
            }
            return string.Join(" | ", parts.ToArray());
        }

        private string NeckText(ProviderQuota p)
        {
            QuotaWindow neck = p.HasData ? p.GetBottleneck() : null;
            if (neck == null) return "--";
            string v = string.Format(CultureInfo.InvariantCulture, "{0:0}%", Math.Round(neck.GetDisplayPercent(_settings.ShowRemaining)));
            return p.SecondaryWindow != null ? v + neck.GetLocalizedShortLabel() : v;
        }

        private void TriggerRefreshAsync()
        {
            if (_isRefreshing) return;
            _isRefreshing = true;
            SyncAllViews();

            QuotaSnapshot baseSnap = _snapshot;
            AppSettings s = _settings;

            ThreadPool.QueueUserWorkItem(delegate
            {
                QuotaSnapshot fresh = null;
                try
                {
                    fresh = RefreshAll(baseSnap, s, s.PrivacyMode);
                }
                catch
                {
                    fresh = null;
                }
                finally
                {
                    try
                    {
                        _app.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            try
                            {
                                if (fresh != null)
                                {
                                    _snapshot = fresh;
                                    bool persistTitles = _settings != null && _settings.PersistConversationTitles && !_settings.PrivacyMode;
                                    CacheStore.SaveCache(_snapshot, persistTitles);
                                }
                            }
                            catch
                            {
                            }
                            finally
                            {
                                _isRefreshing = false;
                                SyncAllViews();
                            }
                        }));
                    }
                    catch
                    {
                        _isRefreshing = false;
                    }
                }
            });
        }

        public static QuotaSnapshot RefreshAll(QuotaSnapshot previous, AppSettings settings, bool redactTitles)
        {
            if (settings == null) settings = new AppSettings();
            QuotaSnapshot next = new QuotaSnapshot();

            if (settings.EnableCodex)
            {
                next.Codex = CodexProvider.Fetch(previous != null ? previous.Codex : null, settings.CodexHome);
            }
            else
            {
                next.Codex.IsDetected = false;
            }

            if (settings.EnableAntigravity)
            {
                ProviderQuota gem;
                ProviderQuota claude;
                AntigravityProvider.FetchBoth(
                    settings.AgyPath,
                    previous != null ? previous.Antigravity : null,
                    previous != null ? previous.Claude : null,
                    out gem,
                    out claude);
                next.Antigravity = gem;
                next.Claude = claude;
            }
            else
            {
                next.Antigravity.IsDetected = false;
                next.Claude.IsDetected = false;
            }

            if (settings.EnableClaudeCode)
            {
                next.ClaudeCode = ClaudeCodeProvider.CreateDetectedShell(settings.ClaudeConfigDir);
            }
            else
            {
                next.ClaudeCode.IsDetected = false;
            }

            next.LastUpdatedUnix = TimeFormatter.NowUnix();
            TokenLedgerService.EnrichSnapshot(
                next,
                settings.CodexHome,
                settings.ClaudeConfigDir,
                settings.EnableCodex,
                settings.EnableAntigravity,
                settings.EnableClaudeCode,
                settings.EnableCcSwitch,
                redactTitles);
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
                _notifyIcon.Icon = null;
                _notifyIcon.ContextMenuStrip = null;
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }
            if (_trayIcon != null)
            {
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }
            _app.Shutdown();
        }
    }

    public static class Program
    {
        public static bool DebugMode = false;
        private static Mutex _singleInstanceMutex;

        private static string GetArgValue(string[] args, string flag, string defaultValue)
        {
            if (args == null) return defaultValue;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return defaultValue;
        }

        private static bool HasArg(string[] args, string flag)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // Renders popup, taskbar strip, and Burn Card offscreen to PNG for README & CI verification.
        private static int RenderPreview(string dir, bool useDemoData, string langOverride)
        {
            if (!string.IsNullOrEmpty(langOverride))
            {
                L10n.SetLanguage(langOverride);
            }
            Directory.CreateDirectory(dir);
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            AppSettings s = useDemoData ? new AppSettings() : CacheStore.LoadSettings();
            if (!string.IsNullOrEmpty(langOverride)) s.Language = langOverride;
            QuotaSnapshot snap = useDemoData ? BuildDemoSnapshot() : CacheStore.LoadCache();
            if (!useDemoData && !snap.Codex.HasData && !snap.Antigravity.HasData && !snap.ClaudeCode.HasData)
            {
                snap = QuotaAppController.RefreshAll(snap, s, true);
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

            // Also render crisp 1200x630 Burn Card sample and 1600x900 live Hero Showcase
            BurnCardExporter.ExportBurnCard(snap, Path.Combine(dir, "burn_card.png"), true);
            if (useDemoData)
            {
                BurnCardExporter.ExportHeroBanner(dir, Path.Combine(dir, "hero.png"));
            }

            Console.WriteLine("Preview written to " + dir);
            return 0;
        }

        internal static QuotaSnapshot BuildDemoSnapshot()
        {
            long now = TimeFormatter.NowUnix();
            QuotaSnapshot snap = new QuotaSnapshot();
            snap.LastUpdatedUnix = now;

            snap.Codex.PoolTag = "Pro";
            snap.Codex.HasData = true;
            snap.Codex.IsDetected = true;
            snap.Codex.IsCached = false;
            snap.Codex.FetchedAtUnix = now;
            snap.Codex.PrimaryWindow = new QuotaWindow
            {
                Label = L10n.WindowLabel(10080),
                ShortLabel = L10n.WindowShort(10080),
                WindowMinutes = 10080,
                RemainingPercent = 72.0,
                UsedPercent = 28.0,
                ResetAtUnix = now + 4 * 86400 + 18 * 3600,
                HasResetTime = true
            };
            snap.Codex.UsageStats = MakeDemoStats(
                14200000L, 128500000L, 1650000L, 92.4, 28.0,
                0L, 0L, 0L, 0.0, 0.0, false);

            snap.Antigravity.PoolTag = L10n.T("Gemini Pool", "Gemini 池");
            snap.Antigravity.HasData = true;
            snap.Antigravity.IsDetected = true;
            snap.Antigravity.IsCached = false;
            snap.Antigravity.FetchedAtUnix = now;
            snap.Antigravity.PrimaryWindow = new QuotaWindow
            {
                Label = L10n.WindowLabel(300),
                ShortLabel = "5h",
                WindowMinutes = 300,
                RemainingPercent = 86.4,
                UsedPercent = 13.6,
                ResetAtUnix = now + 2 * 3600 + 35 * 60,
                HasResetTime = true
            };
            snap.Antigravity.SecondaryWindow = new QuotaWindow
            {
                Label = L10n.WindowLabel(10080),
                ShortLabel = L10n.WindowShort(10080),
                WindowMinutes = 10080,
                RemainingPercent = 68.5,
                UsedPercent = 31.5,
                ResetAtUnix = now + 3 * 86400 + 14 * 3600,
                HasResetTime = true
            };
            snap.Antigravity.UsageStats = MakeDemoStats(
                48200000L, 462000000L, 3850000L, 128.6, 31.5,
                6100000L, 58400000L, 480000L, 15.8, 13.6, true);

            snap.Claude.PoolTag = L10n.T("Antigravity Pool", "反重力池");
            snap.Claude.HasData = true;
            snap.Claude.IsDetected = true;
            snap.Claude.IsCached = false;
            snap.Claude.FetchedAtUnix = now;
            snap.Claude.PrimaryWindow = new QuotaWindow
            {
                Label = L10n.WindowLabel(300),
                ShortLabel = "5h",
                WindowMinutes = 300,
                RemainingPercent = 74.2,
                UsedPercent = 25.8,
                ResetAtUnix = now + 1 * 3600 + 48 * 60,
                HasResetTime = true
            };
            snap.Claude.SecondaryWindow = new QuotaWindow
            {
                Label = L10n.WindowLabel(10080),
                ShortLabel = L10n.WindowShort(10080),
                WindowMinutes = 10080,
                RemainingPercent = 6.8,
                UsedPercent = 93.2,
                ResetAtUnix = now + 2 * 86400 + 19 * 3600,
                HasResetTime = true
            };
            snap.Claude.UsageStats = MakeDemoStats(
                4200000L, 38600000L, 620000L, 55.8, 93.2,
                920000L, 8400000L, 135000L, 12.2, 25.8, true);

            // Keep ClaudeCode hidden on default 3-badge demo strip, surfaced cleanly in Stats breakdown
            snap.ClaudeCode.HasData = false;
            snap.ClaudeCode.IsDetected = false;

            GlobalAnalytics ga = new GlobalAnalytics();
            ga.Rolling30dTokens = 1680000000L;
            ga.Rolling30dCostUsd = 584.0;
            ga.Subscription30dCostUsd = 524.0;
            ga.PaygApi30dCostUsd = 60.0;
            ga.MonthlyPlanTotalUsd = 220.0;
            ga.RoiMultiplier = 524.0 / 220.0;
            double[] demoDaily = new double[] { 42.5, 68.0, 31.2, 86.4, 54.8, 92.1, 48.6 };
            long[] demoToks = new long[] { 140000000L, 210000000L, 98000000L, 285000000L, 175000000L, 310000000L, 162000000L };
            DateTime d0 = DateTime.Now.Date.AddDays(-6);
            for (int i = 0; i < 7; i++)
            {
                ga.Daily7d.Add(new DailySpendPoint
                {
                    DateLabel = d0.AddDays(i).ToString("MM/dd", CultureInfo.InvariantCulture),
                    CostUsd = demoDaily[i],
                    TotalTokens = demoToks[i]
                });
            }
            ga.TopBurners7d.Add(new SessionBurner
            {
                ProviderId = "antigravity",
                Title = L10n.T("Kernel & Roofline Refactor", "科研绘图与自动实验重构"),
                TotalTokens = 214500000L,
                EquivalentCostUsd = 58.4,
                MaxContextTokens = 168000L,
                HasContextBloat = true,
                TurnCount = 412
            });
            ga.TopBurners7d.Add(new SessionBurner
            {
                ProviderId = "codex",
                Title = L10n.T("CI Pipeline & Unit Tests", "前端工程化与单测补全"),
                TotalTokens = 112000000L,
                EquivalentCostUsd = 41.2,
                MaxContextTokens = 94000L,
                HasContextBloat = false,
                TurnCount = 138
            });
            ga.TopBurners7d.Add(new SessionBurner
            {
                ProviderId = "claude",
                Title = L10n.T("Architecture Deep Audit", "系统架构深度评审与调试"),
                TotalTokens = 28600000L,
                EquivalentCostUsd = 34.6,
                MaxContextTokens = 142000L,
                HasContextBloat = true,
                TurnCount = 52
            });

            ChannelBreakdown dGem = new ChannelBreakdown
            {
                Id = "antigravity", DisplayName = "Antigravity", Subtitle = L10n.T("Gemini Pool", "Gemini 池"), AccentHex = "#7C3AED",
                Tokens30d = 1040000000L, CostUsd30d = 268.0, Tokens7d = 514100000L, CostUsd7d = 129.0
            };
            ChannelBreakdown dCodex = new ChannelBreakdown
            {
                Id = "codex", DisplayName = "Codex", Subtitle = L10n.T("OpenAI Plan", "OpenAI 订阅"), AccentHex = "#10A37F",
                Tokens30d = 460000000L, CostUsd30d = 164.0, Tokens7d = 144400000L, CostUsd7d = 92.4
            };
            ChannelBreakdown dClAgy = new ChannelBreakdown
            {
                Id = "claude", DisplayName = L10n.T("Claude (AGY)", "Claude (反重力)"), Subtitle = L10n.T("Antigravity Pool", "反重力池"), AccentHex = "#D97757",
                Tokens30d = 112000000L, CostUsd30d = 92.0, Tokens7d = 43420000L, CostUsd7d = 55.8
            };
            ChannelBreakdown dClCode = new ChannelBreakdown
            {
                Id = "claude_code", DisplayName = "Claude Code", Subtitle = L10n.T("Local CLI / API", "自接 / API"), AccentHex = "#EA580C",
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
                FamilyId = "gemini", DisplayName = L10n.T("Gemini Family", "Gemini 家族"), SourcesLabel = "Antigravity", IconId = "antigravity", AccentHex = "#7C3AED",
                Tokens7d = 514100000L, CostUsd7d = 129.0, Tokens30d = 1040000000L, CostUsd30d = 268.0,
                Uncached7d = 48200000L, CacheRead7d = 462000000L, Output7d = 3850000L
            });
            ga.Families.Add(new ModelFamilySummary
            {
                FamilyId = "gpt", DisplayName = L10n.T("GPT / Codex Family", "GPT / Codex 家族"), SourcesLabel = "Codex", IconId = "codex", AccentHex = "#10A37F",
                Tokens7d = 144400000L, CostUsd7d = 92.4, Tokens30d = 460000000L, CostUsd30d = 164.0,
                Uncached7d = 14200000L, CacheRead7d = 128500000L, Output7d = 1650000L
            });
            ga.Families.Add(new ModelFamilySummary
            {
                FamilyId = "claude", DisplayName = L10n.T("Claude Family", "Claude 家族"), SourcesLabel = L10n.T("Antigravity + Claude Code", "反重力池 + Claude Code"), IconId = "claude", AccentHex = "#D97757",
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
            if (background.A == 0)
            {
                rtb.Render(el);
            }
            else
            {
                DrawingVisual dv = new DrawingVisual();
                using (DrawingContext dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, w, h));
                    dc.DrawRectangle(new VisualBrush(el), null, new Rect(0, 0, w, h));
                }
                rtb.Render(dv);
            }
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
            DebugMode = HasArg(args, "--debug");
            string langOverride = GetArgValue(args, "--lang", "");
            if (!string.IsNullOrEmpty(langOverride))
            {
                L10n.SetLanguage(langOverride);
            }

            if (HasArg(args, "--dump-data"))
            {
                AppSettings settings = CacheStore.LoadSettings();
                if (!string.IsNullOrEmpty(langOverride)) settings.Language = langOverride;
                L10n.SetLanguage(settings.Language);
                QuotaSnapshot prev = CacheStore.LoadCache();
                // Always redact session prompt titles in --dump-data unless --include-titles is explicitly passed.
                bool redact = !HasArg(args, "--include-titles");
                QuotaSnapshot snap = QuotaAppController.RefreshAll(prev, settings, redact);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(snap);
                string outFile = GetArgValue(args, "--out", "");
                if (!string.IsNullOrEmpty(outFile) && !outFile.StartsWith("--", StringComparison.Ordinal))
                {
                    CacheStore.WriteTextAtomic(outFile, json);
                }
                Console.WriteLine(json);
                return 0;
            }

            if (HasArg(args, "--export-card"))
            {
                bool demo = HasArg(args, "--demo");
                bool light = HasArg(args, "--light");
                string outPath = GetArgValue(args, "--export-card", "");
                if (string.IsNullOrEmpty(outPath) || outPath.StartsWith("--", StringComparison.Ordinal))
                {
                    outPath = Path.Combine(CacheStore.DataDir, "exports", "burn_card.png");
                }
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                AppSettings s = CacheStore.LoadSettings();
                if (!string.IsNullOrEmpty(langOverride)) s.Language = langOverride;
                L10n.SetLanguage(s.Language);
                QuotaSnapshot snap = demo ? BuildDemoSnapshot() : QuotaAppController.RefreshAll(CacheStore.LoadCache(), s, true);
                BurnCardExporter.ExportBurnCard(snap, outPath, !light);
                Console.WriteLine("Burn card exported to " + outPath);
                return 0;
            }

            if (HasArg(args, "--render-preview") || HasArg(args, "--render-demo"))
            {
                bool demo = HasArg(args, "--render-demo");
                string flag = demo ? "--render-demo" : "--render-preview";
                string dir = GetArgValue(args, flag, "");
                if (string.IsNullOrEmpty(dir) || dir.StartsWith("--", StringComparison.Ordinal))
                {
                    dir = Path.Combine(CacheStore.BaseDir, "docs", "assets");
                }
                try
                {
                    return RenderPreview(dir, demo, langOverride);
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
