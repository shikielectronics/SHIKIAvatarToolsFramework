using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace SHIKI.UI
{
    /// <summary>Language choices shared by SHIKI editor windows.</summary>
    public static class ShikiLanguage
    {
        public static readonly string[] Settings = { "Auto", "ja", "en", "zh-Hans", "zh-Hant", "ko" };
        public static readonly string[] Names = { "Auto", "日本語", "English", "简体中文", "繁體中文", "한국어" };
        public static readonly string[] Codes = { "AUTO", "JP", "EN", "CN", "TW", "KR" };

        public static int IndexOf(string setting)
        {
            int index = Array.IndexOf(Settings, setting);
            return index < 0 ? 0 : index;
        }

        public static string LanguageCode(int index) =>
            index >= 0 && index < Codes.Length ? Codes[index] : Codes[0];

        public static string Name(int index) =>
            index >= 0 && index < Names.Length ? Names[index] : Names[0];

        /// <summary>Resolves Auto using the editor language, then the operating system language.</summary>
        public static int ResolveIndex(string setting)
        {
            if (string.Equals(setting, "ja", StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(setting, "en", StringComparison.OrdinalIgnoreCase)) return 2;
            if (string.Equals(setting, "zh-Hans", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(setting, "zh-CN", StringComparison.OrdinalIgnoreCase)) return 3;
            if (string.Equals(setting, "zh-Hant", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(setting, "zh-TW", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(setting, "zh-HK", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(setting, "zh-MO", StringComparison.OrdinalIgnoreCase)) return 4;
            if (string.Equals(setting, "ko", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(setting, "ko-KR", StringComparison.OrdinalIgnoreCase)) return 5;

            try
            {
                var type = typeof(Editor).Assembly.GetType("UnityEditor.LocalizationDatabase");
                const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                var property = type?.GetProperty("currentEditorLanguage", flags);
                var method = type?.GetMethod("GetCurrentEditorLanguage", flags, null, Type.EmptyTypes, null);
                var language = (property != null ? property.GetValue(null) : method?.Invoke(null, null))?.ToString();
                if (!string.IsNullOrEmpty(language))
                {
                    if (language.IndexOf("Japanese", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        language.StartsWith("ja", StringComparison.OrdinalIgnoreCase)) return 1;
                    if (language.IndexOf("ChineseTraditional", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        language.IndexOf("TraditionalChinese", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        language.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase) ||
                        language.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                        language.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase)) return 4;
                    if (language.IndexOf("ChineseSimplified", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        language.IndexOf("SimplifiedChinese", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        language.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase)) return 3;
                    if (language.IndexOf("Korean", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        language.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) return 5;
                    return 2;
                }
            }
            catch (Exception)
            {
                // Internal Unity API may change; fall back to the operating system language.
            }

            switch (Application.systemLanguage)
            {
                case SystemLanguage.Japanese: return 1;
                case SystemLanguage.ChineseTraditional: return 4;
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified: return 3;
                case SystemLanguage.Korean: return 5;
                default: return 2;
            }
        }

        /// <summary>Returns an actual locale code (never Auto) for ShikiPanel font selection.</summary>
        public static string ResolvedCode(string setting) =>
            Settings[Mathf.Clamp(ResolveIndex(setting), 1, Settings.Length - 1)];
    }
}
