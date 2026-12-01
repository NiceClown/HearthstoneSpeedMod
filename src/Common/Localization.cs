using System;
using System.Globalization;

namespace SpeedModCore
{
    /// <summary>
    /// Shared UI & data localization helper ("auto", "ru", "en"). C# 5 compatible.
    /// </summary>
    public static class Loc
    {
        public static string Setting = "auto";

        public static bool SystemIsRu
        {
            get
            {
                try
                {
                    CultureInfo ui = CultureInfo.CurrentUICulture;
                    if (ui != null && ui.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                    CultureInfo cur = CultureInfo.CurrentCulture;
                    if (cur != null && cur.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                catch
                {
                }
                return false;
            }
        }

        public static bool IsRu
        {
            get
            {
                if (string.Equals(Setting, "ru", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(Setting, "en", StringComparison.OrdinalIgnoreCase)) return false;
                return SystemIsRu;
            }
        }

        public static string ResolvedCode
        {
            get { return IsRu ? "ru" : "en"; }
        }

        public static string HearthstoneJsonLocale
        {
            get { return IsRu ? "ruRU" : "enUS"; }
        }

        public static string Normalize(string lang)
        {
            if (string.IsNullOrEmpty(lang)) return "auto";
            string s = lang.Trim().ToLowerInvariant();
            if (s == "ru" || s == "ru-ru" || s == "ruru" || s == "russian") return "ru";
            if (s == "en" || s == "en-us" || s == "enus" || s == "english") return "en";
            return "auto";
        }

        public static void SetLanguage(string lang)
        {
            Setting = Normalize(lang);
        }

        public static string T(string ru, string en)
        {
            return IsRu ? ru : en;
        }
    }
}
