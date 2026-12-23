using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using LumiWorld.Economy.Crafting;

namespace LumiWorld.Acs
{
    public static class ResourceInventoryUIPresentation
    {
        public static string LocalizeResourceName(string id, string fallback = null)
        {
            if (string.IsNullOrEmpty(id)) return fallback ?? "";
            string lower = id.ToLowerInvariant();

            // 17 Thành phẩm chế biến (Crafted Products)
            if (lower.Contains("tender_leaves_crispy") || lower.Contains("la non rang") || lower.Contains("la_non_rang")) return "Crispy Roasted Leaves";
            if (lower.Contains("daisy_pollen_bites")) return "Daisy Pollen Bites";
            if (lower.Contains("toasted_lichen_crisps")) return "Toasted Lichen Crisps";
            if (lower.Contains("roasted_acorns") || lower.Contains("hat soi rang") || lower.Contains("hat_soi_rang")) return "Roasted Acorns";
            if (lower.Contains("dried_raspberries") || lower.Contains("mam xoi say") || lower.Contains("mam_xoi_say")) return "Dried Raspberries";
            if (lower.Contains("dried_mountain_blueberries") || lower.Contains("viet quat say") || lower.Contains("viet_quat_say")) return "Dried Mountain Blueberries";
            if (lower.Contains("dried_dandelion") || lower.Contains("bo cong anh say") || lower.Contains("bo_cong_anh_say")) return "Dried Dandelion Flowers";
            if (lower.Contains("nectar_essence") || lower.Contains("tinh chat mat hoa") || lower.Contains("tinh_chat_mat_hoa")) return "Pure Nectar Essence";
            if (lower.Contains("wheat_flour") || lower.Contains("bot mi") || lower.Contains("bot_mi")) return "Wheat Flour";
            if (lower.Contains("herbal_flower_powder") || lower.Contains("bot hoa thao moc") || lower.Contains("bot_hoa_thao_moc")) return "Herbal Flower Powder";
            if (lower.Contains("bark_paper") || lower.Contains("giay vo cay") || lower.Contains("giay_vo_cay")) return "Bark Paper";
            if (lower.Contains("dried_wild_berries_mix") || lower.Contains("trai cay rung say") || lower.Contains("trai_cay_rung_say") || lower.Contains("berries_mix")) return "Dried Forest Fruit Mix";
            if (lower.Contains("honey_glazed_acorns") || lower.Contains("ngao mat") || lower.Contains("ngao_mat")) return "Honey-Glazed Acorns";
            if (lower.Contains("wild_herbal_syrup") || lower.Contains("siro thao moc") || lower.Contains("siro_thao_moc") || lower.Contains("forest_syrup")) return "Forest Herbal Syrup";
            if (lower.Contains("pressed_flower_paper") || lower.Contains("giay hoa ep") || lower.Contains("giay_hoa_ep")) return "Pressed Flower Paper";
            if (lower.Contains("scented_paper") || lower.Contains("giay thom") || lower.Contains("giay_thom")) return "Lavender Scented Paper";
            if (lower.Contains("wild_berry_nut_cake") || lower.Contains("banh hat qua rung") || lower.Contains("banh_hat_qua_rung")) return "Forest Berry Nut Cake";

            // 6 Tài nguyên hiếm (Epic/Legend Rare Drops) & 6 Thành phẩm thượng hạng
            if (lower.Contains("gale_blossom_pollen")) return "Gale Blossom Pollen";
            if (lower.Contains("aqua_quartz_relic")) return "Aqua-Quartz Relic";
            if (lower.Contains("sylvan_essence")) return "Sylvan Essence";
            if (lower.Contains("prism_feather")) return "Prism Feather";
            if (lower.Contains("lotus_dew_pearl")) return "Lotus Dew Pearl";
            if (lower.Contains("golden_canopy_fruit")) return "Golden Canopy Fruit";
            if (lower.Contains("gilded_blossom_tart")) return "Gilded Blossom Tart";
            if (lower.Contains("sunlit_canopy_compote")) return "Sunlit Canopy Compote";
            if (lower.Contains("sylvan_elixir")) return "Sylvan Revitalizing Elixir";
            if (lower.Contains("lotus_dew_perfume")) return "Lotus Dew Perfume";
            if (lower.Contains("prismatic_parchment")) return "Prismatic Pressed Parchment";
            if (lower.Contains("aqua_quartz_cameo")) return "Polished Aqua-Quartz Cameo";

            // 14 Thành phẩm chế biến liên kết Đảo 2–3
            if (lower.Contains("cane_syrup")) return "Cane Syrup";
            if (lower.Contains("glazed_ceramic_vessel")) return "Glazed Ceramic Vessel";
            if (lower.Contains("tropical_cacao_bites")) return "Tropical Cacao Bites";
            if (lower.Contains("lotus_mint_tea")) return "Lotus-Mint Herbal Tea";
            if (lower.Contains("spiced_date_pear_jam")) return "Spiced Date-Pear Jam";
            if (lower.Contains("desert_crystal_glass")) return "Desert Crystal Glass";
            if (lower.Contains("baobab_pomegranate_tart")) return "Baobab Pomegranate Tart";
            if (lower.Contains("saffron_cactus_elixir")) return "Saffron Cactus Elixir";
            if (lower.Contains("gilded_sun_amber_flask")) return "Gilded Sun-Amber Flask";
            if (lower.Contains("kopje_terracotta_amphora")) return "Kopje Terracotta Amphora";
            if (lower.Contains("desert_myrrh_incense")) return "Desert Myrrh Incense";
            if (lower.Contains("royal_oasis_feast")) return "Royal Oasis Feast";
            if (lower.Contains("mirage_opal_mirror")) return "Mirage Opal Mirror";
            if (lower.Contains("obsidian_magma_reliquary")) return "Obsidian Magma Reliquary";

            // 24 Tài nguyên thô Đảo 3 (Ember Dune)
            if (lower.Contains("golden_silica_sand")) return "Golden Silica Sand";
            if (lower.Contains("sun_gold_dust")) return "Sun-Gold Dust";
            if (lower.Contains("prickly_pear")) return "Prickly Pear";
            if (lower.Contains("raw_sun_amber")) return "Raw Sun-Amber";
            if (lower.Contains("saffron_threads")) return "Saffron Threads";
            if (lower.Contains("cactus_blossom")) return "Cactus Blossom";
            if (lower.Contains("baobab_pod")) return "Baobab Pod";
            if (lower.Contains("kopje_red_ochre")) return "Kopje Red Ochre";
            if (lower.Contains("sun_citrine")) return "Sun-Citrine";
            if (lower.Contains("marula_fruit")) return "Marula Fruit";
            if (lower.Contains("myrrh_resin")) return "Myrrh Resin";
            if (lower.Contains("flame_lily")) return "Flame Lily";
            if (lower.Contains("oasis_salt_crystal")) return "Oasis Salt Crystal";
            if (lower.Contains("golden_dates")) return "Golden Dates";
            if (lower.Contains("mirage_opal")) return "Mirage Opal";
            if (lower.Contains("mirror_quartz")) return "Mirror Quartz";
            if (lower.Contains("oasis_pomegranate")) return "Oasis Pomegranate";
            if (lower.Contains("adenium_bloom")) return "Adenium Bloom";
            if (lower.Contains("sulfur_crystal")) return "Sulfur Crystal";
            if (lower.Contains("ember_charcoal")) return "Ember Charcoal";
            if (lower.Contains("hex_basalt")) return "Hex Basalt";
            if (lower.Contains("obsidian_shards")) return "Obsidian Shards";
            if (lower.Contains("ember_pepper")) return "Ember Pepper";
            if (lower.Contains("magma_core")) return "Magma Core";

            // 10 Thành phẩm chế biến liên kết Đảo 4 (Frostveil F1–F10)
            if (lower.Contains("berry_snowball_gelato")) return "Berry Snowball Gelato";
            if (lower.Contains("iced_frost_lotus_cooler")) return "Iced Frost-Lotus Cooler";
            if (lower.Contains("grand_aurora_cloudberry_parfait")) return "Grand Aurora Cloudberry Parfait";
            if (lower.Contains("cryo_polished_lens")) return "Cryo-Polished Lens";
            if (lower.Contains("star_silver_filigree")) return "Star-Silver Filigree";
            if (lower.Contains("hearth_bell_warming_tonic")) return "Hearth-Bell Warming Tonic";
            if (lower.Contains("aurora_panacea_elixir")) return "Aurora Panacea Elixir";
            if (lower.Contains("frost_blossom_windchime")) return "Frost-Blossom Windchime";
            if (lower.Contains("glacial_prism_astrolabe")) return "Glacial Prism Astrolabe";
            if (lower.Contains("celestial_moon_reliquary")) return "Celestial Moon Reliquary";

            // 15 Tài nguyên thô Đảo 4 (Frostveil)
            if (lower.Contains("crystal_snow_blossom")) return "Crystal Snow-Blossom";
            if (lower.Contains("glacier_ice_cube")) return "Glacier Ice Cube";
            if (lower.Contains("rime_ice_resin")) return "Rime-Ice Resin";
            if (lower.Contains("arctic_cloudberry")) return "Arctic Cloudberry";
            if (lower.Contains("arctic_ice_pearl")) return "Arctic Ice-Pearl";
            if (lower.Contains("frost_lotus_root")) return "Frost-Lotus Root";
            if (lower.Contains("glacial_lotus_nectar")) return "Glacial Lotus-Nectar";
            if (lower.Contains("arctic_ice_kelp")) return "Arctic Ice-Kelp";
            if (lower.Contains("powder_snowball")) return "Powder Snowball";
            if (lower.Contains("alpine_blue_slate")) return "Alpine Blue-Slate";
            if (lower.Contains("solfrost_bell_herb")) return "Solfrost Bell-Herb";
            if (lower.Contains("spire_ice_quartz")) return "Spire Ice-Quartz";
            if (lower.Contains("aurora_prism_shard")) return "Aurora Prism Shard";
            if (lower.Contains("lunar_silver_frost_dust")) return "Lunar Silver-Frost Dust";
            if (lower.Contains("celestial_aurora_dew")) return "Celestial Aurora Dew";

            // Nguyên liệu thô (Raw Materials)
            if (lower.Contains("oak_wood") || lower.Contains("go_soi") || lower.Contains("oak")) return "Oak Wood";
            if (lower.Contains("sticks") || lower.Contains("canh_cay")) return "Sticks";
            if (lower.Contains("tender_leaves") || lower.Contains("la_non")) return "Tender Leaves";
            if (lower.Contains("raspberries") || lower.Contains("mam_xoi")) return "Raspberries";
            if (lower.Contains("acorns") || lower.Contains("hat_de") || lower.Contains("qua_soi") || lower.Contains("qua soi")) return "Acorns";
            if (lower.Contains("fallen_bark") || lower.Contains("vo_cay")) return "Fallen Bark";
            if (lower.Contains("wild_daisies") || lower.Contains("hoa_cuc")) return "Wild Daisies";
            if (lower.Contains("dandelion_flowers") || lower.Contains("bo_cong_anh") || lower.Contains("dandelion")) return "Dandelion Flowers";
            if (lower.Contains("nectar") || lower.Contains("mat_hoa")) return "Pure Nectar";
            if (lower.Contains("plain.wheat") || lower.Contains("lua_mi_dong_co")) return "Meadow Wheat";
            if (lower.Contains("wheat") || lower.Contains("lua_mi") || lower.Contains("lúa mì")) return "Wheat";
            if (lower.Contains("lavender_sprigs") || lower.Contains("oai_huong") || lower.Contains("lavender")) return "Lavender Sprigs";
            if (lower.Contains("foxtail_plumes") || lower.Contains("co_duoi_cao") || lower.Contains("foxtail")) return "Foxtail Plumes";
            if (lower.Contains("lichen") || lower.Contains("dia_y")) return "Mountain Lichen";
            if (lower.Contains("rosemary") || lower.Contains("huong_thao") || lower.Contains("hương thảo")) return "Rosemary";
            if (lower.Contains("juniper_berries") || lower.Contains("qua_bach_xu") || lower.Contains("quả bách xù")) return "Juniper Berries";
            if (lower.Contains("flax_stalks") || lower.Contains("than_lanh") || lower.Contains("flax")) return "Flax Stalks";
            if (lower.Contains("mountain_blueberries") || lower.Contains("viet_quat") || lower.Contains("blueberry")) return "Mountain Blueberries";
            if (lower.Contains("flour") || lower.Contains("bot_mi")) return "Wheat Flour";
            if (lower.Contains("bread") || lower.Contains("banh_mi")) return "Warm Bread";
            if (lower.Contains("berry_jam") || lower.Contains("mut_dau") || lower.Contains("jam")) return "Berry Jam";
            if (lower.Contains("paper") || lower.Contains("giay")) return "Craft Paper";
            if (lower.Contains("cloth") || lower.Contains("vai")) return "Woven Linen";
            if (lower.Contains("plank") || lower.Contains("van_go")) return "Wood Planks";
            if (lower.Contains("rope") || lower.Contains("day_thung")) return "Sturdy Rope";
            if (lower.Contains("honey") || lower.Contains("mat_ong")) return "Jar of Honey";
            if (lower.Contains("oil") || lower.Contains("tinh_dau")) return "Essential Oil";
            if (lower.Contains("cookie") || lower.Contains("banh_quy")) return "Sweet Cookies";
            return !string.IsNullOrEmpty(fallback) ? fallback : id;
        }

