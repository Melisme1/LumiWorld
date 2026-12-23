#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Configures and applies the official LumiWorld Bakudrift Modern Squircle app icon
    /// to Unity PlayerSettings (Default Icon, inherited by Windows/macOS/Linux Standalone).
    /// Auto-applies once on editor load only when Default Icon is currently unassigned.
    /// </summary>
    [InitializeOnLoad]
    public static class GameIconSetupUtility
    {
        public const string GoldRimSquirclePath =
            "Assets/Acs/Art/UI/GameIcon/LumiWorld_Bakudrift_v2_gold_rim_Squircle.png";

        public const string CleanSquirclePath =
            "Assets/Acs/Art/UI/GameIcon/LumiWorld_Bakudrift_v1_clean_Squircle.png";

        static GameIconSetupUtility()
        {
            EditorApplication.delayCall += AutoApplyIfUnassigned;
        }

        private static void AutoApplyIfUnassigned()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            Texture2D[] currentDefaults = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            if (currentDefaults != null && currentDefaults.Length > 0 && currentDefaults[0] != null)
                return;

            if (AssetDatabase.LoadAssetAtPath<Texture2D>(GoldRimSquirclePath) == null)
                return;

            ApplyIconAtPath(GoldRimSquirclePath, "Bakudrift v2 Gold Rim Squircle (auto-initialized)");
        }

        [MenuItem("LumiWorld/Art/Apply Game Icon (Bakudrift Gold Rim)")]
        public static void ApplyGoldRimIcon()
        {
            ApplyIconAtPath(GoldRimSquirclePath, "Bakudrift v2 Gold Rim Squircle");
        }

        [MenuItem("LumiWorld/Art/Apply Game Icon (Bakudrift Clean)")]
        public static void ApplyCleanIcon()
        {
            ApplyIconAtPath(CleanSquirclePath, "Bakudrift v1 Clean Squircle");
        }

        private static void ApplyIconAtPath(string assetPath, string label)
        {
            ConfigureAppIconImporter(assetPath);

            Texture2D iconTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (iconTexture == null)
            {
                Debug.LogError($"[LumiWorld GameIcon] Could not load icon texture at '{assetPath}'.");
                return;
            }

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTexture }, IconKind.Any);
            // Clear Standalone overrides so Windows/macOS/Linux inherit the crisp 1024x1024 Default Icon cleanly.
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, new Texture2D[0], IconKind.Application);
            AssetDatabase.SaveAssets();

            Debug.Log($"[LumiWorld GameIcon] Applied '{label}' ({assetPath}) to PlayerSettings Default Icon.");
        }

        private static void ConfigureAppIconImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                return;

            bool changed = false;

            if (importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                changed = true;
            }

            if (importer.textureShape != TextureImporterShape.Texture2D)
            {
                importer.textureShape = TextureImporterShape.Texture2D;
                changed = true;
            }

            if (!importer.sRGBTexture)
            {
                importer.sRGBTexture = true;
                changed = true;
            }

            if (importer.alphaSource != TextureImporterAlphaSource.FromInput)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                changed = true;
            }

            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }

            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                changed = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }

            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                changed = true;
            }

            if (importer.maxTextureSize != 1024)
            {
                importer.maxTextureSize = 1024;
                changed = true;
            }

            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }
    }
}
#endif
