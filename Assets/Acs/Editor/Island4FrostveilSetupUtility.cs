using System;
using System.Collections.Generic;
using System.IO;
using LumiWorld.Acs.Islands;
using LumiWorld.Acs.VFX;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// End-to-end Phase 5A Core Builder & Verifier for Island 4 (Frostveil / "frost"):
    ///   1. 3-Tier Hex Terrain Materials & Prefabs (IS4_Frost_Low/Med/High) + 4 Biome Surface Materials + Driftfloe Basin/Water Materials
    ///   2. Normalized Environment Prop Materials (URP Lit + StylizedCrystalOptical + Aurora4B 0-credit variants) & Prefabs
    ///   3. 4 BiomeLayoutProfiles (Crystalglade 1B, Frostspire 2B, Driftfloe 3A-V2 Type A, Aurorafield 4B Option A)
    ///   4. 4 Nature CardData + ThermalWarmth CardData + 4 NatureHabitatDefinitions + IslandCatalog ("frost")
    ///   5. 8 Rigged/Animated Frostveil Creatures (glTFast Legacy import, Dual Prefabs, Cresselune Optical MoonRelic,
    ///      Auroradon AuroraCurtain_Anchor VFX, EcologicalTemperament.Neutral, AnimalSpeciesData, CardData,
    ///      SpeciesMappingRegistry, CardCatalog x2, ShopCatalog)
    ///   6. Delegates Economy (15 Raw Resources, 15 Production Defs, 10 Recipes F1-F10, 8 Orders) to Island4EconomySetupUtility
    ///   7. Full UI Emblems (B-12..B-15), Island Glyph (I-04), Badges, Portraits & Prefab Verification
    /// </summary>
    public static class Island4FrostveilSetupUtility
    {
        private const string IslandId = "frost";
        private const string HexKitRoot = "Assets/Acs/Art/NormalizedEnvironment/00_Hex_Terrain_Kit/04_Island4_Frostveil";
        private const string HexTexturesRoot = "Assets/Acs/Art/NormalizedEnvironment/00_Hex_Terrain_Kit/Textures";
        private const string HexMatsFolder = HexKitRoot + "/Materials";
        private const string HexPrefabsFolder = HexKitRoot + "/Prefabs";
        private const string WaterMasksFolder = HexKitRoot + "/WaterMasks";

        private const string CrystalAuroraRoot = "Assets/Acs/Art/NormalizedEnvironment/06_Island4_Crystalglade_Aurora";
        private const string FrostDriftRoot = "Assets/Acs/Art/NormalizedEnvironment/07_Island4_Frostspire_Driftfloe";
        private const string AzureCrystalsRoot = "Assets/Acs/Art/NormalizedEnvironment/08_Island4_Azure_Crystals";

        private const string BiomeLayoutsFolder = "Assets/Project/Resources/BiomeLayouts";
        private const string HabitatsFolder = "Assets/Acs/Data/Definitions/Habitats";
        private const string RootCardsFolder = "Assets/Data/Cards";
        private const string CreatureCardsFolder = "Assets/Data/Cards/Creature";
        private const string SpeciesFolder = "Assets/Data/Species";
        private const string GlbFolder = "Assets/Zoo_model3d/animation/Island4";
        private const string ZooPrefabFolder = "Assets/Zoo_model3d/model_anm";
        private const string ResourcesPrefabFolder = "Assets/Project/Resources/CreatureModels";
        private const string CreatureCardArtFolder = "Assets/Acs/UI Cards/UI Cards/Island4";
        private const string EnvCardArtFolder = "Assets/Acs/UI Cards/Environment";
        private const string AvatarsFolder = "Assets/Project/Resources/CreatureAvatars";

        private const string IslandCatalogPath = "Assets/Acs/Data/Islands/IslandCatalog.asset";
        private const string TileCatalogPath = "Assets/Data/Save/TileCatalog.asset";
        private const string RegistryPath = "Assets/Acs/Data/Definitions/SpeciesMappingRegistry.asset";
        private const string SaveCatalogPath = "Assets/Data/Save/CardCatalog.asset";
        private const string ResourcesCatalogPath = "Assets/Project/Resources/CardCatalog.asset";
        private const string ShopCatalogPath = "Assets/Data/Resources/Shop/ShopCatalog.asset";

        private const string ReferenceOasisBasinMat = "Assets/Acs/Art/Ground/Materials/M_Oasis_Basin.mat";
        private const string ReferenceLagoonWaterMat = "Assets/Acs/Art/Ground/Materials/WetIsland/M_WetWater_Lilywater_1Hex.mat";
        private const string RaiseCardPath = "Assets/Data/Cards/Raise.asset";
        private const string LowerCardPath = "Assets/Data/Cards/Lower.asset";

        private sealed class CreatureSpec
        {
            public readonly int Index;
            public readonly string Key;
            public readonly string Name;
            public readonly string Description;
            public readonly BiomeAffinity PrimaryAffinity;
            public readonly BiomeAffinity SecondaryAffinity;
            public readonly CardRarity Rarity;
            public readonly int ShopPrice;
            public readonly int GemPrice;
            public readonly int PlacementFee;
            public readonly int BaseScore;
            public readonly AnimalLocomotionType Locomotion;
            public readonly bool IsAquatic;
            public readonly float FlightAltitude;
            public readonly float LandChance;
            public readonly float PrefabScale;
            public readonly float WalkSpeed;
            public readonly float RunSpeed;
            public readonly float SwimSpeed;
            public readonly float FlySpeed;
            public readonly float PersonalRadius;
            public readonly BiomeType FarmBiome;
            public readonly int ExpectedClips;
            public readonly string MoveAnimName;
            public readonly string IdleAnimName;
            public readonly bool HasAuroraCurtainVfx;
            public readonly bool HasOpticalMoonRelic;

            public string CardId => "creature_" + Key;

            public CreatureSpec(
                int index,
                string key,
                string name,
                string description,
                BiomeAffinity primaryAffinity,
                BiomeAffinity secondaryAffinity,
                CardRarity rarity,
                int shopPrice,
                int gemPrice,
                int placementFee,
                int baseScore,
                AnimalLocomotionType locomotion,
                bool isAquatic,
                float flightAltitude,
                float landChance,
                float prefabScale,
                float walkSpeed,
                float runSpeed,
                float swimSpeed,
                float flySpeed,
                float personalRadius,
                BiomeType farmBiome,
                int expectedClips,
                string moveAnimName,
                string idleAnimName,
                bool hasAuroraCurtainVfx = false,
                bool hasOpticalMoonRelic = false)
            {
                Index = index;
                Key = key;
                Name = name;
                Description = description;
                PrimaryAffinity = primaryAffinity;
                SecondaryAffinity = secondaryAffinity;
                Rarity = rarity;
                ShopPrice = shopPrice;
                GemPrice = gemPrice;
                PlacementFee = placementFee;
                BaseScore = baseScore;
                Locomotion = locomotion;
                IsAquatic = isAquatic;
                FlightAltitude = flightAltitude;
                LandChance = landChance;
                PrefabScale = prefabScale;
                WalkSpeed = walkSpeed;
                RunSpeed = runSpeed;
                SwimSpeed = swimSpeed;
                FlySpeed = flySpeed;
                PersonalRadius = personalRadius;
                FarmBiome = farmBiome;
                ExpectedClips = expectedClips;
                MoveAnimName = moveAnimName;
                IdleAnimName = idleAnimName;
                HasAuroraCurtainVfx = hasAuroraCurtainVfx;
                HasOpticalMoonRelic = hasOpticalMoonRelic;
            }
        }

        private static readonly CreatureSpec[] CreatureSpecs =
        {
            new CreatureSpec(
                1, "rimechime", "Rimechime",
                "Cú tuyết bốn cánh pha lê mang sắc lam-oải hương, lướt nhẹ giữa tán rừng tinh thể mà không bao giờ hạ cánh.",
                BiomeAffinity.Crystalglade, BiomeAffinity.Frostspire,
                CardRarity.Common, 110, 0, 20, 3,
                AnimalLocomotionType.Flying, false, 0.95f, 0f, 0.62f,
                0.45f, 0.90f, 0.55f, 0.92f, 0.34f, BiomeType.Forest,
                2, "Flap", "Glide"),
            new CreatureSpec(
                2, "glacistalk", "Glacistalk",
                "Raptor-drake băng thanh thoát phủ vảy tinh thể lam trong suốt và cặp sừng băng nhọn lao đi đầy nhanh nhẹn.",
                BiomeAffinity.Crystalglade, BiomeAffinity.Driftfloe,
                CardRarity.Common, 115, 0, 22, 3,
                AnimalLocomotionType.Ground, false, 0.50f, 0f, 0.62f,
                0.62f, 1.30f, 0.60f, 0.85f, 0.36f, BiomeType.Forest,
                4, "Walk", "Idle"),
            new CreatureSpec(
                3, "narvelis", "Narvelis",
                "Hải sói kỳ lân mang thanh sừng kiếm pha lê băng vát cạnh, linh hoạt trườn băng lẫn lặn sâu dưới hồ ngọc.",
                BiomeAffinity.Driftfloe, BiomeAffinity.Frostspire,
                CardRarity.Common, 115, 0, 22, 3,
                AnimalLocomotionType.Amphibian, true, 0.50f, 0f, 0.64f,
                0.48f, 0.96f, 0.72f, 0.85f, 0.36f, BiomeType.Water,
                5, "Walk", "Idle"),
            new CreatureSpec(
                4, "laprism", "Laprism",
                "Thủy thú cổ dài quý phái nâng đóa hoa sen pha lê băng rực rỡ trên lưng, thong thả lướt trên làn nước lạnh và băng tinh thể.",
                BiomeAffinity.Driftfloe, BiomeAffinity.Crystalglade,
                CardRarity.Common, 120, 0, 24, 3,
                AnimalLocomotionType.Amphibian, true, 0.50f, 0f, 0.64f,
                0.42f, 0.80f, 0.62f, 0.85f, 0.42f, BiomeType.Water,
                3, "Swim_Horizontal", "Idle"),
            new CreatureSpec(
                5, "yukiveil", "Yukiveil",
                "Chồn tuyết thần thoại bộ lông bông mềm và chiếc đuôi hoa tuyết pha lê, ưa thích cuộn tròn bay lượn trên không.",
                BiomeAffinity.Frostspire, BiomeAffinity.Crystalglade,
                CardRarity.Common, 115, 0, 22, 3,
                AnimalLocomotionType.Flying, false, 0.78f, 0.14f, 0.62f,
                0.52f, 1.05f, 0.55f, 0.86f, 0.32f, BiomeType.Mountain,
                5, "Flap", "Glide"),
            new CreatureSpec(
                6, "smilofrost", "Smilofrost",
                "Hổ răng kiếm núi băng khoác giáp đá phiến tối, cặp nanh pha lê sắc bén và chiếc đuôi gai băng oai vệ.",
                BiomeAffinity.Frostspire, BiomeAffinity.Driftfloe,
                CardRarity.Common, 120, 0, 24, 3,
                AnimalLocomotionType.Ground, false, 0.50f, 0f, 0.64f,
                0.58f, 1.25f, 0.60f, 0.85f, 0.40f, BiomeType.Mountain,
                4, "Walk", "Idle"),
            new CreatureSpec(
                7, "auroradon", "Auroradon",
                "Sinh vật cổ dài Epic của Thánh Địa Cực Quang với cặp vây lăng kính đối xứng tỏa rèm ánh sáng Bắc Cực Quang thực.",
                BiomeAffinity.Aurorafield, BiomeAffinity.None,
                CardRarity.Epic, 0, 60, 35, 6,
                AnimalLocomotionType.Ground, false, 0.50f, 0f, 0.66f,
                0.40f, 0.82f, 0.55f, 0.85f, 0.46f, BiomeType.FlowerValley,
                4, "Walk", "Idle",
                hasAuroraCurtainVfx: true),
            new CreatureSpec(
                8, "cresselune", "Cresselune",
                "Nguyệt Linh Epic thanh thoát với đôi cánh lụa cực quang, bay vòng cung uyển chuyển quanh Vầng Trăng Khuyết pha lê.",
                BiomeAffinity.Aurorafield, BiomeAffinity.None,
                CardRarity.Epic, 0, 60, 35, 6,
                AnimalLocomotionType.Flying, false, 0.92f, 0f, 0.64f,
                0.48f, 0.92f, 0.55f, 0.90f, 0.38f, BiomeType.FlowerValley,
                2, "Flap", "Glide",
                hasOpticalMoonRelic: true)
        };

        [MenuItem("Tools/LumiWorld/Island 4/Rebuild & Verify All Frostveil Core (Phase 5A)")]
        public static void RebuildAll()
        {
            var failures = new List<string>();
            EnsureFolder(HexMatsFolder);
            EnsureFolder(HexPrefabsFolder);
            EnsureFolder(BiomeLayoutsFolder);
            EnsureFolder(HabitatsFolder);
            EnsureFolder(RootCardsFolder);
            EnsureFolder(CreatureCardsFolder);
            EnsureFolder(SpeciesFolder);
            EnsureFolder(ZooPrefabFolder);
            EnsureFolder(ResourcesPrefabFolder);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 0. Ensure ALL Island 4 FBX models (Hex Kit + 06/07/08 Props) bake Blender Z-up -> Unity Y-up cleanly!
            EnsureAllIsland4FbxAxisBaked();

            // 1. Bare 3-Tier Hex Terrain Prefabs + Biome Surface Mats + Driftfloe Lagoon Mats
            GameObject[] bareHexPrefabs = BuildBareHexTerrainPrefabs(failures);
            var biomeHexPrefabs = new List<GameObject>();
            var biomeHexMats = BuildBiomeSurfaceMaterials(biomeHexPrefabs, failures);
            BuildDriftfloeLagoonMaterials(out Material driftBasinMat, out Material driftWaterMat, failures);
            UpsertTileCatalog(bareHexPrefabs, biomeHexPrefabs, failures);

            // 2. Normalized Environment Prop Prefabs
            var envPrefabs = BuildEnvironmentPropPrefabs(failures);

            // 3. 4 BiomeLayoutProfiles
            var layoutProfiles = BuildBiomeLayoutProfiles(bareHexPrefabs, biomeHexMats, driftBasinMat, driftWaterMat, envPrefabs, failures);

            // 4. 4 Nature Cards + ThermalWarmth Card + 4 NatureHabitatDefinitions + IslandCatalog
            var natureCards = BuildNatureAndToolCards(failures, out CardData thermalWarmthCard);
            var frostHabitats = BuildNatureHabitatDefinitions(natureCards, layoutProfiles, failures);
            UpsertIslandCatalog(bareHexPrefabs, natureCards, thermalWarmthCard, failures);

            // 5. 8 Frostveil Creatures (GLB -> Dual Prefabs -> Species -> Cards -> Registry -> Catalogs)
            var speciesByKey = new Dictionary<string, AnimalSpeciesData>(StringComparer.OrdinalIgnoreCase);
            var creatureCardsByKey = new Dictionary<string, CardData>(StringComparer.OrdinalIgnoreCase);
            foreach (CreatureSpec spec in CreatureSpecs)
            {
                try
                {
                    ProcessCreature(spec, speciesByKey, creatureCardsByKey, failures);
                }
                catch (Exception ex)
                {
                    string msg = $"[Island4Setup] Failed creature '{spec.Name}': {ex}";
                    Debug.LogError(msg);
                    failures.Add(msg);
                }
            }

            UpdateSpeciesMappingRegistry(speciesByKey, creatureCardsByKey, failures);

            // Collect all Island 4 cards (4 Natures + ThermalWarmth + 8 Creatures) for CardCatalog & ShopCatalog
            var allIsland4Cards = new List<CardData>();
            foreach (var kv in natureCards) if (kv.Value != null) allIsland4Cards.Add(kv.Value);
            if (thermalWarmthCard != null) allIsland4Cards.Add(thermalWarmthCard);
            foreach (var spec in CreatureSpecs)
            {
                if (creatureCardsByKey.TryGetValue(spec.Key, out CardData c) && c != null)
                    allIsland4Cards.Add(c);
            }

            UpsertCardCatalog(SaveCatalogPath, allIsland4Cards, failures);
            UpsertCardCatalog(ResourcesCatalogPath, allIsland4Cards, failures);
            UpsertShopCatalog(ShopCatalogPath, allIsland4Cards, failures);

            // 6. Economy (15 Raw Resources, 15 Production Defs, ResourceProductionCatalog, 10 Recipes, 8 Orders)
            Island4EconomySetupUtility.RebuildEconomy(frostHabitats, failures);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 7. Full Verification
            EnsureAndVerifyIsland4UIAssetsInternal(failures);
            RunCoreVerification(failures);

            if (failures.Count > 0)
            {
                string summary = string.Join("\n", failures);
                Debug.LogError($"[Island4Setup] VERIFICATION FAILED ({failures.Count} issues):\n{summary}");
                throw new InvalidOperationException($"Island4FrostveilSetupUtility failed with {failures.Count} issue(s).");
            }

            Debug.Log("[Island4Setup] PHASE 5A COMPLETE & VERIFIED 100%! 3 Hex Tiers, 4 Biomes, 8 Creatures (with Auroradon VFX + Cresselune Optical MoonRelic), 15 Raw Resources, 10 Recipes, 8 Orders, UI Emblems & Island Catalog all wired cleanly!");
        }

        public static void RebuildAllFromBatch()
        {
            RebuildAll();
        }

        [MenuItem("LumiWorld/Island 4/Ensure & Verify UI Emblems + Badges")]
        public static void EnsureAndVerifyIsland4UIAssets()
        {
            var failures = new List<string>();
            EnsureAndVerifyIsland4UIAssetsInternal(failures);
            if (failures.Count > 0)
                throw new InvalidOperationException($"[Island4UI] Verification failed ({failures.Count}):\n" + string.Join("\n", failures));
            Debug.Log("[Island4UI] VERIFIED ALL ISLAND 4 UI EMBLEMS (B-12..B-15), GLYPH (I-04), BADGES & CREATURE PORTRAITS CLEANLY!");
        }

        // =========================================================================
        // 0. FBX AXIS CONVERSION (BLENDER Z-UP -> UNITY Y-UP) & TILE CATALOG
        // =========================================================================

        private static void EnsureAllIsland4FbxAxisBaked()
        {
            string[] folders = { HexKitRoot, CrystalAuroraRoot, FrostDriftRoot, AzureCrystalsRoot };
            string[] guids = AssetDatabase.FindAssets("t:Model", folders);
            int reimported = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (AssetImporter.GetAtPath(path) is ModelImporter mi)
                {
                    bool dirty = false;
                    if (!mi.bakeAxisConversion) { mi.bakeAxisConversion = true; dirty = true; }
                    if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
                    if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                    if (dirty)
                    {
                        mi.SaveAndReimport();
                        reimported++;
                    }
                }
            }

            if (reimported > 0)
            {
                Debug.Log($"[Island4Setup] Baked Unity Y-up axis conversion on {reimported} Island 4 FBX models.");
            }
        }

        private static void UpsertTileCatalog(GameObject[] bareHexPrefabs, List<GameObject> biomeHexPrefabs, List<string> failures)
        {
            TileCatalog tileCatalog = AssetDatabase.LoadAssetAtPath<TileCatalog>(TileCatalogPath);
            if (tileCatalog == null)
            {
                failures.Add($"[Island4Setup] Missing TileCatalog at '{TileCatalogPath}'.");
                return;
            }

            var so = new SerializedObject(tileCatalog);
            SerializedProperty entriesProp = so.FindProperty("entries");
            if (entriesProp == null || !entriesProp.isArray)
            {
                failures.Add($"[Island4Setup] TileCatalog missing 'entries' array at '{TileCatalogPath}'.");
                return;
            }

            var allTilePrefabs = new List<GameObject>();
            if (bareHexPrefabs != null) allTilePrefabs.AddRange(bareHexPrefabs);
            if (biomeHexPrefabs != null) allTilePrefabs.AddRange(biomeHexPrefabs);

            var existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entriesProp.arraySize; i++)
            {
                SerializedProperty el = entriesProp.GetArrayElementAtIndex(i);
                string k = el.FindPropertyRelative("key")?.stringValue;
                if (!string.IsNullOrEmpty(k)) existingKeys.Add(k);
            }

            int added = 0;
            foreach (GameObject prefab in allTilePrefabs)
            {
                if (prefab == null) continue;
                string path = AssetDatabase.GetAssetPath(prefab);
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid)) continue;
                if (existingKeys.Contains(guid)) continue;

                int idx = entriesProp.arraySize;
                entriesProp.InsertArrayElementAtIndex(idx);
                SerializedProperty el = entriesProp.GetArrayElementAtIndex(idx);
                el.FindPropertyRelative("key").stringValue = guid;
                el.FindPropertyRelative("prefab").objectReferenceValue = prefab;
                existingKeys.Add(guid);
                added++;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tileCatalog);
            Debug.Log($"[Island4Setup] TileCatalog verified ({entriesProp.arraySize} total tile entries, +{added} Frostveil tiles added).");
        }

        // =========================================================================
        // 1. HEX TERRAIN & BIOME MATERIALS
        // =========================================================================

        private static GameObject[] BuildBareHexTerrainPrefabs(List<string> failures)
        {
            string[] names = { "IS4_Frost_Low", "IS4_Frost_Med", "IS4_Frost_High" };
            float[] expectedHeights = { 1.00f, 1.80f, 2.60f };
            float[] smoothnessValues = { 0.42f, 0.22f, 0.18f };
            var prefabs = new GameObject[3];

            for (int i = 0; i < 3; i++)
            {
                string baseName = names[i];
                string fbxPath = $"{HexKitRoot}/{baseName}.fbx";
                string albedoPath = $"{HexTexturesRoot}/{baseName}_Albedo.png";
                string normalPath = $"{HexTexturesRoot}/{baseName}_Normal.png";
                string matPath = $"{HexMatsFolder}/Mat_{baseName}.mat";
                string prefabPath = $"{HexPrefabsFolder}/{baseName}.prefab";

                Material mat = CreateOrUpdateUrpLitMaterial(matPath, albedoPath, normalPath, smoothnessValues[i], 1.0f, failures);
                prefabs[i] = BuildHexTilePrefab(fbxPath, prefabPath, baseName, mat, expectedHeights[i], failures);
            }

            return prefabs;
        }

        private static Dictionary<BiomeAffinity, Material> BuildBiomeSurfaceMaterials(List<GameObject> outBiomeHexPrefabs, List<string> failures)
        {
            var result = new Dictionary<BiomeAffinity, Material>();
            var specs = new (BiomeAffinity affinity, string prefix, float smoothness, float expectedHeight)[]
            {
                (BiomeAffinity.Crystalglade, "IS4_Crystalglade_Hex", 0.28f, 1.80f),
                (BiomeAffinity.Frostspire,   "IS4_Frostspire_Hex",   0.20f, 2.60f),
                (BiomeAffinity.Driftfloe,    "IS4_Driftfloe_Hex",    0.44f, 1.00f),
                (BiomeAffinity.Aurorafield,  "IS4_Aurorafield_Hex",  0.34f, 1.80f)
            };

            foreach (var s in specs)
            {
                string albedoPath = $"{HexTexturesRoot}/{s.prefix}_Albedo.png";
                string normalPath = $"{HexTexturesRoot}/{s.prefix}_Normal.png";
                string matPath = $"{HexMatsFolder}/Mat_{s.prefix}.mat";
                Material mat = CreateOrUpdateUrpLitMaterial(matPath, albedoPath, normalPath, s.smoothness, 0.9f, failures);
                result[s.affinity] = mat;

                string fbxPath = $"{HexKitRoot}/{s.prefix}.fbx";
                if (File.Exists(CardArtCompositorUtility.AssetPathToFullPath(fbxPath)))
                {
                    GameObject hexPrefab = BuildHexTilePrefab(fbxPath, $"{HexPrefabsFolder}/{s.prefix}.prefab", s.prefix, mat, s.expectedHeight, failures);
                    if (hexPrefab != null) outBiomeHexPrefabs.Add(hexPrefab);
                }
            }
            return result;
        }

        private static void BuildDriftfloeLagoonMaterials(out Material basinMat, out Material waterMat, List<string> failures)
        {
            string basinPath = $"{HexMatsFolder}/M_Driftfloe_Basin.mat";
            string waterPath = $"{HexMatsFolder}/M_Driftfloe_Water.mat";

            basinMat = AssetDatabase.LoadAssetAtPath<Material>(basinPath);
            if (basinMat == null)
            {
                Material oasisBasin = AssetDatabase.LoadAssetAtPath<Material>(ReferenceOasisBasinMat);
                Shader groundShader = Shader.Find("LumiWorld/HexClusterGround") ?? (oasisBasin != null ? oasisBasin.shader : Shader.Find("Universal Render Pipeline/Lit"));
                basinMat = oasisBasin != null ? new Material(oasisBasin) : new Material(groundShader);
                basinMat.name = "M_Driftfloe_Basin";
                AssetDatabase.CreateAsset(basinMat, basinPath);
            }

            Texture2D topTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{HexTexturesRoot}/T_IS4_Driftfloe_Top.png");
            Texture2D maskTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{WaterMasksFolder}/T_WaterMask_Driftfloe_6Hex.png");
            if (topTex != null && basinMat.HasProperty("_TopTex")) basinMat.SetTexture("_TopTex", topTex);
            if (maskTex != null && basinMat.HasProperty("_WaterMask")) basinMat.SetTexture("_WaterMask", maskTex);
            if (basinMat.HasProperty("_TopTint")) basinMat.SetColor("_TopTint", new Color(0.95f, 0.99f, 1f, 1f));
            if (basinMat.HasProperty("_ShoreColor")) basinMat.SetColor("_ShoreColor", new Color(0.84f, 0.95f, 0.99f, 1f));
            if (basinMat.HasProperty("_BedColor")) basinMat.SetColor("_BedColor", new Color(0.55f, 0.87f, 0.95f, 1f));
            if (basinMat.HasProperty("_BedMidColor")) basinMat.SetColor("_BedMidColor", new Color(0.18f, 0.53f, 0.67f, 1f));
            if (basinMat.HasProperty("_BedDeepColor")) basinMat.SetColor("_BedDeepColor", new Color(0.07f, 0.26f, 0.37f, 1f));
            if (basinMat.HasProperty("_SideColor")) basinMat.SetColor("_SideColor", new Color(0.45f, 0.76f, 0.90f, 1f));
            if (basinMat.HasProperty("_SideBottomColor")) basinMat.SetColor("_SideBottomColor", new Color(0.10f, 0.31f, 0.45f, 1f));
            EditorUtility.SetDirty(basinMat);

            waterMat = AssetDatabase.LoadAssetAtPath<Material>(waterPath);
            if (waterMat == null)
            {
                Material refWater = AssetDatabase.LoadAssetAtPath<Material>(ReferenceLagoonWaterMat);
                if (refWater != null)
                {
                    waterMat = new Material(refWater);
                }
                else
                {
                    Shader waterShader = Shader.Find("LumiWorld/HexClusterWater") ?? Shader.Find("Universal Render Pipeline/Lit");
                    waterMat = new Material(waterShader);
                }
                waterMat.name = "M_Driftfloe_Water";
                AssetDatabase.CreateAsset(waterMat, waterPath);
            }
            if (waterMat.HasProperty("_ShallowColor")) waterMat.SetColor("_ShallowColor", new Color(0.38f, 0.82f, 0.94f, 0.85f));
            if (waterMat.HasProperty("_DeepColor")) waterMat.SetColor("_DeepColor", new Color(0.08f, 0.30f, 0.44f, 0.94f));
            EditorUtility.SetDirty(waterMat);

            // Ensure Driftfloe WaterMasks are readable non-sRGB textures if required by BiomeLayoutGenerator
            foreach (string m in new[] { "T_WaterMask_Driftfloe_3Hex.png", "T_WaterMask_Driftfloe_6Hex.png", "T_WaterMask_Driftfloe_10Hex.png" })
            {
                string p = $"{WaterMasksFolder}/{m}";
                if (AssetImporter.GetAtPath(p) is TextureImporter ti)
                {
                    bool dirty = false;
                    if (!ti.isReadable) { ti.isReadable = true; dirty = true; }
                    if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                    if (dirty) ti.SaveAndReimport();
                }
                else
                {
                    failures.Add($"[Island4Setup] Missing Driftfloe water mask at '{p}'.");
                }
            }
        }

        private static GameObject BuildHexTilePrefab(string fbxPath, string prefabPath, string objName, Material mat, float expectedHeight, List<string> failures)
        {
            Mesh mesh = LoadPrimaryMeshFromFbx(fbxPath);
            if (mesh == null)
            {
                failures.Add($"[Island4Setup] Missing Mesh inside '{fbxPath}'.");
                return null;
            }

            Vector3 sz = mesh.bounds.size;
            float minY = mesh.bounds.min.y;
            Debug.Log($"[Island4Setup] Hex '{objName}' mesh bounds = ({sz.x:F2}, {sz.y:F2}, {sz.z:F2}), minY={minY:F3}");
            if (Mathf.Abs(sz.x - 2.00f) > 0.08f ||
                Mathf.Abs(sz.y - expectedHeight) > 0.12f ||
                Mathf.Abs(sz.z - 2.3094f) > 0.08f ||
                Mathf.Abs(minY) > 0.05f)
            {
                failures.Add($"[Island4Setup] Hex '{objName}' looks mis-oriented or wrong scale: bounds=({sz.x:F2},{sz.y:F2},{sz.z:F2}), minY={minY:F3}, expected (2.00 x {expectedHeight:F2} x 2.31, minY~0).");
            }

            GameObject temp = new GameObject(objName);
            try
            {
                temp.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = temp.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                MeshCollider mc = temp.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
                if (saved == null) failures.Add($"[Island4Setup] Failed to save hex prefab '{prefabPath}'.");
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        // =========================================================================
        // 2. ENVIRONMENT PROP MATERIALS & PREFABS (06 / 07 / 08)
        // =========================================================================

        private static Dictionary<string, GameObject> BuildEnvironmentPropPrefabs(List<string> failures)
        {
            var prefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

            string mat06 = CrystalAuroraRoot + "/Materials";
            string pref06 = CrystalAuroraRoot + "/Prefabs";
            string tex06 = CrystalAuroraRoot + "/Textures";
            EnsureFolder(mat06); EnsureFolder(pref06);

            string mat07 = FrostDriftRoot + "/Materials";
            string pref07 = FrostDriftRoot + "/Prefabs";
            string tex07 = FrostDriftRoot + "/Textures";
            EnsureFolder(mat07); EnsureFolder(pref07);

            string mat08 = AzureCrystalsRoot + "/Materials";
            string pref08 = AzureCrystalsRoot + "/Prefabs";
            string tex08 = AzureCrystalsRoot + "/Textures";
            EnsureFolder(mat08); EnsureFolder(pref08);

            // Shared Crystal / PBR Materials
            Material matCgHero = CreateOrUpdateCrystalMaterial($"{mat06}/Mat_CG01_HeroCrystalTree.mat",
                $"{tex06}/CG-01_Hero_Crystal_Tree_Albedo.png", $"{tex06}/CG-01_Hero_Crystal_Tree_Normal.png",
                $"{tex06}/CG-01_Hero_Crystal_Tree_MetallicSmoothness.png", $"{tex06}/CG-01_Hero_Crystal_Tree_CrystalMask.png",
                $"{tex06}/CG-01_Hero_Crystal_Tree_Emission.png",
                new Color(0.75f, 0.96f, 1.25f), new Color(0.95f, 0.85f, 1.40f), 0.35f, 1.25f, failures);

            Material matSheetA = CreateOrUpdateCrystalMaterial($"{mat06}/Mat_SheetA_Crystalglade_Flora.mat",
                $"{tex06}/SheetA_Crystalglade_Flora_Albedo.png", $"{tex06}/SheetA_Crystalglade_Flora_Normal.png",
                $"{tex06}/SheetA_Crystalglade_Flora_MetallicSmoothness.png", $"{tex06}/SheetA_Crystalglade_Flora_CrystalMask.png",
                $"{tex06}/SheetA_Crystalglade_Flora_Emission.png",
                new Color(0.72f, 0.94f, 1.22f), new Color(0.95f, 0.88f, 1.38f), 0.35f, 1.20f, failures);

            Material matSheetAAurora = CreateOrUpdateCrystalMaterial($"{mat06}/Mat_SheetA_Aurora4B_Flora.mat",
                $"{tex06}/SheetA_Crystalglade_Flora_Aurora4B_Albedo.png", $"{tex06}/SheetA_Crystalglade_Flora_Normal.png",
                $"{tex06}/SheetA_Crystalglade_Flora_MetallicSmoothness.png", $"{tex06}/SheetA_Crystalglade_Flora_CrystalMask.png",
                $"{tex06}/SheetA_Crystalglade_Flora_Emission.png",
                new Color(1.05f, 0.92f, 1.22f), new Color(1.18f, 0.86f, 1.42f), 0.55f, 1.45f, failures);

            Material matSheetC = CreateOrUpdateCrystalMaterial($"{mat06}/Mat_SheetC_Driftfloe_Aurora.mat",
                $"{tex06}/SheetC_Driftfloe_Aurora_Albedo.png", $"{tex06}/SheetC_Driftfloe_Aurora_Normal.png",
                $"{tex06}/SheetC_Driftfloe_Aurora_MetallicSmoothness.png", $"{tex06}/SheetC_Driftfloe_Aurora_CrystalMask.png",
                $"{tex06}/SheetC_Driftfloe_Aurora_Emission.png",
                new Color(0.82f, 1.00f, 1.25f), new Color(1.05f, 0.92f, 1.45f), 0.48f, 1.35f, failures);

            Material matSheetE = CreateOrUpdateUrpLitMaterial($"{mat06}/Mat_SheetE_AuroraRocks.mat",
                $"{tex06}/SheetE_AuroraRocks_Albedo.png", $"{tex06}/SheetE_AuroraRocks_Normal.png", 0.28f, 0.9f, failures);
            Material matAf04A = CreateOrUpdateUrpLitMaterial($"{mat06}/Mat_AF04A_Berm.mat",
                $"{tex06}/AF-04A_Aurora_Terrace_Berm_Straight_Albedo.png", $"{tex06}/AF-04A_Aurora_Terrace_Berm_Straight_Normal.png", 0.26f, 0.85f, failures);
            Material matAf04B = CreateOrUpdateUrpLitMaterial($"{mat06}/Mat_AF04B_Berm.mat",
                $"{tex06}/AF-04B_Aurora_Terrace_Berm_Corner_Albedo.png", $"{tex06}/AF-04B_Aurora_Terrace_Berm_Corner_Normal.png", 0.26f, 0.85f, failures);
            Material matAf05 = CreateOrUpdateUrpLitMaterial($"{mat06}/Mat_AF05_IceFern.mat",
                $"{tex06}/AF-05_Aurora_Ice_Fern_Tuft_Albedo.png", $"{tex06}/AF-05_Aurora_Ice_Fern_Tuft_Normal.png", 0.35f, 0.8f, failures);

            Material matFs01Crystal = CreateOrUpdateCrystalMaterial($"{mat07}/Mat_FS01_IceCave_Crystal.mat",
                $"{tex07}/FS-01_Main_IceCave_Peak_Albedo.png", $"{tex07}/FS-01_Main_IceCave_Peak_Normal.png",
                $"{tex07}/FS-01_Main_IceCave_Peak_MetallicSmoothness.png", $"{tex07}/FS-01_Main_IceCave_Peak_CrystalMask.png",
                $"{tex07}/FS-01_Main_IceCave_Peak_Emission.png",
                new Color(0.68f, 0.95f, 1.22f), new Color(0.85f, 1.05f, 1.35f), 0.25f, 1.25f, failures);
            Material matFs01Rock = CreateOrUpdateUrpLitMaterial($"{mat07}/Mat_FS01_IceCave_RockSnow.mat",
                $"{tex07}/FS-01_Main_IceCave_Peak_Albedo.png", $"{tex07}/FS-01_Main_IceCave_Peak_Normal.png", 0.18f, 1.0f, failures);

            Material matSheetBCrystal = CreateOrUpdateCrystalMaterial($"{mat07}/Mat_SheetB_Frostspire_Crystal.mat",
                $"{tex07}/SheetB_Frostspire_Glacial_Albedo.png", $"{tex07}/SheetB_Frostspire_Glacial_Normal.png",
                $"{tex07}/SheetB_Frostspire_Glacial_MetallicSmoothness.png", $"{tex07}/SheetB_Frostspire_Glacial_CrystalMask.png",
                $"{tex07}/SheetB_Frostspire_Glacial_Emission.png",
                new Color(0.66f, 0.94f, 1.22f), new Color(0.82f, 1.04f, 1.35f), 0.25f, 1.25f, failures);
            Material matSheetBRock = CreateOrUpdateUrpLitMaterial($"{mat07}/Mat_SheetB_Frostspire_RockSnow.mat",
                $"{tex07}/SheetB_Frostspire_Glacial_Albedo.png", $"{tex07}/SheetB_Frostspire_Glacial_Normal.png", 0.18f, 1.0f, failures);

            Material matDf03 = CreateOrUpdateCrystalMaterial($"{mat07}/Mat_DF03_GlacialShard.mat",
                $"{tex07}/DF-03_Glacial_Swept_Shard_Albedo.png", $"{tex07}/DF-03_Glacial_Swept_Shard_Normal.png",
                $"{tex07}/DF-03_Glacial_Swept_Shard_MetallicSmoothness.png", $"{tex07}/DF-03_Glacial_Swept_Shard_CrystalMask.png",
                $"{tex07}/DF-03_Glacial_Swept_Shard_Emission.png",
                new Color(0.70f, 0.96f, 1.25f), new Color(0.88f, 1.12f, 1.40f), 0.28f, 1.35f, failures);
            Material matDf04 = CreateOrUpdateUrpLitMaterial($"{mat07}/Mat_DF04_FloatingFloe.mat",
                $"{tex07}/DF-04_Floating_Ice_Floe_Albedo.png", $"{tex07}/DF-04_Floating_Ice_Floe_Normal.png", 0.42f, 0.85f, failures);
            Material matFrObs02 = CreateOrUpdateCrystalMaterial($"{mat07}/Mat_FROBS02_GlacialSpire.mat",
                $"{tex07}/FR-OBS-02_Glacial_Spire_Cluster_Albedo.png", $"{tex07}/FR-OBS-02_Glacial_Spire_Cluster_Normal.png",
                $"{tex07}/FR-OBS-02_Glacial_Spire_Cluster_MetallicSmoothness.png", $"{tex07}/FR-OBS-02_Glacial_Spire_Cluster_CrystalMask.png",
                $"{tex07}/FR-OBS-02_Glacial_Spire_Cluster_Emission.png",
                new Color(0.68f, 0.96f, 1.25f), new Color(0.88f, 1.12f, 1.40f), 0.30f, 1.35f, failures);

            Material matAzIce = CreateOrUpdateCrystalMaterial($"{mat08}/Mat_AZ_IceBlue_Optical.mat",
                $"{tex08}/AZ_AzureCrystalArray_IceBlue_Albedo.png", $"{tex08}/AZ_AzureCrystalArray_IceBlue_Normal.png",
                $"{tex08}/AZ_AzureCrystalArray_IceBlue_MetallicSmoothness.png", $"{tex08}/AZ_AzureCrystalArray_IceBlue_CrystalMask.png",
                $"{tex08}/AZ_AzureCrystalArray_IceBlue_Emission.png",
                new Color(0.68f, 0.96f, 1.25f), new Color(0.86f, 1.14f, 1.42f), 0.32f, 1.15f, failures,
                matCapStrength: 0.42f);

            Material matAzAurora = CreateOrUpdateCrystalMaterial($"{mat08}/Mat_AZ_Aurora4B_Optical.mat",
                $"{tex08}/AZ_AzureCrystalArray_Aurora4B_Albedo.png", $"{tex08}/AZ_AzureCrystalArray_IceBlue_Normal.png",
                $"{tex08}/AZ_AzureCrystalArray_IceBlue_MetallicSmoothness.png", $"{tex08}/AZ_AzureCrystalArray_IceBlue_CrystalMask.png",
                $"{tex08}/AZ_AzureCrystalArray_Aurora4B_Emission.png",
                new Color(1.05f, 0.92f, 1.26f), new Color(1.22f, 0.88f, 1.48f), 0.58f, 1.05f, failures,
                matCapStrength: 0.48f);

            // Build Prefabs — 06 Crystalglade & Aurora
            prefabs["CG-01"] = BuildPropPrefab($"{CrystalAuroraRoot}/CG-01_Hero_Crystal_Tree.fbx", $"{pref06}/CG-01_Hero_Crystal_Tree.prefab", matCgHero, null, failures);
            prefabs["CG-02"] = BuildPropPrefab($"{CrystalAuroraRoot}/CG-02_Leaning_Crystal_Sapling.fbx", $"{pref06}/CG-02_Leaning_Crystal_Sapling.prefab", matSheetA, null, failures);
            prefabs["CG-03"] = BuildPropPrefab($"{CrystalAuroraRoot}/CG-03_Crystal_Lotus_Flower.fbx", $"{pref06}/CG-03_Crystal_Lotus_Flower.prefab", matSheetA, null, failures);
            prefabs["CG-04"] = BuildPropPrefab($"{CrystalAuroraRoot}/CG-04_Crystal_Blossom_Cluster.fbx", $"{pref06}/CG-04_Crystal_Blossom_Cluster.prefab", matSheetA, null, failures);
            prefabs["CG-03_Aurora"] = BuildPropPrefab($"{CrystalAuroraRoot}/CG-03_Crystal_Lotus_Flower.fbx", $"{pref06}/CG-03_Aurora_Lotus_Flower.prefab", matSheetAAurora, null, failures);
            prefabs["CG-04_Aurora"] = BuildPropPrefab($"{CrystalAuroraRoot}/CG-04_Crystal_Blossom_Cluster.fbx", $"{pref06}/CG-04_Aurora_Blossom_Cluster.prefab", matSheetAAurora, null, failures);

            prefabs["AF-01"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-01_Crescent_Prism_Arch.fbx", $"{pref06}/AF-01_Crescent_Prism_Arch.prefab", matSheetC, null, failures);
            prefabs["AF-02"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-02_Aurora_Glow_Mushrooms.fbx", $"{pref06}/AF-02_Aurora_Glow_Mushrooms.prefab", matSheetC, null, failures);
            prefabs["AF-03"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-03_Aurora_Prism_Monoliths.fbx", $"{pref06}/AF-03_Aurora_Prism_Monoliths.prefab", matSheetC, null, failures);
            prefabs["AF-04A"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-04A_Aurora_Terrace_Berm_Straight.fbx", $"{pref06}/AF-04A_Aurora_Terrace_Berm_Straight.prefab", matAf04A, null, failures);
            prefabs["AF-04B"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-04B_Aurora_Terrace_Berm_Corner.fbx", $"{pref06}/AF-04B_Aurora_Terrace_Berm_Corner.prefab", matAf04B, null, failures);
            prefabs["AF-05"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-05_Aurora_Ice_Fern_Tuft.fbx", $"{pref06}/AF-05_Aurora_Ice_Fern_Tuft.prefab", matAf05, null, failures);
            prefabs["AF-HERO-01"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-HERO-01_Crescent_Sanctuary_Peak.fbx", $"{pref06}/AF-HERO-01_Crescent_Sanctuary_Peak.prefab", matSheetC, matSheetE, failures, attachAuroraBackdropVfx: true, floraTertiaryMat: matSheetAAurora);
            prefabs["AF-HERO-02"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-HERO-02_Aurora_Spire_Terrace.fbx", $"{pref06}/AF-HERO-02_Aurora_Spire_Terrace.prefab", matAzAurora, matSheetE, failures, floraTertiaryMat: matSheetAAurora);
            prefabs["AF-MID-01"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-MID-01_Lotus_Terrace_Ledge.fbx", $"{pref06}/AF-MID-01_Lotus_Terrace_Ledge.prefab", matSheetAAurora, matSheetE, failures, floraTertiaryMat: matSheetAAurora);
            prefabs["AF-ROCK-01"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-ROCK-01_Crescent_Cradle_Cliff.fbx", $"{pref06}/AF-ROCK-01_Crescent_Cradle_Cliff.prefab", matSheetE, null, failures);
            prefabs["AF-ROCK-02"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-ROCK-02_Spire_Terrace_Platform.fbx", $"{pref06}/AF-ROCK-02_Spire_Terrace_Platform.prefab", matSheetE, null, failures);
            prefabs["AF-ROCK-03"] = BuildPropPrefab($"{CrystalAuroraRoot}/AF-ROCK-03_Low_TwinStep_Ledge.fbx", $"{pref06}/AF-ROCK-03_Low_TwinStep_Ledge.prefab", matSheetE, null, failures);

            prefabs["AF-VFX_MirrorPool"] = BuildAuroraMirrorPoolPrefab($"{mat06}/Mat_AF_MirrorPool.mat", $"{tex06}/T_IS4_Aurorafield_MirrorPool_Decal.png", $"{pref06}/AF-VFX_MirrorPool_Decal.prefab");

            // Build Prefabs — 07 Frostspire & Driftfloe
            prefabs["FS-01"] = BuildPropPrefab($"{FrostDriftRoot}/FS-01_Main_IceCave_Peak.fbx", $"{pref07}/FS-01_Main_IceCave_Peak.prefab", matFs01Crystal, matFs01Rock, failures);
            prefabs["FS-02"] = BuildPropPrefab($"{FrostDriftRoot}/FS-02_Minor_IceGrotto.fbx", $"{pref07}/FS-02_Minor_IceGrotto.prefab", matSheetBCrystal, matSheetBRock, failures);
            prefabs["FS-03"] = BuildPropPrefab($"{FrostDriftRoot}/FS-03_Swept_Glacier_Ridge.fbx", $"{pref07}/FS-03_Swept_Glacier_Ridge.prefab", matSheetBCrystal, matSheetBRock, failures);
            prefabs["FS-04"] = BuildPropPrefab($"{FrostDriftRoot}/FS-04_Quartz_On_DarkRock.fbx", $"{pref07}/FS-04_Quartz_On_DarkRock.prefab", matSheetBCrystal, matSheetBRock, failures);
            prefabs["DF-01"] = BuildPropPrefab($"{FrostDriftRoot}/DF-01_Ice_SemiCrown_Peak.fbx", $"{pref07}/DF-01_Ice_SemiCrown_Peak.prefab", matSheetC, null, failures);
            prefabs["DF-02"] = BuildPropPrefab($"{FrostDriftRoot}/DF-02_Ice_Crown_Wing.fbx", $"{pref07}/DF-02_Ice_Crown_Wing.prefab", matSheetC, null, failures);
            prefabs["DF-03"] = BuildPropPrefab($"{FrostDriftRoot}/DF-03_Glacial_Swept_Shard.fbx", $"{pref07}/DF-03_Glacial_Swept_Shard.prefab", matDf03, null, failures);
            prefabs["DF-04"] = BuildPropPrefab($"{FrostDriftRoot}/DF-04_Floating_Ice_Floe.fbx", $"{pref07}/DF-04_Floating_Ice_Floe.prefab", matDf04, null, failures);
            prefabs["FR-OBS-01"] = BuildPropPrefab($"{FrostDriftRoot}/FR-OBS-01_Growing_Ice_Block.fbx", $"{pref07}/FR-OBS-01_Growing_Ice_Block.prefab", matAzIce, null, failures);
            prefabs["FR-OBS-02"] = BuildPropPrefab($"{FrostDriftRoot}/FR-OBS-02_Glacial_Spire_Cluster.fbx", $"{pref07}/FR-OBS-02_Glacial_Spire_Cluster.prefab", matFrObs02, null, failures);

            // Build Prefabs — 08 Azure Crystals (IceBlue + Aurora4B variants)
            string[] azNames =
            {
                "AZ-01_Slanted_Ice_Shard", "AZ-02_Wide_Ice_Fan_Cluster", "AZ-03_Needle_Spire_Trio",
                "AZ-04_Crown_Quartz_Cluster", "AZ-05_Tall_Hex_Pillar_Cluster", "AZ-06_Branching_Frost_Coral",
                "AZ-07_Radiant_Spire_Burst", "AZ-08_Chunky_Ice_Outcrop_A", "AZ-09_Heavy_Quartz_Cluster",
                "AZ-10_Compact_Twin_Crystal", "AZ-11_Stepped_Crystal_Block", "AZ-12_Chunky_Ice_Outcrop_B"
            };
            for (int i = 0; i < azNames.Length; i++)
            {
                string key = $"AZ-{i + 1:00}";
                string fbx = $"{AzureCrystalsRoot}/{azNames[i]}.fbx";
                prefabs[key] = BuildPropPrefab(fbx, $"{pref08}/{azNames[i]}.prefab", matAzIce, null, failures);
                if (i < 7)
                {
                    prefabs[key + "_Aurora"] = BuildPropPrefab(fbx, $"{pref08}/{azNames[i]}_Aurora4B.prefab", matAzAurora, null, failures);
                }
            }

            return prefabs;
        }

        private static GameObject BuildPropPrefab(
            string fbxPath,
            string prefabPath,
            Material crystalOrPrimaryMat,
            Material rockSecondaryMat,
            List<string> failures,
            bool attachAuroraBackdropVfx = false,
            Material floraTertiaryMat = null)
        {
            Mesh mesh = LoadPrimaryMeshFromFbx(fbxPath);
            if (mesh == null)
            {
                failures.Add($"[Island4Setup] Missing Mesh inside prop FBX '{fbxPath}'.");
                return null;
            }

            Vector3 sz = mesh.bounds.size;
            float minY = mesh.bounds.min.y;
            if (sz.y < 0.05f || minY < -0.25f)
            {
                failures.Add($"[Island4Setup] Prop '{Path.GetFileNameWithoutExtension(prefabPath)}' has suspicious Y-up mesh bounds ({sz.x:F2},{sz.y:F2},{sz.z:F2}), minY={minY:F3}.");
            }

            // Read original submesh material slot names from the FBX so 2- and 3-slot composites
            // (e.g. AF-HERO-01 / AF-HERO-02 / FS-01..04) map every atlas slot cleanly.
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            Material[] fbxMaterials = fbx != null
                ? fbx.GetComponentInChildren<Renderer>(true)?.sharedMaterials
                : null;
            int slotCount = Mathf.Max(1, mesh.subMeshCount, fbxMaterials != null ? fbxMaterials.Length : 1);
            Material[] assigned = new Material[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                string slotName = fbxMaterials != null && i < fbxMaterials.Length && fbxMaterials[i] != null
                    ? fbxMaterials[i].name.ToLowerInvariant()
                    : string.Empty;

                bool isFloraSlot = floraTertiaryMat != null &&
                    (slotName.Contains("flora") || slotName.Contains("sheeta") || slotName.Contains("lotus") || slotName.Contains("blossom"));
                bool isRockSlot = rockSecondaryMat != null &&
                    (slotName.Contains("rock") || slotName.Contains("sheete") || slotName.Contains("snow") || slotName.Contains("slate") || slotName.Contains("terrace") || slotName.Contains("cliff") || (slotCount > 1 && i == 0 && !slotName.Contains("crystal") && !slotName.Contains("ice") && !isFloraSlot));

                assigned[i] = isFloraSlot
                    ? floraTertiaryMat
                    : (isRockSlot ? rockSecondaryMat : crystalOrPrimaryMat);
            }

            // Build a standalone prefab (GameObject + MeshFilter + MeshRenderer, identity transform),
            // matching Island 3's exact EB-01 / EB-04 prefab structure.
            GameObject temp = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            try
            {
                temp.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = temp.AddComponent<MeshRenderer>();
                mr.sharedMaterials = assigned;

                if (attachAuroraBackdropVfx)
                {
                    AuroraCurtainRibbonVfx vfx = temp.AddComponent<AuroraCurtainRibbonVfx>();
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CrystalAuroraRoot}/Textures/T_IS4_Aurora_Curtain_VFX.png");
                    vfx.ConfigureForBiomeBackdrop(tex);
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
                if (saved == null) failures.Add($"[Island4Setup] Failed to save prop prefab '{prefabPath}'.");
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        private static GameObject BuildAuroraMirrorPoolPrefab(string matPath, string texPath, string prefabPath)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Mat_AF_MirrorPool" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.85f));
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);

            // Use a thin 0.008m slab so PrefabRenderMetrics.TryMeasureAuthored sees strictly positive Y height.
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                go.name = "AF-VFX_MirrorPool_Decal";
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(1.05f, 0.008f, 1.05f);
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                return PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // =========================================================================
        // 3. 4 BIOME LAYOUT PROFILES
        // =========================================================================

        private static Dictionary<BiomeAffinity, BiomeLayoutProfile> BuildBiomeLayoutProfiles(
            GameObject[] bareHexPrefabs,
            Dictionary<BiomeAffinity, Material> biomeHexMats,
            Material driftBasinMat,
            Material driftWaterMat,
            Dictionary<string, GameObject> p,
            List<string> failures)
        {
            var result = new Dictionary<BiomeAffinity, BiomeLayoutProfile>();

            // --- 1. Crystalglade (1B) ---
            BiomeLayoutProfile cg = LoadOrCreate<BiomeLayoutProfile>($"{BiomeLayoutsFolder}/Crystalglade.asset");
            cg.biomeId = "crystalglade_001";
            cg.designNotes = "Island 4 Crystalglade (1B): curated diorama framing — front-facing pure faceted crystal hero canopy arch (CG-01) at rear, compact flanking saplings (CG-02) at far left/right shoulders, glowing crystal lotuses (CG-03) clustered at hero roots, low front blossom clusters (CG-04), subtle corner shards, over seamless deep-teal frost ground with wide open central clearing.";
            cg.tileSurfacePrefabs = bareHexPrefabs;
            cg.tileSurfaceMaterialOverride = biomeHexMats.GetValueOrDefault(BiomeAffinity.Crystalglade);
            cg.seamlessGroundMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Acs/Art/Ground/Materials/Seamless/M_IS4_Crystalglade_Seamless.mat");
            cg.seamlessGroundMinHexCount = 3;
            cg.lagoonGroundMaterial = null;
            cg.lagoonWaterMaterial = null;
            cg.lagoonMinHexCount = 3;
            cg.creatureAgentRadius = 0.34f;
            cg.dryCorridorWidth = 0.56f;
            cg.layers = new[]
            {
                MakeLayer("HeroCrystalTree", HabitatGround.Land, DioramaFacing.Authored,
                    new[] { Pt(0.34f, 0.78f), Pt(0.70f, 0.76f), Pt(0.52f, 0.84f) },
                    0.08f, 1.55f, 0.16f, -0.02f, 0.24f, 0.24f,
                    Tier(false, 0, Array.Empty<GameObject>(), 1.30f, 1.50f, 1.0f, 2.2f, 0.9f, 1.8f),
                    Tier(true, 1, Pick(p, "CG-01"), 1.45f, 1.65f, 1.0f, 2.2f, 0.9f, 1.8f),
                    Tier(true, 2, Pick(p, "CG-01"), 1.50f, 1.72f, 1.0f, 2.2f, 0.9f, 1.8f),
                    Tier(true, 3, Pick(p, "CG-01"), 1.55f, 1.78f, 1.0f, 2.25f, 0.9f, 1.85f),
                    yawJitter: 16f),
                MakeLayer("CrystalSapling", HabitatGround.Land, DioramaFacing.Authored,
                    new[] { Pt(0.84f, 0.54f), Pt(0.15f, 0.52f), Pt(0.88f, 0.36f) },
                    0.10f, 1.15f, 0.12f, -0.02f, 0.22f, 0.24f,
                    Tier(true, 1, Pick(p, "CG-02"), 0.74f, 0.86f, 0.55f, 1.25f, 0.45f, 1.05f),
                    Tier(true, 1, Pick(p, "CG-02"), 0.76f, 0.90f, 0.55f, 1.25f, 0.45f, 1.05f),
                    Tier(true, 2, Pick(p, "CG-02"), 0.76f, 0.92f, 0.55f, 1.30f, 0.45f, 1.10f),
                    Tier(true, 3, Pick(p, "CG-02"), 0.78f, 0.94f, 0.55f, 1.30f, 0.45f, 1.10f),
                    yawJitter: 22f),
                MakeLayer("HeroBaseLotus", HabitatGround.Land, DioramaFacing.Random,
                    new[] { Pt(0.40f, 0.58f), Pt(0.64f, 0.56f) },
                    0.10f, 0.65f, 0.0f, -0.015f, 0.35f, 0.15f,
                    Tier(false, 0, Array.Empty<GameObject>(), 0.36f, 0.44f, 0.20f, 0.62f, 0.26f, 0.72f),
                    Tier(true, 1, Pick(p, "CG-03"), 0.40f, 0.48f, 0.20f, 0.62f, 0.26f, 0.72f),
                    Tier(true, 2, Pick(p, "CG-03"), 0.42f, 0.52f, 0.20f, 0.65f, 0.26f, 0.76f),
                    Tier(true, 3, Pick(p, "CG-03"), 0.44f, 0.54f, 0.20f, 0.68f, 0.26f, 0.78f),
                    clusterAroundParentRole: new[] { "HeroCrystalTree" }, radiusMin: 0.42f, radiusMax: 0.78f),
                MakeLayer("FrontBlossomClusters", HabitatGround.Land, DioramaFacing.Random,
                    new[] { Pt(0.22f, 0.30f), Pt(0.78f, 0.26f), Pt(0.28f, 0.18f), Pt(0.84f, 0.42f), Pt(0.16f, 0.42f) },
                    0.12f, 0.52f, 0.0f, -0.015f, 0.40f, 0.15f,
                    Tier(true, 1, Pick(p, "CG-04"), 0.24f, 0.32f, 0.14f, 0.44f, 0.20f, 0.56f),
                    Tier(true, 2, Pick(p, "CG-04"), 0.26f, 0.34f, 0.14f, 0.46f, 0.20f, 0.58f),
                    Tier(true, 3, Pick(p, "CG-04"), 0.26f, 0.36f, 0.14f, 0.48f, 0.20f, 0.60f),
                    Tier(true, 5, Pick(p, "CG-04"), 0.28f, 0.38f, 0.14f, 0.50f, 0.20f, 0.62f)),
                MakeLayer("CrystalShards", HabitatGround.Land, DioramaFacing.Random,
                    new[] { Pt(0.16f, 0.72f), Pt(0.86f, 0.70f), Pt(0.14f, 0.28f), Pt(0.86f, 0.28f) },
                    0.12f, 0.75f, 0.08f, -0.02f, 0.32f, 0.28f,
                    Tier(true, 1, Pick(p, "AZ-01", "AZ-10"), 0.28f, 0.38f, 0.20f, 0.56f, 0.20f, 0.52f),
                    Tier(true, 1, Pick(p, "AZ-01", "AZ-03", "AZ-10"), 0.32f, 0.44f, 0.20f, 0.62f, 0.20f, 0.58f),
                    Tier(true, 2, Pick(p, "AZ-01", "AZ-03", "AZ-06", "AZ-10"), 0.36f, 0.50f, 0.22f, 0.68f, 0.22f, 0.64f),
                    Tier(true, 3, Pick(p, "AZ-01", "AZ-03", "AZ-06", "AZ-10"), 0.38f, 0.54f, 0.22f, 0.72f, 0.22f, 0.68f))
            };
            EditorUtility.SetDirty(cg);
            result[BiomeAffinity.Crystalglade] = cg;

            // --- 2. Frostspire (2B Modular 4-Piece Kit) ---
            BiomeLayoutProfile fs = LoadOrCreate<BiomeLayoutProfile>($"{BiomeLayoutsFolder}/Frostspire.asset");
            fs.biomeId = "frostspire_001";
            fs.designNotes = "Island 4 Frostspire (2B): 4-piece modular glacial cave kit (FS-01 main cave + FS-02 minor grotto only at 10-hex with 2.4m spacing + FS-03 swept glacier ridges + FS-04 quartz on dark alpine slate).";
            fs.tileSurfacePrefabs = bareHexPrefabs;
            fs.tileSurfaceMaterialOverride = biomeHexMats.GetValueOrDefault(BiomeAffinity.Frostspire);
            fs.seamlessGroundMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Acs/Art/Ground/Materials/Seamless/M_IS4_Frostspire_Seamless.mat");
            fs.seamlessGroundMinHexCount = 3;
            fs.lagoonGroundMaterial = null;
            fs.lagoonWaterMaterial = null;
            fs.lagoonMinHexCount = 3;
            fs.creatureAgentRadius = 0.34f;
            fs.dryCorridorWidth = 0.48f;
            fs.layers = new[]
            {
                MakeLayer("MainIceCave", HabitatGround.Land, DioramaFacing.Authored,
                    new[] { Pt(0.50f, 0.76f) },
                    0.10f, 2.20f, 0.22f, -0.025f, 0.25f, 0.48f,
                    Tier(false, 0, Array.Empty<GameObject>(), 1.35f, 1.55f, 1.0f, 2.3f, 1.1f, 2.1f),
                    Tier(true, 1, Pick(p, "FS-01"), 1.40f, 1.62f, 1.0f, 2.3f, 1.1f, 2.1f),
                    Tier(true, 1, Pick(p, "FS-01"), 1.58f, 1.82f, 1.1f, 2.5f, 1.2f, 2.3f),
                    Tier(true, 1, Pick(p, "FS-01"), 1.68f, 1.94f, 1.2f, 2.6f, 1.3f, 2.4f)),
                MakeLayer("MinorIceGrotto", HabitatGround.Land, DioramaFacing.Authored,
                    new[] { Pt(0.22f, 0.62f), Pt(0.78f, 0.62f) },
                    0.12f, 2.40f, 0.18f, -0.025f, 0.28f, 0.44f,
                    Tier(false, 0, Array.Empty<GameObject>(), 0.95f, 1.18f, 0.7f, 1.6f, 0.7f, 1.5f),
                    Tier(false, 0, Array.Empty<GameObject>(), 0.95f, 1.18f, 0.7f, 1.6f, 0.7f, 1.5f),
                    Tier(false, 0, Array.Empty<GameObject>(), 1.00f, 1.22f, 0.7f, 1.6f, 0.7f, 1.5f),
                    Tier(true, 1, Pick(p, "FS-02"), 1.08f, 1.32f, 0.8f, 1.7f, 0.8f, 1.6f)),
                MakeLayer("SweptGlacierRidges", HabitatGround.Land, DioramaFacing.Outward,
                    new[] { Pt(0.20f, 0.70f), Pt(0.80f, 0.70f), Pt(0.16f, 0.44f), Pt(0.84f, 0.44f) },
                    0.16f, 0.95f, 0.14f, -0.025f, 0.34f, 0.42f,
                    Tier(true, 1, Pick(p, "FS-03"), 0.78f, 0.96f, 0.55f, 1.4f, 0.55f, 1.3f),
                    Tier(true, 2, Pick(p, "FS-03"), 0.88f, 1.12f, 0.60f, 1.5f, 0.60f, 1.4f),
                    Tier(true, 3, Pick(p, "FS-03"), 0.96f, 1.24f, 0.65f, 1.65f, 0.65f, 1.55f),
                    Tier(true, 4, Pick(p, "FS-03"), 1.02f, 1.32f, 0.65f, 1.75f, 0.65f, 1.65f)),
                MakeLayer("QuartzDarkRock", HabitatGround.Land, DioramaFacing.Random,
                    new[] { Pt(0.24f, 0.28f), Pt(0.76f, 0.28f), Pt(0.36f, 0.54f), Pt(0.64f, 0.54f), Pt(0.50f, 0.22f) },
                    0.18f, 0.70f, 0.12f, -0.02f, 0.36f, 0.36f,
                    Tier(true, 1, Pick(p, "FS-04", "AZ-05", "AZ-09"), 0.45f, 0.62f, 0.30f, 0.95f, 0.30f, 0.85f),
                    Tier(true, 2, Pick(p, "FS-04", "AZ-04", "AZ-05", "AZ-09"), 0.50f, 0.68f, 0.30f, 0.98f, 0.30f, 0.90f),
                    Tier(true, 4, Pick(p, "FS-04", "AZ-04", "AZ-05", "AZ-08", "AZ-09"), 0.54f, 0.76f, 0.32f, 1.05f, 0.32f, 0.96f),
                    Tier(true, 6, Pick(p, "FS-04", "AZ-04", "AZ-05", "AZ-08", "AZ-09"), 0.56f, 0.80f, 0.32f, 1.12f, 0.32f, 1.00f))
            };
            EditorUtility.SetDirty(fs);
            result[BiomeAffinity.Frostspire] = fs;

            // --- 3. Driftfloe (3A-V2 Type A Open Semi-Crown Glacial Lagoon) ---
            BiomeLayoutProfile df = LoadOrCreate<BiomeLayoutProfile>($"{BiomeLayoutsFolder}/Driftfloe.asset");
            df.biomeId = "driftfloe_001";
            df.designNotes = "Island 4 Driftfloe (3A-V2 Type A): seamless solid glacial ice shore (45% walkable / 55% open lagoon), rear 140-170 deg ice semi-crown (DF-01/02/03 + AZ), front 180 deg open, plus floating DF-04 ice floe in lagoon.";
            df.waterMask1Hex = null;
            df.waterMask3Hex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{WaterMasksFolder}/T_WaterMask_Driftfloe_3Hex.png");
            df.waterMask6Hex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{WaterMasksFolder}/T_WaterMask_Driftfloe_6Hex.png");
            df.waterMask10Hex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{WaterMasksFolder}/T_WaterMask_Driftfloe_10Hex.png");
            df.lagoonGroundMaterial = driftBasinMat;
            df.lagoonWaterMaterial = driftWaterMat;
            df.lagoonMinHexCount = 3;
            df.tileSurfacePrefabs = bareHexPrefabs;
            df.tileSurfaceMaterialOverride = biomeHexMats.GetValueOrDefault(BiomeAffinity.Driftfloe);
            df.minSwimWaterDepthMeters = 0.06f;
            df.walkableSampleSpacing = 0.65f;
            df.swimmableSampleSpacing = 0.48f;
            df.creatureAgentRadius = 0.34f;
            df.layers = new[]
            {
                MakeLayer("RearIceSemiCrown", HabitatGround.Land, DioramaFacing.Waterward,
                    new[] { Pt(0.50f, 0.84f) },
                    0.12f, 1.60f, 0.16f, -0.025f, 0.32f, 0.38f,
                    Tier(true, 1, Pick(p, "DF-03"), 0.68f, 0.85f, 0.45f, 1.3f, 0.45f, 1.1f),
                    Tier(true, 1, Pick(p, "DF-01"), 1.15f, 1.38f, 0.85f, 2.0f, 0.85f, 1.8f),
                    Tier(true, 1, Pick(p, "DF-01"), 1.28f, 1.54f, 0.90f, 2.2f, 0.90f, 2.0f),
                    Tier(true, 1, Pick(p, "DF-01"), 1.38f, 1.66f, 0.95f, 2.3f, 0.95f, 2.1f)),
                MakeLayer("IceCrownWings", HabitatGround.Land, DioramaFacing.Waterward,
                    new[] { Pt(0.22f, 0.74f), Pt(0.78f, 0.74f), Pt(0.14f, 0.56f), Pt(0.86f, 0.56f) },
                    0.14f, 0.95f, 0.14f, -0.025f, 0.35f, 0.36f,
                    Tier(false, 0, Array.Empty<GameObject>(), 0.75f, 0.95f, 0.5f, 1.45f, 0.5f, 1.3f),
                    Tier(true, 2, Pick(p, "DF-02", "DF-03"), 0.82f, 1.05f, 0.55f, 1.5f, 0.55f, 1.35f),
                    Tier(true, 2, Pick(p, "DF-02"), 0.95f, 1.18f, 0.60f, 1.65f, 0.60f, 1.5f),
                    Tier(true, 4, Pick(p, "DF-02", "DF-03"), 0.98f, 1.24f, 0.60f, 1.75f, 0.60f, 1.55f)),
                MakeLayer("FloatingIceFloe", HabitatGround.Water, DioramaFacing.Random,
                    new[] { Pt(0.42f, 0.46f), Pt(0.62f, 0.38f) },
                    0.14f, 1.15f, 0.0f, -0.01f, 0.30f, 0.20f,
                    Tier(false, 0, Array.Empty<GameObject>(), 0.55f, 0.75f, 0.08f, 0.32f, 0.55f, 1.15f),
                    Tier(false, 0, Array.Empty<GameObject>(), 0.60f, 0.80f, 0.08f, 0.32f, 0.60f, 1.15f),
                    Tier(true, 1, Pick(p, "DF-04"), 0.70f, 0.92f, 0.08f, 0.35f, 0.65f, 1.25f, DioramaSizeAxis.Footprint),
                    Tier(true, 2, Pick(p, "DF-04"), 0.75f, 0.98f, 0.08f, 0.38f, 0.70f, 1.30f, DioramaSizeAxis.Footprint),
                    waterHeight: true),
                MakeLayer("ShoreIceCrystals", HabitatGround.Land, DioramaFacing.Random,
                    new[] { Pt(0.26f, 0.68f), Pt(0.74f, 0.68f), Pt(0.18f, 0.44f), Pt(0.82f, 0.44f) },
                    0.16f, 0.65f, 0.08f, -0.02f, 0.40f, 0.30f,
                    Tier(true, 1, Pick(p, "AZ-01", "AZ-02", "AZ-10"), 0.36f, 0.50f, 0.22f, 0.72f, 0.22f, 0.65f),
                    Tier(true, 2, Pick(p, "AZ-01", "AZ-02", "AZ-07", "AZ-10"), 0.42f, 0.58f, 0.24f, 0.80f, 0.24f, 0.70f),
                    Tier(true, 3, Pick(p, "AZ-01", "AZ-02", "AZ-07", "AZ-12"), 0.45f, 0.66f, 0.26f, 0.88f, 0.26f, 0.78f),
                    Tier(true, 5, Pick(p, "AZ-01", "AZ-02", "AZ-07", "AZ-11", "AZ-12"), 0.48f, 0.70f, 0.26f, 0.92f, 0.26f, 0.82f))
            };
            EditorUtility.SetDirty(df);
            result[BiomeAffinity.Driftfloe] = df;

            // --- 4. Aurorafield (4B Option A Secret Sanctuary) ---
            BiomeLayoutProfile af = LoadOrCreate<BiomeLayoutProfile>($"{BiomeLayoutsFolder}/Aurorafield.asset");
            af.biomeId = "aurorafield_001";
            af.designNotes = "Island 4 Aurorafield (Secret Biome 4B Option A): daylight pearlescent sanctuary with Crescent Sanctuary Peak (AF-HERO-01), Aurora Spire Terrace (AF-HERO-02), Lotus Terrace Ledge (AF-MID-01), Aurora Berms, pink-mint lotus/blossom variants, Mirror Pool decal, and Aurora Curtain VFX.";
            af.tileSurfacePrefabs = bareHexPrefabs;
            af.tileSurfaceMaterialOverride = biomeHexMats.GetValueOrDefault(BiomeAffinity.Aurorafield);
            af.seamlessGroundMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Acs/Art/Ground/Materials/Seamless/M_IS4_Aurorafield_Seamless.mat");
            af.seamlessGroundMinHexCount = 3;
            af.lagoonGroundMaterial = null;
            af.lagoonWaterMaterial = null;
            af.lagoonMinHexCount = 3;
            af.creatureAgentRadius = 0.34f;
            af.dryCorridorWidth = 0.46f;
            af.layers = new[]
            {
                MakeLayer("CrescentSanctuary", HabitatGround.Land, DioramaFacing.Authored,
                    new[] { Pt(0.50f, 0.76f) },
                    0.10f, 1.80f, 0.20f, -0.025f, 0.30f, 0.42f,
                    Tier(true, 1, Pick(p, "AF-01"), 1.05f, 1.25f, 0.80f, 1.75f, 0.75f, 1.45f),
                    Tier(true, 1, Pick(p, "AF-HERO-01", "AF-01"), 1.32f, 1.55f, 0.95f, 2.25f, 1.00f, 2.05f),
                    Tier(true, 1, Pick(p, "AF-HERO-01"), 1.48f, 1.72f, 1.05f, 2.40f, 1.15f, 2.20f),
                    Tier(true, 1, Pick(p, "AF-HERO-01"), 1.58f, 1.84f, 1.15f, 2.55f, 1.20f, 2.35f)),
                MakeLayer("AuroraSpireTerrace", HabitatGround.Land, DioramaFacing.Random,
                    new[] { Pt(0.76f, 0.66f), Pt(0.24f, 0.66f) },
                    0.14f, 1.25f, 0.16f, -0.025f, 0.34f, 0.38f,
                    Tier(false, 0, Array.Empty<GameObject>(), 0.95f, 1.15f, 0.65f, 1.65f, 0.65f, 1.5f),
                    Tier(true, 1, Pick(p, "AF-HERO-02", "AF-03"), 1.02f, 1.24f, 0.75f, 1.85f, 0.70f, 1.65f),
                    Tier(true, 2, Pick(p, "AF-HERO-02", "AF-MID-01"), 1.08f, 1.32f, 0.75f, 1.95f, 0.75f, 1.75f),
                    Tier(true, 2, Pick(p, "AF-HERO-02", "AF-MID-01"), 1.15f, 1.40f, 0.80f, 2.05f, 0.80f, 1.85f)),
                MakeLayer("AuroraCrystals", HabitatGround.Land, DioramaFacing.Random,
                    new[] { Pt(0.20f, 0.50f), Pt(0.80f, 0.50f), Pt(0.34f, 0.72f), Pt(0.66f, 0.72f), Pt(0.22f, 0.30f), Pt(0.78f, 0.30f) },
                    0.18f, 0.70f, 0.10f, -0.02f, 0.38f, 0.32f,
                    Tier(true, 1, Pick(p, "AZ-01_Aurora", "AZ-03_Aurora", "AZ-07_Aurora"), 0.42f, 0.56f, 0.25f, 0.85f, 0.25f, 0.75f),
                    Tier(true, 2, Pick(p, "AZ-01_Aurora", "AZ-02_Aurora", "AZ-03_Aurora", "AZ-07_Aurora"), 0.48f, 0.66f, 0.28f, 0.95f, 0.28f, 0.85f),
                    Tier(true, 4, Pick(p, "AZ-01_Aurora", "AZ-02_Aurora", "AZ-03_Aurora", "AZ-04_Aurora", "AZ-07_Aurora"), 0.52f, 0.74f, 0.30f, 1.05f, 0.30f, 0.92f),
                    Tier(true, 6, Pick(p, "AZ-01_Aurora", "AZ-02_Aurora", "AZ-03_Aurora", "AZ-04_Aurora", "AZ-05_Aurora", "AZ-07_Aurora"), 0.56f, 0.80f, 0.30f, 1.15f, 0.30f, 0.96f)),
                MakeLayer("AuroraFlora", HabitatGround.Land, DioramaFacing.Random,
                    new[] { Pt(0.32f, 0.38f), Pt(0.68f, 0.36f), Pt(0.46f, 0.48f), Pt(0.26f, 0.60f), Pt(0.74f, 0.58f), Pt(0.56f, 0.26f), Pt(0.36f, 0.24f) },
                    0.22f, 0.50f, 0.0f, -0.015f, 0.48f, 0.15f,
                    Tier(true, 2, Pick(p, "CG-03_Aurora", "CG-04_Aurora", "AF-02", "AF-05"), 0.30f, 0.44f, 0.16f, 0.58f, 0.20f, 0.68f),
                    Tier(true, 4, Pick(p, "CG-03_Aurora", "CG-04_Aurora", "AF-02", "AF-05"), 0.34f, 0.50f, 0.18f, 0.62f, 0.22f, 0.72f),
                    Tier(true, 6, Pick(p, "CG-03_Aurora", "CG-04_Aurora", "AF-02", "AF-05"), 0.36f, 0.54f, 0.18f, 0.66f, 0.24f, 0.76f),
                    Tier(true, 9, Pick(p, "CG-03_Aurora", "CG-04_Aurora", "AF-02", "AF-05"), 0.38f, 0.56f, 0.18f, 0.68f, 0.24f, 0.78f)),
                MakeLayer("AuroraMirrorPools", HabitatGround.Land, DioramaFacing.Random,
                    new[] { Pt(0.44f, 0.36f), Pt(0.62f, 0.46f) },
                    0.16f, 1.00f, 0.0f, 0.008f, 0.50f, 0.0f,
                    Tier(false, 0, Array.Empty<GameObject>(), 0.75f, 0.95f, 0.0f, 0.25f, 0.4f, 1.8f, DioramaSizeAxis.Footprint),
                    Tier(true, 1, Pick(p, "AF-VFX_MirrorPool"), 0.85f, 1.05f, 0.0f, 0.25f, 0.4f, 1.8f, DioramaSizeAxis.Footprint),
                    Tier(true, 2, Pick(p, "AF-VFX_MirrorPool"), 0.92f, 1.15f, 0.0f, 0.25f, 0.4f, 1.8f, DioramaSizeAxis.Footprint),
                    Tier(true, 2, Pick(p, "AF-VFX_MirrorPool"), 1.00f, 1.25f, 0.0f, 0.25f, 0.4f, 1.8f, DioramaSizeAxis.Footprint))
            };
            EditorUtility.SetDirty(af);
            result[BiomeAffinity.Aurorafield] = af;

            return result;
        }

        // =========================================================================
        // 4. NATURE CARDS, THERMAL WARMTH, HABITAT DEFS & ISLAND CATALOG
        // =========================================================================

        private static Dictionary<BiomeAffinity, CardData> BuildNatureAndToolCards(List<string> failures, out CardData thermalWarmthCard)
        {
            var map = new Dictionary<BiomeAffinity, CardData>();
            var natureSpecs = new (BiomeAffinity affinity, string file, string cardId, string displayName, int shopPrice, int placementFee, CardRarity rarity)[]
            {
                (BiomeAffinity.Crystalglade, "Crystalglade", "crystalglade_001", "Crystalglade", 40, 12, CardRarity.Common),
                (BiomeAffinity.Frostspire,   "Frostspire",   "frostspire_001",   "Frostspire",   40, 12, CardRarity.Common),
                (BiomeAffinity.Driftfloe,    "Driftfloe",    "driftfloe_001",    "Driftfloe",    40, 12, CardRarity.Common),
                (BiomeAffinity.Aurorafield,  "Aurorafield",  "aurorafield_001",  "Aurorafield",  65, 18, CardRarity.Epic)
            };

            foreach (var s in natureSpecs)
            {
                Sprite sp = LoadAndEnsureCardSprite($"{EnvCardArtFolder}/{s.file}.png", failures);
                CardData card = LoadOrCreate<CardData>($"{RootCardsFolder}/{s.file}.asset");
                card.cardID = s.cardId;
                card.cardName = s.displayName;
                card.cardImage = sp;
                card.cardType = CardType.Terrain;
                card.rarity = s.rarity;
                card.islandId = IslandId;
                card.sharedAcrossRainIslands = false;
                card.sharedAcrossUnlockedIslands = false;
                card.reusable = false;
                card.baseScore = s.affinity == BiomeAffinity.Aurorafield ? 2 : 1;
                card.alwaysBaseScore = false;
                card.shopPrice = s.shopPrice;
                card.gemPrice = 0;
                card.placementFee = s.placementFee;
                card.clearPropsOnTransform = true;
                card.occupiesTile = true;
                card.replacesTile = false;
                EditorUtility.SetDirty(card);
                map[s.affinity] = card;
            }

            Sprite warmthSp = LoadAndEnsureCardSprite($"{EnvCardArtFolder}/ThermalWarmth.png", failures);
            thermalWarmthCard = LoadOrCreate<CardData>($"{RootCardsFolder}/ThermalWarmth.asset");
            thermalWarmthCard.cardID = "ThermalWarmth";
            thermalWarmthCard.cardName = "Thermal Warmth";
            thermalWarmthCard.cardImage = warmthSp;
            thermalWarmthCard.cardType = CardType.Special;
            thermalWarmthCard.rarity = CardRarity.Common;
            thermalWarmthCard.islandId = IslandId;
            thermalWarmthCard.sharedAcrossRainIslands = false;
            thermalWarmthCard.sharedAcrossUnlockedIslands = false;
            thermalWarmthCard.reusable = false;
            thermalWarmthCard.baseScore = 0;
            thermalWarmthCard.alwaysBaseScore = true;
            thermalWarmthCard.shopPrice = 30;
            thermalWarmthCard.gemPrice = 0;
            thermalWarmthCard.placementFee = 5;
            thermalWarmthCard.replacesTile = false;
            thermalWarmthCard.clearPropsOnTransform = false;
            thermalWarmthCard.occupiesTile = false;
            EditorUtility.SetDirty(thermalWarmthCard);

            return map;
        }

        private static List<NatureHabitatDefinition> BuildNatureHabitatDefinitions(
            Dictionary<BiomeAffinity, CardData> natureCards,
            Dictionary<BiomeAffinity, BiomeLayoutProfile> layouts,
            List<string> failures)
        {
            var list = new List<NatureHabitatDefinition>();
            var pairs = new (BiomeAffinity affinity, string assetName)[]
            {
                (BiomeAffinity.Crystalglade, "Habitat_Crystalglade"),
                (BiomeAffinity.Frostspire,   "Habitat_Frostspire"),
                (BiomeAffinity.Driftfloe,    "Habitat_Driftfloe"),
                (BiomeAffinity.Aurorafield,  "Habitat_Aurorafield")
            };

            foreach (var pair in pairs)
            {
                NatureHabitatDefinition def = LoadOrCreate<NatureHabitatDefinition>($"{HabitatsFolder}/{pair.assetName}.asset");
                def.natureCard = natureCards.GetValueOrDefault(pair.affinity);
                def.affinity = pair.affinity;
                def.island = HabitatIsland.Frost;
                def.layoutProfile = layouts.GetValueOrDefault(pair.affinity);
                if (def.natureCard == null) failures.Add($"[Island4Setup] Missing natureCard for {pair.assetName}.");
                if (def.layoutProfile == null) failures.Add($"[Island4Setup] Missing layoutProfile for {pair.assetName}.");
                EditorUtility.SetDirty(def);
                list.Add(def);
            }
            return list;
        }

        private static void UpsertIslandCatalog(
            GameObject[] bareHexPrefabs,
            Dictionary<BiomeAffinity, CardData> natureCards,
            CardData thermalWarmthCard,
            List<string> failures)
        {
            IslandCatalog catalog = AssetDatabase.LoadAssetAtPath<IslandCatalog>(IslandCatalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island4Setup] Missing IslandCatalog at '{IslandCatalogPath}'.");
                return;
            }
            if (catalog.islands == null) catalog.islands = new List<IslandDefinition>();

            IslandDefinition frost = catalog.islands.Find(i => i != null && string.Equals(i.id, IslandId, StringComparison.OrdinalIgnoreCase));
            if (frost == null)
            {
                frost = new IslandDefinition { id = IslandId };
                catalog.islands.Add(frost);
            }

            CardData raiseCard = AssetDatabase.LoadAssetAtPath<CardData>(RaiseCardPath);
            CardData lowerCard = AssetDatabase.LoadAssetAtPath<CardData>(LowerCardPath);
            var tools = new List<CardData>();
            if (raiseCard != null) tools.Add(raiseCard);
            if (lowerCard != null) tools.Add(lowerCard);
            if (thermalWarmthCard != null) tools.Add(thermalWarmthCard);

            frost.id = IslandId;
            frost.displayName = "Frostveil";
            frost.habitatIsland = HabitatIsland.Frost;
            frost.center = new HexCoordinates(135, 0);
            frost.expansionRadius = 4;
            frost.clusterRadius = 2;
            frost.unlockCoins = 400;
            frost.prerequisiteIsland = "desert";
            frost.discoveryBiomes = new[] { BiomeAffinity.Sundunes, BiomeAffinity.Savannah, BiomeAffinity.Oasis, BiomeAffinity.Ember };
            frost.discoveryCreatures = 0;
            frost.allowsRain = false;
            frost.allowsTerraform = true;
            frost.allowsSharedSettlements = true;
            frost.grantAllStartingNature = true;
            frost.startingRain = 6;
            frost.centerLandmark = null;
            frost.terrainZones = Array.Empty<IslandTerrainZone>();
            var frostObstacles = new List<GameObject>();
            GameObject frostObs1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Acs/Art/NormalizedEnvironment/07_Island4_Frostspire_Driftfloe/Prefabs/FR-OBS-01_Growing_Ice_Block.prefab");
            GameObject frostObs2 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Acs/Art/NormalizedEnvironment/07_Island4_Frostspire_Driftfloe/Prefabs/FR-OBS-02_Glacial_Spire_Cluster.prefab");
            if (frostObs1 != null) frostObstacles.Add(frostObs1);
            if (frostObs2 != null) frostObstacles.Add(frostObs2);
            frost.reclamationObstacles = frostObstacles.ToArray();
            frost.dryTiles = bareHexPrefabs;
            frost.lushTiles = Array.Empty<GameObject>();
            // Secret Biome Aurorafield stays excluded from initial free kit (Concept A), available via Shop / QA PlayTest menu.
            frost.startingNature = new[]
            {
                natureCards.GetValueOrDefault(BiomeAffinity.Crystalglade),
                natureCards.GetValueOrDefault(BiomeAffinity.Frostspire),
                natureCards.GetValueOrDefault(BiomeAffinity.Driftfloe)
            };
            frost.startingKitNature = Array.Empty<CardData>();
            frost.startingTools = tools.ToArray();

            EditorUtility.SetDirty(catalog);
        }

        // =========================================================================
        // 5. 8 FROSTVEIL CREATURES (GLB -> PREFABS -> SPECIES -> CARDS -> CATALOGS)
        // =========================================================================

        private static void EnsureLegacyImport(string glbPath)
        {
            AssetImporter importer = AssetImporter.GetAtPath(glbPath);
            if (importer == null)
                throw new InvalidOperationException($"Missing GLB importer at '{glbPath}'.");

            var settings = new SerializedObject(importer);
            SerializedProperty method = settings.FindProperty("importSettings.animationMethod");
            if (method == null)
                throw new InvalidOperationException($"Could not find glTFast animation settings for '{glbPath}'.");

            int legacy = (int)GLTFast.AnimationMethod.Legacy;
            if (method.intValue == legacy) return;

            method.intValue = legacy;
            settings.ApplyModifiedPropertiesWithoutUndo();
            importer.SaveAndReimport();
        }

        private static void ProcessCreature(
            CreatureSpec spec,
            Dictionary<string, AnimalSpeciesData> speciesByKey,
            Dictionary<string, CardData> cardByKey,
            List<string> failures)
        {
            string glbPath = $"{GlbFolder}/{spec.Name}_anm.glb";
            EnsureLegacyImport(glbPath);

            GameObject glbRoot = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (glbRoot == null)
                throw new InvalidOperationException($"Missing GLB root prefab at '{glbPath}'.");

            List<AnimationClip> clips = LoadGlbAnimationClips(glbPath);
            if (clips.Count == 0)
                throw new InvalidOperationException($"No AnimationClip sub-assets found inside '{glbPath}'.");

            // Load existing Codex-generated affinity-crested 2:3 Card Art WITHOUT overwriting it!
            string cardSpritePath = $"{CreatureCardArtFolder}/{spec.Index:00}_{spec.Name}.png";
            Sprite cardSprite = LoadAndEnsureCardSprite(cardSpritePath, failures);
            EnsureSpriteImport($"{AvatarsFolder}/Avatar_{spec.Name}.png", failures);

            string zooPrefabPath = $"{ZooPrefabFolder}/{spec.Name}_anm.prefab";
            string resourcesPrefabPath = $"{ResourcesPrefabFolder}/{spec.Name}_anm.prefab";

            BuildCreaturePrefabVariant(spec, glbRoot, clips, zooPrefabPath, logBounds: false);
            GameObject resourcesPrefab = BuildCreaturePrefabVariant(spec, glbRoot, clips, resourcesPrefabPath, logBounds: true);

            AnimalSpeciesData speciesAsset = UpsertSpeciesData(spec);
            CardData cardAsset = UpsertCreatureCardData(spec, cardSprite, resourcesPrefab, speciesAsset);

            speciesByKey[spec.Key] = speciesAsset;
            cardByKey[spec.Key] = cardAsset;
        }

        private static List<AnimationClip> LoadGlbAnimationClips(string glbPath)
        {
            var clips = new List<AnimationClip>();
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(glbPath);
            if (subAssets == null) return clips;

            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is AnimationClip clip &&
                    !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    clips.Add(clip);
                }
            }
            return clips;
        }

        private static GameObject BuildCreaturePrefabVariant(
            CreatureSpec spec,
            GameObject glbRoot,
            List<AnimationClip> clips,
            string prefabPath,
            bool logBounds)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(glbRoot) as GameObject;
            if (instance == null)
                throw new InvalidOperationException($"PrefabUtility.InstantiatePrefab failed for '{glbRoot.name}'.");

            try
            {
                instance.name = $"{spec.Name}_anm";
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one * spec.PrefabScale;

                StripNestedAnimationComponents(instance);
                ConfigureLegacyAnimation(instance, clips, spec);
                ConfigureFarmAnimalAI(instance, spec);
                ConfigureAnimalMovementAI(instance, spec);
                ConfigureAnimalVisualEnhancer(instance);

                if (spec.HasAuroraCurtainVfx)
                    AttachAuroradonCurtainVfx(instance);

                if (spec.HasOpticalMoonRelic)
                    ApplyCresseluneMoonRelicOpticalShader(instance);

                CreatureMaterialStandardizerUtility.ApplyCleanMaterialToInstance(
                    instance,
                    $"{GlbFolder}/{spec.Name}_anm.glb",
                    spec.Name,
                    CreatureMaterialStandardizerUtility.OptionBMeshyDetailNormalScale);

                Bounds b = MeasureAndConfigureRenderers(instance);
                if (logBounds)
                {
                    Debug.Log($"[Island4Setup] Prefab '{spec.Name}_anm' | Scale={spec.PrefabScale:F2} | Clips={clips.Count} | Loco={spec.Locomotion} | LandChance={spec.LandChance:F2} | Bounds=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2})");
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                if (saved == null)
                    throw new InvalidOperationException($"SaveAsPrefabAsset failed at '{prefabPath}'.");
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void AttachAuroradonCurtainVfx(GameObject instance)
        {
            AuroraCurtainRibbonVfx vfx = instance.GetComponent<AuroraCurtainRibbonVfx>();
            if (vfx == null) vfx = instance.AddComponent<AuroraCurtainRibbonVfx>();
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CrystalAuroraRoot}/Textures/T_IS4_Aurora_Curtain_VFX.png");
            vfx.ConfigureForCreature("AuroraCurtain_Anchor", tex);
            EditorUtility.SetDirty(vfx);
        }

        private static void ApplyCresseluneMoonRelicOpticalShader(GameObject instance)
        {
            Shader optical = Shader.Find("LumiWorld/Environment/StylizedCrystalOptical");
            if (optical == null) return;

            Renderer moonRenderer = null;
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                bool nameMatch = r.name.IndexOf("MoonRelic", StringComparison.OrdinalIgnoreCase) >= 0;
                bool matMatch = r.sharedMaterial != null && r.sharedMaterial.name.IndexOf("MoonRelic", StringComparison.OrdinalIgnoreCase) >= 0;
                if (nameMatch || matMatch)
                {
                    moonRenderer = r;
                    break;
                }
            }
            if (moonRenderer == null) return;

            string matFolder = $"{GlbFolder}/Materials";
            EnsureFolder(matFolder);
            string matPath = $"{matFolder}/Mat_Cresselune_MoonRelic_Optical.mat";

            Material orig = moonRenderer.sharedMaterial;
            Material optMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (optMat == null)
            {
                optMat = new Material(optical) { name = "Mat_Cresselune_MoonRelic_Optical" };
                AssetDatabase.CreateAsset(optMat, matPath);
            }
            else
            {
                optMat.shader = optical;
            }

            if (orig != null)
            {
                Texture baseTex = orig.HasProperty("_BaseMap") ? orig.GetTexture("_BaseMap")
                                : (orig.HasProperty("baseColorTexture") ? orig.GetTexture("baseColorTexture")
                                : (orig.HasProperty("_MainTex") ? orig.GetTexture("_MainTex") : null));
                Texture normalTex = orig.HasProperty("_BumpMap") ? orig.GetTexture("_BumpMap")
                                  : (orig.HasProperty("normalTexture") ? orig.GetTexture("normalTexture") : null);
                if (baseTex != null) optMat.SetTexture("_BaseMap", baseTex);
                if (normalTex != null) optMat.SetTexture("_BumpMap", normalTex);
            }

            optMat.SetColor("_BaseColor", Color.white);
            optMat.SetColor("_InnerColor", new Color(0.92f, 0.96f, 1.28f, 1f));
            optMat.SetFloat("_BumpScale", 0.55f);
            optMat.SetFloat("_MatCapStrength", 0.46f);
            optMat.SetFloat("_ChromaMask", 1f);
            optMat.SetFloat("_SubsurfaceGlow", 0.45f);
            optMat.SetColor("_FresnelColor", new Color(1.25f, 0.95f, 1.50f, 1f));
            optMat.SetFloat("_FresnelPower", 3.0f);
            optMat.SetFloat("_FresnelIntensity", 0.85f);
            optMat.SetFloat("_IridescenceStrength", 0.55f);
            optMat.SetColor("_SparkleColor", new Color(2.4f, 2.25f, 2.55f, 1f));
            optMat.SetFloat("_SparkleIntensity", 0.95f);
            optMat.SetFloat("_SmoothnessOverride", 0.78f);
            optMat.SetFloat("_SpecBoost", 0.52f);
            EditorUtility.SetDirty(optMat);

            moonRenderer.sharedMaterial = optMat;
        }

        private static void StripNestedAnimationComponents(GameObject root)
        {
            foreach (Animation a in root.GetComponentsInChildren<Animation>(true))
            {
                if (a != null && a.gameObject != root)
                    UnityEngine.Object.DestroyImmediate(a);
            }
            foreach (Animator an in root.GetComponentsInChildren<Animator>(true))
            {
                if (an != null)
                    UnityEngine.Object.DestroyImmediate(an);
            }
        }

        private static void ConfigureLegacyAnimation(GameObject target, List<AnimationClip> clips, CreatureSpec spec)
        {
            Animation anim = target.GetComponent<Animation>();
            if (anim == null) anim = target.AddComponent<Animation>();

            anim.playAutomatically = true;
            anim.wrapMode = WrapMode.Loop;
            anim.cullingType = AnimationCullingType.AlwaysAnimate;

            if (clips.Count == 0 || clips.Exists(c => !c.legacy))
                throw new InvalidOperationException($"'{target.name}' requires Legacy animation clips.");

            string defaultName = spec.Locomotion == AnimalLocomotionType.Flying ? "Flap" : "Idle";
            AnimationUtility.SetAnimationClips(anim, clips.ToArray());
            anim.clip = clips.Find(c => string.Equals(c.name, defaultName, StringComparison.OrdinalIgnoreCase)) ?? clips[0];
            EditorUtility.SetDirty(anim);
        }

        private static void ConfigureFarmAnimalAI(GameObject root, CreatureSpec spec)
        {
            FarmAnimalAI ai = root.GetComponent<FarmAnimalAI>();
            if (ai == null) ai = root.AddComponent<FarmAnimalAI>();

            ai.animalID = $"{spec.Name}_anm";
            ai.biome = spec.FarmBiome;
            ai.isAquatic = spec.IsAquatic;
            ai.isFlying = spec.Locomotion == AnimalLocomotionType.Flying;
            ai.flightAltitude = spec.FlightAltitude;
            ai.moveAnimName = spec.MoveAnimName;
            ai.idleAnimName = spec.IdleAnimName;
            ai.yOffset = 0f;
            EditorUtility.SetDirty(ai);
        }

        private static void ConfigureAnimalMovementAI(GameObject root, CreatureSpec spec)
        {
            AnimalMovementAI move = root.GetComponent<AnimalMovementAI>();
            if (move == null) move = root.AddComponent<AnimalMovementAI>();

            var so = new SerializedObject(move);
            SetFloatProp(so, "walkSpeed", spec.WalkSpeed);
            SetFloatProp(so, "runSpeed", spec.RunSpeed);
            SetFloatProp(so, "swimSpeed", spec.SwimSpeed);
            SetFloatProp(so, "flySpeed", spec.FlySpeed);
            SetEnumProp(so, "locomotionType", (int)spec.Locomotion);
            SetBoolProp(so, "autoDetectFlying", false);
            SetFloatProp(so, "flightAltitude", spec.FlightAltitude);
            SetFloatProp(so, "landChance", spec.LandChance);
            SetFloatProp(so, "yOffset", 0f);
            SetBoolProp(so, "autoDetectYOffset", false);
            SetFloatProp(so, "personalRadius", spec.PersonalRadius);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureAnimalVisualEnhancer(GameObject root)
        {
            AnimalVisualEnhancer enhancer = root.GetComponent<AnimalVisualEnhancer>();
            if (enhancer == null) enhancer = root.AddComponent<AnimalVisualEnhancer>();

            var so = new SerializedObject(enhancer);
            SetBoolProp(so, "enableOverheadCrest", false);
            SetBoolProp(so, "enableRimGlow", false);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Bounds MeasureAndConfigureRenderers(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds combined = new Bounds(root.transform.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }
            return combined;
        }

        private static AnimalSpeciesData UpsertSpeciesData(CreatureSpec spec)
        {
            string assetPath = $"{SpeciesFolder}/{spec.Name}Species.asset";
            AnimalSpeciesData species = LoadOrCreate<AnimalSpeciesData>(assetPath);
            species.speciesID = spec.Key;
            species.speciesName = spec.Name;
            // Confirmed Design: Passive/Aggressive harmony conflict disabled on Frostveil -> Neutral on all 8 creatures!
            species.ecologicalTemperament = EcologicalTemperament.Neutral;
            species.description = spec.Description;
            species.locomotionType = spec.Locomotion;
            species.baseWalkSpeed = spec.WalkSpeed;
            species.baseRunSpeed = spec.RunSpeed;
            species.flightAltitude = Mathf.Clamp(spec.FlightAltitude, 0.6f, 3.0f);
            species.personalRadius = spec.PersonalRadius;
            species.yOffset = 0f;
            species.baseResourceAmount = 1;
            species.baseProductionInterval = 25f;
            EditorUtility.SetDirty(species);
            return species;
        }

        private static CardData UpsertCreatureCardData(
            CreatureSpec spec,
            Sprite cardSprite,
            GameObject resourcesPrefab,
            AnimalSpeciesData speciesAsset)
        {
            string assetPath = $"{CreatureCardsFolder}/{spec.Name}.asset";
            CardData card = LoadOrCreate<CardData>(assetPath);
            card.cardID = spec.CardId;
            card.cardName = spec.Name;
            card.cardImage = cardSprite;
            card.cardType = CardType.Creature;
            card.rarity = spec.Rarity;
            card.islandId = IslandId;
            card.sharedAcrossRainIslands = false;
            card.sharedAcrossUnlockedIslands = false;
            card.reusable = false;
            card.baseScore = spec.BaseScore;
            card.alwaysBaseScore = false;
            card.shopPrice = spec.ShopPrice;
            card.gemPrice = spec.GemPrice;
            card.placementFee = spec.PlacementFee;
            card.prefabToPlace = resourcesPrefab;
            card.occupiesTile = true;
            card.replacesTile = false;
            card.animalSpeciesData = speciesAsset;
            if (card.allowedTilePrefabs == null) card.allowedTilePrefabs = new List<GameObject>();
            EditorUtility.SetDirty(card);
            return card;
        }

        private static void UpdateSpeciesMappingRegistry(
            Dictionary<string, AnimalSpeciesData> speciesByKey,
            Dictionary<string, CardData> cardByKey,
            List<string> failures)
        {
            SpeciesMappingRegistry registry = AssetDatabase.LoadAssetAtPath<SpeciesMappingRegistry>(RegistryPath);
            if (registry == null)
            {
                failures.Add($"[Island4Setup] Missing SpeciesMappingRegistry at '{RegistryPath}'.");
                return;
            }
            if (registry.entries == null) registry.entries = new List<SpeciesMappingEntry>();

            foreach (CreatureSpec spec in CreatureSpecs)
            {
                if (!speciesByKey.TryGetValue(spec.Key, out AnimalSpeciesData sp) || !cardByKey.TryGetValue(spec.Key, out CardData card))
                    continue;

                SpeciesMappingEntry entry = registry.entries.Find(e => e != null && string.Equals(e.gddKey, spec.Key, StringComparison.OrdinalIgnoreCase));
                if (entry == null)
                {
                    entry = new SpeciesMappingEntry();
                    registry.entries.Add(entry);
                }

                entry.gddKey = spec.Key;
                entry.displayName = spec.Name;
                entry.ecologicalTemperament = EcologicalTemperament.Neutral;
                entry.species = sp;
                entry.creatureCard = card;
                entry.primaryAffinity = spec.PrimaryAffinity;
                entry.secondaryAffinity = spec.SecondaryAffinity;
                entry.tertiaryAffinity = BiomeAffinity.None;
                entry.integrationStatus = SpeciesIntegrationStatus.Active;
            }

            EditorUtility.SetDirty(registry);
        }

        private static void UpsertCardCatalog(string catalogPath, List<CardData> island4Cards, List<string> failures)
        {
            CardCatalog catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(catalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island4Setup] CardCatalog not found at '{catalogPath}'.");
                return;
            }

            var replaceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in island4Cards)
                if (c != null) replaceIds.Add(c.EffectiveCardId);

            var rebuilt = new List<CardData>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (catalog.All != null)
            {
                foreach (CardData existing in catalog.All)
                {
                    if (existing == null) continue;
                    string id = existing.EffectiveCardId;
                    if (replaceIds.Contains(id)) continue;
                    if (seen.Add(id)) rebuilt.Add(existing);
                }
            }
            foreach (CardData c in island4Cards)
            {
                if (c != null && seen.Add(c.EffectiveCardId))
                    rebuilt.Add(c);
            }

            catalog.SetCards(rebuilt);
            EditorUtility.SetDirty(catalog);
        }

        private static void UpsertShopCatalog(string shopCatalogPath, List<CardData> island4Cards, List<string> failures)
        {
            ShopCatalog shop = AssetDatabase.LoadAssetAtPath<ShopCatalog>(shopCatalogPath);
            if (shop == null)
            {
                failures.Add($"[Island4Setup] ShopCatalog not found at '{shopCatalogPath}'.");
                return;
            }

            var so = new SerializedObject(shop);
            UpsertCardArray(so.FindProperty("cards"), island4Cards);
            UpsertCardArray(so.FindProperty("testCards"), island4Cards);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(shop);
        }

        private static void UpsertCardArray(SerializedProperty prop, List<CardData> cardsToUpsert)
        {
            if (prop == null || !prop.isArray) return;
            var replaceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in cardsToUpsert) if (c != null) replaceIds.Add(c.EffectiveCardId);

            var kept = new List<CardData>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < prop.arraySize; i++)
            {
                var c = prop.GetArrayElementAtIndex(i).objectReferenceValue as CardData;
                if (c == null) continue;
                string id = c.EffectiveCardId;
                if (replaceIds.Contains(id)) continue;
                if (seen.Add(id)) kept.Add(c);
            }
            foreach (var c in cardsToUpsert)
            {
                if (c != null && seen.Add(c.EffectiveCardId))
                    kept.Add(c);
            }

            prop.arraySize = kept.Count;
            for (int i = 0; i < kept.Count; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = kept[i];
        }

        // =========================================================================
        // 6. VERIFICATION SUITE
        // =========================================================================

        private static void EnsureAndVerifyIsland4UIAssetsInternal(List<string> failures)
        {
            var spritePaths = new List<string>
            {
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-12.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-13.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-14.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-15.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/I-04.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Glyphs/I-04.png",
                "Assets/Project/Resources/HabitatBadges/Crystalglade.png",
                "Assets/Project/Resources/HabitatBadges/Frostspire.png",
                "Assets/Project/Resources/HabitatBadges/Driftfloe.png",
                "Assets/Project/Resources/HabitatBadges/Aurorafield.png",
                "Assets/Project/Resources/UI_Icon_card/Crystalglade.png",
                "Assets/Project/Resources/UI_Icon_card/Frostspire.png",
                "Assets/Project/Resources/UI_Icon_card/Driftfloe.png",
                "Assets/Project/Resources/UI_Icon_card/Aurorafield.png"
            };
            foreach (CreatureSpec spec in CreatureSpecs)
            {
                spritePaths.Add($"Assets/Acs/Art/UI/Resources/UI/Production/Creatures/{spec.Name}.png");
                spritePaths.Add($"Assets/Acs/Art/UI/Resources/UI/Production/Creatures/Portraits/{spec.Name}.png");
                spritePaths.Add($"{AvatarsFolder}/Avatar_{spec.Name}.png");
            }

            foreach (string path in spritePaths)
                EnsureSpriteImport(path, failures);

            void Check(string label, Sprite s, string expectedPart = null)
            {
                if (s == null) failures.Add($"[Island4UI] NULL Sprite: {label}");
                else if (!string.IsNullOrEmpty(expectedPart) && !s.name.Contains(expectedPart))
                    failures.Add($"[Island4UI] Wrong Sprite for {label}: got '{s.name}', expected '{expectedPart}'");
            }

            Check("BiomeEmblem(Crystalglade)", LumiWorldUITheme.BiomeEmblem("Crystalglade"), "B-12");
            Check("BiomeEmblem(Frostspire)", LumiWorldUITheme.BiomeEmblem("Frostspire"), "B-13");
            Check("BiomeEmblem(Driftfloe)", LumiWorldUITheme.BiomeEmblem("Driftfloe"), "B-14");
            Check("BiomeEmblem(Aurorafield)", LumiWorldUITheme.BiomeEmblem("Aurorafield"), "B-15");
            Check("Art/I-04", Resources.Load<Sprite>("UI/Production/Art/I-04"), "I-04");
            Check("Glyphs/I-04", Resources.Load<Sprite>("UI/Production/Glyphs/I-04"), "I-04");

            Sprite gFrost = LumiWorldUITheme.IslandGlyph("frost");
            Sprite gFrostveil = LumiWorldUITheme.IslandGlyph("Frostveil");
            Sprite gDesert = LumiWorldUITheme.IslandGlyph("desert");
            Check("IslandGlyph(frost)", gFrost);
            if (gFrost == gDesert || gFrost != gFrostveil)
                failures.Add("[Island4UI] IslandGlyph(frost) did not resolve to distinct I-04 matching Frostveil!");

            foreach (string biome in new[] { "Crystalglade", "Frostspire", "Driftfloe", "Aurorafield" })
            {
                Check($"HabitatBadges/{biome}", Resources.Load<Sprite>($"HabitatBadges/{biome}"));
                Check($"UI_Icon_card/{biome}", Resources.Load<Sprite>($"UI_Icon_card/{biome}"));
            }
            foreach (CreatureSpec spec in CreatureSpecs)
            {
                Check($"CreatureDetailArt({spec.Name})", LumiWorldUITheme.CreatureDetailArt(spec.Name));
                Check($"CreaturePortrait({spec.Name})", LumiWorldUITheme.CreaturePortrait(spec.Name));
            }
        }

        private static void RunCoreVerification(List<string> failures)
        {
            SpeciesMappingRegistry registry = AssetDatabase.LoadAssetAtPath<SpeciesMappingRegistry>(RegistryPath);
            CardCatalog saveCat = AssetDatabase.LoadAssetAtPath<CardCatalog>(SaveCatalogPath);
            CardCatalog resCat = AssetDatabase.LoadAssetAtPath<CardCatalog>(ResourcesCatalogPath);

            foreach (CreatureSpec spec in CreatureSpecs)
            {
                GameObject resPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ResourcesPrefabFolder}/{spec.Name}_anm.prefab");
                GameObject zooPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ZooPrefabFolder}/{spec.Name}_anm.prefab");
                CardData card = AssetDatabase.LoadAssetAtPath<CardData>($"{CreatureCardsFolder}/{spec.Name}.asset");
                AnimalSpeciesData sp = AssetDatabase.LoadAssetAtPath<AnimalSpeciesData>($"{SpeciesFolder}/{spec.Name}Species.asset");

                if (zooPrefab == null) failures.Add($"Missing Zoo prefab for {spec.Name}");
                if (resPrefab == null) failures.Add($"Missing Resources prefab for {spec.Name}");
                if (card == null) failures.Add($"Missing CardData for {spec.Name}");
                if (sp == null) failures.Add($"Missing AnimalSpeciesData for {spec.Name}");

                if (resPrefab != null)
                {
                    Animation anim = resPrefab.GetComponent<Animation>();
                    AnimationClip[] prefabClips = AnimationUtility.GetAnimationClips(resPrefab);
                    int clipCount = prefabClips != null ? prefabClips.Length : 0;
                    bool hasFlap = prefabClips != null && Array.Exists(prefabClips, c => c != null && string.Equals(c.name, "Flap", StringComparison.OrdinalIgnoreCase));
                    if (anim == null || anim.clip == null || clipCount != spec.ExpectedClips)
                        failures.Add($"Prefab '{spec.Name}_anm' expected {spec.ExpectedClips} clips, found {clipCount}.");
                    if (spec.Locomotion == AnimalLocomotionType.Flying && !hasFlap)
                        failures.Add($"Flying prefab '{spec.Name}_anm' missing 'Flap' clip!");
                    if ((spec.Locomotion == AnimalLocomotionType.Swimming || spec.Locomotion == AnimalLocomotionType.Amphibian) && hasFlap)
                        failures.Add($"Aquatic prefab '{spec.Name}_anm' must NOT have 'Flap' clip!");
                    if (spec.HasAuroraCurtainVfx && resPrefab.GetComponent<AuroraCurtainRibbonVfx>() == null)
                        failures.Add("Auroradon_anm missing AuroraCurtainRibbonVfx!");
                }

                if (registry == null || !registry.TryGetByGddKey(spec.Key, out SpeciesMappingEntry entry) ||
                    entry == null || entry.species != sp || entry.creatureCard != card || !entry.IsActive ||
                    entry.ecologicalTemperament != EcologicalTemperament.Neutral)
                {
                    failures.Add($"SpeciesMappingRegistry invalid for '{spec.Key}'.");
                }

                var resolved = HabitatCreaturePanelStyle.ResolveCreatureData(spec.CardId);
                if (resolved.modelPrefab == null)
                    failures.Add($"HabitatCreaturePanelStyle could not resolve CreatureModels/{spec.Name}_anm.");
            }

            VerifyCatalogHasIsland4("SaveCardCatalog", saveCat, failures);
            VerifyCatalogHasIsland4("ResourcesCardCatalog", resCat, failures);

            // Verify TileCatalog contains all 3 bare Frostveil tiles so WorldSaveSystem can save every hex!
            TileCatalog tileCatalog = AssetDatabase.LoadAssetAtPath<TileCatalog>(TileCatalogPath);
            if (tileCatalog == null)
            {
                failures.Add($"Missing TileCatalog at '{TileCatalogPath}'.");
            }
            else
            {
                foreach (string tileName in new[] { "IS4_Frost_Low", "IS4_Frost_Med", "IS4_Frost_High" })
                {
                    GameObject tp = AssetDatabase.LoadAssetAtPath<GameObject>($"{HexPrefabsFolder}/{tileName}.prefab");
                    if (tp == null || string.IsNullOrEmpty(tileCatalog.KeyOf(tp)))
                        failures.Add($"TileCatalog missing Frostveil tile prefab '{tileName}'.");
                }
            }

            // Validate all 4 BiomeLayoutProfiles pass BiomeLayoutPreparation across tiers 1, 3, 6, 10!
            foreach (string layoutName in new[] { "Crystalglade", "Frostspire", "Driftfloe", "Aurorafield" })
            {
                BiomeLayoutProfile profile = AssetDatabase.LoadAssetAtPath<BiomeLayoutProfile>($"{BiomeLayoutsFolder}/{layoutName}.asset");
                if (profile == null) { failures.Add($"Missing BiomeLayoutProfile '{layoutName}'."); continue; }
                foreach (int tier in new[] { 1, 3, 6, 10 })
                {
                    try
                    {
                        var excluded = new List<string>();
                        BiomeLayoutPreparation.Prepare(profile, tier, excluded);
                        if (excluded.Count > 0)
                            Debug.LogWarning($"[Island4Setup] Biome '{layoutName}' tier {tier} excluded assets: {string.Join("; ", excluded)}");
                    }
                    catch (Exception ex)
                    {
                        failures.Add($"[Island4Setup] BiomeLayoutPreparation failed for '{layoutName}' tier {tier}: {ex.Message}");
                    }
                }
            }
        }

        private static void VerifyCatalogHasIsland4(string label, CardCatalog catalog, List<string> failures)
        {
            if (catalog == null || catalog.All == null) { failures.Add($"{label} is null."); return; }
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (CardData c in catalog.All)
            {
                if (c != null) ids.Add(c.EffectiveCardId);
            }
            foreach (string required in new[] { "crystalglade_001", "frostspire_001", "driftfloe_001", "aurorafield_001", "ThermalWarmth" })
            {
                if (!ids.Contains(required)) failures.Add($"{label} missing '{required}'.");
            }
            foreach (CreatureSpec spec in CreatureSpecs)
            {
                if (!ids.Contains(spec.CardId)) failures.Add($"{label} missing '{spec.CardId}'.");
            }
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static Material CreateOrUpdateUrpLitMaterial(
            string matPath, string albedoPath, string normalPath, float smoothness, float bumpScale, List<string> failures)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit) { name = Path.GetFileNameWithoutExtension(matPath) };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (urpLit != null)
            {
                mat.shader = urpLit;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            if (albedo != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            else if (!string.IsNullOrEmpty(albedoPath))
            {
                failures.Add($"[Island4Setup] Missing albedo texture '{albedoPath}'.");
            }

            if (!string.IsNullOrEmpty(normalPath) && File.Exists(CardArtCompositorUtility.AssetPathToFullPath(normalPath)))
            {
                ConfigureNormalMap(normalPath);
                Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateCrystalMaterial(
            string matPath,
            string albedoPath,
            string normalPath,
            string metalGlossPath,
            string crystalMaskPath,
            string emissionPath,
            Color innerColor,
            Color fresnelColor,
            float iridescence,
            float sparkleIntensity,
            List<string> failures,
            float matCapStrength = 0.36f)
        {
            Shader crystalShader = Shader.Find("LumiWorld/Environment/StylizedCrystalOptical") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(crystalShader) { name = Path.GetFileNameWithoutExtension(matPath) };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (crystalShader != null)
            {
                mat.shader = crystalShader;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            else failures.Add($"[Island4Setup] Missing crystal albedo '{albedoPath}'.");

            if (!string.IsNullOrEmpty(normalPath) && File.Exists(CardArtCompositorUtility.AssetPathToFullPath(normalPath)))
            {
                ConfigureNormalMap(normalPath);
                Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (normal != null) mat.SetTexture("_BumpMap", normal);
            }

            Texture2D mg = AssetDatabase.LoadAssetAtPath<Texture2D>(metalGlossPath);
            if (mg != null && mat.HasProperty("_MetallicGlossMap")) mat.SetTexture("_MetallicGlossMap", mg);
            Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>(crystalMaskPath);
            if (mask != null && mat.HasProperty("_CrystalMask")) mat.SetTexture("_CrystalMask", mask);
            Texture2D em = AssetDatabase.LoadAssetAtPath<Texture2D>(emissionPath);
            if (em != null && mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", em);

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_InnerColor")) mat.SetColor("_InnerColor", innerColor);
            if (mat.HasProperty("_FresnelColor")) mat.SetColor("_FresnelColor", fresnelColor);
            if (mat.HasProperty("_IridescenceStrength")) mat.SetFloat("_IridescenceStrength", iridescence);
            if (mat.HasProperty("_SparkleIntensity")) mat.SetFloat("_SparkleIntensity", sparkleIntensity);
            if (mat.HasProperty("_MatCapStrength")) mat.SetFloat("_MatCapStrength", matCapStrength);
            if (mat.HasProperty("_SmoothnessOverride")) mat.SetFloat("_SmoothnessOverride", 0.92f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureNormalMap(string assetPath)
        {
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        }

        private static Sprite LoadAndEnsureCardSprite(string assetPath, List<string> failures)
        {
            EnsureSpriteImport(assetPath, failures);
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sp == null) failures.Add($"[Island4Setup] Missing card sprite at '{assetPath}'.");
            return sp;
        }

        private static void EnsureSpriteImport(string assetPath, List<string> failures)
        {
            if (!File.Exists(CardArtCompositorUtility.AssetPathToFullPath(assetPath)))
            {
                failures.Add($"[Island4Setup] Missing texture file on disk: '{assetPath}'.");
                return;
            }
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.maxTextureSize < 1024) { ti.maxTextureSize = 2048; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static Mesh LoadPrimaryMeshFromFbx(string fbxPath)
        {
            Mesh direct = AssetDatabase.LoadAssetAtPath<Mesh>(fbxPath);
            if (direct != null) return direct;
            UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (subs == null) return null;
            for (int i = 0; i < subs.Length; i++)
            {
                if (subs[i] is Mesh m) return m;
            }
            return null;
        }

        private static CompositionPoint Pt(float u, float v) => new CompositionPoint { u = u, v = v };

        private static GameObject[] Pick(Dictionary<string, GameObject> map, params string[] keys)
        {
            var list = new List<GameObject>();
            foreach (string k in keys)
            {
                if (map.TryGetValue(k, out GameObject go) && go != null) list.Add(go);
            }
            return list.ToArray();
        }

        private static BiomePropTier Tier(
            bool enabled, int count, GameObject[] assets,
            float targetMin, float targetMax,
            float minH, float maxH, float minF, float maxF,
            DioramaSizeAxis axis = DioramaSizeAxis.Height)
        {
            return new BiomePropTier
            {
                enabled = enabled && assets.Length > 0 && count > 0,
                count = count,
                assets = assets,
                size = new DioramaSizeLimits
                {
                    primaryAxis = axis,
                    targetMin = targetMin,
                    targetMax = targetMax,
                    minHeight = 0f,
                    maxHeight = Mathf.Max(maxH, 4.0f),
                    minFootprint = 0f,
                    maxFootprint = Mathf.Max(maxF, 4.0f)
                }
            };
        }

        private static BiomePropLayer MakeLayer(
            string roleId, HabitatGround ground, DioramaFacing facing,
            CompositionPoint[] guides,
            float spread, float spacing, float obstacleRadius, float yOffset,
            float allowedOverlap, float solidFootprintFraction,
            BiomePropTier hex1, BiomePropTier hex3, BiomePropTier hex6, BiomePropTier hex10,
            bool waterHeight = false,
            float yawJitter = 0f,
            string[] clusterAroundParentRole = null,
            float radiusMin = 0f,
            float radiusMax = 0f)
        {
            return new BiomePropLayer
            {
                roleId = roleId,
                ground = ground,
                facing = facing,
                guides = guides,
                clusterAroundParentRole = clusterAroundParentRole ?? Array.Empty<string>(),
                radiusMin = radiusMin,
                radiusMax = radiusMax,
                spread = spread,
                spacing = spacing,
                obstacleRadius = obstacleRadius,
                yOffset = yOffset,
                scaleMin = 1f,
                scaleMax = 1f,
                yawJitter = yawJitter,
                allowedVisualOverlap = allowedOverlap,
                solidFootprintFraction = solidFootprintFraction,
                waterHeight = waterHeight,
                pool = Array.Empty<GameObject>(),
                useTierPresets = true,
                hex1 = hex1,
                hex3 = hex3,
                hex6 = hex6,
                hex10 = hex10
            };
        }

        private static T LoadOrCreate<T>(string assetPath) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            return asset;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string full = CardArtCompositorUtility.AssetPathToFullPath(assetFolderPath);
            if (!Directory.Exists(full)) Directory.CreateDirectory(full);
        }

        private static void SetBoolProp(SerializedObject so, string propName, bool val)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.boolValue = val;
        }

        private static void SetFloatProp(SerializedObject so, string propName, float val)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.floatValue = val;
        }

        private static void SetEnumProp(SerializedObject so, string propName, int enumVal)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.enumValueIndex = enumVal;
        }
    }
}