        public static string LocalizeResourceDescription(string id, string fallback = null)
        {
            if (string.IsNullOrEmpty(id)) return fallback ?? "";
            string lower = id.ToLowerInvariant();

            // 17 Thành phẩm chế biến
            if (lower.Contains("tender_leaves_crispy")) return "Crispy, aromatic roasted leaves, a favorite crunchy snack for flying squirrels and forest creatures.";
            if (lower.Contains("daisy_pollen_bites")) return "Warm golden baked bites dusted with sweet daisy pollen, a nourishing starter meal for meadow creatures.";
            if (lower.Contains("toasted_lichen_crisps")) return "Crisp toasted highland lichen chips with a savory earthy aroma for breezy plateau creatures.";
            if (lower.Contains("roasted_acorns")) return "Aromatic, toasted wild acorns rich in healthy fats and energizing nutrients for creatures.";
            if (lower.Contains("dried_raspberries")) return "Sweet and tangy wild raspberries concentrated with nutrients through gentle breeze drying.";
            if (lower.Contains("dried_mountain_blueberries")) return "Tender, chewy dried highland blueberries that stimulate the appetite of winged creatures.";
            if (lower.Contains("dried_dandelion")) return "Sun-dried golden dandelion petals, preserving vibrant color and sweet floral pollen.";
            if (lower.Contains("nectar_essence")) return "Distilled floral nectar condensed into luminous, fragrant golden drops.";
            if (lower.Contains("wheat_flour")) return "Finely milled golden wheat flour, the fundamental base for hearty baked goods.";
            if (lower.Contains("herbal_flower_powder")) return "Finely ground blend of wild daisies and dandelions, soothing and calming for wild creatures.";
            if (lower.Contains("bark_paper")) return "Sturdy rustic parchment handcrafted from oak wood fibers.";
            if (lower.Contains("dried_wild_berries_mix") || lower.Contains("berries_mix")) return "A delightful blend of sweet wild raspberries and tangy highland blueberries.";
            if (lower.Contains("honey_glazed_acorns")) return "Crunchy roasted acorns glazed with sweet floral nectar essence, irresistible and wholesome.";
            if (lower.Contains("wild_herbal_syrup") || lower.Contains("forest_syrup")) return "Concocted from nectar essence, aromatic rosemary, and juniper berries to restore vigor.";
            if (lower.Contains("pressed_flower_paper")) return "Artisanal bark parchment delicately embedded with vibrant dried daisy petals.";
            if (lower.Contains("scented_paper")) return "Fine bark paper infused with soothing lavender blossoms, retaining a long-lasting floral fragrance.";
            if (lower.Contains("wild_berry_nut_cake")) return "A masterwork delicacy uniting ingredients from all three biomes: glazed acorns, dried berries, and golden baked flour.";

            // 6 Tài nguyên hiếm & 6 Thành phẩm thượng hạng
            if (lower.Contains("gale_blossom_pollen")) return "Luminous golden blossom pollen gathered where Breezehorn watches over Bloomfield.";
            if (lower.Contains("aqua_quartz_relic")) return "Translucent aquamarine crystal cluster unearthed in Streamstone under Karstshell's care.";
            if (lower.Contains("sylvan_essence")) return "Crystallized emerald vitality formed within Sylvaegis's sanctuary aura.";
            if (lower.Contains("prism_feather")) return "Iridescent seven-hued plume drifted along Prismagale's gale ward.";
            if (lower.Contains("lotus_dew_pearl")) return "Rose-tinted pearlescent dewdrop distilled beneath Seraphin's spring blessing.";
            if (lower.Contains("golden_canopy_fruit")) return "Sun-ripened jewel fruit harvested beneath Tropiflora's sunlit canopy.";
            if (lower.Contains("gilded_blossom_tart")) return "An artisanal honey-glazed tartlet dusted with Gale Blossom Pollen, prized by gourmands and creatures alike.";
            if (lower.Contains("sunlit_canopy_compote")) return "Velvety sunlit tropical fruit compote steeped in pure nectar and dried forest berries.";
            if (lower.Contains("sylvan_elixir")) return "A luminous emerald restorative draught infused with Sylvan Essence and wild herbal syrup.";
            if (lower.Contains("lotus_dew_perfume")) return "A luxury iridescent floral perfume blended from Lotus Dew Pearl, flower powder, and clear spring water.";
            if (lower.Contains("prismatic_parchment")) return "A collector's handmade pressed-flower scroll sealed with a shimmering Prism Feather.";
            if (lower.Contains("aqua_quartz_cameo")) return "A finely polished aquamarine brooch inlaid with golden dried dandelion petals.";

            // 10 Thành phẩm Đảo 4 (Frostveil F1–F10) & 15 Tài nguyên thô Đảo 4
            if (lower.Contains("berry_snowball_gelato")) return "Chilled snowball gelato drizzled with sweet nectar essence and tangy dried forest raspberries.";
            if (lower.Contains("iced_frost_lotus_cooler")) return "Refreshing glacial lotus-root infusion steeped over crystal glacier ice cubes and clear spring water.";
            if (lower.Contains("grand_aurora_cloudberry_parfait")) return "A dazzling layered parfait uniting alpine snowballs, golden cloudberries, tropical cacao, and aurora prism sugar.";
            if (lower.Contains("cryo_polished_lens")) return "A razor-clear optical lens ground from spire ice-quartz and desert crystal glass using glacial ice cooling.";
            if (lower.Contains("star_silver_filigree")) return "Delicate lunar silver filigree forged over blue-slate molds with ember charcoal warmth.";
            if (lower.Contains("hearth_bell_warming_tonic")) return "A soothing golden warming draught brewed from Solfrost Bell-Herb and ember pepper to dispel frost chill.";
            if (lower.Contains("aurora_panacea_elixir")) return "An iridescent celestial elixir uniting aurora dew and herbal essences to restore any creature instantly.";
            if (lower.Contains("frost_blossom_windchime")) return "A melodic chime of crystal snow-blossoms and arctic ice-pearls hung from artisan bark paper ribbons.";
            if (lower.Contains("glacial_prism_astrolabe")) return "A precision celestial astrolabe pairing a cryo-polished lens with mirage opal mirrors and blue-slate rings.";
            if (lower.Contains("celestial_moon_reliquary")) return "A masterwork crescent reliquary cradling celestial aurora dew atop gilded sun-amber filigree.";
            if (lower.Contains("crystal_snow_blossom")) return "A six-petaled translucent crystal blossom gathered among Crystalglade's shimmering canopy.";
            if (lower.Contains("glacier_ice_cube")) return "Pure, slow-melting glacial ice cubes prized for chilled infusions and optical craftsmanship.";
            if (lower.Contains("rime_ice_resin")) return "Frozen aquamarine sap beads preserving delicate star-shaped frost crystals within.";
            if (lower.Contains("arctic_cloudberry")) return "Sunlit honey-amber cloudberries nestled inside frost-rimmed boreal calyx leaves.";
            if (lower.Contains("arctic_ice_pearl")) return "A lustrous pearlescent ice-pearl formed inside dark midnight-slate glacial shells.";
            if (lower.Contains("frost_lotus_root")) return "Crisp chilled lotus rhizome revealing a symmetrical seven-hole frost-jade cross section.";
            if (lower.Contains("glacial_lotus_nectar")) return "Silky iridescent lotus nectar shimmering with cool turquoise and pastel violet hues.";
            if (lower.Contains("arctic_ice_kelp")) return "Broad deep-teal marine kelp ribbons fringed with sparkling frost-lace crystals.";
            if (lower.Contains("powder_snowball")) return "Soft, freshly packed alpine snowballs gathered beneath Frostspire's fluttering snow spirits.";
            if (lower.Contains("alpine_blue_slate")) return "Dense blue-charcoal alpine slate slabs cleaved cleanly with pale glacial frost edges.";
            if (lower.Contains("solfrost_bell_herb")) return "A rare arched alpine herb bearing three frosted crystal bells that glow with gentle golden warmth.";
            if (lower.Contains("spire_ice_quartz")) return "Towering cobalt-azure hexagonal ice-quartz prisms rooted in dark Frostspire slate.";
            if (lower.Contains("aurora_prism_shard")) return "An iridescent diamond-cut aurora prism blade shed along Auroradon's celestial trail.";
            if (lower.Contains("lunar_silver_frost_dust")) return "Fine platinum-silver starlight frost dust drifting in crescent curves beneath Cresselune.";
            if (lower.Contains("celestial_aurora_dew")) return "A radiant faceted droplet of condensed northern lights formed in the sanctuary of Aurorafield.";

            // Nguyên liệu thô
            if (lower.Contains("oak_wood")) return "Sturdy oak timber harvested from ancient Leafwood trees.";
            if (lower.Contains("sticks")) return "Fallen branches gathered from the forest canopy, useful for crafting.";
            if (lower.Contains("tender_leaves")) return "Fresh, nutrient-rich young leaves favored by forest creatures.";
            if (lower.Contains("raspberries")) return "Juicy wild berries growing in quiet forest clearings.";
            if (lower.Contains("acorns")) return "Nutritious wild acorns dropped from towering oak crowns.";
            if (lower.Contains("fallen_bark")) return "Sturdy oak bark peeled naturally from aged trunks in Leafwood, rich in fiber for papercraft.";
            if (lower.Contains("wild_daisies")) return "Charming blooming daisies from vibrant flower fields.";
            if (lower.Contains("dandelion_flowers")) return "Bright golden dandelion blooms rich in pollen.";
            if (lower.Contains("nectar")) return "Sweet aromatic floral nectar harvested by gentle breezes.";
            if (lower.Contains("wheat")) return "Golden grain stalks brimming with nutritious starch.";
            if (lower.Contains("lavender_sprigs")) return "Fragrant purple blossoms carrying a soothing scent.";
            if (lower.Contains("foxtail_plumes")) return "Silky grass plumes dancing across windswept plateaus.";
            if (lower.Contains("lichen")) return "Hardy mountain lichen clinging to rocky ridges.";
            if (lower.Contains("rosemary")) return "Fragrant aromatic herb thriving in breezy highlands.";
            if (lower.Contains("juniper_berries")) return "Crisp tart berries picked from highland shrubs.";
            if (lower.Contains("flax_stalks")) return "Fibrous stalks ideal for spinning thread and weaving cloth.";
            if (lower.Contains("mountain_blueberries")) return "Plump dark blueberries nurtured by cool mountain air.";
            return !string.IsNullOrEmpty(fallback) ? fallback : "Natural resources harvested from the Lumi ecosystem.";
        }

