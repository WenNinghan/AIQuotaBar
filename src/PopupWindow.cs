using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace AIQuotaBar
{
    // Borderless modern popover with dual tabs (Quota & Stats), EN/ZH toggle,
    // grayscale transparent text rendering (zero ClearType RGB fringing), and Burn Card export.
    public class PopupWindow : Window
    {
        private readonly Border _outer;
        private readonly TextBlock _titleTb;
        private readonly Ellipse _statusDot;
        private readonly TextBlock _headerTime;
        private readonly Button _btnLang;
        private readonly Border _segTrack;
        private readonly Button _tabQuota;
        private readonly Button _tabStats;
        private readonly ScrollViewer _cardsScroll;
        private readonly StackPanel _cardsPanel;
        private readonly Button _btnMode;
        private readonly Button _btnRefresh;
        private readonly Button _btnAutoStart;
        private readonly Button _btnExit;

        private ThemePalette _pal;
        private QuotaSnapshot _lastSnapshot;
        private AppSettings _lastSettings;
        private bool _lastRefreshing;
        private bool _autoStartOn;
        private int _activeTab; // 0 = Quota, 1 = Stats
        private bool _statsGroupByModel;
        private DateTime _lastHiddenUtc;
        private Rect _lastAnchorRectDip = Rect.Empty;
        private bool _hasAnchor;

        public bool PreviewMode;
        public int ActiveTab { get { return _activeTab; } }

        public event Action ToggleModeRequested;
        public event Action RefreshRequested;
        public event Action ToggleAutoStartRequested;
        public event Action ToggleLanguageRequested;
        public event Action ExportCardRequested;
        public event Action ExitRequested;

        public PopupWindow()
        {
            Title = "AIQuotaBar";
            Width = 408;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = UiFonts.Main;
            FontSize = 12;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            // Grayscale avoids ClearType RGB subpixel fringing on layered transparent WPF windows.
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            _pal = ThemePalette.ForApps();

            Grid shadowHost = new Grid();
            shadowHost.Margin = new Thickness(12, 10, 12, 14);
            TextOptions.SetTextRenderingMode(shadowHost, TextRenderingMode.Grayscale);
            RenderOptions.SetClearTypeHint(shadowHost, ClearTypeHint.Auto);

            _outer = new Border();
            _outer.CornerRadius = new CornerRadius(20);
            _outer.BorderThickness = new Thickness(1);
            _outer.Padding = new Thickness(14, 13, 14, 14);
            TextOptions.SetTextRenderingMode(_outer, TextRenderingMode.Grayscale);
            RenderOptions.SetClearTypeHint(_outer, ClearTypeHint.Auto);
            _outer.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 24,
                ShadowDepth = 6,
                Direction = 270,
                Opacity = 0.20
            };

            StackPanel rootStack = new StackPanel();

            // Header: Title + live dot/time on left, [EN/中] + segmented [Quota | Stats] on right
            Grid header = new Grid();
            header.Margin = new Thickness(4, 0, 2, 11);

            StackPanel leftTitle = new StackPanel();
            leftTitle.Orientation = Orientation.Horizontal;
            leftTitle.HorizontalAlignment = HorizontalAlignment.Left;
            leftTitle.VerticalAlignment = VerticalAlignment.Center;

            _titleTb = new TextBlock();
            _titleTb.Text = L10n.T("AI Quota", "AI 额度");
            _titleTb.FontFamily = UiFonts.Display;
            _titleTb.FontSize = 14.2;
            _titleTb.FontWeight = FontWeights.SemiBold;
            _titleTb.VerticalAlignment = VerticalAlignment.Center;
            leftTitle.Children.Add(_titleTb);

            _statusDot = new Ellipse();
            _statusDot.Width = 5.5;
            _statusDot.Height = 5.5;
            _statusDot.Margin = new Thickness(9, 1, 5, 0);
            _statusDot.VerticalAlignment = VerticalAlignment.Center;
            leftTitle.Children.Add(_statusDot);

            _headerTime = new TextBlock();
            _headerTime.FontFamily = UiFonts.Numeric;
            _headerTime.FontSize = 11.2;
            _headerTime.VerticalAlignment = VerticalAlignment.Center;
            leftTitle.Children.Add(_headerTime);

            header.Children.Add(leftTitle);

            StackPanel rightControls = new StackPanel();
            rightControls.Orientation = Orientation.Horizontal;
            rightControls.HorizontalAlignment = HorizontalAlignment.Right;
            rightControls.VerticalAlignment = VerticalAlignment.Center;

            _btnLang = CreateSmallHeaderPill();
            _btnLang.Margin = new Thickness(0, 0, 6, 0);
            _btnLang.ToolTip = "Switch English / 中文";
            _btnLang.Click += delegate(object s, RoutedEventArgs e) { if (ToggleLanguageRequested != null) ToggleLanguageRequested(); };
            rightControls.Children.Add(_btnLang);

            _segTrack = new Border();
            _segTrack.CornerRadius = new CornerRadius(10);
            _segTrack.Padding = new Thickness(2.5);
            _segTrack.VerticalAlignment = VerticalAlignment.Center;

            StackPanel segRow = new StackPanel();
            segRow.Orientation = Orientation.Horizontal;
            _tabQuota = CreateTabButton(L10n.T("Quota", "额度"), 0);
            _tabStats = CreateTabButton(L10n.T("Stats", "统计"), 1);
            segRow.Children.Add(_tabQuota);
            segRow.Children.Add(_tabStats);
            _segTrack.Child = segRow;
            rightControls.Children.Add(_segTrack);

            header.Children.Add(rightControls);
            rootStack.Children.Add(header);

            // Cards container
            _cardsPanel = new StackPanel();
            _cardsScroll = new ScrollViewer();
            _cardsScroll.Content = _cardsPanel;
            _cardsScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _cardsScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _cardsScroll.BorderThickness = new Thickness(0);
            _cardsScroll.Padding = new Thickness(0);
            rootStack.Children.Add(_cardsScroll);

            // Bottom pill action row
            Grid btnGrid = new Grid();
            btnGrid.Margin = new Thickness(0, 11, 0, 0);
            double[] weights = new double[] { 1.16, 0.80, 1.24, 0.72 };
            for (int i = 0; i < weights.Length; i++)
            {
                ColumnDefinition cd = new ColumnDefinition();
                cd.Width = new GridLength(weights[i], GridUnitType.Star);
                btnGrid.ColumnDefinitions.Add(cd);
            }

            _btnMode = CreatePillButton("normal", 0, btnGrid, true);
            _btnMode.Click += delegate(object s, RoutedEventArgs e) { if (ToggleModeRequested != null) ToggleModeRequested(); };

            _btnRefresh = CreatePillButton("normal", 1, btnGrid, true);
            _btnRefresh.Click += delegate(object s, RoutedEventArgs e) { if (RefreshRequested != null) RefreshRequested(); };

            _btnAutoStart = CreatePillButton("toggle", 2, btnGrid, true);
            _btnAutoStart.Click += delegate(object s, RoutedEventArgs e) { if (ToggleAutoStartRequested != null) ToggleAutoStartRequested(); };

            _btnExit = CreatePillButton("danger", 3, btnGrid, false);
            _btnExit.Content = L10n.T("Exit", "退出");
            _btnExit.Click += delegate(object s, RoutedEventArgs e) { if (ExitRequested != null) ExitRequested(); };

            rootStack.Children.Add(btnGrid);
            _outer.Child = rootStack;
            shadowHost.Children.Add(_outer);
            Content = shadowHost;

            SourceInitialized += delegate(object s, EventArgs e)
            {
                Win32Helper.ApplyToolWindow(this);
            };
            Deactivated += delegate(object s, EventArgs e)
            {
                if (PreviewMode) return;
                _lastHiddenUtc = DateTime.UtcNow;
                Hide();
            };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    _lastHiddenUtc = DateTime.UtcNow;
                    Hide();
                }
            };

            ApplyChromeColors(false);
        }

        private Button CreateSmallHeaderPill()
        {
            Button btn = new Button();
            btn.FontFamily = UiFonts.Numeric;
            btn.FontSize = 10.0;
            btn.FontWeight = FontWeights.SemiBold;
            btn.Padding = new Thickness(7, 3.5, 7, 4);
            btn.Cursor = Cursors.Hand;
            btn.BorderThickness = new Thickness(0);
            btn.FocusVisualStyle = null;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
            return btn;
        }

        public void SetActiveTab(int tabIndex)
        {
            _activeTab = (tabIndex == 1) ? 1 : 0;
            if (_lastSnapshot != null && _lastSettings != null)
            {
                UpdateData(_lastSnapshot, _lastSettings, _lastRefreshing, _autoStartOn);
            }
            else
            {
                StyleTabButtons();
            }
        }

        public void SetStatsGroupByModel(bool byModel)
        {
            _statsGroupByModel = byModel;
            if (_lastSnapshot != null && _lastSettings != null)
            {
                UpdateData(_lastSnapshot, _lastSettings, _lastRefreshing, _autoStartOn);
            }
        }

        public bool RecentlyHidden()
        {
            return (DateTime.UtcNow - _lastHiddenUtc).TotalMilliseconds < 250;
        }

        private Button CreateTabButton(string label, int tabIndex)
        {
            Button btn = new Button();
            btn.Content = label;
            btn.FontFamily = UiFonts.Main;
            btn.FontSize = 11.2;
            btn.Padding = new Thickness(11, 3.5, 11, 4);
            btn.Cursor = Cursors.Hand;
            btn.BorderThickness = new Thickness(0);
            btn.FocusVisualStyle = null;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7.5));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;

            btn.Click += delegate(object s, RoutedEventArgs e) { SetActiveTab(tabIndex); };
            return btn;
        }

        private void StyleTabButtons()
        {
            _segTrack.Background = ThemePalette.B(_pal.IsLight
                ? Color.FromRgb(229, 234, 244)
                : Color.FromRgb(36, 41, 54));

            _btnLang.Background = ThemePalette.B(_pal.IsLight
                ? Color.FromRgb(229, 234, 244)
                : Color.FromRgb(36, 41, 54));
            _btnLang.Foreground = ThemePalette.B(_pal.IsLight
                ? Color.FromRgb(71, 85, 105)
                : Color.FromRgb(186, 198, 218));
            _btnLang.Content = L10n.IsZh ? "EN" : "中";

            StyleOneTab(_tabQuota, _activeTab == 0);
            StyleOneTab(_tabStats, _activeTab == 1);
        }

        private void StyleOneTab(Button btn, bool active)
        {
            if (active)
            {
                btn.Background = ThemePalette.B(_pal.IsLight ? Colors.White : Color.FromRgb(56, 63, 82));
                btn.Foreground = ThemePalette.B(_pal.IsLight ? Color.FromRgb(15, 23, 42) : Colors.White);
                btn.FontWeight = FontWeights.SemiBold;
            }
            else
            {
                btn.Background = Brushes.Transparent;
                btn.Foreground = ThemePalette.B(_pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184));
                btn.FontWeight = FontWeights.Normal;
            }
        }

        private void ApplyChromeColors(bool isRefreshing)
        {
            if (_pal.IsLight)
            {
                _outer.Background = ThemePalette.B(Color.FromRgb(244, 246, 251));
                _outer.BorderBrush = ThemePalette.B(Color.FromRgb(220, 226, 238));
                _titleTb.Foreground = ThemePalette.B(Color.FromRgb(15, 23, 42));
                _headerTime.Foreground = ThemePalette.B(Color.FromRgb(100, 116, 139));
            }
            else
            {
                _outer.Background = ThemePalette.B(Color.FromRgb(26, 29, 38));
                _outer.BorderBrush = ThemePalette.B(Color.FromRgb(50, 56, 72));
                _titleTb.Foreground = ThemePalette.B(Color.FromRgb(241, 245, 249));
                _headerTime.Foreground = ThemePalette.B(Color.FromRgb(148, 163, 184));
            }

            _statusDot.Fill = ThemePalette.B(isRefreshing
                ? Color.FromRgb(59, 130, 246)
                : Color.FromRgb(16, 185, 129));

            StyleTabButtons();
            StyleButton(_btnMode, false);
            StyleButton(_btnRefresh, false);
            StyleButton(_btnAutoStart, false);
            StyleButton(_btnExit, false);
        }

        public void UpdateData(QuotaSnapshot snapshot, AppSettings settings, bool isRefreshing, bool autoStartEnabled)
        {
            _lastSnapshot = snapshot;
            _lastSettings = settings;
            _lastRefreshing = isRefreshing;
            _pal = ThemePalette.ForApps();
            _autoStartOn = autoStartEnabled;

            _titleTb.Text = L10n.T("AI Quota", "AI 额度");
            _tabQuota.Content = L10n.T("Quota", "额度");
            _tabStats.Content = L10n.T("Stats", "统计");

            if (isRefreshing)
            {
                _headerTime.Text = L10n.T("Syncing…", "同步中…");
            }
            else if (snapshot.LastUpdatedUnix > 0)
            {
                _headerTime.Text = TimeFormatter.FromUnixSecondsLocal(snapshot.LastUpdatedUnix).ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            else
            {
                _headerTime.Text = "";
            }

            _cardsPanel.Children.Clear();
            List<ProviderQuota> visible = snapshot.GetVisibleProviders(settings);
            if (_activeTab == 0)
            {
                _cardsScroll.MaxHeight = double.PositiveInfinity;
                _cardsScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                if (visible.Count == 0)
                {
                    _cardsPanel.Children.Add(BuildOnboardingCard());
                }
                else
                {
                    for (int i = 0; i < visible.Count; i++)
                    {
                        ProviderQuota item = visible[i];
                        bool isLast = (i == visible.Count - 1);
                        if (item.IsTelemetryOnly)
                        {
                            _cardsPanel.Children.Add(BuildTelemetryQuotaCard(item, isLast));
                        }
                        else
                        {
                            _cardsPanel.Children.Add(BuildQuotaCard(item, settings.ShowRemaining, isLast));
                        }
                    }
                }
            }
            else
            {
                Rect workArea = _hasAnchor
                    ? Win32Helper.GetMonitorWorkAreaDipForRect(this, _lastAnchorRectDip)
                    : SystemParameters.WorkArea;
                double maxH = PreviewMode ? double.PositiveInfinity : Math.Max(420.0, workArea.Height - 170.0);
                _cardsScroll.MaxHeight = maxH;
                _cardsScroll.VerticalScrollBarVisibility = PreviewMode ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;

                if (snapshot.Analytics != null && snapshot.Analytics.Daily7d != null && snapshot.Analytics.Daily7d.Count >= 2)
                {
                    _cardsPanel.Children.Add(BuildRoiSparklineCard(snapshot.Analytics));
                }

                _cardsPanel.Children.Add(BuildStatsSubViewBar());

                if (!_statsGroupByModel)
                {
                    List<ProviderQuota> quotaStatsItems = new List<ProviderQuota>();
                    for (int i = 0; i < visible.Count; i++)
                    {
                        if (!visible[i].IsTelemetryOnly) quotaStatsItems.Add(visible[i]);
                    }
                    for (int i = 0; i < quotaStatsItems.Count; i++)
                    {
                        _cardsPanel.Children.Add(BuildStatsCard(quotaStatsItems[i], false));
                    }
                    if (snapshot.Analytics != null && snapshot.Analytics.ClaudeCodeChannel != null)
                    {
                        _cardsPanel.Children.Add(BuildExtraChannelCard(snapshot.Analytics.ClaudeCodeChannel, "claude"));
                    }
                    if (snapshot.Analytics != null && snapshot.Analytics.ExtraToolsChannel != null)
                    {
                        _cardsPanel.Children.Add(BuildExtraChannelCard(snapshot.Analytics.ExtraToolsChannel, "other"));
                    }
                }
                else if (snapshot.Analytics != null && snapshot.Analytics.Families != null)
                {
                    for (int i = 0; i < snapshot.Analytics.Families.Count; i++)
                    {
                        _cardsPanel.Children.Add(BuildModelFamilyCard(snapshot.Analytics.Families[i]));
                    }
                }

                if (snapshot.Analytics != null && snapshot.Analytics.TopBurners7d != null && snapshot.Analytics.TopBurners7d.Count > 0)
                {
                    _cardsPanel.Children.Add(BuildTopBurnersCard(snapshot.Analytics.TopBurners7d));
                }
                _cardsPanel.Children.Add(BuildStatsDisclaimerBar());
            }

            _btnMode.Content = settings.ShowRemaining
                ? L10n.T("Show: Left", "显示：剩余")
                : L10n.T("Show: Used", "显示：已用");
            _btnRefresh.Content = isRefreshing
                ? L10n.T("Sync…", "刷新中…")
                : L10n.T("Refresh", "刷新");
            _btnRefresh.IsEnabled = !isRefreshing;
            _btnAutoStart.Content = autoStartEnabled
                ? L10n.T("Startup: On", "开机自启：开")
                : L10n.T("Startup: Off", "开机自启：关");
            _btnExit.Content = L10n.T("Exit", "退出");
            ApplyChromeColors(isRefreshing);
            if (IsVisible && !PreviewMode && _hasAnchor)
            {
                RepositionForAnchor();
            }
        }

        private Border BuildOnboardingCard()
        {
            Border card = CreateCardShell(true);
            StackPanel stack = new StackPanel();
            Color titleFg = _pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249);
            Color mutedFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184);

            stack.Children.Add(MakeText(
                L10n.T("No local AI CLI logs detected yet", "尚未检测到本机 AI 编程工具日志"),
                UiFonts.Display, 13.8, FontWeights.SemiBold, titleFg));

            TextBlock desc = MakeText(
                L10n.T(
                    "AIQuotaBar auto-detects installed tools 100% locally (zero telemetry):\n• Claude Code (~/.claude/projects)\n• OpenAI Codex (~/.codex/sessions)\n• Antigravity CLI (agy usage --json)\n• CC-Switch read-only ledger (~/.cc-switch/cc-switch.db)",
                    "AIQuotaBar 会纯本地自动探测本机已安装工具（零遥测）：\n• Claude Code (~/.claude/projects)\n• OpenAI Codex (~/.codex/sessions)\n• Antigravity CLI (agy usage --json)\n• CC-Switch 只读流水 (~/.cc-switch/cc-switch.db)"),
                UiFonts.Main, 11.2, FontWeights.Normal, mutedFg);
            desc.TextWrapping = TextWrapping.Wrap;
            desc.Margin = new Thickness(0, 8, 0, 0);
            stack.Children.Add(desc);

            card.Child = stack;
            return card;
        }

        private Border BuildTelemetryQuotaCard(ProviderQuota p, bool isLast)
        {
            Color accent = AccentFor(p.Id);
            Border card = CreateCardShell(isLast);
            StackPanel stack = new StackPanel();

            Border pill = CreatePillTag(
                L10n.LocalizePoolTag(p.Id, p.PoolTag),
                _pal.IsLight ? Color.FromRgb(255, 247, 237) : Color.FromArgb(42, 234, 88, 12),
                _pal.IsLight ? Color.FromRgb(194, 65, 12) : Color.FromRgb(253, 186, 116),
                false);
            stack.Children.Add(BuildProviderHeader(p, pill));

            Grid tiles = new Grid();
            tiles.Margin = new Thickness(0, 10, 0, 0);
            ColumnDefinition c0 = new ColumnDefinition(); c0.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition c1 = new ColumnDefinition(); c1.Width = new GridLength(8);
            ColumnDefinition c2 = new ColumnDefinition(); c2.Width = new GridLength(1, GridUnitType.Star);
            tiles.ColumnDefinitions.Add(c0); tiles.ColumnDefinitions.Add(c1); tiles.ColumnDefinitions.Add(c2);

            Color tileBg = _pal.IsLight ? Color.FromRgb(246, 248, 252) : Color.FromRgb(43, 48, 64);
            Color tileBorder = _pal.IsLight ? Color.FromRgb(234, 238, 246) : Color.FromRgb(56, 62, 80);
            Color titleFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184);
            Color heroFg = _pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249);

            WindowUsageStats w5 = (p.UsageStats != null) ? p.UsageStats.FiveHour : null;
            WindowUsageStats w7 = (p.UsageStats != null) ? p.UsageStats.Weekly : null;

            Border t1 = CreateStatTile(tileBg, tileBorder);
            StackPanel s1 = new StackPanel();
            s1.Children.Add(MakeText(L10n.T("5-Hour Local Burn", "近 5 小时本地消耗"), UiFonts.Main, 10.2, FontWeights.Normal, titleFg));
            s1.Children.Add(MakeText(w5 != null ? TokenFormatter.FormatUsd(w5.EquivalentCostUsd) : "$0", UiFonts.Numeric, 17.5, FontWeights.SemiBold, heroFg));
            s1.Children.Add(MakeText(
                w5 != null && w5.TotalTokens > 0 ? TokenFormatter.FormatTokens(w5.TotalTokens) + " tokens" : L10n.T("Idle in last 5h", "近 5h 无调用"),
                UiFonts.Main, 9.8, FontWeights.Normal, titleFg));
            t1.Child = s1;
            Grid.SetColumn(t1, 0);
            tiles.Children.Add(t1);

            Border t2 = CreateStatTile(tileBg, tileBorder);
            StackPanel s2 = new StackPanel();
            s2.Children.Add(MakeText(L10n.T("7-Day Local Burn", "近 7 天本地消耗"), UiFonts.Main, 10.2, FontWeights.Normal, titleFg));
            s2.Children.Add(MakeText(w7 != null ? TokenFormatter.FormatUsd(w7.EquivalentCostUsd) : "$0", UiFonts.Numeric, 17.5, FontWeights.SemiBold, accent));
            s2.Children.Add(MakeText(
                w7 != null && w7.TotalTokens > 0
                    ? string.Format(CultureInfo.InvariantCulture, "{0} · {1:0}% cache", TokenFormatter.FormatTokens(w7.TotalTokens), Math.Round(w7.GetCacheHitPercent()))
                    : L10n.T("No 7d calls", "近 7d 无调用"),
                UiFonts.Main, 9.8, FontWeights.Normal, titleFg));
            t2.Child = s2;
            Grid.SetColumn(t2, 2);
            tiles.Children.Add(t2);

            stack.Children.Add(tiles);
            card.Child = stack;
            return card;
        }

        public void ShowAboveAnchor(Rect anchorRectDip)
        {
            _lastAnchorRectDip = anchorRectDip;
            _hasAnchor = true;
            if (!IsVisible)
            {
                Left = -10000;
                Top = -10000;
                Show();
            }
            RepositionForAnchor();
            Activate();
        }

        private void RepositionForAnchor()
        {
            if (!_hasAnchor) return;
            Rect work = Win32Helper.GetMonitorWorkAreaDipForRect(this, _lastAnchorRectDip);
            UpdateLayout();
            double w = ActualWidth > 10 ? ActualWidth : Width;
            double h = ActualHeight > 10 ? ActualHeight : 480;

            double left = _lastAnchorRectDip.Left - 12.0;
            if (left + w > work.Right - 4) left = work.Right - w - 4;
            if (left < work.Left + 2) left = work.Left + 2;

            // Expand downward if taskbar/anchor sits in the upper half of the monitor; upward otherwise.
            double anchorCenterY = _lastAnchorRectDip.Top + _lastAnchorRectDip.Height / 2.0;
            double workCenterY = work.Top + work.Height / 2.0;
            double top;
            if (anchorCenterY < workCenterY)
            {
                top = Math.Max(_lastAnchorRectDip.Bottom, work.Top) - 4.0;
                if (top + h > work.Bottom - 4) top = work.Bottom - h - 4;
                if (top < work.Top + 4) top = work.Top + 4;
            }
            else
            {
                double bottom = Math.Min(_lastAnchorRectDip.Top, work.Bottom);
                top = bottom - h + 4.0;
                if (top + h > work.Bottom - 4) top = work.Bottom - h - 4;
                if (top < work.Top + 4) top = work.Top + 4;
            }

            Left = left;
            Top = top;
        }

        private static Color AccentFor(string id)
        {
            if (id == "codex") return Color.FromRgb(16, 163, 127);
            if (id == "antigravity") return Color.FromRgb(124, 58, 237);
            if (id == "claude_code") return Color.FromRgb(234, 88, 12);
            return Color.FromRgb(217, 119, 87);
        }

        private Border CreateCardShell(bool isLast)
        {
            Color cardBg = _pal.IsLight ? Colors.White : Color.FromRgb(35, 39, 51);
            Color cardBorder = _pal.IsLight ? Color.FromRgb(232, 237, 246) : Color.FromRgb(52, 58, 74);

            Border card = new Border();
            card.Background = ThemePalette.B(cardBg);
            card.BorderBrush = ThemePalette.B(cardBorder);
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(15);
            card.Padding = new Thickness(15, 13, 15, 13);
            card.Margin = new Thickness(0, 0, 0, isLast ? 0 : 9);
            if (_pal.IsLight)
            {
                card.Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(15, 23, 42),
                    BlurRadius = 10,
                    ShadowDepth = 2,
                    Direction = 270,
                    Opacity = 0.04
                };
            }
            return card;
        }

        // ==================== TAB 0: QUOTA CARD ====================
        private Border BuildQuotaCard(ProviderQuota p, bool showRemaining, bool isLast)
        {
            Color accent = AccentFor(p.Id);
            Border card = CreateCardShell(isLast);
            StackPanel stack = new StackPanel();

            Grid header = BuildProviderHeader(p, BuildCardPillTag(p));
            stack.Children.Add(header);

            Grid body = new Grid();
            body.Margin = new Thickness(0, 11, 0, 0);
            ColumnDefinition b0 = new ColumnDefinition();
            b0.Width = new GridLength(76);
            ColumnDefinition b1 = new ColumnDefinition();
            b1.Width = new GridLength(1, GridUnitType.Star);
            body.ColumnDefinitions.Add(b0);
            body.ColumnDefinitions.Add(b1);

            RingGauge gauge = new RingGauge();
            gauge.HorizontalAlignment = HorizontalAlignment.Left;
            gauge.VerticalAlignment = VerticalAlignment.Center;
            QuotaWindow neck = p.HasData ? p.GetBottleneck() : null;
            QuotaWindow other = p.GetOtherWindow(neck);
            Color innerAccent = Color.FromArgb(165, accent.R, accent.G, accent.B);
            if (neck != null && p.PrimaryWindow != null)
            {
                double outer = p.PrimaryWindow.GetDisplayPercent(showRemaining);
                double? inner = null;
                Color outerColor = _pal.SeverityAccent(p.PrimaryWindow.RemainingPercent, accent);
                Color innerColor = innerAccent;
                if (p.SecondaryWindow != null)
                {
                    inner = p.SecondaryWindow.GetDisplayPercent(showRemaining);
                    innerColor = _pal.SeverityAccent(p.SecondaryWindow.RemainingPercent, innerAccent);
                }
                double center = neck.GetDisplayPercent(showRemaining);
                string sub = (other != null && neck.WindowMinutes < 1440) ? "5h" : "";
                gauge.Render(outer, inner, TimeFormatter.FormatPercent(center), sub, outerColor, innerColor, _pal.SeverityText(neck.RemainingPercent), _pal);
            }
            else
            {
                gauge.Render(0, null, "--", "", accent, accent, _pal.TextPrimary, _pal);
            }
            Grid.SetColumn(gauge, 0);
            body.Children.Add(gauge);

            StackPanel bars = new StackPanel();
            bars.VerticalAlignment = VerticalAlignment.Center;
            if (p.HasData && p.PrimaryWindow != null)
            {
                bars.Children.Add(BuildRow(p.PrimaryWindow, showRemaining, accent, p.SecondaryWindow != null));
                if (p.SecondaryWindow != null)
                {
                    bars.Children.Add(BuildRow(p.SecondaryWindow, showRemaining, innerAccent, false));
                }
            }
            else
            {
                TextBlock msg = new TextBlock();
                msg.Text = string.IsNullOrEmpty(p.StatusMessage) ? L10n.T("No data yet. Click Refresh.", "暂无数据，点“刷新”同步") : p.StatusMessage;
                msg.FontSize = 12;
                msg.TextWrapping = TextWrapping.Wrap;
                msg.Foreground = ThemePalette.B(_pal.TextSecondary);
                bars.Children.Add(msg);
            }
            Grid.SetColumn(bars, 1);
            body.Children.Add(bars);

            stack.Children.Add(body);

            Border alert = BuildLowQuotaAlert(neck, other);
            if (alert != null) stack.Children.Add(alert);

            Border footerLine = BuildCompactTelemetryFooter(p.UsageStats);
            if (footerLine != null) stack.Children.Add(footerLine);

            card.Child = stack;
            return card;
        }

        private Border BuildCompactTelemetryFooter(ProviderUsageStats stats)
        {
            if (stats == null || !stats.HasAny || stats.Weekly == null) return null;
            WindowUsageStats w7 = stats.Weekly;
            WindowUsageStats w5 = stats.FiveHour;

            Border line = new Border();
            line.BorderThickness = new Thickness(0, 1, 0, 0);
            line.BorderBrush = ThemePalette.B(_pal.IsLight ? Color.FromRgb(241, 244, 250) : Color.FromRgb(46, 52, 68));
            line.Margin = new Thickness(0, 10, 0, 0);
            line.Padding = new Thickness(0, 7, 0, 0);
            line.Cursor = Cursors.Hand;
            line.ToolTip = L10n.T("Click to open full Token & ROI breakdown", "点击切换到「统计」页查看完整 Token 与周期美元明细");
            line.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { SetActiveTab(1); };

            Grid row = new Grid();
            Color mutedFg = _pal.IsLight ? Color.FromRgb(120, 132, 152) : Color.FromRgb(148, 163, 184);
            Color numFg = _pal.IsLight ? Color.FromRgb(51, 65, 85) : Color.FromRgb(226, 232, 240);

            TextBlock leftTb = new TextBlock();
            leftTb.HorizontalAlignment = HorizontalAlignment.Left;
            leftTb.FontSize = 10.6;
            leftTb.Inlines.Add(MakeRun(L10n.T("7d ", "本周 "), UiFonts.Main, 10.5, FontWeights.Normal, mutedFg));
            leftTb.Inlines.Add(MakeRun(TokenFormatter.FormatTokens(w7.TotalTokens), UiFonts.Numeric, 11.2, FontWeights.SemiBold, numFg));
            leftTb.Inlines.Add(MakeRun(L10n.T(" · API ", " · 等效 "), UiFonts.Main, 10.5, FontWeights.Normal, mutedFg));
            leftTb.Inlines.Add(MakeRun(TokenFormatter.FormatUsd(w7.EquivalentCostUsd), UiFonts.Numeric, 11.2, FontWeights.SemiBold, numFg));
            row.Children.Add(leftTb);

            TextBlock rightTb = new TextBlock();
            rightTb.HorizontalAlignment = HorizontalAlignment.Right;
            rightTb.FontSize = 10.6;
            if (w7.HasEstimate)
            {
                if (w5 != null && w5.HasEstimate)
                {
                    rightTb.Inlines.Add(MakeRun("5h ", UiFonts.Numeric, 10.5, FontWeights.Normal, mutedFg));
                    rightTb.Inlines.Add(MakeRun("~" + TokenFormatter.FormatUsd(w5.EstimatedCapUsd), UiFonts.Numeric, 11.0, FontWeights.SemiBold, numFg));
                    rightTb.Inlines.Add(MakeRun(L10n.T(" · 7d ", " · 周 "), UiFonts.Main, 10.5, FontWeights.Normal, mutedFg));
                    rightTb.Inlines.Add(MakeRun("~" + TokenFormatter.FormatUsd(w7.EstimatedCapUsd), UiFonts.Numeric, 11.2, FontWeights.SemiBold, numFg));
                }
                else
                {
                    rightTb.Inlines.Add(MakeRun(L10n.T("Est. 7d cap ", "估算周额 "), UiFonts.Main, 10.5, FontWeights.Normal, mutedFg));
                    rightTb.Inlines.Add(MakeRun("~" + TokenFormatter.FormatUsd(w7.EstimatedCapUsd), UiFonts.Numeric, 11.2, FontWeights.SemiBold, numFg));
                }
            }
            else
            {
                rightTb.Inlines.Add(MakeRun(L10n.T("Calibrating…", "样本积累中"), UiFonts.Main, 10.4, FontWeights.Normal, mutedFg));
            }
            row.Children.Add(rightTb);

            line.Child = row;
            return line;
        }

        // ==================== TAB 1: STATS CARD ====================
        private Border BuildStatsCard(ProviderQuota p, bool isLast)
        {
            Color accent = AccentFor(p.Id);
            Border card = CreateCardShell(isLast);
            StackPanel stack = new StackPanel();

            ProviderUsageStats st = p.UsageStats;
            WindowUsageStats w7 = (st != null) ? st.Weekly : null;
            WindowUsageStats w5 = (st != null) ? st.FiveHour : null;

            string tokenPillText = (w7 != null && w7.TotalTokens > 0)
                ? TokenFormatter.FormatTokens(w7.TotalTokens) + " tokens"
                : L10n.T("No local logs in cycle", "本周期无本机记录");

            Color pillBg = _pal.IsLight ? Color.FromArgb(22, accent.R, accent.G, accent.B) : Color.FromArgb(40, accent.R, accent.G, accent.B);
            Border totalPill = CreatePillTag(tokenPillText, pillBg, accent, true);
            stack.Children.Add(BuildProviderHeader(p, totalPill));

            Grid tiles = new Grid();
            tiles.Margin = new Thickness(0, 11, 0, 0);
            ColumnDefinition c0 = new ColumnDefinition(); c0.Width = new GridLength(1.06, GridUnitType.Star);
            ColumnDefinition c1 = new ColumnDefinition(); c1.Width = new GridLength(8);
            ColumnDefinition c2 = new ColumnDefinition(); c2.Width = new GridLength(0.94, GridUnitType.Star);
            tiles.ColumnDefinitions.Add(c0); tiles.ColumnDefinitions.Add(c1); tiles.ColumnDefinitions.Add(c2);

            Color tileBg = _pal.IsLight ? Color.FromRgb(246, 248, 252) : Color.FromRgb(43, 48, 64);
            Color tileBorder = _pal.IsLight ? Color.FromRgb(234, 238, 246) : Color.FromRgb(56, 62, 80);
            Color titleFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184);
            Color heroFg = _pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249);
            Color subFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(156, 163, 175);

            Border t1 = CreateStatTile(tileBg, tileBorder);
            StackPanel s1 = new StackPanel();
            s1.Children.Add(MakeText(L10n.T("Cycle API-Equiv Cost", "本周期等效费用"), UiFonts.Main, 10.6, FontWeights.Normal, titleFg));

            string costStr = (w7 != null && w7.TotalTokens > 0) ? TokenFormatter.FormatUsd(w7.EquivalentCostUsd) : "--";
            TextBlock big1 = MakeText(costStr, UiFonts.Numeric, 19.0, FontWeights.SemiBold, heroFg);
            big1.Margin = new Thickness(0, 2, 0, 4);
            s1.Children.Add(big1);

            if (w7 != null && w7.TotalTokens > 0)
            {
                string lineA = L10n.IsZh
                    ? string.Format("新入 {0} · 输出 {1}", TokenFormatter.FormatTokens(w7.UncachedInputTokens), TokenFormatter.FormatTokens(w7.OutputTokens))
                    : string.Format(CultureInfo.InvariantCulture, "In {0} · Out {1}", TokenFormatter.FormatTokens(w7.UncachedInputTokens), TokenFormatter.FormatTokens(w7.OutputTokens));
                string lineB = L10n.IsZh
                    ? string.Format(CultureInfo.InvariantCulture, "缓存 {0} ({1:0}%)", TokenFormatter.FormatTokens(w7.CacheReadTokens), Math.Round(w7.GetCacheHitPercent()))
                    : string.Format(CultureInfo.InvariantCulture, "Cache {0} ({1:0}%)", TokenFormatter.FormatTokens(w7.CacheReadTokens), Math.Round(w7.GetCacheHitPercent()));
                s1.Children.Add(MakeText(lineA, UiFonts.Main, 10.0, FontWeights.Normal, subFg));
                TextBlock tbB = MakeText(lineB, UiFonts.Main, 10.0, FontWeights.Normal, subFg);
                tbB.Margin = new Thickness(0, 1, 0, 0);
                s1.Children.Add(tbB);
            }
            else
            {
                s1.Children.Add(MakeText(L10n.T("No local turns in cycle", "本周期暂无本机调用"), UiFonts.Main, 10.2, FontWeights.Normal, subFg));
            }
            t1.Child = s1;
            Grid.SetColumn(t1, 0);
            tiles.Children.Add(t1);

            Border t2 = CreateStatTile(tileBg, tileBorder);
            StackPanel s2 = new StackPanel();
            s2.Children.Add(MakeText(L10n.T("Estimated Quota Cap", "反推周期额度上限"), UiFonts.Main, 10.6, FontWeights.Normal, titleFg));

            TextBlock big2 = new TextBlock();
            big2.Margin = new Thickness(0, 2, 0, 4);
            if (w7 != null && w7.HasEstimate)
            {
                big2.Inlines.Add(MakeRun("~" + TokenFormatter.FormatUsd(w7.EstimatedCapUsd), UiFonts.Numeric, 19.0, FontWeights.SemiBold, accent));
                big2.Inlines.Add(MakeRun(L10n.T(" /wk", " /周"), UiFonts.Main, 10.5, FontWeights.Normal, titleFg));
            }
            else
            {
                big2.Inlines.Add(MakeRun(L10n.T("Pending", "待积累"), UiFonts.Main, 15.0, FontWeights.SemiBold, titleFg));
            }
            s2.Children.Add(big2);

            if (w5 != null)
            {
                if (w5.HasEstimate)
                {
                    TextBlock r5 = new TextBlock();
                    r5.TextWrapping = TextWrapping.Wrap;
                    r5.Inlines.Add(MakeRun(L10n.T("5h cap ", "5h 窗口 "), UiFonts.Main, 10.0, FontWeights.Normal, subFg));
                    r5.Inlines.Add(MakeRun("~" + TokenFormatter.FormatUsd(w5.EstimatedCapUsd), UiFonts.Numeric, 11.0, FontWeights.SemiBold, heroFg));
                    s2.Children.Add(r5);
                }
                else if (w5.UsedPercent <= 0.05)
                {
                    TextBlock r5Full = MakeText(L10n.T("5h window is full", "5h 窗口已满额"), UiFonts.Main, 9.9, FontWeights.Normal, subFg);
                    r5Full.TextWrapping = TextWrapping.Wrap;
                    s2.Children.Add(r5Full);
                }
                else
                {
                    TextBlock r5Low = MakeText(
                        L10n.IsZh
                            ? string.Format("5h 实耗 {0} (待积累)", TokenFormatter.FormatTokens(w5.TotalTokens))
                            : string.Format(CultureInfo.InvariantCulture, "5h burn {0} (pending)", TokenFormatter.FormatTokens(w5.TotalTokens)),
                        UiFonts.Main, 9.8, FontWeights.Normal, subFg);
                    r5Low.TextWrapping = TextWrapping.Wrap;
                    s2.Children.Add(r5Low);
                }
            }
            else
            {
                s2.Children.Add(MakeText(L10n.T("7-day rolling window", "仅 7 天滚动周期"), UiFonts.Main, 10.0, FontWeights.Normal, subFg));
            }

            string noteStr = (w7 != null && !string.IsNullOrEmpty(w7.EstimateNote))
                ? w7.EstimateNote
                : ((w7 != null && w7.HasEstimate && w7.UsedPercent > 0.1)
                    ? (L10n.IsZh
                        ? string.Format(CultureInfo.InvariantCulture, "按本周期已用 {0:0.#}% 推算", w7.UsedPercent)
                        : string.Format(CultureInfo.InvariantCulture, "Est. from {0:0.#}% burn", w7.UsedPercent))
                    : "");
            if (!string.IsNullOrEmpty(noteStr))
            {
                TextBlock ratioTb = MakeText(noteStr, UiFonts.Main, 9.8, FontWeights.Normal, subFg);
                ratioTb.TextWrapping = TextWrapping.Wrap;
                ratioTb.Margin = new Thickness(0, 1, 0, 0);
                s2.Children.Add(ratioTb);
            }

            t2.Child = s2;
            Grid.SetColumn(t2, 2);
            tiles.Children.Add(t2);

            stack.Children.Add(tiles);
            card.Child = stack;
            return card;
        }

        private Border CreateStatTile(Color bg, Color border)
        {
            Border b = new Border();
            b.Background = ThemePalette.B(bg);
            b.BorderBrush = ThemePalette.B(border);
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(11);
            b.Padding = new Thickness(11, 9, 11, 9);
            return b;
        }

        private Border BuildRoiSparklineCard(GlobalAnalytics ga)
        {
            Border card = CreateCardShell(false);
            StackPanel stack = new StackPanel();

            Color titleFg = _pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249);
            Color mutedFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184);

            Grid hdr = new Grid();
            TextBlock title = MakeText(L10n.T("30-Day Unified Ledger & 7d Trend", "近 30 天全平台总账 & 7 日趋势"), UiFonts.Display, 13.5, FontWeights.SemiBold, titleFg);
            title.HorizontalAlignment = HorizontalAlignment.Left;
            title.VerticalAlignment = VerticalAlignment.Center;
            hdr.Children.Add(title);

            bool profitable = ga.RoiMultiplier >= 1.0;
            Color roiBg = profitable
                ? (_pal.IsLight ? Color.FromRgb(236, 253, 245) : Color.FromArgb(45, 16, 185, 129))
                : (_pal.IsLight ? Color.FromRgb(255, 251, 235) : Color.FromArgb(45, 245, 158, 11));
            Color roiFg = profitable
                ? (_pal.IsLight ? Color.FromRgb(4, 120, 87) : Color.FromRgb(110, 231, 183))
                : (_pal.IsLight ? Color.FromRgb(180, 83, 9) : Color.FromRgb(252, 211, 77));
            string roiText = L10n.IsZh
                ? string.Format(CultureInfo.InvariantCulture, "回本 {0:0.0}x", ga.RoiMultiplier)
                : string.Format(CultureInfo.InvariantCulture, "{0:0.0}x ROI", ga.RoiMultiplier);
            Border roiPill = CreatePillTag(roiText, roiBg, roiFg, true);
            roiPill.HorizontalAlignment = HorizontalAlignment.Right;
            if (ga.PaygApi30dCostUsd > 0.01)
            {
                double subVal = ga.Subscription30dCostUsd > 0.0 ? ga.Subscription30dCostUsd : Math.Max(0.0, ga.Rolling30dCostUsd - ga.PaygApi30dCostUsd);
                roiPill.ToolTip = L10n.IsZh
                    ? string.Format(CultureInfo.InvariantCulture, "订阅池等效 {0} / 月费 {1}（已剔除按量 API {2}）", TokenFormatter.FormatUsd(subVal), TokenFormatter.FormatUsd(ga.MonthlyPlanTotalUsd), TokenFormatter.FormatUsd(ga.PaygApi30dCostUsd))
                    : string.Format(CultureInfo.InvariantCulture, "Plan pools {0} / {1} plan (excludes {2} pay-as-you-go API)", TokenFormatter.FormatUsd(subVal), TokenFormatter.FormatUsd(ga.MonthlyPlanTotalUsd), TokenFormatter.FormatUsd(ga.PaygApi30dCostUsd));
            }
            hdr.Children.Add(roiPill);
            stack.Children.Add(hdr);

            StackPanel heroRow = new StackPanel();
            heroRow.Orientation = Orientation.Horizontal;
            heroRow.Margin = new Thickness(0, 6, 0, 0);

            TextBlock usdTb = MakeText(TokenFormatter.FormatUsd(ga.Rolling30dCostUsd), UiFonts.Numeric, 21.0, FontWeights.SemiBold, titleFg);
            usdTb.VerticalAlignment = VerticalAlignment.Bottom;
            heroRow.Children.Add(usdTb);

            TextBlock subTb = MakeText(
                L10n.IsZh
                    ? string.Format(CultureInfo.InvariantCulture, "  月费基数 {0} · {1} tokens", TokenFormatter.FormatUsd(ga.MonthlyPlanTotalUsd), TokenFormatter.FormatTokens(ga.Rolling30dTokens))
                    : string.Format(CultureInfo.InvariantCulture, "  Plan {0} · {1} tokens", TokenFormatter.FormatUsd(ga.MonthlyPlanTotalUsd), TokenFormatter.FormatTokens(ga.Rolling30dTokens)),
                UiFonts.Main, 10.4, FontWeights.Normal, mutedFg);
            subTb.VerticalAlignment = VerticalAlignment.Bottom;
            subTb.Margin = new Thickness(0, 0, 0, 3);
            heroRow.Children.Add(subTb);
            stack.Children.Add(heroRow);

            Color sparkAccent = Color.FromRgb(124, 58, 237);
            SparklineView spark = new SparklineView(ga.Daily7d, sparkAccent, _pal, 46.0);
            stack.Children.Add(spark);

            if (ga.Channels != null && ga.Channels.Count > 0)
            {
                UIElement mix = BuildChannelMixSection(ga.Channels);
                if (mix != null) stack.Children.Add(mix);
            }

            card.Child = stack;
            return card;
        }

        private UIElement BuildChannelMixSection(List<ChannelBreakdown> channels)
        {
            double totalCost = 0.0;
            for (int i = 0; i < channels.Count; i++) totalCost += channels[i].CostUsd30d;
            if (totalCost <= 0.001) return null;

            StackPanel wrap = new StackPanel();
            wrap.Margin = new Thickness(0, 9, 0, 0);

            Grid bar = new Grid();
            bar.Height = 6;
            for (int i = 0; i < channels.Count; i++)
            {
                double frac = channels[i].CostUsd30d / totalCost;
                if (frac < 0.015) continue;
                ColumnDefinition cd = new ColumnDefinition();
                cd.Width = new GridLength(frac, GridUnitType.Star);
                bar.ColumnDefinitions.Add(cd);

                Border seg = new Border();
                seg.CornerRadius = new CornerRadius(3);
                seg.Margin = new Thickness(bar.Children.Count == 0 ? 0 : 2, 0, 0, 0);
                seg.Background = ThemePalette.B(ThemePalette.SafeParseColor(channels[i].AccentHex, Color.FromRgb(100, 116, 139)));
                seg.ToolTip = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: {1} ({2:0.#}%) · {3} tokens",
                    channels[i].DisplayName,
                    TokenFormatter.FormatUsd(channels[i].CostUsd30d),
                    frac * 100.0,
                    TokenFormatter.FormatTokens(channels[i].Tokens30d));
                Grid.SetColumn(seg, bar.ColumnDefinitions.Count - 1);
                bar.Children.Add(seg);
            }
            wrap.Children.Add(bar);

            WrapPanel legend = new WrapPanel();
            legend.Margin = new Thickness(0, 6, 0, 0);
            Color legFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184);
            for (int i = 0; i < Math.Min(4, channels.Count); i++)
            {
                double pct = (channels[i].CostUsd30d / totalCost) * 100.0;
                StackPanel item = new StackPanel();
                item.Orientation = Orientation.Horizontal;
                item.Margin = new Thickness(0, 0, 10, 0);

                Ellipse dot = new Ellipse();
                dot.Width = 6;
                dot.Height = 6;
                dot.Fill = ThemePalette.B(ThemePalette.SafeParseColor(channels[i].AccentHex, Color.FromRgb(100, 116, 139)));
                dot.Margin = new Thickness(0, 0, 4, 0);
                dot.VerticalAlignment = VerticalAlignment.Center;
                item.Children.Add(dot);

                string shortLbl = channels[i].DisplayName;
                if (shortLbl == "Claude (反重力)") shortLbl = "Claude池";
                TextBlock tb = MakeText(
                    string.Format(CultureInfo.InvariantCulture, "{0} {1:0.#}%", shortLbl, pct),
                    UiFonts.Main, 9.8, FontWeights.Normal, legFg);
                item.Children.Add(tb);
                legend.Children.Add(item);
            }
            wrap.Children.Add(legend);
            return wrap;
        }

        private Grid BuildStatsSubViewBar()
        {
            Grid g = new Grid();
            g.Margin = new Thickness(4, 1, 2, 7);

            Color mutedFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184);
            TextBlock lbl = MakeText(
                _statsGroupByModel
                    ? L10n.T("Unified by Model Family", "按模型家族合并（跨渠道汇总）")
                    : L10n.T("Breakdown by Source", "按订阅与工具来源拆分"),
                UiFonts.Main, 10.6, FontWeights.Medium, mutedFg);
            lbl.HorizontalAlignment = HorizontalAlignment.Left;
            lbl.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(lbl);

            Border track = new Border();
            track.CornerRadius = new CornerRadius(8);
            track.Padding = new Thickness(2);
            track.HorizontalAlignment = HorizontalAlignment.Right;
            track.Background = ThemePalette.B(_pal.IsLight ? Color.FromRgb(229, 234, 244) : Color.FromRgb(36, 41, 54));

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.Children.Add(CreateSubModeBtn(L10n.T("Source", "按来源"), !_statsGroupByModel, delegate { SetStatsGroupByModel(false); }));
            row.Children.Add(CreateSubModeBtn(L10n.T("Model", "按模型"), _statsGroupByModel, delegate { SetStatsGroupByModel(true); }));
            track.Child = row;
            g.Children.Add(track);
            return g;
        }

        private Button CreateSubModeBtn(string text, bool active, Action onClick)
        {
            Button b = new Button();
            b.Content = text;
            b.FontFamily = UiFonts.Main;
            b.FontSize = 10.2;
            b.Padding = new Thickness(8, 2, 8, 2.5);
            b.Cursor = Cursors.Hand;
            b.BorderThickness = new Thickness(0);
            b.FocusVisualStyle = null;
            b.Background = active
                ? ThemePalette.B(_pal.IsLight ? Colors.White : Color.FromRgb(56, 63, 82))
                : Brushes.Transparent;
            b.Foreground = ThemePalette.B(active
                ? (_pal.IsLight ? Color.FromRgb(15, 23, 42) : Colors.White)
                : (_pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184)));
            b.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            b.Template = tpl;
            b.Click += delegate(object s, RoutedEventArgs e) { onClick(); };
            return b;
        }

        private Border BuildExtraChannelCard(ChannelBreakdown ch, string iconId)
        {
            Color accent = ThemePalette.SafeParseColor(ch.AccentHex, Color.FromRgb(100, 116, 139));
            Border card = CreateCardShell(false);
            StackPanel stack = new StackPanel();

            Grid hdr = new Grid();
            ColumnDefinition h0 = new ColumnDefinition(); h0.Width = GridLength.Auto;
            ColumnDefinition h1 = new ColumnDefinition(); h1.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition h2 = new ColumnDefinition(); h2.Width = GridLength.Auto;
            hdr.ColumnDefinitions.Add(h0); hdr.ColumnDefinitions.Add(h1); hdr.ColumnDefinitions.Add(h2);

            FrameworkElement logo = Icons.CreateProviderLogo(iconId, 17, _pal.IsLight);
            logo.Margin = new Thickness(0, 0, 8, 0);
            logo.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(logo, 0);
            hdr.Children.Add(logo);

            StackPanel titleWrap = new StackPanel();
            titleWrap.Orientation = Orientation.Horizontal;
            titleWrap.VerticalAlignment = VerticalAlignment.Center;
            titleWrap.Children.Add(MakeText(ch.DisplayName, UiFonts.Display, 13.8, FontWeights.SemiBold,
                _pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249)));
            if (!string.IsNullOrEmpty(ch.Subtitle))
            {
                TextBlock sub = MakeText(" · " + ch.Subtitle, UiFonts.Main, 10.6, FontWeights.Normal,
                    _pal.IsLight ? Color.FromRgb(120, 132, 152) : Color.FromRgb(148, 163, 184));
                sub.VerticalAlignment = VerticalAlignment.Center;
                titleWrap.Children.Add(sub);
            }
            Grid.SetColumn(titleWrap, 1);
            hdr.Children.Add(titleWrap);

            Border pill = CreatePillTag(
                TokenFormatter.FormatTokens(ch.Tokens30d) + " /30d",
                _pal.IsLight ? Color.FromArgb(22, accent.R, accent.G, accent.B) : Color.FromArgb(40, accent.R, accent.G, accent.B),
                accent, true);
            Grid.SetColumn(pill, 2);
            hdr.Children.Add(pill);
            stack.Children.Add(hdr);

            Grid tiles = new Grid();
            tiles.Margin = new Thickness(0, 10, 0, 0);
            ColumnDefinition c0 = new ColumnDefinition(); c0.Width = new GridLength(1.06, GridUnitType.Star);
            ColumnDefinition c1 = new ColumnDefinition(); c1.Width = new GridLength(8);
            ColumnDefinition c2 = new ColumnDefinition(); c2.Width = new GridLength(0.94, GridUnitType.Star);
            tiles.ColumnDefinitions.Add(c0); tiles.ColumnDefinitions.Add(c1); tiles.ColumnDefinitions.Add(c2);

            Color tileBg = _pal.IsLight ? Color.FromRgb(246, 248, 252) : Color.FromRgb(43, 48, 64);
            Color tileBorder = _pal.IsLight ? Color.FromRgb(234, 238, 246) : Color.FromRgb(56, 62, 80);
            Color titleFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184);
            Color heroFg = _pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249);
            Color subFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(156, 163, 175);

            Border t1 = CreateStatTile(tileBg, tileBorder);
            StackPanel s1 = new StackPanel();
            s1.Children.Add(MakeText(L10n.T("7-Day API-Equiv Cost", "近 7 天等效费用"), UiFonts.Main, 10.6, FontWeights.Normal, titleFg));
            TextBlock b1 = MakeText(ch.Tokens7d > 0 ? TokenFormatter.FormatUsd(ch.CostUsd7d) : "$0", UiFonts.Numeric, 18.0, FontWeights.SemiBold, heroFg);
            b1.Margin = new Thickness(0, 2, 0, 3);
            s1.Children.Add(b1);
            if (ch.Tokens7d > 0)
            {
                s1.Children.Add(MakeText(
                    L10n.IsZh
                        ? string.Format(CultureInfo.InvariantCulture, "共 {0} · 缓存命中 {1:0}%", TokenFormatter.FormatTokens(ch.Tokens7d), Math.Round(ch.GetCacheHitPercent7d()))
                        : string.Format(CultureInfo.InvariantCulture, "{0} · {1:0}% cache hit", TokenFormatter.FormatTokens(ch.Tokens7d), Math.Round(ch.GetCacheHitPercent7d())),
                    UiFonts.Main, 9.9, FontWeights.Normal, subFg));
            }
            else
            {
                s1.Children.Add(MakeText(L10n.T("No calls in last 7d", "近 7 天暂无调用"), UiFonts.Main, 9.9, FontWeights.Normal, subFg));
            }
            t1.Child = s1;
            Grid.SetColumn(t1, 0);
            tiles.Children.Add(t1);

            Border t2 = CreateStatTile(tileBg, tileBorder);
            StackPanel s2 = new StackPanel();
            s2.Children.Add(MakeText(L10n.T("30-Day Cumulative", "近 30 天累计"), UiFonts.Main, 10.6, FontWeights.Normal, titleFg));
            TextBlock b2 = MakeText(TokenFormatter.FormatUsd(ch.CostUsd30d), UiFonts.Numeric, 18.0, FontWeights.SemiBold, accent);
            b2.Margin = new Thickness(0, 2, 0, 3);
            s2.Children.Add(b2);
            TextBlock reqTb = MakeText(
                L10n.IsZh
                    ? string.Format("{0} 次请求 · 独立计费", ch.TurnCount30d)
                    : string.Format(CultureInfo.InvariantCulture, "{0} turns · Direct", ch.TurnCount30d),
                UiFonts.Main, 9.8, FontWeights.Normal, subFg);
            reqTb.TextWrapping = TextWrapping.Wrap;
            s2.Children.Add(reqTb);
            t2.Child = s2;
            Grid.SetColumn(t2, 2);
            tiles.Children.Add(t2);

            stack.Children.Add(tiles);
            card.Child = stack;
            return card;
        }

        private Border BuildModelFamilyCard(ModelFamilySummary fam)
        {
            Color accent = ThemePalette.SafeParseColor(fam.AccentHex, Color.FromRgb(100, 116, 139));
            Border card = CreateCardShell(false);
            StackPanel stack = new StackPanel();

            Grid hdr = new Grid();
            ColumnDefinition h0 = new ColumnDefinition(); h0.Width = GridLength.Auto;
            ColumnDefinition h1 = new ColumnDefinition(); h1.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition h2 = new ColumnDefinition(); h2.Width = GridLength.Auto;
            hdr.ColumnDefinitions.Add(h0); hdr.ColumnDefinitions.Add(h1); hdr.ColumnDefinitions.Add(h2);

            FrameworkElement logo = Icons.CreateProviderLogo(fam.IconId, 17, _pal.IsLight);
            logo.Margin = new Thickness(0, 0, 8, 0);
            logo.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(logo, 0);
            hdr.Children.Add(logo);

            StackPanel nameCol = new StackPanel();
            nameCol.VerticalAlignment = VerticalAlignment.Center;
            nameCol.Children.Add(MakeText(fam.DisplayName, UiFonts.Display, 13.8, FontWeights.SemiBold,
                _pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249)));
            if (!string.IsNullOrEmpty(fam.SourcesLabel))
            {
                nameCol.Children.Add(MakeText(L10n.T("Sources: ", "来源：") + fam.SourcesLabel, UiFonts.Main, 9.8, FontWeights.Normal,
                    _pal.IsLight ? Color.FromRgb(120, 132, 152) : Color.FromRgb(148, 163, 184)));
            }
            Grid.SetColumn(nameCol, 1);
            hdr.Children.Add(nameCol);

            Border pill = CreatePillTag(
                TokenFormatter.FormatTokens(fam.Tokens30d) + " /30d",
                _pal.IsLight ? Color.FromArgb(22, accent.R, accent.G, accent.B) : Color.FromArgb(40, accent.R, accent.G, accent.B),
                accent, true);
            Grid.SetColumn(pill, 2);
            hdr.Children.Add(pill);
            stack.Children.Add(hdr);

            Grid tiles = new Grid();
            tiles.Margin = new Thickness(0, 10, 0, 0);
            ColumnDefinition c0 = new ColumnDefinition(); c0.Width = new GridLength(1.06, GridUnitType.Star);
            ColumnDefinition c1 = new ColumnDefinition(); c1.Width = new GridLength(8);
            ColumnDefinition c2 = new ColumnDefinition(); c2.Width = new GridLength(0.94, GridUnitType.Star);
            tiles.ColumnDefinitions.Add(c0); tiles.ColumnDefinitions.Add(c1); tiles.ColumnDefinitions.Add(c2);

            Color tileBg = _pal.IsLight ? Color.FromRgb(246, 248, 252) : Color.FromRgb(43, 48, 64);
            Color tileBorder = _pal.IsLight ? Color.FromRgb(234, 238, 246) : Color.FromRgb(56, 62, 80);
            Color titleFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184);
            Color heroFg = _pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249);
            Color subFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(156, 163, 175);

            Border t1 = CreateStatTile(tileBg, tileBorder);
            StackPanel s1 = new StackPanel();
            s1.Children.Add(MakeText(L10n.T("7-Day Combined", "近 7 天合并费用"), UiFonts.Main, 10.6, FontWeights.Normal, titleFg));
            TextBlock b1 = MakeText(TokenFormatter.FormatUsd(fam.CostUsd7d), UiFonts.Numeric, 18.5, FontWeights.SemiBold, heroFg);
            b1.Margin = new Thickness(0, 2, 0, 3);
            s1.Children.Add(b1);
            s1.Children.Add(MakeText(
                L10n.IsZh
                    ? string.Format(CultureInfo.InvariantCulture, "{0} · 缓存 {1:0}%", TokenFormatter.FormatTokens(fam.Tokens7d), Math.Round(fam.GetCacheHitPercent7d()))
                    : string.Format(CultureInfo.InvariantCulture, "{0} · {1:0}% cache", TokenFormatter.FormatTokens(fam.Tokens7d), Math.Round(fam.GetCacheHitPercent7d())),
                UiFonts.Main, 9.9, FontWeights.Normal, subFg));
            t1.Child = s1;
            Grid.SetColumn(t1, 0);
            tiles.Children.Add(t1);

            Border t2 = CreateStatTile(tileBg, tileBorder);
            StackPanel s2 = new StackPanel();
            s2.Children.Add(MakeText(L10n.T("30-Day Value", "近 30 天合并价值"), UiFonts.Main, 10.6, FontWeights.Normal, titleFg));
            TextBlock b2 = MakeText(TokenFormatter.FormatUsd(fam.CostUsd30d), UiFonts.Numeric, 18.5, FontWeights.SemiBold, accent);
            b2.Margin = new Thickness(0, 2, 0, 3);
            s2.Children.Add(b2);
            s2.Children.Add(MakeText(
                L10n.IsZh
                    ? string.Format("累计 {0} tokens", TokenFormatter.FormatTokens(fam.Tokens30d))
                    : string.Format(CultureInfo.InvariantCulture, "{0} total tokens", TokenFormatter.FormatTokens(fam.Tokens30d)),
                UiFonts.Main, 9.9, FontWeights.Normal, subFg));
            t2.Child = s2;
            Grid.SetColumn(t2, 2);
            tiles.Children.Add(t2);

            stack.Children.Add(tiles);
            card.Child = stack;
            return card;
        }

        private Border BuildTopBurnersCard(List<SessionBurner> burners)
        {
            Border card = CreateCardShell(true);
            StackPanel stack = new StackPanel();

            Color titleFg = _pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249);
            Color mutedFg = _pal.IsLight ? Color.FromRgb(120, 132, 152) : Color.FromRgb(148, 163, 184);

            Grid hdr = new Grid();
            hdr.Margin = new Thickness(0, 0, 0, 8);
            TextBlock title = MakeText(L10n.T("Top 3 Session Burners (7d)", "本周吞金兽 Top 3"), UiFonts.Display, 13.5, FontWeights.SemiBold, titleFg);
            title.HorizontalAlignment = HorizontalAlignment.Left;
            hdr.Children.Add(title);

            TextBlock hint = MakeText(L10n.T("By API-equiv cost", "按近 7 日等效费用"), UiFonts.Main, 10.2, FontWeights.Normal, mutedFg);
            hint.HorizontalAlignment = HorizontalAlignment.Right;
            hint.VerticalAlignment = VerticalAlignment.Center;
            hdr.Children.Add(hint);
            stack.Children.Add(hdr);

            for (int i = 0; i < burners.Count; i++)
            {
                SessionBurner b = burners[i];
                Grid row = new Grid();
                row.Margin = new Thickness(0, i == 0 ? 0 : 7, 0, 0);

                ColumnDefinition c0 = new ColumnDefinition(); c0.Width = GridLength.Auto;
                ColumnDefinition c1 = new ColumnDefinition(); c1.Width = GridLength.Auto;
                ColumnDefinition c2 = new ColumnDefinition(); c2.Width = new GridLength(1, GridUnitType.Star);
                ColumnDefinition c3 = new ColumnDefinition(); c3.Width = GridLength.Auto;
                row.ColumnDefinitions.Add(c0);
                row.ColumnDefinitions.Add(c1);
                row.ColumnDefinitions.Add(c2);
                row.ColumnDefinitions.Add(c3);

                Border rank = new Border();
                rank.Width = 17;
                rank.Height = 17;
                rank.CornerRadius = new CornerRadius(5);
                rank.Margin = new Thickness(0, 0, 7, 0);
                rank.VerticalAlignment = VerticalAlignment.Center;
                rank.Background = ThemePalette.B(i == 0
                    ? (_pal.IsLight ? Color.FromRgb(254, 243, 199) : Color.FromArgb(55, 245, 158, 11))
                    : (_pal.IsLight ? Color.FromRgb(241, 245, 249) : Color.FromRgb(48, 54, 70)));
                TextBlock rNum = MakeText((i + 1).ToString(CultureInfo.InvariantCulture), UiFonts.Numeric, 10.2, FontWeights.Bold,
                    i == 0 ? (_pal.IsLight ? Color.FromRgb(180, 83, 9) : Color.FromRgb(252, 211, 77)) : mutedFg);
                rNum.HorizontalAlignment = HorizontalAlignment.Center;
                rNum.VerticalAlignment = VerticalAlignment.Center;
                rank.Child = rNum;
                Grid.SetColumn(rank, 0);
                row.Children.Add(rank);

                FrameworkElement ico = Icons.CreateProviderLogo(b.ProviderId, 14, _pal.IsLight);
                ico.Margin = new Thickness(0, 0, 6, 0);
                ico.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(ico, 1);
                row.Children.Add(ico);

                StackPanel mid = new StackPanel();
                mid.Orientation = Orientation.Horizontal;
                mid.VerticalAlignment = VerticalAlignment.Center;
                mid.Margin = new Thickness(0, 0, 6, 0);

                TextBlock nameTb = MakeText(b.Title, UiFonts.Main, 11.4, FontWeights.Medium, titleFg);
                nameTb.TextTrimming = TextTrimming.CharacterEllipsis;
                nameTb.MaxWidth = b.HasContextBloat ? 128 : 185;
                nameTb.VerticalAlignment = VerticalAlignment.Center;
                mid.Children.Add(nameTb);

                if (b.HasContextBloat)
                {
                    Border bloat = CreatePillTag(
                        L10n.T("Heavy Ctx", "长上下文"),
                        _pal.IsLight ? Color.FromRgb(255, 247, 237) : Color.FromArgb(45, 249, 115, 22),
                        _pal.IsLight ? Color.FromRgb(194, 65, 12) : Color.FromRgb(253, 186, 116),
                        false);
                    bloat.Margin = new Thickness(5, 0, 0, 0);
                    bloat.Padding = new Thickness(5, 1, 5, 1.5);
                    bloat.ToolTip = L10n.IsZh
                        ? string.Format("单轮峰值上下文达 {0} tokens，建议 /compact 或开新会话省额度", TokenFormatter.FormatTokens(b.MaxContextTokens))
                        : string.Format(CultureInfo.InvariantCulture, "Peak context reached {0} tokens — consider /compact or a fresh session", TokenFormatter.FormatTokens(b.MaxContextTokens));
                    mid.Children.Add(bloat);
                }
                Grid.SetColumn(mid, 2);
                row.Children.Add(mid);

                TextBlock costTb = new TextBlock();
                costTb.HorizontalAlignment = HorizontalAlignment.Right;
                costTb.VerticalAlignment = VerticalAlignment.Center;
                costTb.Inlines.Add(MakeRun(TokenFormatter.FormatUsd(b.EquivalentCostUsd), UiFonts.Numeric, 12.0, FontWeights.SemiBold, titleFg));
                costTb.Inlines.Add(MakeRun(" · " + TokenFormatter.FormatTokens(b.TotalTokens), UiFonts.Numeric, 10.2, FontWeights.Normal, mutedFg));
                Grid.SetColumn(costTb, 3);
                row.Children.Add(costTb);

                stack.Children.Add(row);
            }

            card.Child = stack;
            return card;
        }

        private Grid BuildStatsDisclaimerBar()
        {
            Grid g = new Grid();
            g.Margin = new Thickness(4, 9, 4, 0);

            Color mutedFg = _pal.IsLight ? Color.FromRgb(120, 132, 152) : Color.FromRgb(148, 163, 184);
            TextBlock note = MakeText(L10n.T("Local logs · Customizable pricing", "基于本机日志 · 可自定义单价与月费"), UiFonts.Main, 10.0, FontWeights.Normal, mutedFg);
            note.HorizontalAlignment = HorizontalAlignment.Left;
            note.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(note);

            StackPanel links = new StackPanel();
            links.Orientation = Orientation.Horizontal;
            links.HorizontalAlignment = HorizontalAlignment.Right;
            links.VerticalAlignment = VerticalAlignment.Center;

            TextBlock shareLink = MakeText(L10n.T("Share Card ↗", "战报卡 ↗"), UiFonts.Main, 10.4, FontWeights.SemiBold,
                _pal.IsLight ? Color.FromRgb(109, 40, 217) : Color.FromRgb(196, 181, 253));
            shareLink.Cursor = Cursors.Hand;
            shareLink.Margin = new Thickness(0, 0, 10, 0);
            shareLink.ToolTip = L10n.T("Export privacy-safe 30-day ROI Burn Card PNG", "一键导出隐私脱敏的 30 天算力回本战报卡 PNG");
            shareLink.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (ExportCardRequested != null) ExportCardRequested();
            };
            links.Children.Add(shareLink);

            TextBlock link = MakeText(L10n.T("Pricing ↗", "编辑配置 ↗"), UiFonts.Main, 10.4, FontWeights.Medium,
                _pal.IsLight ? Color.FromRgb(37, 99, 235) : Color.FromRgb(96, 165, 250));
            link.Cursor = Cursors.Hand;
            link.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                try
                {
                    PricingConfig.LoadOrCreate();
                    using (Process proc = Process.Start("notepad.exe", "\"" + PricingConfig.PricingFilePath + "\""))
                    {
                    }
                }
                catch
                {
                }
            };
            links.Children.Add(link);

            g.Children.Add(links);
            return g;
        }

        private Grid BuildProviderHeader(ProviderQuota p, Border rightBadge)
        {
            Grid header = new Grid();
            ColumnDefinition h0 = new ColumnDefinition(); h0.Width = GridLength.Auto;
            ColumnDefinition h1 = new ColumnDefinition(); h1.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition h2 = new ColumnDefinition(); h2.Width = GridLength.Auto;
            header.ColumnDefinitions.Add(h0);
            header.ColumnDefinitions.Add(h1);
            header.ColumnDefinitions.Add(h2);

            FrameworkElement logo = Icons.CreateProviderLogo(p.Id, 18, _pal.IsLight);
            logo.Margin = new Thickness(0, 0, 8, 0);
            logo.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(logo, 0);
            header.Children.Add(logo);

            TextBlock name = new TextBlock();
            name.Text = p.DisplayName;
            name.FontFamily = UiFonts.Display;
            name.FontSize = 14;
            name.FontWeight = FontWeights.SemiBold;
            name.Foreground = ThemePalette.B(_pal.IsLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249));
            name.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(name, 1);
            header.Children.Add(name);

            if (rightBadge != null)
            {
                Grid.SetColumn(rightBadge, 2);
                header.Children.Add(rightBadge);
            }
            return header;
        }

        private Border BuildCardPillTag(ProviderQuota p)
        {
            if (p.HasData && p.IsCached)
            {
                return CreatePillTag(
                    TimeFormatter.FormatCacheBadge(p.FetchedAtUnix),
                    _pal.IsLight ? Color.FromRgb(254, 243, 199) : Color.FromArgb(45, 245, 158, 11),
                    _pal.IsLight ? Color.FromRgb(180, 83, 9) : Color.FromRgb(252, 211, 77),
                    false);
            }
            string tag = L10n.LocalizePoolTag(p.Id, p.PoolTag);
            if (string.IsNullOrEmpty(tag)) return null;

            Color bg;
            Color fg;
            if (p.Id == "codex")
            {
                bg = _pal.IsLight ? Color.FromRgb(236, 253, 245) : Color.FromArgb(40, 16, 185, 129);
                fg = _pal.IsLight ? Color.FromRgb(4, 120, 87) : Color.FromRgb(110, 231, 183);
            }
            else if (p.Id == "antigravity")
            {
                bg = _pal.IsLight ? Color.FromRgb(245, 243, 255) : Color.FromArgb(42, 139, 92, 246);
                fg = _pal.IsLight ? Color.FromRgb(109, 40, 217) : Color.FromRgb(196, 181, 253);
            }
            else
            {
                bg = _pal.IsLight ? Color.FromRgb(255, 247, 237) : Color.FromArgb(42, 234, 88, 12);
                fg = _pal.IsLight ? Color.FromRgb(194, 65, 12) : Color.FromRgb(253, 186, 116);
            }
            return CreatePillTag(tag, bg, fg, false);
        }

        private Border CreatePillTag(string text, Color bg, Color fg, bool numericFont)
        {
            Border b = new Border();
            b.Background = ThemePalette.B(bg);
            b.CornerRadius = new CornerRadius(10);
            b.Padding = new Thickness(8, 2, 8, 2.5);
            b.VerticalAlignment = VerticalAlignment.Center;
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontFamily = numericFont ? UiFonts.Numeric : UiFonts.Main;
            tb.FontSize = numericFont ? 11.0 : 10.5;
            tb.FontWeight = FontWeights.Medium;
            tb.Foreground = ThemePalette.B(fg);
            b.Child = tb;
            return b;
        }

        private Border BuildLowQuotaAlert(QuotaWindow neck, QuotaWindow other)
        {
            if (neck == null) return null;
            int sev = ThemePalette.Severity(neck.RemainingPercent);
            if (sev == 0) return null;

            string limitName = neck.WindowMinutes >= 1440 ? L10n.T("7-day cap", "周限额") : L10n.T("5-hour cap", "5 小时限额");
            string text = L10n.IsZh
                ? string.Format("{0}仅剩 {1}", limitName, TimeFormatter.FormatPercent(neck.RemainingPercent))
                : string.Format(CultureInfo.InvariantCulture, "{0} down to {1}", limitName, TimeFormatter.FormatPercent(neck.RemainingPercent));
            if (neck.HasResetTime && neck.ResetAtUnix > 0)
            {
                string when = TimeFormatter.FormatResetDisplay(neck.ResetAtUnix, neck.WindowMinutes);
                int paren = when.IndexOf(" (", StringComparison.Ordinal);
                if (paren > 0) when = when.Substring(0, paren);
                text += L10n.IsZh ? (" · " + when + " 恢复") : (" · resets " + when);
            }

            Color bg;
            Color border;
            Color fg;
            if (sev == 2)
            {
                bg = _pal.IsLight ? Color.FromRgb(254, 242, 242) : Color.FromArgb(45, 239, 68, 68);
                border = _pal.IsLight ? Color.FromRgb(254, 202, 202) : Color.FromArgb(80, 239, 68, 68);
                fg = _pal.IsLight ? Color.FromRgb(220, 38, 38) : Color.FromRgb(252, 165, 165);
            }
            else
            {
                bg = _pal.IsLight ? Color.FromRgb(255, 251, 235) : Color.FromArgb(45, 245, 158, 11);
                border = _pal.IsLight ? Color.FromRgb(253, 230, 138) : Color.FromArgb(80, 245, 158, 11);
                fg = _pal.IsLight ? Color.FromRgb(180, 83, 9) : Color.FromRgb(252, 211, 77);
            }

            Border b = new Border();
            b.CornerRadius = new CornerRadius(9);
            b.Background = ThemePalette.B(bg);
            b.BorderBrush = ThemePalette.B(border);
            b.BorderThickness = new Thickness(1);
            b.Padding = new Thickness(9, 5, 9, 5.5);
            b.Margin = new Thickness(0, 10, 0, 0);

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.VerticalAlignment = VerticalAlignment.Center;

            Ellipse dot = new Ellipse();
            dot.Width = 5.5;
            dot.Height = 5.5;
            dot.Fill = ThemePalette.B(fg);
            dot.Margin = new Thickness(0, 0, 6, 0);
            dot.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(dot);

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 11.2;
            tb.FontWeight = FontWeights.Medium;
            tb.Foreground = ThemePalette.B(fg);
            row.Children.Add(tb);

            b.Child = row;
            return b;
        }

        private StackPanel BuildRow(QuotaWindow w, bool showRemaining, Color barColor, bool addGap)
        {
            StackPanel sp = new StackPanel();
            sp.Margin = new Thickness(0, 0, 0, addGap ? 11 : 0);

            bool hasPacing = false;
            double timeLeftPct = 0.0;
            double pacingMarkerFrac = 0.0;
            string pacingChipText = "";
            Color pacingBg = Colors.Transparent;
            Color pacingFg = Colors.Transparent;
            string pacingTooltip = "";

            if (w.HasResetTime && w.ResetAtUnix > 0 && w.WindowMinutes > 0)
            {
                long nowUnix = TimeFormatter.NowUnix();
                double totalSec = w.WindowMinutes * 60.0;
                double leftSec = w.ResetAtUnix - nowUnix;
                if (leftSec > 0 && leftSec <= totalSec)
                {
                    hasPacing = true;
                    timeLeftPct = (leftSec / totalSec) * 100.0;
                    pacingMarkerFrac = showRemaining ? (timeLeftPct / 100.0) : ((100.0 - timeLeftPct) / 100.0);

                    double delta = w.RemainingPercent - timeLeftPct;
                    double elapsedHours = (totalSec - leftSec) / 3600.0;
                    string statusLabel;

                    if (w.WindowMinutes >= 9000 && timeLeftPct <= 30.0 && w.RemainingPercent >= 45.0)
                    {
                        statusLabel = L10n.T("Surplus", "可放开用");
                        pacingChipText = statusLabel;
                        pacingBg = _pal.IsLight ? Color.FromRgb(238, 242, 255) : Color.FromArgb(45, 99, 102, 241);
                        pacingFg = _pal.IsLight ? Color.FromRgb(79, 70, 229) : Color.FromRgb(165, 180, 252);
                    }
                    else if (delta >= 10.0)
                    {
                        statusLabel = L10n.T("Relaxed", "宽裕");
                        if (w.WindowMinutes >= 9000) pacingChipText = statusLabel;
                        pacingBg = _pal.IsLight ? Color.FromRgb(236, 253, 245) : Color.FromArgb(42, 16, 185, 129);
                        pacingFg = _pal.IsLight ? Color.FromRgb(4, 120, 87) : Color.FromRgb(110, 231, 183);
                    }
                    else if (delta <= -10.0)
                    {
                        statusLabel = L10n.T("Fast", "偏快");
                        if (w.WindowMinutes >= 9000)
                        {
                            if (w.RemainingPercent <= 2.0)
                            {
                                pacingChipText = L10n.T("Near zero", "即将耗尽");
                            }
                            else if (w.UsedPercent >= 10.0 && elapsedHours >= 2.0)
                            {
                                double runwayHrs = w.RemainingPercent / (w.UsedPercent / elapsedHours);
                                if (runwayHrs < leftSec / 3600.0)
                                {
                                    pacingChipText = runwayHrs >= 24.0
                                        ? (L10n.IsZh
                                            ? string.Format(CultureInfo.InvariantCulture, "约{0:0.#}天见底", runwayHrs / 24.0)
                                            : string.Format(CultureInfo.InvariantCulture, "~{0:0.#}d left", runwayHrs / 24.0))
                                        : (L10n.IsZh
                                            ? string.Format(CultureInfo.InvariantCulture, "约{0:0}h见底", Math.Max(1.0, Math.Round(runwayHrs)))
                                            : string.Format(CultureInfo.InvariantCulture, "~{0:0}h left", Math.Max(1.0, Math.Round(runwayHrs))));
                                }
                                else
                                {
                                    pacingChipText = statusLabel;
                                }
                            }
                            else
                            {
                                pacingChipText = statusLabel;
                            }
                        }
                        pacingBg = _pal.IsLight ? Color.FromRgb(254, 242, 242) : Color.FromArgb(45, 239, 68, 68);
                        pacingFg = _pal.IsLight ? Color.FromRgb(220, 38, 38) : Color.FromRgb(252, 165, 165);
                    }
                    else
                    {
                        statusLabel = L10n.T("On Track", "均衡");
                        if (w.WindowMinutes >= 9000) pacingChipText = statusLabel;
                        pacingBg = _pal.IsLight ? Color.FromRgb(241, 245, 249) : Color.FromRgb(48, 54, 70);
                        pacingFg = _pal.IsLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184);
                    }

                    pacingTooltip = L10n.IsZh
                        ? string.Format(CultureInfo.InvariantCulture, "时间基准线：周期尚余 {0:0}% 时间 · 当前剩余 {1:0.#}%（{2} {3:+0.#;-0.#;0}%）", timeLeftPct, w.RemainingPercent, statusLabel, delta)
                        : string.Format(CultureInfo.InvariantCulture, "Time pace: {0:0}% window left · {1:0.#}% quota left ({2} {3:+0.#;-0.#;0}%)", timeLeftPct, w.RemainingPercent, statusLabel, delta);
                }
            }

            Grid top = new Grid();
            ColumnDefinition tc0 = new ColumnDefinition(); tc0.Width = GridLength.Auto;
            ColumnDefinition tc1 = new ColumnDefinition(); tc1.Width = new GridLength(1, GridUnitType.Star);
            top.ColumnDefinitions.Add(tc0);
            top.ColumnDefinitions.Add(tc1);

            StackPanel leftGroup = new StackPanel();
            leftGroup.Orientation = Orientation.Horizontal;
            leftGroup.HorizontalAlignment = HorizontalAlignment.Left;
            leftGroup.VerticalAlignment = VerticalAlignment.Center;

            TextBlock label = new TextBlock();
            label.Text = w.GetLocalizedLabel();
            label.FontSize = 11.8;
            label.Foreground = ThemePalette.B(_pal.IsLight ? Color.FromRgb(71, 85, 105) : Color.FromRgb(148, 163, 184));
            label.VerticalAlignment = VerticalAlignment.Center;
            leftGroup.Children.Add(label);

            if (!string.IsNullOrEmpty(pacingChipText))
            {
                Border chip = new Border();
                chip.Background = ThemePalette.B(pacingBg);
                chip.CornerRadius = new CornerRadius(5);
                chip.Padding = new Thickness(5, 0.5, 5, 1);
                chip.Margin = new Thickness(5, 0, 0, 0);
                chip.VerticalAlignment = VerticalAlignment.Center;
                TextBlock ct = MakeText(pacingChipText, UiFonts.Main, 9.4, FontWeights.Medium, pacingFg);
                chip.Child = ct;
                leftGroup.Children.Add(chip);
            }
            Grid.SetColumn(leftGroup, 0);
            top.Children.Add(leftGroup);

            double pct = w.GetDisplayPercent(showRemaining);
            TextBlock right = new TextBlock();
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.VerticalAlignment = VerticalAlignment.Center;
            right.Margin = new Thickness(6, 0, 0, 0);
            right.TextTrimming = TextTrimming.CharacterEllipsis;

            Run pctRun = new Run(TimeFormatter.FormatPercent(pct));
            pctRun.FontFamily = UiFonts.Numeric;
            pctRun.FontWeight = FontWeights.SemiBold;
            pctRun.FontSize = 12.6;
            pctRun.Foreground = ThemePalette.B(_pal.SeverityText(w.RemainingPercent));
            barColor = _pal.SeverityAccent(w.RemainingPercent, barColor);
            right.Inlines.Add(pctRun);

            if (w.HasResetTime && w.ResetAtUnix > 0)
            {
                Run resetRun = new Run(" · " + TimeFormatter.FormatResetDisplay(w.ResetAtUnix, w.WindowMinutes));
                resetRun.FontFamily = UiFonts.Main;
                resetRun.FontSize = 10.6;
                resetRun.Foreground = ThemePalette.B(_pal.IsLight ? Color.FromRgb(148, 163, 184) : Color.FromRgb(100, 116, 139));
                right.Inlines.Add(resetRun);
            }
            Grid.SetColumn(right, 1);
            top.Children.Add(right);
            sp.Children.Add(top);

            Grid barHost = new Grid();
            barHost.Height = 10;
            barHost.Margin = new Thickness(0, 3, 0, 0);
            if (!string.IsNullOrEmpty(pacingTooltip)) barHost.ToolTip = pacingTooltip;

            Border track = new Border();
            track.Height = 6;
            track.VerticalAlignment = VerticalAlignment.Center;
            track.CornerRadius = new CornerRadius(3);
            track.Background = ThemePalette.B(_pal.IsLight ? Color.FromRgb(235, 239, 247) : Color.FromRgb(50, 56, 72));

            Border fill = new Border();
            fill.Height = 6;
            fill.VerticalAlignment = VerticalAlignment.Center;
            fill.CornerRadius = new CornerRadius(3);
            fill.Background = ThemePalette.B(barColor);
            fill.HorizontalAlignment = HorizontalAlignment.Left;
            fill.Width = 0;

            barHost.Children.Add(track);
            barHost.Children.Add(fill);

            Border tick = null;
            if (hasPacing)
            {
                tick = new Border();
                tick.Width = 3;
                tick.Height = 10;
                tick.CornerRadius = new CornerRadius(1.5);
                tick.HorizontalAlignment = HorizontalAlignment.Left;
                tick.VerticalAlignment = VerticalAlignment.Center;
                tick.Background = ThemePalette.B(_pal.IsLight ? Color.FromRgb(51, 65, 85) : Color.FromRgb(241, 245, 249));
                tick.BorderBrush = ThemePalette.B(_pal.IsLight ? Colors.White : Color.FromRgb(35, 39, 51));
                tick.BorderThickness = new Thickness(0.7);
                tick.Opacity = 0.82;
                barHost.Children.Add(tick);
            }

            barHost.SizeChanged += delegate(object s, SizeChangedEventArgs e)
            {
                double avail = e.NewSize.Width;
                if (avail > 0)
                {
                    fill.Width = pct > 0.3 ? Math.Max(6.0, avail * pct / 100.0) : 0.0;
                    if (tick != null)
                    {
                        double x = Math.Max(1.0, Math.Min(avail - 4.0, avail * pacingMarkerFrac - 1.5));
                        tick.Margin = new Thickness(x, 0, 0, 0);
                    }
                }
            };

            sp.Children.Add(barHost);
            return sp;
        }

        private static TextBlock MakeText(string text, FontFamily font, double size, FontWeight weight, Color color)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontFamily = font;
            tb.FontSize = size;
            tb.FontWeight = weight;
            tb.Foreground = ThemePalette.B(color);
            return tb;
        }

        private static Run MakeRun(string text, FontFamily font, double size, FontWeight weight, Color color)
        {
            Run r = new Run(text);
            r.FontFamily = font;
            r.FontSize = size;
            r.FontWeight = weight;
            r.Foreground = ThemePalette.B(color);
            return r;
        }

        private Button CreatePillButton(string kind, int column, Grid host, bool rightMargin)
        {
            Button btn = new Button();
            btn.Tag = kind;
            btn.Height = 34;
            btn.FontSize = 11.4;
            btn.FontWeight = FontWeights.Medium;
            btn.Cursor = Cursors.Hand;
            btn.BorderThickness = new Thickness(0);
            btn.Margin = new Thickness(0, 0, rightMargin ? 7 : 0, 0);
            btn.FocusVisualStyle = null;
            TextOptions.SetTextRenderingMode(btn, TextRenderingMode.Grayscale);
            TextOptions.SetTextFormattingMode(btn, TextFormattingMode.Ideal);

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;

            btn.MouseEnter += delegate(object s, MouseEventArgs e) { StyleButton(btn, true); };
            btn.MouseLeave += delegate(object s, MouseEventArgs e) { StyleButton(btn, false); };

            Grid.SetColumn(btn, column);
            host.Children.Add(btn);
            return btn;
        }

        private void StyleButton(Button b, bool hover)
        {
            string kind = b.Tag as string;
            b.Opacity = b.IsEnabled ? 1.0 : 0.6;

            if (kind == "toggle" && _autoStartOn)
            {
                Color bg = _pal.IsLight
                    ? (hover ? Color.FromRgb(206, 226, 255) : Color.FromRgb(224, 236, 255))
                    : (hover ? Color.FromArgb(85, 59, 130, 246) : Color.FromArgb(60, 59, 130, 246));
                Color fg = _pal.IsLight ? Color.FromRgb(29, 78, 216) : Color.FromRgb(147, 197, 253);
                b.Background = ThemePalette.B(bg);
                b.Foreground = ThemePalette.B(fg);
                return;
            }

            if (kind == "danger")
            {
                Color bg = _pal.IsLight
                    ? (hover ? Color.FromRgb(251, 218, 223) : Color.FromRgb(253, 236, 238))
                    : (hover ? Color.FromArgb(80, 239, 68, 68) : Color.FromArgb(52, 239, 68, 68));
                Color fg = _pal.IsLight ? Color.FromRgb(220, 38, 38) : Color.FromRgb(252, 165, 165);
                b.Background = ThemePalette.B(bg);
                b.Foreground = ThemePalette.B(fg);
                return;
            }

            Color normalBg = _pal.IsLight
                ? (hover ? Color.FromRgb(223, 230, 243) : Color.FromRgb(234, 239, 248))
                : (hover ? Color.FromRgb(52, 58, 74) : Color.FromRgb(40, 45, 59));
            Color normalFg = _pal.IsLight
                ? Color.FromRgb(30, 41, 59)
                : Color.FromRgb(226, 232, 240);
            b.Background = ThemePalette.B(normalBg);
            b.Foreground = ThemePalette.B(normalFg);
        }
    }
}
