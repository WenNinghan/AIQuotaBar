using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AIQuotaBar
{
    public class SparklineView : Grid
    {
        public SparklineView(List<DailySpendPoint> points, Color accent, ThemePalette pal, double chartHeight)
        {
            Margin = new Thickness(0, 8, 0, 0);
            if (points == null || points.Count < 2) return;

            RowDefinition r0 = new RowDefinition();
            r0.Height = new GridLength(chartHeight);
            RowDefinition r1 = new RowDefinition();
            r1.Height = GridLength.Auto;
            RowDefinitions.Add(r0);
            RowDefinitions.Add(r1);

            Canvas canvas = new Canvas();
            canvas.Height = chartHeight;
            canvas.ClipToBounds = false;
            Grid.SetRow(canvas, 0);
            Children.Add(canvas);

            double maxVal = 0.0;
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i].CostUsd > maxVal) maxVal = points[i].CostUsd;
            }
            if (maxVal <= 0.01) maxVal = 1.0;

            canvas.SizeChanged += delegate(object s, SizeChangedEventArgs e)
            {
                DrawChart(canvas, points, maxVal, e.NewSize.Width, chartHeight, accent, pal);
            };

            // Bottom date & peak row
            Grid footer = new Grid();
            footer.Margin = new Thickness(0, 4, 0, 0);
            Grid.SetRow(footer, 1);

            Color muted = pal.IsLight ? Color.FromRgb(148, 163, 184) : Color.FromRgb(100, 116, 139);
            TextBlock leftLbl = new TextBlock();
            leftLbl.Text = points[0].DateLabel;
            leftLbl.FontFamily = UiFonts.Numeric;
            leftLbl.FontSize = 9.5;
            leftLbl.Foreground = ThemePalette.B(muted);
            leftLbl.HorizontalAlignment = HorizontalAlignment.Left;
            footer.Children.Add(leftLbl);

            TextBlock midLbl = new TextBlock();
            midLbl.Text = L10n.T("7d Peak ", "近 7 日峰值 ") + TokenFormatter.FormatUsd(maxVal);
            midLbl.FontFamily = UiFonts.Main;
            midLbl.FontSize = 9.5;
            midLbl.Foreground = ThemePalette.B(muted);
            midLbl.HorizontalAlignment = HorizontalAlignment.Center;
            footer.Children.Add(midLbl);

            TextBlock rightLbl = new TextBlock();
            rightLbl.Text = L10n.T("Today", "今日");
            rightLbl.FontFamily = UiFonts.Main;
            rightLbl.FontSize = 9.5;
            rightLbl.Foreground = ThemePalette.B(muted);
            rightLbl.HorizontalAlignment = HorizontalAlignment.Right;
            footer.Children.Add(rightLbl);

            Children.Add(footer);
        }

        private static void DrawChart(
            Canvas canvas,
            List<DailySpendPoint> points,
            double maxVal,
            double width,
            double height,
            Color accent,
            ThemePalette pal)
        {
            canvas.Children.Clear();
            if (width < 20.0 || height < 10.0) return;

            double padTop = 6.0;
            double padBottom = 4.0;
            double padX = 4.0;
            double plotW = Math.Max(1.0, width - padX * 2.0);
            double plotH = Math.Max(1.0, height - padTop - padBottom);
            int n = points.Count;

            // Subtle dashed mid guideline
            Line guide = new Line();
            guide.X1 = padX;
            guide.X2 = width - padX;
            guide.Y1 = padTop + plotH * 0.5;
            guide.Y2 = padTop + plotH * 0.5;
            guide.Stroke = ThemePalette.B(pal.IsLight ? Color.FromArgb(40, 148, 163, 184) : Color.FromArgb(40, 255, 255, 255));
            guide.StrokeThickness = 1;
            guide.StrokeDashArray = new DoubleCollection(new double[] { 3, 3 });
            canvas.Children.Add(guide);

            Point[] pts = new Point[n];
            for (int i = 0; i < n; i++)
            {
                double x = padX + (plotW * i) / (n - 1);
                double norm = points[i].CostUsd / maxVal;
                if (norm < 0.0) norm = 0.0;
                if (norm > 1.0) norm = 1.0;
                double y = padTop + plotH * (1.0 - norm);
                pts[i] = new Point(x, y);
            }

            // Smooth area under curve
            PathFigure areaFig = new PathFigure();
            areaFig.StartPoint = new Point(pts[0].X, height - padBottom);
            areaFig.Segments.Add(new LineSegment(pts[0], false));
            AddSmoothSegments(areaFig, pts);
            areaFig.Segments.Add(new LineSegment(new Point(pts[n - 1].X, height - padBottom), false));
            areaFig.IsClosed = true;

            PathGeometry areaGeo = new PathGeometry();
            areaGeo.Figures.Add(areaFig);
            areaGeo.Freeze();

            LinearGradientBrush areaBrush = new LinearGradientBrush();
            areaBrush.StartPoint = new Point(0, 0);
            areaBrush.EndPoint = new Point(0, 1);
            areaBrush.GradientStops.Add(new GradientStop(Color.FromArgb(68, accent.R, accent.G, accent.B), 0.0));
            areaBrush.GradientStops.Add(new GradientStop(Color.FromArgb(4, accent.R, accent.G, accent.B), 1.0));
            areaBrush.Freeze();

            Path areaPath = new Path();
            areaPath.Data = areaGeo;
            areaPath.Fill = areaBrush;
            canvas.Children.Add(areaPath);

            // Smooth stroke curve
            PathFigure lineFig = new PathFigure();
            lineFig.StartPoint = pts[0];
            AddSmoothSegments(lineFig, pts);
            PathGeometry lineGeo = new PathGeometry();
            lineGeo.Figures.Add(lineFig);
            lineGeo.Freeze();

            Path linePath = new Path();
            linePath.Data = lineGeo;
            linePath.Stroke = ThemePalette.B(accent);
            linePath.StrokeThickness = 2.0;
            linePath.StrokeStartLineCap = PenLineCap.Round;
            linePath.StrokeEndLineCap = PenLineCap.Round;
            linePath.StrokeLineJoin = PenLineJoin.Round;
            canvas.Children.Add(linePath);

            // Interactive hover dots for every day
            for (int i = 0; i < n; i++)
            {
                bool isLast = (i == n - 1);
                double r = isLast ? 3.5 : 2.3;
                Ellipse dot = new Ellipse();
                dot.Width = r * 2.0;
                dot.Height = r * 2.0;
                dot.Fill = ThemePalette.B(isLast ? accent : (pal.IsLight ? Colors.White : Color.FromRgb(35, 39, 51)));
                dot.Stroke = ThemePalette.B(accent);
                dot.StrokeThickness = isLast ? 1.5 : 1.3;
                dot.ToolTip = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} · {1} ({2} tokens)",
                    points[i].DateLabel,
                    TokenFormatter.FormatUsd(points[i].CostUsd),
                    TokenFormatter.FormatTokens(points[i].TotalTokens));
                Canvas.SetLeft(dot, pts[i].X - r);
                Canvas.SetTop(dot, pts[i].Y - r);
                canvas.Children.Add(dot);
            }
        }

        private static void AddSmoothSegments(PathFigure fig, Point[] pts)
        {
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Point p0 = pts[i];
                Point p1 = pts[i + 1];
                double midX = (p0.X + p1.X) / 2.0;
                fig.Segments.Add(new BezierSegment(
                    new Point(midX, p0.Y),
                    new Point(midX, p1.Y),
                    p1,
                    true));
            }
        }
    }
}