        public static string LocalizeBiomeName(string biome)
        {
            if (string.IsNullOrEmpty(biome)) return "Natural Land";
            string lower = biome.ToLowerInvariant();
            if (lower.Contains("leafwood")) return "Leafwood";
            if (lower.Contains("bloomfield")) return "Bloomfield";
            if (lower.Contains("windheath")) return "Windheath";
            if (lower.Contains("reedmarsh")) return "Reedmarsh";
            if (lower.Contains("lilywater")) return "Lilywater";
            if (lower.Contains("streamstone")) return "Streamstone";
            if (lower.Contains("rainleaf")) return "Rainleaf";
            if (lower.Contains("sundunes")) return "Sundunes";
            if (lower.Contains("savannah")) return "Savannah";
            if (lower.Contains("oasis")) return "Oasis";
            if (lower.Contains("ember")) return "Ember";
            if (lower.Contains("crystalglade")) return "Crystalglade";
            if (lower.Contains("frostspire")) return "Frostspire";
            if (lower.Contains("driftfloe")) return "Driftfloe";
            if (lower.Contains("aurorafield")) return "Aurorafield";
            if (lower.Contains("dong co") || lower.Contains("đồng cỏ") || lower.Contains("meadow") || lower.Contains("plain")) return "Meadows";
            if (lower.Contains("che bien") || lower.Contains("chế biến") || lower.Contains("craft") || lower.Contains("workshop")) return "Crafting";
            return biome;
        }

