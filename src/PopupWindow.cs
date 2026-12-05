using System;
using System.Collections.Generic;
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
    // Clean borderless modern popover (no legacy Win32 titlebar/close X button, crisp rounded glass-card aesthetic).
    public class PopupWindow : Window
    {
        private readonly Border _outer;
        private readonly TextBlock _titleTb;
        private readonly Ellipse _statusDot;
        private readonly TextBlock _headerTime;
        private readonly StackPanel _cardsPanel;
        private readonly Button _btnMode;
        private readonly Button _btnRefresh;
        private readonly Button _btnAutoStart;
        private readonly Button _btnExit;

        private ThemePalette _pal;
        private bool _autoStartOn;
        private DateTime _lastHiddenUtc;

        public bool PreviewMode;

        public event Action ToggleModeRequested;
        public event Action RefreshRequested;
        public event Action ToggleAutoStartRequested;
        public event Action ExitRequested;

        public PopupWindow()
        {
            Title = "AIQuotaBar";
            Width = 392;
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
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            _pal = ThemePalette.ForApps();

            Grid shadowHost = new Grid();
            shadowHost.Margin = new Thickness(12, 10, 12, 14);

            _outer = new Border();
            _outer.CornerRadius = new CornerRadius(20);
            _outer.BorderThickness = new Thickness(1);
            _outer.Padding = new Thickness(14, 13, 14, 14);
            _outer.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 24,
                ShadowDepth = 6,
                Direction = 270,
                Opacity = 0.20
            };

            StackPanel rootStack = new StackPanel();

            // Minimal modern header (no ugly Win32 X button)
            Grid header = new Grid();
            header.Margin = new Thickness(4, 0, 4, 11);

            _titleTb = new TextBlock();
            _titleTb.Text = "AI 额度";
            _titleTb.FontFamily = UiFonts.Display;
            _titleTb.FontSize = 14;
            _titleTb.FontWeight = FontWeights.SemiBold;
            _titleTb.VerticalAlignment = VerticalAlignment.Center;
            _titleTb.HorizontalAlignment = HorizontalAlignment.Left;
            header.Children.Add(_titleTb);

            StackPanel statusRight = new StackPanel();
            statusRight.Orientation = Orientation.Horizontal;
            statusRight.HorizontalAlignment = HorizontalAlignment.Right;
            statusRight.VerticalAlignment = VerticalAlignment.Center;

            _statusDot = new Ellipse();
            _statusDot.Width = 6;
            _statusDot.Height = 6;
            _statusDot.Margin = new Thickness(0, 1, 6, 0);
            _statusDot.VerticalAlignment = VerticalAlignment.Center;
            statusRight.Children.Add(_statusDot);

            _headerTime = new TextBlock();
            _headerTime.FontSize = 11;
            _headerTime.VerticalAlignment = VerticalAlignment.Center;
            statusRight.Children.Add(_headerTime);

            header.Children.Add(statusRight);
            rootStack.Children.Add(header);

            // Cards container
            _cardsPanel = new StackPanel();
            rootStack.Children.Add(_cardsPanel);

            // Bottom pill action row
            Grid btnGrid = new Grid();
            btnGrid.Margin = new Thickness(0, 11, 0, 0);
            double[] weights = new double[] { 1.12, 0.78, 1.24, 0.76 };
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
            _btnExit.Content = "退出";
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

        public bool RecentlyHidden()
        {
            return (DateTime.UtcNow - _lastHiddenUtc).TotalMilliseconds < 250;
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

            StyleButton(_btnMode, false);
            StyleButton(_btnRefresh, false);
            StyleButton(_btnAutoStart, false);
            StyleButton(_btnExit, false);
        }

        public void UpdateData(QuotaSnapshot snapshot, AppSettings settings, bool isRefreshing, bool autoStartEnabled)
        {
            _pal = ThemePalette.ForApps();
            _autoStartOn = autoStartEnabled;

            if (isRefreshing)
            {
                _headerTime.Text = "正在同步…";
            }
            else if (snapshot.LastUpdatedUnix > 0)
            {
                _headerTime.Text = "更新于 " + TimeFormatter.FromUnixSecondsLocal(snapshot.LastUpdatedUnix).ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            else
            {
                _headerTime.Text = "就绪";
            }

            _cardsPanel.Children.Clear();
            List<ProviderQuota> list = snapshot.AsList();
            for (int i = 0; i < list.Count; i++)
            {
                _cardsPanel.Children.Add(BuildCard(list[i], settings.ShowRemaining, i == list.Count - 1));
            }

            _btnMode.Content = settings.ShowRemaining ? "显示：剩余" : "显示：已用";
            _btnRefresh.Content = isRefreshing ? "刷新中…" : "刷新";
            _btnRefresh.IsEnabled = !isRefreshing;
            _btnAutoStart.Content = autoStartEnabled ? "开机自启：开" : "开机自启：关";
            ApplyChromeColors(isRefreshing);
        }

        public void ShowAboveAnchor(Rect anchorRectDip)
        {
            Rect work = SystemParameters.WorkArea;
            if (!IsVisible)
            {
                Left = -10000;
                Top = -10000;
                Show();
            }
            UpdateLayout();
            double w = ActualWidth > 10 ? ActualWidth : Width;
            double h = ActualHeight > 10 ? ActualHeight : 460;

            // Align visual card edge (offset by 12px shadow margin) cleanly with taskbar strip
            double left = anchorRectDip.Left - 12.0;
            if (left + w > work.Right - 4) left = work.Right - w - 4;
            if (left < work.Left + 2) left = work.Left + 2;

            double bottom = Math.Min(anchorRectDip.Top, work.Bottom);
            double top = bottom - h + 4.0;
            if (top < work.Top + 4) top = work.Top + 4;

            Left = left;
            Top = top;
            Activate();
        }

        private static Color AccentFor(string id)
        {
            if (id == "codex") return Color.FromRgb(16, 163, 127);
            if (id == "antigravity") return Color.FromRgb(124, 58, 237);
            return Color.FromRgb(217, 119, 87);
        }

        private Border BuildCard(ProviderQuota p, bool showRemaining, bool isLast)
        {
            Color accent = AccentFor(p.Id);
            Color cardBg = _pal.IsLight ? Colors.White : Color.FromRgb(35, 39, 51);
            Color cardBorder = _pal.IsLight ? Color.FromRgb(232, 237, 246) : Color.FromRgb(52, 58, 74);

            Border card = new Border();
            card.Background = ThemePalette.B(cardBg);
            card.BorderBrush = ThemePalette.B(cardBorder);
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(15);
            card.Padding = new Thickness(15, 13, 15, 14);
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

            StackPanel stack = new StackPanel();

            // Card header
            Grid header = new Grid();
            ColumnDefinition h0 = new ColumnDefinition();
            h0.Width = GridLength.Auto;
            ColumnDefinition h1 = new ColumnDefinition();
            h1.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition h2 = new ColumnDefinition();
            h2.Width = GridLength.Auto;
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

            Border tag = BuildCardPillTag(p);
            if (tag != null)
            {
                Grid.SetColumn(tag, 2);
                header.Children.Add(tag);
            }
            stack.Children.Add(header);

            // Card body
            Grid body = new Grid();
            body.Margin = new Thickness(0, 12, 0, 0);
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
                // Weekly limit is the default; omit Chinese "周/周限额" clutter, only tag "5h" if 5h becomes the bottleneck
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
                msg.Text = string.IsNullOrEmpty(p.StatusMessage) ? "暂无数据，点“刷新”同步" : p.StatusMessage;
                msg.FontSize = 12;
                msg.TextWrapping = TextWrapping.Wrap;
                msg.Foreground = ThemePalette.B(_pal.TextSecondary);
                bars.Children.Add(msg);
            }
            Grid.SetColumn(bars, 1);
            body.Children.Add(bars);

            stack.Children.Add(body);

            // Only show warning strip when quota is actually low (<= 25%) so healthy cards stay ultra-clean
            Border alert = BuildLowQuotaAlert(neck, other);
            if (alert != null) stack.Children.Add(alert);

            card.Child = stack;
            return card;
        }

        private Border BuildCardPillTag(ProviderQuota p)
        {
            if (p.HasData && p.IsCached)
            {
                return CreatePillTag(
                    TimeFormatter.FormatCacheBadge(p.FetchedAtUnix),
                    _pal.IsLight ? Color.FromRgb(254, 243, 199) : Color.FromArgb(45, 245, 158, 11),
                    _pal.IsLight ? Color.FromRgb(180, 83, 9) : Color.FromRgb(252, 211, 77));
            }
            if (string.IsNullOrEmpty(p.PoolTag)) return null;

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
            return CreatePillTag(p.PoolTag, bg, fg);
        }

        private Border CreatePillTag(string text, Color bg, Color fg)
        {
            Border b = new Border();
            b.Background = ThemePalette.B(bg);
            b.CornerRadius = new CornerRadius(10);
            b.Padding = new Thickness(8, 2, 8, 2.5);
            b.VerticalAlignment = VerticalAlignment.Center;
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 10.5;
            tb.FontWeight = FontWeights.Medium;
            tb.Foreground = ThemePalette.B(fg);
            b.Child = tb;
            return b;
        }

        private Border BuildLowQuotaAlert(QuotaWindow neck, QuotaWindow other)
        {
            if (neck == null || other == null) return null;
            int sev = ThemePalette.Severity(neck.RemainingPercent);
            if (sev == 0) return null;

            string limitName = neck.WindowMinutes >= 1440 ? "周限额" : "5 小时限额";
            string text = string.Format("{0}仅剩 {1}", limitName, TimeFormatter.FormatPercent(neck.RemainingPercent));
            if (neck.HasResetTime && neck.ResetAtUnix > 0)
            {
                string when = TimeFormatter.FormatResetDisplay(neck.ResetAtUnix, neck.WindowMinutes);
                int paren = when.IndexOf(" (", StringComparison.Ordinal);
                if (paren > 0) when = when.Substring(0, paren);
                text += " · " + when + " 恢复";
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

            Grid top = new Grid();
            TextBlock label = new TextBlock();
            label.Text = w.Label;
            label.FontSize = 11.8;
            label.Foreground = ThemePalette.B(_pal.IsLight ? Color.FromRgb(71, 85, 105) : Color.FromRgb(148, 163, 184));
            label.HorizontalAlignment = HorizontalAlignment.Left;
            top.Children.Add(label);

            double pct = w.GetDisplayPercent(showRemaining);
            TextBlock right = new TextBlock();
            right.HorizontalAlignment = HorizontalAlignment.Right;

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
                resetRun.FontSize = 10.8;
                resetRun.Foreground = ThemePalette.B(_pal.IsLight ? Color.FromRgb(148, 163, 184) : Color.FromRgb(100, 116, 139));
                right.Inlines.Add(resetRun);
            }
            top.Children.Add(right);
            sp.Children.Add(top);

            Grid barHost = new Grid();
            barHost.Height = 6;
            barHost.Margin = new Thickness(0, 5, 0, 0);

            Border track = new Border();
            track.CornerRadius = new CornerRadius(3);
            track.Background = ThemePalette.B(_pal.IsLight ? Color.FromRgb(235, 239, 247) : Color.FromRgb(50, 56, 72));

            Border fill = new Border();
            fill.CornerRadius = new CornerRadius(3);
            fill.Background = ThemePalette.B(barColor);
            fill.HorizontalAlignment = HorizontalAlignment.Left;
            fill.Width = 0;

            barHost.SizeChanged += delegate(object s, SizeChangedEventArgs e)
            {
                double avail = e.NewSize.Width;
                if (avail > 0) fill.Width = pct > 0.3 ? Math.Max(6.0, avail * pct / 100.0) : 0.0;
            };
            barHost.Children.Add(track);
            barHost.Children.Add(fill);
            sp.Children.Add(barHost);
            return sp;
        }

        private Button CreatePillButton(string kind, int column, Grid host, bool rightMargin)
        {
            Button btn = new Button();
            btn.Tag = kind;
            btn.Height = 34;
            btn.FontSize = 11.8;
            btn.FontWeight = FontWeights.Medium;
            btn.Cursor = Cursors.Hand;
            btn.BorderThickness = new Thickness(0);
            btn.Margin = new Thickness(0, 0, rightMargin ? 7 : 0, 0);
            btn.FocusVisualStyle = null;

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
