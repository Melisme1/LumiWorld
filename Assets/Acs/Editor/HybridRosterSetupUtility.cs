using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Rebuilds and wires all 12 authorized Hybrid Creatures across GLB import settings,
    /// 2D Affinity-crested Card PNGs, Sprite importers, dual Prefab Variants (including
    /// 3-entity Flock rigs for Florawisp and Koipetal), AnimalSpeciesData, CardData,
    /// SpeciesMappingRegistry, and both CardCatalog assets.
    /// </summary>
    public static class HybridRosterSetupUtility
    {
        private const string GlbFolder = "Assets/Zoo_model3d/animation/Hybrids";
        private const string ZooPrefabFolder = "Assets/Zoo_model3d/model_anm";
        private const string ResourcesPrefabFolder = "Assets/Project/Resources/CreatureModels";
        private const string SpeciesFolder = "Assets/Data/Species";
        private const string ResourcesCardsFolder = "Assets/Project/Resources/Cards";
        private const string BreedingCardsArtFolder = "Assets/Project/Resources/UI_Breeding/Cards";
        private const string AvatarsFolder = "Assets/Project/Resources/CreatureAvatars";
        private const string RegistryPath = "Assets/Acs/Data/Definitions/SpeciesMappingRegistry.asset";
        private const string SaveCatalogPath = "Assets/Data/Save/CardCatalog.asset";
        private const string ResourcesCatalogPath = "Assets/Project/Resources/CardCatalog.asset";

        private static readonly HashSet<string> ObsoleteHybridKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "braluff", "creature_braluff",
            "bloomhorn", "creature_bloomhorn",
            "featherglide", "creature_featherglide",
            "fernbara", "creature_fernbara",
            "lotriv", "creature_lotriv",
            "raincroak", "creature_raincroak",
            "mossgarg", "creature_mossgarg"
        };

        private sealed class HybridSpec
        {
            public readonly string Key;
            public readonly string Name;
            public readonly string IslandId;
            public readonly CardRarity Rarity;
            public readonly int BaseScore;
            public readonly BiomeAffinity PrimaryAffinity;
            public readonly BiomeAffinity SecondaryAffinity;
            public readonly AnimalLocomotionType Locomotion;
            public readonly float FlightAltitude;
            public readonly float PrefabScale;
            public readonly BiomeType FarmBiome;
            public readonly bool IsFlock;
            public readonly float CompanionScale;
            public readonly Vector3[] CompanionOffsets;

            public string CardId => "creature_" + Key;
            public float PersonalRadius => IsFlock && Locomotion == AnimalLocomotionType.Swimming ? 0.42f : 0.34f;

            public HybridSpec(
                string key,
                string name,
                string islandId,
                CardRarity rarity,
                int baseScore,
                BiomeAffinity primaryAffinity,
                BiomeAffinity secondaryAffinity,
                AnimalLocomotionType locomotion,
                float flightAltitude,
                float prefabScale,
                BiomeType farmBiome,
                bool isFlock = false,
                float companionScale = 1f,
                Vector3[] companionOffsets = null)
            {
                Key = key;
                Name = name;
                IslandId = islandId;
                Rarity = rarity;
                BaseScore = baseScore;
                PrimaryAffinity = primaryAffinity;
                SecondaryAffinity = secondaryAffinity;
                Locomotion = locomotion;
                FlightAltitude = flightAltitude;
                PrefabScale = prefabScale;
                FarmBiome = farmBiome;
                IsFlock = isFlock;
                CompanionScale = companionScale;
                CompanionOffsets = companionOffsets;
            }
        }

        private static readonly HybridSpec[] Specs =
        {
            // Starter Island (6)
            new HybridSpec(
                "florawisp", "Florawisp", "starter", CardRarity.Common, 8,
                BiomeAffinity.Bloomfield, BiomeAffinity.None,
                AnimalLocomotionType.Flying, 1.25f, 0.52f, BiomeType.FlowerValley,
                isFlock: true,
                companionScale: 0.80f,
                companionOffsets: new[]
                {
                    new Vector3(-0.32f, 0.10f, -0.22f),
                    new Vector3(0.34f, 0.06f, -0.26f)
                }),
            new HybridSpec(
                "breezehorn", "Breezehorn", "starter", CardRarity.Epic, 16,
                BiomeAffinity.Bloomfield, BiomeAffinity.Windheath,
                AnimalLocomotionType.Ground, 1.35f, 0.56f, BiomeType.FlowerValley),
            new HybridSpec(
                "silenepuff", "Silenepuff", "starter", CardRarity.Common, 8,
                BiomeAffinity.Windheath, BiomeAffinity.None,
                AnimalLocomotionType.Ground, 1.35f, 0.68f, BiomeType.Mountain),
            new HybridSpec(
                "prismagale", "Prismagale", "starter", CardRarity.Legend, 24,
                BiomeAffinity.Windheath, BiomeAffinity.Bloomfield,
                AnimalLocomotionType.Flying, 1.55f, 0.38f, BiomeType.Mountain),
            new HybridSpec(
                "pinepang", "Pinepang", "starter", CardRarity.Common, 8,
                BiomeAffinity.Leafwood, BiomeAffinity.None,
                AnimalLocomotionType.Ground, 1.35f, 0.60f, BiomeType.Forest),
            new HybridSpec(
                "sylvaegis", "Sylvaegis", "starter", CardRarity.Legend, 24,
                BiomeAffinity.Leafwood, BiomeAffinity.Windheath,
                AnimalLocomotionType.Ground, 1.35f, 0.54f, BiomeType.Forest),

            // Wet Island (6)
            new HybridSpec(
                "rilljay", "Rilljay", "wet", CardRarity.Common, 8,
                BiomeAffinity.Streamstone, BiomeAffinity.None,
                AnimalLocomotionType.Flying, 1.30f, 0.62f, BiomeType.Water),
            new HybridSpec(
                "karstshell", "Karstshell", "wet", CardRarity.Epic, 16,
                BiomeAffinity.Streamstone, BiomeAffinity.Reedmarsh,
                AnimalLocomotionType.Amphibian, 1.35f, 0.58f, BiomeType.Water),
            new HybridSpec(
                "koipetal", "Koipetal", "wet", CardRarity.Common, 8,
                BiomeAffinity.Lilywater, BiomeAffinity.None,
                AnimalLocomotionType.Swimming, 1.35f, 0.88f, BiomeType.Water,
                isFlock: true,
                companionScale: 0.76f,
                companionOffsets: new[]
                {
                    new Vector3(-0.26f, -0.02f, -0.30f),
                    new Vector3(0.26f, -0.03f, -0.34f)
                }),
            new HybridSpec(
                "seraphin", "Seraphin", "wet", CardRarity.Legend, 24,
                BiomeAffinity.Lilywater, BiomeAffinity.Streamstone,
                AnimalLocomotionType.Amphibian, 1.35f, 0.46f, BiomeType.Water),
            new HybridSpec(
                "quetzalcroak", "Quetzalcroak", "wet", CardRarity.Common, 8,
                BiomeAffinity.Rainleaf, BiomeAffinity.None,
                AnimalLocomotionType.Flying, 1.35f, 0.45f, BiomeType.Forest),
            new HybridSpec(
                "tropiflora", "Tropiflora", "wet", CardRarity.Legend, 24,
                BiomeAffinity.Rainleaf, BiomeAffinity.Streamstone,
                AnimalLocomotionType.Ground, 1.35f, 0.44f, BiomeType.Forest)
        };

        [MenuItem("Tools/LumiWorld/Hybrids/Rebuild All 12 Hybrids (Prefabs, Cards, Species, Catalogs)")]
        public static void RebuildAll()
        {
            var failures = new List<string>();
            var speciesByKey = new Dictionary<string, AnimalSpeciesData>(StringComparer.OrdinalIgnoreCase);
            var cardByKey = new Dictionary<string, CardData>(StringComparer.OrdinalIgnoreCase);

            EnsureAssetFolder(ZooPrefabFolder);
            EnsureAssetFolder(ResourcesPrefabFolder);
            EnsureAssetFolder(SpeciesFolder);
            EnsureAssetFolder(ResourcesCardsFolder);
            EnsureAssetFolder(BreedingCardsArtFolder);
            EnsureAssetFolder(AvatarsFolder);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (HybridSpec spec in Specs)
            {
                try
                {
                    ProcessHybrid(spec, speciesByKey, cardByKey);
                }
                catch (Exception ex)
                {
                    string msg = $"[HybridSetup] Failed processing '{spec.Name}': {ex}";
                    Debug.LogError(msg);
                    failures.Add(msg);
                }
            }

            UpdateSpeciesMappingRegistry(speciesByKey, cardByKey);
            RebuildCardCatalog(SaveCatalogPath, cardByKey, failures);
            RebuildCardCatalog(ResourcesCatalogPath, cardByKey, failures);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            RunVerification(failures);
        }

        public static void RebuildAllFromBatch()
        {
            RebuildAll();
        }

        [MenuItem("Tools/LumiWorld/Hybrids/Repair Animation Bindings")]
        public static void RepairAnimationBindings()
        {
            foreach (HybridSpec spec in Specs)
            {
                string glbPath = $"{GlbFolder}/{spec.Name}_anm.glb";
                if (AssetImporter.GetAtPath(glbPath) == null || LoadGlbAnimationClips(glbPath).Count == 0)
                    throw new InvalidOperationException($"Missing source animations at '{glbPath}'.");
                foreach (string folder in new[] { ZooPrefabFolder, ResourcesPrefabFolder })
                {
                    string path = $"{folder}/{spec.Name}_anm.prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    int expectedRigCount = spec.IsFlock ? 3 : 1;
                    if (prefab == null || prefab.GetComponentsInChildren<Animation>(true).Length != expectedRigCount)
                        throw new InvalidOperationException($"Expected {expectedRigCount} animation rigs at '{path}'.");
                }
            }

            foreach (HybridSpec spec in Specs)
            {
                string glbPath = $"{GlbFolder}/{spec.Name}_anm.glb";
                EnsureLegacyImport(glbPath);
                List<AnimationClip> clips = LoadGlbAnimationClips(glbPath);
                foreach (string folder in new[] { ZooPrefabFolder, ResourcesPrefabFolder })
                {
                    string path = $"{folder}/{spec.Name}_anm.prefab";
                    GameObject root = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        foreach (Animation rig in root.GetComponentsInChildren<Animation>(true))
                            ConfigureLegacyAnimation(rig.gameObject, clips, spec.Locomotion);
                        var movement = new SerializedObject(root.GetComponent<AnimalMovementAI>());
                        SetFloatProp(movement, "personalRadius", spec.PersonalRadius);
                        movement.ApplyModifiedPropertiesWithoutUndo();
                        if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                            throw new InvalidOperationException($"Could not save repaired prefab '{path}'.");
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
            }
        }

        private static void EnsureLegacyImport(string glbPath)
        {
            AssetImporter importer = AssetImporter.GetAtPath(glbPath);
            if (importer == null) throw new InvalidOperationException($"Missing GLB importer at '{glbPath}'.");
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

        private static void ProcessHybrid(
            HybridSpec spec,
            Dictionary<string, AnimalSpeciesData> speciesByKey,
            Dictionary<string, CardData> cardByKey)
        {
            string glbPath = $"{GlbFolder}/{spec.Name}_anm.glb";
            EnsureLegacyImport(glbPath);

            GameObject glbRoot = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (glbRoot == null)
            {
                throw new InvalidOperationException($"Missing GLB root prefab at '{glbPath}'.");
            }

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

        private static Sprite CompositeAndConfigureCardSprite(HybridSpec spec)
        {
            string cleanPath = ResolveCleanCardSourcePath(spec.Key);
            if (string.IsNullOrEmpty(cleanPath))
            {
                throw new FileNotFoundException($"Clean card art not found for '{spec.Key}' in '{BreedingCardsArtFolder}'.");
            }

            Texture2D raw = CardArtCompositorUtility.LoadRawImageFile(cleanPath);
            if (raw == null)
            {
                throw new InvalidOperationException($"Failed to decode clean art '{cleanPath}'.");
            }

            Texture2D composed = null;
            try
            {
                var affinities = new List<string> { spec.PrimaryAffinity.ToString() };
                if (spec.SecondaryAffinity != BiomeAffinity.None)
                {
                    affinities.Add(spec.SecondaryAffinity.ToString());
                }

                composed = CardArtCompositorUtility.CompositeCard(
                    raw,
                    affinities,
                    spec.Rarity,
                    applyRarityFrame: false,
                    wetAquaHairline: false,
                    previewTerraformArrows: false);

                string outAssetPath = $"{BreedingCardsArtFolder}/{spec.Key}_card.png";
                Sprite sp = CardArtCompositorUtility.ExportPngAndConfigureSprite(composed, outAssetPath);
                if (sp == null)
                {
                    throw new InvalidOperationException($"ExportPngAndConfigureSprite returned null for '{outAssetPath}'.");
                }
                return sp;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(raw);
                if (composed != null) UnityEngine.Object.DestroyImmediate(composed);
            }
        }

        private static string ResolveCleanCardSourcePath(string key)
        {
            if (string.Equals(key, "quetzalcroak", StringComparison.OrdinalIgnoreCase))
            {
                string v2 = $"{BreedingCardsArtFolder}/quetzalcroak_v2_clean.png";
                if (File.Exists(CardArtCompositorUtility.AssetPathToFullPath(v2))) return v2;
            }

            string normal = $"{BreedingCardsArtFolder}/{key}_clean.png";
            if (File.Exists(CardArtCompositorUtility.AssetPathToFullPath(normal))) return normal;

            return null;
        }

        private static void EnsureAvatarSpriteSettings(HybridSpec spec)
        {
            string avatarPath = $"{AvatarsFolder}/Avatar_{spec.Name}.png";
            if (!File.Exists(CardArtCompositorUtility.AssetPathToFullPath(avatarPath)))
            {
                Debug.LogWarning($"[HybridSetup] Avatar sprite missing at '{avatarPath}'.");
                return;
            }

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
            HybridSpec spec,
            GameObject glbRoot,
            List<AnimationClip> clips,
            string prefabPath,
            bool logBounds)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(glbRoot) as GameObject;
            if (instance == null)
            {
                throw new InvalidOperationException($"PrefabUtility.InstantiatePrefab failed for '{glbRoot.name}'.");
            }

            try
            {
                instance.name = $"{spec.Name}_anm";
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one * spec.PrefabScale;

                // Keep one player per rig before adding the independently animated companions.
                StripNestedAnimationComponents(instance);
                Animation leaderAnim = ConfigureLegacyAnimation(instance, clips, spec.Locomotion);

                if (spec.IsFlock && spec.CompanionOffsets != null)
                {
                    for (int i = 0; i < spec.CompanionOffsets.Length; i++)
                    {
                        GameObject companion = PrefabUtility.InstantiatePrefab(glbRoot, instance.transform) as GameObject;
                        if (companion == null)
                        {
                            throw new InvalidOperationException($"Failed to instantiate Companion_{i + 1} for '{spec.Name}'.");
                        }

                        companion.name = $"Companion_{i + 1}";
                        companion.transform.localPosition = spec.CompanionOffsets[i];
                        companion.transform.localRotation = Quaternion.identity;
                        companion.transform.localScale = Vector3.one * spec.CompanionScale;

                        StripBehaviorsFromCompanion(companion);
                        ConfigureLegacyAnimation(companion, clips, spec.Locomotion, leaderAnim.clip);
                    }

                    if (instance.GetComponent<FlockCompanionAnimator>() == null)
                    {
                        instance.AddComponent<FlockCompanionAnimator>();
                    }
                }

                ConfigureFarmAnimalAI(instance, spec);
                ConfigureAnimalMovementAI(instance, spec);
                ConfigureAnimalVisualEnhancer(instance);

                if (logBounds)
                {
                    Bounds b = MeasureLeaderWorldBounds(instance);
                    Debug.Log($"[HybridSetup] Prefab '{spec.Name}_anm' | Scale={spec.PrefabScale:F2} | Clips={clips.Count} | Flock={(spec.IsFlock ? 3 : 1)} | Bounds(W,H,L)=({b.size.x:F3}, {b.size.y:F3}, {b.size.z:F3})");
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                if (saved == null)
                {
                    throw new InvalidOperationException($"SaveAsPrefabAsset failed at '{prefabPath}'.");
                }
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void StripNestedAnimationComponents(GameObject root)
        {
            Animation[] childAnims = root.GetComponentsInChildren<Animation>(true);
            for (int i = 0; i < childAnims.Length; i++)
            {
                if (childAnims[i] != null && childAnims[i].gameObject != root)
                {
                    UnityEngine.Object.DestroyImmediate(childAnims[i]);
                }
            }

            Animator[] animators = root.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(animators[i]);
                }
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
            AnimalLocomotionType locomotion,
            AnimationClip forcedDefaultClip = null)
        {
            Animation anim = target.GetComponent<Animation>();
            if (anim == null) anim = target.AddComponent<Animation>();

            anim.playAutomatically = true;
            anim.wrapMode = WrapMode.Loop;
            anim.cullingType = AnimationCullingType.AlwaysAnimate;

            if (clips.Count == 0 || clips.Exists(clip => !clip.legacy))
                throw new InvalidOperationException($"'{target.name}' requires Legacy animation clips.");
            string defaultName = locomotion == AnimalLocomotionType.Flying ? "Flap" : "Idle";
            AnimationUtility.SetAnimationClips(anim, clips.ToArray());
            anim.clip = forcedDefaultClip ?? clips.Find(clip => string.Equals(clip.name, defaultName, StringComparison.OrdinalIgnoreCase))
                ?? clips[0];
            EditorUtility.SetDirty(anim);
            return anim;
        }

        private static void ConfigureFarmAnimalAI(GameObject root, HybridSpec spec)
        {
            FarmAnimalAI ai = root.GetComponent<FarmAnimalAI>();
            if (ai == null) ai = root.AddComponent<FarmAnimalAI>();

            ai.animalID = $"{spec.Name}_anm";
            ai.biome = spec.FarmBiome;
            ai.isAquatic = spec.Locomotion == AnimalLocomotionType.Swimming ||
                           spec.Locomotion == AnimalLocomotionType.Amphibian;
            ai.isFlying = spec.Locomotion == AnimalLocomotionType.Flying;
            ai.flightAltitude = spec.FlightAltitude;
            ai.moveAnimName = ResolveMoveAnimName(spec.Locomotion);
            ai.idleAnimName = "Idle";
            ai.yOffset = 0f;
            EditorUtility.SetDirty(ai);
        }

        private static void ConfigureAnimalMovementAI(GameObject root, HybridSpec spec)
        {
            AnimalMovementAI move = root.GetComponent<AnimalMovementAI>();
            if (move == null) move = root.AddComponent<AnimalMovementAI>();

            var so = new SerializedObject(move);
            SetFloatProp(so, "walkSpeed", 0.55f);
            SetFloatProp(so, "runSpeed", 1.05f);
            SetFloatProp(so, "swimSpeed", 0.65f);
            SetFloatProp(so, "flySpeed", 0.95f);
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

        private static string ResolveMoveAnimName(AnimalLocomotionType locomotion)
        {
            switch (locomotion)
            {
                case AnimalLocomotionType.Flying: return "Flap";
                case AnimalLocomotionType.Swimming: return "Swim_Horizontal";
                default: return "Walk";
            }
        }

        private static Bounds MeasureLeaderWorldBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds combined = new Bounds(root.transform.position, Vector3.zero);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || IsInsideCompanion(r.transform, root.transform)) continue;

                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                }

                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }

            return combined;
        }

        private static bool IsInsideCompanion(Transform t, Transform root)
        {
            while (t != null && t != root)
            {
                if (t.name.StartsWith("Companion_", StringComparison.OrdinalIgnoreCase)) return true;
                t = t.parent;
            }
            return false;
        }

        private static AnimalSpeciesData UpsertSpeciesData(HybridSpec spec)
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
            species.locomotionType = spec.Locomotion;
            species.flightAltitude = spec.FlightAltitude;
            species.yOffset = 0f;
            species.baseWalkSpeed = 0.55f;
            species.baseRunSpeed = 1.05f;
            species.personalRadius = spec.PersonalRadius;
            species.baseResourceAmount = 1;
            species.baseProductionInterval = 25f;

            EditorUtility.SetDirty(species);
            return species;
        }

        private static CardData UpsertCardData(
            HybridSpec spec,
            Sprite cardSprite,
            GameObject resourcesPrefab,
            AnimalSpeciesData speciesAsset)
        {
            string assetPath = $"{ResourcesCardsFolder}/{spec.Name}.asset";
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
            card.rarity = spec.Rarity;
            card.islandId = spec.IslandId;
            card.sharedAcrossRainIslands = false;
            card.reusable = false;
            card.baseScore = spec.BaseScore;
            card.alwaysBaseScore = false;
            card.shopPrice = 0;
            card.placementFee = 0;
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
            {
                throw new InvalidOperationException($"Missing SpeciesMappingRegistry at '{RegistryPath}'.");
            }

            if (registry.entries == null) registry.entries = new List<SpeciesMappingEntry>();

            registry.entries.RemoveAll(e =>
                e == null ||
                ObsoleteHybridKeys.Contains(e.gddKey ?? string.Empty) ||
                ObsoleteHybridKeys.Contains(e.displayName ?? string.Empty) ||
                ObsoleteHybridKeys.Contains(e.SpeciesId ?? string.Empty));

            foreach (HybridSpec spec in Specs)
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
                entry.species = speciesByKey[spec.Key];
                entry.creatureCard = cardByKey[spec.Key];
                entry.primaryAffinity = spec.PrimaryAffinity;
                entry.secondaryAffinity = spec.SecondaryAffinity;
                entry.tertiaryAffinity = BiomeAffinity.None;
                entry.integrationStatus = SpeciesIntegrationStatus.Active;
            }

            EditorUtility.SetDirty(registry);
        }

        private static void RebuildCardCatalog(
            string catalogPath,
            Dictionary<string, CardData> hybridCardsByKey,
            List<string> failures)
        {
            CardCatalog catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(catalogPath);
            if (catalog == null)
            {
                failures.Add($"[HybridSetup] CardCatalog not found at '{catalogPath}'.");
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
                    if (ObsoleteHybridKeys.Contains(effId) || ObsoleteHybridKeys.Contains(existing.cardName ?? string.Empty))
                    {
                        continue;
                    }

                    // Skip retained old hybrid references so we insert the clean Resources/Cards version below.
                    if (IsNewHybridKey(effId))
                    {
                        continue;
                    }

                    if (seenIds.Add(effId))
                    {
                        rebuilt.Add(existing);
                    }
                }
            }

            foreach (HybridSpec spec in Specs)
            {
                CardData hybridCard = hybridCardsByKey[spec.Key];
                if (hybridCard == null)
                {
                    failures.Add($"[HybridSetup] Missing hybrid CardData for '{spec.Name}' when updating '{catalogPath}'.");
                    continue;
                }

                if (seenIds.Add(hybridCard.EffectiveCardId))
                {
                    rebuilt.Add(hybridCard);
                }
            }

            catalog.SetCards(rebuilt);
            EditorUtility.SetDirty(catalog);
        }

        private static bool IsNewHybridKey(string effectiveId)
        {
            if (string.IsNullOrEmpty(effectiveId)) return false;
            foreach (HybridSpec spec in Specs)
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

            foreach (HybridSpec spec in Specs)
            {
                string zooPath = $"{ZooPrefabFolder}/{spec.Name}_anm.prefab";
                string resPath = $"{ResourcesPrefabFolder}/{spec.Name}_anm.prefab";
                string cardPath = $"{ResourcesCardsFolder}/{spec.Name}.asset";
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
                    AnimalVisualEnhancer ave = resPrefab.GetComponent<AnimalVisualEnhancer>();
                    if (ave == null)
                    {
                        failures.Add($"Missing AnimalVisualEnhancer on {resPath}");
                    }
                    else
                    {
                        var so = new SerializedObject(ave);
                        bool crest = so.FindProperty("enableOverheadCrest")?.boolValue ?? false;
                        bool rim = so.FindProperty("enableRimGlow")?.boolValue ?? false;
                        if (crest || rim)
                        {
                            failures.Add($"VisualEnhancer flags must be false on {resPath} (crest={crest}, rim={rim})");
                        }
                    }

                    if (spec.IsFlock)
                    {
                        FlockCompanionAnimator flock = resPrefab.GetComponent<FlockCompanionAnimator>();
                        int companionCount = 0;
                        foreach (Transform child in resPrefab.transform)
                        {
                            if (child.name.StartsWith("Companion_", StringComparison.OrdinalIgnoreCase))
                            {
                                companionCount++;
                            }
                        }

                        if (flock == null || companionCount != 2)
                        {
                            failures.Add($"Invalid Flock setup on {resPath}: flockComp={flock != null}, companions={companionCount}");
                        }
                    }
                }

                if (card != null)
                {
                    if (card.prefabToPlace != resPrefab) failures.Add($"Card '{spec.Name}' prefabToPlace mismatch");
                    if (card.animalSpeciesData != sp) failures.Add($"Card '{spec.Name}' animalSpeciesData mismatch");
                    if (card.cardImage == null) failures.Add($"Card '{spec.Name}' missing cardImage");
                }

                if (registry == null || !registry.TryGetByGddKey(spec.Key, out SpeciesMappingEntry entry) ||
                    entry == null || entry.species != sp || entry.creatureCard != card || !entry.IsActive)
                {
                    failures.Add($"SpeciesMappingRegistry lookup/wiring invalid for '{spec.Key}'");
                }
            }

            VerifyCatalogClean("SaveCardCatalog", saveCat, failures);
            VerifyCatalogClean("ResourcesCardCatalog", resCat, failures);

            if (failures.Count > 0)
            {
                string summary = string.Join("\n", failures);
                Debug.LogError($"[HybridSetup] VERIFICATION FAILED ({failures.Count} issues):\n{summary}");
                throw new InvalidOperationException($"HybridRosterSetupUtility verification failed with {failures.Count} issue(s).");
            }

            Debug.Log($"[HybridSetup] VERIFIED ALL 12 HYBRIDS CLEANLY. SaveCatalog={saveCat?.All?.Count ?? 0}, ResourcesCatalog={resCat?.All?.Count ?? 0}, RegistryEntries={registry?.entries?.Count ?? 0}.");
        }

        private static void VerifyCatalogClean(string label, CardCatalog catalog, List<string> failures)
        {
            if (catalog == null || catalog.All == null)
            {
                failures.Add($"{label} is null or empty.");
                return;
            }

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < catalog.All.Count; i++)
            {
                CardData c = catalog.All[i];
                if (c == null)
                {
                    failures.Add($"{label} contains null entry at index {i}.");
                    continue;
                }

                string effId = c.EffectiveCardId;
                if (ObsoleteHybridKeys.Contains(effId))
                {
                    failures.Add($"{label} still contains obsolete hybrid '{effId}'.");
                }

                if (!ids.Add(effId))
                {
                    failures.Add($"{label} contains duplicate cardID '{effId}'.");
                }
            }

            foreach (HybridSpec spec in Specs)
            {
                if (!ids.Contains(spec.CardId))
                {
                    failures.Add($"{label} missing '{spec.CardId}'.");
                }
            }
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
            else Debug.LogWarning($"[HybridSetup] SerializedProperty '{propName}' not found on {so.targetObject.GetType().Name}.");
        }

        private static void SetFloatProp(SerializedObject so, string propName, float val)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.floatValue = val;
            else Debug.LogWarning($"[HybridSetup] SerializedProperty '{propName}' not found on {so.targetObject.GetType().Name}.");
        }

        private static void SetEnumProp(SerializedObject so, string propName, int enumVal)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.enumValueIndex = enumVal;
            else Debug.LogWarning($"[HybridSetup] SerializedProperty '{propName}' not found on {so.targetObject.GetType().Name}.");
        }
    }
}
