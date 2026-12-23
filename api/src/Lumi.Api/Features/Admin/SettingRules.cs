using System.Globalization;
using Lumi.Api.Features.Ads;
using Lumi.Api.Features.Site;

namespace Lumi.Api.Features.Admin;

internal sealed record SettingRule(string Group, string Type, int? Min=null, int? Max=null)
{
    // Exact game_config keys seeded in the migrations. New catalog items require review.
    internal static readonly Dictionary<string,SettingRule> Allowed = Build();
    private static Dictionary<string,SettingRule> Build()
    {
        var rules = new Dictionary<string,SettingRule>(StringComparer.Ordinal)
        {
            ["market.feePercent"] = new("economy","int",0,50),
            ["market.maxActiveListings"] = new("economy","int",0,1000),
            ["market.listingHours"] = new("economy","int",1,720),
            ["market.minPriceFactor"] = new("economy","factor",0,100),
            ["market.maxPriceFactor"] = new("economy","factor",0,100),
            ["market.maxCardsPerListing"] = new("economy","int",1,1000),
            ["market.maxActiveCardListings"] = new("economy","int",0,1000),
            ["trade.offerHours"] = new("economy","int",1,720),
            ["trade.maxPendingOutgoing"] = new("economy","int",0,1000),
            ["trade.maxCardsPerSide"] = new("economy","int",1,1000),
            ["payment.orderMinutes"] = new("economy","int",1,1440),
            ["payment.maxPendingOrders"] = new("economy","int",0,100),
            ["obstacle.allowedKinds"] = new("game","kinds"),
            ["obstacle.feeCoins"] = new("game","int",0,1000000),
            ["obstacle.dailyLimit"] = new("game","int",0,1000),
            ["obstacle.maxPendingPerWorld"] = new("game","int",0,1000),
            ["obstacle.newPlayerProtectionHours"] = new("game","int",0,8760),
            ["sync.inboxSeconds"] = new("game","int",1,86400),
            ["save.uploadSeconds"] = new("game","int",1,86400),
            ["world.maxTiles"] = new("game","int",1,100000),
            [AdsEndpoints.DailyLimitKey] = new("ads","int",1,50),
            [AdsEndpoints.TicketMinutesKey] = new("ads","int",1,120),
            [AdsEndpoints.WatchSecondsKey] = new("ads","int",5,300),
            [AdsEndpoints.EnabledKey] = new("ads","bool"),
            [AdsEndpoints.DirectLinkKey] = new("ads","url"),
            [SiteEndpoints.MediaBaseUrlKey] = new("media","url")
        };
        string[] catalog = [
            "card.cow_1",
            "card.creature_blossomfrog",
            "card.creature_capybara",
            "card.creature_caterpillar",
            "card.creature_deer",
            "card.creature_dragonfly",
            "card.creature_flowerdog",
            "card.creature_flyingsquirrel",
            "card.creature_fox",
            "card.creature_grassfox",
            "card.creature_grasshopper",
            "card.creature_highlandcow",
            "card.creature_otter",
            "card.creature_parrot",
            "card.creature_peacock",
            "card.creature_agavethorn",
            "card.creature_ambersting",
            "card.creature_ashplume",
            "card.creature_auroradon",
            "card.creature_breezehorn",
            "card.creature_calderoise",
            "card.creature_cinderlotl",
            "card.creature_cresselune",
            "card.creature_floradiloph",
            "card.creature_florawisp",
            "card.creature_gildscarab",
            "card.creature_glacistalk",
            "card.creature_karstshell",
            "card.creature_koipetal",
            "card.creature_laprism",
            "card.creature_lotelle",
            "card.creature_mesamoth",
            "card.creature_miragelynx",
            "card.creature_miraray",
            "card.creature_mossycrab",
            "card.creature_narvelis",
            "card.creature_pinepang",
            "card.creature_prismagale",
            "card.creature_prismfin",
            "card.creature_pyrohawk",
            "card.creature_pyrosable",
            "card.creature_quetzalcroak",
            "card.creature_reedle",
            "card.creature_rilljay",
            "card.creature_rimechime",
            "card.creature_seraphin",
            "card.creature_silenepuff",
            "card.creature_smilofrost",
            "card.creature_sparkrunner",
            "card.creature_sunquill",
            "card.creature_sylvaegis",
            "card.creature_tropiflora",
            "card.creature_vapormel",
            "card.creature_yukiveil",
            "flower",
            "herb",
            "resource.aurorafield.aurora_prism_shard",
            "resource.aurorafield.celestial_aurora_dew",
            "resource.aurorafield.lunar_silver_frost_dust",
            "resource.bloomfield.daisy_pollen_bites",
            "resource.bloomfield.dandelion_flowers",
            "resource.bloomfield.dried_dandelion",
            "resource.bloomfield.herbal_flower_powder",
            "resource.bloomfield.lavender_sprigs",
            "resource.bloomfield.nectar",
            "resource.bloomfield.nectar_essence",
            "resource.bloomfield.wheat",
            "resource.bloomfield.wild_daisies",
            "resource.craft.celestial_moon_reliquary",
            "resource.craft.frost_blossom_windchime",
            "resource.craft.gilded_sun_amber_flask",
            "resource.craft.glacial_prism_astrolabe",
            "resource.craft.glazed_ceramic_vessel",
            "resource.craft.kopje_terracotta_amphora",
            "resource.craft.mirage_opal_mirror",
            "resource.craft.obsidian_magma_reliquary",
            "resource.craft.pressed_flower_paper",
            "resource.craft.prismatic_parchment",
            "resource.craft.scented_paper",
            "resource.crystalglade.arctic_cloudberry",
            "resource.crystalglade.crystal_snow_blossom",
            "resource.crystalglade.glacier_ice_cube",
            "resource.crystalglade.rime_ice_resin",
            "resource.driftfloe.arctic_ice_kelp",
            "resource.driftfloe.arctic_ice_pearl",
            "resource.driftfloe.frost_lotus_root",
            "resource.driftfloe.glacial_lotus_nectar",
            "resource.ember.ember_charcoal",
            "resource.ember.ember_pepper",
            "resource.ember.hex_basalt",
            "resource.ember.magma_core",
            "resource.ember.obsidian_shards",
            "resource.ember.sulfur_crystal",
            "resource.food.baobab_pomegranate_tart",
            "resource.food.berry_snowball_gelato",
            "resource.food.dried_wild_berries_mix",
            "resource.food.gilded_blossom_tart",
            "resource.food.grand_aurora_cloudberry_parfait",
            "resource.food.iced_frost_lotus_cooler",
            "resource.food.royal_oasis_feast",
            "resource.food.spiced_date_pear_jam",
            "resource.food.sunlit_canopy_compote",
            "resource.food.tropical_cacao_bites",
            "resource.food.wild_berry_nut_cake",
            "resource.forest.wild_herbal_syrup",
            "resource.frostspire.alpine_blue_slate",
            "resource.frostspire.powder_snowball",
            "resource.frostspire.solfrost_bell_herb",
            "resource.frostspire.spire_ice_quartz",
            "resource.herbal.aurora_panacea_elixir",
            "resource.herbal.desert_myrrh_incense",
            "resource.herbal.hearth_bell_warming_tonic",
            "resource.herbal.lotus_dew_perfume",
            "resource.herbal.lotus_mint_tea",
            "resource.herbal.saffron_cactus_elixir",
            "resource.herbal.sylvan_elixir",
            "resource.leafwood.acorns",
            "resource.leafwood.bark_paper",
            "resource.leafwood.dried_raspberries",
            "resource.leafwood.fallen_bark",
            "resource.leafwood.honey_glazed_acorns",
            "resource.leafwood.oak_wood",
            "resource.leafwood.raspberries",
            "resource.leafwood.roasted_acorns",
            "resource.leafwood.sticks",
            "resource.leafwood.tender_leaves",
            "resource.leafwood.tender_leaves_crispy",
            "resource.lilywater.cattail",
            "resource.lilywater.lotus_leaves",
            "resource.lilywater.water_caltrops",
            "resource.lilywater.water_lettuce",
            "resource.lilywater.water_mint",
            "resource.oasis.adenium_bloom",
            "resource.oasis.golden_dates",
            "resource.oasis.mirage_opal",
            "resource.oasis.mirror_quartz",
            "resource.oasis.oasis_pomegranate",
            "resource.oasis.oasis_salt_crystal",
            "resource.plain.wheat",
            "resource.plain.wheat_flour",
            "resource.rainleaf.cacao_pods",
            "resource.rainleaf.fern_fronds",
            "resource.rainleaf.hibiscus_blooms",
            "resource.rainleaf.pitcher_dew",
            "resource.rainleaf.resin",
            "resource.rainleaf.tropical_fruit",
            "resource.rare.aqua_quartz_relic",
            "resource.rare.gale_blossom_pollen",
            "resource.rare.golden_canopy_fruit",
            "resource.rare.lotus_dew_pearl",
            "resource.rare.prism_feather",
            "resource.rare.sylvan_essence",
            "resource.reedmarsh.reed_plumes",
            "resource.reedmarsh.reed_stalks",
            "resource.reedmarsh.water_chestnuts",
            "resource.reedmarsh.wet_clay",
            "resource.refined.aqua_quartz_cameo",
            "resource.refined.cane_syrup",
            "resource.refined.cryo_polished_lens",
            "resource.refined.desert_crystal_glass",
            "resource.refined.star_silver_filigree",
            "resource.savannah.baobab_pod",
            "resource.savannah.flame_lily",
            "resource.savannah.kopje_red_ochre",
            "resource.savannah.marula_fruit",
            "resource.savannah.myrrh_resin",
            "resource.savannah.sun_citrine",
            "resource.streamstone.driftwood",
            "resource.streamstone.limestone",
            "resource.streamstone.rattan_canes",
            "resource.streamstone.river_stones",
            "resource.streamstone.spring_water",
            "resource.streamstone.stream_waterweed",
            "resource.streamstone.sugarcane_stalks",
            "resource.sundunes.cactus_blossom",
            "resource.sundunes.golden_silica_sand",
            "resource.sundunes.prickly_pear",
            "resource.sundunes.raw_sun_amber",
            "resource.sundunes.saffron_threads",
            "resource.sundunes.sun_gold_dust",
            "resource.windheath.dried_mountain_blueberries",
            "resource.windheath.flax_stalks",
            "resource.windheath.foxtail_plumes",
            "resource.windheath.juniper_berries",
            "resource.windheath.lichen",
            "resource.windheath.mountain_blueberries",
            "resource.windheath.rosemary",
            "resource.windheath.toasted_lichen_crisps",
            "wood"
        ];
        foreach (string item in catalog) rules.Add("market.baseValue."+item,new("economy","int",0,1000000));
        return rules;
    }

