using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SHIKI.UI.Icons
{
    /// <summary>Loads and caches SHIKI icon SVG sources and parsed paths.</summary>
    public static class IconRegistry
    {
        private static readonly Dictionary<string, string> Sources = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, SvgDocument> Parsed =
            new Dictionary<string, SvgDocument>(StringComparer.Ordinal);
        private static IReadOnlyList<string> s_Names;
        private static bool s_Loaded;

        public static IReadOnlyList<string> Names
        {
            get
            {
                EnsureLoaded();
                return s_Names;
            }
        }

        public static bool TryGetSvgSource(string name, out string source)
        {
            EnsureLoaded();
            return Sources.TryGetValue(name, out source);
        }

        public static string GetSvgSource(string name)
        {
            if (TryGetSvgSource(name, out var source))
                return source;
            throw new KeyNotFoundException("SHIKI icon not found: " + name);
        }

        public static SvgIcon CreateIcon(string name, bool fill = false)
        {
            return new SvgIcon(name, GetDocument(name), fill);
        }

        internal static IReadOnlyList<SvgSubpath> GetPaths(string name)
        {
            return GetDocument(name).Subpaths;
        }

        internal static SvgDocument GetDocument(string name)
        {
            EnsureLoaded();
            if (Parsed.TryGetValue(name, out var document))
                return document;

            if (!Sources.TryGetValue(name, out var source))
                throw new KeyNotFoundException("SHIKI icon not found: " + name);

            document = SvgPathParser.ParseSvgDocument(source);
            Parsed.Add(name, document);
            return document;
        }

        private static void EnsureLoaded()
        {
            if (s_Loaded)
                return;

            s_Loaded = true;
            var packageFolder = SHIKI.UI.ShikiAssetPaths.PackageFolder;
            var iconFolder = SHIKI.UI.ShikiAssetPaths.Combine(packageFolder, "Icons/svg");
            if (string.IsNullOrEmpty(iconFolder))
            {
                Debug.LogError("SHIKI.UI could not locate its Icons/svg folder.");
                s_Names = Array.Empty<string>();
                return;
            }

            LoadFolder(iconFolder, string.Empty);
            var brandFolder = SHIKI.UI.ShikiAssetPaths.Combine(packageFolder, "Icons/brand");
            if (!string.IsNullOrEmpty(brandFolder))
                LoadFolder(brandFolder, "brand/");

            s_Names = Sources.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        }

        private static void LoadFolder(string folder, string namePrefix)
        {
            var guids = AssetDatabase.FindAssets(string.Empty, new[] { folder });
            foreach (var guid in guids)
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.Equals(Path.GetExtension(assetPath), ".svg", StringComparison.OrdinalIgnoreCase))
                    continue;

                var iconName = namePrefix + Path.GetFileNameWithoutExtension(assetPath);
                var textAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
                var source = textAsset != null ? textAsset.text : ReadSvgFile(assetPath);
                if (!string.IsNullOrEmpty(source))
                    Sources[iconName] = source;
            }

        }

        private static string ReadSvgFile(string assetPath)
        {
            try
            {
                var projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
                var fullPath = string.IsNullOrEmpty(projectRoot)
                    ? Path.GetFullPath(assetPath)
                    : Path.GetFullPath(Path.Combine(projectRoot, assetPath));
                return File.Exists(fullPath) ? File.ReadAllText(fullPath) : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("SHIKI.UI could not read SVG icon at " + assetPath + ": " + exception.Message);
                return null;
            }
        }
    }
}
