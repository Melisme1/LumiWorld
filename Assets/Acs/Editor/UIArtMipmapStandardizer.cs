using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Enforces LumiWorld's confirmed UI Sprite downscale quality standard (AGENTS.md Section 5, 2026-12-21):
    ///  - Keeps lossless 1024x1024 RGBA PNG masters untouched on disk
    ///  - Enables Mip Maps with Kaiser filtering + Trilinear sampling to eliminate minification aliasing
    ///    when icons/avatars are rendered in small 24-56 px UI slots
    ///  - Caps imported GPU texture size to 512 px (saving ~4x VRAM while remaining crisp on 4K displays)
    ///  - Preserves NPOT aspect ratios (NPOTScale = None) and existing sprite slicing / GUID metadata
    /// </summary>
    public sealed class UIArtMipmapStandardizer : AssetPostprocessor
    {
        private const int TargetMaxTextureSize = 512;

        private static readonly string[] TargetRoots =
        {
            "Assets/Acs/Icons/",
            "Assets/Project/Resources/CreatureAvatars/",
            "Assets/Resources/CreatureAvatars/",
            "Assets/Acs/Art/UI/Resources/UI/Production/Creatures/",
            "Assets/Acs/Art/UI/Resources/UI/Production/Harmony/",
            "Assets/Acs/Art/UI/Resources/UI/Production/Art/",
            "Assets/Acs/UI Cards/AffinityBadges/"
        };

        private static readonly string[] ExcludedFileNames =
        {
            "preview_sheet.png",
            "readability_64_96.png"
        };

        private void OnPreprocessTexture()
        {
            if (!IsManagedUIArtPath(assetPath))
                return;

            var importer = assetImporter as TextureImporter;
            if (importer == null)
                return;

            ApplyStandardSettings(importer);
        }

        [MenuItem("LumiWorld/Art/Standardize UI Icons & Avatars (Kaiser Mipmaps)")]
        public static void StandardizeAllUIArt()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[]
            {
                "Assets/Acs/Icons",
                "Assets/Project/Resources/CreatureAvatars",
                "Assets/Resources/CreatureAvatars",
                "Assets/Acs/Art/UI/Resources/UI/Production/Creatures",
                "Assets/Acs/Art/UI/Resources/UI/Production/Harmony",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art",
                "Assets/Acs/UI Cards/AffinityBadges"
            });

            int checkedCount = 0;
            int updatedCount = 0;

            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (!IsManagedUIArtPath(path))
                        continue;

                    checkedCount++;
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null)
                        continue;

                    if (ApplyStandardSettings(importer))
                    {
                        importer.SaveAndReimport();
                        updatedCount++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }

            Debug.Log($"[LumiWorld UI Art] Standardized Kaiser Trilinear Mipmaps: updated {updatedCount}/{checkedCount} UI sprites.");
        }

        public static bool IsManagedUIArtPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return false;

            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return false;

            string fileName = Path.GetFileName(normalized);
            for (int i = 0; i < ExcludedFileNames.Length; i++)
            {
                if (string.Equals(fileName, ExcludedFileNames[i], StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Skip large vertical illustration plates (L-01, L-02, L-03) inside Production/Art.
            if (normalized.IndexOf("/UI/Production/Art/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                fileName.StartsWith("L-", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            for (int i = 0; i < TargetRoots.Length; i++)
            {
                if (normalized.StartsWith(TargetRoots[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool ApplyStandardSettings(TextureImporter importer)
        {
            bool changed = false;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }

            if (!importer.mipmapEnabled)
            {
                importer.mipmapEnabled = true;
                changed = true;
            }

            if (importer.mipmapFilter != TextureImporterMipFilter.KaiserFilter)
            {
                importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                changed = true;
            }

            if (importer.filterMode != FilterMode.Trilinear)
            {
                importer.filterMode = FilterMode.Trilinear;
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

            if (importer.maxTextureSize > TargetMaxTextureSize)
            {
                importer.maxTextureSize = TargetMaxTextureSize;
                changed = true;
            }

            TextureImporterPlatformSettings defaultPlatform = importer.GetDefaultPlatformTextureSettings();
            if (defaultPlatform.maxTextureSize > TargetMaxTextureSize)
            {
                defaultPlatform.maxTextureSize = TargetMaxTextureSize;
                importer.SetPlatformTextureSettings(defaultPlatform);
                changed = true;
            }

            return changed;
        }
    }
}