    internal bool Valid(string key, string value)
    {
        if (value.Contains('\0') || value.Length > 500) return false;
        if (Group=="ads" && !AdsEndpoints.IsValid(key,value,out _)) return false;
        if (Group=="media") return SiteEndpoints.IsMediaFolder(value);
        return Type switch {
            "int" => int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out int n) && n>=Min && n<=Max,
            "factor" => decimal.TryParse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var d)
                && d>0 && d<=Max && value.Length<=16,
            "kinds" => IsObstacleKindList(value),
            "url" => value=="" || Uri.TryCreate(value,UriKind.Absolute,out var u)
                && u.Scheme=="https" && u.Host.Length>0 && u.UserInfo.Length==0 && !value.Any(char.IsWhiteSpace),
            "bool" => value is "true" or "false",
            _ => false
        };
    }

    /// <summary>Tên trùng DisasterKind phía client: thiên tai riêng của đảo đầu, đảo Wet, Ember Dune và Frostveil.</summary>
    internal static readonly string[] ObstacleKinds =
        ["ForestFire", "Cyclone", "Drought", "RainSquall", "DampMist", "MonsoonTempest",
         "Sandstorm", "Heatwave", "VolcanicEruption", "FrostGale", "Blizzard", "Hailstorm"];

    /// <summary>Danh sách cách nhau bằng dấu phẩy, ít nhất một loại, không trùng, không khoảng trắng.</summary>
    internal static bool IsObstacleKindList(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        string[] parts = value.Split(',');
        return parts.All(p => ObstacleKinds.Contains(p, StringComparer.Ordinal))
            && parts.Distinct(StringComparer.Ordinal).Count() == parts.Length;
    }

    internal static string[] Related(string key) => key switch {
        "market.minPriceFactor" or "market.maxPriceFactor" => ["market.minPriceFactor","market.maxPriceFactor"],
        "ads.watchSeconds" or "ads.ticketMinutes" => ["ads.watchSeconds","ads.ticketMinutes"],
        _ => [key]
    };

    internal static bool Compatible(string key, Dictionary<string,string> values)
    {
        bool Number(string name,out decimal n) => decimal.TryParse(values.GetValueOrDefault(name),
            NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n);
        var pair = Related(key);
        if (pair.Length==1) return true;
        if (!Number(pair[0],out var left) || !Number(pair[1],out var right)) return false;
        return pair[0]=="ads.watchSeconds" ? left<right*60 : left<=right;
    }
}
