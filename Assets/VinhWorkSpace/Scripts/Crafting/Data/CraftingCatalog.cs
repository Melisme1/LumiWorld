using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LumiWorld.Economy.Crafting
{
    /// <summary>
    /// Danh mục quản lý tập trung toàn bộ công thức chế biến trong game.
    /// Tự động nạp từ thư mục Resources hoặc khởi tạo các công thức chuẩn khi chưa có file asset.
    /// </summary>
    public static class CraftingCatalog
    {
        private static List<CraftingRecipeData> all;
        private static readonly Dictionary<string, CraftingRecipeData> byId = new Dictionary<string, CraftingRecipeData>(StringComparer.Ordinal);
        private static readonly Dictionary<string, CraftingRecipeData> byOutputId = new Dictionary<string, CraftingRecipeData>(StringComparer.Ordinal);
        private static readonly Dictionary<string, ResourceData> fallbackResources = new Dictionary<string, ResourceData>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Sprite> loadedSprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>
        /// Bản đồ đường dẫn asset ảnh icon cho toàn bộ thành phẩm và nguyên liệu thô trong Assets/Acs/Icons.
        /// </summary>
        public static readonly Dictionary<string, string> IconAssetPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // --- 17 THÀNH PHẨM CHẾ BIẾN (Assets/Acs/Icons/Products) ---
            { "resource.leafwood.tender_leaves_crispy", "Assets/Acs/Icons/Products/lumi_product_crispy_roasted_leaves.png" },
            { "resource.bloomfield.daisy_pollen_bites", "Assets/Acs/Icons/Products/lumi_product_daisy_pollen_bites.png" },
            { "resource.windheath.toasted_lichen_crisps", "Assets/Acs/Icons/Products/lumi_product_toasted_lichen_crisps.png" },
            { "resource.leafwood.roasted_acorns", "Assets/Acs/Icons/Products/lumi_product_roasted_acorns.png" },
            { "resource.leafwood.dried_raspberries", "Assets/Acs/Icons/Products/lumi_product_dried_raspberries.png" },
            { "resource.windheath.dried_mountain_blueberries", "Assets/Acs/Icons/Products/lumi_product_dried_blueberries.png" },
            { "resource.bloomfield.dried_dandelion", "Assets/Acs/Icons/Products/lumi_product_dried_dandelion_flowers.png" },
            { "resource.bloomfield.nectar_essence", "Assets/Acs/Icons/Products/lumi_product_nectar_essence.png" },
            { "resource.plain.wheat_flour", "Assets/Acs/Icons/Products/lumi_product_wheat_flour.png" },
            { "resource.bloomfield.herbal_flower_powder", "Assets/Acs/Icons/Products/lumi_product_herbal_flower_powder.png" },
            { "resource.leafwood.bark_paper", "Assets/Acs/Icons/Products/lumi_product_bark_paper.png" },
            { "resource.food.dried_wild_berries_mix", "Assets/Acs/Icons/Products/lumi_product_dried_forest_berry_mix.png" },
            { "resource.leafwood.honey_glazed_acorns", "Assets/Acs/Icons/Products/lumi_product_nectar_glazed_acorns.png" },
            { "resource.forest.wild_herbal_syrup", "Assets/Acs/Icons/Products/lumi_product_forest_herbal_syrup.png" },
            { "resource.craft.pressed_flower_paper", "Assets/Acs/Icons/Products/lumi_product_pressed_daisy_paper.png" },
            { "resource.craft.scented_paper", "Assets/Acs/Icons/Products/lumi_product_lavender_scented_paper.png" },
            { "resource.food.wild_berry_nut_cake", "Assets/Acs/Icons/Products/lumi_product_forest_berry_nut_cake.png" },

            // --- NGUYÊN LIỆU THÔ LEAFWOOD (Assets/Acs/Icons/Leafwood) ---
            { "resource.leafwood.tender_leaves", "Assets/Acs/Icons/Leafwood/lumi_t1_leafwood_tender_leaves.png" },
            { "resource.leafwood.acorns", "Assets/Acs/Icons/Leafwood/lumi_t2_leafwood_acorns.png" },
            { "resource.leafwood.raspberries", "Assets/Acs/Icons/Leafwood/lumi_t2_leafwood_raspberries.png" },
            { "resource.leafwood.oak_wood", "Assets/Acs/Icons/Leafwood/lumi_t1_leafwood_oak_wood.png" },
            { "resource.leafwood.sticks", "Assets/Acs/Icons/Leafwood/lumi_t1_leafwood_sticks.png" },
            { "resource.leafwood.fallen_bark", "Assets/Acs/Icons/Leafwood/lumi_t1_leafwood_oak_wood.png" },

            // --- NGUYÊN LIỆU THÔ BLOOMFIELD (Assets/Acs/Icons/Bloomfield) ---
            { "resource.bloomfield.dandelion_flowers", "Assets/Acs/Icons/Bloomfield/lumi_t1_bloomfield_dandelion_flowers.png" },
            { "resource.bloomfield.wild_daisies", "Assets/Acs/Icons/Bloomfield/lumi_t1_bloomfield_wild_daisies.png" },
            { "resource.bloomfield.lavender_sprigs", "Assets/Acs/Icons/Bloomfield/lumi_t2_bloomfield_lavender_sprigs.png" },
            { "resource.bloomfield.nectar", "Assets/Acs/Icons/Bloomfield/lumi_t2_bloomfield_nectar.png" },

            // --- NGUYÊN LIỆU THÔ WINDHEATH / PLAIN (Assets/Acs/Icons/Windheath) ---
            { "resource.windheath.mountain_blueberries", "Assets/Acs/Icons/Windheath/lumi_t2_windheath_mountain_blueberries.png" },
            { "resource.windheath.rosemary", "Assets/Acs/Icons/Windheath/lumi_t2_windheath_rosemary.png" },
            { "resource.windheath.juniper_berries", "Assets/Acs/Icons/Windheath/lumi_t2_windheath_juniper_berries.png" },
            { "resource.windheath.foxtail_plumes", "Assets/Acs/Icons/Windheath/lumi_t1_windheath_foxtail_plumes.png" },
            { "resource.bloomfield.wheat", "Assets/Acs/Icons/Bloomfield/lumi_t2_bloomfield_wheet.png" },
            { "resource.windheath.flax_stalks", "Assets/Acs/Icons/Windheath/lumi_t2_windheath_flax_stalks.png" },
            { "resource.windheath.lichen", "Assets/Acs/Icons/Windheath/lumi_t1_windheath_lichen.png" },
            { "resource.streamstone.spring_water", "Assets/Acs/Icons/Streamstone/lumi_t2_streamstone_spring_water.png" },

            // --- 6 TÀI NGUYÊN HIẾM EPIC / LEGEND (Assets/Acs/Icons/Rare) ---
            { "resource.rare.gale_blossom_pollen", "Assets/Acs/Icons/Rare/lumi_rare_gale_blossom_pollen.png" },
            { "resource.rare.aqua_quartz_relic", "Assets/Acs/Icons/Rare/lumi_rare_aqua_quartz_relic.png" },
            { "resource.rare.sylvan_essence", "Assets/Acs/Icons/Rare/lumi_rare_sylvan_essence.png" },
            { "resource.rare.prism_feather", "Assets/Acs/Icons/Rare/lumi_rare_prism_feather.png" },
            { "resource.rare.lotus_dew_pearl", "Assets/Acs/Icons/Rare/lumi_rare_lotus_dew_pearl.png" },
            { "resource.rare.golden_canopy_fruit", "Assets/Acs/Icons/Rare/lumi_rare_golden_canopy_fruit.png" },

            // --- 6 THÀNH PHẨM THƯỢNG HẠNG (Assets/Acs/Icons/Products) ---
            { "resource.food.gilded_blossom_tart", "Assets/Acs/Icons/Products/lumi_product_gilded_blossom_tart.png" },
            { "resource.food.sunlit_canopy_compote", "Assets/Acs/Icons/Products/lumi_product_sunlit_canopy_compote.png" },
            { "resource.herbal.sylvan_elixir", "Assets/Acs/Icons/Products/lumi_product_sylvan_elixir.png" },
            { "resource.herbal.lotus_dew_perfume", "Assets/Acs/Icons/Products/lumi_product_lotus_dew_perfume.png" },
            { "resource.craft.prismatic_parchment", "Assets/Acs/Icons/Products/lumi_product_prismatic_parchment.png" },
            { "resource.refined.aqua_quartz_cameo", "Assets/Acs/Icons/Products/lumi_product_aqua_quartz_cameo.png" },

            // --- NGUYÊN LIỆU THÔ WET ISLAND ---
            { "resource.reedmarsh.reed_stalks", "Assets/Acs/Icons/Reedmarsh/lumi_t1_reedmarsh_reed_stalks.png" },
            { "resource.reedmarsh.wet_clay", "Assets/Acs/Icons/Reedmarsh/lumi_t1_reedmarsh_wet_clay.png" },
            { "resource.reedmarsh.reed_plumes", "Assets/Acs/Icons/Reedmarsh/lumi_t2_reedmarsh_reed_plumes.png" },
            { "resource.reedmarsh.water_chestnuts", "Assets/Acs/Icons/Reedmarsh/lumi_t2_reedmarsh_water_chestnuts.png" },
            { "resource.lilywater.lotus_leaves", "Assets/Acs/Icons/Lilywater/lumi_t1_lilywater_lotus_leaves.png" },
            { "resource.lilywater.water_mint", "Assets/Acs/Icons/Lilywater/lumi_t1_lilywater_water_mint.png" },
            { "resource.lilywater.cattail", "Assets/Acs/Icons/Lilywater/lumi_t2_lilywater_cattail.png" },
            { "resource.lilywater.water_caltrops", "Assets/Acs/Icons/Lilywater/lumi_t2_lilywater_water_caltrops.png" },
            { "resource.lilywater.water_lettuce", "Assets/Acs/Icons/Lilywater/lumi_t2_lilywater_water_lettuce.png" },
            { "resource.streamstone.river_stones", "Assets/Acs/Icons/Streamstone/lumi_t1_streamstone_river_stones.png" },
            { "resource.streamstone.stream_waterweed", "Assets/Acs/Icons/Streamstone/lumi_t1_streamstone_stream_waterweed.png" },
            { "resource.streamstone.driftwood", "Assets/Acs/Icons/Streamstone/lumi_t2_streamstone_driftwood.png" },
            { "resource.streamstone.limestone", "Assets/Acs/Icons/Streamstone/lumi_t2_streamstone_limestone.png" },
            { "resource.streamstone.rattan_canes", "Assets/Acs/Icons/Streamstone/lumi_t2_streamstone_rattan_canes.png" },
            { "resource.streamstone.sugarcane_stalks", "Assets/Acs/Icons/Streamstone/lumi_t2_streamstone_sugarcane_stalks.png" },
            { "resource.rainleaf.fern_fronds", "Assets/Acs/Icons/Rainleaf/lumi_t1_rainleaf_fern_fronds.png" },
            { "resource.rainleaf.hibiscus_blooms", "Assets/Acs/Icons/Rainleaf/lumi_t1_rainleaf_hibiscus_blooms.png" },
            { "resource.rainleaf.pitcher_dew", "Assets/Acs/Icons/Rainleaf/lumi_t1_rainleaf_pitcher_dew.png" },
            { "resource.rainleaf.cacao_pods", "Assets/Acs/Icons/Rainleaf/lumi_t2_rainleaf_cacao_pods.png" },
            { "resource.rainleaf.resin", "Assets/Acs/Icons/Rainleaf/lumi_t2_rainleaf_resin.png" },
            { "resource.rainleaf.tropical_fruit", "Assets/Acs/Icons/Rainleaf/lumi_t2_rainleaf_tropical_fruit.png" },

            // --- 24 NGUYÊN LIỆU THÔ ISLAND 3 (EMBER DUNE) ---
            { "resource.sundunes.golden_silica_sand", "Assets/Acs/Icons/Sundunes/lumi_t1_sundunes_golden_silica_sand.png" },
            { "resource.sundunes.sun_gold_dust", "Assets/Acs/Icons/Sundunes/lumi_t1_sundunes_sun_gold_dust.png" },
            { "resource.sundunes.prickly_pear", "Assets/Acs/Icons/Sundunes/lumi_t1_sundunes_prickly_pear.png" },
            { "resource.sundunes.raw_sun_amber", "Assets/Acs/Icons/Sundunes/lumi_t1_sundunes_raw_sun_amber.png" },
            { "resource.sundunes.saffron_threads", "Assets/Acs/Icons/Sundunes/lumi_t2_sundunes_saffron_threads.png" },
            { "resource.sundunes.cactus_blossom", "Assets/Acs/Icons/Sundunes/lumi_t2_sundunes_cactus_blossom.png" },
            { "resource.savannah.baobab_pod", "Assets/Acs/Icons/Savannah/lumi_t1_savannah_baobab_pod.png" },
            { "resource.savannah.kopje_red_ochre", "Assets/Acs/Icons/Savannah/lumi_t1_savannah_kopje_red_ochre.png" },
            { "resource.savannah.sun_citrine", "Assets/Acs/Icons/Savannah/lumi_t1_savannah_sun_citrine.png" },
            { "resource.savannah.marula_fruit", "Assets/Acs/Icons/Savannah/lumi_t1_savannah_marula_fruit.png" },
            { "resource.savannah.myrrh_resin", "Assets/Acs/Icons/Savannah/lumi_t2_savannah_myrrh_resin.png" },
            { "resource.savannah.flame_lily", "Assets/Acs/Icons/Savannah/lumi_t2_savannah_flame_lily.png" },
            { "resource.oasis.oasis_salt_crystal", "Assets/Acs/Icons/Oasis/lumi_t1_oasis_oasis_salt_crystal.png" },
            { "resource.oasis.golden_dates", "Assets/Acs/Icons/Oasis/lumi_t1_oasis_golden_dates.png" },
            { "resource.oasis.mirage_opal", "Assets/Acs/Icons/Oasis/lumi_t1_oasis_mirage_opal.png" },
            { "resource.oasis.mirror_quartz", "Assets/Acs/Icons/Oasis/lumi_t1_oasis_mirror_quartz.png" },
            { "resource.oasis.oasis_pomegranate", "Assets/Acs/Icons/Oasis/lumi_t2_oasis_oasis_pomegranate.png" },
            { "resource.oasis.adenium_bloom", "Assets/Acs/Icons/Oasis/lumi_t2_oasis_adenium_bloom.png" },
            { "resource.ember.sulfur_crystal", "Assets/Acs/Icons/Ember/lumi_t1_ember_sulfur_crystal.png" },
            { "resource.ember.ember_charcoal", "Assets/Acs/Icons/Ember/lumi_t1_ember_ember_charcoal.png" },
            { "resource.ember.hex_basalt", "Assets/Acs/Icons/Ember/lumi_t1_ember_hex_basalt.png" },
            { "resource.ember.obsidian_shards", "Assets/Acs/Icons/Ember/lumi_t1_ember_obsidian_shards.png" },
            { "resource.ember.ember_pepper", "Assets/Acs/Icons/Ember/lumi_t2_ember_ember_pepper.png" },
            { "resource.ember.magma_core", "Assets/Acs/Icons/Ember/lumi_t2_ember_magma_core.png" },

            // --- 14 THÀNH PHẨM LIÊN KẾT ĐẢO 2–3 ---
            { "resource.refined.cane_syrup", "Assets/Acs/Icons/Products/lumi_product_cane_syrup.png" },
            { "resource.craft.glazed_ceramic_vessel", "Assets/Acs/Icons/Products/lumi_product_glazed_ceramic_vessel.png" },
            { "resource.food.tropical_cacao_bites", "Assets/Acs/Icons/Products/lumi_product_tropical_cacao_bites.png" },
            { "resource.herbal.lotus_mint_tea", "Assets/Acs/Icons/Products/lumi_product_lotus_mint_tea.png" },
            { "resource.food.spiced_date_pear_jam", "Assets/Acs/Icons/Products/lumi_product_spiced_date_pear_jam.png" },
            { "resource.refined.desert_crystal_glass", "Assets/Acs/Icons/Products/lumi_product_desert_crystal_glass.png" },
            { "resource.food.baobab_pomegranate_tart", "Assets/Acs/Icons/Products/lumi_product_baobab_pomegranate_tart.png" },
            { "resource.herbal.saffron_cactus_elixir", "Assets/Acs/Icons/Products/lumi_product_saffron_cactus_elixir.png" },
            { "resource.craft.gilded_sun_amber_flask", "Assets/Acs/Icons/Products/lumi_product_gilded_sun_amber_flask.png" },
            { "resource.craft.kopje_terracotta_amphora", "Assets/Acs/Icons/Products/lumi_product_kopje_terracotta_amphora.png" },
            { "resource.herbal.desert_myrrh_incense", "Assets/Acs/Icons/Products/lumi_product_desert_myrrh_incense.png" },
            { "resource.food.royal_oasis_feast", "Assets/Acs/Icons/Products/lumi_product_royal_oasis_feast.png" },
            { "resource.craft.mirage_opal_mirror", "Assets/Acs/Icons/Products/lumi_product_mirage_opal_mirror.png" },
            { "resource.craft.obsidian_magma_reliquary", "Assets/Acs/Icons/Products/lumi_product_obsidian_magma_reliquary.png" },

            // --- 15 NGUYÊN LIỆU THÔ ISLAND 4 (FROSTVEIL) ---
            { "resource.crystalglade.crystal_snow_blossom", "Assets/Acs/Icons/Crystalglade/lumi_t1_crystalglade_crystal_snow_blossom.png" },
            { "resource.crystalglade.glacier_ice_cube", "Assets/Acs/Icons/Crystalglade/lumi_t1_crystalglade_glacier_ice_cube.png" },
            { "resource.crystalglade.rime_ice_resin", "Assets/Acs/Icons/Crystalglade/lumi_t2_crystalglade_rime_ice_resin.png" },
            { "resource.crystalglade.arctic_cloudberry", "Assets/Acs/Icons/Crystalglade/lumi_t2_crystalglade_arctic_cloudberry.png" },
            { "resource.driftfloe.arctic_ice_pearl", "Assets/Acs/Icons/Driftfloe/lumi_t1_driftfloe_arctic_ice_pearl.png" },
            { "resource.driftfloe.frost_lotus_root", "Assets/Acs/Icons/Driftfloe/lumi_t1_driftfloe_frost_lotus_root.png" },
            { "resource.driftfloe.glacial_lotus_nectar", "Assets/Acs/Icons/Driftfloe/lumi_t2_driftfloe_glacial_lotus_nectar.png" },
            { "resource.driftfloe.arctic_ice_kelp", "Assets/Acs/Icons/Driftfloe/lumi_t2_driftfloe_arctic_ice_kelp.png" },
            { "resource.frostspire.powder_snowball", "Assets/Acs/Icons/Frostspire/lumi_t1_frostspire_powder_snowball.png" },
            { "resource.frostspire.alpine_blue_slate", "Assets/Acs/Icons/Frostspire/lumi_t1_frostspire_alpine_blue_slate.png" },
            { "resource.frostspire.solfrost_bell_herb", "Assets/Acs/Icons/Frostspire/lumi_t2_frostspire_solfrost_bell_herb.png" },
            { "resource.frostspire.spire_ice_quartz", "Assets/Acs/Icons/Frostspire/lumi_t2_frostspire_spire_ice_quartz.png" },
            { "resource.aurorafield.aurora_prism_shard", "Assets/Acs/Icons/Aurorafield/lumi_t1_aurorafield_aurora_prism_shard.png" },
            { "resource.aurorafield.lunar_silver_frost_dust", "Assets/Acs/Icons/Aurorafield/lumi_t1_aurorafield_lunar_silver_frost_dust.png" },
            { "resource.aurorafield.celestial_aurora_dew", "Assets/Acs/Icons/Aurorafield/lumi_t2_aurorafield_celestial_aurora_dew.png" },

            // --- 10 THÀNH PHẨM LIÊN KẾT ĐẢO 4 (F1–F10) ---
            { "resource.food.berry_snowball_gelato", "Assets/Acs/Icons/Products/lumi_product_berry_snowball_gelato.png" },
            { "resource.food.iced_frost_lotus_cooler", "Assets/Acs/Icons/Products/lumi_product_iced_frost_lotus_cooler.png" },
            { "resource.food.grand_aurora_cloudberry_parfait", "Assets/Acs/Icons/Products/lumi_product_grand_aurora_cloudberry_parfait.png" },
            { "resource.refined.cryo_polished_lens", "Assets/Acs/Icons/Products/lumi_product_cryo_polished_lens.png" },
            { "resource.refined.star_silver_filigree", "Assets/Acs/Icons/Products/lumi_product_star_silver_filigree.png" },
            { "resource.herbal.hearth_bell_warming_tonic", "Assets/Acs/Icons/Products/lumi_product_hearth_bell_warming_tonic.png" },
            { "resource.herbal.aurora_panacea_elixir", "Assets/Acs/Icons/Products/lumi_product_aurora_panacea_elixir.png" },
            { "resource.craft.frost_blossom_windchime", "Assets/Acs/Icons/Products/lumi_product_frost_blossom_windchime.png" },
            { "resource.craft.glacial_prism_astrolabe", "Assets/Acs/Icons/Products/lumi_product_glacial_prism_astrolabe.png" },
            { "resource.craft.celestial_moon_reliquary", "Assets/Acs/Icons/Products/lumi_product_celestial_moon_reliquary.png" }
        };

        public static IReadOnlyList<CraftingRecipeData> All
        {
            get
            {
                if (all == null) Load();
                return all;
            }
        }

        public static CraftingRecipeData Find(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId)) return null;
            if (all == null) Load();
            byId.TryGetValue(recipeId, out CraftingRecipeData recipe);
            return recipe;
        }

        public static CraftingRecipeData FindByOutput(string outputResourceId)
        {
            if (string.IsNullOrEmpty(outputResourceId)) return null;
            if (all == null) Load();
            byOutputId.TryGetValue(outputResourceId, out CraftingRecipeData recipe);
            return recipe;
        }

        /// <summary>
        /// Tìm đường dẫn file icon PNG tương ứng với ID tài nguyên.
        /// </summary>
        public static string GetIconAssetPath(string resourceId)
        {
            if (string.IsNullOrEmpty(resourceId)) return null;
            IconAssetPaths.TryGetValue(resourceId, out string path);
            return path;
        }

        /// <summary>
        /// Nạp Sprite từ đường dẫn asset trong Unity Editor hoặc runtime fallback đọc file PNG.
        /// </summary>
        public static Sprite LoadSprite(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            if (loadedSprites.TryGetValue(assetPath, out Sprite cached) && cached != null)
            {
                return cached;
            }

#if UNITY_EDITOR
            Sprite edSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (edSprite != null)
            {
                loadedSprites[assetPath] = edSprite;
                return edSprite;
            }
#endif

            try
            {
                string relPath = assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                    ? assetPath.Substring(7)
                    : assetPath;
                string fullPath = Path.Combine(Application.dataPath, relPath);
                if (File.Exists(fullPath))
                {
                    byte[] fileData = File.ReadAllBytes(fullPath);
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (tex.LoadImage(fileData))
                    {
                        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                        if (sprite != null)
                        {
                            loadedSprites[assetPath] = sprite;
                            return sprite;
                        }
                    }
                }
            }
            catch
            {
                // Bỏ qua lỗi nạp file nếu môi trường không cho phép truy cập
            }

            return null;
        }

        /// <summary>
        /// Đảm bảo ResourceData có sprite icon từ danh mục Icons nếu hiện tại đang thiếu.
        /// </summary>
        public static void EnsureIcon(ResourceData res)
        {
            if (res == null) return;
            if (res.icon != null) return;

            string path = GetIconAssetPath(res.resourceID);
            if (!string.IsNullOrEmpty(path))
            {
                res.icon = LoadSprite(path);
            }
        }

        /// <summary>
        /// Đảm bảo CraftingRecipeData và outputResource của nó có sprite icon.
        /// </summary>
        public static void EnsureRecipeIcon(CraftingRecipeData recipe)
        {
            if (recipe == null) return;
            if (recipe.outputResource != null)
            {
                EnsureIcon(recipe.outputResource);
            }

            if (recipe.recipeIcon == null)
            {
                if (recipe.outputResource != null && recipe.outputResource.icon != null)
                {
                    recipe.recipeIcon = recipe.outputResource.icon;
                }
                else if (recipe.outputResource != null)
                {
                    string path = GetIconAssetPath(recipe.outputResource.resourceID);
                    if (!string.IsNullOrEmpty(path))
                    {
                        recipe.recipeIcon = LoadSprite(path);
                    }
                }
            }
        }

        private static readonly Dictionary<string, string> RawNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "resource.leafwood.tender_leaves", "Tender Leaves" },
            { "resource.leafwood.acorns", "Acorns" },
            { "resource.leafwood.raspberries", "Raspberries" },
            { "resource.leafwood.oak_wood", "Oak Wood" },
            { "resource.leafwood.sticks", "Sticks" },
            { "resource.leafwood.fallen_bark", "Fallen Bark" },
            { "resource.bloomfield.dandelion_flowers", "Dandelion Flowers" },
            { "resource.bloomfield.wild_daisies", "Wild Daisies" },
            { "resource.bloomfield.lavender_sprigs", "Lavender Sprigs" },
            { "resource.bloomfield.nectar", "Pure Nectar" },
            { "resource.windheath.mountain_blueberries", "Mountain Blueberries" },
            { "resource.windheath.rosemary", "Rosemary" },
            { "resource.windheath.juniper_berries", "Juniper Berries" },
            { "resource.windheath.foxtail_plumes", "Foxtail Plumes" },
            { "resource.bloomfield.wheat", "Wheat" },
            { "resource.windheath.flax_stalks", "Flax Stalks" },
            { "resource.windheath.lichen", "Mountain Lichen" },
            { "resource.streamstone.spring_water", "Spring Water" },
            { "resource.rare.gale_blossom_pollen", "Gale Blossom Pollen" },
            { "resource.rare.aqua_quartz_relic", "Aqua-Quartz Relic" },
            { "resource.rare.sylvan_essence", "Sylvan Essence" },
            { "resource.rare.prism_feather", "Prism Feather" },
            { "resource.rare.lotus_dew_pearl", "Lotus Dew Pearl" },
            { "resource.rare.golden_canopy_fruit", "Golden Canopy Fruit" },
            { "resource.reedmarsh.wet_clay", "Wet Clay" },
            { "resource.streamstone.limestone", "Limestone" },
            { "resource.streamstone.driftwood", "Driftwood" },
            { "resource.streamstone.sugarcane_stalks", "Sugarcane Stalks" },
            { "resource.streamstone.rattan_canes", "Rattan Canes" },
            { "resource.lilywater.lotus_leaves", "Lotus Leaves" },
            { "resource.lilywater.water_mint", "Water Mint" },
            { "resource.rainleaf.cacao_pods", "Cacao Pods" },
            { "resource.rainleaf.tropical_fruit", "Tropical Fruit" },
            { "resource.sundunes.golden_silica_sand", "Golden Silica Sand" },
            { "resource.sundunes.sun_gold_dust", "Sun-Gold Dust" },
            { "resource.sundunes.prickly_pear", "Prickly Pear" },
            { "resource.sundunes.raw_sun_amber", "Raw Sun-Amber" },
            { "resource.sundunes.saffron_threads", "Saffron Threads" },
            { "resource.sundunes.cactus_blossom", "Cactus Blossom" },
            { "resource.savannah.baobab_pod", "Baobab Pod" },
            { "resource.savannah.kopje_red_ochre", "Kopje Red Ochre" },
            { "resource.savannah.sun_citrine", "Sun-Citrine" },
            { "resource.savannah.marula_fruit", "Marula Fruit" },
            { "resource.savannah.myrrh_resin", "Myrrh Resin" },
            { "resource.savannah.flame_lily", "Flame Lily" },
            { "resource.oasis.oasis_salt_crystal", "Oasis Salt Crystal" },
            { "resource.oasis.golden_dates", "Golden Dates" },
            { "resource.oasis.mirage_opal", "Mirage Opal" },
            { "resource.oasis.mirror_quartz", "Mirror Quartz" },
            { "resource.oasis.oasis_pomegranate", "Oasis Pomegranate" },
            { "resource.oasis.adenium_bloom", "Adenium Bloom" },
            { "resource.ember.sulfur_crystal", "Sulfur Crystal" },
            { "resource.ember.ember_charcoal", "Ember Charcoal" },
            { "resource.ember.hex_basalt", "Hex Basalt" },
            { "resource.ember.obsidian_shards", "Obsidian Shards" },
            { "resource.ember.ember_pepper", "Ember Pepper" },
            { "resource.ember.magma_core", "Magma Core" },
            { "resource.crystalglade.crystal_snow_blossom", "Crystal Snow-Blossom" },
            { "resource.crystalglade.glacier_ice_cube", "Glacier Ice Cube" },
            { "resource.crystalglade.rime_ice_resin", "Rime-Ice Resin" },
            { "resource.crystalglade.arctic_cloudberry", "Arctic Cloudberry" },
            { "resource.driftfloe.arctic_ice_pearl", "Arctic Ice-Pearl" },
            { "resource.driftfloe.frost_lotus_root", "Frost-Lotus Root" },
            { "resource.driftfloe.glacial_lotus_nectar", "Glacial Lotus-Nectar" },
            { "resource.driftfloe.arctic_ice_kelp", "Arctic Ice-Kelp" },
            { "resource.frostspire.powder_snowball", "Powder Snowball" },
            { "resource.frostspire.alpine_blue_slate", "Alpine Blue-Slate" },
            { "resource.frostspire.solfrost_bell_herb", "Solfrost Bell-Herb" },
            { "resource.frostspire.spire_ice_quartz", "Spire Ice-Quartz" },
            { "resource.aurorafield.aurora_prism_shard", "Aurora Prism Shard" },
            { "resource.aurorafield.lunar_silver_frost_dust", "Lunar Silver-Frost Dust" },
            { "resource.aurorafield.celestial_aurora_dew", "Celestial Aurora Dew" }
        };

        public static string GetFallbackRawName(string resourceId)
        {
            if (string.IsNullOrEmpty(resourceId)) return string.Empty;
            return RawNames.TryGetValue(resourceId, out string name) ? name : resourceId;
        }

        /// <summary>
        /// Tìm ResourceData của một tài nguyên: ưu tiên ResourceCatalog trên đĩa,
        /// nếu chưa có asset thì dùng bản fallback runtime từ công thức chế biến.
        /// Tự động nạp icon tương ứng từ Assets/Acs/Icons nếu asset thiếu icon.
        /// </summary>
        public static ResourceData GetResource(string resourceId)
        {
            if (string.IsNullOrEmpty(resourceId)) return null;

            // 1. Kiểm tra ResourceCatalog nếu đã có asset trên đĩa
            ResourceData res = ResourceCatalog.Find(resourceId);
            if (res != null)
            {
                EnsureIcon(res);
                return res;
            }

            // 2. Nạp catalog nếu chưa nạp
            if (all == null) Load();

            // 3. Tra cứu từ fallbackResources
            if (fallbackResources.TryGetValue(resourceId, out ResourceData fallback))
            {
                EnsureIcon(fallback);
                return fallback;
            }

            // 4. Tra cứu theo output của recipe
            if (byOutputId.TryGetValue(resourceId, out CraftingRecipeData recipe) && recipe.outputResource != null)
            {
                EnsureIcon(recipe.outputResource);
                return recipe.outputResource;
            }

            // 5. Nếu chưa có asset trên đĩa nhưng thuộc danh mục nguyên liệu gốc đã biết
            if (IconAssetPaths.TryGetValue(resourceId, out string iconPath))
            {
                ResourceData rawFallback = ScriptableObject.CreateInstance<ResourceData>();
                rawFallback.resourceID = resourceId;
                rawFallback.resourceName = GetFallbackRawName(resourceId);
                rawFallback.maxStackSize = 999;
                EnsureIcon(rawFallback);
                fallbackResources[resourceId] = rawFallback;
                return rawFallback;
            }

            return null;
        }

        /// <summary>
        /// Lấy tên tiếng Việt thân thiện của tài nguyên, tự động fallback nếu chưa có asset.
        /// </summary>
        public static string GetResourceName(string resourceId)
        {
            ResourceData res = GetResource(resourceId);
            string name = res != null && !string.IsNullOrEmpty(res.resourceName) ? res.resourceName : resourceId;
            return Acs.ResourceInventoryUIPresentation.LocalizeResourceName(resourceId, name);
        }

        /// <summary>
        /// Extended records for Resource Warehouse: raw materials and 15 crafted goods.
        /// </summary>
        public struct WarehouseExtraItem
        {
            public string id;
            public string name;
            public string biome;
            public string tier;
            public string description;
            public Sprite icon;
            public int capacity;
        }

        /// <summary>
        /// Provides list of extended warehouse items (Wheat, Fallen Bark, and 15 crafted products).
        /// </summary>
        public static List<WarehouseExtraItem> GetWarehouseExtraItems()
        {
            var list = new List<WarehouseExtraItem>();

            // 1. Two non-habitat raw materials (Wheat & Fallen Bark)
            var fallenBark = GetResource("resource.leafwood.fallen_bark");
            list.Add(new WarehouseExtraItem
            {
                id = "resource.leafwood.fallen_bark",
                name = fallenBark != null ? fallenBark.resourceName : "Fallen Bark",
                biome = "Leafwood",
                tier = "Raw",
                description = fallenBark != null ? fallenBark.description : "Sturdy oak bark peeled naturally from aged trunks in Leafwood, rich in fiber for papercraft.",
                icon = fallenBark?.icon,
                capacity = fallenBark != null && fallenBark.maxStackSize > 0 ? fallenBark.maxStackSize : 999
            });

            var wheat = GetResource("resource.bloomfield.wheat");
            list.Add(new WarehouseExtraItem
            {
                id = "resource.bloomfield.wheat",
                name = wheat != null ? wheat.resourceName : "Wheat",
                biome = "Bloomfield",
                tier = "Raw",
                description = wheat != null ? wheat.description : "Golden grain stalks brimming with nutritious starch.",
                icon = wheat?.icon,
                capacity = wheat != null && wheat.maxStackSize > 0 ? wheat.maxStackSize : 999
            });

            // 1.5 Six Rare Harvest Drops from Epic & Legend Hybrids
            var rareMeta = new (string id, string fallbackName, string biome, string fallbackDesc)[]
            {
                ("resource.rare.gale_blossom_pollen", "Gale Blossom Pollen", "Bloomfield", "Luminous golden pollen gathered where Breezehorn roams Bloomfield."),
                ("resource.rare.aqua_quartz_relic", "Aqua-Quartz Relic", "Streamstone", "Crystalline river quartz unearthed in Streamstone under Karstshell's care."),
                ("resource.rare.sylvan_essence", "Sylvan Essence", "Leafwood", "Emerald woodland essence crystallized within Sylvaegis's sanctuary aura."),
                ("resource.rare.prism_feather", "Prism Feather", "Windheath", "Iridescent wind-spirit plume shed across Prismagale's gale ward."),
                ("resource.rare.lotus_dew_pearl", "Lotus Dew Pearl", "Lilywater", "Pearlescent lotus dewdrop formed under Seraphin's spring blessing."),
                ("resource.rare.golden_canopy_fruit", "Golden Canopy Fruit", "Rainleaf", "Sun-ripened jewel fruit harvested beneath Tropiflora's sunlit canopy.")
            };
            foreach (var rm in rareMeta)
            {
                var rareRes = GetResource(rm.id);
                list.Add(new WarehouseExtraItem
                {
                    id = rm.id,
                    name = rareRes != null ? rareRes.resourceName : rm.fallbackName,
                    biome = rm.biome,
                    tier = "Rare",
                    description = rareRes != null && !string.IsNullOrEmpty(rareRes.description) ? rareRes.description : rm.fallbackDesc,
                    icon = rareRes?.icon,
                    capacity = rareRes != null && rareRes.maxStackSize > 0 ? rareRes.maxStackSize : 999
                });
            }

            // 2. All 15 crafted goods
            foreach (var recipe in All)
            {
                if (recipe == null || recipe.outputResource == null) continue;
                var res = recipe.outputResource;
                EnsureIcon(res);
                string tierName;
                switch (recipe.category)
                {
                    case CraftingCategory.Food: tierName = "Food"; break;
                    case CraftingCategory.Refined: tierName = "Refined"; break;
                    case CraftingCategory.Herbal: tierName = "Herbal"; break;
                    case CraftingCategory.Paper: tierName = "Craft"; break;
                    default: tierName = "Crafting"; break;
                }

                list.Add(new WarehouseExtraItem
                {
                    id = res.resourceID,
                    name = res.resourceName,
                    biome = "Workshop",
                    tier = tierName,
                    description = res.description,
                    icon = recipe.GetIcon() ?? res.icon,
                    capacity = res.maxStackSize > 0 ? res.maxStackSize : 999
                });
            }

            return list;
        }

        public static List<CraftingRecipeData> GetByCategory(CraftingCategory category)
        {
            List<CraftingRecipeData> result = new List<CraftingRecipeData>();
            foreach (CraftingRecipeData recipe in All)
            {
                if (recipe.category == category)
                {
                    result.Add(recipe);
                }
            }
            return result;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetCache()
        {
            all = null;
            byId.Clear();
            byOutputId.Clear();
            fallbackResources.Clear();
            loadedSprites.Clear();
        }

        private static void Load()
        {
            all = new List<CraftingRecipeData>();
            byId.Clear();
            byOutputId.Clear();

            // 1. Nạp từ các thư mục Resources
            foreach (CraftingRecipeData recipe in Resources.LoadAll<CraftingRecipeData>(string.Empty))
            {
                RegisterRecipe(recipe);
            }

            // 2. Nếu chưa có asset nào được tạo, khởi tạo fallback runtime definitions
            if (all.Count == 0)
            {
                RegisterDefaultRecipes();
            }

            Debug.Log($"[LumiWorld Chế Biến] Đã nạp {all.Count} công thức chế biến.");
        }

        public static void RegisterRecipe(CraftingRecipeData recipe)
        {
            if (recipe == null || string.IsNullOrEmpty(recipe.recipeID)) return;
            if (byId.ContainsKey(recipe.recipeID)) return;

            EnsureRecipeIcon(recipe);

            all.Add(recipe);
            byId[recipe.recipeID] = recipe;

            if (recipe.outputResource != null && !string.IsNullOrEmpty(recipe.outputResource.resourceID))
            {
                byOutputId[recipe.outputResource.resourceID] = recipe;
                fallbackResources[recipe.outputResource.resourceID] = recipe.outputResource;
            }
        }

        /// <summary>
        /// Tạo danh sách 15 công thức chuẩn từ GDD khi chưa có file ScriptableObject trên đĩa.
        /// </summary>
        private static void RegisterDefaultRecipes()
        {
            // Additional raw resources without asset files
            AddRawFallback("resource.leafwood.fallen_bark", "Fallen Bark",
                "Sturdy oak bark peeled naturally from aged trunks in Leafwood, rich in fiber for papercraft.",
                new Color(0.48f, 0.32f, 0.20f, 1f));

            AddRawFallback("resource.bloomfield.wheat", "Wheat",
                "Golden grain stalks brimming with nutritious starch.",
                new Color(0.92f, 0.78f, 0.30f, 1f));

            // Tier 1 - Food
            AddFallback("recipe.food.crispy_tender_leaves", "Crispy Roasted Leaves",
                "Crispy, aromatic roasted leaves, a favorite crunchy snack for flying squirrels and forest creatures.",
                CraftingCategory.Food, "resource.leafwood.tender_leaves_crispy", 1, true, 5f, 30,
                new (string, int)[] { ("resource.leafwood.tender_leaves", 3) },
                new Color(0.35f, 0.75f, 0.30f, 1f));

            AddFallback("recipe.food.daisy_pollen_bites", "Daisy Pollen Bites",
                "Warm golden baked bites dusted with sweet daisy pollen, a nourishing starter meal for meadow creatures.",
                CraftingCategory.Food, "resource.bloomfield.daisy_pollen_bites", 1, true, 5f, 30,
                new (string, int)[] { ("resource.bloomfield.wild_daisies", 3) },
                new Color(0.94f, 0.78f, 0.30f, 1f));

            AddFallback("recipe.food.toasted_lichen_crisps", "Toasted Lichen Crisps",
                "Crisp toasted highland lichen chips with a savory earthy aroma for breezy plateau creatures.",
                CraftingCategory.Food, "resource.windheath.toasted_lichen_crisps", 1, true, 5f, 30,
                new (string, int)[] { ("resource.windheath.lichen", 3) },
                new Color(0.62f, 0.68f, 0.42f, 1f));

            AddFallback("recipe.food.roasted_acorns", "Roasted Acorns",
                "Aromatic, toasted wild acorns rich in healthy fats and energizing nutrients for creatures.",
                CraftingCategory.Food, "resource.leafwood.roasted_acorns", 1, true, 5f, 35,
                new (string, int)[] { ("resource.leafwood.acorns", 2) },
                new Color(0.70f, 0.45f, 0.22f, 1f));

            AddFallback("recipe.food.dried_raspberries", "Dried Raspberries",
                "Sweet and tangy wild raspberries concentrated with nutrients through gentle breeze drying.",
                CraftingCategory.Food, "resource.leafwood.dried_raspberries", 1, true, 5f, 35,
                new (string, int)[] { ("resource.leafwood.raspberries", 2) },
                new Color(0.85f, 0.22f, 0.35f, 1f));

            AddFallback("recipe.food.dried_blueberries", "Dried Mountain Blueberries",
                "Tender, chewy dried highland blueberries that stimulate the appetite of winged creatures.",
                CraftingCategory.Food, "resource.windheath.dried_mountain_blueberries", 1, true, 5f, 35,
                new (string, int)[] { ("resource.windheath.mountain_blueberries", 2) },
                new Color(0.30f, 0.35f, 0.80f, 1f));

            // Tier 1 - Refined
            AddFallback("recipe.refined.dried_dandelion", "Dried Dandelion Flowers",
                "Sun-dried golden dandelion petals, preserving vibrant color and sweet floral pollen.",
                CraftingCategory.Refined, "resource.bloomfield.dried_dandelion", 1, false, 5f, 0,
                new (string, int)[] { ("resource.bloomfield.dandelion_flowers", 2) },
                new Color(0.95f, 0.85f, 0.20f, 1f));

            AddFallback("recipe.refined.nectar_essence", "Pure Nectar Essence",
                "Distilled floral nectar condensed into luminous, fragrant golden drops.",
                CraftingCategory.Refined, "resource.bloomfield.nectar_essence", 1, false, 8f, 0,
                new (string, int)[] { ("resource.bloomfield.nectar", 2) },
                new Color(1.00f, 0.70f, 0.10f, 1f));

            AddFallback("recipe.refined.wheat_flour", "Wheat Flour",
                "Finely milled golden wheat flour, the fundamental base for hearty baked goods.",
                CraftingCategory.Refined, "resource.plain.wheat_flour", 1, false, 6f, 0,
                new (string, int)[] { ("resource.bloomfield.wheat", 3) },
                new Color(0.95f, 0.92f, 0.80f, 1f));

            // Tier 1 - Herbal & Paper
            AddFallback("recipe.herbal.flower_powder", "Herbal Flower Powder",
                "Finely ground blend of wild daisies and dandelions, soothing and calming for wild creatures.",
                CraftingCategory.Herbal, "resource.bloomfield.herbal_flower_powder", 1, false, 8f, 0,
                new (string, int)[] { ("resource.bloomfield.wild_daisies", 2), ("resource.bloomfield.dandelion_flowers", 2) },
                new Color(0.85f, 0.80f, 0.40f, 1f));

            AddFallback("recipe.paper.bark_paper", "Bark Paper",
                "Sturdy rustic parchment handcrafted from oak wood fibers.",
                CraftingCategory.Paper, "resource.leafwood.bark_paper", 1, false, 10f, 0,
                new (string, int)[] { ("resource.leafwood.oak_wood", 1) },
                new Color(0.80f, 0.72f, 0.58f, 1f));

            // Tier 2 - Food
            AddFallback("recipe.food.dried_wild_fruit_mix", "Dried Forest Fruit Mix",
                "A delightful blend of sweet wild raspberries and tangy highland blueberries.",
                CraftingCategory.Food, "resource.food.dried_wild_berries_mix", 2, true, 10f, 80,
                new (string, int)[] { ("resource.leafwood.dried_raspberries", 1), ("resource.windheath.dried_mountain_blueberries", 1) },
                new Color(0.60f, 0.25f, 0.65f, 1f));

            AddFallback("recipe.food.honey_glazed_acorns", "Honey-Glazed Acorns",
                "Crunchy roasted acorns glazed with sweet floral nectar essence, irresistible and wholesome.",
                CraftingCategory.Food, "resource.leafwood.honey_glazed_acorns", 2, true, 12f, 90,
                new (string, int)[] { ("resource.leafwood.acorns", 2), ("resource.bloomfield.nectar_essence", 1) },
                new Color(0.85f, 0.55f, 0.15f, 1f));

            // Tier 2 - Herbal & Paper
            AddFallback("recipe.herbal.forest_syrup", "Forest Herbal Syrup",
                "Concocted from nectar essence, aromatic rosemary, and juniper berries to restore vigor.",
                CraftingCategory.Herbal, "resource.forest.wild_herbal_syrup", 1, false, 12f, 0,
                new (string, int)[] { ("resource.bloomfield.nectar_essence", 1), ("resource.windheath.rosemary", 2), ("resource.windheath.juniper_berries", 2) },
                new Color(0.40f, 0.65f, 0.45f, 1f));

            AddFallback("recipe.paper.pressed_flower_paper", "Pressed Flower Paper",
                "Artisanal bark parchment delicately embedded with vibrant dried daisy petals.",
                CraftingCategory.Paper, "resource.craft.pressed_flower_paper", 1, false, 12f, 0,
                new (string, int)[] { ("resource.leafwood.bark_paper", 1), ("resource.bloomfield.wild_daisies", 2) },
                new Color(0.90f, 0.85f, 0.75f, 1f));

            AddFallback("recipe.paper.scented_paper", "Lavender Scented Paper",
                "Fine bark paper infused with soothing lavender blossoms, retaining a long-lasting floral fragrance.",
                CraftingCategory.Paper, "resource.craft.scented_paper", 1, false, 12f, 0,
                new (string, int)[] { ("resource.leafwood.bark_paper", 1), ("resource.bloomfield.lavender_sprigs", 2) },
                new Color(0.82f, 0.75f, 0.88f, 1f));

            // Tier 3 - Master Food
            AddFallback("recipe.food.wild_berry_nut_cake", "Forest Berry Nut Cake",
                "A masterwork delicacy uniting ingredients from all three biomes: glazed acorns, dried berries, and golden baked flour.",
                CraftingCategory.Food, "resource.food.wild_berry_nut_cake", 2, true, 20f, 250,
                new (string, int)[] {
                    ("resource.leafwood.honey_glazed_acorns", 1),
                    ("resource.food.dried_wild_berries_mix", 1),
                    ("resource.plain.wheat_flour", 2)
                },
                new Color(0.90f, 0.65f, 0.30f, 1f));
        }

        private static void AddRawFallback(string id, string name, string desc, Color color)
        {
            ResourceData res = ResourceCatalog.Find(id);
            if (res == null)
            {
                res = ScriptableObject.CreateInstance<ResourceData>();
                res.resourceID = id;
                res.resourceName = name;
                res.description = desc;
                res.resourceColor = color;
                res.maxStackSize = 999;
            }
            EnsureIcon(res);
            fallbackResources[id] = res;
        }

        private static void AddFallback(string id, string name, string desc, CraftingCategory category,
            string outputId, int outputCount, bool isEdible, float duration, int exp, (string id, int count)[] inputs,
            Color color)
        {
            CraftingRecipeData recipe = ScriptableObject.CreateInstance<CraftingRecipeData>();
            recipe.name = id;
            recipe.recipeID = id;
            recipe.recipeName = name;
            recipe.description = desc;
            recipe.category = category;
            recipe.outputAmount = outputCount;
            recipe.isEdible = isEdible;
            recipe.craftDurationSeconds = duration;
            recipe.feedingExpBonus = exp;

            ResourceData outRes = ResourceCatalog.Find(outputId);
            if (outRes == null)
            {
                outRes = ScriptableObject.CreateInstance<ResourceData>();
                outRes.resourceID = outputId;
                outRes.resourceName = name;
                outRes.description = desc;
                outRes.resourceColor = color;
                outRes.maxStackSize = 999;
            }
            EnsureIcon(outRes);
            recipe.outputResource = outRes;
            recipe.recipeIcon = outRes.icon;
            fallbackResources[outputId] = outRes;

            recipe.inputs = new List<ResourceStack>();
            foreach (var input in inputs)
            {
                recipe.inputs.Add(new ResourceStack { resourceId = input.id, amount = input.count });
            }

            RegisterRecipe(recipe);
        }
    }
}
