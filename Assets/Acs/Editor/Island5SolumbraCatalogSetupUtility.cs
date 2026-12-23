using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LumiWorld.Acs.Islands;
using LumiWorld.Acs.TimeSystem;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Idempotent Island 5 (Solumbra) catalog, dual-phase Nature cards, 6 independent BiomeVisualSets
    /// (EdenDay/Night, MothhavenDay/Night, StarwellDay/Night x 1/3/6/10Hex), NatureHabitatDefinitions,
    /// TileCatalog, CardCatalog, ShopCatalog, and IslandCatalog builder + self-verifier.
    /// Zero mutation on Islands 1-4, DefaultVolumeProfile, or MapBuilding.unity.
    /// </summary>
    public static class Island5SolumbraCatalogSetupUtility
    {
        private const string IslandId = "solumbra";
        private const string HexKitRoot = "Assets/Acs/Art/NormalizedEnvironment/00_Hex_Terrain_Kit/05_Island5_Solumbra";
        private const string HexMatsFolder = HexKitRoot + "/Materials";
        private const string HexMeshesFolder = HexKitRoot + "/ClusterMeshes";
        private const string HexPrefabsFolder = HexKitRoot + "/Prefabs";

        private const string PropsRoot = "Assets/Acs/Art/NormalizedEnvironment/09_Island5_Solumbra";
        private const string PropsTexFolder = PropsRoot + "/Textures";
        private const string PropsMatsFolder = PropsRoot + "/Materials";
        private const string PropsPrefFolder = PropsRoot + "/Prefabs";
        private const string BiomeVisualsFolder = PropsRoot + "/BiomeVisuals";

        private const string EnvCardArtFolder = "Assets/Acs/UI Cards/Environment";
        private const string RootCardsFolder = "Assets/Data/Cards";
        private const string HabitatsFolder = "Assets/Acs/Data/Definitions/Habitats";

        private const string IslandCatalogPath = "Assets/Acs/Data/Islands/IslandCatalog.asset";
        private const string ProductionCatalogPath = "Assets/Acs/Data/Definitions/ResourceProductionCatalog.asset";
        private const string TileCatalogPath = "Assets/Data/Save/TileCatalog.asset";
        private const string SaveCardCatalogPath = "Assets/Data/Save/CardCatalog.asset";
        private const string ResourcesCardCatalogPath = "Assets/Project/Resources/CardCatalog.asset";
        private const string ShopCatalogPath = "Assets/Data/Resources/Shop/ShopCatalog.asset";
        private const string RaiseCardPath = "Assets/Data/Cards/Raise.asset";
        private const string LowerCardPath = "Assets/Data/Cards/Lower.asset";

        // Dedicated Rendering Layer bit 1 (Layer 1) for Eden Night ED-01B warm point light isolation
        private const uint SolumbraEdenLightLayerMask = 1u << 1;

        private readonly struct SolumbraCardSpec
        {
            public readonly BiomeAffinity Affinity;
            public readonly DayNightPhase Phase;
            public readonly string FileName;
            public readonly string CardId;
            public readonly string DisplayName;
            public readonly string HabitatAssetName;
            public readonly int ShopPrice;
            public readonly int PlacementFee;
            public readonly bool IsPrimaryInventoryCard;

            public SolumbraCardSpec(
                BiomeAffinity affinity, DayNightPhase phase, string fileName, string cardId,
                string displayName, string habitatAssetName, int shopPrice, int placementFee, bool isPrimary)
            {
                Affinity = affinity;
                Phase = phase;
                FileName = fileName;
                CardId = cardId;
                DisplayName = displayName;
                HabitatAssetName = habitatAssetName;
                ShopPrice = shopPrice;
                PlacementFee = placementFee;
                IsPrimaryInventoryCard = isPrimary;
            }
        }

        private static readonly SolumbraCardSpec[] NatureSpecs =
        {
            new SolumbraCardSpec(BiomeAffinity.EdenDay,        DayNightPhase.Day,   "EdenDay",        "eden_day_001",        "Eden",              "Habitat_EdenDay",        45, 14, true),
            new SolumbraCardSpec(BiomeAffinity.EdenNight,      DayNightPhase.Night, "EdenNight",      "eden_night_001",      "Eden (Night)",      "Habitat_EdenNight",       0, 14, false),
            new SolumbraCardSpec(BiomeAffinity.MothhavenDay,   DayNightPhase.Day,   "MothhavenDay",   "mothhaven_day_001",   "Mothhaven",         "Habitat_MothhavenDay",   45, 14, true),
            new SolumbraCardSpec(BiomeAffinity.MothhavenNight, DayNightPhase.Night, "MothhavenNight", "mothhaven_night_001", "Mothhaven (Night)", "Habitat_MothhavenNight",  0, 14, false),
            new SolumbraCardSpec(BiomeAffinity.StarwellDay,    DayNightPhase.Day,   "StarwellDay",    "starwell_day_001",    "Starwell",          "Habitat_StarwellDay",    45, 14, true),
            new SolumbraCardSpec(BiomeAffinity.StarwellNight,  DayNightPhase.Night, "StarwellNight",  "starwell_night_001",  "Starwell (Night)",  "Habitat_StarwellNight",   0, 14, false),
        };

        [MenuItem("Tools/LumiWorld/Island 5/Setup Solumbra Island, 6 Biomes & Cards (C2)")]
        public static void SetupSolumbraIslandAndBiomes()
        {
            var failures = new List<string>();
            EnsureFolder(BiomeVisualsFolder);
            EnsureFolder(RootCardsFolder);
            EnsureFolder(HabitatsFolder);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Verify bare hex terrain prefabs & single biome hexes (ensure MeshCollider on bare tiles!)
            GameObject[] bareHexPrefabs = LoadAndVerifyBareHexTiles(failures);
            List<GameObject> singleBiomeHexPrefabs = LoadSingleBiomeHexTiles(failures);

            // 2. Build 24 independent Solumbra BiomeVisualSet prefabs (6 affinities x 1/3/6/10Hex) with SolumbraClusterPhaseVisual
            var propPrefabs = LoadPropPrefabs(failures);
            var visualSets = BuildAllSixBiomeVisualPrefabs(propPrefabs, failures);

            // 3. Build 6 Dual-Phase Nature CardData + 1 SolumbraShift Special CardData
            var natureCards = BuildCardDataAssets(out CardData solumbraShiftCard, failures);

            // 4. Build 6 NatureHabitatDefinitions & register in ResourceProductionCatalog
            var habitatDefs = BuildNatureHabitatDefinitions(natureCards, failures);
            UpsertResourceProductionCatalog(habitatDefs, failures);

            // 5. Upsert IslandCatalog (IslandDefinition "solumbra" + 6 BiomeVisualSets) & verify zero boundary overlap
            UpsertIslandCatalog(bareHexPrefabs, natureCards, visualSets, solumbraShiftCard, failures);

            // 6. Upsert TileCatalog, CardCatalog (x2), and ShopCatalog (3 base Nature stacks + SolumbraShift)
            UpsertTileCatalog(bareHexPrefabs, singleBiomeHexPrefabs, failures);

            var allSevenCards = new List<CardData>();
            foreach (var spec in NatureSpecs)
            {
                if (natureCards.TryGetValue(spec.Affinity, out var c) && c != null) allSevenCards.Add(c);
            }
            if (solumbraShiftCard != null) allSevenCards.Add(solumbraShiftCard);

            UpsertCardCatalog(SaveCardCatalogPath, allSevenCards, failures);
            UpsertCardCatalog(ResourcesCardCatalogPath, allSevenCards, failures);

            var shopCards = new List<CardData>
            {
                natureCards.GetValueOrDefault(BiomeAffinity.EdenDay),
                natureCards.GetValueOrDefault(BiomeAffinity.MothhavenDay),
                natureCards.GetValueOrDefault(BiomeAffinity.StarwellDay),
                solumbraShiftCard
            }.Where(c => c != null).ToList();
            UpsertShopCatalog(ShopCatalogPath, shopCards, failures);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 7. Strict End-to-End Verification Gate
            VerifyAll(natureCards, solumbraShiftCard, visualSets, failures);

            if (failures.Count > 0)
            {
                string summary = string.Join("\n", failures);
                Debug.LogError($"[Island5C2] SETUP VERIFICATION FAILED ({failures.Count}):\n{summary}");
                throw new InvalidOperationException($"SetupSolumbraIslandAndBiomes failed with {failures.Count} issues.");
            }

            Debug.Log("[Island5C2] VERIFIED 100%! Island 'solumbra', 6 Affinities, 24 BiomeVisualSet Prefabs (1/3/6/10Hex with Active/Dormant SolumbraClusterPhaseVisual), 7 CardData (3 dual-face stacks + SolumbraShift), 6 NatureHabitatDefinitions, TileCatalog, CardCatalog x2 & ShopCatalog ALL WIRED CLEANLY!");
        }

        [MenuItem("Tools/LumiWorld/Island 5/Sync C3 DisasterBalance & Legend DivineRevival")]
        public static void SyncC3DisasterBalanceAndRevival()
        {
            var failures = new List<string>();
            string[] balancePaths =
            {
                "Assets/Data/Disaster/DisasterBalance.asset",
                "Assets/Resources/DisasterBalance.asset"
            };

            foreach (string bp in balancePaths)
            {
                DisasterBalance bal = AssetDatabase.LoadAssetAtPath<DisasterBalance>(bp);
                if (bal == null)
                {
                    failures.Add($"[Island5C3] Missing DisasterBalance at '{bp}'.");
                    continue;
                }
                bal.FillMissingRules();
                if (bal.solumbraOverflipThreshold < 2) bal.solumbraOverflipThreshold = 3;
                if (bal.solumbraOverflipWindowSeconds < 5f) bal.solumbraOverflipWindowSeconds = 45f;
                bal.spawnSolumbraCalamityOnOverflip = true;

                if (!bal.IsValid(out string err))
                    failures.Add($"[Island5C3] Invalid DisasterBalance at '{bp}': {err}");

                foreach (var k in new[] { DisasterKind.SolarEclipse, DisasterKind.LunarEclipse, DisasterKind.SolarStorm, DisasterKind.UmbralCorruption })
                {
                    if (bal.GetRule(k) == null) failures.Add($"[Island5C3] '{bp}' missing rule for {k}.");
                }
                EditorUtility.SetDirty(bal);
            }

            CardData divine = AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/DivineRevival.asset");
            if (divine == null)
            {
                failures.Add("[Island5C3] Missing Assets/Data/Cards/DivineRevival.asset.");
            }
            else
            {
                divine.rarity = CardRarity.Legend;
                divine.baseScore = 3;
                divine.shopPrice = 140;
                divine.placementFee = 20;
                EditorUtility.SetDirty(divine);
            }

            // Verify EclipseSickness medicine rules (both S7 Night & S8 Day + F7 Panacea cure EclipseSickness!)
            var illnessSettings = new CreatureIllnessSettings();
            var medRules = illnessSettings.BuildMedicineRules();
            bool s7Ok = medRules.TryFind(CreatureIllnessSettings.LunarMistCalmingDraughtId, out var r7) && r7.CanCure(CreatureIllnessKind.EclipseSickness);
            bool s8Ok = medRules.TryFind(CreatureIllnessSettings.GoldenDawnVitalityElixirId, out var r8) && r8.CanCure(CreatureIllnessKind.EclipseSickness);
            bool f7Ok = medRules.TryFind(CreatureIllnessSettings.AuroraPanaceaElixirId, out var rf7) && rf7.CanCure(CreatureIllnessKind.EclipseSickness);
            if (!s7Ok || !s8Ok || !f7Ok)
            {
                failures.Add("[Island5C3] EclipseSickness medicine matching failed (S7 / S8 / F7 must all cure EclipseSickness)!");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (failures.Count > 0)
            {
                string summary = string.Join("\n", failures);
                Debug.LogError($"[Island5C3] SYNC FAILED ({failures.Count}):\n{summary}");
                throw new InvalidOperationException($"SyncC3DisasterBalanceAndRevival failed with {failures.Count} issues.");
            }

            Debug.Log("[Island5C3] VERIFIED 100%! DisasterBalance (x2) synced with 4 Solumbra rules (SolarEclipse/LunarEclipse/SolarStorm/UmbralCorruption), DivineRevival upgraded to Legend (rarity=2, shopPrice=140, placementFee=20), and EclipseSickness medicine rules (S7/S8/F7) verified!");
        }

        // =========================================================================
        // 1. BARE HEX TILES & PROP PREFABS
        // =========================================================================

        private static GameObject[] LoadAndVerifyBareHexTiles(List<string> failures)
        {
            string[] names = { "IS5_Solumbra_Low", "IS5_Solumbra_Med", "IS5_Solumbra_High" };
            var result = new GameObject[3];
            for (int i = 0; i < 3; i++)
            {
                string path = $"{HexPrefabsFolder}/{names[i]}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    failures.Add($"[Island5C2] Missing bare hex prefab '{path}'. Run Phase 2C rebuild first.");
                    continue;
                }

                // Guarantee every bare ground tile has a MeshCollider for placement raycasts
                if (prefab.GetComponentInChildren<Collider>(true) == null)
                {
                    GameObject contents = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        MeshFilter mf = contents.GetComponentInChildren<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            var mc = mf.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                            PrefabUtility.SaveAsPrefabAsset(contents, path);
                        }
                    }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
                result[i] = prefab;
            }
            return result;
        }

        private static List<GameObject> LoadSingleBiomeHexTiles(List<string> failures)
        {
            string[] names =
            {
                "IS5_Eden_Day_Hex", "IS5_Eden_Night_Hex",
                "IS5_Mothhaven_Day_Hex", "IS5_Mothhaven_Night_Hex",
                "IS5_Starwell_Day_Hex", "IS5_Starwell_Night_Hex"
            };
            var list = new List<GameObject>();
            foreach (string n in names)
            {
                string path = $"{HexPrefabsFolder}/{n}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) failures.Add($"[Island5C2] Missing single biome hex '{path}'.");
                else list.Add(prefab);
            }
            return list;
        }

        private static Dictionary<string, GameObject> LoadPropPrefabs(List<string> failures)
        {
            var dict = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            string[] keys =
            {
                "ED-01A", "ED-01B", "ED-02", "ED-03", "ED-04", "ED-05", "ED-RimFiligree",
                "MH-01", "MH-02", "MH-03", "MH-04", "MH-05", "MH-05B", "MH-06", "MH-07", "MH-08", "MH-09", "MH-10",
                "SW-01", "SW-02", "SW-03", "SW-04", "SW-05", "SW-05B_Aqua", "SW-06",
                "IS5_MossClumpA", "IS5_MossClumpB", "IS5_MossClumpC"
            };
            foreach (string k in keys)
            {
                string path = $"{PropsPrefFolder}/{k}.prefab";
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (p == null) failures.Add($"[Island5C2] Missing prop prefab '{path}'.");
                else dict[k] = p;
            }
            return dict;
        }

        // =========================================================================
        // 2. 24 INDEPENDENT BIOME VISUAL PREFABS (6 AFFINITIES x 1/3/6/10 HEX)
        // =========================================================================

        private sealed class BuiltVisualSet
        {
            public GameObject Single, Three, Six, Ten;
        }

        private static Dictionary<BiomeAffinity, BuiltVisualSet> BuildAllSixBiomeVisualPrefabs(
            Dictionary<string, GameObject> props,
            List<string> failures)
        {
            var result = new Dictionary<BiomeAffinity, BuiltVisualSet>();

            Material matButterfly = AssetDatabase.LoadAssetAtPath<Material>($"{PropsMatsFolder}/Mat_IS5_VFX_GoldenButterfly.mat");
            Material matFirefly = AssetDatabase.LoadAssetAtPath<Material>($"{PropsMatsFolder}/Mat_IS5_VFX_FireflyStar.mat");

            foreach (var spec in NatureSpecs)
            {
                bool isNight = spec.Phase == DayNightPhase.Night;
                string family = GetBiomeFamily(spec.Affinity); // Eden | Mothhaven | Starwell
                float height = GetTierHeight(spec.Affinity);   // 2.60 | 1.80 | 1.00
                uint layerMask = family == "Eden" ? SolumbraEdenLightLayerMask : 1u;

                var set = new BuiltVisualSet
                {
                    Single = BuildSingleHexBiomeVisual(spec, family, height, isNight, layerMask, props, failures),
                    Three  = BuildTriangleBiomeVisual(spec, family, height, 3,  isNight, layerMask, props, matButterfly, matFirefly, failures),
                    Six    = BuildTriangleBiomeVisual(spec, family, height, 6,  isNight, layerMask, props, matButterfly, matFirefly, failures),
                    Ten    = BuildTriangleBiomeVisual(spec, family, height, 10, isNight, layerMask, props, matButterfly, matFirefly, failures)
                };
                result[spec.Affinity] = set;
            }

            return result;
        }

        private static GameObject BuildSingleHexBiomeVisual(
            SolumbraCardSpec spec, string family, float height, bool isNight, uint layerMask,
            Dictionary<string, GameObject> props, List<string> failures)
        {
            string singleHexName = $"IS5_{family}_{(isNight ? "Night" : "Day")}_Hex";
            GameObject srcHex = AssetDatabase.LoadAssetAtPath<GameObject>($"{HexPrefabsFolder}/{singleHexName}.prefab");
            if (srcHex == null)
            {
                failures.Add($"[Island5C2] Missing source single hex '{singleHexName}.prefab'.");
                return null;
            }

            MeshFilter srcMf = srcHex.GetComponentInChildren<MeshFilter>();
            MeshRenderer srcMr = srcHex.GetComponentInChildren<MeshRenderer>();

            string prefabName = $"Solumbra_Biome_{spec.FileName}_1Hex";
            var root = new GameObject(prefabName);
            try
            {
                // Direct child "Ground_Basin" so BiomeSurface registers ground collider cleanly
                var groundGo = new GameObject("Ground_Basin");
                groundGo.transform.SetParent(root.transform, false);
                if (srcMf != null) groundGo.AddComponent<MeshFilter>().sharedMesh = srcMf.sharedMesh;
                var mr = groundGo.AddComponent<MeshRenderer>();
                if (srcMr != null) mr.sharedMaterials = srcMr.sharedMaterials;
                mr.renderingLayerMask = layerMask;

                var propsRoot = new GameObject("Props");
                propsRoot.transform.SetParent(root.transform, false);
                if (family == "Eden")
                {
                    PlaceProp(propsRoot.transform, props, isNight ? "ED-05" : "ED-04", new Vector3(-0.34f, height, 0.20f), 20f, 0.62f);
                    PlaceProp(propsRoot.transform, props, "ED-03", new Vector3(0.36f, height, -0.22f), -18f, 0.65f);
                }
                else if (family == "Mothhaven")
                {
                    PlaceProp(propsRoot.transform, props, isNight ? "MH-10" : "MH-09", new Vector3(-0.28f, height, 0.16f), 15f, 0.65f);
                    PlaceProp(propsRoot.transform, props, "MH-07", new Vector3(0.30f, height, -0.14f), -22f, 0.68f);
                }
                else
                {
                    PlaceProp(propsRoot.transform, props, "SW-06", new Vector3(-0.26f, height, 0.18f), 16f, 0.66f);
                    PlaceProp(propsRoot.transform, props, "SW-03", new Vector3(0.32f, height, -0.18f), -16f, 0.62f);
                }

                var ctrl = root.AddComponent<SolumbraClusterPhaseVisual>();
                ctrl.Configure(spec.Phase, SolumbraPhasePreviewController.CollectSolumbraRenderers(root.transform), null, null);

                return PrefabUtility.SaveAsPrefabAsset(root, $"{BiomeVisualsFolder}/{prefabName}.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static GameObject BuildTriangleBiomeVisual(
            SolumbraCardSpec spec, string family, float height, int hexCount, bool isNight, uint layerMask,
            Dictionary<string, GameObject> props, Material matButterfly, Material matFirefly, List<string> failures)
        {
            string tag = $"{hexCount}Hex";
            string srcClusterPath = $"{HexPrefabsFolder}/Solumbra_{family}_{tag}.prefab";
            GameObject srcCluster = AssetDatabase.LoadAssetAtPath<GameObject>(srcClusterPath);
            if (srcCluster == null)
            {
                failures.Add($"[Island5C2] Missing cluster surface prefab '{srcClusterPath}'.");
                return null;
            }

            var hexes = HexBiomeSurfaceMeshBuilder.GetUprightTriangleHexes(hexCount);
            HexBiomeSurfaceMeshBuilder.ComputeClusterBoundsXZ(hexes, out Vector2 minXZ, out Vector2 maxXZ, out Vector3 centroidXZ);

            Vector3 QToLocal(float tx, float yPngTopDown, float y)
            {
                float wx = Mathf.Lerp(minXZ.x, maxXZ.x, tx) - centroidXZ.x;
                float wz = Mathf.Lerp(minXZ.y, maxXZ.y, 1f - yPngTopDown) - centroidXZ.z;
                return new Vector3(wx, y, wz);
            }

            string prefabName = $"Solumbra_Biome_{spec.FileName}_{tag}";
            var root = new GameObject(prefabName);
            try
            {
                // 1. Direct child "Ground_Basin" (required exact name for BiomeSurface ground collider!)
                Transform srcGround = srcCluster.transform.Find("GroundSurface");
                if (srcGround != null)
                {
                    var gMf = srcGround.GetComponent<MeshFilter>();
                    var gMr = srcGround.GetComponent<MeshRenderer>();
                    var gGo = new GameObject("Ground_Basin");
                    gGo.transform.SetParent(root.transform, false);
                    gGo.AddComponent<MeshFilter>().sharedMesh = gMf != null ? gMf.sharedMesh : null;
                    var mr = gGo.AddComponent<MeshRenderer>();
                    if (gMr != null) mr.sharedMaterials = gMr.sharedMaterials;
                    mr.renderingLayerMask = layerMask;
                }
                else
                {
                    failures.Add($"[Island5C2] Missing GroundSurface inside '{srcClusterPath}'.");
                }

                // 2. Direct child "Water_Surface" for Starwell (required exact name for BiomeSurface.HasWaterSurface!)
                Transform srcWater = srcCluster.transform.Find("WaterSurface");
                if (srcWater != null)
                {
                    var wMf = srcWater.GetComponent<MeshFilter>();
                    var wMr = srcWater.GetComponent<MeshRenderer>();
                    var wGo = new GameObject("Water_Surface");
                    wGo.transform.SetParent(root.transform, false);
                    wGo.AddComponent<MeshFilter>().sharedMesh = wMf != null ? wMf.sharedMesh : null;
                    var mr = wGo.AddComponent<MeshRenderer>();
                    if (wMr != null) mr.sharedMaterials = wMr.sharedMaterials;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                }

                // 3. Phase-locked Props & Optional Local Accent Lights
                var propsRoot = new GameObject("Props");
                propsRoot.transform.SetParent(root.transform, false);

                var accentLights = new List<Light>();
                var accentPeaks = new List<float>();

                float propScale = hexCount == 3 ? 0.78f : (hexCount == 10 ? 1.15f : 1.0f);

                if (family == "Eden")
                {
                    PlaceProp(propsRoot.transform, props, isNight ? "ED-01B" : "ED-01A", QToLocal(0.50f, 0.44f, height), 0f, 1.05f * propScale);
                    PlaceProp(propsRoot.transform, props, "ED-02", QToLocal(0.75f, 0.67f, height), -22f, 0.92f * propScale);
                    PlaceProp(propsRoot.transform, props, "ED-03", QToLocal(0.16f, 0.80f, height), 18f, 0.90f * propScale);
                    PlaceProp(propsRoot.transform, props, "ED-03", QToLocal(0.84f, 0.80f, height), -18f, 0.90f * propScale);

                    string bushKey = isNight ? "ED-05" : "ED-04";
                    Vector2[] bushPts = hexCount == 3
                        ? new[] { new Vector2(0.24f, 0.62f), new Vector2(0.77f, 0.62f) }
                        : new[] { new Vector2(0.25f, 0.55f), new Vector2(0.19f, 0.69f), new Vector2(0.76f, 0.54f), new Vector2(0.83f, 0.68f) };
                    float[] bushRots = { 24f, -15f, -32f, 18f };
                    float[] bushScls = { 1.05f, 0.92f, 1.02f, 0.88f };
                    for (int b = 0; b < bushPts.Length; b++)
                    {
                        PlaceProp(propsRoot.transform, props, bushKey, QToLocal(bushPts[b].x, bushPts[b].y, height), bushRots[b], bushScls[b] * propScale);
                    }

                    if (hexCount == 10)
                    {
                        PlaceProp(propsRoot.transform, props, bushKey, QToLocal(0.32f, 0.34f, height), 42f, 0.96f);
                        PlaceProp(propsRoot.transform, props, bushKey, QToLocal(0.68f, 0.34f, height), -42f, 0.96f);
                        PlaceProp(propsRoot.transform, props, "ED-03", QToLocal(0.50f, 0.16f, height), 0f, 0.94f);
                    }

                    // Snap ED-RimFiligree onto front outer row hexes (r == 0)
                    foreach (var hx in hexes)
                    {
                        if (hx.R != 0) continue;
                        Vector3 hc = HexMetrics.HexToWorldPosition(hx, 0f) - centroidXZ;
                        Vector3 tip = new Vector3(hc.x, height + 0.004f, hc.z - HexMetrics.OuterRadius);
                        PlaceProp(propsRoot.transform, props, "ED-RimFiligree", tip, 0f, 1.0f);
                    }

                    if (isNight)
                    {
                        var orbLightGo = new GameObject("ED01B_IsolatedMoonOrbLight");
                        orbLightGo.transform.SetParent(propsRoot.transform, false);
                        orbLightGo.transform.localPosition = QToLocal(0.50f, 0.44f, height + 1.65f * propScale);
                        Light orbLight = orbLightGo.AddComponent<Light>();
                        orbLight.type = LightType.Point;
                        orbLight.color = new Color(1.0f, 0.76f, 0.36f, 1f);
                        float peak = 4.5f * propScale;
                        orbLight.intensity = peak;
                        orbLight.range = 6.2f * propScale;
                        orbLight.shadows = LightShadows.None;
                        orbLight.renderingLayerMask = (int)SolumbraEdenLightLayerMask;
                        accentLights.Add(orbLight);
                        accentPeaks.Add(peak);

                        if (matButterfly != null)
                        {
                            AddAmbientVfx(propsRoot.transform, "VFX_EdenButterflies", QToLocal(0.50f, 0.44f, height + 2.20f * propScale), matButterfly, 1.50f * propScale, 0.24f, hexCount == 3 ? 4 : 6);
                        }
                    }
                }
                else if (family == "Mothhaven")
                {
                    string heroTree = isNight ? "MH-03" : "MH-01";
                    string sideTree = isNight ? "MH-04" : "MH-02";
                    string mushKey = isNight ? "MH-10" : "MH-09";

                    PlaceProp(propsRoot.transform, props, heroTree, QToLocal(0.45f, 0.28f, height), -12f, 1.05f * propScale);
                    if (hexCount >= 6)
                    {
                        PlaceProp(propsRoot.transform, props, sideTree, QToLocal(0.24f, 0.56f, height), 18f, 0.96f * propScale);
                        PlaceProp(propsRoot.transform, props, sideTree, QToLocal(0.76f, 0.56f, height), -24f, 0.94f * propScale);
                    }
                    else
                    {
                        PlaceProp(propsRoot.transform, props, sideTree, QToLocal(0.24f, 0.66f, height), 18f, 0.84f * propScale);
                    }

                    Vector3 hgPos = QToLocal(0.58f, 0.38f, height);
                    PlaceProp(propsRoot.transform, props, "MH-05", hgPos, -14f, 0.95f * propScale);
                    PlaceProp(propsRoot.transform, props, "MH-05B", hgPos, -14f, 0.95f * propScale);
                    PlaceProp(propsRoot.transform, props, "MH-06", QToLocal(0.32f, 0.62f, height), 28f, 0.88f * propScale);

                    Vector2[] mushPts = hexCount == 3
                        ? new[] { new Vector2(0.20f, 0.78f), new Vector2(0.80f, 0.76f) }
                        : new[] { new Vector2(0.17f, 0.77f), new Vector2(0.82f, 0.76f), new Vector2(0.67f, 0.60f) };
                    float[] mushRots = { 15f, -20f, -35f };
                    float[] mushScls = { 0.92f, 0.95f, 0.78f };
                    for (int m = 0; m < mushPts.Length; m++)
                    {
                        PlaceProp(propsRoot.transform, props, mushKey, QToLocal(mushPts[m].x, mushPts[m].y, height), mushRots[m], mushScls[m] * propScale);
                    }

                    PlaceProp(propsRoot.transform, props, "MH-07", QToLocal(0.28f, 0.45f, height), 12f, 0.86f * propScale);
                    PlaceProp(propsRoot.transform, props, "MH-07", QToLocal(0.78f, 0.66f, height), -26f, 0.84f * propScale);
                    PlaceProp(propsRoot.transform, props, "MH-08", QToLocal(0.14f, 0.74f, height), 32f, 0.88f * propScale);
                    PlaceProp(propsRoot.transform, props, "MH-08", QToLocal(0.85f, 0.80f, height), -40f, 0.88f * propScale);

                    PlaceProp(propsRoot.transform, props, "IS5_MossClumpA", QToLocal(0.20f, 0.66f, height - 0.02f), 20f, 0.65f * propScale);
                    PlaceProp(propsRoot.transform, props, "IS5_MossClumpB", QToLocal(0.79f, 0.67f, height - 0.02f), -45f, 0.62f * propScale);
                    PlaceProp(propsRoot.transform, props, "IS5_MossClumpC", QToLocal(0.49f, 0.31f, height - 0.02f), 75f, 0.58f * propScale);

                    if (hexCount == 10)
                    {
                        PlaceProp(propsRoot.transform, props, sideTree, QToLocal(0.18f, 0.76f, height), 34f, 0.92f);
                        PlaceProp(propsRoot.transform, props, sideTree, QToLocal(0.82f, 0.76f, height), -34f, 0.92f);
                        PlaceProp(propsRoot.transform, props, mushKey, QToLocal(0.36f, 0.82f, height), 12f, 0.95f);
                        PlaceProp(propsRoot.transform, props, mushKey, QToLocal(0.64f, 0.82f, height), -16f, 0.95f);
                    }

                    if (isNight && matFirefly != null)
                    {
                        AddAmbientVfx(propsRoot.transform, "VFX_MothhavenFireflies", QToLocal(0.50f, 0.50f, height + 1.55f * propScale), matFirefly, 2.1f * propScale, 0.16f, hexCount == 3 ? 7 : 12);
                    }
                }
                else // Starwell
                {
                    float waterY = height - 0.068f;
                    PlaceProp(propsRoot.transform, props, isNight ? "SW-02" : "SW-01", QToLocal(0.50f, 0.21f, height), 0f, 1.08f * propScale);
                    PlaceProp(propsRoot.transform, props, "SW-03", QToLocal(0.24f, 0.34f, height), 14f, 0.92f * propScale);
                    PlaceProp(propsRoot.transform, props, "SW-03", QToLocal(0.76f, 0.34f, height), -14f, 0.92f * propScale);
                    PlaceProp(propsRoot.transform, props, "SW-06", QToLocal(0.32f, 0.37f, height), 18f, 0.80f * propScale);
                    PlaceProp(propsRoot.transform, props, "SW-06", QToLocal(0.68f, 0.37f, height), -18f, 0.80f * propScale);

                    if (isNight)
                    {
                        PlaceProp(propsRoot.transform, props, "SW-05", QToLocal(0.37f, 0.50f, waterY - 0.01f), 12f, 0.86f * propScale);
                        PlaceProp(propsRoot.transform, props, "SW-05B_Aqua", QToLocal(0.63f, 0.50f, waterY - 0.01f), -12f, 0.86f * propScale);
                        if (matFirefly != null)
                        {
                            AddAmbientVfx(propsRoot.transform, "VFX_StarwellStardust", QToLocal(0.50f, 0.48f, height + 1.40f * propScale), matFirefly, 1.9f * propScale, 0.14f, hexCount == 3 ? 6 : 10);
                        }
                    }
                    else
                    {
                        PlaceProp(propsRoot.transform, props, "SW-04", QToLocal(0.37f, 0.50f, waterY - 0.01f), 26f, 0.84f * propScale);
                        PlaceProp(propsRoot.transform, props, "SW-04", QToLocal(0.63f, 0.50f, waterY - 0.01f), -24f, 0.84f * propScale);
                    }

                    if (hexCount == 10)
                    {
                        PlaceProp(propsRoot.transform, props, "SW-03", QToLocal(0.14f, 0.78f, height), 22f, 0.90f);
                        PlaceProp(propsRoot.transform, props, "SW-03", QToLocal(0.86f, 0.78f, height), -22f, 0.90f);
                        PlaceProp(propsRoot.transform, props, "SW-06", QToLocal(0.20f, 0.82f, height), 10f, 0.86f);
                        PlaceProp(propsRoot.transform, props, "SW-06", QToLocal(0.80f, 0.82f, height), -10f, 0.86f);
                    }
                }

                var ctrl = root.AddComponent<SolumbraClusterPhaseVisual>();
                ctrl.Configure(
                    spec.Phase,
                    SolumbraPhasePreviewController.CollectSolumbraRenderers(root.transform),
                    accentLights.Count > 0 ? accentLights.ToArray() : null,
                    accentPeaks.Count > 0 ? accentPeaks.ToArray() : null);

                return PrefabUtility.SaveAsPrefabAsset(root, $"{BiomeVisualsFolder}/{prefabName}.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // =========================================================================
        // 3. 7 CARD DATA ASSETS (3 DUAL-PHASE NATURE PAIRS + SOLUMBRA SHIFT)
        // =========================================================================

        private static Dictionary<BiomeAffinity, CardData> BuildCardDataAssets(
            out CardData solumbraShiftCard, List<string> failures)
        {
            var map = new Dictionary<BiomeAffinity, CardData>();
            foreach (var s in NatureSpecs)
            {
                string artPath = $"{EnvCardArtFolder}/{s.FileName}.png";
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(artPath);
                if (sp == null) failures.Add($"[Island5C2] Missing card Sprite at '{artPath}'.");

                CardData card = LoadOrCreate<CardData>($"{RootCardsFolder}/{s.FileName}.asset");
                card.cardID = s.CardId;
                card.cardName = s.DisplayName;
                card.cardImage = sp;
                card.cardType = CardType.Terrain;
                card.rarity = CardRarity.Common;
                card.islandId = IslandId;
                card.sharedAcrossRainIslands = false;
                card.sharedAcrossUnlockedIslands = false;
                card.reusable = false;
                card.baseScore = 1;
                card.alwaysBaseScore = false;
                card.shopPrice = s.ShopPrice;
                card.shopGemPrice = 0;
                card.gemPrice = 0;
                card.placementFee = s.PlacementFee;
                card.clearPropsOnTransform = true;
                card.occupiesTile = true;
                card.replacesTile = false;
                card.alternatePhaseCard = null;
                card.primaryPhaseCard = null;
                EditorUtility.SetDirty(card);
                map[s.Affinity] = card;
            }

            // Wire bidirectional dual-phase links (shared 3 base inventories -> 6 placement faces)
            LinkDualPhasePair(map[BiomeAffinity.EdenDay],      map[BiomeAffinity.EdenNight]);
            LinkDualPhasePair(map[BiomeAffinity.MothhavenDay], map[BiomeAffinity.MothhavenNight]);
            LinkDualPhasePair(map[BiomeAffinity.StarwellDay],  map[BiomeAffinity.StarwellNight]);

            // Special Tool Card: SolumbraShift (data ready in C2; full disaster/overflip runtime wired in C3)
            string shiftArtPath = $"{EnvCardArtFolder}/SolumbraShift.png";
            Sprite shiftSp = AssetDatabase.LoadAssetAtPath<Sprite>(shiftArtPath);
            if (shiftSp == null) failures.Add($"[Island5C2] Missing SolumbraShift Sprite at '{shiftArtPath}'.");

            solumbraShiftCard = LoadOrCreate<CardData>($"{RootCardsFolder}/SolumbraShift.asset");
            solumbraShiftCard.cardID = "SolumbraShift";
            solumbraShiftCard.cardName = "Solumbra Shift";
            solumbraShiftCard.cardImage = shiftSp;
            solumbraShiftCard.cardType = CardType.Special;
            solumbraShiftCard.rarity = CardRarity.Epic;
            solumbraShiftCard.islandId = IslandId;
            solumbraShiftCard.sharedAcrossRainIslands = false;
            solumbraShiftCard.sharedAcrossUnlockedIslands = false;
            solumbraShiftCard.reusable = false;
            solumbraShiftCard.baseScore = 1;
            solumbraShiftCard.alwaysBaseScore = true;
            solumbraShiftCard.shopPrice = 50;
            solumbraShiftCard.shopGemPrice = 0;
            solumbraShiftCard.gemPrice = 0;
            solumbraShiftCard.placementFee = 10;
            solumbraShiftCard.replacesTile = false;
            solumbraShiftCard.clearPropsOnTransform = false;
            solumbraShiftCard.occupiesTile = false;
            solumbraShiftCard.alternatePhaseCard = null;
            solumbraShiftCard.primaryPhaseCard = null;
            EditorUtility.SetDirty(solumbraShiftCard);

            return map;
        }

        private static void LinkDualPhasePair(CardData primaryDay, CardData alternateNight)
        {
            if (primaryDay == null || alternateNight == null) return;
            primaryDay.alternatePhaseCard = alternateNight;
            primaryDay.primaryPhaseCard = null;
            alternateNight.alternatePhaseCard = null;
            alternateNight.primaryPhaseCard = primaryDay;
            EditorUtility.SetDirty(primaryDay);
            EditorUtility.SetDirty(alternateNight);
        }

        // =========================================================================
        // 4. 6 NATURE HABITAT DEFINITIONS & RESOURCE PRODUCTION CATALOG
        // =========================================================================

        private static List<NatureHabitatDefinition> BuildNatureHabitatDefinitions(
            Dictionary<BiomeAffinity, CardData> natureCards, List<string> failures)
        {
            var list = new List<NatureHabitatDefinition>();
            foreach (var s in NatureSpecs)
            {
                NatureHabitatDefinition def = LoadOrCreate<NatureHabitatDefinition>($"{HabitatsFolder}/{s.HabitatAssetName}.asset");
                def.natureCard = natureCards.GetValueOrDefault(s.Affinity);
                def.affinity = s.Affinity;
                def.island = HabitatIsland.Solumbra;
                def.layoutProfile = null; // Triangle-formation biomes use IslandCatalog.biomeVisuals like Wet Island
                if (def.natureCard == null) failures.Add($"[Island5C2] Missing natureCard for {s.HabitatAssetName}.");
                EditorUtility.SetDirty(def);
                list.Add(def);
            }
            return list;
        }

        private static void UpsertResourceProductionCatalog(List<NatureHabitatDefinition> solumbraHabitats, List<string> failures)
        {
            ResourceProductionCatalog catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(ProductionCatalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island5C2] Missing ResourceProductionCatalog at '{ProductionCatalogPath}'.");
                return;
            }
            if (catalog.habitats == null) catalog.habitats = new List<NatureHabitatDefinition>();
            catalog.habitats.RemoveAll(h => h != null && h.island == HabitatIsland.Solumbra);
            foreach (var def in solumbraHabitats)
            {
                if (def != null && !catalog.habitats.Contains(def)) catalog.habitats.Add(def);
            }
            EditorUtility.SetDirty(catalog);
        }

        // =========================================================================
        // 5. ISLAND CATALOG UPSERT ("solumbra" + 6 BIOME VISUAL SETS)
        // =========================================================================

        private static void UpsertIslandCatalog(
            GameObject[] bareHexPrefabs,
            Dictionary<BiomeAffinity, CardData> natureCards,
            Dictionary<BiomeAffinity, BuiltVisualSet> visualSets,
            CardData solumbraShiftCard,
            List<string> failures)
        {
            IslandCatalog catalog = AssetDatabase.LoadAssetAtPath<IslandCatalog>(IslandCatalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island5C2] Missing IslandCatalog at '{IslandCatalogPath}'.");
                return;
            }
            if (catalog.islands == null) catalog.islands = new List<IslandDefinition>();
            if (catalog.biomeVisuals == null) catalog.biomeVisuals = new List<BiomeVisualSet>();

            IslandDefinition sol = catalog.islands.Find(i => i != null && string.Equals(i.id, IslandId, StringComparison.OrdinalIgnoreCase));
            if (sol == null)
            {
                sol = new IslandDefinition { id = IslandId };
                catalog.islands.Add(sol);
            }

            CardData raiseCard = AssetDatabase.LoadAssetAtPath<CardData>(RaiseCardPath);
            CardData lowerCard = AssetDatabase.LoadAssetAtPath<CardData>(LowerCardPath);
            var tools = new List<CardData>();
            if (raiseCard != null) tools.Add(raiseCard);
            if (raiseCard == null && lowerCard != null) tools.Add(lowerCard); // Raise.asset is the merged Raise / Lower card
            if (raiseCard == null) Debug.LogError($"[Island5] Raise / Lower card not found at {RaiseCardPath}.");
            if (solumbraShiftCard != null) tools.Add(solumbraShiftCard);

            sol.id = IslandId;
            sol.displayName = "Solumbra";
            sol.habitatIsland = HabitatIsland.Solumbra;
            sol.center = new HexCoordinates(180, 0);
            sol.expansionRadius = 4; // 61 super-hex clusters (~1,159 hexes) — ample space for all 6 Day/Night biomes + zero overlap with Frostveil (135,0)!
            sol.clusterRadius = 2;
            sol.unlockCoins = 500;
            sol.prerequisiteIsland = "frost";
            sol.discoveryBiomes = new[] { BiomeAffinity.Crystalglade, BiomeAffinity.Frostspire, BiomeAffinity.Driftfloe };
            sol.discoveryCreatures = 0;
            sol.allowsRain = false;
            sol.allowsTerraform = true;
            sol.allowsSharedSettlements = true;
            sol.grantAllStartingNature = true;
            sol.startingRain = 4; // Grants 4x SolumbraShift alongside the 3x dual-face Nature cards
            sol.centerLandmark = null;
            sol.terrainZones = Array.Empty<IslandTerrainZone>();
            sol.reclamationObstacles = Array.Empty<GameObject>(); // Confirmed: no watering or reclamation clutter on Island 5!
            sol.dryTiles = bareHexPrefabs;
            sol.lushTiles = Array.Empty<GameObject>();
            // Start with 3 base dual-face Nature inventories (Eden, Mothhaven, Starwell)
            sol.startingNature = new[]
            {
                natureCards.GetValueOrDefault(BiomeAffinity.EdenDay),
                natureCards.GetValueOrDefault(BiomeAffinity.MothhavenDay),
                natureCards.GetValueOrDefault(BiomeAffinity.StarwellDay)
            };
            sol.startingKitNature = Array.Empty<CardData>();
            sol.startingTools = tools.ToArray();

            // Verify zero boundary overlap against ALL existing islands (Starter/Wet/Desert/Frost)
            IslandClusterBoundary solBoundary = sol.CreateBoundary();
            foreach (var other in catalog.islands)
            {
                if (other == null || string.Equals(other.id, IslandId, StringComparison.OrdinalIgnoreCase)) continue;
                if (solBoundary.Overlaps(other.CreateBoundary()))
                {
                    failures.Add($"[Island5C2] Solumbra boundary overlaps island '{other.id}'! Center={sol.center}, other={other.center}");
                }
            }

            // Upsert all 6 independent Solumbra BiomeVisualSets
            var solCardIds = new HashSet<string>(NatureSpecs.Select(s => s.CardId), StringComparer.OrdinalIgnoreCase);
            catalog.biomeVisuals.RemoveAll(v => v != null && v.nature != null && solCardIds.Contains(v.nature.cardID));
            foreach (var s in NatureSpecs)
            {
                if (!natureCards.TryGetValue(s.Affinity, out var card) || card == null) continue;
                if (!visualSets.TryGetValue(s.Affinity, out var built) || built == null) continue;
                catalog.biomeVisuals.Add(new BiomeVisualSet
                {
                    nature = card,
                    single = built.Single,
                    three = built.Three,
                    six = built.Six,
                    ten = built.Ten
                });
            }

            EditorUtility.SetDirty(catalog);
        }

        // =========================================================================
        // 6. TILE, CARD & SHOP CATALOG UPSERTS
        // =========================================================================

        private static void UpsertTileCatalog(GameObject[] bareHexPrefabs, List<GameObject> biomeHexPrefabs, List<string> failures)
        {
            TileCatalog tileCatalog = AssetDatabase.LoadAssetAtPath<TileCatalog>(TileCatalogPath);
            if (tileCatalog == null)
            {
                failures.Add($"[Island5C2] Missing TileCatalog at '{TileCatalogPath}'.");
                return;
            }
            var so = new SerializedObject(tileCatalog);
            SerializedProperty entriesProp = so.FindProperty("entries");
            if (entriesProp == null || !entriesProp.isArray)
            {
                failures.Add($"[Island5C2] TileCatalog missing 'entries' array.");
                return;
            }

            var existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entriesProp.arraySize; i++)
            {
                string k = entriesProp.GetArrayElementAtIndex(i).FindPropertyRelative("key")?.stringValue;
                if (!string.IsNullOrEmpty(k)) existingKeys.Add(k);
            }

            var allTiles = new List<GameObject>();
            if (bareHexPrefabs != null) allTiles.AddRange(bareHexPrefabs);
            if (biomeHexPrefabs != null) allTiles.AddRange(biomeHexPrefabs);

            foreach (GameObject prefab in allTiles)
            {
                if (prefab == null) continue;
                string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
                if (string.IsNullOrEmpty(guid) || existingKeys.Contains(guid)) continue;
                int idx = entriesProp.arraySize;
                entriesProp.InsertArrayElementAtIndex(idx);
                SerializedProperty el = entriesProp.GetArrayElementAtIndex(idx);
                el.FindPropertyRelative("key").stringValue = guid;
                el.FindPropertyRelative("prefab").objectReferenceValue = prefab;
                existingKeys.Add(guid);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tileCatalog);
        }

        private static void UpsertCardCatalog(string catalogPath, List<CardData> solumbraCards, List<string> failures)
        {
            CardCatalog catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(catalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island5C2] Missing CardCatalog at '{catalogPath}'.");
                return;
            }
            var so = new SerializedObject(catalog);
            SerializedProperty cardsProp = so.FindProperty("cards");
            if (cardsProp == null || !cardsProp.isArray)
            {
                failures.Add($"[Island5C2] CardCatalog missing 'cards' array at '{catalogPath}'.");
                return;
            }

            var existingIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < cardsProp.arraySize; i++)
            {
                if (cardsProp.GetArrayElementAtIndex(i).objectReferenceValue is CardData c && !string.IsNullOrEmpty(c.cardID))
                    existingIds.Add(c.cardID);
            }

            foreach (CardData card in solumbraCards)
            {
                if (card == null || existingIds.Contains(card.cardID)) continue;
                int idx = cardsProp.arraySize;
                cardsProp.InsertArrayElementAtIndex(idx);
                cardsProp.GetArrayElementAtIndex(idx).objectReferenceValue = card;
                existingIds.Add(card.cardID);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }

        private static void UpsertShopCatalog(string shopCatalogPath, List<CardData> shopSolumbraCards, List<string> failures)
        {
            ShopCatalog shop = AssetDatabase.LoadAssetAtPath<ShopCatalog>(shopCatalogPath);
            if (shop == null)
            {
                failures.Add($"[Island5C2] Missing ShopCatalog at '{shopCatalogPath}'.");
                return;
            }
            if (shop.cards == null) shop.cards = new List<CardData>();

            // Remove any alternate-phase Night cards if ever accidentally added, keeping Shop clean with 3 base Nature stacks + SolumbraShift
            var nightOnlyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "eden_night_001", "mothhaven_night_001", "starwell_night_001"
            };
            shop.cards.RemoveAll(c => c != null && nightOnlyIds.Contains(c.cardID));

            foreach (CardData card in shopSolumbraCards)
            {
                if (card == null) continue;
                if (!shop.cards.Any(c => c != null && string.Equals(c.cardID, card.cardID, StringComparison.OrdinalIgnoreCase)))
                {
                    shop.cards.Add(card);
                }
            }
            EditorUtility.SetDirty(shop);
        }

        // =========================================================================
        // 7. VERIFICATION GATE
        // =========================================================================

        private static void VerifyAll(
            Dictionary<BiomeAffinity, CardData> natureCards,
            CardData solumbraShift,
            Dictionary<BiomeAffinity, BuiltVisualSet> visualSets,
            List<string> failures)
        {
            IslandCatalog ic = AssetDatabase.LoadAssetAtPath<IslandCatalog>(IslandCatalogPath);
            IslandDefinition sol = ic != null ? ic.Find(IslandId) : null;
            if (sol == null) failures.Add("[Verify] IslandCatalog missing 'solumbra'.");
            else
            {
                if (sol.allowsRain) failures.Add("[Verify] Solumbra allowsRain must be false.");
                if (!sol.allowsTerraform) failures.Add("[Verify] Solumbra allowsTerraform must be true.");
                if (sol.dryTiles == null || sol.dryTiles.Length != 3 || sol.dryTiles.Any(t => t == null))
                    failures.Add("[Verify] Solumbra dryTiles must have 3 valid elevation prefabs.");
                if (sol.reclamationObstacles != null && sol.reclamationObstacles.Length > 0)
                    failures.Add("[Verify] Solumbra must have 0 reclamationObstacles.");
            }

            ResourceProductionCatalog rpc = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(ProductionCatalogPath);
            CardCatalog saveCat = AssetDatabase.LoadAssetAtPath<CardCatalog>(SaveCardCatalogPath);
            CardCatalog resCat = AssetDatabase.LoadAssetAtPath<CardCatalog>(ResourcesCardCatalogPath);

            foreach (var s in NatureSpecs)
            {
                if (!natureCards.TryGetValue(s.Affinity, out var c) || c == null)
                    failures.Add($"[Verify] Missing CardData for {s.Affinity}.");
                else
                {
                    if (s.IsPrimaryInventoryCard && c.alternatePhaseCard == null)
                        failures.Add($"[Verify] Primary card '{c.cardID}' missing alternatePhaseCard.");
                    if (!s.IsPrimaryInventoryCard && c.primaryPhaseCard == null)
                        failures.Add($"[Verify] Alternate card '{c.cardID}' missing primaryPhaseCard.");
                    if (!s.IsPrimaryInventoryCard && c.GetInventoryCard() == c)
                        failures.Add($"[Verify] Alternate card '{c.cardID}' GetInventoryCard() did not resolve to primary card.");
                }

                if (rpc == null || !rpc.TryGetHabitat(s.CardId, out var habDef) || habDef.affinity != s.Affinity || habDef.island != HabitatIsland.Solumbra)
                    failures.Add($"[Verify] ResourceProductionCatalog missing NatureHabitatDefinition for '{s.CardId}'.");

                BiomeVisualSet bvs = ic != null ? ic.Visuals(s.CardId) : null;
                if (bvs == null || bvs.single == null || bvs.three == null || bvs.six == null || bvs.ten == null)
                    failures.Add($"[Verify] IslandCatalog missing complete BiomeVisualSet (1/3/6/10) for '{s.CardId}'.");
                else
                {
                    foreach (var p in new[] { bvs.single, bvs.three, bvs.six, bvs.ten })
                    {
                        var ctrl = p.GetComponent<SolumbraClusterPhaseVisual>();
                        if (ctrl == null || ctrl.ActivePhase != s.Phase)
                            failures.Add($"[Verify] Prefab '{p.name}' missing SolumbraClusterPhaseVisual with phase {s.Phase}.");
                        if (p.transform.Find("Ground_Basin") == null)
                            failures.Add($"[Verify] Prefab '{p.name}' missing direct child 'Ground_Basin'.");
                    }
                    if (s.Affinity == BiomeAffinity.StarwellDay || s.Affinity == BiomeAffinity.StarwellNight)
                    {
                        foreach (var p in new[] { bvs.three, bvs.six, bvs.ten })
                        {
                            if (p.transform.Find("Water_Surface") == null)
                                failures.Add($"[Verify] Starwell prefab '{p.name}' missing direct child 'Water_Surface'.");
                        }
                    }
                }

                if (saveCat == null || saveCat.Find(s.CardId) == null) failures.Add($"[Verify] Save CardCatalog missing '{s.CardId}'.");
                if (resCat == null || resCat.Find(s.CardId) == null) failures.Add($"[Verify] Resources CardCatalog missing '{s.CardId}'.");
            }

            if (solumbraShift == null || saveCat?.Find("SolumbraShift") == null || resCat?.Find("SolumbraShift") == null)
                failures.Add("[Verify] SolumbraShift missing from CardCatalog.");

            // Pure rule sanity checks (zero regression on Islands 1-4 + exact 1.3x / 0x Solumbra rates)
            if (Mathf.Abs(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.Leafwood, true) - 1f) > 0.001f ||
                Mathf.Abs(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.Crystalglade, false) - 1f) > 0.001f)
                failures.Add("[Verify] Islands 1-4 phase multiplier must remain strictly 1.0x!");

            if (Mathf.Abs(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.EdenDay, false) - 1.3f) > 0.001f ||
                Mathf.Abs(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.EdenDay, true) - 0f) > 0.001f ||
                Mathf.Abs(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.EdenNight, true) - 1.3f) > 0.001f ||
                Mathf.Abs(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.EdenNight, false) - 0f) > 0.001f)
                failures.Add("[Verify] Solumbra Active (1.3x) / Dormant (0x) multiplier rules failed!");

            if (!BiomeElevationRules.AllowsElevation(BiomeAffinity.EdenDay, 2) || BiomeElevationRules.AllowsElevation(BiomeAffinity.EdenDay, 1) ||
                !BiomeElevationRules.AllowsElevation(BiomeAffinity.MothhavenNight, 1) ||
                !BiomeElevationRules.AllowsElevation(BiomeAffinity.StarwellNight, 0))
                failures.Add("[Verify] Solumbra elevation tier rules (High/Med/Low) failed!");

            WorldMapRegionCatalog wm = WorldMapRegionCatalog.LoadOrDefault();
            if (wm == null || wm.FindRegion(IslandId) == null || !wm.FindRegion(IslandId).isAvailableInGame)
                failures.Add("[Verify] WorldMapRegionCatalog missing playable 'solumbra' region.");
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static string GetBiomeFamily(BiomeAffinity affinity)
        {
            switch (affinity)
            {
                case BiomeAffinity.EdenDay:
                case BiomeAffinity.EdenNight: return "Eden";
                case BiomeAffinity.MothhavenDay:
                case BiomeAffinity.MothhavenNight: return "Mothhaven";
                default: return "Starwell";
            }
        }

        private static float GetTierHeight(BiomeAffinity affinity)
        {
            switch (affinity)
            {
                case BiomeAffinity.EdenDay:
                case BiomeAffinity.EdenNight: return 2.60f;
                case BiomeAffinity.MothhavenDay:
                case BiomeAffinity.MothhavenNight: return 1.80f;
                default: return 1.00f;
            }
        }

        private static void PlaceProp(Transform parent, Dictionary<string, GameObject> dict, string key, Vector3 pos, float rotY, float scale)
        {
            if (!dict.TryGetValue(key, out GameObject prefab) || prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            inst.transform.localScale = Vector3.one * scale;
        }

        private static void AddAmbientVfx(Transform parent, string name, Vector3 pos, Material mat, float radius, float size, int count)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 4.5f;
            main.startSpeed = 0.08f;
            main.startSize = size;
            main.maxParticles = count;
            var em = ps.emission;
            em.rateOverTime = count / 3.0f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = radius;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
