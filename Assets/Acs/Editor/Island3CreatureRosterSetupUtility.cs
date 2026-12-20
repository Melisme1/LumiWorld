using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Rebuilds and wires all 16 Island 3 (Ember Dune / desert) Basic Creatures end-to-end:
    ///   - glTFast Legacy animation import settings on Assets/Zoo_model3d/animation/Island3/<Name>_anm.glb
    ///   - 1024x1536 Affinity-crested Creature Card Sprite PNGs (using Sundunes/Savannah/Oasis/Ember badges)
    ///   - Sprite import settings for CreatureAvatars/Avatar_<Name>.png (preserving Codex's Portraits/<Name>.png)
    ///   - Dual Prefab Variants in Assets/Zoo_model3d/model_anm/ & Assets/Project/Resources/CreatureModels/
    ///   - AnimalSpeciesData (Assets/Data/Species/<Name>Species.asset)
    ///   - CardData (Assets/Data/Cards/Creature/<Name>.asset, islandId = "desert")
    ///   - SpeciesMappingRegistry.asset (Active entries with exact Primary/Secondary BiomeAffinity)
    ///   - CardCatalog.asset (Save + Resources) and ShopCatalog.asset (cards + testCards)
    /// </summary>
    public static class Island3CreatureRosterSetupUtility
    {
        private const string GlbFolder = "Assets/Zoo_model3d/animation/Island3";
        private const string ZooPrefabFolder = "Assets/Zoo_model3d/model_anm";
        private const string ResourcesPrefabFolder = "Assets/Project/Resources/CreatureModels";
        private const string SpeciesFolder = "Assets/Data/Species";
        private const string CreatureCardsFolder = "Assets/Data/Cards/Creature";
        private const string CardArtOutFolder = "Assets/Acs/UI Cards/UI Cards/Island3";
        private const string AvatarsFolder = "Assets/Project/Resources/CreatureAvatars";
        private const string RegistryPath = "Assets/Acs/Data/Definitions/SpeciesMappingRegistry.asset";
        private const string SaveCatalogPath = "Assets/Data/Save/CardCatalog.asset";
        private const string ResourcesCatalogPath = "Assets/Project/Resources/CardCatalog.asset";
        private const string ShopCatalogPath = "Assets/Data/Resources/Shop/ShopCatalog.asset";
        private const string IslandId = "desert";

        private static string CleanCardSourceDir =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../docs/art/island3-creatures-cards"));

        private sealed class CreatureSpec
        {
            public readonly int Index;
            public readonly string Key;
            public readonly string Name;
            public readonly EcologicalTemperament Temperament;
            public readonly string Description;
            public readonly BiomeAffinity PrimaryAffinity;
            public readonly BiomeAffinity SecondaryAffinity;
            public readonly AnimalLocomotionType Locomotion;
            public readonly float FlightAltitude;
            public readonly float PrefabScale;
            public readonly float WalkSpeed;
            public readonly float RunSpeed;
            public readonly float FlySpeed;
            public readonly float PersonalRadius;
            public readonly BiomeType FarmBiome;

            public string CardId => "creature_" + Key;

            public CreatureSpec(
                int index,
                string key,
                string name,
                EcologicalTemperament temperament,
                string description,
                BiomeAffinity primaryAffinity,
                BiomeAffinity secondaryAffinity,
                AnimalLocomotionType locomotion,
                float flightAltitude,
                float prefabScale,
                float walkSpeed,
                float runSpeed,
                float flySpeed,
                float personalRadius,
                BiomeType farmBiome)
            {
                Index = index;
                Key = key;
                Name = name;
                Temperament = temperament;
                Description = description;
                PrimaryAffinity = primaryAffinity;
                SecondaryAffinity = secondaryAffinity;
                Locomotion = locomotion;
                FlightAltitude = flightAltitude;
                PrefabScale = prefabScale;
                WalkSpeed = walkSpeed;
                RunSpeed = runSpeed;
                FlySpeed = flySpeed;
                PersonalRadius = personalRadius;
                FarmBiome = farmBiome;
            }
        }

        private static readonly CreatureSpec[] Specs =
        {
            // Biome 1: Sundunes (4)
            new CreatureSpec(
                1, "sparkrunner", "Sparkrunner", EcologicalTemperament.Passive,
                "Chim chạy đất sa mạc mang mào tia chớp điện lam-vàng, băng qua cồn cát với tốc độ chớp nhoáng.",
                BiomeAffinity.Sundunes, BiomeAffinity.Savannah,
                AnimalLocomotionType.Ground, 0.50f, 0.60f, 0.65f, 1.35f, 0.90f, 0.34f, BiomeType.Mountain),
            new CreatureSpec(
                2, "gildscarab", "Gildscarab", EcologicalTemperament.Passive,
                "Bọ cánh cứng hoàng kim lấp lánh như bảo vật cổ đại, lơ lửng trên cát nóng với viên hổ phách phát quang.",
                BiomeAffinity.Sundunes, BiomeAffinity.None,
                AnimalLocomotionType.Flying, 0.72f, 0.65f, 0.50f, 0.95f, 0.85f, 0.32f, BiomeType.Mountain),
            new CreatureSpec(
                3, "agavethorn", "Agavethorn", EcologicalTemperament.Aggressive,
                "Thằn lằn gai xương rồng nở đóa hoa nắng trên lưng, săn mồi kiên nhẫn giữa cồn cát khô cằn.",
                BiomeAffinity.Sundunes, BiomeAffinity.None,
                AnimalLocomotionType.Ground, 0.50f, 0.62f, 0.45f, 0.95f, 0.85f, 0.34f, BiomeType.Mountain),
            new CreatureSpec(
                4, "ambersting", "Ambersting", EcologicalTemperament.Aggressive,
                "Bọ cạp hổ phách trong suốt ánh quang học, giương cặp càng pha lê và chiếc đuôi rực lửa canh giữ sa mạc.",
                BiomeAffinity.Sundunes, BiomeAffinity.Ember,
                AnimalLocomotionType.Ground, 0.50f, 0.62f, 0.50f, 1.00f, 0.85f, 0.36f, BiomeType.Mountain),

            // Biome 2: Savannah (4)
            new CreatureSpec(
                5, "mesamoth", "Mesamoth", EcologicalTemperament.Passive,
                "Voi ma mút thảo nguyên khoác bộ lông nâu cam rực nắng và cặp ngà cong oai vệ đầy hiền hòa.",
                BiomeAffinity.Savannah, BiomeAffinity.None,
                AnimalLocomotionType.Ground, 0.50f, 0.60f, 0.42f, 0.85f, 0.85f, 0.44f, BiomeType.Forest),
            new CreatureSpec(
                6, "pyrosable", "Pyrosable", EcologicalTemperament.Passive,
                "Linh dương đen thảo nguyên với cặp sừng đá núi lửa uốn cong và bờm lửa rực rỡ khi phi nước đại.",
                BiomeAffinity.Savannah, BiomeAffinity.Ember,
                AnimalLocomotionType.Ground, 0.50f, 0.60f, 0.60f, 1.25f, 0.90f, 0.36f, BiomeType.Forest),
            new CreatureSpec(
                7, "sunquill", "Sunquill", EcologicalTemperament.Aggressive,
                "Chim thư ký đội vương miện lông pha lê vàng cam kiêu hãnh, rảo những bước chân dài săn mồi trên đồng cỏ.",
                BiomeAffinity.Savannah, BiomeAffinity.None,
                AnimalLocomotionType.Ground, 0.50f, 0.60f, 0.58f, 1.18f, 0.90f, 0.35f, BiomeType.Forest),
            new CreatureSpec(
                8, "floradiloph", "Floradiloph", EcologicalTemperament.Aggressive,
                "Khủng long diềm hoa nhiệt đới rực rỡ sắc hồng-lục, xòe vòng cổ cánh hoa mỗi khi cảnh giác.",
                BiomeAffinity.Savannah, BiomeAffinity.Oasis,
                AnimalLocomotionType.Ground, 0.50f, 0.60f, 0.58f, 1.22f, 0.90f, 0.35f, BiomeType.FlowerValley),

            // Biome 3: Oasis (4)
            new CreatureSpec(
                9, "prismfin", "Prismfin", EcologicalTemperament.Passive,
                "Cá chuồn pha lê sở hữu đôi vây cánh ngũ sắc trong suốt, lướt nhẹ trên mặt nước ngọc lam ốc đảo.",
                BiomeAffinity.Oasis, BiomeAffinity.None,
                AnimalLocomotionType.Flying, 0.68f, 0.68f, 0.50f, 0.95f, 0.92f, 0.32f, BiomeType.Water),
            new CreatureSpec(
                10, "vapormel", "Vapormel", EcologicalTemperament.Passive,
                "Lạc đà ốc đảo hiền lành mang hai bầu nước ngọc lam bốc hơi mát dịu trên lưng.",
                BiomeAffinity.Oasis, BiomeAffinity.Sundunes,
                AnimalLocomotionType.Ground, 0.50f, 0.60f, 0.48f, 0.95f, 0.85f, 0.40f, BiomeType.Water),
            new CreatureSpec(
                11, "miraray", "Miraray", EcologicalTemperament.Aggressive,
                "Cá đuối ảo ảnh mang vẻ đẹp opal trong suốt, uốn lượn lơ lửng như bóng ma lấp lánh giữa ốc đảo.",
                BiomeAffinity.Oasis, BiomeAffinity.None,
                AnimalLocomotionType.Flying, 0.88f, 0.62f, 0.50f, 0.95f, 0.88f, 0.36f, BiomeType.Water),
            new CreatureSpec(
                12, "miragelynx", "Miragelynx", EcologicalTemperament.Aggressive,
                "Linh miêu ảo ảnh đôi tai dài gắn chùm tinh thể lam ngọc và chiếc đuôi pha lê cong đầy linh hoạt.",
                BiomeAffinity.Oasis, BiomeAffinity.Sundunes,
                AnimalLocomotionType.Ground, 0.50f, 0.60f, 0.62f, 1.30f, 0.90f, 0.35f, BiomeType.FlowerValley),

            // Biome 4: Ember (4)
            new CreatureSpec(
                13, "cinderlotl", "Cinderlotl", EcologicalTemperament.Passive,
                "Kỳ nhông dung nham hiền hòa với đôi mang rực sáng và chiếc đuôi lửa uốn cong ấm áp.",
                BiomeAffinity.Ember, BiomeAffinity.None,
                AnimalLocomotionType.Ground, 0.50f, 0.62f, 0.48f, 0.95f, 0.85f, 0.34f, BiomeType.Mountain),
            new CreatureSpec(
                14, "ashplume", "Ashplume", EcologicalTemperament.Passive,
                "Hồng hạc khói nhiệt bồng bềnh sắc hồng tro, ung dung dạo bước bên các hồ suối khoáng núi lửa.",
                BiomeAffinity.Ember, BiomeAffinity.Oasis,
                AnimalLocomotionType.Ground, 0.50f, 0.60f, 0.52f, 1.05f, 0.85f, 0.35f, BiomeType.Water),
            new CreatureSpec(
                15, "calderoise", "Calderoise", EcologicalTemperament.Aggressive,
                "Rùa dung nham khoác lớp mai bazan nứt rực dòng magma đỏ cam, vững chãi như pháo đài di động.",
                BiomeAffinity.Ember, BiomeAffinity.None,
                AnimalLocomotionType.Ground, 0.50f, 0.62f, 0.38f, 0.72f, 0.80f, 0.42f, BiomeType.Mountain),
            new CreatureSpec(
                16, "pyrohawk", "Pyrohawk", EcologicalTemperament.Aggressive,
                "Diều hâu lửa khoác giáp đá núi lửa, mỗi nhịp đập cánh bùng lên luồng lửa rực rỡ trên bầu trời bazan.",
                BiomeAffinity.Ember, BiomeAffinity.Savannah,
                AnimalLocomotionType.Flying, 1.35f, 0.65f, 0.55f, 1.05f, 1.10f, 0.38f, BiomeType.Mountain)
        };

        [MenuItem("Tools/LumiWorld/Island 3/Update Ecological Temperaments Only")]
        public static void UpdateEcologicalTemperaments()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Update species in Edit Mode only.");

            var registry = AssetDatabase.LoadAssetAtPath<SpeciesMappingRegistry>(RegistryPath);
            if (registry == null) throw new FileNotFoundException(RegistryPath);
            // Validate the entire roster before touching any assets.
            var targets = new List<(CreatureSpec spec, SpeciesMappingEntry entry)>();
            foreach (var spec in Specs)
            {
                var species = AssetDatabase.LoadAssetAtPath<AnimalSpeciesData>($"{SpeciesFolder}/{spec.Name}Species.asset");
                var entry = registry.entries.Find(e => e != null && e.gddKey == spec.Key);
                if (species == null || species.speciesID != spec.Key || entry == null || entry.species != species)
                    throw new InvalidOperationException($"Missing or mismatched species mapping for {spec.Name}.");
                targets.Add((spec, entry));
            }

            bool registryChanged = false;
            foreach (var (spec, entry) in targets)
            {
                if (entry.species.ecologicalTemperament != spec.Temperament)
                {
                    entry.species.ecologicalTemperament = spec.Temperament;
                    EditorUtility.SetDirty(entry.species);
                    AssetDatabase.SaveAssetIfDirty(entry.species);
                }
                if (entry.ecologicalTemperament == spec.Temperament) continue;
                entry.ecologicalTemperament = spec.Temperament;
                registryChanged = true;
            }
            if (registryChanged)
            {
                EditorUtility.SetDirty(registry);
                AssetDatabase.SaveAssetIfDirty(registry);
            }
            Debug.Log($"Verified ecological temperaments for {targets.Count} species.");
        }

        [MenuItem("Tools/LumiWorld/Island 3/Rebuild All 16 Island 3 Creatures (Prefabs, Cards, Species, Catalogs)")]
        public static void RebuildAll()
        {
            var failures = new List<string>();
            var speciesByKey = new Dictionary<string, AnimalSpeciesData>(StringComparer.OrdinalIgnoreCase);
            var cardByKey = new Dictionary<string, CardData>(StringComparer.OrdinalIgnoreCase);

            EnsureAssetFolder(ZooPrefabFolder);
            EnsureAssetFolder(ResourcesPrefabFolder);
            EnsureAssetFolder(SpeciesFolder);
            EnsureAssetFolder(CreatureCardsFolder);
            EnsureAssetFolder(CardArtOutFolder);
            EnsureAssetFolder(AvatarsFolder);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (CreatureSpec spec in Specs)
            {
                try
                {
                    ProcessCreature(spec, speciesByKey, cardByKey);
                }
                catch (Exception ex)
                {
                    string msg = $"[Island3Setup] Failed processing '{spec.Name}': {ex}";
                    Debug.LogError(msg);
                    failures.Add(msg);
                }
            }

            UpdateSpeciesMappingRegistry(speciesByKey, cardByKey);
            UpsertCardCatalog(SaveCatalogPath, cardByKey, failures);
            UpsertCardCatalog(ResourcesCatalogPath, cardByKey, failures);
            UpsertShopCatalog(ShopCatalogPath, cardByKey, failures);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            RunVerification(failures);
        }

        public static void RebuildAllFromBatch()
        {
            RebuildAll();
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
            Dictionary<string, CardData> cardByKey)
        {
            string glbPath = $"{GlbFolder}/{spec.Name}_anm.glb";
            EnsureLegacyImport(glbPath);

            GameObject glbRoot = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (glbRoot == null)
                throw new InvalidOperationException($"Missing GLB root prefab at '{glbPath}'.");

            List<AnimationClip> clips = LoadGlbAnimationClips(glbPath);
            if (clips.Count == 0)
                throw new InvalidOperationException($"No AnimationClip sub-assets found inside '{glbPath}'.");

            Sprite cardSprite = CompositeAndConfigureCardSprite(spec);
            EnsureAvatarSpriteSettings(spec);

            string zooPrefabPath = $"{ZooPrefabFolder}/{spec.Name}_anm.prefab";
            string resourcesPrefabPath = $"{ResourcesPrefabFolder}/{spec.Name}_anm.prefab";

            BuildPrefabVariant(spec, glbRoot, clips, zooPrefabPath, logBounds: false);
            GameObject resourcesPrefab = BuildPrefabVariant(spec, glbRoot, clips, resourcesPrefabPath, logBounds: true);

            AnimalSpeciesData speciesAsset = UpsertSpeciesData(spec);
            CardData cardAsset = UpsertCardData(spec, cardSprite, resourcesPrefab, speciesAsset);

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

        private static Sprite CompositeAndConfigureCardSprite(CreatureSpec spec)
        {
            string cleanPath = Path.Combine(CleanCardSourceDir, $"{spec.Index:00}_{spec.Name}_clean.png");
            if (!File.Exists(cleanPath))
                throw new FileNotFoundException($"Clean Island 3 card art missing at '{cleanPath}'.");

            Texture2D raw = CardArtCompositorUtility.LoadRawImageFile(cleanPath);
            if (raw == null)
                throw new InvalidOperationException($"Failed to decode clean art '{cleanPath}'.");

            Texture2D composed = null;
            try
            {
                var affinities = new List<string> { spec.PrimaryAffinity.ToString() };
                if (spec.SecondaryAffinity != BiomeAffinity.None)
                    affinities.Add(spec.SecondaryAffinity.ToString());

                composed = CardArtCompositorUtility.CompositeCard(
                    raw,
                    affinities,
                    CardRarity.Common,
                    applyRarityFrame: false,
                    wetAquaHairline: false,
                    previewTerraformArrows: false);

                string outAssetPath = $"{CardArtOutFolder}/{spec.Index:00}_{spec.Name}.png";
                Sprite sp = CardArtCompositorUtility.ExportPngAndConfigureSprite(composed, outAssetPath);
                if (sp == null)
                    throw new InvalidOperationException($"ExportPngAndConfigureSprite returned null for '{outAssetPath}'.");
                return sp;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(raw);
                if (composed != null) UnityEngine.Object.DestroyImmediate(composed);
            }
        }

        private static void EnsureAvatarSpriteSettings(CreatureSpec spec)
        {
            string avatarPath = $"{AvatarsFolder}/Avatar_{spec.Name}.png";
            if (!File.Exists(CardArtCompositorUtility.AssetPathToFullPath(avatarPath))) return;

            AssetDatabase.ImportAsset(avatarPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(avatarPath) is TextureImporter importer)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
                if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
                if (changed) importer.SaveAndReimport();
            }
        }

        private static GameObject BuildPrefabVariant(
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
                ConfigureLegacyAnimation(instance, clips, spec.Locomotion);
                ConfigureFarmAnimalAI(instance, spec);
                ConfigureAnimalMovementAI(instance, spec);
                ConfigureAnimalVisualEnhancer(instance);
                CreatureMaterialStandardizerUtility.ApplyCleanMaterialToInstance(
                    instance,
                    $"{GlbFolder}/{spec.Name}_anm.glb",
                    spec.Name,
                    CreatureMaterialStandardizerUtility.OptionBMeshyDetailNormalScale);

                Bounds b = MeasureAndConfigureRenderers(instance);
                if (logBounds)
                {
                    Debug.Log($"[Island3Setup] Prefab '{spec.Name}_anm' | Scale={spec.PrefabScale:F2} | Clips={clips.Count} | Loco={spec.Locomotion} | Bounds(W,H,L)=({b.size.x:F3}, {b.size.y:F3}, {b.size.z:F3})");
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

        private static void ConfigureLegacyAnimation(GameObject target, List<AnimationClip> clips, AnimalLocomotionType locomotion)
        {
            Animation anim = target.GetComponent<Animation>();
            if (anim == null) anim = target.AddComponent<Animation>();

            anim.playAutomatically = true;
            anim.wrapMode = WrapMode.Loop;
            anim.cullingType = AnimationCullingType.AlwaysAnimate;

            if (clips.Count == 0 || clips.Exists(c => !c.legacy))
                throw new InvalidOperationException($"'{target.name}' requires Legacy animation clips.");

            string defaultName = locomotion == AnimalLocomotionType.Flying ? "Flap" : "Idle";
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
            ai.isAquatic = false;
            ai.isFlying = spec.Locomotion == AnimalLocomotionType.Flying;
            ai.flightAltitude = spec.FlightAltitude;
            ai.moveAnimName = spec.Locomotion == AnimalLocomotionType.Flying ? "Flap" : "Walk";
            ai.idleAnimName = spec.Locomotion == AnimalLocomotionType.Flying ? "Glide" : "Idle";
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
            SetFloatProp(so, "swimSpeed", 0.65f);
            SetFloatProp(so, "flySpeed", spec.FlySpeed);
            SetEnumProp(so, "locomotionType", (int)spec.Locomotion);
            SetBoolProp(so, "autoDetectFlying", false);
            SetFloatProp(so, "flightAltitude", spec.FlightAltitude);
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
                if (r is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = true;

                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }
            return combined;
        }

        private static AnimalSpeciesData UpsertSpeciesData(CreatureSpec spec)
        {
            string assetPath = $"{SpeciesFolder}/{spec.Name}Species.asset";
            AnimalSpeciesData species = AssetDatabase.LoadAssetAtPath<AnimalSpeciesData>(assetPath);
            if (species == null)
            {
                species = ScriptableObject.CreateInstance<AnimalSpeciesData>();
                AssetDatabase.CreateAsset(species, assetPath);
            }

            species.speciesID = spec.Key;
            species.speciesName = spec.Name;
            species.ecologicalTemperament = spec.Temperament;
            species.description = spec.Description;
            species.locomotionType = spec.Locomotion;
            species.baseWalkSpeed = spec.WalkSpeed;
            species.baseRunSpeed = spec.RunSpeed;
            species.flightAltitude = spec.FlightAltitude;
            species.personalRadius = spec.PersonalRadius;
            species.yOffset = 0f;
            species.baseResourceAmount = 1;
            species.baseProductionInterval = 25f;

            EditorUtility.SetDirty(species);
            return species;
        }

        private static CardData UpsertCardData(
            CreatureSpec spec,
            Sprite cardSprite,
            GameObject resourcesPrefab,
            AnimalSpeciesData speciesAsset)
        {
            string assetPath = $"{CreatureCardsFolder}/{spec.Name}.asset";
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(assetPath);
            if (card == null)
            {
                card = ScriptableObject.CreateInstance<CardData>();
                AssetDatabase.CreateAsset(card, assetPath);
            }

            card.cardID = spec.CardId;
            card.cardName = spec.Name;
            card.cardImage = cardSprite;
            card.cardType = CardType.Creature;
            card.rarity = CardRarity.Common;
            card.islandId = IslandId;
            card.sharedAcrossRainIslands = false;
            card.reusable = false;
            card.baseScore = 3;
            card.alwaysBaseScore = false;
            card.shopPrice = 100;
            card.placementFee = 20;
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
            Dictionary<string, CardData> cardByKey)
        {
            SpeciesMappingRegistry registry = AssetDatabase.LoadAssetAtPath<SpeciesMappingRegistry>(RegistryPath);
            if (registry == null)
                throw new InvalidOperationException($"Missing SpeciesMappingRegistry at '{RegistryPath}'.");

            if (registry.entries == null) registry.entries = new List<SpeciesMappingEntry>();

            foreach (CreatureSpec spec in Specs)
            {
                SpeciesMappingEntry entry = null;
                for (int i = 0; i < registry.entries.Count; i++)
                {
                    SpeciesMappingEntry candidate = registry.entries[i];
                    if (candidate != null && string.Equals(candidate.gddKey, spec.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        entry = candidate;
                        break;
                    }
                }

                if (entry == null)
                {
                    entry = new SpeciesMappingEntry();
                    registry.entries.Add(entry);
                }

                entry.gddKey = spec.Key;
                entry.displayName = spec.Name;
                entry.ecologicalTemperament = spec.Temperament;
                entry.species = speciesByKey[spec.Key];
                entry.creatureCard = cardByKey[spec.Key];
                entry.primaryAffinity = spec.PrimaryAffinity;
                entry.secondaryAffinity = spec.SecondaryAffinity;
                entry.tertiaryAffinity = BiomeAffinity.None;
                entry.integrationStatus = SpeciesIntegrationStatus.Active;
            }

            EditorUtility.SetDirty(registry);
        }

        private static void UpsertCardCatalog(
            string catalogPath,
            Dictionary<string, CardData> island3CardsByKey,
            List<string> failures)
        {
            CardCatalog catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(catalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island3Setup] CardCatalog not found at '{catalogPath}'.");
                return;
            }

            var rebuilt = new List<CardData>();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (catalog.All != null)
            {
                for (int i = 0; i < catalog.All.Count; i++)
                {
                    CardData existing = catalog.All[i];
                    if (existing == null) continue;

                    string effId = existing.EffectiveCardId;
                    if (IsIsland3CreatureId(effId)) continue;

                    if (seenIds.Add(effId))
                        rebuilt.Add(existing);
                }
            }

            foreach (CreatureSpec spec in Specs)
            {
                if (!island3CardsByKey.TryGetValue(spec.Key, out CardData card) || card == null)
                {
                    failures.Add($"[Island3Setup] Missing CardData for '{spec.Name}' when updating '{catalogPath}'.");
                    continue;
                }
                if (seenIds.Add(card.EffectiveCardId))
                    rebuilt.Add(card);
            }

            catalog.SetCards(rebuilt);
            EditorUtility.SetDirty(catalog);
        }

        private static void UpsertShopCatalog(
            string shopCatalogPath,
            Dictionary<string, CardData> island3CardsByKey,
            List<string> failures)
        {
            ShopCatalog shop = AssetDatabase.LoadAssetAtPath<ShopCatalog>(shopCatalogPath);
            if (shop == null)
            {
                failures.Add($"[Island3Setup] ShopCatalog not found at '{shopCatalogPath}'.");
                return;
            }

            var so = new SerializedObject(shop);
            UpsertCardArrayProperty(so.FindProperty("cards"), island3CardsByKey);
            UpsertCardArrayProperty(so.FindProperty("testCards"), island3CardsByKey);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(shop);
        }

        private static void UpsertCardArrayProperty(SerializedProperty prop, Dictionary<string, CardData> island3CardsByKey)
        {
            if (prop == null || !prop.isArray) return;

            var kept = new List<CardData>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < prop.arraySize; i++)
            {
                var c = prop.GetArrayElementAtIndex(i).objectReferenceValue as CardData;
                if (c == null) continue;
                string effId = c.EffectiveCardId;
                if (IsIsland3CreatureId(effId)) continue;
                if (seen.Add(effId)) kept.Add(c);
            }

            foreach (CreatureSpec spec in Specs)
            {
                if (island3CardsByKey.TryGetValue(spec.Key, out CardData card) && card != null && seen.Add(card.EffectiveCardId))
                    kept.Add(card);
            }

            prop.arraySize = kept.Count;
            for (int i = 0; i < kept.Count; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = kept[i];
        }

        private static bool IsIsland3CreatureId(string effectiveId)
        {
            if (string.IsNullOrEmpty(effectiveId)) return false;
            foreach (CreatureSpec spec in Specs)
            {
                if (string.Equals(effectiveId, spec.CardId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(effectiveId, spec.Key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(effectiveId, spec.Name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static void RunVerification(List<string> failures)
        {
            SpeciesMappingRegistry registry = AssetDatabase.LoadAssetAtPath<SpeciesMappingRegistry>(RegistryPath);
            CardCatalog saveCat = AssetDatabase.LoadAssetAtPath<CardCatalog>(SaveCatalogPath);
            CardCatalog resCat = AssetDatabase.LoadAssetAtPath<CardCatalog>(ResourcesCatalogPath);
            ShopCatalog shopCat = AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);

            foreach (CreatureSpec spec in Specs)
            {
                string zooPath = $"{ZooPrefabFolder}/{spec.Name}_anm.prefab";
                string resPath = $"{ResourcesPrefabFolder}/{spec.Name}_anm.prefab";
                string cardPath = $"{CreatureCardsFolder}/{spec.Name}.asset";
                string speciesPath = $"{SpeciesFolder}/{spec.Name}Species.asset";

                GameObject zooPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(zooPath);
                GameObject resPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(resPath);
                CardData card = AssetDatabase.LoadAssetAtPath<CardData>(cardPath);
                AnimalSpeciesData sp = AssetDatabase.LoadAssetAtPath<AnimalSpeciesData>(speciesPath);

                if (zooPrefab == null) failures.Add($"Missing Zoo prefab: {zooPath}");
                if (resPrefab == null) failures.Add($"Missing Resources prefab: {resPath}");
                if (card == null) failures.Add($"Missing CardData: {cardPath}");
                if (sp == null) failures.Add($"Missing AnimalSpeciesData: {speciesPath}");

                if (resPrefab != null)
                {
                    Animation anim = resPrefab.GetComponent<Animation>();
                    if (anim == null || anim.clip == null || anim.GetClipCount() == 0)
                        failures.Add($"Prefab '{spec.Name}_anm' missing Legacy Animation or clips.");

                    int expectedClips = spec.Locomotion == AnimalLocomotionType.Flying ? 2 : 4;
                    if (anim != null && anim.GetClipCount() != expectedClips)
                        failures.Add($"Prefab '{spec.Name}_anm' expected {expectedClips} clips, found {anim.GetClipCount()}.");

                    if (spec.Locomotion == AnimalLocomotionType.Flying && anim != null && anim.GetClip("Flap") == null)
                        failures.Add($"Flying prefab '{spec.Name}_anm' missing 'Flap' clip!");
                }

                if (card != null)
                {
                    if (card.prefabToPlace != resPrefab) failures.Add($"Card '{spec.Name}' prefabToPlace mismatch.");
                    if (card.animalSpeciesData != sp) failures.Add($"Card '{spec.Name}' animalSpeciesData mismatch.");
                    if (card.cardImage == null) failures.Add($"Card '{spec.Name}' missing cardImage.");
                    if (!string.Equals(card.islandId, IslandId, StringComparison.OrdinalIgnoreCase))
                        failures.Add($"Card '{spec.Name}' islandId '{card.islandId}' != '{IslandId}'.");
                }

                if (registry == null || !registry.TryGetByGddKey(spec.Key, out SpeciesMappingEntry entry) ||
                    entry == null || entry.species != sp || entry.creatureCard != card || !entry.IsActive ||
                    entry.primaryAffinity != spec.PrimaryAffinity || entry.secondaryAffinity != spec.SecondaryAffinity)
                {
                    failures.Add($"SpeciesMappingRegistry invalid for '{spec.Key}'.");
                }

                // Verify Resources.Load runtime resolution parity
                var resolved = HabitatCreaturePanelStyle.ResolveCreatureData(spec.CardId);
                if (resolved.modelPrefab == null)
                    failures.Add($"HabitatCreaturePanelStyle could not load Resources/CreatureModels/{spec.Name}_anm.");
            }

            VerifyCatalogContainsAll("SaveCardCatalog", saveCat, failures);
            VerifyCatalogContainsAll("ResourcesCardCatalog", resCat, failures);

            if (failures.Count > 0)
            {
                string summary = string.Join("\n", failures);
                Debug.LogError($"[Island3Setup] VERIFICATION FAILED ({failures.Count} issues):\n{summary}");
                throw new InvalidOperationException($"Island3CreatureRosterSetupUtility failed with {failures.Count} issue(s).");
            }

            Debug.Log($"[Island3Setup] VERIFIED ALL 16 ISLAND 3 CREATURES CLEANLY! SaveCatalog={saveCat?.All?.Count ?? 0}, ResourcesCatalog={resCat?.All?.Count ?? 0}, Registry={registry?.entries?.Count ?? 0}, Shop={shopCat != null}.");
        }

        private static void VerifyCatalogContainsAll(string label, CardCatalog catalog, List<string> failures)
        {
            if (catalog == null || catalog.All == null)
            {
                failures.Add($"{label} is null.");
                return;
            }
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (CardData c in catalog.All)
            {
                if (c == null) continue;
                if (!ids.Add(c.EffectiveCardId))
                    failures.Add($"{label} duplicate cardID '{c.EffectiveCardId}'.");
            }
            foreach (CreatureSpec spec in Specs)
            {
                if (!ids.Contains(spec.CardId))
                    failures.Add($"{label} missing '{spec.CardId}'.");
            }
        }

        [MenuItem("LumiWorld/Island 3/Ensure & Verify UI Emblems + Badges")]
        public static void EnsureAndVerifyIsland3UIAssets()
        {
            var spritePaths = new List<string>
            {
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-08.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-09.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-10.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-11.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/I-03.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Glyphs/I-03.png",
                "Assets/Project/Resources/HabitatBadges/Sundunes.png",
                "Assets/Project/Resources/HabitatBadges/Savannah.png",
                "Assets/Project/Resources/HabitatBadges/Oasis.png",
                "Assets/Project/Resources/HabitatBadges/Ember.png",
                "Assets/Project/Resources/UI_Icon_card/Sundunes.png",
                "Assets/Project/Resources/UI_Icon_card/Savannah.png",
                "Assets/Project/Resources/UI_Icon_card/Oasis.png",
                "Assets/Project/Resources/UI_Icon_card/Ember.png",
            };
            foreach (CreatureSpec spec in Specs)
            {
                spritePaths.Add($"Assets/Acs/Art/UI/Resources/UI/Production/Creatures/{spec.Name}.png");
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            int configured = 0;
            foreach (string path in spritePaths)
            {
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null)
                    throw new InvalidOperationException($"Missing expected Island 3 UI texture at '{path}'.");

                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (ti.maxTextureSize < 512) { ti.maxTextureSize = 512; dirty = true; }
                if (dirty)
                {
                    ti.SaveAndReimport();
                    configured++;
                }
            }

            var failures = new List<string>();
            void Check(string label, Sprite s, string expectedNamePart = null)
            {
                if (s == null) failures.Add($"NULL Sprite: {label}");
                else if (!string.IsNullOrEmpty(expectedNamePart) && !s.name.Contains(expectedNamePart))
                    failures.Add($"Wrong Sprite for {label}: got '{s.name}', expected '{expectedNamePart}'");
            }

            Check("BiomeEmblem(Sundunes)", LumiWorldUITheme.BiomeEmblem("Sundunes"), "B-08");
            Check("BiomeEmblem(Savannah)", LumiWorldUITheme.BiomeEmblem("Savannah"), "B-09");
            Check("BiomeEmblem(Oasis)", LumiWorldUITheme.BiomeEmblem("Oasis"), "B-10");
            Check("BiomeEmblem(Ember)", LumiWorldUITheme.BiomeEmblem("Ember"), "B-11");
            Check("Art/I-03", Resources.Load<Sprite>("UI/Production/Art/I-03"), "I-03");
            Check("Glyphs/I-03", Resources.Load<Sprite>("UI/Production/Glyphs/I-03"), "I-03");
            Sprite glyphDesert = LumiWorldUITheme.IslandGlyph("desert");
            Sprite glyphEmberDune = LumiWorldUITheme.IslandGlyph("Ember Dune");
            Sprite glyphStarter = LumiWorldUITheme.IslandGlyph("starter");
            Sprite glyphWet = LumiWorldUITheme.IslandGlyph("wet");
            Check("IslandGlyph(desert)", glyphDesert);
            Check("IslandGlyph(Ember Dune)", glyphEmberDune);
            if (glyphDesert == glyphStarter || glyphDesert == glyphWet)
                failures.Add("IslandGlyph(desert) fell back to Starter/Wet glyph instead of I-03!");
            if (glyphEmberDune != glyphDesert)
                failures.Add("IslandGlyph(Ember Dune) did not match IslandGlyph(desert)!");

            foreach (string biome in new[] { "Sundunes", "Savannah", "Oasis", "Ember" })
            {
                Check($"HabitatBadges/{biome}", Resources.Load<Sprite>($"HabitatBadges/{biome}"));
                Check($"UI_Icon_card/{biome}", Resources.Load<Sprite>($"UI_Icon_card/{biome}"));
            }
            foreach (CreatureSpec spec in Specs)
            {
                Check($"CreatureDetailArt({spec.Name})", LumiWorldUITheme.CreatureDetailArt(spec.Name));
                Check($"CreaturePortrait({spec.Name})", LumiWorldUITheme.CreaturePortrait(spec.Name));
            }

            if (failures.Count > 0)
            {
                throw new InvalidOperationException($"[Island3UI] Verification failed ({failures.Count}):\n" + string.Join("\n", failures));
            }

            Debug.Log($"[Island3UI] VERIFIED ALL ISLAND 3 UI EMBLEMS, GLYPHS, BADGES & CREATURE CUTOUTS CLEANLY! Reimported={configured}/{spritePaths.Count}");
        }

        private static void EnsureAssetFolder(string folderAssetPath)
        {
            string full = CardArtCompositorUtility.AssetPathToFullPath(folderAssetPath);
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
