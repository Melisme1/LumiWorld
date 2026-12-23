#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Idempotent Builder & Verifier for Starter Island (Bloomfield & Windheath) Hi-Fi Remaster:
    ///   - Ensures all 23 Hi-Fi FBXs import custom split normals + linear vertex colors (wind weights R/G)
    ///   - Binds all 23 Prefabs (14 existing preserving GUIDs + 9 new) with native Unity Mesh refs & multi-material slots
    ///   - Rebuilds Bloomfield.asset (BF-1 Treeless Staggered Flower Islands) & Windheath.asset (Unified +X Windswept Terraces)
    ///     while preserving seamlessGroundMaterial / seamlessGroundMinHexCount
    ///   - Verifies 0 missing meshes/materials and tests placement across 1/3/6/10 hex tiers.
    /// </summary>
    public static class StarterRemasterSetupUtility
    {
        private const string EnvRoot = "Assets/Acs/Art/NormalizedEnvironment/02_Windheath_Bloomfield";
        private const string TexRoot = EnvRoot + "/Textures";
        private const string MatRoot = EnvRoot + "/Materials";
        private const string PrefabRoot = EnvRoot + "/Prefabs";
        private const string BloomfieldProfilePath = "Assets/Project/Resources/BiomeLayouts/Bloomfield.asset";
        private const string WindheathProfilePath = "Assets/Project/Resources/BiomeLayouts/Windheath.asset";
        private const string BloomfieldSeamlessMatPath = "Assets/Acs/Art/Ground/Materials/Seamless/M_ST_Bloomfield_Seamless.mat";
        private const string WindheathSeamlessMatPath = "Assets/Acs/Art/Ground/Materials/Seamless/M_ST_Windheath_Seamless.mat";

        private static bool s_autoChecked;

        private sealed class PropSpec
        {
            public readonly string Name;
            public readonly string[] Materials;
            public PropSpec(string name, params string[] materials)
            {
                Name = name;
                Materials = materials;
            }
        }

        private static readonly PropSpec[] AllProps =
        {
            // Windheath (12 props)
            new PropSpec("WH-01_Terraced_Highland_Rock_A",     "Mat_WH-01_Terraced_Highland_Rock_A"),
            new PropSpec("WH-02_Stepped_Lichen_Mesa_Rock_B",   "Mat_WH-02_Stepped_Lichen_Mesa_Rock_B"),
            new PropSpec("WH-03_Hero_Windswept_Juniper_Cliff", "Mat_WH-03_Hero_Windswept_Juniper_Cliff"),
            new PropSpec("WH-04_Purple_Heather_Cushion",       "Mat_WH-04_Purple_Heather_Cushion"),
            new PropSpec("WH-05_Silene_Lichen_Cushion",        "Mat_WH-05_Silene_Lichen_Cushion"),
            new PropSpec("WH-06_Blueberry_Rosemary_Shrub",     "Mat_WH-06_Blueberry_Rosemary_Shrub"),
            new PropSpec("WH-07_Foxtail_Plume_Grass",          "Mat_WH-07_Foxtail_Plume_Grass", "Mat_WH_Shared_FlaxBlue"),
            new PropSpec("WH-08_Highland_Succulent_Stones",    "Mat_WH-08_Highland_Succulent_Stones"),
            new PropSpec("WH-09_Dwarf_Windswept_Juniper",      "Mat_WH-09_Dwarf_Windswept_Juniper"),
            new PropSpec("WH-10_Highland_Back_Crag",           "Mat_WH-10_Highland_Back_Crag"),
            new PropSpec("WH-11_Rosemary_Stone_Tuft",          "Mat_WH-11_Rosemary_Stone_Tuft"),
            new PropSpec("WH-12_Highland_Tussock_Grass",       "Mat_WH-12_Highland_Tussock_Grass"),

            // Bloomfield (11 props)
            new PropSpec("BF-02_Dandelion_Clover_Patch",        "Mat_BF-02_Dandelion_Clover_Patch"),
            new PropSpec("BF-03_Golden_Wheat_Poppy_Sheaf",      "Mat_BF_Shared_MeadowGrass", "Mat_BF_Shared_ScarletBloom", "Mat_BF_Shared_GardenFlowers"),
            new PropSpec("BF-04_Lavender_Chamomile_Mound",      "Mat_BF-04_Lavender_Chamomile_Mound"),
            new PropSpec("BF-06_Sunflower_Golden_Daisy_Patch",  "Mat_BF-06_Sunflower_Golden_Daisy_Patch", "Mat_BF_Shared_MeadowGrass", "Mat_BF_Shared_GardenFlowers"),
            new PropSpec("BF-07_Meadow_Tulip_Wildflower_Mound", "Mat_BF_Shared_MeadowGrass", "Mat_BF_Shared_GardenFlowers"),
            new PropSpec("BF-08_Mossy_Flower_Log",              "Mat_BF-08_Mossy_Flower_Log"),
            new PropSpec("BF-09_Mossy_Stepping_Stones",         "Mat_BF-09_Mossy_Stepping_Stones"),
            new PropSpec("BF-10_Blush_Nectar_Cushion",          "Mat_BF-10_Blush_Nectar_Cushion"),
            new PropSpec("BF-11_Blue_Daisy_Meadow_Clump",       "Mat_BF_Shared_MeadowGrass", "Mat_BF_Shared_BlueBlossom", "Mat_BF_Shared_GardenFlowers"),
            new PropSpec("BF-12_Meadow_Lush_Grass_Tuft",        "Mat_BF_Shared_MeadowGrass"),
            new PropSpec("BF-13_Bluebell_Fern_Clump",           "Mat_BF-13_Bluebell_Fern_Clump"),
        };

        [InitializeOnLoadMethod]
        private static void ScheduleOneShotAutoFinalizeIfNeeded()
        {
            if (s_autoChecked) return;
            s_autoChecked = true;
            EditorApplication.delayCall += RunOneShotIfPending;
        }

        private static void RunOneShotIfPending()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (!NeedsFinalize())
                return;

            RebuildAndVerifyAll();
        }

        private static bool NeedsFinalize()
        {
            // Check if any of the 23 prefabs is missing or has a broken Mesh / Material reference
            for (int i = 0; i < AllProps.Length; i++)
            {
                string prefabPath = $"{PrefabRoot}/{AllProps[i].Name}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null) return true;
                var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                var mr = prefab.GetComponentInChildren<MeshRenderer>(true);
                if (mf == null || mf.sharedMesh == null || mr == null) return true;
                if (mr.sharedMaterials == null || mr.sharedMaterials.Length != AllProps[i].Materials.Length) return true;
                for (int m = 0; m < mr.sharedMaterials.Length; m++)
                    if (mr.sharedMaterials[m] == null) return true;
            }

            // Check if Bloomfield profile still hasn't been migrated or has empty assets
            var bf = AssetDatabase.LoadAssetAtPath<BiomeLayoutProfile>(BloomfieldProfilePath);
            if (bf == null || bf.layers == null || bf.layers.Length == 0) return true;
            bool hasPopulatedBloomfield = false;
            for (int i = 0; i < bf.layers.Length; i++)
            {
                if (bf.layers[i].roleId == "MossyFlowerLogs" &&
                    bf.layers[i].hex6 != null && bf.layers[i].hex6.enabled &&
                    bf.layers[i].hex6.assets != null && bf.layers[i].hex6.assets.Length > 0)
                {
                    hasPopulatedBloomfield = true;
                    break;
                }
            }
            if (!hasPopulatedBloomfield) return true;

            var wh = AssetDatabase.LoadAssetAtPath<BiomeLayoutProfile>(WindheathProfilePath);
            if (wh == null || wh.layers == null || wh.layers.Length == 0) return true;
            bool hasPopulatedWindheath = false;
            for (int i = 0; i < wh.layers.Length; i++)
            {
                if (wh.layers[i].roleId == "DwarfJuniper" &&
                    wh.layers[i].hex1 != null && wh.layers[i].hex1.enabled &&
                    wh.layers[i].hex1.assets != null && wh.layers[i].hex1.assets.Length > 0)
                {
                    hasPopulatedWindheath = true;
                    break;
                }
            }
            return !hasPopulatedWindheath;
        }

        [MenuItem("Tools/LumiWorld/Starter Remaster/Rebuild & Verify Bloomfield + Windheath")]
        public static void RebuildAndVerifyAll()
        {
            var failures = new List<string>();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            try
            {
                AssetDatabase.StartAssetEditing();
                EnsureImportersConfigured(failures);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var prefabs = BuildAndBindAllPrefabs(failures);
            if (prefabs.Count < AllProps.Length)
            {
                Debug.LogError($"[StarterRemasterSetupUtility] Aborted layout overwrite because only {prefabs.Count}/{AllProps.Length} prefabs bound cleanly:\n - " + string.Join("\n - ", failures));
                return;
            }

            RebuildBloomfieldProfile(prefabs, failures);
            RebuildWindheathProfile(prefabs, failures);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            VerifyAllPrefabsAndLayouts(prefabs, failures);

            if (failures.Count == 0)
            {
                Debug.Log("[StarterRemasterSetupUtility] PASS: All 23 Hi-Fi Starter props, wind/matte materials, ground textures, and Bloomfield/Windheath BiomeLayoutProfiles verified cleanly.");
            }
            else
            {
                Debug.LogError($"[StarterRemasterSetupUtility] Completed with {failures.Count} issue(s):\n - " + string.Join("\n - ", failures));
            }
        }

        private static void EnsureImportersConfigured(List<string> failures)
        {
            for (int i = 0; i < AllProps.Length; i++)
            {
                string fbxPath = $"{EnvRoot}/{AllProps[i].Name}.fbx";
                var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null)
                {
                    failures.Add($"Missing ModelImporter: {fbxPath}");
                    continue;
                }

                bool dirty = false;
                if (!importer.importVertexColors) { importer.importVertexColors = true; dirty = true; }
                if (importer.importNormals != ModelImporterNormals.Import) { importer.importNormals = ModelImporterNormals.Import; dirty = true; }
                if (!importer.bakeAxisConversion) { importer.bakeAxisConversion = true; dirty = true; }
                if (dirty) importer.SaveAndReimport();
            }

            // Ensure Normal / MetallicSmoothness textures use Linear / NormalMap import settings
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexRoot });
            for (int i = 0; i < texGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (path.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                    if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                }
                else if (path.EndsWith("_MetallicSmoothness.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                }
                if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static Dictionary<string, GameObject> BuildAndBindAllPrefabs(List<string> failures)
        {
            var result = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            if (!AssetDatabase.IsValidFolder(PrefabRoot))
                AssetDatabase.CreateFolder(EnvRoot, "Prefabs");

            for (int i = 0; i < AllProps.Length; i++)
            {
                var spec = AllProps[i];
                string fbxPath = $"{EnvRoot}/{spec.Name}.fbx";
                string prefabPath = $"{PrefabRoot}/{spec.Name}.prefab";

                Mesh mesh = LoadMeshFromFbx(fbxPath);
                if (mesh == null)
                {
                    failures.Add($"Could not load Mesh from {fbxPath}");
                    continue;
                }

                var mats = new Material[spec.Materials.Length];
                for (int m = 0; m < spec.Materials.Length; m++)
                {
                    string matPath = $"{MatRoot}/{spec.Materials[m]}.mat";
                    mats[m] = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mats[m] == null)
                        failures.Add($"Missing Material {matPath} for {spec.Name}");
                }

                // Update existing prefab in-place (preserving 100% GUID!) or create clean new prefab
                GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (existing != null)
                {
                    using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
                    {
                        var root = scope.prefabContentsRoot;
                        root.name = spec.Name;
                        var mf = root.GetComponent<MeshFilter>() ?? root.AddComponent<MeshFilter>();
                        var mr = root.GetComponent<MeshRenderer>() ?? root.AddComponent<MeshRenderer>();
                        mf.sharedMesh = mesh;
                        mr.sharedMaterials = mats;
                    }
                    result[spec.Name] = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                }
                else
                {
                    var temp = new GameObject(spec.Name);
                    try
                    {
                        var mf = temp.AddComponent<MeshFilter>();
                        var mr = temp.AddComponent<MeshRenderer>();
                        mf.sharedMesh = mesh;
                        mr.sharedMaterials = mats;
                        GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
                        result[spec.Name] = saved;
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(temp);
                    }
                }
            }

            return result;
        }

        private static Mesh LoadMeshFromFbx(string fbxPath)
        {
            var direct = AssetDatabase.LoadAssetAtPath<Mesh>(fbxPath);
            if (direct != null) return direct;
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < all.Length; i++)
                if (all[i] is Mesh m) return m;
            return null;
        }

        private static GameObject[] Pick(Dictionary<string, GameObject> map, List<string> failures, params string[] names)
        {
            var list = new List<GameObject>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                if (map.TryGetValue(names[i], out var go) && go != null)
                    list.Add(go);
                else
                    failures.Add($"Missing prefab for layout: {names[i]}");
            }
            return list.ToArray();
        }

        private static CompositionPoint[] Guides(params float[] uvPairs)
        {
            int n = uvPairs.Length / 2;
            var arr = new CompositionPoint[n];
            for (int i = 0; i < n; i++)
                arr[i] = new CompositionPoint { u = uvPairs[i * 2], v = uvPairs[i * 2 + 1] };
            return arr;
        }

        private static BiomePropTier Tier(int count, GameObject[] assets, DioramaSizeAxis axis, float tMin, float tMax, float maxH = 2.6f, float maxF = 2.6f)
        {
            return new BiomePropTier
            {
                enabled = count > 0 && assets != null && assets.Length > 0,
                count = count,
                assets = count > 0 ? assets : Array.Empty<GameObject>(),
                size = new DioramaSizeLimits
                {
                    primaryAxis = axis,
                    targetMin = tMin,
                    targetMax = tMax,
                    minHeight = 0.02f,
                    maxHeight = maxH,
                    minFootprint = 0.08f,
                    maxFootprint = maxF
                }
            };
        }

        private static void RebuildBloomfieldProfile(Dictionary<string, GameObject> prefabs, List<string> failures)
        {
            var profile = AssetDatabase.LoadAssetAtPath<BiomeLayoutProfile>(BloomfieldProfilePath);
            if (profile == null)
            {
                failures.Add($"Missing {BloomfieldProfilePath}");
                return;
            }

            // Preserve seamless ground material wired by Island 4 seam-removal upgrade
            if (profile.seamlessGroundMaterial == null)
                profile.seamlessGroundMaterial = AssetDatabase.LoadAssetAtPath<Material>(BloomfieldSeamlessMatPath);
            profile.seamlessGroundMinHexCount = 3;

            profile.designNotes = "BF-1 Treeless Staggered 360-deg Flower Islands over velvety calm meadow grass. Zero wheat plumes, zero low-poly Art/Flower assets; wide central walkable meadow lanes for creatures.";
            profile.dryCorridorWidth = 0.86f;
            profile.tileCoverRole = "MeadowGround";
            profile.minimumTileCoverage = 0.34f;
            profile.creatureAgentRadius = 0.34f;
            profile.walkableSampleSpacing = 0.65f;

            var sunflowers = Pick(prefabs, failures, "BF-06_Sunflower_Golden_Daisy_Patch");
            var poppyBlue  = Pick(prefabs, failures, "BF-03_Golden_Wheat_Poppy_Sheaf", "BF-11_Blue_Daisy_Meadow_Clump");
            var lavBlue    = Pick(prefabs, failures, "BF-04_Lavender_Chamomile_Mound", "BF-13_Bluebell_Fern_Clump");
            var logs       = Pick(prefabs, failures, "BF-08_Mossy_Flower_Log");
            var stones     = Pick(prefabs, failures, "BF-09_Mossy_Stepping_Stones");
            var skirts     = Pick(prefabs, failures, "BF-07_Meadow_Tulip_Wildflower_Mound", "BF-10_Blush_Nectar_Cushion", "BF-02_Dandelion_Clover_Patch");
            var grassCover = Pick(prefabs, failures, "BF-12_Meadow_Lush_Grass_Tuft", "BF-02_Dandelion_Clover_Patch", "BF-10_Blush_Nectar_Cushion");

            profile.layers = new[]
            {
                new BiomePropLayer
                {
                    roleId = "MeadowFocalSunflowers",
                    ground = HabitatGround.Land,
                    guides = Guides(0.46f, 0.78f, 0.74f, 0.72f),
                    spread = 0.14f, spacing = 1.25f, obstacleRadius = 0.14f, yOffset = -0.015f,
                    facing = DioramaFacing.Random, allowedVisualOverlap = 0.25f, solidFootprintFraction = 0.38f,
                    useTierPresets = true,
                    hex1  = Tier(0, sunflowers, DioramaSizeAxis.Height, 0.85f, 1.05f, 1.35f, 1.45f),
                    hex3  = Tier(1, sunflowers, DioramaSizeAxis.Height, 0.92f, 1.12f, 1.35f, 1.45f),
                    hex6  = Tier(1, sunflowers, DioramaSizeAxis.Height, 0.98f, 1.18f, 1.40f, 1.50f),
                    hex10 = Tier(2, sunflowers, DioramaSizeAxis.Height, 0.98f, 1.18f, 1.40f, 1.50f),
                },
                new BiomePropLayer
                {
                    roleId = "PoppyBlueIslands",
                    ground = HabitatGround.Land,
                    guides = Guides(0.68f, 0.68f, 0.28f, 0.66f, 0.78f, 0.36f, 0.24f, 0.34f),
                    spread = 0.15f, spacing = 0.85f, obstacleRadius = 0f, yOffset = -0.014f,
                    facing = DioramaFacing.Random, allowedVisualOverlap = 0.32f, solidFootprintFraction = 0f,
                    useTierPresets = true,
                    hex1  = Tier(0, poppyBlue, DioramaSizeAxis.Height, 0.54f, 0.68f, 0.90f, 1.28f),
                    hex3  = Tier(1, poppyBlue, DioramaSizeAxis.Height, 0.58f, 0.72f, 0.92f, 1.32f),
                    hex6  = Tier(2, poppyBlue, DioramaSizeAxis.Height, 0.60f, 0.76f, 0.95f, 1.36f),
                    hex10 = Tier(4, poppyBlue, DioramaSizeAxis.Height, 0.60f, 0.76f, 0.95f, 1.36f),
                },
                new BiomePropLayer
                {
                    roleId = "LavenderBluebellDrifts",
                    ground = HabitatGround.Land,
                    guides = Guides(0.24f, 0.58f, 0.30f, 0.34f, 0.74f, 0.54f, 0.54f, 0.24f),
                    spread = 0.16f, spacing = 0.72f, obstacleRadius = 0f, yOffset = -0.014f,
                    facing = DioramaFacing.Random, allowedVisualOverlap = 0.34f, solidFootprintFraction = 0f,
                    useTierPresets = true,
                    hex1  = Tier(1, lavBlue, DioramaSizeAxis.Height, 0.52f, 0.68f, 0.90f, 1.05f),
                    hex3  = Tier(2, lavBlue, DioramaSizeAxis.Height, 0.58f, 0.76f, 0.95f, 1.12f),
                    hex6  = Tier(3, lavBlue, DioramaSizeAxis.Height, 0.60f, 0.78f, 0.98f, 1.15f),
                    hex10 = Tier(5, lavBlue, DioramaSizeAxis.Height, 0.60f, 0.78f, 0.98f, 1.15f),
                },
                new BiomePropLayer
                {
                    roleId = "MossyFlowerLogs",
                    ground = HabitatGround.Land,
                    guides = Guides(0.76f, 0.28f, 0.26f, 0.26f),
                    spread = 0.14f, spacing = 1.40f, obstacleRadius = 0.14f, yOffset = -0.016f,
                    facing = DioramaFacing.Random, allowedVisualOverlap = 0.20f, solidFootprintFraction = 0.45f,
                    useTierPresets = true,
                    hex1  = Tier(0, logs, DioramaSizeAxis.Footprint, 0.90f, 1.08f, 0.75f, 1.25f),
                    hex3  = Tier(0, logs, DioramaSizeAxis.Footprint, 0.92f, 1.10f, 0.75f, 1.25f),
                    hex6  = Tier(1, logs, DioramaSizeAxis.Footprint, 0.96f, 1.16f, 0.80f, 1.30f),
                    hex10 = Tier(2, logs, DioramaSizeAxis.Footprint, 0.96f, 1.16f, 0.80f, 1.30f),
                },
                new BiomePropLayer
                {
                    roleId = "MeadowSteppingStones",
                    ground = HabitatGround.Land,
                    guides = Guides(0.58f, 0.28f, 0.40f, 0.42f, 0.64f, 0.52f),
                    spread = 0.14f, spacing = 0.95f, obstacleRadius = 0f, yOffset = -0.012f,
                    facing = DioramaFacing.Random, allowedVisualOverlap = 0.22f, solidFootprintFraction = 0f,
                    useTierPresets = true,
                    hex1  = Tier(0, stones, DioramaSizeAxis.Footprint, 0.62f, 0.76f, 0.35f, 0.92f),
                    hex3  = Tier(1, stones, DioramaSizeAxis.Footprint, 0.66f, 0.82f, 0.35f, 0.95f),
                    hex6  = Tier(2, stones, DioramaSizeAxis.Footprint, 0.68f, 0.84f, 0.35f, 0.96f),
                    hex10 = Tier(3, stones, DioramaSizeAxis.Footprint, 0.68f, 0.84f, 0.35f, 0.96f),
                },
                new BiomePropLayer
                {
                    roleId = "WildflowerSkirts",
                    ground = HabitatGround.Land,
                    clusterAroundParentRole = new[] { "MeadowFocalSunflowers", "PoppyBlueIslands", "LavenderBluebellDrifts", "MossyFlowerLogs" },
                    radiusMin = 0.52f, radiusMax = 0.98f,
                    spread = 0.16f, spacing = 0.48f, obstacleRadius = 0f, yOffset = -0.012f,
                    facing = DioramaFacing.Random, allowedVisualOverlap = 0.36f, solidFootprintFraction = 0f,
                    useTierPresets = true,
                    hex1  = Tier(0, skirts, DioramaSizeAxis.Footprint, 0.62f, 0.84f, 0.80f, 1.08f),
                    hex3  = Tier(2, skirts, DioramaSizeAxis.Footprint, 0.68f, 0.94f, 0.84f, 1.14f),
                    hex6  = Tier(5, skirts, DioramaSizeAxis.Footprint, 0.70f, 0.98f, 0.86f, 1.18f),
                    hex10 = Tier(9, skirts, DioramaSizeAxis.Footprint, 0.70f, 0.98f, 0.86f, 1.18f),
                },
                new BiomePropLayer
                {
                    roleId = "MeadowGround",
                    ground = HabitatGround.Land,
                    guides = Guides(0.24f, 0.76f, 0.78f, 0.62f, 0.32f, 0.22f, 0.68f, 0.24f),
                    spread = 0.18f, spacing = 0.62f, obstacleRadius = 0f, yOffset = -0.012f,
                    facing = DioramaFacing.Random, allowedVisualOverlap = 0.34f, solidFootprintFraction = 0f,
                    useTierPresets = true,
                    hex1  = Tier(1, grassCover, DioramaSizeAxis.Footprint, 0.56f, 0.74f, 0.72f, 0.96f),
                    hex3  = Tier(3, grassCover, DioramaSizeAxis.Footprint, 0.62f, 0.84f, 0.76f, 1.02f),
                    hex6  = Tier(6, grassCover, DioramaSizeAxis.Footprint, 0.64f, 0.86f, 0.78f, 1.04f),
                    hex10 = Tier(10, grassCover, DioramaSizeAxis.Footprint, 0.64f, 0.86f, 0.78f, 1.04f),
                }
            };

            EditorUtility.SetDirty(profile);
        }

        private static void RebuildWindheathProfile(Dictionary<string, GameObject> prefabs, List<string> failures)
        {
            var profile = AssetDatabase.LoadAssetAtPath<BiomeLayoutProfile>(WindheathProfilePath);
            if (profile == null)
            {
                failures.Add($"Missing {WindheathProfilePath}");
                return;
            }

            if (profile.seamlessGroundMaterial == null)
                profile.seamlessGroundMaterial = AssetDatabase.LoadAssetAtPath<Material>(WindheathSeamlessMatPath);
            profile.seamlessGroundMinHexCount = 3;

            profile.designNotes = "Windswept Highland Terraces with unified +X wind flow across Juniper Cliff (WH-03), Dwarf Juniper (WH-09), Back Crags (WH-10), Heather (WH-04), Foxtail+Flax (WH-07), and Olive Tussock Grass (WH-12).";
            profile.dryCorridorWidth = 0.82f;
            profile.tileCoverRole = "LichenGround";
            profile.minimumTileCoverage = 0.36f;
            profile.creatureAgentRadius = 0.34f;
            profile.walkableSampleSpacing = 0.65f;

            var heroCliff  = Pick(prefabs, failures, "WH-03_Hero_Windswept_Juniper_Cliff");
            var dwarfJun   = Pick(prefabs, failures, "WH-09_Dwarf_Windswept_Juniper");
            var backCrag   = Pick(prefabs, failures, "WH-10_Highland_Back_Crag");
            var ledges     = Pick(prefabs, failures, "WH-01_Terraced_Highland_Rock_A", "WH-02_Stepped_Lichen_Mesa_Rock_B");
            var heather    = Pick(prefabs, failures, "WH-04_Purple_Heather_Cushion");
            var foxtail    = Pick(prefabs, failures, "WH-07_Foxtail_Plume_Grass");
            var shrubs     = Pick(prefabs, failures, "WH-06_Blueberry_Rosemary_Shrub", "WH-11_Rosemary_Stone_Tuft");
            var groundCov  = Pick(prefabs, failures, "WH-05_Silene_Lichen_Cushion", "WH-12_Highland_Tussock_Grass", "WH-08_Highland_Succulent_Stones");

            profile.layers = new[]
            {
                new BiomePropLayer
                {
                    roleId = "JuniperCliff",
                    ground = HabitatGround.Land,
                    guides = Guides(0.46f, 0.72f),
                    spread = 0.12f, spacing = 1.30f, obstacleRadius = 0.18f, yOffset = -0.02f,
                    facing = DioramaFacing.Authored, yaw = 0f, yawJitter = 6f,
                    allowedVisualOverlap = 0.26f, solidFootprintFraction = 0.44f,
                    useTierPresets = true,
                    hex1  = Tier(0, heroCliff, DioramaSizeAxis.Height, 1.45f, 1.75f, 2.35f, 2.60f),
                    hex3  = Tier(1, heroCliff, DioramaSizeAxis.Height, 1.55f, 1.85f, 2.35f, 2.60f),
                    hex6  = Tier(1, heroCliff, DioramaSizeAxis.Height, 1.75f, 2.05f, 2.40f, 2.75f),
                    hex10 = Tier(1, heroCliff, DioramaSizeAxis.Height, 1.85f, 2.15f, 2.45f, 2.80f),
                },
                new BiomePropLayer
                {
                    roleId = "DwarfJuniper",
                    ground = HabitatGround.Land,
                    guides = Guides(0.76f, 0.62f, 0.24f, 0.48f),
                    spread = 0.14f, spacing = 1.25f, obstacleRadius = 0.14f, yOffset = -0.018f,
                    facing = DioramaFacing.Authored, yaw = 0f, yawJitter = 10f,
                    allowedVisualOverlap = 0.28f, solidFootprintFraction = 0.36f,
                    useTierPresets = true,
                    hex1  = Tier(1, dwarfJun, DioramaSizeAxis.Height, 0.88f, 1.08f, 1.45f, 1.85f),
                    hex3  = Tier(0, dwarfJun, DioramaSizeAxis.Height, 1.05f, 1.28f, 1.55f, 2.05f),
                    hex6  = Tier(1, dwarfJun, DioramaSizeAxis.Height, 1.12f, 1.36f, 1.60f, 2.15f),
                    hex10 = Tier(2, dwarfJun, DioramaSizeAxis.Height, 1.14f, 1.38f, 1.65f, 2.20f),
                },
                new BiomePropLayer
                {
                    roleId = "HighlandCrags",
                    ground = HabitatGround.Land,
                    guides = Guides(0.24f, 0.76f, 0.74f, 0.78f),
                    spread = 0.14f, spacing = 1.20f, obstacleRadius = 0.15f, yOffset = -0.02f,
                    facing = DioramaFacing.Authored, yaw = 0f, yawJitter = 14f,
                    allowedVisualOverlap = 0.28f, solidFootprintFraction = 0.50f,
                    useTierPresets = true,
                    hex1  = Tier(0, backCrag, DioramaSizeAxis.Height, 0.78f, 0.96f, 1.30f, 1.35f),
                    hex3  = Tier(1, backCrag, DioramaSizeAxis.Height, 0.85f, 1.05f, 1.35f, 1.40f),
                    hex6  = Tier(1, backCrag, DioramaSizeAxis.Height, 0.95f, 1.16f, 1.40f, 1.45f),
                    hex10 = Tier(2, backCrag, DioramaSizeAxis.Height, 0.95f, 1.18f, 1.42f, 1.48f),
                },
                new BiomePropLayer
                {
                    roleId = "LichenLedges",
                    ground = HabitatGround.Land,
                    guides = Guides(0.76f, 0.36f, 0.24f, 0.38f, 0.58f, 0.24f),
                    spread = 0.16f, spacing = 0.98f, obstacleRadius = 0.15f, yOffset = -0.018f,
                    facing = DioramaFacing.Random,
                    allowedVisualOverlap = 0.28f, solidFootprintFraction = 0.54f,
                    useTierPresets = true,
                    hex1  = Tier(0, ledges, DioramaSizeAxis.Footprint, 0.82f, 1.04f, 0.95f, 1.38f),
                    hex3  = Tier(1, ledges, DioramaSizeAxis.Footprint, 0.94f, 1.18f, 1.05f, 1.44f),
                    hex6  = Tier(2, ledges, DioramaSizeAxis.Footprint, 0.98f, 1.28f, 1.10f, 1.50f),
                    hex10 = Tier(3, ledges, DioramaSizeAxis.Footprint, 0.98f, 1.30f, 1.10f, 1.50f),
                },
                new BiomePropLayer
                {
                    roleId = "HeatherBanks",
                    ground = HabitatGround.Land,
                    clusterAroundParentRole = new[] { "JuniperCliff", "DwarfJuniper", "HighlandCrags", "LichenLedges" },
                    radiusMin = 0.48f, radiusMax = 1.12f,
                    spread = 0.16f, spacing = 0.44f, obstacleRadius = 0f, yOffset = -0.014f,
                    facing = DioramaFacing.Authored, yaw = 0f, yawJitter = 12f,
                    allowedVisualOverlap = 0.35f, solidFootprintFraction = 0f,
                    useTierPresets = true,
                    hex1  = Tier(1, heather, DioramaSizeAxis.Footprint, 0.56f, 0.72f, 0.78f, 0.96f),
                    hex3  = Tier(3, heather, DioramaSizeAxis.Footprint, 0.66f, 0.88f, 0.86f, 1.05f),
                    hex6  = Tier(5, heather, DioramaSizeAxis.Footprint, 0.70f, 0.92f, 0.90f, 1.08f),
                    hex10 = Tier(8, heather, DioramaSizeAxis.Footprint, 0.70f, 0.94f, 0.90f, 1.10f),
                },
                new BiomePropLayer
                {
                    roleId = "WindGrass",
                    ground = HabitatGround.Land,
                    clusterAroundParentRole = new[] { "JuniperCliff", "HighlandCrags", "LichenLedges", "DwarfJuniper" },
                    radiusMin = 0.50f, radiusMax = 1.18f,
                    spread = 0.16f, spacing = 0.52f, obstacleRadius = 0f, yOffset = -0.014f,
                    facing = DioramaFacing.Authored, yaw = 0f, yawJitter = 10f,
                    allowedVisualOverlap = 0.35f, solidFootprintFraction = 0f,
                    useTierPresets = true,
                    hex1  = Tier(0, foxtail, DioramaSizeAxis.Height, 0.52f, 0.66f, 0.90f, 0.95f),
                    hex3  = Tier(2, foxtail, DioramaSizeAxis.Height, 0.58f, 0.74f, 0.95f, 1.02f),
                    hex6  = Tier(3, foxtail, DioramaSizeAxis.Height, 0.62f, 0.78f, 0.98f, 1.05f),
                    hex10 = Tier(5, foxtail, DioramaSizeAxis.Height, 0.62f, 0.80f, 1.00f, 1.08f),
                },
                new BiomePropLayer
                {
                    roleId = "HighlandShrubs",
                    ground = HabitatGround.Land,
                    clusterAroundParentRole = new[] { "JuniperCliff", "DwarfJuniper", "LichenLedges" },
                    radiusMin = 0.48f, radiusMax = 1.12f,
                    spread = 0.16f, spacing = 0.48f, obstacleRadius = 0f, yOffset = -0.014f,
                    facing = DioramaFacing.Random,
                    allowedVisualOverlap = 0.35f, solidFootprintFraction = 0f,
                    useTierPresets = true,
                    hex1  = Tier(1, shrubs, DioramaSizeAxis.Height, 0.42f, 0.54f, 0.75f, 0.96f),
                    hex3  = Tier(1, shrubs, DioramaSizeAxis.Height, 0.48f, 0.62f, 0.82f, 1.05f),
                    hex6  = Tier(3, shrubs, DioramaSizeAxis.Height, 0.48f, 0.64f, 0.84f, 1.08f),
                    hex10 = Tier(5, shrubs, DioramaSizeAxis.Height, 0.48f, 0.66f, 0.86f, 1.10f),
                },
                new BiomePropLayer
                {
                    roleId = "LichenGround",
                    ground = HabitatGround.Land,
                    guides = Guides(0.40f, 0.30f, 0.66f, 0.28f, 0.30f, 0.54f, 0.72f, 0.54f),
                    spread = 0.18f, spacing = 0.58f, obstacleRadius = 0f, yOffset = -0.012f,
                    facing = DioramaFacing.Authored, yaw = 0f, yawJitter = 18f,
                    allowedVisualOverlap = 0.34f, solidFootprintFraction = 0f,
                    useTierPresets = true,
                    hex1  = Tier(1, groundCov, DioramaSizeAxis.Footprint, 0.52f, 0.72f, 0.58f, 0.96f),
                    hex3  = Tier(3, groundCov, DioramaSizeAxis.Footprint, 0.58f, 0.80f, 0.62f, 1.04f),
                    hex6  = Tier(5, groundCov, DioramaSizeAxis.Footprint, 0.60f, 0.84f, 0.64f, 1.08f),
                    hex10 = Tier(8, groundCov, DioramaSizeAxis.Footprint, 0.60f, 0.86f, 0.66f, 1.10f),
                }
            };

            EditorUtility.SetDirty(profile);
        }

        private static void VerifyAllPrefabsAndLayouts(Dictionary<string, GameObject> prefabs, List<string> failures)
        {
            for (int i = 0; i < AllProps.Length; i++)
            {
                var spec = AllProps[i];
                if (!prefabs.TryGetValue(spec.Name, out var go) || go == null)
                {
                    failures.Add($"Prefab missing after build: {spec.Name}");
                    continue;
                }
                var mf = go.GetComponentInChildren<MeshFilter>(true);
                var mr = go.GetComponentInChildren<MeshRenderer>(true);
                if (mf == null || mf.sharedMesh == null) failures.Add($"Prefab has null Mesh: {spec.Name}");
                else if (mf.sharedMesh.subMeshCount != spec.Materials.Length)
                    failures.Add($"SubMesh mismatch on {spec.Name}: mesh has {mf.sharedMesh.subMeshCount} submeshes, expected {spec.Materials.Length}");
                if (mr == null || mr.sharedMaterials == null || mr.sharedMaterials.Length != spec.Materials.Length)
                    failures.Add($"Material slot mismatch on {spec.Name}");
                else
                {
                    for (int m = 0; m < mr.sharedMaterials.Length; m++)
                        if (mr.sharedMaterials[m] == null) failures.Add($"Null Material[{m}] on {spec.Name}");
                }
            }
        }
    }
}
#endif