        public static List<ResourceUIItem> Warehouse(ResourceProductionCatalog catalog, Func<string, int> stock, bool onlyCollected = true)
        {
            var items = new List<ResourceUIItem>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            if (catalog?.resources != null)
                foreach (var definition in catalog.resources)
                    if (definition != null && definition.isEnabled && definition.resource != null && seen.Add(definition.ResourceId))
                    {
                        var resource = definition.resource;
                        int currentStock = stock != null ? stock(definition.ResourceId) : 0;
                        if (onlyCollected && currentStock <= 0) continue;
                        items.Add(new ResourceUIItem { id = definition.ResourceId, name = LocalizeResourceName(definition.ResourceId, resource.resourceName),
                            icon = resource.icon, description = LocalizeResourceDescription(definition.ResourceId, resource.description), biome = LocalizeBiomeName(definition.affinity.ToString()),
                            tier = definition.tier == ResourceTier.Tier1 ? "T1" : "T2", category = "Resource", capacity = resource.maxStackSize,
                            stock = currentStock, isUnlocked = currentStock > 0 });
                    }

            // Gộp thêm nguyên liệu thô ngoài sinh cảnh (Lúa mì, Vỏ cây rụng) và 15 thành phẩm chế tạo từ CraftingCatalog
            try
            {
                var extraItems = CraftingCatalog.GetWarehouseExtraItems();
                if (extraItems != null)
                {
                    foreach (var extra in extraItems)
                    {
                        if (seen.Add(extra.id))
                        {
                            int currentStock = stock != null ? stock(extra.id) : 0;
                            if (onlyCollected && currentStock <= 0) continue;

                            string category = "Resource";
                            var recipe = CraftingCatalog.FindByOutput(extra.id);
                            if (recipe != null)
                            {
                                if (recipe.category == CraftingCategory.Food) category = "Food";
                                else if (recipe.category == CraftingCategory.Herbal) category = "Medicine";
                                else category = "Products";
                            }
                            else if (extra.tier == "Thức ăn" || extra.tier == "Food" || extra.id.Contains(".food."))
                            {
                                category = "Food";
                            }
                            else if (extra.tier == "Dược liệu" || extra.tier == "Herbal" || extra.tier == "Medicine" || extra.id.Contains(".herbal."))
                            {
                                category = "Medicine";
                            }

                            string biomeName = (category == "Food" || category == "Medicine" || extra.biome == "Chế biến" || extra.biome == "Crafting") ? "Crafting" : LocalizeBiomeName(extra.biome);

                            items.Add(new ResourceUIItem
                            {
                                id = extra.id,
                                name = LocalizeResourceName(extra.id, extra.name),
                                icon = extra.icon,
                                description = LocalizeResourceDescription(extra.id, extra.description),
                                biome = biomeName,
                                tier = extra.tier,
                                category = category,
                                capacity = extra.capacity,
                                stock = currentStock,
                                isUnlocked = currentStock > 0
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[LumiWorld Kho] Không thể nạp danh mục phụ chế tạo vào Kho: " + ex.Message);
            }

            int GetBiomeSortOrder(string biome)
            {
                if (string.Equals(biome, "Leafwood", StringComparison.OrdinalIgnoreCase)) return 1;
                if (string.Equals(biome, "Bloomfield", StringComparison.OrdinalIgnoreCase)) return 2;
                if (string.Equals(biome, "Windheath", StringComparison.OrdinalIgnoreCase)) return 3;
                if (string.Equals(biome, "Meadows", StringComparison.OrdinalIgnoreCase) || string.Equals(biome, "Đồng cỏ", StringComparison.OrdinalIgnoreCase)) return 4;
                if (string.Equals(biome, "Workshop", StringComparison.OrdinalIgnoreCase) || string.Equals(biome, "Chế biến", StringComparison.OrdinalIgnoreCase)) return 5;
                return 6;
            }

            items.Sort((a, b) =>
            {
                int orderA = GetBiomeSortOrder(a.biome);
                int orderB = GetBiomeSortOrder(b.biome);
                if (orderA != orderB) return orderA.CompareTo(orderB);
                int biomeComp = string.CompareOrdinal(a.biome, b.biome);
                return biomeComp != 0 ? biomeComp : string.CompareOrdinal(a.id, b.id);
            });
            return items;
        }

        public static List<ResourceUIItem> Collection(ResourceProductionCatalog catalog, Func<string, int> stock)
        {
            return Warehouse(catalog, stock, onlyCollected: false);
        }

        public static ResourceUIHabitat Habitat(HabitatState habitat, HabitatProductionState state,
            ResourceProductionCatalog catalog, ProductionRuntimeSettings settings, Func<string, CreatureCareView> readCare = null)
        {
            if (habitat == null) return null;
            var model = new ResourceUIHabitat { id = habitat.habitatId, title = LocalizeBiomeName(habitat.affinity.ToString()),
                hexCount = habitat.HexCount, residentCount = habitat.residents.Count, capacity = habitat.CreatureCapacity };
            var names = new List<string>();
            foreach (var resident in habitat.residents)
            {
                string name = catalog.speciesRegistry.TryGetActiveBySpeciesId(resident.speciesId, out var mapping) ? mapping.displayName : resident.speciesId;
                var care = readCare?.Invoke(resident.individualId);
                string condition = care == null ? "" : care.Status == CreatureHungerStatus.Hungry ? " · Hungry (Stopped)" : " · Working";
                names.Add(name + " · " + (resident.role == AffinityRole.Primary ? "Primary" : "Secondary") + " · " + resident.qualityRank.ToString().Replace("Rank", "") + condition);
            }
            model.residents = names.Count == 0 ? "No residents." : string.Join("\n", names);
            model.hint = habitat.HexCount < 3 ? "Requires 3 hexes to produce. Existing goods can still be collected." : "T1: Primary species · T2: Group combo";
            foreach (var slot in habitat.slots)
            {
                var definition = HabitatEligibilityService.FindDefinition(catalog, slot.selectedResourceId);
                bool unlocked = HabitatEligibilityService.IsSlotUnlocked(habitat, slot.tier, slot.index);
                var rate = state?.FindRate(slot.tier, slot.index);
                var eligibility = HabitatEligibilityService.EvaluateSelection(habitat, slot.tier, slot.index, slot.selectedResourceId, catalog);
                model.slots.Add(new ResourceUISlot { tier = slot.tier, index = slot.index, unlocked = unlocked,
                    resourceId = slot.selectedResourceId, icon = definition?.resource?.icon,
                    name = LocalizeResourceName(slot.selectedResourceId, definition?.resource?.resourceName ?? (string.IsNullOrEmpty(slot.selectedResourceId) ? "Unselected" : slot.selectedResourceId)),
                    rate = rate?.unitsPerMinute ?? 0,
                    reason = !unlocked ? "Unlocks at " + ResourceInventoryUILayout.UnlockHexCount(slot.tier, slot.index) + " Hexes" :
                        rate?.reason ?? eligibility.Reason });
            }
            model.buffers = Buffers(state == null ? null : new[] { state }, catalog, settings);
            var key = new StringBuilder(model.id).Append('|').Append(model.hexCount).Append('|').Append(model.residents).Append('|').Append(model.hint);
            foreach (var slot in model.slots) key.Append('|').Append(slot.resourceId).Append('|').Append(slot.reason).Append('|').Append(slot.rate);
            foreach (var buffer in model.buffers) key.Append('|').Append(buffer.resourceId);
            model.structureKey = key.ToString(); return model;
        }

        public static List<ResourceUIOption> Options(HabitatState habitat, ResourceProductionCatalog catalog, ResourceTier tier, int index)
        {
            var result = new List<ResourceUIOption>(); if (habitat == null || catalog == null) return result;
            float baseDuration = tier == ResourceTier.Tier1 ? 10f : 30f;
            foreach (var definition in catalog.GetResources(habitat.affinity, tier))
            {
                var eligibility = HabitatEligibilityService.EvaluateSelection(habitat, tier, index, definition.ResourceId, catalog);
                float dur = baseDuration;
                try
                {
                    var recipe = LumiWorld.Economy.Crafting.CraftingCatalog.FindByOutput(definition.ResourceId);
                    if (recipe != null && recipe.craftDurationSeconds > 0)
                        dur = recipe.craftDurationSeconds;
                }
                catch { }

                string timeStr = FormatDuration(dur);
                string desc = (definition.resource != null) ? LocalizeResourceDescription(definition.ResourceId, definition.resource.description) : "";
                BuildRequirementSummary(
                    habitat,
                    definition,
                    eligibility,
                    catalog.speciesRegistry,
                    out string reqText,
                    out List<ResourceRequiredCreatureInfo> reqCreatures);

                result.Add(new ResourceUIOption {
                    id = definition.ResourceId,
                    name = LocalizeResourceName(definition.ResourceId, definition.resource.resourceName),
                    icon = definition.resource.icon,
                    requirements = reqText,
                    eligible = eligibility.IsEligible,
                    reason = eligibility.Reason,
                    timeText = timeStr,
                    affinity = definition.affinity,
                    description = desc,
                    tier = definition.tier,
                    requiredCreatures = reqCreatures
                });
            }
            return result;
        }

        private static string FormatDuration(float seconds)
        {
            if (seconds <= 0) return "Instant";
            int total = Mathf.RoundToInt(seconds);
            int m = total / 60;
            int s = total % 60;
            if (m > 0)
            {
                return s > 0 ? $"{m}m {s:00}s" : $"{m}m";
            }
            return $"{s}s";
        }

        private static Dictionary<string, CardData> creatureCardByKeyCache;

        private static CardData ResolveCreatureCard(SpeciesMappingEntry entry)
        {
            if (entry == null) return null;
            if (entry.creatureCard != null && entry.creatureCard.cardImage != null)
                return entry.creatureCard;

            if (creatureCardByKeyCache == null)
            {
                creatureCardByKeyCache = new Dictionary<string, CardData>(StringComparer.OrdinalIgnoreCase);
                void IndexCard(CardData card)
                {
                    if (card == null || card.cardType != CardType.Creature) return;
                    if (!string.IsNullOrEmpty(card.cardID)) creatureCardByKeyCache[card.cardID] = card;
                    if (!string.IsNullOrEmpty(card.cardName)) creatureCardByKeyCache[card.cardName] = card;
                    if (card.animalSpeciesData != null && !string.IsNullOrEmpty(card.animalSpeciesData.speciesID))
                        creatureCardByKeyCache[card.animalSpeciesData.speciesID] = card;
                }

                foreach (var c in Resources.LoadAll<CardData>("Cards")) IndexCard(c);
                foreach (var c in Resources.LoadAll<CardData>("Shop")) IndexCard(c);
                if (CardShop.Cards != null)
                    for (int i = 0; i < CardShop.Cards.Count; i++) IndexCard(CardShop.Cards[i]);
            }

            if (!string.IsNullOrEmpty(entry.SpeciesId) && creatureCardByKeyCache.TryGetValue(entry.SpeciesId, out var bySpecies) && bySpecies != null)
                return bySpecies;
            if (!string.IsNullOrEmpty(entry.gddKey) && creatureCardByKeyCache.TryGetValue(entry.gddKey, out var byGdd) && byGdd != null)
                return byGdd;
            if (!string.IsNullOrEmpty(entry.displayName) && creatureCardByKeyCache.TryGetValue(entry.displayName, out var byName) && byName != null)
                return byName;
            return entry.creatureCard;
        }

        private static void BuildRequirementSummary(
            HabitatState habitat,
            ResourceProductionDefinition definition,
            HabitatEligibilityResult eligibility,
            SpeciesMappingRegistry registry,
            out string requirementsText,
            out List<ResourceRequiredCreatureInfo> requiredCreatures)
        {
            requiredCreatures = new List<ResourceRequiredCreatureInfo>();
            string biomeName = LocalizeBiomeName(habitat != null ? habitat.affinity.ToString() : "");
            if (definition == null || definition.requirements == null || definition.requirements.Count == 0)
            {
                requirementsText = eligibility != null ? eligibility.Reason : string.Empty;
                return;
            }

            var present = new List<string>();
            var missing = new List<string>();
            foreach (var requirement in definition.requirements)
            {
                if (requirement == null || !registry.TryGetByGddKey(requirement.gddSpeciesKey, out var entry)) continue;
                var individuals = new HashSet<string>();
                int count = 0;
                if (habitat != null && habitat.residents != null)
                {
                    foreach (var resident in habitat.residents)
                        if (resident.speciesId == entry.SpeciesId && resident.role == requirement.role &&
                            habitat.ContainsHex(resident.homeHex) &&
                            !string.IsNullOrEmpty(resident.individualId) && individuals.Add(resident.individualId))
                        {
                            count++;
                        }
                }

                string creatureName = !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : entry.gddKey;
                string roleLabel = requirement.role == AffinityRole.Primary ? "Primary" : "Secondary";
                bool isMet = count >= requirement.minimumCount;

                CardData card = ResolveCreatureCard(entry);
                requiredCreatures.Add(new ResourceRequiredCreatureInfo
                {
                    displayName = creatureName,
                    biomeName = biomeName,
                    roleLabel = roleLabel,
                    present = isMet,
                    cardSprite = card != null ? card.cardImage : null,
                    iconSprite = LumiWorldUITheme.CreatureDetailArt(creatureName)
                });

                if (isMet)
                    present.Add($"{creatureName} ({count}/{requirement.minimumCount})");
                else
                    missing.Add($"{creatureName} [{roleLabel} {count}/{requirement.minimumCount}]");
            }

            if (eligibility != null && eligibility.IsEligible && present.Count > 0)
            {
                requirementsText = $"Resident ready: {string.Join(", ", present)} in {biomeName}";
                return;
            }

            if (missing.Count > 0)
            {
                requirementsText = $"Place in {biomeName}: {string.Join(", ", missing)}";
                return;
            }

            requirementsText = eligibility != null && !string.IsNullOrEmpty(eligibility.Reason)
                ? eligibility.Reason
                : $"Requires creature in {biomeName}";
        }

        public static List<ResourceUIBuffer> Buffers(IReadOnlyList<HabitatProductionState> states,
            ResourceProductionCatalog catalog, ProductionRuntimeSettings settings, bool recoveryOnly = false)
        {
            var result = new List<ResourceUIBuffer>(); if (states == null) return result;
            foreach (var state in states)
            {
                if (recoveryOnly && !state.isRecovery) continue;
                foreach (var buffer in state.buffers)
                {
                    var definition = HabitatEligibilityService.FindDefinition(catalog, buffer.resourceId);
                    result.Add(new ResourceUIBuffer { habitatId = state.habitatId, resourceId = buffer.resourceId,
                        name = definition?.resource?.resourceName ?? buffer.resourceId, icon = definition?.resource?.icon,
                        amount = buffer.amount, recovery = state.isRecovery,
                        cap = settings == null ? 0 : buffer.tier == ResourceTier.Tier1 ? settings.tier1BufferCap : settings.tier2BufferCap });
                }
            }
            return result;
        }
    }
}
