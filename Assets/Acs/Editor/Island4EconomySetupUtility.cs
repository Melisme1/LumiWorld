using System;
using System.Collections.Generic;
using System.IO;
using LumiWorld.Economy.Crafting;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Idempotently builds and verifies all Island 4 (Frostveil) Economy assets:
    ///   - 15 Raw ResourceData assets (Crystalglade, Driftfloe, Frostspire, Aurorafield)
    ///   - 15 ResourceProductionDefinition assets + ResourceProductionCatalog upsert
    ///   - 10 Cross-Island Crafted ResourceData + 10 CraftingRecipeData assets (F1-F10)
    ///   - 8 Frostveil OrderTemplate assets (Baseline T1, Mixed T2, Crafted, Epic VIP)
    /// </summary>
    public static class Island4EconomySetupUtility
    {
        private const string RawResourcesRoot = "Assets/Acs/Data/Resources";
        private const string ProductionDefsFolder = "Assets/Acs/Data/Definitions/Production";
        private const string ProductionCatalogPath = "Assets/Acs/Data/Definitions/ResourceProductionCatalog.asset";
        private const string CraftedItemsFolder = "Assets/Resources/Crafting/Items";
        private const string CraftedRecipesFolder = "Assets/Resources/Crafting/Recipes";
        private const string OrdersFolder = "Assets/Data/Resources/Orders";

        private sealed class RawResourceSpec
        {
            public readonly string AssetFileName;
            public readonly string ProductionFileName;
            public readonly string BiomeFolder;
            public readonly BiomeAffinity Affinity;
            public readonly ResourceTier Tier;
            public readonly string ResourceId;
            public readonly string DisplayName;
            public readonly string Description;
            public readonly int BaseValue;
            public readonly string HexColor;
            public readonly string IconAssetPath;
            public readonly (string speciesKey, AffinityRole role)[] Requirements;

            public RawResourceSpec(
                string assetFileName,
                string productionFileName,
                string biomeFolder,
                BiomeAffinity affinity,
                ResourceTier tier,
                string resourceId,
                string displayName,
                string description,
                int baseValue,
                string hexColor,
                string iconAssetPath,
                params (string speciesKey, AffinityRole role)[] requirements)
            {
                AssetFileName = assetFileName;
                ProductionFileName = productionFileName;
                BiomeFolder = biomeFolder;
                Affinity = affinity;
                Tier = tier;
                ResourceId = resourceId;
                DisplayName = displayName;
                Description = description;
                BaseValue = baseValue;
                HexColor = hexColor;
                IconAssetPath = iconAssetPath;
                Requirements = requirements;
            }
        }

        private sealed class RecipeSpec
        {
            public readonly string ItemFileName;
            public readonly string RecipeFileName;
            public readonly string RecipeId;
            public readonly string OutputResourceId;
            public readonly string DisplayName;
            public readonly string Description;
            public readonly CraftingCategory Category;
            public readonly bool IsEdible;
            public readonly float DurationSeconds;
            public readonly int FeedingExp;
            public readonly int BaseValue;
            public readonly string HexColor;
            public readonly string IconAssetPath;
            public readonly (string resourceId, int amount)[] Inputs;

            public RecipeSpec(
                string itemFileName,
                string recipeFileName,
                string recipeId,
                string outputResourceId,
                string displayName,
                string description,
                CraftingCategory category,
                bool isEdible,
                float durationSeconds,
                int feedingExp,
                int baseValue,
                string hexColor,
                string iconAssetPath,
                params (string resourceId, int amount)[] inputs)
            {
                ItemFileName = itemFileName;
                RecipeFileName = recipeFileName;
                RecipeId = recipeId;
                OutputResourceId = outputResourceId;
                DisplayName = displayName;
                Description = description;
                Category = category;
                IsEdible = isEdible;
                DurationSeconds = durationSeconds;
                FeedingExp = feedingExp;
                BaseValue = baseValue;
                HexColor = hexColor;
                IconAssetPath = iconAssetPath;
                Inputs = inputs;
            }
        }

        private sealed class OrderSpec
        {
            public readonly string FileName;
            public readonly string TemplateId;
            public readonly string CustomerName;
            public readonly Color PortraitColor;
            public readonly float RewardMultiplier;
            public readonly bool IsBaseline;
            public readonly int MinScore;
            public readonly bool IsVip;
            public readonly OrderDifficulty Difficulty;
            public readonly (string resourceId, int min, int max)[] Requirements;

            public OrderSpec(
                string fileName,
                string templateId,
                string customerName,
                Color portraitColor,
                float rewardMultiplier,
                bool isBaseline,
                int minScore,
                bool isVip,
                OrderDifficulty difficulty,
                params (string resourceId, int min, int max)[] requirements)
            {
                FileName = fileName;
                TemplateId = templateId;
                CustomerName = customerName;
                PortraitColor = portraitColor;
                RewardMultiplier = rewardMultiplier;
                IsBaseline = isBaseline;
                MinScore = minScore;
                IsVip = isVip;
                Difficulty = difficulty;
                Requirements = requirements;
            }
        }

        private static readonly RawResourceSpec[] RawSpecs =
        {
            // Crystalglade (4)
            new RawResourceSpec(
                "CrystalSnowBlossom", "Production_CrystalSnowBlossom", "Crystalglade",
                BiomeAffinity.Crystalglade, ResourceTier.Tier1,
                "resource.crystalglade.crystal_snow_blossom", "Crystal Snow-Blossom",
                "A six-petaled translucent crystal blossom gathered among Crystalglade's shimmering canopy.",
                6, "#7CD7FF", "Assets/Acs/Icons/Crystalglade/lumi_t1_crystalglade_crystal_snow_blossom.png",
                ("rimechime", AffinityRole.Primary)),
            new RawResourceSpec(
                "GlacierIceCube", "Production_GlacierIceCube", "Crystalglade",
                BiomeAffinity.Crystalglade, ResourceTier.Tier1,
                "resource.crystalglade.glacier_ice_cube", "Glacier Ice Cube",
                "Pure, slow-melting glacial ice cubes prized for chilled infusions and optical craftsmanship.",
                6, "#8CE4FF", "Assets/Acs/Icons/Crystalglade/lumi_t1_crystalglade_glacier_ice_cube.png",
                ("glacistalk", AffinityRole.Primary)),
            new RawResourceSpec(
                "RimeIceResin", "Production_RimeIceResin", "Crystalglade",
                BiomeAffinity.Crystalglade, ResourceTier.Tier2,
                "resource.crystalglade.rime_ice_resin", "Rime-Ice Resin",
                "Frozen aquamarine sap beads preserving delicate star-shaped frost crystals within.",
                20, "#6CEAD8", "Assets/Acs/Icons/Crystalglade/lumi_t2_crystalglade_rime_ice_resin.png",
                ("rimechime", AffinityRole.Primary), ("glacistalk", AffinityRole.Primary)),
            new RawResourceSpec(
                "ArcticCloudberry", "Production_ArcticCloudberry", "Crystalglade",
                BiomeAffinity.Crystalglade, ResourceTier.Tier2,
                "resource.crystalglade.arctic_cloudberry", "Arctic Cloudberry",
                "Sunlit honey-amber cloudberries nestled inside frost-rimmed boreal calyx leaves.",
                25, "#FFAD3B", "Assets/Acs/Icons/Crystalglade/lumi_t2_crystalglade_arctic_cloudberry.png",
                ("rimechime", AffinityRole.Primary), ("yukiveil", AffinityRole.Secondary), ("laprism", AffinityRole.Secondary)),

            // Driftfloe (4)
            new RawResourceSpec(
                "ArcticIcePearl", "Production_ArcticIcePearl", "Driftfloe",
                BiomeAffinity.Driftfloe, ResourceTier.Tier1,
                "resource.driftfloe.arctic_ice_pearl", "Arctic Ice-Pearl",
                "A lustrous pearlescent ice-pearl formed inside dark midnight-slate glacial shells.",
                6, "#C5E9F8", "Assets/Acs/Icons/Driftfloe/lumi_t1_driftfloe_arctic_ice_pearl.png",
                ("narvelis", AffinityRole.Primary)),
            new RawResourceSpec(
                "FrostLotusRoot", "Production_FrostLotusRoot", "Driftfloe",
                BiomeAffinity.Driftfloe, ResourceTier.Tier1,
                "resource.driftfloe.frost_lotus_root", "Frost-Lotus Root",
                "Crisp chilled lotus rhizome revealing a symmetrical seven-hole frost-jade cross section.",
                6, "#A8ECFA", "Assets/Acs/Icons/Driftfloe/lumi_t1_driftfloe_frost_lotus_root.png",
                ("laprism", AffinityRole.Primary)),
            new RawResourceSpec(
                "GlacialLotusNectar", "Production_GlacialLotusNectar", "Driftfloe",
                BiomeAffinity.Driftfloe, ResourceTier.Tier2,
                "resource.driftfloe.glacial_lotus_nectar", "Glacial Lotus-Nectar",
                "Silky iridescent lotus nectar shimmering with cool turquoise and pastel violet hues.",
                20, "#5CE6F2", "Assets/Acs/Icons/Driftfloe/lumi_t2_driftfloe_glacial_lotus_nectar.png",
                ("narvelis", AffinityRole.Primary), ("laprism", AffinityRole.Primary)),
            new RawResourceSpec(
                "ArcticIceKelp", "Production_ArcticIceKelp", "Driftfloe",
                BiomeAffinity.Driftfloe, ResourceTier.Tier2,
                "resource.driftfloe.arctic_ice_kelp", "Arctic Ice-Kelp",
                "Broad deep-teal marine kelp ribbons fringed with sparkling frost-lace crystals.",
                25, "#2B8DA6", "Assets/Acs/Icons/Driftfloe/lumi_t2_driftfloe_arctic_ice_kelp.png",
                ("laprism", AffinityRole.Primary), ("glacistalk", AffinityRole.Secondary), ("smilofrost", AffinityRole.Secondary)),

            // Frostspire (4)
            new RawResourceSpec(
                "PowderSnowball", "Production_PowderSnowball", "Frostspire",
                BiomeAffinity.Frostspire, ResourceTier.Tier1,
                "resource.frostspire.powder_snowball", "Powder Snowball",
                "Soft, freshly packed alpine snowballs gathered beneath Frostspire's fluttering snow spirits.",
                6, "#CBE7FA", "Assets/Acs/Icons/Frostspire/lumi_t1_frostspire_powder_snowball.png",
                ("yukiveil", AffinityRole.Primary)),
            new RawResourceSpec(
                "AlpineBlueSlate", "Production_AlpineBlueSlate", "Frostspire",
                BiomeAffinity.Frostspire, ResourceTier.Tier1,
                "resource.frostspire.alpine_blue_slate", "Alpine Blue-Slate",
                "Dense blue-charcoal alpine slate slabs cleaved cleanly with pale glacial frost edges.",
                6, "#466580", "Assets/Acs/Icons/Frostspire/lumi_t1_frostspire_alpine_blue_slate.png",
                ("smilofrost", AffinityRole.Primary)),
            new RawResourceSpec(
                "SolfrostBellHerb", "Production_SolfrostBellHerb", "Frostspire",
                BiomeAffinity.Frostspire, ResourceTier.Tier2,
                "resource.frostspire.solfrost_bell_herb", "Solfrost Bell-Herb",
                "A rare arched alpine herb bearing three frosted crystal bells that glow with gentle golden warmth.",
                20, "#FFB84D", "Assets/Acs/Icons/Frostspire/lumi_t2_frostspire_solfrost_bell_herb.png",
                ("yukiveil", AffinityRole.Primary), ("smilofrost", AffinityRole.Primary)),
            new RawResourceSpec(
                "SpireIceQuartz", "Production_SpireIceQuartz", "Frostspire",
                BiomeAffinity.Frostspire, ResourceTier.Tier2,
                "resource.frostspire.spire_ice_quartz", "Spire Ice-Quartz",
                "Towering cobalt-azure hexagonal ice-quartz prisms rooted in dark Frostspire slate.",
                25, "#52CCFF", "Assets/Acs/Icons/Frostspire/lumi_t2_frostspire_spire_ice_quartz.png",
                ("smilofrost", AffinityRole.Primary), ("rimechime", AffinityRole.Secondary), ("narvelis", AffinityRole.Secondary)),

            // Aurorafield Secret Epic (3)
            new RawResourceSpec(
                "AuroraPrismShard", "Production_AuroraPrismShard", "Aurorafield",
                BiomeAffinity.Aurorafield, ResourceTier.Tier1,
                "resource.aurorafield.aurora_prism_shard", "Aurora Prism Shard",
                "An iridescent diamond-cut aurora prism blade shed along Auroradon's celestial trail.",
                45, "#B582FF", "Assets/Acs/Icons/Aurorafield/lumi_t1_aurorafield_aurora_prism_shard.png",
                ("auroradon", AffinityRole.Primary)),
            new RawResourceSpec(
                "LunarSilverFrostDust", "Production_LunarSilverFrostDust", "Aurorafield",
                BiomeAffinity.Aurorafield, ResourceTier.Tier1,
                "resource.aurorafield.lunar_silver_frost_dust", "Lunar Silver-Frost Dust",
                "Fine platinum-silver starlight frost dust drifting in crescent curves beneath Cresselune.",
                45, "#DCE8F8", "Assets/Acs/Icons/Aurorafield/lumi_t1_aurorafield_lunar_silver_frost_dust.png",
                ("cresselune", AffinityRole.Primary)),
            new RawResourceSpec(
                "CelestialAuroraDew", "Production_CelestialAuroraDew", "Aurorafield",
                BiomeAffinity.Aurorafield, ResourceTier.Tier2,
                "resource.aurorafield.celestial_aurora_dew", "Celestial Aurora Dew",
                "A radiant faceted droplet of condensed northern lights formed in the sanctuary of Aurorafield.",
                90, "#4EE6B8", "Assets/Acs/Icons/Aurorafield/lumi_t2_aurorafield_celestial_aurora_dew.png",
                ("auroradon", AffinityRole.Primary), ("cresselune", AffinityRole.Primary))
        };

        private static readonly RecipeSpec[] RecipeSpecs =
        {
            new RecipeSpec(
                "BerrySnowballGelato", "BerrySnowballGelatoRecipe",
                "recipe.food.berry_snowball_gelato", "resource.food.berry_snowball_gelato",
                "Berry Snowball Gelato",
                "Chilled snowball gelato drizzled with sweet nectar essence and tangy dried forest raspberries.",
                CraftingCategory.Food, true, 12f, 180, 115, "#F27999",
                "Assets/Acs/Icons/Products/lumi_product_berry_snowball_gelato.png",
                ("resource.frostspire.powder_snowball", 4),
                ("resource.bloomfield.nectar_essence", 1),
                ("resource.leafwood.dried_raspberries", 1)),
            new RecipeSpec(
                "IcedFrostLotusCooler", "IcedFrostLotusCoolerRecipe",
                "recipe.food.iced_frost_lotus_cooler", "resource.food.iced_frost_lotus_cooler",
                "Iced Frost-Lotus Cooler",
                "Refreshing glacial lotus-root infusion steeped over crystal glacier ice cubes and clear spring water.",
                CraftingCategory.Food, true, 16f, 220, 125, "#67E2F7",
                "Assets/Acs/Icons/Products/lumi_product_iced_frost_lotus_cooler.png",
                ("resource.crystalglade.glacier_ice_cube", 3),
                ("resource.driftfloe.frost_lotus_root", 3),
                ("resource.driftfloe.glacial_lotus_nectar", 1),
                ("resource.streamstone.spring_water", 2)),
            new RecipeSpec(
                "GrandAuroraCloudberryParfait", "GrandAuroraCloudberryParfaitRecipe",
                "recipe.food.grand_aurora_cloudberry_parfait", "resource.food.grand_aurora_cloudberry_parfait",
                "Grand Aurora Cloudberry Parfait",
                "A dazzling layered parfait uniting alpine snowballs, golden cloudberries, tropical cacao, and aurora prism sugar.",
                CraftingCategory.Food, true, 30f, 650, 320, "#FFC25C",
                "Assets/Acs/Icons/Products/lumi_product_grand_aurora_cloudberry_parfait.png",
                ("resource.frostspire.powder_snowball", 3),
                ("resource.crystalglade.arctic_cloudberry", 2),
                ("resource.driftfloe.glacial_lotus_nectar", 2),
                ("resource.food.tropical_cacao_bites", 1),
                ("resource.aurorafield.aurora_prism_shard", 1)),
            new RecipeSpec(
                "CryoPolishedLens", "CryoPolishedLensRecipe",
                "recipe.refined.cryo_polished_lens", "resource.refined.cryo_polished_lens",
                "Cryo-Polished Lens",
                "A razor-clear optical lens ground from spire ice-quartz and desert crystal glass using glacial ice cooling.",
                CraftingCategory.Refined, false, 16f, 0, 260, "#70D6FF",
                "Assets/Acs/Icons/Products/lumi_product_cryo_polished_lens.png",
                ("resource.frostspire.spire_ice_quartz", 3),
                ("resource.crystalglade.glacier_ice_cube", 3),
                ("resource.crystalglade.rime_ice_resin", 2),
                ("resource.refined.desert_crystal_glass", 1)),
            new RecipeSpec(
                "StarSilverFiligree", "StarSilverFiligreeRecipe",
                "recipe.refined.star_silver_filigree", "resource.refined.star_silver_filigree",
                "Star-Silver Filigree",
                "Delicate lunar silver filigree forged over blue-slate molds with ember charcoal warmth.",
                CraftingCategory.Refined, false, 20f, 0, 240, "#D3E2F7",
                "Assets/Acs/Icons/Products/lumi_product_star_silver_filigree.png",
                ("resource.aurorafield.lunar_silver_frost_dust", 3),
                ("resource.frostspire.alpine_blue_slate", 3),
                ("resource.ember.ember_charcoal", 2)),
            new RecipeSpec(
                "HearthBellWarmingTonic", "HearthBellWarmingTonicRecipe",
                "recipe.herbal.hearth_bell_warming_tonic", "resource.herbal.hearth_bell_warming_tonic",
                "Hearth-Bell Warming Tonic",
                "A soothing golden warming draught brewed from Solfrost Bell-Herb and ember pepper to dispel frost chill.",
                CraftingCategory.Herbal, false, 18f, 0, 215, "#FF9E44",
                "Assets/Acs/Icons/Products/lumi_product_hearth_bell_warming_tonic.png",
                ("resource.frostspire.solfrost_bell_herb", 3),
                ("resource.driftfloe.arctic_ice_kelp", 2),
                ("resource.ember.ember_pepper", 2),
                ("resource.streamstone.spring_water", 2)),
            new RecipeSpec(
                "AuroraPanaceaElixir", "AuroraPanaceaElixirRecipe",
                "recipe.herbal.aurora_panacea_elixir", "resource.herbal.aurora_panacea_elixir",
                "Aurora Panacea Elixir",
                "An iridescent celestial elixir uniting aurora dew and herbal essences to restore any creature instantly.",
                CraftingCategory.Herbal, false, 28f, 0, 380, "#6CEAD8",
                "Assets/Acs/Icons/Products/lumi_product_aurora_panacea_elixir.png",
                ("resource.aurorafield.celestial_aurora_dew", 1),
                ("resource.crystalglade.crystal_snow_blossom", 3),
                ("resource.frostspire.solfrost_bell_herb", 2),
                ("resource.herbal.saffron_cactus_elixir", 1)),
            new RecipeSpec(
                "FrostBlossomWindchime", "FrostBlossomWindchimeRecipe",
                "recipe.paper.frost_blossom_windchime", "resource.craft.frost_blossom_windchime",
                "Frost-Blossom Windchime",
                "A melodic chime of crystal snow-blossoms and arctic ice-pearls hung from artisan bark paper ribbons.",
                CraftingCategory.Paper, false, 24f, 0, 185, "#A5C8FF",
                "Assets/Acs/Icons/Products/lumi_product_frost_blossom_windchime.png",
                ("resource.crystalglade.crystal_snow_blossom", 3),
                ("resource.crystalglade.rime_ice_resin", 3),
                ("resource.driftfloe.arctic_ice_pearl", 2),
                ("resource.leafwood.bark_paper", 1)),
            new RecipeSpec(
                "GlacialPrismAstrolabe", "GlacialPrismAstrolabeRecipe",
                "recipe.paper.glacial_prism_astrolabe", "resource.craft.glacial_prism_astrolabe",
                "Glacial Prism Astrolabe",
                "A precision celestial astrolabe pairing a cryo-polished lens with mirage opal mirrors and blue-slate rings.",
                CraftingCategory.Paper, false, 36f, 0, 680, "#59B8F5",
                "Assets/Acs/Icons/Products/lumi_product_glacial_prism_astrolabe.png",
                ("resource.refined.cryo_polished_lens", 1),
                ("resource.frostspire.alpine_blue_slate", 4),
                ("resource.driftfloe.arctic_ice_pearl", 3),
                ("resource.craft.mirage_opal_mirror", 1)),
            new RecipeSpec(
                "CelestialMoonReliquary", "CelestialMoonReliquaryRecipe",
                "recipe.paper.celestial_moon_reliquary", "resource.craft.celestial_moon_reliquary",
                "Celestial Moon Reliquary",
                "A masterwork crescent reliquary cradling celestial aurora dew atop gilded sun-amber filigree.",
                CraftingCategory.Paper, false, 48f, 0, 920, "#C7A6FF",
                "Assets/Acs/Icons/Products/lumi_product_celestial_moon_reliquary.png",
                ("resource.aurorafield.celestial_aurora_dew", 2),
                ("resource.aurorafield.aurora_prism_shard", 3),
                ("resource.refined.star_silver_filigree", 1),
                ("resource.craft.gilded_sun_amber_flask", 1))
        };

        private static readonly OrderSpec[] OrderSpecs =
        {
            new OrderSpec(
                "order_frost_crystalglade_basic", "order_frost_crystalglade_basic", "Crystal Florist",
                new Color(0.32f, 0.65f, 0.85f, 1f), 1.5f, true, 0, false, OrderDifficulty.Easy,
                ("resource.crystalglade.crystal_snow_blossom", 10, 14)),
            new OrderSpec(
                "order_frost_driftfloe_basic", "order_frost_driftfloe_basic", "Glacier Diver",
                new Color(0.18f, 0.56f, 0.72f, 1f), 1.5f, true, 0, false, OrderDifficulty.Easy,
                ("resource.driftfloe.frost_lotus_root", 10, 14)),
            new OrderSpec(
                "order_frost_frostspire_basic", "order_frost_frostspire_basic", "Alpine Mason",
                new Color(0.25f, 0.38f, 0.52f, 1f), 1.5f, true, 0, false, OrderDifficulty.Easy,
                ("resource.frostspire.powder_snowball", 10, 14)),
            new OrderSpec(
                "order_frost_glacier_t2_mix", "order_frost_glacier_t2_mix", "Frostveil Herbalist",
                new Color(0.86f, 0.64f, 0.30f, 1f), 1.65f, false, 30, false, OrderDifficulty.Medium,
                ("resource.crystalglade.arctic_cloudberry", 4, 7),
                ("resource.frostspire.solfrost_bell_herb", 4, 7)),
            new OrderSpec(
                "order_frost_gelato_cooler", "order_frost_gelato_cooler", "Winter Confectioner",
                new Color(0.82f, 0.45f, 0.62f, 1f), 1.75f, false, 45, false, OrderDifficulty.Medium,
                ("resource.food.berry_snowball_gelato", 2, 3),
                ("resource.food.iced_frost_lotus_cooler", 2, 3)),
            new OrderSpec(
                "order_frost_warming_apothecaries", "order_frost_warming_apothecaries", "Hearth Healer",
                new Color(0.90f, 0.52f, 0.24f, 1f), 1.8f, false, 65, false, OrderDifficulty.Hard,
                ("resource.herbal.hearth_bell_warming_tonic", 2, 3),
                ("resource.craft.frost_blossom_windchime", 1, 2)),
            new OrderSpec(
                "order_frost_astrolabe_scholar", "order_frost_astrolabe_scholar", "Aurora Astronomer",
                new Color(0.45f, 0.58f, 0.90f, 1f), 1.85f, false, 95, false, OrderDifficulty.Hard,
                ("resource.craft.glacial_prism_astrolabe", 1, 2),
                ("resource.refined.cryo_polished_lens", 1, 2)),
            new OrderSpec(
                "order_frost_celestial_vip", "order_frost_celestial_vip", "Celestial Envoy",
                new Color(0.68f, 0.48f, 0.92f, 1f), 2.0f, false, 120, true, OrderDifficulty.Vip,
                ("resource.craft.celestial_moon_reliquary", 1, 1),
                ("resource.herbal.aurora_panacea_elixir", 1, 2))
        };

        [MenuItem("Tools/LumiWorld/Island 4/Rebuild Island 4 Economy (15 Raw, 10 Recipes, 8 Orders)")]
        public static void RebuildEconomyOnly()
        {
            var failures = new List<string>();
            RebuildEconomy(null, failures);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (failures.Count > 0)
                throw new InvalidOperationException("[Island4Economy] Failed:\n" + string.Join("\n", failures));

            Debug.Log("[Island4Economy] Successfully built & verified 15 Raw Resources, 15 Production Defs, 10 Cross-Island Recipes, and 8 Frostveil Orders!");
        }

        public static void RebuildEconomy(IReadOnlyList<NatureHabitatDefinition> frostHabitats, List<string> failures)
        {
            EnsureFolder(RawResourcesRoot);
            EnsureFolder(ProductionDefsFolder);
            EnsureFolder(CraftedItemsFolder);
            EnsureFolder(CraftedRecipesFolder);
            EnsureFolder(OrdersFolder);

            var allResourcesById = new Dictionary<string, ResourceData>(StringComparer.Ordinal);
            var frostProdDefs = new List<ResourceProductionDefinition>();

            // 1. Upsert 15 Raw ResourceData + 15 ResourceProductionDefinition
            foreach (RawResourceSpec spec in RawSpecs)
            {
                string biomeDir = $"{RawResourcesRoot}/{spec.BiomeFolder}";
                EnsureFolder(biomeDir);

                Sprite icon = LoadAndEnsureIconSprite(spec.IconAssetPath, failures);
                string resPath = $"{biomeDir}/{spec.AssetFileName}.asset";
                ResourceData res = LoadOrCreate<ResourceData>(resPath);
                res.resourceID = spec.ResourceId;
                res.resourceName = spec.DisplayName;
                res.description = spec.Description;
                res.icon = icon;
                res.hexColor = spec.HexColor;
                res.resourceColor = ParseColor(spec.HexColor);
                res.baseValue = spec.BaseValue;
                res.maxStackSize = 999;
                EditorUtility.SetDirty(res);
                allResourcesById[spec.ResourceId] = res;

                string prodPath = $"{ProductionDefsFolder}/{spec.ProductionFileName}.asset";
                ResourceProductionDefinition prod = LoadOrCreate<ResourceProductionDefinition>(prodPath);
                prod.resource = res;
                prod.tier = spec.Tier;
                prod.affinity = spec.Affinity;
                prod.isEnabled = true;
                prod.requirements = new List<SpeciesProductionRequirement>();
                foreach (var req in spec.Requirements)
                {
                    prod.requirements.Add(new SpeciesProductionRequirement
                    {
                        gddSpeciesKey = req.speciesKey,
                        role = req.role,
                        minimumCount = 1
                    });
                }
                EditorUtility.SetDirty(prod);
                frostProdDefs.Add(prod);
            }

            // 2. Upsert ResourceProductionCatalog (4 Frostveil Habitats + 15 Frostveil Resources)
            UpsertProductionCatalog(frostHabitats, frostProdDefs, failures);

            // 3. Upsert 10 Crafted ResourceData + 10 CraftingRecipeData
            foreach (RecipeSpec spec in RecipeSpecs)
            {
                Sprite icon = LoadAndEnsureIconSprite(spec.IconAssetPath, failures);

                string itemPath = $"{CraftedItemsFolder}/{spec.ItemFileName}.asset";
                ResourceData outRes = LoadOrCreate<ResourceData>(itemPath);
                outRes.resourceID = spec.OutputResourceId;
                outRes.resourceName = spec.DisplayName;
                outRes.description = spec.Description;
                outRes.icon = icon;
                outRes.hexColor = spec.HexColor;
                outRes.resourceColor = ParseColor(spec.HexColor);
                outRes.baseValue = spec.BaseValue;
                outRes.maxStackSize = 999;
                EditorUtility.SetDirty(outRes);
                allResourcesById[spec.OutputResourceId] = outRes;

                string recipePath = $"{CraftedRecipesFolder}/{spec.RecipeFileName}.asset";
                CraftingRecipeData recipe = LoadOrCreate<CraftingRecipeData>(recipePath);
                recipe.recipeID = spec.RecipeId;
                recipe.recipeName = spec.DisplayName;
                recipe.description = spec.Description;
                recipe.category = spec.Category;
                recipe.recipeIcon = icon;
                recipe.outputResource = outRes;
                recipe.outputAmount = 1;
                recipe.isEdible = spec.IsEdible;
                recipe.craftDurationSeconds = spec.DurationSeconds;
                recipe.feedingExpBonus = spec.FeedingExp;
                recipe.inputs = new List<ResourceStack>();
                foreach (var inp in spec.Inputs)
                {
                    recipe.inputs.Add(new ResourceStack { resourceId = inp.resourceId, amount = inp.amount });
                }
                EditorUtility.SetDirty(recipe);
            }

            // 4. Upsert 8 Frostveil OrderTemplates
            foreach (OrderSpec spec in OrderSpecs)
            {
                string orderPath = $"{OrdersFolder}/{spec.FileName}.asset";
                OrderTemplate order = LoadOrCreate<OrderTemplate>(orderPath);
                order.templateId = spec.TemplateId;
                order.customerName = spec.CustomerName;
                order.portrait = null;
                order.portraitColor = spec.PortraitColor;
                order.rewardMultiplier = spec.RewardMultiplier;
                order.isBaseline = spec.IsBaseline;
                order.minScoreRequired = spec.MinScore;
                order.isVipOrder = spec.IsVip;
                order.difficulty = spec.Difficulty;
                order.requirements = new List<OrderRequirement>();
                foreach (var req in spec.Requirements)
                {
                    if (!allResourcesById.TryGetValue(req.resourceId, out ResourceData res) || res == null)
                    {
                        failures.Add($"[Island4Economy] Order '{spec.TemplateId}' missing ResourceData for '{req.resourceId}'.");
                        continue;
                    }
                    order.requirements.Add(new OrderRequirement
                    {
                        resource = res,
                        minAmount = req.min,
                        maxAmount = req.max
                    });
                }
                EditorUtility.SetDirty(order);
            }

            // 5. Verify ResourceCatalogValidator passes cleanly for Frostveil (log pre-existing non-Frostveil issues as warnings)
            ResourceProductionCatalog catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(ProductionCatalogPath);
            if (catalog != null)
            {
                ResourceCatalogValidationResult validation = ResourceCatalogValidator.Validate(catalog, requireCompleteDesignReference: false);
                foreach (string err in validation.errors)
                {
                    if (IsFrostveilValidationMessage(err))
                        failures.Add($"[ResourceCatalogValidator] {err}");
                    else
                        Debug.LogWarning($"[Island4Economy] Pre-existing non-Frostveil validator issue (left untouched): {err}");
                }
            }
            else
            {
                failures.Add($"[Island4Economy] Missing ResourceProductionCatalog at '{ProductionCatalogPath}'.");
            }
        }

        private static bool IsFrostveilValidationMessage(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return false;
            string lower = msg.ToLowerInvariant();
            string[] frostTokens =
            {
                "frost", "crystalglade", "frostspire", "driftfloe", "aurorafield",
                "rimechime", "glacistalk", "narvelis", "laprism", "yukiveil", "smilofrost", "auroradon", "cresselune"
            };
            for (int i = 0; i < frostTokens.Length; i++)
            {
                if (lower.Contains(frostTokens[i])) return true;
            }
            return false;
        }

        private static void UpsertProductionCatalog(
            IReadOnlyList<NatureHabitatDefinition> frostHabitats,
            List<ResourceProductionDefinition> frostProdDefs,
            List<string> failures)
        {
            ResourceProductionCatalog catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(ProductionCatalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island4Economy] Missing ResourceProductionCatalog at '{ProductionCatalogPath}'.");
                return;
            }

            if (catalog.habitats == null) catalog.habitats = new List<NatureHabitatDefinition>();
            if (catalog.resources == null) catalog.resources = new List<ResourceProductionDefinition>();

            if (frostHabitats != null && frostHabitats.Count > 0)
            {
                catalog.habitats.RemoveAll(h => h != null && h.island == HabitatIsland.Frost);
                foreach (NatureHabitatDefinition hab in frostHabitats)
                {
                    if (hab != null && !catalog.habitats.Contains(hab))
                        catalog.habitats.Add(hab);
                }
            }

            var frostResIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var def in frostProdDefs)
            {
                if (def != null && !string.IsNullOrEmpty(def.ResourceId))
                    frostResIds.Add(def.ResourceId);
            }

            catalog.resources.RemoveAll(r => r != null && (frostResIds.Contains(r.ResourceId) || HabitatDataRules.GetIsland(r.affinity) == HabitatIsland.Frost));
            foreach (var def in frostProdDefs)
            {
                if (def != null)
                    catalog.resources.Add(def);
            }

            EditorUtility.SetDirty(catalog);
        }

        private static Sprite LoadAndEnsureIconSprite(string assetPath, List<string> failures)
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
                failures.Add($"[Island4Economy] Missing Sprite icon at '{assetPath}'.");
            return sp;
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

        private static Color ParseColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
