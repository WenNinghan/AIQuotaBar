using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using SD = System.Drawing;
using SD2 = System.Drawing.Drawing2D;

namespace AIQuotaBar
{
    public static class Icons
    {
        // Official OpenAI mark (24x24 viewBox)
        private const string OpenAIPath =
            "M22.2819 9.8211a5.9847 5.9847 0 0 0-.5157-4.9108 6.0462 6.0462 0 0 0-6.5098-2.9A6.0651 6.0651 0 0 0 4.9807 4.1818a5.9847 5.9847 0 0 0-3.9977 2.9 6.0462 6.0462 0 0 0 .7427 7.0966 5.98 5.98 0 0 0 .511 4.9107 6.051 6.051 0 0 0 6.5146 2.9001A5.9847 5.9847 0 0 0 13.2599 24a6.0557 6.0557 0 0 0 5.7718-4.2058 5.9894 5.9894 0 0 0 3.9977-2.9001 6.0557 6.0557 0 0 0-.7475-7.0729zm-9.022 12.6081a4.4755 4.4755 0 0 1-2.8764-1.0408l.1419-.0804 4.7783-2.7582a.7948.7948 0 0 0 .3927-.6813v-6.7369l2.02 1.1686a.071.071 0 0 1 .038.052v5.5826a4.504 4.504 0 0 1-4.4945 4.4944zm-9.6607-4.1254a4.4708 4.4708 0 0 1-.5346-3.0137l.142.0852 4.783 2.7582a.7712.7712 0 0 0 .7806 0l5.8428-3.3685v2.3324a.0804.0804 0 0 1-.0332.0615L9.74 19.9502a4.4992 4.4992 0 0 1-6.1408-1.6464zM2.3408 7.8956a4.485 4.485 0 0 1 2.3655-1.9728V11.6a.7664.7664 0 0 0 .3879.6765l5.8144 3.3543-2.0201 1.1685a.0757.0757 0 0 1-.071 0l-4.8303-2.7865A4.504 4.504 0 0 1 2.3408 7.872zm16.5963 3.8558L13.1038 8.364 15.1192 7.2a.0757.0757 0 0 1 .071 0l4.8303 2.7913a4.4944 4.4944 0 0 1-.6765 8.1042v-5.6772a.79.79 0 0 0-.407-.667zm2.0107-3.0231l-.142-.0852-4.7735-2.7818a.7759.7759 0 0 0-.7854 0L9.409 9.2297V6.8974a.0662.0662 0 0 1 .0284-.0615l4.8303-2.7866a4.4992 4.4992 0 0 1 6.6802 4.66zM8.3065 12.863l-2.02-1.1638a.0804.0804 0 0 1-.038-.0567V6.0742a4.4992 4.4992 0 0 1 7.3757-3.4537l-.142.0805L8.704 5.459a.7948.7948 0 0 0-.3927.6813zm1.0976-2.3654l2.602-1.4998 2.6069 1.4998v2.9994l-2.5974 1.4997-2.6067-1.4997Z";

        private static string GetDefaultAntigravityExe()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return System.IO.Path.Combine(localAppData, @"Programs\antigravity\Antigravity.exe");
        }

        private static Geometry _openAiGeometry;
        private static bool _openAiTried;
        private static ImageSource _antigravityImage;
        private static bool _antigravityTried;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHDefExtractIcon(string pszIconFile, int iIndex, uint uFlags, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIconSize);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static FrameworkElement CreateProviderLogo(string providerId, double size, bool isLight)
        {
            if (providerId == "codex")
            {
                return CreateCodexLogo(size, isLight);
            }
            if (providerId == "antigravity")
            {
                return CreateAntigravityLogo(size);
            }
            if (providerId == "claude" || providerId == "claude_code")
            {
                return CreateClaudeLogo(size);
            }
            return CreateGenericLogo(size, isLight);
        }

        // Taskbar badge: thin progress ring with the provider logo centered inside.
        public static FrameworkElement CreateRingBadge(string providerId, double percent, Color accent, ThemePalette pal, double size)
        {
            Grid g = new Grid();
            g.Width = size;
            g.Height = size;
            double thickness = Math.Max(2.0, size * 0.09);
            double radius = size / 2.0 - thickness / 2.0 - 0.5;
            Canvas ring = RingGauge.CreateRing(size, radius, thickness, percent, accent, pal.Track);
            g.Children.Add(ring);

            FrameworkElement logo = CreateProviderLogo(providerId, size * 0.52, pal.IsLight);
            logo.HorizontalAlignment = HorizontalAlignment.Center;
            logo.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(logo);
            return g;
        }

