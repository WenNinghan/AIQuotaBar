using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace AIQuotaBar
{
    // One-click 1200x630 social-ready "30-Day AI Burn & ROI Card" PNG exporter.
    // 100% privacy-safe: never exports prompt text or session names.
    public static class BurnCardExporter
    {
        public static string ExportBurnCard(QuotaSnapshot snap, string outputPath, bool darkTheme)
        {
            if (snap == null) snap = new QuotaSnapshot();
            GlobalAnalytics ga = snap.Analytics ?? new GlobalAnalytics();

            string dir = System.IO.Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            // Design at 600x315 DIP, rasterize at 2x (192 DPI) => razor-sharp 1200x630 PNG (OG / X / Reddit 1.91:1).
            const double cardW = 600.0;
            const double cardH = 315.0;

            ThemePalette pal = ThemePalette.Create(!darkTheme);

            Border root = new Border();
            root.Width = cardW;
            root.Height = cardH;
            root.Padding = new Thickness(24, 20, 24, 18);
            root.UseLayoutRounding = true;
            root.SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Grayscale);

            LinearGradientBrush bgBrush = new LinearGradientBrush();
            bgBrush.StartPoint = new Point(0, 0);
            bgBrush.EndPoint = new Point(1, 1);
            if (darkTheme)
            {
                bgBrush.GradientStops.Add(new GradientStop(Color.FromRgb(13, 17, 28), 0.0));
                bgBrush.GradientStops.Add(new GradientStop(Color.FromRgb(20, 24, 41), 0.55));
                bgBrush.GradientStops.Add(new GradientStop(Color.FromRgb(15, 23, 42), 1.0));
            }
            else
            {
                bgBrush.GradientStops.Add(new GradientStop(Color.FromRgb(248, 250, 252), 0.0));
                bgBrush.GradientStops.Add(new GradientStop(Color.FromRgb(241, 245, 252), 1.0));
            }
            bgBrush.Freeze();
            root.Background = bgBrush;

            Color fgPrimary = darkTheme ? Color.FromRgb(248, 250, 252) : Color.FromRgb(15, 23, 42);
            Color fgSecondary = darkTheme ? Color.FromRgb(148, 163, 184) : Color.FromRgb(100, 116, 139);
            Color panelBg = darkTheme ? Color.FromArgb(200, 27, 34, 54) : Colors.White;
            Color panelStroke = darkTheme ? Color.FromArgb(110, 71, 85, 105) : Color.FromRgb(226, 232, 240);

            Grid mainGrid = new Grid();
            RowDefinition r0 = new RowDefinition(); r0.Height = GridLength.Auto;
            RowDefinition r1 = new RowDefinition(); r1.Height = GridLength.Auto;
            RowDefinition r2 = new RowDefinition(); r2.Height = new GridLength(1, GridUnitType.Star);
            RowDefinition r3 = new RowDefinition(); r3.Height = GridLength.Auto;
            mainGrid.RowDefinitions.Add(r0);
            mainGrid.RowDefinitions.Add(r1);
            mainGrid.RowDefinitions.Add(r2);
            mainGrid.RowDefinitions.Add(r3);

            // Row 0: Brand Header
            Grid hdr = new Grid();
            StackPanel brandLeft = new StackPanel();
            brandLeft.Orientation = Orientation.Horizontal;
            brandLeft.VerticalAlignment = VerticalAlignment.Center;

            // Mini 3-color brand ring emblem
            Canvas emblem = CreateBrandEmblem(20.0);
            emblem.Margin = new Thickness(0, 0, 9, 0);
            brandLeft.Children.Add(emblem);

            StackPanel brandText = new StackPanel();
            TextBlock appName = MakeText("AIQuotaBar", UiFonts.Display, 14.5, FontWeights.Bold, fgPrimary);
            brandText.Children.Add(appName);
            TextBlock subtitle = MakeText(
                L10n.T("30-DAY AI CODING BURN & ROI REPORT", "近 30 天 AI 编程算力与回本战报"),
                UiFonts.Main, 8.8, FontWeights.SemiBold, Color.FromRgb(129, 140, 248));
            brandText.Children.Add(subtitle);
            brandLeft.Children.Add(brandText);
            hdr.Children.Add(brandLeft);

            // Right badge: Date + Privacy Redacted
            Border trustPill = new Border();
            trustPill.HorizontalAlignment = HorizontalAlignment.Right;
            trustPill.VerticalAlignment = VerticalAlignment.Center;
            trustPill.CornerRadius = new CornerRadius(10);
            trustPill.Padding = new Thickness(9, 3, 9, 3.5);
            trustPill.Background = ThemePalette.B(darkTheme ? Color.FromArgb(45, 16, 185, 129) : Color.FromRgb(236, 253, 245));
            trustPill.BorderBrush = ThemePalette.B(darkTheme ? Color.FromArgb(95, 16, 185, 129) : Color.FromRgb(167, 243, 208));
            trustPill.BorderThickness = new Thickness(1);
            string dateStr = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            trustPill.Child = MakeText(
                dateStr + " · " + L10n.T("100% LOCAL · ZERO PROMPTS", "纯本地生成 · 隐私已脱敏"),
                UiFonts.Main, 8.6, FontWeights.SemiBold,
                darkTheme ? Color.FromRgb(110, 231, 183) : Color.FromRgb(4, 120, 87));
            hdr.Children.Add(trustPill);
            Grid.SetRow(hdr, 0);
            mainGrid.Children.Add(hdr);

            // Row 1: 4 KPI Tiles
            Grid kpiRow = new Grid();
            kpiRow.Margin = new Thickness(0, 14, 0, 12);
            for (int i = 0; i < 4; i++)
            {
                ColumnDefinition cd = new ColumnDefinition();
                cd.Width = new GridLength(1, GridUnitType.Star);
                kpiRow.ColumnDefinitions.Add(cd);
            }

            double cacheHit = ga.ComputeAverageCacheHit7d();
            bool roiOk = ga.RoiMultiplier >= 1.0;
            Color roiColor = roiOk ? Color.FromRgb(16, 185, 129) : Color.FromRgb(245, 158, 11);

            AddKpiTile(kpiRow, 0, L10n.T("30D API VALUE", "30 天等效价值"),
                TokenFormatter.FormatUsd(ga.Rolling30dCostUsd),
                L10n.T("Plan base ", "订阅基数 ") + TokenFormatter.FormatUsd(ga.MonthlyPlanTotalUsd),
                fgPrimary, panelBg, panelStroke, fgSecondary, false);

            AddKpiTile(kpiRow, 1, L10n.T("SUBSCRIPTION ROI", "订阅回本倍率"),
                string.Format(CultureInfo.InvariantCulture, "{0:0.0}x", ga.RoiMultiplier),
                roiOk ? L10n.T("Value exceeded plan", "已超值回本") : L10n.T("Building momentum", "持续积累中"),
                roiColor, panelBg, panelStroke, fgSecondary, false);

            AddKpiTile(kpiRow, 2, L10n.T("30D TOKENS", "30 天总 Token"),
                TokenFormatter.FormatTokens(ga.Rolling30dTokens),
                L10n.T("Unified local ledger", "跨平台去重总账"),
                Color.FromRgb(167, 139, 250), panelBg, panelStroke, fgSecondary, false);

            AddKpiTile(kpiRow, 3, L10n.T("7D CACHE HIT", "7 日缓存命中"),
                string.Format(CultureInfo.InvariantCulture, "{0:0}%", Math.Round(cacheHit)),
                L10n.T("Prompt cache efficiency", "上下文缓存复用率"),
                Color.FromRgb(56, 189, 248), panelBg, panelStroke, fgSecondary, true);

            Grid.SetRow(kpiRow, 1);
            mainGrid.Children.Add(kpiRow);

            // Row 2: Two side-by-side panels (7-day sparkline + Model/Channel breakdown)
            Grid bodyRow = new Grid();
            ColumnDefinition bc0 = new ColumnDefinition(); bc0.Width = new GridLength(1.06, GridUnitType.Star);
            ColumnDefinition bc1 = new ColumnDefinition(); bc1.Width = new GridLength(12);
            ColumnDefinition bc2 = new ColumnDefinition(); bc2.Width = new GridLength(0.94, GridUnitType.Star);
            bodyRow.ColumnDefinitions.Add(bc0);
            bodyRow.ColumnDefinitions.Add(bc1);
            bodyRow.ColumnDefinitions.Add(bc2);

            // Left Panel: 7-Day Daily Burn Sparkline
            Border leftPanel = CreatePanel(panelBg, panelStroke);
            StackPanel leftStack = new StackPanel();
            leftStack.Children.Add(MakeText(
                L10n.T("7-Day Daily Burn Trajectory", "近 7 日算力燃烧趋势"),
                UiFonts.Display, 10.6, FontWeights.SemiBold, fgPrimary));
            if (ga.Daily7d != null && ga.Daily7d.Count >= 2)
            {
                SparklineView sp = new SparklineView(ga.Daily7d, Color.FromRgb(139, 92, 246), pal, 64.0);
                sp.Margin = new Thickness(0, 6, 0, 0);
                leftStack.Children.Add(sp);
            }
            else
            {
                leftStack.Children.Add(MakeText(L10n.T("No 7-day history yet", "暂无 7 日记录"), UiFonts.Main, 10.0, FontWeights.Normal, fgSecondary));
            }
            leftPanel.Child = leftStack;
            Grid.SetColumn(leftPanel, 0);
            bodyRow.Children.Add(leftPanel);

            // Right Panel: Model Family / Channel Breakdown
            Border rightPanel = CreatePanel(panelBg, panelStroke);
            StackPanel rightStack = new StackPanel();
            rightStack.Children.Add(MakeText(
                L10n.T("Model Family Share (30d)", "模型家族占比（近 30 天）"),
                UiFonts.Display, 10.6, FontWeights.SemiBold, fgPrimary));

            double famTotal = 0.0;
            if (ga.Families != null)
            {
                for (int i = 0; i < ga.Families.Count; i++) famTotal += ga.Families[i].CostUsd30d;
            }
            if (famTotal > 0.001 && ga.Families != null)
            {
                int showCount = Math.Min(3, ga.Families.Count);
                for (int i = 0; i < showCount; i++)
                {
                    ModelFamilySummary f = ga.Families[i];
                    double frac = Math.Max(0.0, Math.Min(1.0, f.CostUsd30d / famTotal));
                    Color cAccent = ThemePalette.SafeParseColor(f.AccentHex, Color.FromRgb(100, 116, 139));

                    StackPanel rowItem = new StackPanel();
                    rowItem.Margin = new Thickness(0, i == 0 ? 8 : 7, 0, 0);

                    Grid lblRow = new Grid();
                    TextBlock fn = MakeText(f.DisplayName, UiFonts.Main, 9.6, FontWeights.Medium, fgPrimary);
                    fn.HorizontalAlignment = HorizontalAlignment.Left;
                    lblRow.Children.Add(fn);

                    TextBlock fv = MakeText(
                        string.Format(CultureInfo.InvariantCulture, "{0} ({1:0}%)", TokenFormatter.FormatUsd(f.CostUsd30d), frac * 100.0),
                        UiFonts.Numeric, 9.6, FontWeights.SemiBold, fgSecondary);
                    fv.HorizontalAlignment = HorizontalAlignment.Right;
                    lblRow.Children.Add(fv);
                    rowItem.Children.Add(lblRow);

                    Grid barTrack = new Grid();
                    barTrack.Height = 5.5;
                    barTrack.Margin = new Thickness(0, 3, 0, 0);
                    Border bgBar = new Border();
                    bgBar.CornerRadius = new CornerRadius(3);
                    bgBar.Background = ThemePalette.B(darkTheme ? Color.FromArgb(45, 255, 255, 255) : Color.FromRgb(226, 232, 240));
                    barTrack.Children.Add(bgBar);

                    Border fgBar = new Border();
                    fgBar.CornerRadius = new CornerRadius(3);
                    fgBar.HorizontalAlignment = HorizontalAlignment.Left;
                    fgBar.Background = ThemePalette.B(cAccent);
                    fgBar.Width = Math.Max(6.0, 215.0 * frac);
                    barTrack.Children.Add(fgBar);

                    rowItem.Children.Add(barTrack);
                    rightStack.Children.Add(rowItem);
                }
            }
            else
            {
                rightStack.Children.Add(MakeText(L10n.T("Waiting for local logs", "等待本机日志汇总"), UiFonts.Main, 10.0, FontWeights.Normal, fgSecondary));
            }

            rightPanel.Child = rightStack;
            Grid.SetColumn(rightPanel, 2);
            bodyRow.Children.Add(rightPanel);

            Grid.SetRow(bodyRow, 2);
            mainGrid.Children.Add(bodyRow);

            // Row 3: Subtle Viral Attribution Footer
            Grid ftr = new Grid();
            ftr.Margin = new Thickness(2, 10, 2, 0);
            TextBlock leftFtr = MakeText(
                L10n.T("Native Windows Taskbar HUD · Zero Electron · ~198 KB Single EXE", "Windows 任务栏原生监视器 · 零 Electron · ~198 KB 单文件"),
                UiFonts.Main, 8.6, FontWeights.Normal, fgSecondary);
            leftFtr.HorizontalAlignment = HorizontalAlignment.Left;
            ftr.Children.Add(leftFtr);

            TextBlock rightFtr = MakeText(
                "github.com/WenNinghan/AIQuotaBar",
                UiFonts.Numeric, 9.0, FontWeights.SemiBold, Color.FromRgb(129, 140, 248));
            rightFtr.HorizontalAlignment = HorizontalAlignment.Right;
            ftr.Children.Add(rightFtr);

            Grid.SetRow(ftr, 3);
            mainGrid.Children.Add(ftr);

            root.Child = mainGrid;

            // Measure, Arrange & Rasterize offscreen at 2x (1200x630)
            root.Measure(new Size(cardW, cardH));
            root.Arrange(new Rect(0, 0, cardW, cardH));
            root.UpdateLayout();

            RenderTargetBitmap rtb = new RenderTargetBitmap(
                (int)(cardW * 2.0), (int)(cardH * 2.0), 192, 192, PixelFormats.Pbgra32);
            rtb.Render(root);

            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(outputPath))
            {
                enc.Save(fs);
            }
            return outputPath;
        }

        // Generates a live-rendered 1600x900 v2.0 Hero Showcase PNG directly from current PNG captures.
        public static string ExportHeroBanner(string assetsDir, string outputPath)
        {
            const double w = 800.0;
            const double h = 450.0;

            Border root = new Border();
            root.Width = w;
            root.Height = h;
            root.Padding = new Thickness(28, 22, 26, 22);
            root.UseLayoutRounding = true;
            root.SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Grayscale);

            LinearGradientBrush bg = new LinearGradientBrush();
            bg.StartPoint = new Point(0, 0);
            bg.EndPoint = new Point(1, 1);
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(11, 15, 25), 0.0));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(20, 26, 44), 0.55));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(15, 23, 42), 1.0));
            bg.Freeze();
            root.Background = bg;

            Grid layout = new Grid();
            ColumnDefinition c0 = new ColumnDefinition(); c0.Width = new GridLength(1.06, GridUnitType.Star);
            ColumnDefinition c1 = new ColumnDefinition(); c1.Width = new GridLength(22);
            ColumnDefinition c2 = new ColumnDefinition(); c2.Width = new GridLength(0.94, GridUnitType.Star);
            layout.ColumnDefinitions.Add(c0);
            layout.ColumnDefinitions.Add(c1);
            layout.ColumnDefinitions.Add(c2);

            Color fgPrimary = Color.FromRgb(248, 250, 252);
            Color fgMuted = Color.FromRgb(148, 163, 184);
            Color cardBg = Color.FromArgb(205, 25, 32, 52);
            Color cardStroke = Color.FromArgb(110, 71, 85, 105);

            // LEFT COLUMN: Title + Badges + Live Taskbar Mockup + Burn Card Preview
            StackPanel leftCol = new StackPanel();
            leftCol.VerticalAlignment = VerticalAlignment.Center;

            StackPanel brandRow = new StackPanel();
            brandRow.Orientation = Orientation.Horizontal;
            brandRow.VerticalAlignment = VerticalAlignment.Center;
            Canvas emblem = CreateBrandEmblem(24.0);
            emblem.Margin = new Thickness(0, 0, 10, 0);
            brandRow.Children.Add(emblem);
            brandRow.Children.Add(MakeText("AIQuotaBar", UiFonts.Display, 22.0, FontWeights.Bold, fgPrimary));

            Border verPill = new Border();
            verPill.CornerRadius = new CornerRadius(8);
            verPill.Padding = new Thickness(7, 2, 7, 2.5);
            verPill.Margin = new Thickness(9, 2, 0, 0);
            verPill.VerticalAlignment = VerticalAlignment.Center;
            verPill.Background = ThemePalette.B(Color.FromArgb(50, 124, 58, 237));
            verPill.BorderBrush = ThemePalette.B(Color.FromArgb(110, 167, 139, 250));
            verPill.BorderThickness = new Thickness(1);
            verPill.Child = MakeText("v2.0", UiFonts.Numeric, 9.5, FontWeights.Bold, Color.FromRgb(196, 181, 253));
            brandRow.Children.Add(verPill);
            leftCol.Children.Add(brandRow);

            TextBlock tagline = MakeText(
                L10n.T(
                    "Native Windows 11 taskbar HUD for Claude Code, Codex & AI token burn — bottleneck-first pacing & 30-day ROI.",
                    "无框直融 Windows 11 任务栏的 AI 额度与 Token 燃烧监视器 — 瓶颈优先、时间基准线与 30 天回本总账。"),
                UiFonts.Main, 10.6, FontWeights.Normal, fgMuted);
            tagline.TextWrapping = TextWrapping.Wrap;
            tagline.Margin = new Thickness(0, 7, 0, 12);
            leftCol.Children.Add(tagline);

            // Spec pills row
            WrapPanel specRow = new WrapPanel();
            specRow.Margin = new Thickness(0, 0, 0, 13);
            AddSpecPill(specRow, L10n.T("~198 KB Single EXE", "~198 KB 单文件"), Color.FromRgb(16, 185, 129));
            AddSpecPill(specRow, L10n.T("Zero Electron", "零 Electron"), Color.FromRgb(139, 92, 246));
            AddSpecPill(specRow, L10n.T("100% Local", "100% 纯本地"), Color.FromRgb(56, 189, 248));
            AddSpecPill(specRow, L10n.T("EN / 中文", "中英双语"), Color.FromRgb(251, 146, 60));
            leftCol.Children.Add(specRow);

            // Live Taskbar Strip Preview Frame
            Border tbFrame = CreatePanel(cardBg, cardStroke);
            tbFrame.Padding = new Thickness(12, 9, 12, 9);
            tbFrame.Margin = new Thickness(0, 0, 0, 11);
            StackPanel tbStack = new StackPanel();
            tbStack.Children.Add(MakeText(
                L10n.T("LIVE BORDERLESS TASKBAR STRIP (WINDOWS 11)", "任务栏常态实拍（无边框直融）"),
                UiFonts.Main, 8.0, FontWeights.SemiBold, Color.FromRgb(129, 140, 248)));

            string stripPath = System.IO.Path.Combine(assetsDir, "strip.png");
            if (File.Exists(stripPath))
            {
                Border tbSim = new Border();
                tbSim.CornerRadius = new CornerRadius(8);
                tbSim.Background = ThemePalette.B(Color.FromRgb(236, 239, 245));
                tbSim.Padding = new Thickness(12, 4, 12, 4);
                tbSim.Margin = new Thickness(0, 6, 0, 0);
                Image stripImg = LoadCrispImage(stripPath);
                stripImg.Height = 36;
                stripImg.HorizontalAlignment = HorizontalAlignment.Left;
                tbSim.Child = stripImg;
                tbStack.Children.Add(tbSim);
            }
            tbFrame.Child = tbStack;
            leftCol.Children.Add(tbFrame);

            // Live Burn Card Mini Showcase
            string burnPath = System.IO.Path.Combine(assetsDir, "burn_card.png");
            if (File.Exists(burnPath))
            {
                Border burnWrap = new Border();
                burnWrap.CornerRadius = new CornerRadius(12);
                burnWrap.BorderBrush = ThemePalette.B(Color.FromArgb(130, 129, 140, 248));
                burnWrap.BorderThickness = new Thickness(1);
                burnWrap.ClipToBounds = true;
                Image burnImg = LoadCrispImage(burnPath);
                burnImg.Width = 376;
                burnWrap.Child = burnImg;
                leftCol.Children.Add(burnWrap);
            }

            Grid.SetColumn(leftCol, 0);
            layout.Children.Add(leftCol);

            // RIGHT COLUMN: Crisp Live Quota Popover
            Grid rightCol = new Grid();
            rightCol.VerticalAlignment = VerticalAlignment.Center;
            rightCol.HorizontalAlignment = HorizontalAlignment.Center;
            string popupPath = System.IO.Path.Combine(assetsDir, "popup.png");
            if (File.Exists(popupPath))
            {
                Image popImg = LoadCrispImage(popupPath);
                popImg.Height = 418;
                rightCol.Children.Add(popImg);
            }
            Grid.SetColumn(rightCol, 2);
            layout.Children.Add(rightCol);

            root.Child = layout;
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            root.UpdateLayout();

            RenderTargetBitmap rtb = new RenderTargetBitmap(
                (int)(w * 2.0), (int)(h * 2.0), 192, 192, PixelFormats.Pbgra32);
            rtb.Render(root);

            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(outputPath))
            {
                enc.Save(fs);
            }
            return outputPath;
        }

        private static void AddSpecPill(WrapPanel host, string label, Color accent)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(8);
            b.Padding = new Thickness(8, 3, 8, 3.5);
            b.Margin = new Thickness(0, 0, 6, 4);
            b.Background = ThemePalette.B(Color.FromArgb(35, accent.R, accent.G, accent.B));
            b.BorderBrush = ThemePalette.B(Color.FromArgb(95, accent.R, accent.G, accent.B));
            b.BorderThickness = new Thickness(1);
            b.Child = MakeText(label, UiFonts.Main, 8.6, FontWeights.SemiBold, Color.FromRgb(226, 232, 240));
            host.Children.Add(b);
        }

        private static Image LoadCrispImage(string path)
        {
            BitmapImage bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();

            Image img = new Image();
            img.Source = bmp;
            img.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        private static Border CreatePanel(Color bg, Color stroke)
        {
            Border b = new Border();
            b.Background = ThemePalette.B(bg);
            b.BorderBrush = ThemePalette.B(stroke);
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(12);
            b.Padding = new Thickness(13, 10, 13, 10);
            return b;
        }

        private static void AddKpiTile(
            Grid host, int col, string label, string value, string sub,
            Color valColor, Color bg, Color stroke, Color muted, bool isLast)
        {
            Border tile = CreatePanel(bg, stroke);
            tile.Padding = new Thickness(11, 8, 11, 8);
            tile.Margin = new Thickness(0, 0, isLast ? 0 : 8, 0);

            StackPanel sp = new StackPanel();
            sp.Children.Add(MakeText(label, UiFonts.Main, 8.0, FontWeights.SemiBold, muted));
            TextBlock valTb = MakeText(value, UiFonts.Numeric, 19.5, FontWeights.Bold, valColor);
            valTb.Margin = new Thickness(0, 2, 0, 1);
            sp.Children.Add(valTb);
            sp.Children.Add(MakeText(sub, UiFonts.Main, 8.2, FontWeights.Normal, muted));
            tile.Child = sp;
            Grid.SetColumn(tile, col);
            host.Children.Add(tile);
        }

        private static Canvas CreateBrandEmblem(double size)
        {
            Canvas c = new Canvas();
            c.Width = size;
            c.Height = size;
            double r = size / 2.0 - 2.2;
            c.Children.Add(RingGauge.CreateRing(size, r, 2.6, 35.0, Color.FromRgb(16, 163, 127), Color.FromArgb(40, 255, 255, 255)));
            Ellipse dot = new Ellipse();
            dot.Width = 5.0;
            dot.Height = 5.0;
            dot.Fill = ThemePalette.B(Color.FromRgb(139, 92, 246));
            Canvas.SetLeft(dot, (size - 5.0) / 2.0);
            Canvas.SetTop(dot, (size - 5.0) / 2.0);
            c.Children.Add(dot);
            return c;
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
    }
}
