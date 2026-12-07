using System.IO;
using UnityEditor;

namespace SHIKI.UI
{
    internal static class ShikiAssetPaths
    {
        private const string AssemblyDefinitionFileName = "SHIKI.UI.Editor.asmdef";

        internal static string PackageFolder
        {
            get
            {
                var guids = AssetDatabase.FindAssets("SHIKI.UI.Editor");
                foreach (var guid in guids)
                {
                    var assetPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (!string.Equals(Path.GetFileName(assetPath), AssemblyDefinitionFileName, System.StringComparison.Ordinal))
                        continue;

                    return Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
                }

                return null;
            }
        }

        internal static string Combine(string folder, string relativePath)
        {
            return string.IsNullOrEmpty(folder) ? null : (folder + "/" + relativePath).Replace('\\', '/');
        }
    }
}