        private static FrameworkElement CreateCodexLogo(double size, bool isLight)
        {
            if (!_openAiTried)
            {
                _openAiTried = true;
                try
                {
                    Geometry geo = Geometry.Parse(OpenAIPath);
                    geo.Freeze();
                    _openAiGeometry = geo;
                }
                catch
                {
                    _openAiGeometry = null;
                }
            }

            Color fill = isLight ? Color.FromRgb(16, 16, 16) : Colors.White;
            if (_openAiGeometry != null)
            {
                Path p = new Path();
                p.Data = _openAiGeometry;
                p.Fill = ThemePalette.B(fill);
                p.Stretch = Stretch.Uniform;
                p.Width = size;
                p.Height = size;
                p.SnapsToDevicePixels = false;
                return p;
            }

            Ellipse e = new Ellipse();
            e.Width = size;
            e.Height = size;
            e.Stroke = ThemePalette.B(fill);
            e.StrokeThickness = Math.Max(1.2, size * 0.12);
            return e;
        }

        private static FrameworkElement CreateAntigravityLogo(double size)
        {
            if (!_antigravityTried)
            {
                _antigravityTried = true;
                _antigravityImage = TryExtractExeIcon(GetDefaultAntigravityExe(), 64);
            }

            if (_antigravityImage != null)
            {
                Image img = new Image();
                img.Source = _antigravityImage;
                img.Width = size;
                img.Height = size;
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                return img;
            }

            Viewbox vb = new Viewbox();
            vb.Width = size;
            vb.Height = size;
            Canvas c = new Canvas();
            c.Width = 24;
            c.Height = 24;
            LinearGradientBrush grad = new LinearGradientBrush();
            grad.StartPoint = new Point(0, 1);
            grad.EndPoint = new Point(1, 0);
            grad.GradientStops.Add(new GradientStop(Color.FromRgb(59, 130, 246), 0.0));
            grad.GradientStops.Add(new GradientStop(Color.FromRgb(124, 58, 237), 0.6));
            grad.GradientStops.Add(new GradientStop(Color.FromRgb(239, 68, 68), 1.0));
            grad.Freeze();
            Geometry archGeo = Geometry.Parse("M 3.5,20.5 C 7,10 10,3.5 12,3.5 C 14,3.5 17,10 20.5,20.5 C 17.5,16 15,14 12,14 C 9,14 6.5,16 3.5,20.5 Z");
            archGeo.Freeze();
            Path arch = new Path();
            arch.Data = archGeo;
            arch.Fill = grad;
            c.Children.Add(arch);
            vb.Child = c;
            return vb;
        }

        private static FrameworkElement CreateGenericLogo(double size, bool isLight)
        {
            Viewbox vb = new Viewbox();
            vb.Width = size;
            vb.Height = size;
            Canvas c = new Canvas();
            c.Width = 24;
            c.Height = 24;

            Brush fg = ThemePalette.B(isLight ? Color.FromRgb(100, 116, 139) : Color.FromRgb(148, 163, 184));
            Geometry geo = Geometry.Parse("M 4,4 H 10 V 10 H 4 Z M 14,4 H 20 V 10 H 14 Z M 4,14 H 10 V 20 H 4 Z M 14,14 H 20 V 20 H 14 Z");
            geo.Freeze();
            Path p = new Path();
            p.Data = geo;
            p.Fill = fg;
            c.Children.Add(p);
            vb.Child = c;
            return vb;
        }

