using System;

namespace LumiWorld.Acs
{
    // Approved GDD rules for known resources. Additional resources remain data-driven.
    // Extend this reference when more GDD rules are approved; it never creates assets or starts production.
    internal static class GddResourceDesignReference
    {
        internal sealed class SpeciesSpec
        {
            internal readonly string Key, Id;
            internal readonly BiomeAffinity Primary, Secondary;
            internal SpeciesSpec(string key, string id, BiomeAffinity primary, BiomeAffinity secondary)
            { Key = key; Id = id; Primary = primary; Secondary = secondary; }
        }

        internal sealed class ResourceSpec
        {
            internal readonly string Id;
            internal readonly BiomeAffinity Affinity;
            internal readonly ResourceTier Tier;
            // Primary/secondary lists are AND; all minimum counts are 1.
            internal readonly string[] Primary, Secondary;
            internal ResourceSpec(string biome, string item, BiomeAffinity affinity, ResourceTier tier, string primary, string secondary = "")
            {
                Id = "resource." + biome + "." + item; Affinity = affinity; Tier = tier;
                Primary = primary.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                Secondary = secondary.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            }
        }

        internal static readonly SpeciesSpec[] Species =
        {
            new SpeciesSpec("spriglide", "flyingsquirrel", BiomeAffinity.Leafwood, BiomeAffinity.Windheath),
            new SpeciesSpec("bramblet", "deer", BiomeAffinity.Leafwood, BiomeAffinity.Windheath),
            new SpeciesSpec("frondle", "grasshopper", BiomeAffinity.Leafwood, BiomeAffinity.Bloomfield),
            new SpeciesSpec("petaluff", "caterpillar", BiomeAffinity.Bloomfield, BiomeAffinity.Leafwood),
            new SpeciesSpec("dandrift", "flowerdog", BiomeAffinity.Bloomfield, BiomeAffinity.Windheath),
            new SpeciesSpec("galume", "peacock", BiomeAffinity.Windheath, BiomeAffinity.Bloomfield),
            new SpeciesSpec("heathorn", "highlandcow", BiomeAffinity.Windheath, BiomeAffinity.Bloomfield),
            new SpeciesSpec("reedle", "mudskipper", BiomeAffinity.Reedmarsh, BiomeAffinity.Streamstone),
            new SpeciesSpec("craggle", "mossycrab", BiomeAffinity.Reedmarsh, BiomeAffinity.Streamstone),
            new SpeciesSpec("lotelle", "lotusswan", BiomeAffinity.Lilywater, BiomeAffinity.Reedmarsh),
            new SpeciesSpec("iriwing", "dragonfly", BiomeAffinity.Lilywater, BiomeAffinity.Streamstone),
            new SpeciesSpec("rivlet", "otter", BiomeAffinity.Streamstone, BiomeAffinity.Lilywater),
            new SpeciesSpec("pebbara", "capybara", BiomeAffinity.Streamstone, BiomeAffinity.Reedmarsh),
            new SpeciesSpec("fernkin", "grassfox", BiomeAffinity.Rainleaf, BiomeAffinity.Streamstone),
            new SpeciesSpec("puddleaf", "blossomfrog", BiomeAffinity.Rainleaf, BiomeAffinity.Reedmarsh),
            new SpeciesSpec("heliko", "parrot", BiomeAffinity.Rainleaf, BiomeAffinity.Streamstone),
            // Island 3 (Ember Dune — Arid)
            new SpeciesSpec("sparkrunner", "sparkrunner", BiomeAffinity.Sundunes, BiomeAffinity.Savannah),
            new SpeciesSpec("gildscarab", "gildscarab", BiomeAffinity.Sundunes, BiomeAffinity.None),
            new SpeciesSpec("agavethorn", "agavethorn", BiomeAffinity.Sundunes, BiomeAffinity.None),
            new SpeciesSpec("ambersting", "ambersting", BiomeAffinity.Sundunes, BiomeAffinity.Ember),
            new SpeciesSpec("mesamoth", "mesamoth", BiomeAffinity.Savannah, BiomeAffinity.None),
            new SpeciesSpec("pyrosable", "pyrosable", BiomeAffinity.Savannah, BiomeAffinity.Ember),
            new SpeciesSpec("sunquill", "sunquill", BiomeAffinity.Savannah, BiomeAffinity.None),
            new SpeciesSpec("floradiloph", "floradiloph", BiomeAffinity.Savannah, BiomeAffinity.Oasis),
            new SpeciesSpec("prismfin", "prismfin", BiomeAffinity.Oasis, BiomeAffinity.None),
            new SpeciesSpec("vapormel", "vapormel", BiomeAffinity.Oasis, BiomeAffinity.Sundunes),
            new SpeciesSpec("miraray", "miraray", BiomeAffinity.Oasis, BiomeAffinity.None),
            new SpeciesSpec("miragelynx", "miragelynx", BiomeAffinity.Oasis, BiomeAffinity.Sundunes),
            new SpeciesSpec("cinderlotl", "cinderlotl", BiomeAffinity.Ember, BiomeAffinity.None),
            new SpeciesSpec("ashplume", "ashplume", BiomeAffinity.Ember, BiomeAffinity.Oasis),
            new SpeciesSpec("calderoise", "calderoise", BiomeAffinity.Ember, BiomeAffinity.None),
            new SpeciesSpec("pyrohawk", "pyrohawk", BiomeAffinity.Ember, BiomeAffinity.Savannah),
            // Island 4 (Frostveil — Frost)
            new SpeciesSpec("rimechime", "rimechime", BiomeAffinity.Crystalglade, BiomeAffinity.Frostspire),
            new SpeciesSpec("glacistalk", "glacistalk", BiomeAffinity.Crystalglade, BiomeAffinity.Driftfloe),
            new SpeciesSpec("narvelis", "narvelis", BiomeAffinity.Driftfloe, BiomeAffinity.Frostspire),
            new SpeciesSpec("laprism", "laprism", BiomeAffinity.Driftfloe, BiomeAffinity.Crystalglade),
            new SpeciesSpec("yukiveil", "yukiveil", BiomeAffinity.Frostspire, BiomeAffinity.Crystalglade),
            new SpeciesSpec("smilofrost", "smilofrost", BiomeAffinity.Frostspire, BiomeAffinity.Driftfloe),
            new SpeciesSpec("auroradon", "auroradon", BiomeAffinity.Aurorafield, BiomeAffinity.None),
            new SpeciesSpec("cresselune", "cresselune", BiomeAffinity.Aurorafield, BiomeAffinity.None)
        };

