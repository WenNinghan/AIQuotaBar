using System;
using System.Globalization;

namespace AIQuotaBar
{
    // Lightweight built-in EN / ZH localization engine (zero external resource DLLs).
    public static class L10n
    {
        private static string _mode = "auto";
        private static bool _isZh = DetectSystemChinese();

        public static bool IsZh
        {
            get { return _isZh; }
        }

        public static string Mode
        {
            get { return _mode; }
        }

        public static string CurrentCode
        {
            get { return _isZh ? "zh" : "en"; }
        }

        private static bool DetectSystemChinese()
        {
            try
            {
                string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                return string.Equals(iso, "zh", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static void SetLanguage(string mode)
        {
            string norm = string.IsNullOrEmpty(mode) ? "auto" : mode.Trim().ToLowerInvariant();
            if (norm == "en" || norm == "en-us" || norm == "english")
            {
                _mode = "en";
                _isZh = false;
            }
            else if (norm == "zh" || norm == "zh-cn" || norm == "cn" || norm == "chinese")
            {
                _mode = "zh";
                _isZh = true;
            }
            else
            {
                _mode = "auto";
                _isZh = DetectSystemChinese();
            }
        }

        public static string T(string en, string zh)
        {
            return _isZh ? zh : en;
        }

        public static string WindowLabel(int windowMinutes)
        {
            if (windowMinutes >= 9000) return T("7-Day", "7 天");
            if (windowMinutes >= 250 && windowMinutes <= 360) return T("5-Hour", "5 小时");
            if (windowMinutes >= 1440)
            {
                int days = Math.Max(1, (int)Math.Round(windowMinutes / 1440.0));
                return _isZh ? string.Format("{0} 天", days) : string.Format("{0}-Day", days);
            }
            int hrs = Math.Max(1, (int)Math.Round(windowMinutes / 60.0));
            return _isZh ? string.Format("{0} 小时", hrs) : string.Format("{0}-Hour", hrs);
        }

        public static string WindowShort(int windowMinutes)
        {
            if (windowMinutes >= 9000) return T("7d", "周");
            if (windowMinutes >= 250 && windowMinutes <= 360) return "5h";
            if (windowMinutes >= 1440) return T("d", "天");
            return string.Format("{0}h", Math.Max(1, (int)Math.Round(windowMinutes / 60.0)));
        }

        public static string WeekdayShort(DayOfWeek dow)
        {
            if (_isZh)
            {
                string[] zh = new string[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
                return zh[(int)dow];
            }
            string[] en = new string[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
            return en[(int)dow];
        }

        public static string LocalizePoolTag(string providerId, string poolTag)
        {
            if (string.IsNullOrEmpty(poolTag)) return "";
            if (providerId == "antigravity" && (poolTag == "Gemini 池" || poolTag == "Gemini Pool"))
            {
                return T("Gemini Pool", "Gemini 池");
            }
            if (providerId == "claude" && (poolTag == "反重力池" || poolTag == "Antigravity Pool"))
            {
                return T("Antigravity Pool", "反重力池");
            }
            if (providerId == "claude_code" && (poolTag == "本地 CLI" || poolTag == "Local CLI" || poolTag == "自接 / API" || poolTag == "Direct / API"))
            {
                return T("Local CLI", "本地 CLI");
            }
            return poolTag;
        }
    }
}