        private static ImageSource TryExtractExeIcon(string exePath, int px)
        {
            IntPtr hLarge = IntPtr.Zero;
            IntPtr hSmall = IntPtr.Zero;
            try
            {
                if (!File.Exists(exePath)) return null;
                uint sizeArg = (uint)(px | (16 << 16));
                int hr = SHDefExtractIcon(exePath, 0, 0, out hLarge, out hSmall, sizeArg);
                if (hr == 0 && hLarge != IntPtr.Zero)
                {
                    BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(hLarge, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                using (SD.Icon ico = SD.Icon.ExtractAssociatedIcon(exePath))
                {
                    if (ico != null)
                    {
                        BitmapSource src2 = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        src2.Freeze();
                        return src2;
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (hLarge != IntPtr.Zero) DestroyIcon(hLarge);
                if (hSmall != IntPtr.Zero) DestroyIcon(hSmall);
            }
            return null;
        }

        private static FrameworkElement CreateClaudeLogo(double size)
        {
            Viewbox vb = new Viewbox();
            vb.Width = size;
            vb.Height = size;
            Canvas c = new Canvas();
            c.Width = 24;
            c.Height = 24;

            Brush brush = ThemePalette.B(Color.FromRgb(217, 119, 87));
            double cx = 12.0;
            double cy = 12.0;
            int rays = 12;
            for (int i = 0; i < rays; i++)
            {
                double angle = (i * (360.0 / rays) + (i % 2 == 0 ? 0.0 : 4.0)) * Math.PI / 180.0;
                double tip = (i % 3 == 0) ? 11.2 : ((i % 2 == 0) ? 10.0 : 9.0);
                double baseHalf = 1.15;
                double perp = angle + Math.PI / 2.0;

                Point pTip = new Point(cx + tip * Math.Cos(angle), cy + tip * Math.Sin(angle));
                Point pA = new Point(cx + baseHalf * Math.Cos(perp), cy + baseHalf * Math.Sin(perp));
                Point pB = new Point(cx - baseHalf * Math.Cos(perp), cy - baseHalf * Math.Sin(perp));

                PathFigure fig = new PathFigure();
                fig.StartPoint = pA;
                fig.IsClosed = true;
                fig.Segments.Add(new LineSegment(pTip, true));
                fig.Segments.Add(new LineSegment(pB, true));
                PathGeometry geo = new PathGeometry();
                geo.Figures.Add(fig);
                geo.Freeze();

                Path ray = new Path();
                ray.Data = geo;
                ray.Fill = brush;
                ray.Stroke = brush;
                ray.StrokeThickness = 0.6;
                ray.StrokeLineJoin = PenLineJoin.Round;
                c.Children.Add(ray);
            }

            Ellipse core = new Ellipse();
            core.Width = 3.6;
            core.Height = 3.6;
            core.Fill = brush;
            Canvas.SetLeft(core, cx - 1.8);
            Canvas.SetTop(core, cy - 1.8);
            c.Children.Add(core);

            vb.Child = c;
            return vb;
        }

        public static SD.Icon CreateTrayIcon()
        {
            using (SD.Bitmap bmp = new SD.Bitmap(32, 32))
            {
                using (SD.Graphics g = SD.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SD2.SmoothingMode.AntiAlias;
                    g.Clear(SD.Color.Transparent);

                    using (SD.Pen p1 = new SD.Pen(SD.Color.FromArgb(16, 163, 127), 3.6f))
                    {
                        p1.StartCap = SD2.LineCap.Round;
                        p1.EndCap = SD2.LineCap.Round;
                        g.DrawArc(p1, 4, 4, 24, 24, -90, 105);
                    }
                    using (SD.Pen p2 = new SD.Pen(SD.Color.FromArgb(124, 58, 237), 3.6f))
                    {
                        p2.StartCap = SD2.LineCap.Round;
                        p2.EndCap = SD2.LineCap.Round;
                        g.DrawArc(p2, 4, 4, 24, 24, 30, 105);
                    }
                    using (SD.Pen p3 = new SD.Pen(SD.Color.FromArgb(217, 119, 87), 3.6f))
                    {
                        p3.StartCap = SD2.LineCap.Round;
                        p3.EndCap = SD2.LineCap.Round;
                        g.DrawArc(p3, 4, 4, 24, 24, 150, 105);
                    }
                }

                IntPtr hIcon = IntPtr.Zero;
                try
                {
                    hIcon = bmp.GetHicon();
                    using (SD.Icon tmp = SD.Icon.FromHandle(hIcon))
                    {
                        return (SD.Icon)tmp.Clone();
                    }
                }
                finally
                {
                    if (hIcon != IntPtr.Zero) DestroyIcon(hIcon);
                }
            }
        }
    }
}
