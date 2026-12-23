using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// End-to-end Phase 5 Builder & Verifier for Island 5 (Solumbra / "solumbra") Creatures & Economy:
    ///   1. Forces glTFast Legacy import on all 14 GLBs in Assets/Zoo_model3d/animation/Island5/
    ///   2. Standardizes PBR materials PER UNIQUE SLOT (preserving dual-mesh textures on Seraphleo,
    ///      Eclipsar, Astrabell & Auremedusa, plus boosting URP Emission on Mat_Auremedusa_PulsarCore!)
    ///   3. Builds Dual Prefabs (Assets/Zoo_model3d/model_anm/ + Assets/Project/Resources/CreatureModels/),
    ///      including 3-bird FlockCompanionAnimator on 04_Triumbra and exact sleepAltitude per species
    ///   4. Upserts 14 AnimalSpeciesData, 14 CardData (PA1 + 2 Legends), SpeciesMappingRegistry,
    ///      CardCatalog (x2), ShopCatalog, and verifies all DetailArt / Portrait / Avatar Sprites
    ///   5. Delegates Economy (20 Raw Resources, 20 ProductionDefs, 12 Recipes S1-S12, 10 Orders)
    ///      to Island5EconomySetupUtility and runs strict end-to-end verification!
    /// </summary>
    public static class Island5CreatureRosterSetupUtility
    {
        private const string IslandId = "solumbra";
        private const string GlbFolder = "Assets/Zoo_model3d/animation/Island5";
        private const string ZooPrefabFolder = "Assets/Zoo_model3d/model_anm";
        private const string ResourcesPrefabFolder = "Assets/Project/Resources/CreatureModels";
        private const string CreatureCardsFolder = "Assets/Data/Cards/Creature";
        private const string SpeciesFolder = "Assets/Data/Species";
        private const string CreatureCardArtFolder = "Assets/Acs/UI Cards/UI Cards/Island5";
        private const string AvatarsFolder = "Assets/Project/Resources/CreatureAvatars";
        private const string DetailArtFolder = "Assets/Acs/Art/UI/Resources/UI/Production/Creatures";
        private const string PortraitsFolder = "Assets/Acs/Art/UI/Resources/UI/Production/Creatures/Portraits";

        private const string RegistryPath = "Assets/Acs/Data/Definitions/SpeciesMappingRegistry.asset";
        private const string SaveCatalogPath = "Assets/Data/Save/CardCatalog.asset";
        private const string ResourcesCatalogPath = "Assets/Project/Resources/CardCatalog.asset";
        private const string ShopCatalogPath = "Assets/Data/Resources/Shop/ShopCatalog.asset";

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
            public readonly float SleepAltitude;
            public readonly float SleepBobAmplitude;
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
            public readonly bool IsFlock;
            public readonly float CompanionScale;
            public readonly Vector3[] CompanionOffsets;
            public readonly bool BoostPulsarCoreEmission;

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
                float sleepAltitude,
                float sleepBobAmplitude,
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
                bool isFlock = false,
                float companionScale = 0.80f,
                Vector3[] companionOffsets = null,
                bool boostPulsarCoreEmission = false)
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
                SleepAltitude = sleepAltitude;
                SleepBobAmplitude = sleepBobAmplitude;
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
                IsFlock = isFlock;
                CompanionScale = companionScale;
                CompanionOffsets = companionOffsets;
                BoostPulsarCoreEmission = boostPulsarCoreEmission;
            }
        }

        // PA1 Same-Phase Dual Affinity Locked (2026-12-23):
        //   - 12 Basic: 4-4-4 Day + 4-4-4 Night
        //   - 2 Legend: Seraphleo (EdenDay only) & Eclipsar (StarwellNight only)
        private static readonly CreatureSpec[] CreatureSpecs =
        {
            new CreatureSpec(
                1, "aurekit", "Aurekit",
                "Tiểu sư tử mặt trời mang chiếc bờm tia nắng vàng rực và đuôi vòng đồng thiên văn rộn ràng trên thảm hoa hồng Eden.",
                BiomeAffinity.EdenDay, BiomeAffinity.MothhavenDay,
                CardRarity.Common, 135, 0, 24, 4,
                AnimalLocomotionType.Ground, false, 0.50f, 0.00f, 0.00f, 0f, 0.64f,
                0.56f, 1.15f, 0.55f, 0.85f, 0.34f, BiomeType.Forest,
                4, "Walk", "Idle"),
            new CreatureSpec(
                2, "ophadove", "Ophadove",
                "Thánh điểu ánh dương khoác bộ lông ngà–hồng đào và dải lụa nắng uốn lượn thanh thoát trên vòm kính màu Eden.",
                BiomeAffinity.EdenDay, BiomeAffinity.StarwellDay,
                CardRarity.Common, 140, 0, 25, 4,
                AnimalLocomotionType.Flying, false, 0.98f, 0.28f, 0.015f, 0f, 0.62f,
                0.45f, 0.90f, 0.55f, 0.95f, 0.34f, BiomeType.Forest,
                3, "Flap", "Glide"),
            new CreatureSpec(
                3, "seraphleo", "Seraphleo",
                "Sư Tử Thần Mặt Trời huyền thoại với bốn cánh kính màu rực rỡ, tia nứt Kintsugi vàng và vòng Nhật Cầu Astrolabe uy nghiêm.",
                BiomeAffinity.EdenDay, BiomeAffinity.None,
                CardRarity.Legend, 0, 120, 45, 24,
                AnimalLocomotionType.Ground, false, 0.60f, 0.00f, 0.00f, 0f, 0.60f,
                0.52f, 1.12f, 0.55f, 0.90f, 0.42f, BiomeType.Forest,
                4, "Walk", "Idle"),
            new CreatureSpec(
                4, "triumbra", "Triumbra",
                "Bộ ba quạ đêm đeo mặt nạ bạc Trăng–Nhật Thực–Sao lượn đồng bộ với đôi cánh sắt rèn phát sáng vàng quanh lầu đèn bóng đêm.",
                BiomeAffinity.EdenNight, BiomeAffinity.StarwellNight,
                CardRarity.Common, 145, 0, 25, 4,
                AnimalLocomotionType.Flying, false, 1.02f, 0.24f, 0.014f, 0f, 0.58f,
                0.45f, 0.90f, 0.55f, 1.00f, 0.36f, BiomeType.Forest,
                3, "Flap", "Glide",
                isFlock: true,
                companionScale: 0.78f,
                companionOffsets: new[]
                {
                    new Vector3(-0.44f, -0.05f, -0.34f),
                    new Vector3(0.44f, 0.04f, -0.30f)
                }),
            new CreatureSpec(
                5, "somnursa", "Somnursa",
                "Gấu đêm mộng mị đội mũ ngủ đầy sao, chậm rãi đi hai chân giữa vườn hoa chuông ánh trăng trước khi cuộn tròn chợp mắt.",
                BiomeAffinity.EdenNight, BiomeAffinity.MothhavenNight,
                CardRarity.Common, 135, 0, 24, 4,
                AnimalLocomotionType.Ground, false, 0.50f, 0.00f, 0.00f, 0f, 0.62f,
                0.44f, 0.88f, 0.50f, 0.80f, 0.36f, BiomeType.Forest,
                4, "Walk", "Idle"),
            new CreatureSpec(
                6, "cocoshell", "Cocoshell",
                "Ốc sên kén vàng đáng yêu với râu mầm dương xỉ xoắn và lớp vỏ tơ vàng nứt ánh đom đóm lấp lánh trên lối mòn cổ tích.",
                BiomeAffinity.MothhavenDay, BiomeAffinity.EdenDay,
                CardRarity.Common, 135, 0, 24, 4,
                AnimalLocomotionType.Ground, false, 0.50f, 0.00f, 0.00f, 0f, 0.62f,
                0.32f, 0.52f, 0.40f, 0.70f, 0.34f, BiomeType.Forest,
                3, "Walk", "Idle"),
            new CreatureSpec(
                7, "aurekirin", "Aurekirin",
                "Kỳ lân rừng kén vàng thanh tao mang bông hoa nắng giữa cổ áo lá ô-liu và những dải lụa hổ phách thướt tha trong nắng sớm.",
                BiomeAffinity.MothhavenDay, BiomeAffinity.StarwellDay,
                CardRarity.Common, 145, 0, 26, 4,
                AnimalLocomotionType.Ground, false, 0.50f, 0.00f, 0.00f, 0f, 0.62f,
                0.60f, 1.28f, 0.55f, 0.90f, 0.38f, BiomeType.Forest,
                5, "Walk", "Idle"),
            new CreatureSpec(
                8, "faeluna", "Faeluna",
                "Tiểu long bướm đêm mang đôi tai cánh bướm ngọc–tím và bốn cánh mắt trăng vàng, nhẹ nhàng hạ bốn chân xuống rêu khi ngủ ngày.",
                BiomeAffinity.MothhavenNight, BiomeAffinity.EdenNight,
                CardRarity.Common, 145, 0, 26, 4,
                AnimalLocomotionType.Flying, false, 0.95f, 0.00f, 0.00f, 0f, 0.66f,
                0.45f, 0.90f, 0.55f, 0.96f, 0.34f, BiomeType.Forest,
                3, "Flap", "Glide"),
            new CreatureSpec(
                9, "bakudrift", "Bakudrift",
                "Bé heo vòi mộng mị nằm bồng bềnh trên gối mây sao tím–ngọc, hạ êm gối mây sát mặt rêu để ngủ ngon suốt ban ngày.",
                BiomeAffinity.MothhavenNight, BiomeAffinity.StarwellNight,
                CardRarity.Common, 140, 0, 25, 4,
                AnimalLocomotionType.Flying, false, 0.86f, 0.00f, 0.00f, 0f, 0.66f,
                0.42f, 0.80f, 0.50f, 0.84f, 0.34f, BiomeType.Forest,
                3, "Flap", "Glide"),
            new CreatureSpec(
                10, "eclipsar", "Eclipsar",
                "Thần Điểu Nhật Thực huyền thoại tung đôi cánh tím thẫm ôm hai Hố Đen vũ trụ và đuôi chuỗi pha trăng trên hồ ngân hà Starwell.",
                BiomeAffinity.StarwellNight, BiomeAffinity.None,
                CardRarity.Legend, 0, 120, 45, 24,
                AnimalLocomotionType.Flying, false, 1.12f, 0.32f, 0.015f, 0f, 0.58f,
                0.48f, 0.95f, 0.55f, 1.02f, 0.42f, BiomeType.Water,
                3, "Flap", "Glide"),
            new CreatureSpec(
                11, "orisun", "Orisun",
                "Hạc giấy vàng thiên văn khắc hải đồ sao với khe gấp phát sáng xanh ngọc lam, lướt nhẹ trên mặt hồ nắng Starwell.",
                BiomeAffinity.StarwellDay, BiomeAffinity.EdenDay,
                CardRarity.Common, 140, 0, 25, 4,
                AnimalLocomotionType.Flying, false, 0.92f, 0.22f, 0.014f, 0f, 0.62f,
                0.45f, 0.90f, 0.55f, 0.96f, 0.34f, BiomeType.Water,
                3, "Flap", "Glide"),
            new CreatureSpec(
                12, "astrabell", "Astrabell",
                "Tinh linh chuông thiên sứ bầu bĩnh trôi giữa hai vòng Astrolabe vàng đính chuông sao rung ngân trên hồ mặt trời.",
                BiomeAffinity.StarwellDay, BiomeAffinity.MothhavenDay,
                CardRarity.Common, 145, 0, 26, 4,
                AnimalLocomotionType.Flying, false, 0.95f, 0.32f, 0.016f, 0f, 0.56f,
                0.42f, 0.84f, 0.50f, 0.86f, 0.34f, BiomeType.Water,
                3, "Flap", "Glide"),
            new CreatureSpec(
                13, "auremedusa", "Auremedusa",
                "Sứa ngân hà vô diện huyền bí xoay lõi Pulsar vàng–ngọc và vành Thổ tinh bạc giữa những dải tua lụa tinh vân rực sáng.",
                BiomeAffinity.StarwellNight, BiomeAffinity.MothhavenNight,
                CardRarity.Common, 145, 0, 26, 4,
                AnimalLocomotionType.Flying, false, 0.96f, 0.32f, 0.016f, 0f, 0.56f,
                0.40f, 0.80f, 0.50f, 0.82f, 0.34f, BiomeType.Water,
                3, "Flap", "Glide",
                boostPulsarCoreEmission: true),
            new CreatureSpec(
                14, "astralevi", "Astralevi",
                "Hải long sao đêm mang vương miện bạc ánh trăng và đuôi quạt đèn lồng sao, bơi lượn mềm mại trong hồ tinh hà Starwell.",
                BiomeAffinity.StarwellNight, BiomeAffinity.EdenNight,
                CardRarity.Common, 145, 0, 26, 4,
                AnimalLocomotionType.Swimming, true, 0.50f, 0.00f, 0.00f, 0f, 0.64f,
                0.45f, 0.85f, 0.72f, 0.80f, 0.36f, BiomeType.Water,
                3, "Swim_Horizontal", "Idle")
        };

        [MenuItem("Tools/LumiWorld/Island 5/Setup Solumbra Creatures & Economy (Phase 5)")]
        public static void SetupCreaturesAndEconomy()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run Island5CreatureRosterSetupUtility in Edit Mode only.");

            var failures = new List<string>();
            EnsureFolder(GlbFolder);
            EnsureFolder(ZooPrefabFolder);
            EnsureFolder(ResourcesPrefabFolder);
            EnsureFolder(CreatureCardsFolder);
            EnsureFolder(SpeciesFolder);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var speciesByKey = new Dictionary<string, AnimalSpeciesData>(StringComparer.OrdinalIgnoreCase);
            var cardByKey = new Dictionary<string, CardData>(StringComparer.OrdinalIgnoreCase);

            // 1. Process all 14 Creatures (GLB -> Dual Prefabs -> Species -> CardData)
            foreach (CreatureSpec spec in CreatureSpecs)
            {
                ProcessCreature(spec, speciesByKey, cardByKey, failures);
            }

            // 2. Wire SpeciesMappingRegistry, CardCatalog x2, ShopCatalog
            UpdateSpeciesMappingRegistry(speciesByKey, cardByKey, failures);

            var all14Cards = CreatureSpecs
                .Select(s => cardByKey.TryGetValue(s.Key, out var c) ? c : null)
                .Where(c => c != null)
                .ToList();

            UpsertCardCatalog(SaveCatalogPath, all14Cards, failures);
            UpsertCardCatalog(ResourcesCatalogPath, all14Cards, failures);
            UpsertShopCatalog(ShopCatalogPath, all14Cards, failures);
            SyncSolumbraLegendsIntoHybridPassiveCatalog(failures);

            // 3. Build & verify all Island 5 Economy (20 Raw, 20 ProductionDefs, 12 Recipes S1-S12, 10 Orders)
            Island5EconomySetupUtility.RebuildEconomy(failures);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 4. Strict Verification Gate
            VerifyAll(failures);

            if (failures.Count > 0)
            {
                string summary = string.Join("\n", failures);
                Debug.LogError($"[Island5Phase5] VERIFICATION FAILED ({failures.Count} issues):\n{summary}");
                throw new InvalidOperationException($"Island 5 Phase 5 Setup failed with {failures.Count} issues.");
            }

            Debug.Log("[Island5Phase5] VERIFIED 100%! 14 Solumbra Creatures (GLB Legacy, Dual Prefabs, Sleep + sleepAltitude, Triumbra 3-bird Flock, Auremedusa PulsarCore Emission, PA1 SpeciesMappingRegistry, CardData, CardCatalog x2, ShopCatalog) + Full Economy (20 Raw, 20 ProdDefs, 12 Recipes S1-S12, 10 Orders) ALL WIRED CLEANLY!");
        }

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

            string cardSpritePath = $"{CreatureCardArtFolder}/{spec.Index:00}_{spec.Name}.png";
            Sprite cardSprite = LoadAndEnsureCardSprite(cardSpritePath, failures);
            EnsureUiSpriteKaiser512($"{AvatarsFolder}/Avatar_{spec.Name}.png", failures);
            EnsureUiSpriteKaiser512($"{DetailArtFolder}/{spec.Name}.png", failures);
            EnsureUiSpriteKaiser512($"{PortraitsFolder}/{spec.Name}.png", failures);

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
                Animation leaderAnim = ConfigureLegacyAnimation(instance, clips, spec);

                // Standardize every unique material slot cleanly (preserving dual-mesh materials + PulsarCore emission!)
                StandardizeInstanceMaterialsPerSlot(instance, spec);

                if (spec.IsFlock && spec.CompanionOffsets != null)
                {
                    for (int i = 0; i < spec.CompanionOffsets.Length; i++)
                    {
                        GameObject companion = PrefabUtility.InstantiatePrefab(glbRoot, instance.transform) as GameObject;
                        if (companion == null)
                            throw new InvalidOperationException($"Failed to instantiate Companion_{i + 1} for '{spec.Name}'.");

                        companion.name = $"Companion_{i + 1}";
                        companion.transform.localPosition = spec.CompanionOffsets[i];
                        companion.transform.localRotation = Quaternion.identity;
                        companion.transform.localScale = Vector3.one * spec.CompanionScale;

                        StripBehaviorsFromCompanion(companion);
                        ConfigureLegacyAnimation(companion, clips, spec, leaderAnim.clip);
                        StandardizeInstanceMaterialsPerSlot(companion, spec);
                    }

                    if (instance.GetComponent<FlockCompanionAnimator>() == null)
                        instance.AddComponent<FlockCompanionAnimator>();
                }

                ConfigureFarmAnimalAI(instance, spec);
                ConfigureAnimalMovementAI(instance, spec);
                ConfigureAnimalVisualEnhancer(instance);

                Bounds b = MeasureAndConfigureRenderers(instance);
                if (logBounds)
                {
                    Debug.Log($"[Island5Phase5] Prefab '{spec.Name}_anm' | Scale={spec.PrefabScale:F2} | Clips={clips.Count} | Loco={spec.Locomotion} | SleepAlt={spec.SleepAltitude:F2}m | Flock={(spec.IsFlock ? 3 : 1)} | Bounds=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2})");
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

        /// <summary>
        /// Standardizes each distinct glTFast material on the creature separately (critical for Island 5's
        /// 4 dual-mesh creatures: Seraphleo, Eclipsar, Astrabell, Auremedusa) so each mesh retains its
        /// own albedo/normal/emissive maps while removing metallic JPEG speckle and preserving clean URP look.
        /// </summary>
        private static void StandardizeInstanceMaterialsPerSlot(GameObject instance, CreatureSpec spec)
        {
            string matFolder = $"{GlbFolder}/Materials";
            EnsureFolder(matFolder);

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            int uniqueIndex = 0;
            var cache = new Dictionary<Material, Material>();

            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;

                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                for (int s = 0; s < mats.Length; s++)
                {
                    Material srcMat = mats[s];
                    if (srcMat == null) continue;

                    if (!cache.TryGetValue(srcMat, out Material cleanMat))
                    {
                        string rawName = string.IsNullOrWhiteSpace(srcMat.name) ? $"Slot{uniqueIndex}" : srcMat.name;
                        string safeName = SanitizeAssetName(rawName);
                        string matFileName = safeName.StartsWith(spec.Name, StringComparison.OrdinalIgnoreCase)
                            ? safeName
                            : $"{spec.Name}_{safeName}";
                        string matPath = $"{matFolder}/{matFileName}.mat";
                        uniqueIndex++;

                        cleanMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (cleanMat == null)
                        {
                            cleanMat = new Material(srcMat) { name = matFileName };
                            AssetDatabase.CreateAsset(cleanMat, matPath);
                        }
                        else
                        {
                            cleanMat.shader = srcMat.shader;
                            cleanMat.CopyPropertiesFromMaterial(srcMat);
                            cleanMat.name = matFileName;
                        }

                        bool isPulsarCore = spec.BoostPulsarCoreEmission &&
                                            (rawName.IndexOf("Pulsar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             r.name.IndexOf("Pulsar", StringComparison.OrdinalIgnoreCase) >= 0);

                        bool isMetallicOrHalo =
                            rawName.IndexOf("Halo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            rawName.IndexOf("Astrolabe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            rawName.IndexOf("Ring", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            r.name.IndexOf("Halo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            r.name.IndexOf("Astrolabe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            string.Equals(spec.Name, "Orisun", StringComparison.OrdinalIgnoreCase);

                        bool isCosmicSatin =
                            isPulsarCore ||
                            string.Equals(spec.Name, "Auremedusa", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(spec.Name, "Astralevi", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(spec.Name, "Faeluna", StringComparison.OrdinalIgnoreCase);

                        if (cleanMat.HasProperty("baseColorFactor")) cleanMat.SetColor("baseColorFactor", Color.white);
                        if (cleanMat.HasProperty("metallicFactor")) cleanMat.SetFloat("metallicFactor", 0f);
                        if (cleanMat.HasProperty("metallicRoughnessTexture")) cleanMat.SetTexture("metallicRoughnessTexture", null);

                        float roughness = isPulsarCore ? 0.45f
                                        : isMetallicOrHalo ? 0.56f
                                        : isCosmicSatin ? 0.70f
                                        : 0.82f;
                        if (cleanMat.HasProperty("roughnessFactor")) cleanMat.SetFloat("roughnessFactor", roughness);

                        if (cleanMat.HasProperty("normalTexture_scale"))
                            cleanMat.SetFloat("normalTexture_scale", CreatureMaterialStandardizerUtility.OptionBMeshyDetailNormalScale);

                        // Tune URP HDR emission for Auremedusa_PulsarCore (retaining its embedded emissiveTexture!)
                        if (isPulsarCore)
                        {
                            Color hdrGlow = new Color(1.65f, 1.50f, 1.28f, 1f);
                            if (cleanMat.HasProperty("emissiveFactor")) cleanMat.SetColor("emissiveFactor", hdrGlow);
                            if (cleanMat.HasProperty("_EmissionColor")) cleanMat.SetColor("_EmissionColor", hdrGlow);
                            cleanMat.EnableKeyword("_EMISSION");
                            cleanMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        }

                        EditorUtility.SetDirty(cleanMat);
                        cache[srcMat] = cleanMat;
                    }

                    if (mats[s] != cleanMat)
                    {
                        mats[s] = cleanMat;
                        changed = true;
                    }
                }

                if (changed)
                {
                    r.sharedMaterials = mats;
                    EditorUtility.SetDirty(r);
                }
            }
        }

        private static string SanitizeAssetName(string raw)
        {
            char[] chars = raw.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
                    chars[i] = '_';
            }
            return new string(chars);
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

        private static void StripBehaviorsFromCompanion(GameObject companion)
        {
            StripNestedAnimationComponents(companion);
            foreach (FarmAnimalAI ai in companion.GetComponentsInChildren<FarmAnimalAI>(true))
                UnityEngine.Object.DestroyImmediate(ai);
            foreach (AnimalMovementAI move in companion.GetComponentsInChildren<AnimalMovementAI>(true))
                UnityEngine.Object.DestroyImmediate(move);
            foreach (AnimalVisualEnhancer enhancer in companion.GetComponentsInChildren<AnimalVisualEnhancer>(true))
                UnityEngine.Object.DestroyImmediate(enhancer);
            foreach (FlockCompanionAnimator flock in companion.GetComponentsInChildren<FlockCompanionAnimator>(true))
                UnityEngine.Object.DestroyImmediate(flock);
            foreach (Collider col in companion.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
        }

        private static Animation ConfigureLegacyAnimation(
            GameObject target,
            List<AnimationClip> clips,
            CreatureSpec spec,
            AnimationClip forcedDefaultClip = null)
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
            anim.clip = forcedDefaultClip
                     ?? clips.Find(c => string.Equals(c.name, defaultName, StringComparison.OrdinalIgnoreCase))
                     ?? clips[0];
            EditorUtility.SetDirty(anim);
            return anim;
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
            SetFloatProp(so, "sleepAltitude", spec.SleepAltitude);
            SetFloatProp(so, "sleepBobbingAmplitude", spec.SleepBobAmplitude);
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
                if (r.transform.parent != null && r.transform.parent.name.StartsWith("Companion_", StringComparison.OrdinalIgnoreCase))
                    continue;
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
                failures.Add($"[Island5Phase5] Missing SpeciesMappingRegistry at '{RegistryPath}'.");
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

        private static void UpsertCardCatalog(string catalogPath, List<CardData> island5Cards, List<string> failures)
        {
            CardCatalog catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(catalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island5Phase5] CardCatalog not found at '{catalogPath}'.");
                return;
            }

            var replaceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in island5Cards)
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
            foreach (CardData c in island5Cards)
            {
                if (c != null && seen.Add(c.EffectiveCardId))
                    rebuilt.Add(c);
            }

            catalog.SetCards(rebuilt);
            EditorUtility.SetDirty(catalog);
        }

        private static void UpsertShopCatalog(string shopCatalogPath, List<CardData> island5Cards, List<string> failures)
        {
            ShopCatalog shop = AssetDatabase.LoadAssetAtPath<ShopCatalog>(shopCatalogPath);
            if (shop == null)
            {
                failures.Add($"[Island5Phase5] ShopCatalog not found at '{shopCatalogPath}'.");
                return;
            }

            var so = new SerializedObject(shop);
            UpsertCardArray(so.FindProperty("cards"), island5Cards);
            UpsertCardArray(so.FindProperty("testCards"), island5Cards);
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

        private static void VerifyAll(List<string> failures)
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
                    bool hasSleep = prefabClips != null && Array.Exists(prefabClips, c => c != null && string.Equals(c.name, "Sleep", StringComparison.OrdinalIgnoreCase));

                    if (anim == null || anim.clip == null || clipCount != spec.ExpectedClips)
                        failures.Add($"Prefab '{spec.Name}_anm' expected {spec.ExpectedClips} clips, found {clipCount}.");
                    if (!hasSleep)
                        failures.Add($"Prefab '{spec.Name}_anm' missing 'Sleep' clip!");
                    if (spec.Locomotion == AnimalLocomotionType.Flying && !hasFlap)
                        failures.Add($"Flying prefab '{spec.Name}_anm' missing 'Flap' clip!");
                    if (spec.Locomotion != AnimalLocomotionType.Flying && hasFlap)
                        failures.Add($"Non-flying prefab '{spec.Name}_anm' must NOT have 'Flap' clip!");

                    if (spec.IsFlock)
                    {
                        var flock = resPrefab.GetComponent<FlockCompanionAnimator>();
                        int companions = 0;
                        foreach (Transform child in resPrefab.transform)
                            if (child.name.StartsWith("Companion_", StringComparison.OrdinalIgnoreCase)) companions++;
                        if (flock == null || companions != 2)
                            failures.Add($"Triumbra flock invalid: flockComp={flock != null}, companions={companions}.");
                    }
                }

                if (registry == null || !registry.TryGetByGddKey(spec.Key, out SpeciesMappingEntry entry) ||
                    entry == null || entry.species != sp || entry.creatureCard != card || !entry.IsActive ||
                    entry.primaryAffinity != spec.PrimaryAffinity || entry.secondaryAffinity != spec.SecondaryAffinity)
                {
                    failures.Add($"SpeciesMappingRegistry invalid for '{spec.Key}'.");
                }

                var resolved = HabitatCreaturePanelStyle.ResolveCreatureData(spec.CardId);
                if (resolved.modelPrefab == null)
                    failures.Add($"HabitatCreaturePanelStyle could not resolve CreatureModels/{spec.Name}_anm.");

                if (LumiWorldUITheme.CreatureDetailArt(spec.Name) == null)
                    failures.Add($"LumiWorldUITheme.CreatureDetailArt('{spec.Name}') returned null.");
                if (LumiWorldUITheme.CreaturePortrait(spec.Name) == null)
                    failures.Add($"LumiWorldUITheme.CreaturePortrait('{spec.Name}') returned null.");
            }

            VerifyCatalogHasSolumbra("SaveCardCatalog", saveCat, failures);
            VerifyCatalogHasSolumbra("ResourcesCardCatalog", resCat, failures);
        }

        private static void VerifyCatalogHasSolumbra(string label, CardCatalog catalog, List<string> failures)
        {
            if (catalog == null || catalog.All == null)
            {
                failures.Add($"Missing or empty {label}.");
                return;
            }
            var ids = new HashSet<string>(catalog.All.Where(c => c != null).Select(c => c.EffectiveCardId), StringComparer.OrdinalIgnoreCase);
            foreach (var spec in CreatureSpecs)
                if (!ids.Contains(spec.CardId))
                    failures.Add($"{label} missing '{spec.CardId}'.");
        }

        private static Sprite LoadAndEnsureCardSprite(string assetPath, List<string> failures)
        {
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }

            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sp == null)
                failures.Add($"[Island5Phase5] Missing Creature Card Sprite at '{assetPath}'.");
            return sp;
        }

        private static void EnsureUiSpriteKaiser512(string assetPath, List<string> failures)
        {
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                if (ti.mipmapFilter != TextureImporterMipFilter.KaiserFilter) { ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter; dirty = true; }
                if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; dirty = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (ti.maxTextureSize > 512) { ti.maxTextureSize = 512; dirty = true; }
                var def = ti.GetDefaultPlatformTextureSettings();
                if (def.maxTextureSize > 512) { def.maxTextureSize = 512; ti.SetPlatformTextureSettings(def); dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }

            if (AssetDatabase.LoadAssetAtPath<Sprite>(assetPath) == null)
                failures.Add($"[Island5Phase5] Missing UI Sprite at '{assetPath}'.");
        }

        private static void SyncSolumbraLegendsIntoHybridPassiveCatalog(List<string> failures)
        {
            const string catalogPath = "Assets/Acs/Data/Resources/HybridPassiveCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<HybridPassiveCatalog>(catalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island5Phase5] Missing HybridPassiveCatalog at '{catalogPath}'.");
                return;
            }
            if (catalog.definitions == null) catalog.definitions = new List<HybridPassiveDefinition>();
            var defaults = HybridPassiveCatalog.CreateDefaultDefinitions();
            foreach (string targetId in new[] { "seraphleo", "eclipsar" })
            {
                var def = defaults.Find(d => d != null && string.Equals(d.speciesId, targetId, StringComparison.OrdinalIgnoreCase));
                if (def == null)
                {
                    failures.Add($"[Island5Phase5] HybridPassiveCatalog default missing '{targetId}'.");
                    continue;
                }
                int idx = catalog.definitions.FindIndex(d => d != null && string.Equals(d.speciesId, targetId, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) catalog.definitions[idx] = def;
                else catalog.definitions.Add(def);
            }
            EditorUtility.SetDirty(catalog);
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

        private static void SetFloatProp(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
        }

        private static void SetBoolProp(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = value;
        }

        private static void SetEnumProp(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.enumValueIndex = value;
        }
    }
}
