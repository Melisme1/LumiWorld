using System;
using System.Collections.Generic;
using System.IO;
using LumiWorld.Economy.Crafting;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Creates and wires all data assets for Epic & Legend hybrid mechanics:
    /// - HybridPassiveCatalog (Assets/Acs/Data/Resources/HybridPassiveCatalog.asset)
    /// - 12 Sprite icon importers (6 Rare Drops + 6 Rare Crafted Products)
    /// - 6 Rare Harvest Drop ResourceData (Assets/Acs/Data/Resources/Rare/)
    /// - 6 Rare Crafted Product ResourceData (Assets/Resources/Crafting/Items/)
    /// - 6 Rare CraftingRecipeData (Assets/Resources/Crafting/Recipes/)
    /// - 8 VIP OrderTemplate assets (Assets/Data/Resources/Orders/)
    /// - Shared URP Material for LumiWorld/VFX/LegendHologramAura (Assets/Acs/Resources/VFX/)
    /// </summary>
    public static class HybridMechanicsSetupUtility
    {
        private const string RareIconsFolder = "Assets/Acs/Icons/Rare";
        private const string ProductIconsFolder = "Assets/Acs/Icons/Products";
        private const string RareResourcesFolder = "Assets/Acs/Data/Resources/Rare";
        private const string CraftingItemsFolder = "Assets/Resources/Crafting/Items";
        private const string CraftingRecipesFolder = "Assets/Resources/Crafting/Recipes";
        private const string OrdersFolder = "Assets/Data/Resources/Orders";
        private const string PassiveCatalogPath = "Assets/Acs/Data/Resources/HybridPassiveCatalog.asset";
        private const string VfxFolder = "Assets/Acs/Resources/VFX";
        private const string VfxMaterialPath = "Assets/Acs/Resources/VFX/Mat_LegendHologramAura.mat";

        private sealed class RareItemSpec
        {
            public readonly string AssetName;
            public readonly string ResourceId;
            public readonly string DisplayName;
            public readonly string Description;
            public readonly string IconPath;
            public readonly string HexColor;
            public readonly int BaseValue;

            public RareItemSpec(string assetName, string resourceId, string displayName, string description, string iconPath, string hexColor, int baseValue)
            {
                AssetName = assetName;
                ResourceId = resourceId;
                DisplayName = displayName;
                Description = description;
                IconPath = iconPath;
                HexColor = hexColor;
                BaseValue = baseValue;
            }
        }

        private sealed class RareRecipeSpec
        {
            public readonly string RecipeAssetName;
            public readonly string RecipeId;
            public readonly string OutputAssetName;
            public readonly string OutputResourceId;
            public readonly string DisplayName;
            public readonly string Description;
            public readonly CraftingCategory Category;
            public readonly string IconPath;
            public readonly string HexColor;
            public readonly int BaseValue;
            public readonly bool IsEdible;
            public readonly float CraftSeconds;
            public readonly int FeedingExp;
            public readonly (string id, int amount)[] Inputs;

            public RareRecipeSpec(
                string recipeAssetName, string recipeId, string outputAssetName, string outputResourceId,
                string displayName, string description, CraftingCategory category, string iconPath,
                string hexColor, int baseValue, bool isEdible, float craftSeconds, int feedingExp,
                params (string id, int amount)[] inputs)
            {
                RecipeAssetName = recipeAssetName;
                RecipeId = recipeId;
                OutputAssetName = outputAssetName;
                OutputResourceId = outputResourceId;
                DisplayName = displayName;
                Description = description;
                Category = category;
                IconPath = iconPath;
                HexColor = hexColor;
                BaseValue = baseValue;
                IsEdible = isEdible;
                CraftSeconds = craftSeconds;
                FeedingExp = feedingExp;
                Inputs = inputs;
            }
        }

        private static readonly RareItemSpec[] RareDropSpecs =
        {
            new RareItemSpec(
                "GaleBlossomPollen", "resource.rare.gale_blossom_pollen", "Gale Blossom Pollen",
                "Luminous golden blossom pollen gathered where Breezehorn watches over Bloomfield.",
                RareIconsFolder + "/lumi_rare_gale_blossom_pollen.png", "#FACC15", 45),
            new RareItemSpec(
                "AquaQuartzRelic", "resource.rare.aqua_quartz_relic", "Aqua-Quartz Relic",
                "Translucent aquamarine crystal cluster unearthed in Streamstone under Karstshell's care.",
                RareIconsFolder + "/lumi_rare_aqua_quartz_relic.png", "#38BDF8", 55),
            new RareItemSpec(
                "SylvanEssence", "resource.rare.sylvan_essence", "Sylvan Essence",
                "Crystallized emerald vitality formed within Sylvaegis's sanctuary aura.",
                RareIconsFolder + "/lumi_rare_sylvan_essence.png", "#34D399", 95),
            new RareItemSpec(
                "PrismFeather", "resource.rare.prism_feather", "Prism Feather",
                "Iridescent seven-hued plume drifted along Prismagale's gale ward.",
                RareIconsFolder + "/lumi_rare_prism_feather.png", "#60A5FA", 95),
            new RareItemSpec(
                "LotusDewPearl", "resource.rare.lotus_dew_pearl", "Lotus Dew Pearl",
                "Rose-tinted pearlescent dewdrop distilled beneath Seraphin's spring blessing.",
                RareIconsFolder + "/lumi_rare_lotus_dew_pearl.png", "#F472B6", 110),
            new RareItemSpec(
                "GoldenCanopyFruit", "resource.rare.golden_canopy_fruit", "Golden Canopy Fruit",
                "Sun-ripened jewel fruit harvested beneath Tropiflora's sunlit canopy.",
                RareIconsFolder + "/lumi_rare_golden_canopy_fruit.png", "#FBBF24", 110)
        };

        private static readonly RareRecipeSpec[] RareRecipeSpecs =
        {
            new RareRecipeSpec(
                "GildedBlossomTartRecipe", "recipe.food.gilded_blossom_tart",
                "GildedBlossomTart", "resource.food.gilded_blossom_tart",
                "Gilded Blossom Tart",
                "An artisanal honey-glazed tartlet dusted with Gale Blossom Pollen, prized by gourmands and creatures alike.",
                CraftingCategory.Food, ProductIconsFolder + "/lumi_product_gilded_blossom_tart.png",
                "#F59E0B", 140, isEdible: true, craftSeconds: 25f, feedingExp: 450,
                ("resource.rare.gale_blossom_pollen", 1),
                ("resource.food.wild_berry_nut_cake", 1)),

            new RareRecipeSpec(
                "SunlitCanopyCompoteRecipe", "recipe.food.sunlit_canopy_compote",
                "SunlitCanopyCompote", "resource.food.sunlit_canopy_compote",
                "Sunlit Canopy Compote",
                "Velvety sunlit tropical fruit compote steeped in pure nectar and dried forest berries.",
                CraftingCategory.Food, ProductIconsFolder + "/lumi_product_sunlit_canopy_compote.png",
                "#FB923C", 240, isEdible: true, craftSeconds: 30f, feedingExp: 600,
                ("resource.rare.golden_canopy_fruit", 1),
                ("resource.bloomfield.nectar_essence", 1),
                ("resource.food.dried_wild_berries_mix", 1)),

            new RareRecipeSpec(
                "SylvanElixirRecipe", "recipe.herbal.sylvan_elixir",
                "SylvanElixir", "resource.herbal.sylvan_elixir",
                "Sylvan Revitalizing Elixir",
                "A luminous emerald restorative draught infused with Sylvan Essence and wild herbal syrup.",
                CraftingCategory.Herbal, ProductIconsFolder + "/lumi_product_sylvan_elixir.png",
                "#10B981", 220, isEdible: false, craftSeconds: 30f, feedingExp: 0,
                ("resource.rare.sylvan_essence", 1),
                ("resource.forest.wild_herbal_syrup", 1)),

            new RareRecipeSpec(
                "LotusDewPerfumeRecipe", "recipe.herbal.lotus_dew_perfume",
                "LotusDewPerfume", "resource.herbal.lotus_dew_perfume",
                "Lotus Dew Perfume",
                "A luxury iridescent floral perfume blended from Lotus Dew Pearl, flower powder, and clear spring water.",
                CraftingCategory.Herbal, ProductIconsFolder + "/lumi_product_lotus_dew_perfume.png",
                "#EC4899", 250, isEdible: false, craftSeconds: 30f, feedingExp: 0,
                ("resource.rare.lotus_dew_pearl", 1),
                ("resource.bloomfield.herbal_flower_powder", 1),
                ("resource.streamstone.spring_water", 2)),

            new RareRecipeSpec(
                "PrismaticParchmentRecipe", "recipe.craft.prismatic_parchment",
                "PrismaticParchment", "resource.craft.prismatic_parchment",
                "Prismatic Pressed Parchment",
                "A collector's handmade pressed-flower scroll sealed with a shimmering Prism Feather.",
                CraftingCategory.Paper, ProductIconsFolder + "/lumi_product_prismatic_parchment.png",
                "#818CF8", 210, isEdible: false, craftSeconds: 25f, feedingExp: 0,
                ("resource.rare.prism_feather", 1),
                ("resource.craft.pressed_flower_paper", 1)),

            new RareRecipeSpec(
                "AquaQuartzCameoRecipe", "recipe.refined.aqua_quartz_cameo",
                "AquaQuartzCameo", "resource.refined.aqua_quartz_cameo",
                "Polished Aqua-Quartz Cameo",
                "A finely polished aquamarine brooch inlaid with golden dried dandelion petals.",
                CraftingCategory.Refined, ProductIconsFolder + "/lumi_product_aqua_quartz_cameo.png",
                "#06B6D4", 135, isEdible: false, craftSeconds: 20f, feedingExp: 0,
                ("resource.rare.aqua_quartz_relic", 1),
                ("resource.bloomfield.dried_dandelion", 1))
        };

        [MenuItem("Tools/LumiWorld/Hybrids/Rebuild Epic & Legend Mechanics Assets (Catalog, Rare Items, Recipes, VIP Orders, VFX)")]
        public static void RebuildAll()
        {
            var failures = new List<string>();
            EnsureFolder(RareIconsFolder);
            EnsureFolder(ProductIconsFolder);
            EnsureFolder(RareResourcesFolder);
            EnsureFolder(CraftingItemsFolder);
            EnsureFolder(CraftingRecipesFolder);
            EnsureFolder(OrdersFolder);
            EnsureFolder(VfxFolder);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Upsert HybridPassiveCatalog
            HybridPassiveCatalog catalog = AssetDatabase.LoadAssetAtPath<HybridPassiveCatalog>(PassiveCatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<HybridPassiveCatalog>();
                AssetDatabase.CreateAsset(catalog, PassiveCatalogPath);
            }
            catalog.definitions = HybridPassiveCatalog.CreateDefaultDefinitions();
            EditorUtility.SetDirty(catalog);

            // 2. Upsert 6 Rare Harvest Drops
            var resourcesById = new Dictionary<string, ResourceData>(StringComparer.Ordinal);
            foreach (RareItemSpec spec in RareDropSpecs)
            {
                Sprite icon = ConfigureIconSprite(spec.IconPath);
                string assetPath = $"{RareResourcesFolder}/{spec.AssetName}.asset";
                ResourceData res = UpsertResourceData(assetPath, spec.ResourceId, spec.DisplayName, spec.Description, icon, spec.HexColor, spec.BaseValue);
                resourcesById[spec.ResourceId] = res;
            }

            // 3. Upsert 6 Rare Crafted Products & CraftingRecipes
            foreach (RareRecipeSpec spec in RareRecipeSpecs)
            {
                Sprite icon = ConfigureIconSprite(spec.IconPath);
                string itemPath = $"{CraftingItemsFolder}/{spec.OutputAssetName}.asset";
                ResourceData outputRes = UpsertResourceData(itemPath, spec.OutputResourceId, spec.DisplayName, spec.Description, icon, spec.HexColor, spec.BaseValue);
                resourcesById[spec.OutputResourceId] = outputRes;

                string recipePath = $"{CraftingRecipesFolder}/{spec.RecipeAssetName}.asset";
                CraftingRecipeData recipe = AssetDatabase.LoadAssetAtPath<CraftingRecipeData>(recipePath);
                if (recipe == null)
                {
                    recipe = ScriptableObject.CreateInstance<CraftingRecipeData>();
                    AssetDatabase.CreateAsset(recipe, recipePath);
                }

                recipe.recipeID = spec.RecipeId;
                recipe.recipeName = spec.DisplayName;
                recipe.description = spec.Description;
                recipe.category = spec.Category;
                recipe.recipeIcon = icon;
                recipe.outputResource = outputRes;
                recipe.outputAmount = 1;
                recipe.isEdible = spec.IsEdible;
                recipe.craftDurationSeconds = spec.CraftSeconds;
                recipe.feedingExpBonus = spec.FeedingExp;
                recipe.inputs = new List<ResourceStack>();
                foreach (var inp in spec.Inputs)
                {
                    recipe.inputs.Add(new ResourceStack { resourceId = inp.id, amount = inp.amount });
                }
                EditorUtility.SetDirty(recipe);
            }

            // 4. Upsert 8 VIP OrderTemplates (6 Crafted Masterworks + 2 Raw Rare Drops)
            UpsertVipOrder("order_vip_royal_patisserie", "Royal Patissier", "#F59E0B", 2.20f, 0,
                (resourcesById["resource.food.gilded_blossom_tart"], 1, 2));
            UpsertVipOrder("order_vip_relic_collector", "Gemstone Lapidary", "#06B6D4", 2.25f, 0,
                (resourcesById["resource.refined.aqua_quartz_cameo"], 1, 2),
                (resourcesById["resource.rare.aqua_quartz_relic"], 1, 1));
            UpsertVipOrder("order_vip_grand_apothecary", "Grand Apothecary", "#10B981", 2.35f, 0,
                (resourcesById["resource.herbal.sylvan_elixir"], 1, 2));
            UpsertVipOrder("order_vip_wind_archivist", "Sky Archivist", "#6366F1", 2.30f, 0,
                (resourcesById["resource.craft.prismatic_parchment"], 1, 2));
            UpsertVipOrder("order_vip_lotus_perfumer", "Empress Perfumer", "#EC4899", 2.45f, 0,
                (resourcesById["resource.herbal.lotus_dew_perfume"], 1, 2));
            UpsertVipOrder("order_vip_canopy_banquet", "Canopy Banquet Host", "#EA580C", 2.45f, 0,
                (resourcesById["resource.food.sunlit_canopy_compote"], 1, 2));
            UpsertVipOrder("order_vip_golden_pollen", "Gilded Florist", "#EAB308", 2.15f, 0,
                (resourcesById["resource.rare.gale_blossom_pollen"], 1, 2));
            UpsertVipOrder("order_vip_stream_relics", "Crystal Merchant", "#0EA5E9", 2.15f, 0,
                (resourcesById["resource.rare.aqua_quartz_relic"], 1, 2));

            // 5. Create/update shared Legend Hologram VFX Material in Resources/VFX/ so shader stays bundled in builds
            Shader auraShader = Shader.Find("LumiWorld/VFX/LegendHologramAura")
                ?? AssetDatabase.LoadAssetAtPath<Shader>("Assets/Acs/Resources/VFX/LegendHologramAura.shader");
            if (auraShader == null)
            {
                failures.Add("Missing shader LumiWorld/VFX/LegendHologramAura.");
            }
            else
            {
                Material vfxMat = AssetDatabase.LoadAssetAtPath<Material>(VfxMaterialPath);
                if (vfxMat == null)
                {
                    vfxMat = new Material(auraShader);
                    AssetDatabase.CreateAsset(vfxMat, VfxMaterialPath);
                }
                else
                {
                    vfxMat.shader = auraShader;
                }
                EditorUtility.SetDirty(vfxMat);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 6. Verify all assets
            int missingIcons = 0;
            foreach (var kvp in resourcesById)
            {
                if (kvp.Value == null) failures.Add($"Missing ResourceData for '{kvp.Key}'.");
                else if (kvp.Value.icon == null)
                {
                    missingIcons++;
                    Debug.LogWarning($"[HybridMechanicsSetup] Resource '{kvp.Key}' currently has no icon PNG on disk yet.");
                }
            }

            if (catalog.definitions == null || catalog.definitions.Count != 6)
            {
                failures.Add($"HybridPassiveCatalog expected 6 definitions, got {catalog.definitions?.Count ?? 0}.");
            }

            if (failures.Count > 0)
            {
                string joined = string.Join("\n", failures);
                Debug.LogError($"[HybridMechanicsSetup] FAILED ({failures.Count} issues):\n{joined}");
                throw new InvalidOperationException($"HybridMechanicsSetupUtility failed: {joined}");
            }

            Debug.Log($"[HybridMechanicsSetup] VERIFIED ALL EPIC/LEGEND ASSETS: PassiveDefs={catalog.definitions.Count}, RareAndCraftedResources={resourcesById.Count}, Recipes={RareRecipeSpecs.Length}, VipOrders=8, MissingIcons={missingIcons}, ShaderSupported={(auraShader != null && auraShader.isSupported)}.");
        }

        public static void RebuildAllFromBatch()
        {
            RebuildAll();
        }

        private static ResourceData UpsertResourceData(
            string assetPath,
            string resourceId,
            string displayName,
            string description,
            Sprite icon,
            string hexColor,
            int baseValue)
        {
            ResourceData res = AssetDatabase.LoadAssetAtPath<ResourceData>(assetPath);
            if (res == null)
            {
                res = ScriptableObject.CreateInstance<ResourceData>();
                AssetDatabase.CreateAsset(res, assetPath);
            }

            res.resourceID = resourceId;
            res.resourceName = displayName;
            res.description = description;
            if (icon != null) res.icon = icon;
            res.hexColor = hexColor;
            if (ColorUtility.TryParseHtmlString(hexColor, out Color parsed)) res.resourceColor = parsed;
            res.baseValue = baseValue;
            res.maxStackSize = 999;
            EditorUtility.SetDirty(res);
            return res;
        }

        private static void UpsertVipOrder(
            string templateId,
            string customerName,
            string portraitHex,
            float rewardMultiplier,
            int minScore,
            params (ResourceData res, int minAmt, int maxAmt)[] reqs)
        {
            string path = $"{OrdersFolder}/{templateId}.asset";
            OrderTemplate tpl = AssetDatabase.LoadAssetAtPath<OrderTemplate>(path);
            if (tpl == null)
            {
                tpl = ScriptableObject.CreateInstance<OrderTemplate>();
                AssetDatabase.CreateAsset(tpl, path);
            }

            tpl.templateId = templateId;
            tpl.customerName = customerName;
            if (ColorUtility.TryParseHtmlString(portraitHex, out Color c)) tpl.portraitColor = c;
            tpl.rewardMultiplier = rewardMultiplier;
            tpl.isBaseline = false;
            tpl.isVipOrder = true;
            tpl.minScoreRequired = minScore;
            tpl.requirements = new List<OrderRequirement>();
            foreach (var r in reqs)
            {
                if (r.res == null) continue;
                tpl.requirements.Add(new OrderRequirement
                {
                    resource = r.res,
                    minAmount = r.minAmt,
                    maxAmount = r.maxAmt
                });
            }
            EditorUtility.SetDirty(tpl);
        }

        private static Sprite ConfigureIconSprite(string assetPath)
        {
            string fullPath = CardArtCompositorUtility.AssetPathToFullPath(assetPath);
            if (!File.Exists(fullPath)) return null;

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
                if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
                if (importer.maxTextureSize != 1024) { importer.maxTextureSize = 1024; changed = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                if (changed) importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string full = CardArtCompositorUtility.AssetPathToFullPath(assetFolderPath);
            if (!Directory.Exists(full)) Directory.CreateDirectory(full);
        }
    }
}
