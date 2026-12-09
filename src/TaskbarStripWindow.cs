using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AIQuotaBar
{
    // Borderless native Windows 11/10 taskbar strip:
    // no boxes/borders, crisp grayscale text drawn directly on the taskbar, native hover highlight.
    public class TaskbarStripWindow : Window
    {
        private readonly Grid _root;
        private readonly StackPanel _itemsPanel;
        private readonly DispatcherTimer _watchTimer;
        private readonly DispatcherTimer _reassertTopmostTimer;
        private QuotaSnapshot _snapshot;
        private AppSettings _settings;
        private ThemePalette _pal;
        private Rect _lastTaskbarRect = Rect.Empty;
        private bool _hiddenForFullscreen;
        private bool _hiddenForAutoHide;

        private bool _hasGap;
        private double _gapLeft;
        private double _gapRight;
        private bool _probing;

        private Win32Helper.WinEventDelegate _winEventProc;
        private IntPtr _winEventHook = IntPtr.Zero;

        private bool _isMouseDown;
        private bool _isDragging;
        private Point _dragStartScreenDip;
        private double _dragStartLeftDip;

        public bool PreviewMode;

        public event Action StripClicked;
        public event Action RefreshRequested;
        public event Action ToggleModeRequested;
        public event Action ToggleLanguageRequested;
        public event Action ExportCardRequested;
        public event Action ResetPositionRequested;
        public event Action HideStripRequested;
        public event Action ExitRequested;
        public event Action<double> PositionChanged;

        public TaskbarStripWindow()
        {
            Title = "AIQuotaBarStrip";
            Height = 48;
            SizeToContent = SizeToContent.Width;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = UiFonts.Main;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            _pal = ThemePalette.ForTaskbar();

            _root = new Grid();
            _itemsPanel = new StackPanel();
            _itemsPanel.Orientation = Orientation.Horizontal;
            _itemsPanel.VerticalAlignment = VerticalAlignment.Center;
            _root.Children.Add(_itemsPanel);
            Content = _root;

            SourceInitialized += delegate(object s, EventArgs e)
            {
                Win32Helper.ApplyToolWindowNoActivate(this);
                if (!PreviewMode)
                {
                    Reposition();
                    Win32Helper.EnsureTopmostNoActivate(this);
                    ProbeGapAsync();
                    _winEventProc = OnForegroundChanged;
                    _winEventHook = Win32Helper.HookForegroundChanges(_winEventProc);
                }
            };

            Loaded += delegate(object s, RoutedEventArgs e)
            {
                if (!PreviewMode)
                {
                    Reposition();
                    Win32Helper.EnsureTopmostNoActivate(this);
                }
            };

            MouseLeftButtonDown += OnMouseLeftDown;
            MouseMove += OnMouseMoveDrag;
            MouseLeftButtonUp += OnMouseLeftUp;
            ContextMenu = BuildContextMenu();

            _reassertTopmostTimer = new DispatcherTimer();
            _reassertTopmostTimer.Interval = TimeSpan.FromMilliseconds(120);
            _reassertTopmostTimer.Tick += delegate(object s, EventArgs e)
            {
                _reassertTopmostTimer.Stop();
                if (!PreviewMode && IsVisible && !_hiddenForFullscreen && !_hiddenForAutoHide)
                {
                    Win32Helper.EnsureTopmostNoActivate(this);
                }
            };

            // Read-only geometry, F11 fullscreen, and auto-hide taskbar watcher (zero cross-process UIA polling).
            _watchTimer = new DispatcherTimer();
            _watchTimer.Interval = TimeSpan.FromSeconds(2);
            _watchTimer.Tick += delegate(object s, EventArgs e)
            {
                if (PreviewMode || _isDragging) return;
                if (_settings != null && !_settings.ShowTaskbarStrip) return;

                bool fullscreen = Win32Helper.IsForegroundFullscreen();
                bool autoHidden = Win32Helper.IsTaskbarCurrentlyHidden();
                if (fullscreen || autoHidden)
                {
                    _hiddenForFullscreen = fullscreen;
                    _hiddenForAutoHide = autoHidden;
                    if (IsVisible) Hide();
                    return;
                }

                if (_hiddenForFullscreen || _hiddenForAutoHide)
                {
                    _hiddenForFullscreen = false;
                    _hiddenForAutoHide = false;
                    Show();
                    Reposition();
                    Win32Helper.EnsureTopmostNoActivate(this);
                }

                if (!IsVisible) return;
                Rect tb = Win32Helper.GetTaskbarRectDip(this);
                if (tb != _lastTaskbarRect)
                {
                    Reposition();
                    if (!HasCustomPosition())
                    {
                        ProbeGapAsync();
                    }
                }
                if (!Win32Helper.IsWindowAboveTaskbar(this))
                {
                    Win32Helper.EnsureTopmostNoActivate(this);
                }
            };
            _watchTimer.Start();
        }

        public void ProbeGapAsync()
        {
            if (_probing || HasCustomPosition()) return;
            _probing = true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                double gl;
                double gr;
                bool ok = TaskbarProbe.TryGetFreeGapDip(out gl, out gr);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _probing = false;
                    bool changed = ok != _hasGap || (ok && (Math.Abs(gl - _gapLeft) > 1.0 || Math.Abs(gr - _gapRight) > 1.0));
                    _hasGap = ok;
                    _gapLeft = gl;
                    _gapRight = gr;
                    if (changed)
                    {
                        RebuildItems();
                        Reposition();
                    }
                }));
            });
        }

        public void Shutdown()
        {
            _watchTimer.Stop();
            _reassertTopmostTimer.Stop();
            if (_winEventHook != IntPtr.Zero)
            {
                Win32Helper.UnhookWinEvent(_winEventHook);
                _winEventHook = IntPtr.Zero;
            }
        }

        private void OnForegroundChanged(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            bool isTaskbar = Win32Helper.IsTaskbarWindow(hwnd);
            bool fullscreen = Win32Helper.IsForegroundFullscreen();
            bool autoHidden = Win32Helper.IsTaskbarCurrentlyHidden();
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_settings != null && !_settings.ShowTaskbarStrip) return;
                if (fullscreen || autoHidden)
                {
                    _hiddenForFullscreen = fullscreen;
                    _hiddenForAutoHide = autoHidden;
                    if (IsVisible) Hide();
                    return;
                }
                if (_hiddenForFullscreen || _hiddenForAutoHide)
                {
                    _hiddenForFullscreen = false;
                    _hiddenForAutoHide = false;
                    Show();
                    Reposition();
                }
                if (isTaskbar && IsVisible)
                {
                    _reassertTopmostTimer.Stop();
                    _reassertTopmostTimer.Start();
                }
            }));
        }

        private void OnMouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            _isMouseDown = true;
            _isDragging = false;
            _dragStartLeftDip = Left;
            _dragStartScreenDip = ToScreenDip(e.GetPosition(this));
            CaptureMouse();
        }

        private void OnMouseMoveDrag(object sender, MouseEventArgs e)
        {
            if (!_isMouseDown || e.LeftButton != MouseButtonState.Pressed) return;
            Point cur = ToScreenDip(e.GetPosition(this));
            double dx = cur.X - _dragStartScreenDip.X;
            if (!_isDragging && Math.Abs(dx) >= 5.0)
            {
                _isDragging = true;
            }
            if (_isDragging)
            {
                double w = ActualWidth > 20 ? ActualWidth : 280;
                Rect r = Win32Helper.GetTaskbarDockRect(this, w, ActualHeight, _dragStartLeftDip + dx);
                Left = r.Left;
            }
        }

        private void OnMouseLeftUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isMouseDown) return;
            _isMouseDown = false;
            if (IsMouseCaptured) ReleaseMouseCapture();
            if (_isDragging)
            {
                _isDragging = false;
                if (PositionChanged != null) PositionChanged(Left);
            }
            else if (StripClicked != null)
            {
                StripClicked();
            }
        }

        private Point ToScreenDip(Point clientDip)
        {
            return new Point(Left + clientDip.X, Top + clientDip.Y);
        }

        public void UpdateData(QuotaSnapshot snapshot, AppSettings settings)
        {
            _snapshot = snapshot;
            _settings = settings;
            _pal = ThemePalette.ForTaskbar();
            ContextMenu = BuildContextMenu();
            RebuildItems();
            if (!PreviewMode) Reposition();
        }

        private bool HasCustomPosition()
        {
            return _settings != null && _settings.CustomLeftDip >= 0.0;
        }

        private void RebuildItems()
        {
            if (_snapshot == null || _settings == null) return;
            List<ProviderQuota> items = _snapshot.GetVisibleProviders(_settings);
            _itemsPanel.Children.Clear();
            if (items.Count == 0)
            {
                _itemsPanel.Children.Add(BuildSetupPill());
            }
            else
            {
                for (int i = 0; i < items.Count; i++)
                {
                    _itemsPanel.Children.Add(BuildItem(items[i], _settings.ShowRemaining, i == items.Count - 1));
                }
            }
            _itemsPanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            UpdateLayout();
        }

        private Border BuildSetupPill()
        {
            Border item = new Border();
            item.CornerRadius = new CornerRadius(4);
            item.Height = 40;
            item.Padding = new Thickness(6, 0, 8, 0);
            item.BorderThickness = new Thickness(1);
            item.VerticalAlignment = VerticalAlignment.Center;
            ApplyHover(item, false);

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.VerticalAlignment = VerticalAlignment.Center;

            FrameworkElement badge = Icons.CreateRingBadge("codex", 100, Color.FromRgb(124, 92, 252), _pal, 24);
            row.Children.Add(badge);

            TextBlock tb = new TextBlock();
            tb.Text = L10n.T("AIQuota Setup", "AI 额度配置");
            tb.FontFamily = UiFonts.Main;
            tb.FontSize = 11.5;
            tb.FontWeight = FontWeights.Medium;
            tb.Foreground = ThemePalette.B(_pal.TextPrimary);
            tb.Margin = new Thickness(6, 0, 0, 0);
            tb.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(tb);

            item.Child = row;
            item.ToolTip = L10n.T("Click to open AIQuotaBar setup", "点击展开 AIQuotaBar 配置说明");
            item.MouseEnter += delegate(object s, MouseEventArgs e) { ApplyHover(item, true); };
            item.MouseLeave += delegate(object s, MouseEventArgs e) { ApplyHover(item, false); };
            return item;
        }

        public void SetHoverPreview(int index)
        {
            if (index < 0 || index >= _itemsPanel.Children.Count) return;
            Border b = _itemsPanel.Children[index] as Border;
            if (b != null) ApplyHover(b, true);
        }

        public Rect GetAnchorRectDip()
        {
            double w = ActualWidth > 20 ? ActualWidth : 280;
            double h = ActualHeight > 10 ? ActualHeight : Height;
            return new Rect(Left, Top, w, h);
        }

        public void Reposition()
        {
            if (PreviewMode) return;
            Rect tb = Win32Helper.GetTaskbarRectDip(this);
            _lastTaskbarRect = tb;
            if (tb.Height > 20 && Math.Abs(Height - tb.Height) > 0.5)
            {
                Height = tb.Height;
            }
            double w = ActualWidth > 20 ? ActualWidth : 246;
            double left = -1.0;
            if (HasCustomPosition())
            {
                left = _settings.CustomLeftDip;
            }
            else if (_hasGap)
            {
                left = _gapLeft + 6.0;
                if (_gapRight > _gapLeft + 40.0 && left + w > _gapRight - 6.0)
                {
                    left = Math.Max(_gapLeft + 2.0, _gapRight - w - 6.0);
                }
            }
            Rect dock = Win32Helper.GetTaskbarDockRect(this, w, Height, left);
            if (Math.Abs(Left - dock.Left) > 0.5) Left = dock.Left;
            if (Math.Abs(Top - dock.Top) > 0.5) Top = dock.Top;
            if (Program.DebugMode)
            {
                WriteLayoutDebug(w, dock);
            }
        }

        private void WriteLayoutDebug(double w, Rect dock)
        {
            try
            {
                System.IO.Directory.CreateDirectory(CacheStore.DataDir);
                string path = System.IO.Path.Combine(CacheStore.DataDir, "layout_debug.txt");
                string info = string.Format(
                    CultureInfo.InvariantCulture,
                    "time={0} left={1:0.#} top={2:0.#} width={3:0.#} height={4:0.#} hasGap={5} gap=({6:0.#},{7:0.#}) above={8}",
                    DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                    dock.Left, dock.Top, w, Height, _hasGap, _gapLeft, _gapRight,
                    Win32Helper.IsWindowAboveTaskbar(this));
                System.IO.File.WriteAllText(path, info);
            }
            catch
            {
            }
        }

        private static Color AccentFor(string id)
        {
            if (id == "codex") return Color.FromRgb(16, 163, 127);
            if (id == "antigravity") return Color.FromRgb(124, 92, 252);
            if (id == "claude_code") return Color.FromRgb(234, 88, 12);
            return Color.FromRgb(217, 119, 87);
        }

        private Border BuildItem(ProviderQuota p, bool showRemaining, bool isLast)
        {
            Border item = new Border();
            item.CornerRadius = new CornerRadius(4);
            item.Height = 40;
            item.Padding = new Thickness(4, 0, 6, 0);
            item.Margin = new Thickness(0, 0, isLast ? 0 : 2, 0);
            item.BorderThickness = new Thickness(1);
            item.VerticalAlignment = VerticalAlignment.Center;
            ApplyHover(item, false);

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.VerticalAlignment = VerticalAlignment.Center;

            // Telemetry-only provider (e.g. native Claude Code local CLI burn without server % cap)
            if (p.IsTelemetryOnly)
            {
                Color ccAccent = AccentFor(p.Id);
                double cachePct = (p.UsageStats != null && p.UsageStats.Weekly != null)
                    ? p.UsageStats.Weekly.GetCacheHitPercent()
                    : 100.0;
                FrameworkElement ccBadge = Icons.CreateRingBadge(p.Id, Math.Max(15.0, cachePct), ccAccent, _pal, 25);
                ccBadge.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(ccBadge);

                StackPanel ccText = new StackPanel();
                ccText.Margin = new Thickness(5, 0, 0, 0);
                ccText.VerticalAlignment = VerticalAlignment.Center;

                double cost7 = (p.UsageStats != null && p.UsageStats.Weekly != null) ? p.UsageStats.Weekly.EquivalentCostUsd : 0.0;
                double cost5 = (p.UsageStats != null && p.UsageStats.FiveHour != null) ? p.UsageStats.FiveHour.EquivalentCostUsd : 0.0;

                TextBlock l1 = new TextBlock();
                l1.FontFamily = UiFonts.Numeric;
                Run rCost = new Run(TokenFormatter.FormatUsd(cost7));
                rCost.FontSize = 13.4;
                rCost.FontWeight = FontWeights.SemiBold;
                rCost.Foreground = ThemePalette.B(_pal.TextPrimary);
                l1.Inlines.Add(rCost);
                Run r7 = new Run(" 7d");
                r7.FontSize = 9.4;
                r7.Foreground = ThemePalette.B(_pal.TextSecondary);
                l1.Inlines.Add(r7);
                ccText.Children.Add(l1);

                TextBlock l2 = new TextBlock();
                l2.FontFamily = UiFonts.Numeric;
                l2.FontSize = 10.0;
                l2.Margin = new Thickness(0, -1, 0, 0);
                l2.Foreground = ThemePalette.B(_pal.TextSecondary);
                l2.Text = cost5 > 0.01 ? ("5h " + TokenFormatter.FormatUsd(cost5)) : "Claude CLI";
                ccText.Children.Add(l2);

                row.Children.Add(ccText);
                item.Child = row;
                AttachItemBehavior(item, p, showRemaining);
                return item;
            }

            double pct = 0.0;
            double remaining = 100.0;
            QuotaWindow neck = p.HasData ? p.GetBottleneck() : null;
            QuotaWindow other = p.GetOtherWindow(neck);
            if (neck != null)
            {
                pct = neck.GetDisplayPercent(showRemaining);
                remaining = neck.RemainingPercent;
            }

            Color ringColor = _pal.SeverityAccent(remaining, AccentFor(p.Id));
            FrameworkElement badge = Icons.CreateRingBadge(p.Id, pct, ringColor, _pal, 25);
            badge.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(badge);

            StackPanel text = new StackPanel();
            text.Margin = new Thickness(5, 0, 0, 0);
            text.VerticalAlignment = VerticalAlignment.Center;

            TextBlock line1 = new TextBlock();
            line1.FontFamily = UiFonts.Numeric;
            Color numFg = neck != null ? _pal.SeverityText(remaining) : _pal.TextPrimary;
            if (neck != null)
            {
                string numOnly = string.Format(CultureInfo.InvariantCulture, "{0:0}", Math.Round(pct));
                Run rNum = new Run(numOnly);
                rNum.FontSize = 13.8;
                rNum.FontWeight = FontWeights.SemiBold;
                rNum.Foreground = ThemePalette.B(numFg);
                line1.Inlines.Add(rNum);

                Run rSym = new Run("%");
                rSym.FontSize = 10.0;
                rSym.FontWeight = FontWeights.Medium;
                rSym.Foreground = ThemePalette.B(Color.FromArgb(190, numFg.R, numFg.G, numFg.B));
                line1.Inlines.Add(rSym);

                if (other != null && neck.WindowMinutes < 1440)
                {
                    Run rTag = new Run(" 5h");
                    rTag.FontSize = 9.8;
                    rTag.Foreground = ThemePalette.B(_pal.TextSecondary);
                    line1.Inlines.Add(rTag);
                }
            }
            else
            {
                Run rDash = new Run("--");
                rDash.FontSize = 13.0;
                rDash.FontWeight = FontWeights.SemiBold;
                rDash.Foreground = ThemePalette.B(_pal.TextPrimary);
                line1.Inlines.Add(rDash);
            }
            text.Children.Add(line1);

            TextBlock line2 = new TextBlock();
            line2.FontFamily = UiFonts.Main;
            line2.FontSize = 10.2;
            line2.Margin = new Thickness(0, -1, 0, 0);
            line2.Foreground = ThemePalette.B(_pal.TextSecondary);
            if (neck == null)
            {
                line2.Text = L10n.T("Syncing", "待同步");
            }
            else if (other != null)
            {
                string otherTag = other.WindowMinutes >= 1440 ? "7d" : "5h";
                line2.FontFamily = UiFonts.Numeric;
                line2.Text = otherTag + " " + string.Format(CultureInfo.InvariantCulture, "{0:0}%", Math.Round(other.GetDisplayPercent(showRemaining)));
            }
            else
            {
                string sub = TimeFormatter.FormatTaskbarResetLine(neck, false);
                line2.Text = string.IsNullOrEmpty(sub) ? p.DisplayName : sub;
            }
            text.Children.Add(line2);

            row.Children.Add(text);
            item.Child = row;
            AttachItemBehavior(item, p, showRemaining);
            return item;
        }

        private void AttachItemBehavior(Border item, ProviderQuota p, bool showRemaining)
        {
            item.ToolTip = BuildTooltip(p, showRemaining);
            ToolTipService.SetInitialShowDelay(item, 450);
            item.MouseEnter += delegate(object s, MouseEventArgs e) { ApplyHover(item, true); };
            item.MouseLeave += delegate(object s, MouseEventArgs e) { ApplyHover(item, false); };
        }

        private void ApplyHover(Border item, bool hover)
        {
            if (hover)
            {
                item.Background = ThemePalette.B(_pal.HoverFill);
                item.BorderBrush = ThemePalette.B(_pal.HoverStroke);
            }
            else
            {
                item.Background = ThemePalette.B(_pal.IdleHitFill);
                item.BorderBrush = Brushes.Transparent;
            }
        }

        private static string BuildTooltip(ProviderQuota p, bool showRemaining)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(p.DisplayName);
            string tag = L10n.LocalizePoolTag(p.Id, p.PoolTag);
            if (!string.IsNullOrEmpty(tag)) sb.Append(" · ").Append(tag);

            if (p.IsTelemetryOnly)
            {
                if (p.UsageStats != null && p.UsageStats.Weekly != null)
                {
                    sb.Append("\n7d: ").Append(TokenFormatter.FormatUsd(p.UsageStats.Weekly.EquivalentCostUsd))
                      .Append(" (").Append(TokenFormatter.FormatTokens(p.UsageStats.Weekly.TotalTokens)).Append(" tokens)");
                }
                if (p.UsageStats != null && p.UsageStats.FiveHour != null)
                {
                    sb.Append("\n5h: ").Append(TokenFormatter.FormatUsd(p.UsageStats.FiveHour.EquivalentCostUsd))
                      .Append(" (").Append(TokenFormatter.FormatTokens(p.UsageStats.FiveHour.TotalTokens)).Append(" tokens)");
                }
                return sb.ToString();
            }

            sb.Append(showRemaining ? L10n.T(" (Remaining)", "（剩余）") : L10n.T(" (Used)", "（已用）"));
            if (!p.HasData)
            {
                sb.Append("\n").Append(string.IsNullOrEmpty(p.StatusMessage) ? L10n.T("No data", "暂无数据") : p.StatusMessage);
                return sb.ToString();
            }
            AppendWindow(sb, p.PrimaryWindow, showRemaining);
            AppendWindow(sb, p.SecondaryWindow, showRemaining);
            QuotaWindow neck = p.GetBottleneck();
            if (neck != null && p.SecondaryWindow != null)
            {
                string lim = neck.WindowMinutes >= 1440 ? L10n.T("7d cap", "周限额") : L10n.T("5h cap", "5 小时限额");
                sb.Append(L10n.T("\nEffective remaining: ", "\n实际可用："))
                  .Append(TimeFormatter.FormatPercent(neck.RemainingPercent))
                  .Append(L10n.IsZh ? "（受" + lim + "限制）" : " (limited by " + lim + ")");
            }
            if (p.IsCached) sb.Append("\n").Append(TimeFormatter.FormatCacheBadge(p.FetchedAtUnix));
            return sb.ToString();
        }

        private static void AppendWindow(StringBuilder sb, QuotaWindow w, bool showRemaining)
        {
            if (w == null) return;
            sb.Append("\n").Append(w.GetLocalizedLabel()).Append("  ").Append(TimeFormatter.FormatPercent(w.GetDisplayPercent(showRemaining)));
            if (w.HasResetTime && w.ResetAtUnix > 0) sb.Append(" · ").Append(TimeFormatter.FormatResetDisplay(w.ResetAtUnix, w.WindowMinutes));
        }

        private ContextMenu BuildContextMenu()
        {
            ContextMenu cm = new ContextMenu();
            cm.Items.Add(MakeItem(L10n.T("Open Dashboard", "展开详情"), delegate { if (StripClicked != null) StripClicked(); }));
            cm.Items.Add(MakeItem(L10n.T("Refresh Now", "立即刷新"), delegate { if (RefreshRequested != null) RefreshRequested(); }));
            cm.Items.Add(MakeItem(L10n.T("Toggle Remaining / Used", "切换 剩余 / 已用"), delegate { if (ToggleModeRequested != null) ToggleModeRequested(); }));
            cm.Items.Add(MakeItem(L10n.T("Export 30-Day Burn Card (PNG)", "导出 30 天战报卡 (PNG)"), delegate { if (ExportCardRequested != null) ExportCardRequested(); }));
            cm.Items.Add(MakeItem(L10n.T("Switch Language: 中文", "Switch Language: English"), delegate { if (ToggleLanguageRequested != null) ToggleLanguageRequested(); }));
            cm.Items.Add(MakeItem(L10n.T("Reset Position", "恢复默认位置"), delegate { if (ResetPositionRequested != null) ResetPositionRequested(); }));
            cm.Items.Add(new Separator());
            cm.Items.Add(MakeItem(L10n.T("Hide Taskbar Strip", "隐藏任务栏显示"), delegate { if (HideStripRequested != null) HideStripRequested(); }));
            cm.Items.Add(MakeItem(L10n.T("Exit", "退出"), delegate { if (ExitRequested != null) ExitRequested(); }));
            return cm;
        }

        private static MenuItem MakeItem(string header, Action onClick)
        {
            MenuItem mi = new MenuItem();
            mi.Header = header;
            mi.Click += delegate(object s, RoutedEventArgs e) { onClick(); };
            return mi;
        }
    }
}
