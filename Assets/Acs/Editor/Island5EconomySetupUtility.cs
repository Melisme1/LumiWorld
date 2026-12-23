using System;
using System.Collections.Generic;
using System.IO;
using LumiWorld.Economy.Crafting;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Idempotently builds and verifies all Island 5 (Solumbra) Economy assets
    /// per docs/LumiWorld_Island5_Icon_Prompts.md (Locked 2026-12-23):
    ///   - 20 Raw ResourceData assets (14 T1 [12 Basic + 2 Legend] + 6 T2 across 6 Solumbra Biomes)
    ///   - 20 ResourceProductionDefinition assets + ResourceProductionCatalog upsert
    ///   - 12 Cross-Island Crafted ResourceData + 12 CraftingRecipeData assets (S1-S12, 0 orphans;
    ///     BOTH S7 Lunar Mist Calming Draught & S8 Golden Dawn Vitality Elixir cure EclipseSickness!)
    ///   - 10 Solumbra OrderTemplate assets (6 Baseline Day/Night T1, 2 Mid T2/Crafted, 2 Legend VIP)
    ///   - Enforces AGENTS.md Section 5 (Sprite/Single/Kaiser/Trilinear/512) on all 32 icons.
    /// </summary>
    public static class Island5EconomySetupUtility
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
            // Eden Day (4: 2 Basic T1 + 1 Legend T1 + 1 T2)
            new RawResourceSpec(
                "SunRosePetal", "Production_SunRosePetal", "EdenDay",
                BiomeAffinity.EdenDay, ResourceTier.Tier1,
                "resource.edenday.sun_rose_petal", "Sun-Rose Petal",
                "Velvety peach-gold petals warmed beneath Eden's rose stained-glass sanctuary.",
                8, "#FF8E6B", "Assets/Acs/Icons/EdenDay/lumi_t1_edenday_sun_rose_petal.png",
                ("aurekit", AffinityRole.Primary)),
            new RawResourceSpec(
                "VitrauxGlassRibbon", "Production_VitrauxGlassRibbon", "EdenDay",
                BiomeAffinity.EdenDay, ResourceTier.Tier1,
                "resource.edenday.vitraux_glass_ribbon", "Vitraux Glass-Ribbon",
                "Luminous cathedral stained-glass mosaic shards bound in burnished brass.",
                8, "#FFB938", "Assets/Acs/Icons/EdenDay/lumi_t1_edenday_vitraux_glass_ribbon.png",
                ("ophadove", AffinityRole.Primary)),
            new RawResourceSpec(
                "SolarKintsugiFeather", "Production_SolarKintsugiFeather", "EdenDay",
                BiomeAffinity.EdenDay, ResourceTier.Tier1,
                "resource.edenday.solar_kintsugi_feather", "Solar Kintsugi-Feather",
                "A sovereign mythic plume traced with molten-gold Kintsugi veins, shed by Seraphleo.",
                65, "#FFD24C", "Assets/Acs/Icons/EdenDay/lumi_t1_edenday_solar_kintsugi_feather.png",
                ("seraphleo", AffinityRole.Primary)),
            new RawResourceSpec(
                "SunFigAmbrosia", "Production_SunFigAmbrosia", "EdenDay",
                BiomeAffinity.EdenDay, ResourceTier.Tier2,
                "resource.edenday.sun_fig_ambrosia", "Sun-Fig Ambrosia",
                "Honeyed golden-amber Eden figs bursting with glistening ruby-peach nectar.",
                28, "#F2B649", "Assets/Acs/Icons/EdenDay/lumi_t2_edenday_sun_fig_ambrosia.png",
                ("aurekit", AffinityRole.Primary), ("ophadove", AffinityRole.Primary)),

            // Eden Night (3: 2 Basic T1 + 1 T2)
            new RawResourceSpec(
                "NightBloomingMoonflower", "Production_NightBloomingMoonflower", "EdenNight",
                BiomeAffinity.EdenNight, ResourceTier.Tier1,
                "resource.edennight.night_moonflower", "Night-Blooming Moonflower",
                "A five-pointed nocturnal star-blossom opening exclusively under twilight skies.",
                8, "#8D8CF2", "Assets/Acs/Icons/EdenNight/lumi_t1_edennight_night_moonflower.png",
                ("triumbra", AffinityRole.Primary)),
            new RawResourceSpec(
                "SlumberStarWool", "Production_SlumberStarWool", "EdenNight",
                BiomeAffinity.EdenNight, ResourceTier.Tier1,
                "resource.edennight.slumber_star_wool", "Slumber Star-Wool",
                "Ultra-plush twilight dream-wool speckled with tiny nestled starlight sparks.",
                8, "#8B7BE0", "Assets/Acs/Icons/EdenNight/lumi_t1_edennight_slumber_star_wool.png",
                ("somnursa", AffinityRole.Primary)),
            new RawResourceSpec(
                "ShadowLanternWax", "Production_ShadowLanternWax", "EdenNight",
                BiomeAffinity.EdenNight, ResourceTier.Tier2,
                "resource.edennight.shadow_lantern_wax", "Shadow-Lantern Wax",
                "Marbled indigo-and-amber beeswax that casts cozy mythic shadow patterns when lit.",
                28, "#FFBA42", "Assets/Acs/Icons/EdenNight/lumi_t2_edennight_shadow_lantern_wax.png",
                ("triumbra", AffinityRole.Primary), ("somnursa", AffinityRole.Primary)),

            // Mothhaven Day (3: 2 Basic T1 + 1 T2)
            new RawResourceSpec(
                "SpunGoldSilkCocoon", "Production_SpunGoldSilkCocoon", "MothhavenDay",
                BiomeAffinity.MothhavenDay, ResourceTier.Tier1,
                "resource.mothhavenday.spun_gold_cocoon", "Spun-Gold Silk Cocoon",
                "An enchanted woven golden silk cocoon shimmering with warm firefly light inside.",
                8, "#E8A838", "Assets/Acs/Icons/MothhavenDay/lumi_t1_mothhavenday_spun_gold_cocoon.png",
                ("cocoshell", AffinityRole.Primary)),
            new RawResourceSpec(
                "GoldenFiddleheadFern", "Production_GoldenFiddleheadFern", "MothhavenDay",
                BiomeAffinity.MothhavenDay, ResourceTier.Tier1,
                "resource.mothhavenday.golden_fiddlehead", "Golden Fiddlehead Fern",
                "Tender spiral fern shoots dusted with sunlit golden pollen from Mothhaven's mossy paths.",
                8, "#E6C43B", "Assets/Acs/Icons/MothhavenDay/lumi_t1_mothhavenday_golden_fiddlehead.png",
                ("aurekirin", AffinityRole.Primary)),
            new RawResourceSpec(
                "GoldenSilkHoneycomb", "Production_GoldenSilkHoneycomb", "MothhavenDay",
                BiomeAffinity.MothhavenDay, ResourceTier.Tier2,
                "resource.mothhavenday.silk_honeycomb", "Golden Silk-Honeycomb",
                "Hexagonal fairy-forest honeycomb brimming with sunlit nectar and fine spun-gold silk.",
                28, "#FFA929", "Assets/Acs/Icons/MothhavenDay/lumi_t2_mothhavenday_silk_honeycomb.png",
                ("cocoshell", AffinityRole.Primary), ("aurekirin", AffinityRole.Primary)),

            // Mothhaven Night (3: 2 Basic T1 + 1 T2)
            new RawResourceSpec(
                "LunaMothWingscale", "Production_LunaMothWingscale", "MothhavenNight",
                BiomeAffinity.MothhavenNight, ResourceTier.Tier1,
                "resource.mothhavennight.lunamoth_wingscale", "Luna-Moth Wingscale",
                "Velvety iridescent aqua-and-violet moth wing scales stamped with pale crescent moons.",
                8, "#9A6BFF", "Assets/Acs/Icons/MothhavenNight/lumi_t1_mothhavennight_lunamoth_wingscale.png",
                ("faeluna", AffinityRole.Primary)),
            new RawResourceSpec(
                "BiolumeFairyCap", "Production_BiolumeFairyCap", "MothhavenNight",
                BiomeAffinity.MothhavenNight, ResourceTier.Tier1,
                "resource.mothhavennight.biolume_fairy_cap", "Biolume Fairy-Cap",
                "Enchanted amethyst fairy-forest mushrooms radiating gentle aqua-cyan bioluminescence.",
                8, "#4DF2E6", "Assets/Acs/Icons/MothhavenNight/lumi_t1_mothhavennight_biolume_fairy_cap.png",
                ("bakudrift", AffinityRole.Primary)),
            new RawResourceSpec(
                "DreamMistSporepod", "Production_DreamMistSporepod", "MothhavenNight",
                BiomeAffinity.MothhavenNight, ResourceTier.Tier2,
                "resource.mothhavennight.dream_mist_sporepod", "Dream-Mist Sporepod",
                "A ribbed twilight seedpod cradling a swirling lilac-and-aqua orb of calming dream mist.",
                28, "#C28CFF", "Assets/Acs/Icons/MothhavenNight/lumi_t2_mothhavennight_dream_mist_sporepod.png",
                ("faeluna", AffinityRole.Primary), ("bakudrift", AffinityRole.Primary)),

            // Starwell Day (3: 2 Basic T1 + 1 T2)
            new RawResourceSpec(
                "GildedOrigamiLeaf", "Production_GildedOrigamiLeaf", "StarwellDay",
                BiomeAffinity.StarwellDay, ResourceTier.Tier1,
                "resource.starwellday.gilded_origami_leaf", "Gilded Origami-Leaf",
                "A crisp four-pointed star folded from gold-leaf parchment glowing turquoise along its creases.",
                8, "#E8AE3A", "Assets/Acs/Icons/StarwellDay/lumi_t1_starwellday_gilded_origami_leaf.png",
                ("orisun", AffinityRole.Primary)),
            new RawResourceSpec(
                "SunChimeBrassRing", "Production_SunChimeBrassRing", "StarwellDay",
                BiomeAffinity.StarwellDay, ResourceTier.Tier1,
                "resource.starwellday.sunchime_brass_ring", "Sun-Chime Brass Ring",
                "Interlocking antique-brass miniature armillary rings cradling a melodic golden star-bell.",
                8, "#EAA832", "Assets/Acs/Icons/StarwellDay/lumi_t1_starwellday_sunchime_brass_ring.png",
                ("astrabell", AffinityRole.Primary)),
            new RawResourceSpec(
                "LiquidSunCaustic", "Production_LiquidSunCaustic", "StarwellDay",
                BiomeAffinity.StarwellDay, ResourceTier.Tier2,
                "resource.starwellday.liquid_suncaustic", "Liquid Sun-Caustic",
                "A weightless turquoise wave curling around a dense floating drop of molten liquid sunlight.",
                28, "#4BE3E3", "Assets/Acs/Icons/StarwellDay/lumi_t2_starwellday_liquid_suncaustic.png",
                ("orisun", AffinityRole.Primary), ("astrabell", AffinityRole.Primary)),

            // Starwell Night (4: 2 Basic T1 + 1 Legend T1 + 1 T2)
            new RawResourceSpec(
                "PulsarStarFilament", "Production_PulsarStarFilament", "StarwellNight",
                BiomeAffinity.StarwellNight, ResourceTier.Tier1,
                "resource.starwellnight.pulsar_star_filament", "Pulsar Star-Filament",
                "Gossamer nebula-silk filament harvested from Auremedusa's shimmering constellation veil.",
                8, "#B84DFF", "Assets/Acs/Icons/StarwellNight/lumi_t1_starwellnight_pulsar_star_filament.png",
                ("auremedusa", AffinityRole.Primary)),
            new RawResourceSpec(
                "AbyssalStarLanternSeed", "Production_AbyssalStarLanternSeed", "StarwellNight",
                BiomeAffinity.StarwellNight, ResourceTier.Tier1,
                "resource.starwellnight.star_lantern_seed", "Abyssal Star-Lantern Seed",
                "A luminous crystal orb wrapped in moon-silver filigree containing an eight-pointed star kernel.",
                8, "#59EFFF", "Assets/Acs/Icons/StarwellNight/lumi_t1_starwellnight_star_lantern_seed.png",
                ("astralevi", AffinityRole.Primary)),
            new RawResourceSpec(
                "UmbralEclipseTear", "Production_UmbralEclipseTear", "StarwellNight",
                BiomeAffinity.StarwellNight, ResourceTier.Tier1,
                "resource.starwellnight.umbral_eclipse_tear", "Umbral Eclipse Tear",
                "A sovereign obsidian-amethyst teardrop crystal housing Eclipsar's blazing golden-violet eclipse core.",
                65, "#7B3FD6", "Assets/Acs/Icons/StarwellNight/lumi_t1_starwellnight_umbral_eclipse_tear.png",
                ("eclipsar", AffinityRole.Primary)),
            new RawResourceSpec(
                "NebulaStarSalt", "Production_NebulaStarSalt", "StarwellNight",
                BiomeAffinity.StarwellNight, ResourceTier.Tier2,
                "resource.starwellnight.nebula_star_salt", "Nebula Star-Salt",
                "Flat star-faceted cosmic indigo salt flakes crystallized from Starwell's swirling galaxy basin.",
                28, "#8E57F0", "Assets/Acs/Icons/StarwellNight/lumi_t2_starwellnight_nebula_star_salt.png",
                ("auremedusa", AffinityRole.Primary), ("astralevi", AffinityRole.Primary))
        };

        private static readonly RecipeSpec[] RecipeSpecs =
        {
            // Food (S1-S3)
            new RecipeSpec(
                "SunFigHoneyTartlet", "SunFigHoneyTartletRecipe",
                "recipe.food.sun_fig_honey_tartlet", "resource.food.sun_fig_honey_tartlet",
                "Sun-Fig Honey Tartlet",
                "A golden fluted tartlet crowned with sliced Eden sun-figs, spun-gold honey, and fragrant sun-rose petals.",
                CraftingCategory.Food, true, 18f, 360, 260, "#FFB833",
                "Assets/Acs/Icons/Products/lumi_product_sun_fig_honey_tartlet.png",
                ("resource.edenday.sun_fig_ambrosia", 2),
                ("resource.mothhavenday.silk_honeycomb", 2),
                ("resource.edenday.sun_rose_petal", 3),
                ("resource.plain.wheat_flour", 2)),
            new RecipeSpec(
                "BiolumeFiddleheadSoup", "BiolumeFiddleheadSoupRecipe",
                "recipe.food.biolume_fiddlehead_soup", "resource.food.biolume_fiddlehead_soup",
                "Biolume Fiddlehead Soup",
                "A cozy enchanted broth uniting luminous fairy-cap mushrooms, curled golden fiddleheads, and nebula star-salt.",
                CraftingCategory.Food, true, 16f, 320, 230, "#5CEAE6",
                "Assets/Acs/Icons/Products/lumi_product_biolume_fiddlehead_soup.png",
                ("resource.mothhavennight.biolume_fairy_cap", 4),
                ("resource.mothhavenday.golden_fiddlehead", 4),
                ("resource.starwellnight.nebula_star_salt", 1),
                ("resource.streamstone.spring_water", 2)),
            new RecipeSpec(
                "SolumbraStarlightCake", "SolumbraStarlightCakeRecipe",
                "recipe.food.solumbra_starlight_cake", "resource.food.solumbra_starlight_cake",
                "Solumbra Starlight Cake",
                "A sumptuous two-tier Yin-Yang mirror-glaze dessert uniting golden honey sunlight and cosmic galaxy stardust.",
                CraftingCategory.Food, true, 36f, 950, 540, "#9452EB",
                "Assets/Acs/Icons/Products/lumi_product_solumbra_starlight_cake.png",
                ("resource.edenday.sun_fig_ambrosia", 2),
                ("resource.starwellnight.nebula_star_salt", 2),
                ("resource.mothhavenday.silk_honeycomb", 2),
                ("resource.crystalglade.arctic_cloudberry", 2),
                ("resource.food.baobab_pomegranate_tart", 1)),

            // Refined (S4-S6)
            new RecipeSpec(
                "SolSilkBrocade", "SolSilkBrocadeRecipe",
                "recipe.refined.sol_silk_brocade", "resource.refined.sol_silk_brocade",
                "Sol-Silk Brocade",
                "Dual-faced enchanted brocade combining spun-gold silk cocoons, plush star-wool, and pulsar filaments.",
                CraftingCategory.Refined, false, 18f, 0, 220, "#F0B53C",
                "Assets/Acs/Icons/Products/lumi_product_sol_silk_brocade.png",
                ("resource.mothhavenday.spun_gold_cocoon", 4),
                ("resource.edennight.slumber_star_wool", 4),
                ("resource.starwellnight.pulsar_star_filament", 2)),
            new RecipeSpec(
                "PrismGlassBrassFrame", "PrismGlassBrassFrameRecipe",
                "recipe.refined.prism_glass_brass_frame", "resource.refined.prism_glass_brass_frame",
                "Prism-Glass Brass Frame",
                "An arched cathedral frame forged from burnished brass rings and glowing rose-amber stained glass.",
                CraftingCategory.Refined, false, 22f, 0, 340, "#FFD147",
                "Assets/Acs/Icons/Products/lumi_product_prism_glass_brass_frame.png",
                ("resource.edenday.vitraux_glass_ribbon", 4),
                ("resource.starwellday.sunchime_brass_ring", 3),
                ("resource.refined.desert_crystal_glass", 1),
                ("resource.ember.ember_charcoal", 2)),
            new RecipeSpec(
                "NocturnalStarInk", "NocturnalStarInkRecipe",
                "recipe.refined.nocturnal_star_ink", "resource.refined.nocturnal_star_ink",
                "Nocturnal Star-Ink",
                "Swirling midnight-indigo cosmic ink infused with luna-moth scales, shadow-lantern wax, and star-silver filigree.",
                CraftingCategory.Refined, false, 24f, 0, 380, "#7F47E8",
                "Assets/Acs/Icons/Products/lumi_product_nocturnal_star_ink.png",
                ("resource.mothhavennight.lunamoth_wingscale", 4),
                ("resource.edennight.shadow_lantern_wax", 2),
                ("resource.starwellnight.star_lantern_seed", 3),
                ("resource.refined.star_silver_filigree", 1)),

            // Herbal Medicines (S7 Night + S8 Day — BOTH cure EclipseSickness!)
            new RecipeSpec(
                "LunarMistCalmingDraught", "LunarMistCalmingDraughtRecipe",
                "recipe.herbal.lunar_mist_calming_draught", "resource.herbal.lunar_mist_calming_draught",
                "Lunar Mist Calming Draught",
                "A soothing crescent-flask nocturnal remedy that dispels Eclipse Sickness using Mothhaven and Eden Night botanicals.",
                CraftingCategory.Herbal, false, 20f, 0, 290, "#4AF0E6",
                "Assets/Acs/Icons/Products/lumi_product_lunar_mist_calming_draught.png",
                ("resource.mothhavennight.dream_mist_sporepod", 3),
                ("resource.edennight.night_moonflower", 4),
                ("resource.mothhavennight.biolume_fairy_cap", 2),
                ("resource.driftfloe.glacial_lotus_nectar", 1)),
            new RecipeSpec(
                "GoldenDawnVitalityElixir", "GoldenDawnVitalityElixirRecipe",
                "recipe.herbal.golden_dawn_vitality_elixir", "resource.herbal.golden_dawn_vitality_elixir",
                "Golden Dawn Vitality Elixir",
                "A radiant sun-disc daylight remedy that cures Eclipse Sickness using Starwell and Eden Day essences.",
                CraftingCategory.Herbal, false, 20f, 0, 290, "#FFC933",
                "Assets/Acs/Icons/Products/lumi_product_golden_dawn_vitality_elixir.png",
                ("resource.starwellday.liquid_suncaustic", 3),
                ("resource.edenday.sun_rose_petal", 4),
                ("resource.mothhavenday.golden_fiddlehead", 2),
                ("resource.frostspire.solfrost_bell_herb", 1)),

            // Paper / Relics (S9-S12)
            new RecipeSpec(
                "OrigamiStarChartScroll", "OrigamiStarChartScrollRecipe",
                "recipe.paper.origami_star_chart_scroll", "resource.craft.origami_star_chart_scroll",
                "Origami Star-Chart Scroll",
                "A gilded origami-pleated star-chart inked with Nocturnal Star-Ink and capped with Mirage Opal rollers.",
                CraftingCategory.Paper, false, 28f, 0, 520, "#F0D79E",
                "Assets/Acs/Icons/Products/lumi_product_origami_star_chart_scroll.png",
                ("resource.starwellday.gilded_origami_leaf", 4),
                ("resource.refined.nocturnal_star_ink", 1),
                ("resource.craft.pressed_flower_paper", 1),
                ("resource.oasis.mirage_opal", 2)),
            new RecipeSpec(
                "ShadowLanternDreamcatcher", "ShadowLanternDreamcatcherRecipe",
                "recipe.paper.shadow_lantern_dreamcatcher", "resource.craft.shadow_lantern_dreamcatcher",
                "Shadow-Lantern Dreamcatcher",
                "A cozy nocturnal shadow-lantern lined in Sol-Silk Brocade with iridescent luna-moth scale chimes.",
                CraftingCategory.Paper, false, 34f, 0, 680, "#9D6BFF",
                "Assets/Acs/Icons/Products/lumi_product_shadow_lantern_dreamcatcher.png",
                ("resource.edennight.shadow_lantern_wax", 2),
                ("resource.refined.sol_silk_brocade", 1),
                ("resource.mothhavennight.lunamoth_wingscale", 3),
                ("resource.mothhavennight.dream_mist_sporepod", 2),
                ("resource.craft.frost_blossom_windchime", 1)),
            new RecipeSpec(
                "SeraphicSolarOrrery", "SeraphicSolarOrreryRecipe",
                "recipe.paper.seraphic_solar_orrery", "resource.craft.seraphic_solar_orrery",
                "Seraphic Solar Orrery",
                "A museum-grade mechanical solar orrery honoring Seraphleo, winged with molten-gold Kintsugi feathers.",
                CraftingCategory.Paper, false, 52f, 0, 1280, "#F5B832",
                "Assets/Acs/Icons/Products/lumi_product_seraphic_solar_orrery.png",
                ("resource.edenday.solar_kintsugi_feather", 2),
                ("resource.refined.prism_glass_brass_frame", 1),
                ("resource.starwellday.liquid_suncaustic", 2),
                ("resource.starwellday.sunchime_brass_ring", 3),
                ("resource.craft.glacial_prism_astrolabe", 1)),
            new RecipeSpec(
                "UmbralEclipseReliquary", "UmbralEclipseReliquaryRecipe",
                "recipe.paper.umbral_eclipse_reliquary", "resource.craft.umbral_eclipse_reliquary",
                "Umbral Eclipse Reliquary",
                "The grand cosmic reliquary honoring Eclipsar, suspending an Umbral Eclipse Tear amid pulsar nebula filaments.",
                CraftingCategory.Paper, false, 56f, 0, 1450, "#8645E8",
                "Assets/Acs/Icons/Products/lumi_product_umbral_eclipse_reliquary.png",
                ("resource.starwellnight.umbral_eclipse_tear", 2),
                ("resource.refined.nocturnal_star_ink", 1),
                ("resource.starwellnight.pulsar_star_filament", 3),
                ("resource.starwellnight.star_lantern_seed", 3),
                ("resource.craft.celestial_moon_reliquary", 1))
        };

        private static readonly OrderSpec[] OrderSpecs =
        {
            new OrderSpec(
                "order_solumbra_eden_day_basic", "order_solumbra_eden_day_basic", "Rose Glassmaker",
                new Color(0.95f, 0.58f, 0.45f, 1f), 1.55f, true, 0, false, OrderDifficulty.Easy,
                ("resource.edenday.sun_rose_petal", 10, 14)),
            new OrderSpec(
                "order_solumbra_eden_night_basic", "order_solumbra_eden_night_basic", "Twilight Weaver",
                new Color(0.55f, 0.52f, 0.88f, 1f), 1.55f, true, 0, false, OrderDifficulty.Easy,
                ("resource.edennight.slumber_star_wool", 10, 14)),
            new OrderSpec(
                "order_solumbra_moth_day_basic", "order_solumbra_moth_day_basic", "Golden Silksmith",
                new Color(0.90f, 0.72f, 0.25f, 1f), 1.55f, true, 0, false, OrderDifficulty.Easy,
                ("resource.mothhavenday.spun_gold_cocoon", 10, 14)),
            new OrderSpec(
                "order_solumbra_moth_night_basic", "order_solumbra_moth_night_basic", "Nocturne Forager",
                new Color(0.35f, 0.86f, 0.82f, 1f), 1.55f, true, 0, false, OrderDifficulty.Easy,
                ("resource.mothhavennight.biolume_fairy_cap", 10, 14)),
            new OrderSpec(
                "order_solumbra_starwell_day_basic", "order_solumbra_starwell_day_basic", "Origami Cartographer",
                new Color(0.28f, 0.78f, 0.80f, 1f), 1.55f, true, 0, false, OrderDifficulty.Easy,
                ("resource.starwellday.gilded_origami_leaf", 10, 14)),
            new OrderSpec(
                "order_solumbra_starwell_night_basic", "order_solumbra_starwell_night_basic", "Nebula Lanternkeeper",
                new Color(0.58f, 0.42f, 0.94f, 1f), 1.55f, true, 0, false, OrderDifficulty.Easy,
                ("resource.starwellnight.star_lantern_seed", 10, 14)),
            new OrderSpec(
                "order_solumbra_feast_duet", "order_solumbra_feast_duet", "Solumbra Patissier",
                new Color(0.94f, 0.70f, 0.34f, 1f), 1.75f, false, 60, false, OrderDifficulty.Medium,
                ("resource.food.sun_fig_honey_tartlet", 2, 3),
                ("resource.food.biolume_fiddlehead_soup", 2, 3)),
            new OrderSpec(
                "order_solumbra_eclipse_apothecary", "order_solumbra_eclipse_apothecary", "Equinox Healer",
                new Color(0.36f, 0.84f, 0.85f, 1f), 1.85f, false, 90, false, OrderDifficulty.Hard,
                ("resource.herbal.lunar_mist_calming_draught", 1, 2),
                ("resource.herbal.golden_dawn_vitality_elixir", 1, 2)),
            new OrderSpec(
                "order_solumbra_solar_legend_vip", "order_solumbra_solar_legend_vip", "Solar Archivist",
                new Color(0.96f, 0.76f, 0.24f, 1f), 2.1f, false, 150, true, OrderDifficulty.Vip,
                ("resource.craft.seraphic_solar_orrery", 1, 1),
                ("resource.food.solumbra_starlight_cake", 1, 2)),
            new OrderSpec(
                "order_solumbra_eclipse_legend_vip", "order_solumbra_eclipse_legend_vip", "Umbral Astronomer",
                new Color(0.56f, 0.34f, 0.92f, 1f), 2.15f, false, 165, true, OrderDifficulty.Vip,
                ("resource.craft.umbral_eclipse_reliquary", 1, 1),
                ("resource.craft.shadow_lantern_dreamcatcher", 1, 2))
        };

        [MenuItem("Tools/LumiWorld/Island 5/Rebuild Island 5 Economy (20 Raw, 12 Recipes, 10 Orders)")]
        public static void RebuildEconomyOnly()
        {
            var failures = new List<string>();
            RebuildEconomy(failures);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (failures.Count > 0)
                throw new InvalidOperationException("[Island5Economy] Failed:\n" + string.Join("\n", failures));

            Debug.Log("[Island5Economy] VERIFIED 100%! Built 20 Raw Resources, 20 Production Defs, 12 Cross-Island Recipes (S1-S12), and 10 Solumbra Orders!");
        }

        public static void RebuildEconomy(List<string> failures)
        {
            EnsureFolder(RawResourcesRoot);
            EnsureFolder(ProductionDefsFolder);
            EnsureFolder(CraftedItemsFolder);
            EnsureFolder(CraftedRecipesFolder);
            EnsureFolder(OrdersFolder);

            var allResourcesById = new Dictionary<string, ResourceData>(StringComparer.Ordinal);
            var solumbraProdDefs = new List<ResourceProductionDefinition>();

            // 1. Upsert 20 Raw ResourceData + 20 ResourceProductionDefinition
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
                solumbraProdDefs.Add(prod);
            }

            // 2. Upsert ResourceProductionCatalog (preserve all 6 Solumbra Habitats + replace Solumbra Resources cleanly)
            UpsertProductionCatalog(solumbraProdDefs, failures);

            // 3. Upsert 12 Crafted ResourceData + 12 CraftingRecipeData (S1-S12)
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

            // 4. Verify all cross-island recipe input resourceIDs resolve to real ResourceData assets in project
            VerifyCrossIslandRecipeInputs(allResourcesById, failures);

            // 5. Upsert 10 Solumbra OrderTemplates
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
                        failures.Add($"[Island5Economy] Order '{spec.TemplateId}' missing ResourceData for '{req.resourceId}'.");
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

            // 6. Verify ResourceCatalogValidator passes cleanly for Solumbra
            ResourceProductionCatalog catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(ProductionCatalogPath);
            if (catalog != null)
            {
                ResourceCatalogValidationResult validation = ResourceCatalogValidator.Validate(catalog, requireCompleteDesignReference: false);
                foreach (string err in validation.errors)
                {
                    if (IsSolumbraValidationMessage(err))
                        failures.Add($"[ResourceCatalogValidator] {err}");
                    else
                        Debug.LogWarning($"[Island5Economy] Pre-existing non-Solumbra validator issue (left untouched): {err}");
                }
            }
            else
            {
                failures.Add($"[Island5Economy] Missing ResourceProductionCatalog at '{ProductionCatalogPath}'.");
            }
        }

        private static void VerifyCrossIslandRecipeInputs(
            Dictionary<string, ResourceData> solumbraResources,
            List<string> failures)
        {
            var projectResourceIds = new HashSet<string>(solumbraResources.Keys, StringComparer.Ordinal);
            string[] guids = AssetDatabase.FindAssets("t:ResourceData");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                ResourceData r = AssetDatabase.LoadAssetAtPath<ResourceData>(path);
                if (r != null && !string.IsNullOrEmpty(r.resourceID))
                    projectResourceIds.Add(r.resourceID);
            }

            foreach (RecipeSpec spec in RecipeSpecs)
            {
                foreach (var inp in spec.Inputs)
                {
                    if (!projectResourceIds.Contains(inp.resourceId))
                        failures.Add($"[Island5Economy] Recipe '{spec.RecipeId}' references unknown resourceId '{inp.resourceId}'.");
                }
            }

            // Verify zero orphan raw resources: every single one of the 20 raw resources must appear in at least 1 recipe
            var usedRaw = new HashSet<string>(StringComparer.Ordinal);
            foreach (RecipeSpec spec in RecipeSpecs)
                foreach (var inp in spec.Inputs)
                    usedRaw.Add(inp.resourceId);

            foreach (RawResourceSpec raw in RawSpecs)
            {
                if (!usedRaw.Contains(raw.ResourceId))
                    failures.Add($"[Island5Economy] Orphan raw resource not used in any recipe: '{raw.ResourceId}'.");
            }
        }

        private static bool IsSolumbraValidationMessage(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return false;
            string lower = msg.ToLowerInvariant();
            string[] tokens =
            {
                "solumbra", "edenday", "edennight", "mothhavenday", "mothhavennight", "starwellday", "starwellnight",
                "aurekit", "ophadove", "seraphleo", "triumbra", "somnursa", "cocoshell", "aurekirin",
                "faeluna", "bakudrift", "eclipsar", "orisun", "astrabell", "auremedusa", "astralevi"
            };
            for (int i = 0; i < tokens.Length; i++)
                if (lower.Contains(tokens[i])) return true;
            return false;
        }

        private static void UpsertProductionCatalog(
            List<ResourceProductionDefinition> solumbraProdDefs,
            List<string> failures)
        {
            ResourceProductionCatalog catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(ProductionCatalogPath);
            if (catalog == null)
            {
                failures.Add($"[Island5Economy] Missing ResourceProductionCatalog at '{ProductionCatalogPath}'.");
                return;
            }

            if (catalog.resources == null) catalog.resources = new List<ResourceProductionDefinition>();

            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var def in solumbraProdDefs)
                if (def != null && !string.IsNullOrEmpty(def.ResourceId)) ids.Add(def.ResourceId);

            catalog.resources.RemoveAll(r => r != null &&
                (ids.Contains(r.ResourceId) || HabitatDataRules.GetIsland(r.affinity) == HabitatIsland.Solumbra));

            foreach (var def in solumbraProdDefs)
                if (def != null) catalog.resources.Add(def);

            EditorUtility.SetDirty(catalog);
        }

        private static Sprite LoadAndEnsureIconSprite(string assetPath, List<string> failures)
        {
            // Enforce AGENTS.md Section 5: Sprite/Single + Kaiser Trilinear Mipmaps + MaxSize 512 (keeping 1024^2 lossless master on disk)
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

            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sp == null)
                failures.Add($"[Island5Economy] Missing Sprite icon at '{assetPath}'.");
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
