#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Guardians.Editor
{
    /// <summary>
    /// Automatically configures Guardian model FBX clips (Legacy looping FlyPatrol / Sleep)
    /// and Guardian portrait sprites (Sprite + Kaiser/Trilinear mipmaps per LumiWorld art standard).
    /// </summary>
    public sealed class GoatAssetImportSettings : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            bool isGuardian = assetPath.IndexOf("/Resources/Guardians/", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isBoss = assetPath.IndexOf("/Resources/Bosses/", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isEventUi = assetPath.IndexOf("/Resources/Events/", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isGuardian && !isBoss && !isEventUi)
                return;

            var importer = (TextureImporter)assetImporter;
            // Keep 3D model diffuse textures as Default (not Sprite) so URP Lit can bind _BaseMap cleanly
            if (assetPath.IndexOf("_Diffuse", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                importer.textureType = TextureImporterType.Default;
                importer.maxTextureSize = 1024;
                importer.sRGBTexture = true;
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = assetPath.IndexOf("Boss_Bg_", System.StringComparison.OrdinalIgnoreCase) >= 0 ? 1024 : 512;
            importer.alphaIsTransparency = true;
        }

        private void OnPreprocessModel()
        {
            bool isGuardian = assetPath.IndexOf("/Resources/Guardians/", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isBoss = assetPath.IndexOf("/Resources/Bosses/", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isGuardian && !isBoss)
                return;

            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        private void OnPostprocessModel(GameObject g)
        {
            bool isGuardian = assetPath.IndexOf("/Resources/Guardians/", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isBoss = assetPath.IndexOf("/Resources/Bosses/", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isGuardian && !isBoss)
                return;

            var importer = (ModelImporter)assetImporter;
            if (importer.clipAnimations == null || importer.clipAnimations.Length == 0)
            {
                var clips = importer.defaultClipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        clips[i].loopTime = true;
                        clips[i].wrapMode = WrapMode.Loop;
                    }
                    importer.clipAnimations = clips;
                }
            }
        }
    }
}
#endif
