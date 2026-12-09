using System.Windows.Media;

namespace AIQuotaBar
{
    public class ThemePalette
    {
        public bool IsLight;
        public Color TextPrimary;
        public Color TextSecondary;
        public Color TextTertiary;
        public Color CardFill;
        public Color CardStroke;
        public Color Track;
        public Color FooterFill;
        public Color Divider;
        public Color ButtonFill;
        public Color ButtonStroke;
        public Color ButtonHover;
        public Color SolidBackground;
        public Color HoverFill;
        public Color HoverStroke;
        public Color IdleHitFill;
        public Color BadgeFill;
        public Color BadgeText;
        public Color CacheBadgeFill;
        public Color CacheBadgeText;
        public Color AccentFill;
        public Color AccentText;
        public Color DangerText;
        public Color WarnText;
        public Color CritText;
        public Color WarnFill;
        public Color CritFill;

        // 0 = ok, 1 = low (<=25% left), 2 = critical (<=10% left)
        public static int Severity(double remainingPercent)
        {
            if (remainingPercent <= 10.0) return 2;
            if (remainingPercent <= 25.0) return 1;
            return 0;
        }

        public Color SeverityText(double remainingPercent)
        {
            int s = Severity(remainingPercent);
            if (s == 2) return CritText;
            if (s == 1) return WarnText;
            return TextPrimary;
        }

        public Color SeverityAccent(double remainingPercent, Color normal)
        {
            int s = Severity(remainingPercent);
            if (s == 2) return CritText;
            if (s == 1) return WarnText;
            return normal;
        }

        public static ThemePalette Create(bool isLight)
        {
            ThemePalette p = new ThemePalette();
            p.IsLight = isLight;
            Color accent = Win32Helper.GetSystemAccentColor(isLight);
            p.AccentFill = accent;
            p.AccentText = isLight ? Colors.White : Color.FromRgb(0, 0, 0);

            if (isLight)
            {
                p.TextPrimary = Color.FromRgb(27, 27, 27);
                p.TextSecondary = Color.FromRgb(96, 96, 96);
                p.TextTertiary = Color.FromRgb(138, 138, 138);
                p.CardFill = Color.FromArgb(185, 255, 255, 255);
                p.CardStroke = Color.FromArgb(18, 0, 0, 0);
                p.Track = Color.FromArgb(30, 0, 0, 0);
                p.FooterFill = Color.FromArgb(10, 0, 0, 0);
                p.Divider = Color.FromArgb(20, 0, 0, 0);
                p.ButtonFill = Color.FromArgb(200, 255, 255, 255);
                p.ButtonStroke = Color.FromArgb(22, 0, 0, 0);
                p.ButtonHover = Color.FromArgb(140, 249, 249, 249);
                p.SolidBackground = Color.FromRgb(243, 243, 243);
                p.HoverFill = Color.FromArgb(150, 255, 255, 255);
                p.HoverStroke = Color.FromArgb(20, 0, 0, 0);
                p.IdleHitFill = Color.FromArgb(1, 255, 255, 255);
                p.BadgeFill = Color.FromArgb(12, 0, 0, 0);
                p.BadgeText = Color.FromRgb(96, 96, 96);
                p.CacheBadgeFill = Color.FromRgb(255, 244, 206);
                p.CacheBadgeText = Color.FromRgb(157, 93, 0);
                p.DangerText = Color.FromRgb(196, 43, 28);
                p.WarnText = Color.FromRgb(196, 110, 0);
                p.CritText = Color.FromRgb(196, 43, 28);
                p.WarnFill = Color.FromRgb(255, 244, 206);
                p.CritFill = Color.FromRgb(253, 231, 233);
            }
            else
            {
                p.TextPrimary = Colors.White;
                p.TextSecondary = Color.FromRgb(200, 200, 200);
                p.TextTertiary = Color.FromRgb(150, 150, 150);
                p.CardFill = Color.FromArgb(16, 255, 255, 255);
                p.CardStroke = Color.FromArgb(28, 0, 0, 0);
                p.Track = Color.FromArgb(46, 255, 255, 255);
                p.FooterFill = Color.FromArgb(40, 0, 0, 0);
                p.Divider = Color.FromArgb(24, 255, 255, 255);
                p.ButtonFill = Color.FromArgb(18, 255, 255, 255);
                p.ButtonStroke = Color.FromArgb(22, 255, 255, 255);
                p.ButtonHover = Color.FromArgb(28, 255, 255, 255);
                p.SolidBackground = Color.FromRgb(32, 32, 32);
                p.HoverFill = Color.FromArgb(22, 255, 255, 255);
                p.HoverStroke = Color.FromArgb(16, 255, 255, 255);
                p.IdleHitFill = Color.FromArgb(1, 0, 0, 0);
                p.BadgeFill = Color.FromArgb(20, 255, 255, 255);
                p.BadgeText = Color.FromRgb(200, 200, 200);
                p.CacheBadgeFill = Color.FromArgb(60, 255, 193, 7);
                p.CacheBadgeText = Color.FromRgb(255, 214, 102);
                p.DangerText = Color.FromRgb(255, 153, 164);
                p.WarnText = Color.FromRgb(252, 200, 0);
                p.CritText = Color.FromRgb(255, 120, 135);
                p.WarnFill = Color.FromArgb(46, 252, 200, 0);
                p.CritFill = Color.FromArgb(46, 255, 120, 135);
            }
            return p;
        }

        public static ThemePalette ForApps()
        {
            return Create(Win32Helper.IsAppsLightTheme());
        }

        public static ThemePalette ForTaskbar()
        {
            return Create(Win32Helper.IsWindowsTaskbarLightTheme());
        }

        public static SolidColorBrush B(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static Color SafeParseColor(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            try
            {
                object obj = ColorConverter.ConvertFromString(hex.Trim());
                if (obj is Color) return (Color)obj;
            }
            catch
            {
            }
            return fallback;
        }
    }

    public static class UiFonts
    {
        public static readonly FontFamily Main = new FontFamily("MiSans, Noto Sans SC, Segoe UI Variable Text, Microsoft YaHei UI");
        public static readonly FontFamily Display = new FontFamily("MiSans, Segoe UI Variable Display, Noto Sans SC, Microsoft YaHei UI");
        public static readonly FontFamily Numeric = new FontFamily("Bahnschrift, MiSans, Segoe UI Variable Display");
    }
}
