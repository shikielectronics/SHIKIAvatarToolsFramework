using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace SHIKI.UI
{
    /// <summary>Attaches SHIKI styles, theme classes, and settings updates to a panel root.</summary>
    public static class ShikiPanel
    {
        private static readonly ConditionalWeakTable<VisualElement, PanelAttachment> Attachments =
            new ConditionalWeakTable<VisualElement, PanelAttachment>();

        public static void Attach(VisualElement root)
        {
            if (root == null)
                return;

            if (Attachments.TryGetValue(root, out var existing))
            {
                existing.Refresh();
                return;
            }

            var attachment = new PanelAttachment(root);
            Attachments.Add(root, attachment);
            attachment.Initialize();
        }

        /// <summary>Attaches styles and applies a font for the supplied UI language, if available.</summary>
        public static void Attach(VisualElement root, string language)
        {
            if (root == null)
                return;

            Attach(root);
            if (Attachments.TryGetValue(root, out var attachment))
                attachment.ApplyLanguage(language);
        }

        private enum CjkScript
        {
            None,
            Japanese,
            SimplifiedChinese,
            TraditionalChinese,
            Korean
        }

        private static class CjkFonts
        {
            private const HideFlags Transient = HideFlags.HideAndDontSave;
            private static readonly Dictionary<CjkScript, (FontAsset Asset, Font Source)> Fonts =
                new Dictionary<CjkScript, (FontAsset Asset, Font Source)>();
            private static readonly List<(FontAsset Asset, Font Source)> Retired =
                new List<(FontAsset Asset, Font Source)>();

            static CjkFonts()
            {
                AssemblyReloadEvents.beforeAssemblyReload += Release;
            }

            internal static FontAsset Get(CjkScript script)
            {
                if (Fonts.TryGetValue(script, out var cached))
                {
                    if (IsUsable(cached.Asset))
                        return cached.Asset;

                    ForgetInvalidFont(cached.Asset);
                    Retired.Add(cached);
                    Fonts.Remove(script);
                }

                var created = Create(script);
                if (created.Asset != null)
                    Fonts.Add(script, created);
                if (!ReferenceEquals(cached.Asset, null))
                {
                    foreach (var entry in Attachments)
                        entry.Value.ReplaceFont(cached.Asset, created.Asset);
                }
                return created.Asset;
            }

            internal static bool IsUsable(FontAsset asset)
            {
                if (asset == null || asset.material == null)
                    return false;
                var textures = asset.atlasTextures;
                int atlasCount = asset.atlasTextureCount;
                if (textures == null || atlasCount < 1 || textures.Length < atlasCount)
                    return false;
                for (int i = 0; i < atlasCount; i++)
                {
                    if (textures[i] == null)
                        return false;
                }

                // TextCore's direct OS faces reopen by family and style without a source Font.
                return asset.atlasPopulationMode == AtlasPopulationMode.DynamicOS ||
                    (asset.atlasPopulationMode == AtlasPopulationMode.Dynamic && asset.sourceFontFile != null);
            }

            private static (FontAsset Asset, Font Source) Create(CjkScript script)
            {
                string[] families;
                switch (Application.platform)
                {
                    case RuntimePlatform.WindowsEditor:
                        families = script switch
                        {
                            CjkScript.SimplifiedChinese => new[] { "Microsoft YaHei UI", "Microsoft YaHei" },
                            CjkScript.TraditionalChinese => new[] { "Microsoft JhengHei UI", "Microsoft JhengHei" },
                            CjkScript.Korean => new[] { "Malgun Gothic" },
                            _ => new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo" }
                        };
                        break;
                    case RuntimePlatform.OSXEditor:
                        families = script switch
                        {
                            CjkScript.SimplifiedChinese => new[] { "PingFang SC", "Hiragino Sans" },
                            CjkScript.TraditionalChinese => new[] { "PingFang TC", "PingFang HK" },
                            CjkScript.Korean => new[] { "Apple SD Gothic Neo" },
                            _ => new[] { "Hiragino Sans" }
                        };
                        break;
                    default:
                        return default;
                }

                var installed = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
                foreach (var family in families)
                {
                    if (!installed.Contains(family))
                        continue;

                    var created = TryCreate(family, useDirectOsFace: false, script);
                    if (created.Asset == null)
                        created = TryCreate(family, useDirectOsFace: true, script);
                    if (created.Asset != null)
                        return created;
                }
                return default;
            }

            private static string ProbeCharacters(CjkScript script) => script switch
            {
                CjkScript.Korean => "한국A",
                CjkScript.SimplifiedChinese => "汉A",
                CjkScript.TraditionalChinese => "漢A",
                _ => "あ漢A"
            };

            private static (FontAsset Asset, Font Source) TryCreate(string family, bool useDirectOsFace,
                CjkScript script)
            {
                Font source = null;
                FontAsset asset = null;
                bool accepted = false;
                try
                {
                    if (useDirectOsFace)
                    {
                        asset = FontAsset.CreateFontAsset(family, family == "Hiragino Sans" ? "W3" : "Regular");
                    }
                    else
                    {
                        source = Font.CreateDynamicFontFromOSFont(family, 90);
                        if (source == null)
                            return default;

                        asset = FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                            AtlasPopulationMode.Dynamic);
                    }

                    if (!IsUsable(asset))
                        return default;

                    asset.name = "SHIKI UI " + family;
                    var probe = ProbeCharacters(script);
                    asset.TryAddCharacters(probe);
                    foreach (var character in probe)
                    {
                        if (!asset.HasCharacter(character))
                            return default;
                    }

                    asset.hideFlags = Transient;
                    asset.material.hideFlags = Transient;
                    if (source != null)
                        source.hideFlags = Transient;
                    ProtectAtlasTextures(asset);
                    accepted = true;
                    return (asset, source);
                }
                catch (UnityException)
                {
                    return default;
                }
                finally
                {
                    if (!accepted && !ReferenceEquals(asset, null))
                        ForgetFontLookups(asset);
                }
            }

            internal static void ProtectAtlasTextures(FontAsset asset)
            {
                foreach (var texture in asset.atlasTextures)
                {
                    if (texture != null && texture.hideFlags != Transient)
                        texture.hideFlags = Transient;
                }
            }

            private const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

            private static void ForgetInvalidFont(FontAsset asset)
            {
                // Unity 2022.3 has no public API to remove an invalid font or atlas from TextCore.
                // Leave other fonts' pending uploads in place.
                RemoveQueued(asset, "k_FontAssets_FontFeaturesUpdateQueue");
                var textures = asset.atlasTextures;
                if (textures != null)
                {
                    foreach (var texture in textures)
                    {
                        if (!ReferenceEquals(texture, null) && texture == null)
                            RemoveQueued(texture, "k_FontAssets_AtlasTexturesUpdateQueue");
                    }
                }
                ForgetFontLookups(asset);
            }

            private static void ForgetFontLookups(FontAsset asset)
            {
                // These shortcuts can refer to another asset with the same family and style.
                // Remove only entries that point to our instance.
                var manager = typeof(FontAsset).Assembly.GetType("UnityEngine.TextCore.Text.TextResourceManager");
                RemoveFontShortcut("s_FontAssetNameReferenceLookup");
                RemoveFontShortcut("s_FontAssetFamilyNameAndStyleReferenceLookup");
                if (manager?.GetField("s_FontAssetReferences", StaticPrivate)?.GetValue(null) is IDictionary references)
                    references.Remove(asset.GetInstanceID());

                void RemoveFontShortcut(string field)
                {
                    if (!(manager?.GetField(field, StaticPrivate)?.GetValue(null) is IDictionary lookup))
                        return;
                    var keys = new List<object>();
                    foreach (DictionaryEntry entry in lookup)
                    {
                        if (ReferenceEquals(entry.Value, asset))
                            keys.Add(entry.Key);
                    }
                    foreach (var key in keys)
                        lookup.Remove(key);
                }
            }

            private static void RemoveQueued<T>(T entry, string queueField) where T : Object
            {
                var type = typeof(FontAsset);
                if (!(type.GetField(queueField, StaticPrivate)?.GetValue(null) is List<T> queue) ||
                    !(type.GetField(queueField + "Lookup", StaticPrivate)?.GetValue(null) is HashSet<int> lookup))
                    return;
                int index = queue.FindIndex(candidate => ReferenceEquals(candidate, entry));
                if (index < 0)
                    return;
                queue.RemoveAt(index);
                lookup.Remove(entry.GetInstanceID());
            }

            private static void Release()
            {
                // The domain owns the TextCore queues. Allow later unloading without destroying queued objects.
                foreach (var entry in Fonts.Values)
                    ReleaseProtection(entry);
                foreach (var entry in Retired)
                    ReleaseProtection(entry);
            }

            private static void ReleaseProtection((FontAsset Asset, Font Source) entry)
            {
                foreach (var texture in entry.Asset.atlasTextures ?? Array.Empty<Texture2D>())
                    AllowUnload(texture);
                AllowUnload(entry.Asset.material);
                AllowUnload(entry.Asset);
                AllowUnload(entry.Source);
            }

            private static void AllowUnload(Object resource)
            {
                if (resource != null)
                    resource.hideFlags &= ~HideFlags.DontUnloadUnusedAsset;
            }
        }

        private sealed class PanelAttachment
        {
            private readonly VisualElement m_Root;
            private readonly List<StyleSheet> m_StyleSheets = new List<StyleSheet>(4);
            private IVisualElementScheduledItem m_SkinPoll;
            private ShikiTheme m_CurrentTheme;
            private StyleFontDefinition? m_PreviousFont;
            private FontAsset m_AppliedFont;
            private string m_Language;
            private bool m_Active;

            internal PanelAttachment(VisualElement root)
            {
                m_Root = root;
            }

            internal void Initialize()
            {
                m_Root.AddToClassList("shiki-panel");
                // Pointer clicks and programmatic navigation must not leave a focus ring behind;
                // rings appear only after keyboard navigation, like :focus-visible in CSS.
                m_Root.AddToClassList("shiki--pointer-input");
                m_Root.RegisterCallback<PointerDownEvent>(OnPointerInput, TrickleDown.TrickleDown);
                m_Root.RegisterCallback<KeyDownEvent>(OnKeyboardInput, TrickleDown.TrickleDown);
                LoadStyle("Styles/shiki-tokens.uss");
                LoadStyle("Styles/shiki-base.uss");
                LoadStyle("Styles/shiki-utilities.uss");
                LoadStyle("Styles/shiki-components.uss");
                LoadStyle("Styles/shiki-motion.uss");

                m_Root.RegisterCallback<AttachToPanelEvent>(OnAttached);
                m_Root.RegisterCallback<DetachFromPanelEvent>(OnDetached);
                Refresh();
                if (m_Root.panel != null)
                    Activate();
            }

            internal void Refresh()
            {
                ApplyTheme(ShikiSettings.ResolvedTheme);
                ApplyReduceMotion(ShikiSettings.ReduceMotion);
            }

            private void OnPointerInput(PointerDownEvent evt) => SetInputMode("shiki--pointer-input", "shiki--keyboard-input");

            private void OnKeyboardInput(KeyDownEvent evt)
            {
                switch (evt.keyCode)
                {
                    case KeyCode.Tab:
                    case KeyCode.UpArrow:
                    case KeyCode.DownArrow:
                    case KeyCode.LeftArrow:
                    case KeyCode.RightArrow:
                        SetInputMode("shiki--keyboard-input", "shiki--pointer-input");
                        break;
                }
            }

            private void SetInputMode(string active, string inactive)
            {
                if (m_Root.ClassListContains(active))
                    return;
                m_Root.AddToClassList(active);
                m_Root.RemoveFromClassList(inactive);
            }

            internal void ApplyLanguage(string language)
            {
                m_Language = language;
                var script = ScriptOf(language);
                var asset = script != CjkScript.None ? CjkFonts.Get(script) : null;
                if (asset == null)
                {
                    RestoreFont();
                    return;
                }

                SetFont(asset);
            }

            private static CjkScript ScriptOf(string language)
            {
                if (string.IsNullOrEmpty(language))
                    return CjkScript.None;

                if (string.Equals(language, "ja", StringComparison.OrdinalIgnoreCase) ||
                    language.StartsWith("ja-", StringComparison.OrdinalIgnoreCase))
                    return CjkScript.Japanese;

                if (string.Equals(language, "zh", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(language, "zh-CN", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(language, "zh-SG", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(language, "zh-Hans", StringComparison.OrdinalIgnoreCase) ||
                    language.StartsWith("zh-Hans-", StringComparison.OrdinalIgnoreCase))
                    return CjkScript.SimplifiedChinese;

                if (string.Equals(language, "zh-TW", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(language, "zh-HK", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(language, "zh-MO", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(language, "zh-Hant", StringComparison.OrdinalIgnoreCase) ||
                    language.StartsWith("zh-Hant-", StringComparison.OrdinalIgnoreCase))
                    return CjkScript.TraditionalChinese;

                if (string.Equals(language, "ko", StringComparison.OrdinalIgnoreCase) ||
                    language.StartsWith("ko-", StringComparison.OrdinalIgnoreCase))
                    return CjkScript.Korean;

                return CjkScript.None;
            }

            internal void ReplaceFont(FontAsset previous, FontAsset replacement)
            {
                if (!ReferenceEquals(m_AppliedFont, previous))
                    return;
                if (replacement == null)
                    RestoreFont();
                else
                    SetFont(replacement);
            }

            private void SetFont(FontAsset asset)
            {
                m_PreviousFont ??= m_Root.style.unityFontDefinition;
                m_AppliedFont = asset;
                m_Root.style.unityFontDefinition = FontDefinition.FromSDFFont(asset);
            }

            private void RestoreFont()
            {
                if (!m_PreviousFont.HasValue)
                    return;
                m_Root.style.unityFontDefinition = m_PreviousFont.Value;
                m_PreviousFont = null;
                m_AppliedFont = null;
            }

            private void LoadStyle(string relativePath)
            {
                var path = ShikiAssetPaths.Combine(ShikiAssetPaths.PackageFolder, relativePath);
                if (string.IsNullOrEmpty(path))
                {
                    Debug.LogError("SHIKI.UI could not locate SHIKI.UI.Editor.asmdef to load its style sheets.");
                    return;
                }

                var styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(path);
                if (styleSheet == null)
                {
                    Debug.LogError("SHIKI.UI style sheet was not found at " + path + ".");
                    return;
                }

                m_Root.styleSheets.Add(styleSheet);
                m_StyleSheets.Add(styleSheet);
            }

            private void PollEditorSkin()
            {
                ShikiSettings.RefreshSystemTheme();
                var theme = ShikiSettings.ResolvedTheme;
                if (theme != m_CurrentTheme)
                    ApplyTheme(theme);

                if (m_PreviousFont.HasValue)
                {
                    if (CjkFonts.IsUsable(m_AppliedFont))
                        CjkFonts.ProtectAtlasTextures(m_AppliedFont);
                    else
                        ApplyLanguage(m_Language);
                }
            }

            private void OnAttached(AttachToPanelEvent evt)
            {
                Activate();
            }

            private void Activate()
            {
                if (m_Active)
                    return;

                m_Active = true;
                ShikiSettings.ThemeChanged += OnThemeChanged;
                ShikiSettings.ReduceMotionChanged += OnReduceMotionChanged;
                m_SkinPoll = m_Root.schedule.Execute(PollEditorSkin).Every(500);
                Refresh();
            }

            private void OnThemeChanged(ShikiTheme theme)
            {
                ApplyTheme(theme);
            }

            private void OnReduceMotionChanged(bool reduceMotion)
            {
                ApplyReduceMotion(reduceMotion);
            }

            private void ApplyTheme(ShikiTheme theme)
            {
                m_CurrentTheme = theme;
                m_Root.RemoveFromClassList("shiki-theme-dark");
                m_Root.RemoveFromClassList("shiki-theme-light");
                m_Root.AddToClassList(theme == ShikiTheme.Dark ? "shiki-theme-dark" : "shiki-theme-light");
            }

            private void ApplyReduceMotion(bool reduceMotion)
            {
                if (reduceMotion)
                    m_Root.AddToClassList("shiki-reduce-motion");
                else
                    m_Root.RemoveFromClassList("shiki-reduce-motion");
            }

            private void OnDetached(DetachFromPanelEvent evt)
            {
                if (m_Active)
                {
                    ShikiSettings.ThemeChanged -= OnThemeChanged;
                    ShikiSettings.ReduceMotionChanged -= OnReduceMotionChanged;
                    m_Active = false;
                }

                m_Root.UnregisterCallback<AttachToPanelEvent>(OnAttached);
                m_Root.UnregisterCallback<DetachFromPanelEvent>(OnDetached);
                m_Root.UnregisterCallback<PointerDownEvent>(OnPointerInput, TrickleDown.TrickleDown);
                m_Root.UnregisterCallback<KeyDownEvent>(OnKeyboardInput, TrickleDown.TrickleDown);
                m_Root.RemoveFromClassList("shiki--pointer-input");
                m_Root.RemoveFromClassList("shiki--keyboard-input");
                m_SkinPoll?.Pause();

                foreach (var styleSheet in m_StyleSheets)
                    m_Root.styleSheets.Remove(styleSheet);

                m_Root.RemoveFromClassList("shiki-panel");
                m_Root.RemoveFromClassList("shiki-theme-dark");
                m_Root.RemoveFromClassList("shiki-theme-light");
                m_Root.RemoveFromClassList("shiki-reduce-motion");
                RestoreFont();
                Attachments.Remove(m_Root);
            }
        }
    }
}
