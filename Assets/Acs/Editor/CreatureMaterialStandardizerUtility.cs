using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Standardizes creature PBR materials across Islands 2, 3, 4 and Hybrids so Meshy/glTFast
    /// creatures match their clean Meshy preview look inside Unity URP without metallic JPEG speckle,
    /// harsh DepthNormals SSAO grain, or backface shadow self-acne.
    ///
    /// Preserves:
    ///   - 100% of .glb / .prefab / existing .mat GUIDs
    ///   - Special translucent/optical slots (Cresselune MoonRelic optical shader, Prismfin CrystalWing)
    ///   - Double-sided culling (_Cull = 0) on the 6 audited open-shell meshes (Ashplume, Prismfin,
    ///     Breezehorn, Prismagale, Quetzalcroak, Silenepuff)
    /// </summary>
    public static class CreatureMaterialStandardizerUtility
    {
        public const float OptionBMeshyDetailNormalScale = 0.30f;
        public const float OptionAUltraSmoothNormalScale = 0.00f;

        private const string ZooPrefabFolder = "Assets/Zoo_model3d/model_anm";
        private const string ResourcesPrefabFolder = "Assets/Project/Resources/CreatureModels";
        private const string Island2MaterialsFolder = "Assets/Zoo_model3d/animation/Materials";

        private static readonly string[] GlbFolders =
        {
            "Assets/Zoo_model3d/animation/Island4",
            "Assets/Zoo_model3d/animation/Island3",
            "Assets/Zoo_model3d/animation/Hybrids"
        };

        // Audited in Blender 5.3.1: only these 6 species have open boundary edges on wings/frills
        // and therefore must remain double-sided (_Cull = 0). All other 30 GLBs are closed shells.
        private static readonly HashSet<string> OpenShellSpecies = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Ashplume",
            "Prismfin",
            "Breezehorn",
            "Prismagale",
            "Quetzalcroak",
            "Silenepuff"
        };

        // Satin-sheen crystal/gem/opal/ice-carapace species keep slightly lower roughness than matte fur/feathers.
        private static readonly HashSet<string> SatinCrystalSpecies = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Ambersting",
            "Prismfin",
            "Miraray",
            "Laprism",
            "Narvelis",
            "Cresselune",
            "Glacistalk",
            "Auroradon"
        };

        // Two Island 2 materials missed by the earlier metallicFactor=0 pass.
        private static readonly string[] Island2MissedMaterials =
        {
            "echhoa_anm.mat",
            "thiennga_anm.mat"
        };

        [MenuItem("Tools/LumiWorld/Creatures/Standardize All Creature Materials (Option B — Meshy Detail, Recommended)")]
        public static void StandardizeAllOptionB()
        {
            StandardizeAll(OptionBMeshyDetailNormalScale, "Option B (Meshy Detail, normalScale=0.30)");
        }

        [MenuItem("Tools/LumiWorld/Creatures/Standardize All Creature Materials (Option A — Ultra Smooth, No Normal)")]
        public static void StandardizeAllOptionA()
        {
            StandardizeAll(OptionAUltraSmoothNormalScale, "Option A (Ultra Smooth, normalScale=0.00)");
        }

        public static void StandardizeAll(float normalScale, string presetLabel)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run CreatureMaterialStandardizerUtility in Edit Mode only.");

            int materialsUpdated = 0;
            int prefabsUpdated = 0;
            int skippedSpecialSlots = 0;

            foreach (string folder in GlbFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                string[] guids = AssetDatabase.FindAssets("t:GameObject", new[] { folder });
                Array.Sort(guids, StringComparer.Ordinal);

                foreach (string guid in guids)
                {
                    string glbPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (string.IsNullOrEmpty(glbPath) || !glbPath.EndsWith("_anm.glb", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string fileStem = Path.GetFileNameWithoutExtension(glbPath); // e.g. Rimechime_anm
                    string speciesName = fileStem.EndsWith("_anm", StringComparison.OrdinalIgnoreCase)
                        ? fileStem.Substring(0, fileStem.Length - 4)
                        : fileStem;

                    Material cleanMat = EnsureCleanMaterialFromGlb(glbPath, speciesName, normalScale);
                    if (cleanMat == null) continue;
                    materialsUpdated++;

                    foreach (string prefabDir in new[] { ZooPrefabFolder, ResourcesPrefabFolder })
                    {
                        string prefabPath = $"{prefabDir}/{fileStem}.prefab";
                        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) continue;

                        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
                        try
                        {
                            bool changed = ApplyMaterialToPrefabContents(contents, cleanMat, ref skippedSpecialSlots);
                            if (changed)
                            {
                                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                                prefabsUpdated++;
                            }
                        }
                        finally
                        {
                            PrefabUtility.UnloadPrefabContents(contents);
                        }
                    }
                }
            }

            // Also fix the 2 missed Island 2 materials (echhoa_anm.mat, thiennga_anm.mat) in place.
            int is2Fixed = FixMissedIsland2Materials(normalScale);

            AssetDatabase.SaveAssets();
            Debug.Log($"[CreatureMaterials] {presetLabel} COMPLETE! Updated {materialsUpdated} GLB creature materials (+{is2Fixed} missed Island 2 materials), patched {prefabsUpdated} prefabs (Zoo + Resources), preserved {skippedSpecialSlots} special optical/crystal-wing slots.");
        }

        /// <summary>
        /// Reusable single-creature entrypoint called by Island 3 &amp; Island 4 setup utilities
        /// when rebuilding creature prefabs so future rebuilds automatically retain clean materials.
        /// </summary>
        public static void ApplyCleanMaterialToInstance(
            GameObject instance,
            string glbPath,
            string speciesName,
            float normalScale = OptionBMeshyDetailNormalScale)
        {
            if (instance == null || string.IsNullOrEmpty(glbPath) || string.IsNullOrEmpty(speciesName))
                return;

            Material cleanMat = EnsureCleanMaterialFromGlb(glbPath, speciesName, normalScale);
            if (cleanMat == null) return;

            int skipped = 0;
            ApplyMaterialToPrefabContents(instance, cleanMat, ref skipped);
        }

        private static Material EnsureCleanMaterialFromGlb(string glbPath, string speciesName, float normalScale)
        {
            Material sourceMat = FindPrimaryOpaqueGlbMaterial(glbPath);
            if (sourceMat == null)
            {
                Debug.LogWarning($"[CreatureMaterials] No primary opaque glTFast material found in '{glbPath}'.");
                return null;
            }

            string glbDir = Path.GetDirectoryName(glbPath)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(glbDir)) return null;

            string matFolder = $"{glbDir}/Materials";
            EnsureFolder(matFolder);
            string matPath = $"{matFolder}/{speciesName}_anm.mat";

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(sourceMat) { name = $"{speciesName}_anm" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                // Preserve .mat asset + .meta GUID while syncing exact shader and base textures from the GLB.
                mat.shader = sourceMat.shader;
                mat.CopyPropertiesFromMaterial(sourceMat);
                mat.name = $"{speciesName}_anm";
            }

            ConfigureCleanPbrProperties(mat, speciesName, normalScale, sourceMat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureCleanPbrProperties(Material mat, string speciesName, float normalScale, Material sourceMat)
        {
            // Keep clean white base tint so albedo matches Meshy/Blender EEVEE colors faithfully.
            if (mat.HasProperty("baseColorFactor")) mat.SetColor("baseColorFactor", Color.white);

            // Kill 100% of metallic JPEG blue-channel speckle noise (same root fix as Island 1-2).
            if (mat.HasProperty("metallicFactor")) mat.SetFloat("metallicFactor", 0f);

            // Remove JPEG-compressed metallicRoughnessTexture to eliminate 8x8 DCT blotches
            // and use a smooth, tailored dielectric roughness per species silhouette.
            if (mat.HasProperty("metallicRoughnessTexture")) mat.SetTexture("metallicRoughnessTexture", null);
            if (mat.HasProperty("roughnessFactor")) mat.SetFloat("roughnessFactor", ResolveRoughness(speciesName));

            // Keep Meshy normal texture intact while taming scale so URP DepthNormals SSAO &
            // RecalculateTangents seams never produce gritty noise.
            Texture srcNormal = sourceMat != null && sourceMat.HasProperty("normalTexture")
                ? sourceMat.GetTexture("normalTexture")
                : (mat.HasProperty("normalTexture") ? mat.GetTexture("normalTexture") : null);

            if (mat.HasProperty("normalTexture"))
                mat.SetTexture("normalTexture", normalScale > 0.001f ? srcNormal : null);
            if (mat.HasProperty("normalTexture_scale"))
                mat.SetFloat("normalTexture_scale", normalScale > 0.001f ? normalScale : 0f);

            bool doubleSided = OpenShellSpecies.Contains(speciesName);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
            mat.doubleSidedGI = doubleSided;
        }

        private static float ResolveRoughness(string speciesName)
        {
            if (string.Equals(speciesName, "Gildscarab", StringComparison.OrdinalIgnoreCase))
                return 0.56f; // Bright polished gold dielectric without dark metallic reflection loss
            if (string.Equals(speciesName, "Seraphin", StringComparison.OrdinalIgnoreCase))
                return 0.62f; // Subtle iridescent satin matching original Seraphin material
            if (SatinCrystalSpecies.Contains(speciesName))
                return 0.72f; // Gentle crystal / ice / opal sheen
            return 0.84f;     // Cozy painterly matte fur, feathers & reptile scales
        }

        private static bool ApplyMaterialToPrefabContents(GameObject root, Material cleanMat, ref int skippedSpecialSlots)
        {
            bool anyChanged = false;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                if (IsSpecialHelperRenderer(r.name)) continue;

                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool slotChanged = false;
                for (int s = 0; s < mats.Length; s++)
                {
                    Material cur = mats[s];
                    if (IsProtectedSpecialMaterial(cur, r.name))
                    {
                        skippedSpecialSlots++;
                        continue;
                    }
                    if (cur != cleanMat)
                    {
                        mats[s] = cleanMat;
                        slotChanged = true;
                    }
                }

                if (slotChanged)
                {
                    r.sharedMaterials = mats;
                    EditorUtility.SetDirty(r);
                    anyChanged = true;
                }
            }
            return anyChanged;
        }

        private static Material FindPrimaryOpaqueGlbMaterial(string glbPath)
        {
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(glbPath);
            if (subAssets == null) return null;

            Material fallback = null;
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Material m)
                {
                    if (IsProtectedSpecialMaterial(m, m.name)) continue;
                    if (m.renderQueue < 2900) return m;
                    if (fallback == null) fallback = m;
                }
            }
            return fallback;
        }

        private static bool IsSpecialHelperRenderer(string rendererName)
        {
            if (string.IsNullOrEmpty(rendererName)) return false;
            return rendererName.IndexOf("Icosphere", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   rendererName.IndexOf("AuroraCurtain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   rendererName.IndexOf("Crest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   rendererName.IndexOf("Badge", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsProtectedSpecialMaterial(Material mat, string rendererName)
        {
            if (!string.IsNullOrEmpty(rendererName) &&
                rendererName.IndexOf("MoonRelic", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            if (mat == null) return false;

            if (mat.name.IndexOf("MoonRelic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                mat.name.IndexOf("CrystalWing", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            if (mat.shader != null &&
                mat.shader.name.IndexOf("StylizedCrystalOptical", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            // Preserve intentional transparent/blend sub-materials (e.g. Prismfin translucent wings).
            if (mat.renderQueue >= 2900)
                return true;

            return false;
        }

        private static int FixMissedIsland2Materials(float normalScale)
        {
            int count = 0;
            foreach (string fileName in Island2MissedMaterials)
            {
                string path = $"{Island2MaterialsFolder}/{fileName}";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                if (mat.HasProperty("metallicFactor")) mat.SetFloat("metallicFactor", 0f);
                if (mat.HasProperty("metallicRoughnessTexture")) mat.SetTexture("metallicRoughnessTexture", null);
                if (mat.HasProperty("roughnessFactor")) mat.SetFloat("roughnessFactor", 0.84f);
                if (mat.HasProperty("normalTexture_scale")) mat.SetFloat("normalTexture_scale", normalScale);
                EditorUtility.SetDirty(mat);
                count++;
            }
            return count;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string parent = Path.GetDirectoryName(assetFolderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(assetFolderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
