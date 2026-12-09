using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AIQuotaBar
{
    public class RingGauge : Grid
    {
        public RingGauge()
        {
            Width = 66;
            Height = 66;
        }

        public void Render(
            double outerPercent,
            double? innerPercent,
            string centerText,
            string centerSubText,
            Color outerColor,
            Color innerColor,
            Color centerColor,
            ThemePalette pal)
        {
            Children.Clear();
            double size = 66.0;

            if (innerPercent.HasValue)
            {
                // outer ring = 5h, inner ring = 7d; clean inner space for sculptural numeric readout
                Children.Add(CreateRing(size, 30.0, 4.0, outerPercent, outerColor, pal.Track));
                Children.Add(CreateRing(size, 23.8, 3.1, innerPercent.Value, innerColor, pal.Track));
            }
            else
            {
                Children.Add(CreateRing(size, 28.5, 5.0, outerPercent, outerColor, pal.Track));
            }

            StackPanel textStack = new StackPanel();
            textStack.VerticalAlignment = VerticalAlignment.Center;
            textStack.HorizontalAlignment = HorizontalAlignment.Center;

            bool hasSub = !string.IsNullOrEmpty(centerSubText);
            string numPart = centerText;
            bool hasPct = false;
            if (!string.IsNullOrEmpty(centerText) && centerText.EndsWith("%"))
            {
                numPart = centerText.Substring(0, centerText.Length - 1);
                hasPct = true;
            }

            double mainSize;
            if (hasSub)
            {
                mainSize = numPart.Length >= 4 ? 12.2 : 14.0;
            }
            else
            {
                mainSize = numPart.Length >= 4 ? 13.8 : 16.5;
            }

            TextBlock pctTb = new TextBlock();
            pctTb.FontFamily = UiFonts.Numeric;
            pctTb.HorizontalAlignment = HorizontalAlignment.Center;
            pctTb.TextAlignment = TextAlignment.Center;

            Run numRun = new Run(numPart);
            numRun.FontSize = mainSize;
            numRun.FontWeight = FontWeights.SemiBold;
            numRun.Foreground = ThemePalette.B(centerColor);
            pctTb.Inlines.Add(numRun);

            if (hasPct)
            {
                Run symRun = new Run("%");
                symRun.FontSize = Math.Max(8.8, mainSize * 0.62);
                symRun.FontWeight = FontWeights.Medium;
                Color symColor = Color.FromArgb(185, centerColor.R, centerColor.G, centerColor.B);
                symRun.Foreground = ThemePalette.B(symColor);
                pctTb.Inlines.Add(symRun);
            }

            textStack.Children.Add(pctTb);

            if (hasSub)
            {
                TextBlock subTb = new TextBlock();
                subTb.Text = centerSubText;
                subTb.FontFamily = UiFonts.Numeric;
                subTb.FontSize = 9.5;
                subTb.FontWeight = FontWeights.Medium;
                subTb.Foreground = ThemePalette.B(pal.TextTertiary);
                subTb.HorizontalAlignment = HorizontalAlignment.Center;
                subTb.Margin = new Thickness(0, -1, 0, 0);
                textStack.Children.Add(subTb);
            }

            Children.Add(textStack);
        }

        public static Canvas CreateRing(double size, double radius, double thickness, double percent, Color accent, Color track)
        {
            Canvas c = new Canvas();
            c.Width = size;
            c.Height = size;
            double cx = size / 2.0;
            double cy = size / 2.0;

            Ellipse t = new Ellipse();
            t.Width = radius * 2.0;
            t.Height = radius * 2.0;
            t.Stroke = ThemePalette.B(track);
            t.StrokeThickness = thickness;
            Canvas.SetLeft(t, cx - radius);
            Canvas.SetTop(t, cy - radius);
            c.Children.Add(t);

            double clamped = percent;
            if (clamped < 0.0) clamped = 0.0;
            if (clamped > 100.0) clamped = 100.0;
            if (clamped <= 0.1) return c;

            double sweepDeg = (clamped >= 99.95) ? 359.95 : (clamped / 100.0) * 360.0;
            double startRad = -Math.PI / 2.0;
            double endRad = startRad + sweepDeg * Math.PI / 180.0;
            Point startPt = new Point(cx + radius * Math.Cos(startRad), cy + radius * Math.Sin(startRad));
            Point endPt = new Point(cx + radius * Math.Cos(endRad), cy + radius * Math.Sin(endRad));

            PathFigure fig = new PathFigure();
            fig.StartPoint = startPt;
            fig.IsClosed = false;
            fig.Segments.Add(new ArcSegment(endPt, new Size(radius, radius), 0.0, sweepDeg > 180.0, SweepDirection.Clockwise, true));
            PathGeometry geo = new PathGeometry();
            geo.Figures.Add(fig);
            geo.Freeze();

            Path arc = new Path();
            arc.Data = geo;
            arc.Stroke = ThemePalette.B(accent);
            arc.StrokeThickness = thickness;
            arc.StrokeStartLineCap = PenLineCap.Round;
            arc.StrokeEndLineCap = PenLineCap.Round;
            c.Children.Add(arc);
            return c;
        }
    }
}