        internal static readonly ResourceSpec[] Resources =
        {
            new ResourceSpec("leafwood", "oak_wood", BiomeAffinity.Leafwood, ResourceTier.Tier1, "spriglide"),
            new ResourceSpec("leafwood", "sticks", BiomeAffinity.Leafwood, ResourceTier.Tier1, "bramblet"),
            new ResourceSpec("leafwood", "tender_leaves", BiomeAffinity.Leafwood, ResourceTier.Tier1, "frondle"),
            new ResourceSpec("leafwood", "raspberries", BiomeAffinity.Leafwood, ResourceTier.Tier2, "bramblet", "petaluff"),
            new ResourceSpec("leafwood", "acorns", BiomeAffinity.Leafwood, ResourceTier.Tier2, "spriglide,frondle", "petaluff"),
            new ResourceSpec("bloomfield", "wild_daisies", BiomeAffinity.Bloomfield, ResourceTier.Tier1, "petaluff"),
            new ResourceSpec("bloomfield", "dandelion_flowers", BiomeAffinity.Bloomfield, ResourceTier.Tier1, "dandrift"),
            new ResourceSpec("bloomfield", "nectar", BiomeAffinity.Bloomfield, ResourceTier.Tier2, "petaluff", "galume"),
            new ResourceSpec("bloomfield", "wheat", BiomeAffinity.Bloomfield, ResourceTier.Tier2, "dandrift", "heathorn"),
            new ResourceSpec("bloomfield", "lavender_sprigs", BiomeAffinity.Bloomfield, ResourceTier.Tier2, "dandrift", "frondle,heathorn"),
            new ResourceSpec("windheath", "foxtail_plumes", BiomeAffinity.Windheath, ResourceTier.Tier1, "galume"),
            new ResourceSpec("windheath", "lichen", BiomeAffinity.Windheath, ResourceTier.Tier1, "heathorn"),
            new ResourceSpec("windheath", "rosemary", BiomeAffinity.Windheath, ResourceTier.Tier2, "galume", "dandrift"),
            new ResourceSpec("windheath", "juniper_berries", BiomeAffinity.Windheath, ResourceTier.Tier2, "heathorn", "spriglide,bramblet"),
            new ResourceSpec("windheath", "flax_stalks", BiomeAffinity.Windheath, ResourceTier.Tier2, "galume,heathorn", "dandrift"),
            new ResourceSpec("windheath", "mountain_blueberries", BiomeAffinity.Windheath, ResourceTier.Tier2, "heathorn", "dandrift,spriglide"),
            new ResourceSpec("reedmarsh", "reed_stalks", BiomeAffinity.Reedmarsh, ResourceTier.Tier1, "reedle", ""),
            new ResourceSpec("reedmarsh", "wet_clay", BiomeAffinity.Reedmarsh, ResourceTier.Tier1, "craggle", ""),
            new ResourceSpec("lilywater", "lotus_leaves", BiomeAffinity.Lilywater, ResourceTier.Tier1, "lotelle", ""),
            new ResourceSpec("lilywater", "water_mint", BiomeAffinity.Lilywater, ResourceTier.Tier1, "iriwing", ""),
            new ResourceSpec("streamstone", "stream_waterweed", BiomeAffinity.Streamstone, ResourceTier.Tier1, "rivlet", ""),
            new ResourceSpec("streamstone", "river_stones", BiomeAffinity.Streamstone, ResourceTier.Tier1, "pebbara", ""),
            new ResourceSpec("rainleaf", "fern_fronds", BiomeAffinity.Rainleaf, ResourceTier.Tier1, "fernkin", ""),
            new ResourceSpec("rainleaf", "pitcher_dew", BiomeAffinity.Rainleaf, ResourceTier.Tier1, "puddleaf", ""),
            new ResourceSpec("rainleaf", "hibiscus_blooms", BiomeAffinity.Rainleaf, ResourceTier.Tier1, "heliko", ""),
            new ResourceSpec("rainleaf", "tropical_fruit", BiomeAffinity.Rainleaf, ResourceTier.Tier2, "fernkin,heliko", ""),
            new ResourceSpec("rainleaf", "resin", BiomeAffinity.Rainleaf, ResourceTier.Tier2, "fernkin,puddleaf", ""),
            new ResourceSpec("rainleaf", "cacao_pods", BiomeAffinity.Rainleaf, ResourceTier.Tier2, "fernkin,puddleaf,heliko", ""),
            new ResourceSpec("lilywater", "water_lettuce", BiomeAffinity.Lilywater, ResourceTier.Tier2, "lotelle", "rivlet"),
            new ResourceSpec("lilywater", "water_caltrops", BiomeAffinity.Lilywater, ResourceTier.Tier2, "lotelle,iriwing", "rivlet"),
            new ResourceSpec("lilywater", "cattail", BiomeAffinity.Lilywater, ResourceTier.Tier2, "iriwing", "rivlet"),
            new ResourceSpec("streamstone", "sugarcane_stalks", BiomeAffinity.Streamstone, ResourceTier.Tier2, "rivlet", "iriwing,heliko"),
            new ResourceSpec("streamstone", "rattan_canes", BiomeAffinity.Streamstone, ResourceTier.Tier2, "rivlet", "fernkin,heliko"),
            new ResourceSpec("streamstone", "limestone", BiomeAffinity.Streamstone, ResourceTier.Tier2, "pebbara", "craggle"),
            new ResourceSpec("streamstone", "driftwood", BiomeAffinity.Streamstone, ResourceTier.Tier2, "pebbara", "reedle,fernkin"),
            new ResourceSpec("reedmarsh", "reed_plumes", BiomeAffinity.Reedmarsh, ResourceTier.Tier2, "reedle", "pebbara"),
            new ResourceSpec("reedmarsh", "water_chestnuts", BiomeAffinity.Reedmarsh, ResourceTier.Tier2, "craggle", "lotelle,puddleaf"),
            new ResourceSpec("streamstone", "spring_water", BiomeAffinity.Streamstone, ResourceTier.Tier2, "rivlet,pebbara", ""),
            // Island 3 — Sundunes
            new ResourceSpec("sundunes", "golden_silica_sand", BiomeAffinity.Sundunes, ResourceTier.Tier1, "sparkrunner", ""),
            new ResourceSpec("sundunes", "sun_gold_dust", BiomeAffinity.Sundunes, ResourceTier.Tier1, "gildscarab", ""),
            new ResourceSpec("sundunes", "prickly_pear", BiomeAffinity.Sundunes, ResourceTier.Tier1, "agavethorn", ""),
            new ResourceSpec("sundunes", "raw_sun_amber", BiomeAffinity.Sundunes, ResourceTier.Tier1, "ambersting", ""),
            new ResourceSpec("sundunes", "saffron_threads", BiomeAffinity.Sundunes, ResourceTier.Tier2, "sparkrunner", "vapormel"),
            new ResourceSpec("sundunes", "cactus_blossom", BiomeAffinity.Sundunes, ResourceTier.Tier2, "agavethorn,ambersting", "miragelynx"),
            // Island 3 — Savannah
            new ResourceSpec("savannah", "baobab_pod", BiomeAffinity.Savannah, ResourceTier.Tier1, "mesamoth", ""),
            new ResourceSpec("savannah", "kopje_red_ochre", BiomeAffinity.Savannah, ResourceTier.Tier1, "pyrosable", ""),
            new ResourceSpec("savannah", "sun_citrine", BiomeAffinity.Savannah, ResourceTier.Tier1, "sunquill", ""),
            new ResourceSpec("savannah", "marula_fruit", BiomeAffinity.Savannah, ResourceTier.Tier1, "floradiloph", ""),
            new ResourceSpec("savannah", "myrrh_resin", BiomeAffinity.Savannah, ResourceTier.Tier2, "mesamoth,pyrosable", "sparkrunner"),
            new ResourceSpec("savannah", "flame_lily", BiomeAffinity.Savannah, ResourceTier.Tier2, "floradiloph", "pyrohawk"),
            // Island 3 — Oasis
            new ResourceSpec("oasis", "oasis_salt_crystal", BiomeAffinity.Oasis, ResourceTier.Tier1, "prismfin", ""),
            new ResourceSpec("oasis", "golden_dates", BiomeAffinity.Oasis, ResourceTier.Tier1, "vapormel", ""),
            new ResourceSpec("oasis", "mirage_opal", BiomeAffinity.Oasis, ResourceTier.Tier1, "miraray", ""),
            new ResourceSpec("oasis", "mirror_quartz", BiomeAffinity.Oasis, ResourceTier.Tier1, "miragelynx", ""),
            new ResourceSpec("oasis", "oasis_pomegranate", BiomeAffinity.Oasis, ResourceTier.Tier2, "vapormel", "ashplume"),
            new ResourceSpec("oasis", "adenium_bloom", BiomeAffinity.Oasis, ResourceTier.Tier2, "miraray,miragelynx", "floradiloph"),
            // Island 3 — Ember
            new ResourceSpec("ember", "sulfur_crystal", BiomeAffinity.Ember, ResourceTier.Tier1, "cinderlotl", ""),
            new ResourceSpec("ember", "ember_charcoal", BiomeAffinity.Ember, ResourceTier.Tier1, "ashplume", ""),
            new ResourceSpec("ember", "hex_basalt", BiomeAffinity.Ember, ResourceTier.Tier1, "calderoise", ""),
            new ResourceSpec("ember", "obsidian_shards", BiomeAffinity.Ember, ResourceTier.Tier1, "pyrohawk", ""),
            new ResourceSpec("ember", "ember_pepper", BiomeAffinity.Ember, ResourceTier.Tier2, "ashplume", "pyrosable"),
            new ResourceSpec("ember", "magma_core", BiomeAffinity.Ember, ResourceTier.Tier2, "calderoise,pyrohawk", "ambersting"),
            // Island 4 — Crystalglade
            new ResourceSpec("crystalglade", "crystal_snow_blossom", BiomeAffinity.Crystalglade, ResourceTier.Tier1, "rimechime", ""),
            new ResourceSpec("crystalglade", "glacier_ice_cube", BiomeAffinity.Crystalglade, ResourceTier.Tier1, "glacistalk", ""),
            new ResourceSpec("crystalglade", "rime_ice_resin", BiomeAffinity.Crystalglade, ResourceTier.Tier2, "rimechime,glacistalk", ""),
            new ResourceSpec("crystalglade", "arctic_cloudberry", BiomeAffinity.Crystalglade, ResourceTier.Tier2, "rimechime", "yukiveil,laprism"),
            // Island 4 — Driftfloe
            new ResourceSpec("driftfloe", "arctic_ice_pearl", BiomeAffinity.Driftfloe, ResourceTier.Tier1, "narvelis", ""),
            new ResourceSpec("driftfloe", "frost_lotus_root", BiomeAffinity.Driftfloe, ResourceTier.Tier1, "laprism", ""),
            new ResourceSpec("driftfloe", "glacial_lotus_nectar", BiomeAffinity.Driftfloe, ResourceTier.Tier2, "narvelis,laprism", ""),
            new ResourceSpec("driftfloe", "arctic_ice_kelp", BiomeAffinity.Driftfloe, ResourceTier.Tier2, "laprism", "glacistalk,smilofrost"),
            // Island 4 — Frostspire
            new ResourceSpec("frostspire", "powder_snowball", BiomeAffinity.Frostspire, ResourceTier.Tier1, "yukiveil", ""),
            new ResourceSpec("frostspire", "alpine_blue_slate", BiomeAffinity.Frostspire, ResourceTier.Tier1, "smilofrost", ""),
            new ResourceSpec("frostspire", "solfrost_bell_herb", BiomeAffinity.Frostspire, ResourceTier.Tier2, "yukiveil,smilofrost", ""),
            new ResourceSpec("frostspire", "spire_ice_quartz", BiomeAffinity.Frostspire, ResourceTier.Tier2, "smilofrost", "rimechime,narvelis"),
            // Island 4 — Aurorafield (Secret Epic)
            new ResourceSpec("aurorafield", "aurora_prism_shard", BiomeAffinity.Aurorafield, ResourceTier.Tier1, "auroradon", ""),
            new ResourceSpec("aurorafield", "lunar_silver_frost_dust", BiomeAffinity.Aurorafield, ResourceTier.Tier1, "cresselune", ""),
            new ResourceSpec("aurorafield", "celestial_aurora_dew", BiomeAffinity.Aurorafield, ResourceTier.Tier2, "auroradon,cresselune", "")
        };
    }
}
