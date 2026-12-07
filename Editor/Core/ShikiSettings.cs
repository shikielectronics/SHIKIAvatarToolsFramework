using System;
using UnityEditor;

namespace SHIKI.UI
{
    /// <summary>Persistent user preferences shared by SHIKI UI panels.</summary>
    public static class ShikiSettings
    {
        private const string ThemePreferenceKey = "SHIKI.UI.Theme";
        private const string ReduceMotionPreferenceKey = "SHIKI.UI.ReduceMotion";
        private static ShikiTheme? s_LastResolvedTheme;

        public static event Action<ShikiTheme> ThemeChanged;
        public static event Action<bool> ReduceMotionChanged;

        public static ShikiTheme Theme
        {
            get
            {
                var stored = EditorPrefs.GetString(ThemePreferenceKey, ShikiTheme.Auto.ToString());
                return Enum.TryParse(stored, true, out ShikiTheme value) && Enum.IsDefined(typeof(ShikiTheme), value)
                    ? value
                    : ShikiTheme.Auto;
            }
            set
            {
                if (!Enum.IsDefined(typeof(ShikiTheme), value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown SHIKI theme.");

                if (Theme == value)
                    return;

                EditorPrefs.SetString(ThemePreferenceKey, value.ToString());
                var resolved = ResolvedTheme;
                s_LastResolvedTheme = resolved;
                ThemeChanged?.Invoke(resolved);
            }
        }

        public static ShikiTheme ResolvedTheme => ResolveTheme(Theme, EditorGUIUtility.isProSkin);

        public static bool ReduceMotion
        {
            get => EditorPrefs.GetBool(ReduceMotionPreferenceKey, false);
            set
            {
                if (ReduceMotion == value)
                    return;

                EditorPrefs.SetBool(ReduceMotionPreferenceKey, value);
                ReduceMotionChanged?.Invoke(value);
            }
        }

        /// <summary>Resolves Auto without requiring access to the current Editor window.</summary>
        public static ShikiTheme ResolveTheme(ShikiTheme preference, bool isProSkin)
        {
            if (preference == ShikiTheme.Auto)
                return isProSkin ? ShikiTheme.Dark : ShikiTheme.Light;

            return Enum.IsDefined(typeof(ShikiTheme), preference) ? preference : ShikiTheme.Auto;
        }

        internal static void RefreshSystemTheme()
        {
            var resolved = ResolvedTheme;
            if (!s_LastResolvedTheme.HasValue)
            {
                s_LastResolvedTheme = resolved;
                return;
            }

            if (s_LastResolvedTheme.Value == resolved)
                return;

            s_LastResolvedTheme = resolved;
            ThemeChanged?.Invoke(resolved);
        }
    }
}
