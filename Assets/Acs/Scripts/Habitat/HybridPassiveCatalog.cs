using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    [Serializable]
    public sealed class LegendVfxTheme
    {
        public Color primaryColor = new Color(0.28f, 0.85f, 0.78f, 1f);
        public Color secondaryColor = new Color(1f, 0.96f, 0.84f, 1f);
        public Color accentColor = new Color(0.75f, 0.62f, 1f, 1f);
    }

    [Serializable]
    public sealed class HybridPassiveDefinition
    {
        [Header("Identity")]
        public string speciesId;
        public string displayName;
        public CardRarity rarity = CardRarity.Epic;
        public BiomeAffinity primaryAffinity = BiomeAffinity.None;
        public bool requiresPrimaryBiome = true;
        [Tooltip("True for Legend hybrids: aura covers host biome + all directly adjacent formed biomes (radius = 1 biome).")]
        public bool affectsAdjacentBiomes;

        [Header("Protection & Care (Legend)")]
        public List<DisasterKind> blockedDisasters = new List<DisasterKind>();
        public bool blocksDisease;
        [Range(0.25f, 1f)]
        public float hungerDecayMultiplier = 1f;

        [Header("Production & Harvest")]
        [Min(0f)]
        public float productionSpeedBonus;
        [Range(0f, 1f)]
        public float doubleHarvestChance;

        [Header("Order Board (Epic)")]
        [Min(0f)]
        public float vipOrderChanceBonus;
        [Min(0f)]
        public float starterOrderCoinBonus;
        [Range(0.25f, 1f)]
        public float orderRefillCooldownMultiplier = 1f;

        [Header("Rare Harvest Drop")]
        public string rareDropResourceId;
        public string rareDropDisplayName;
        [Range(0f, 1f)]
        public float rareDropChance;

        [Header("UI Presentation & VFX Theme")]
        public string effectTitle;
        [TextArea(1, 3)]
        public string effectShortDesc;
        public LegendVfxTheme vfxTheme = new LegendVfxTheme();
    }

    public sealed class RareDropRule
    {
        public string ResourceId { get; }
        public string DisplayName { get; }
        public float Chance { get; }
        public string SourceSpeciesName { get; }

        public RareDropRule(string resourceId, string displayName, float chance, string sourceSpeciesName)
        {
            ResourceId = resourceId;
            DisplayName = displayName;
            Chance = chance;
            SourceSpeciesName = sourceSpeciesName;
        }
    }

    /// <summary>
    /// Clean read-model contract shared by Biome HUD (P-05), placement preview, and Legend VFX.
    /// </summary>
    public sealed class ActiveHybridEffectViewModel
    {
        public string IndividualId;
        public string SpeciesId;
        public string DisplayName;
        public CardRarity Tier;
        public BiomeAffinity PrimaryAffinity;
        public string HostHabitatId;
        public BiomeAffinity HostAffinity;
        public bool IsEffectActive;
        public bool IsSuppressedByDuplicateApex;
        public List<string> AffectedHabitatIds = new List<string>();
        public string EffectTitle;
        public string EffectShortDesc;
        public string RareDropResourceId;
        public string RareDropDisplayName;
        public float RareDropChance;
        public LegendVfxTheme Theme;
        public Vector3 HostWorldPosition;
    }

    public sealed class BiomeHybridAuraSummary
    {
        public string HabitatId;
        public ActiveHybridEffectViewModel ResidentEffect;
        public List<ActiveHybridEffectViewModel> NeighborLegendEffects = new List<ActiveHybridEffectViewModel>();
        public Dictionary<DisasterKind, ActiveHybridEffectViewModel> BlockedDisasters = new Dictionary<DisasterKind, ActiveHybridEffectViewModel>();
        public bool BlocksDisease;
        public float HungerDecayMultiplier = 1f;
        public float ProductionSpeedMultiplier = 1f;
        public float DoubleHarvestChance;
        public List<RareDropRule> RareDrops = new List<RareDropRule>();

        public bool HasAnyDisplayableEntry =>
            ResidentEffect != null || (NeighborLegendEffects != null && NeighborLegendEffects.Count > 0);
    }

    public interface IHybridAuraQueryService
    {
        event Action OnActiveHybridEffectsChanged;
        IReadOnlyList<ActiveHybridEffectViewModel> AllEffects { get; }
        BiomeHybridAuraSummary GetBiomeSummary(string habitatId);
        bool TryGetActiveBlocker(string habitatId, DisasterKind kind, out ActiveHybridEffectViewModel blocker);
    }

    [CreateAssetMenu(fileName = "HybridPassiveCatalog", menuName = "LumiWorld/Hybrids/Hybrid Passive Catalog")]
    public sealed class HybridPassiveCatalog : ScriptableObject
    {
        public const string ResourcesPath = "HybridPassiveCatalog";

        public List<HybridPassiveDefinition> definitions = new List<HybridPassiveDefinition>();

        private static HybridPassiveCatalog cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cached = null;

        public static HybridPassiveCatalog LoadOrDefault()
        {
            if (cached != null) return cached;

            cached = Resources.Load<HybridPassiveCatalog>(ResourcesPath);
            if (cached == null)
            {
                cached = CreateInstance<HybridPassiveCatalog>();
                cached.name = "HybridPassiveCatalog_RuntimeDefault";
                cached.definitions = CreateDefaultDefinitions();
            }
            else if (cached.definitions == null || cached.definitions.Count == 0)
            {
                cached.definitions = CreateDefaultDefinitions();
            }

            return cached;
        }

        public bool TryFind(string speciesId, out HybridPassiveDefinition definition)
        {
            definition = null;
            if (string.IsNullOrWhiteSpace(speciesId) || definitions == null) return false;

            string norm = NormalizeKey(speciesId);
            for (int i = 0; i < definitions.Count; i++)
            {
                HybridPassiveDefinition d = definitions[i];
                if (d == null) continue;
                if (string.Equals(NormalizeKey(d.speciesId), norm, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(NormalizeKey(d.displayName), norm, StringComparison.OrdinalIgnoreCase))
                {
                    definition = d;
                    return true;
                }
            }
            return false;
        }

        public static string NormalizeKey(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string s = raw.Trim().ToLowerInvariant();
            if (s.StartsWith("creature_", StringComparison.Ordinal)) s = s.Substring(9);
            if (s.EndsWith("_anm", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 4);
            if (s.EndsWith("species", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 7);
            return s.Trim();
        }

        public static List<HybridPassiveDefinition> CreateDefaultDefinitions()
        {
            return new List<HybridPassiveDefinition>
            {
                // --- 2 EPIC HYBRIDS (Host Primary Biome Economy / Order Board) ---
                new HybridPassiveDefinition
                {
                    speciesId = "breezehorn",
                    displayName = "Breezehorn",
                    rarity = CardRarity.Epic,
                    primaryAffinity = BiomeAffinity.Bloomfield,
                    requiresPrimaryBiome = true,
                    affectsAdjacentBiomes = false,
                    vipOrderChanceBonus = 0.65f,
                    starterOrderCoinBonus = 0.20f,
                    orderRefillCooldownMultiplier = 1f,
                    rareDropResourceId = "resource.rare.gale_blossom_pollen",
                    rareDropDisplayName = "Gale Blossom Pollen",
                    rareDropChance = 0.35f,
                    effectTitle = "Breezeborne Patronage",
                    effectShortDesc = "+20% Starter Order Coins, higher VIP Order rate & drops Gale Blossom Pollen.",
                    vfxTheme = new LegendVfxTheme
                    {
                        primaryColor = HexColor("#F7D87C"),
                        secondaryColor = HexColor("#FFF8E3"),
                        accentColor = HexColor("#F59CB7")
                    }
                },
                new HybridPassiveDefinition
                {
                    speciesId = "karstshell",
                    displayName = "Karstshell",
                    rarity = CardRarity.Epic,
                    primaryAffinity = BiomeAffinity.Streamstone,
                    requiresPrimaryBiome = true,
                    affectsAdjacentBiomes = false,
                    vipOrderChanceBonus = 0.25f,
                    starterOrderCoinBonus = 0f,
                    orderRefillCooldownMultiplier = 0.65f,
                    rareDropResourceId = "resource.rare.aqua_quartz_relic",
                    rareDropDisplayName = "Aqua-Quartz Relic",
                    rareDropChance = 0.35f,
                    effectTitle = "Currentstone Quarry",
                    effectShortDesc = "-35% Order Board refill cooldown & drops Aqua-Quartz Relic on Streamstone harvest.",
                    vfxTheme = new LegendVfxTheme
                    {
                        primaryColor = HexColor("#5CD4E8"),
                        secondaryColor = HexColor("#E6FAFF"),
                        accentColor = HexColor("#8FE0A5")
                    }
                },

                // --- 4 LEGEND HYBRIDS (Host Primary Biome + 1-Biome Adjacent Radius) ---
                new HybridPassiveDefinition
                {
                    speciesId = "sylvaegis",
                    displayName = "Sylvaegis",
                    rarity = CardRarity.Legend,
                    primaryAffinity = BiomeAffinity.Leafwood,
                    requiresPrimaryBiome = true,
                    affectsAdjacentBiomes = true,
                    blocksDisease = true,
                    hungerDecayMultiplier = 0.85f,
                    rareDropResourceId = "resource.rare.sylvan_essence",
                    rareDropDisplayName = "Sylvan Essence",
                    rareDropChance = 0.22f,
                    effectTitle = "Emerald Sanctuary Aura",
                    effectShortDesc = "1-Biome Aura: Disease immunity, -15% Hunger decay & drops Sylvan Essence.",
                    vfxTheme = new LegendVfxTheme
                    {
                        primaryColor = HexColor("#1E8E7E"),
                        secondaryColor = HexColor("#F2FFF9"),
                        accentColor = HexColor("#F9B4CE")
                    }
                },
                new HybridPassiveDefinition
                {
                    speciesId = "prismagale",
                    displayName = "Prismagale",
                    rarity = CardRarity.Legend,
                    primaryAffinity = BiomeAffinity.Windheath,
                    requiresPrimaryBiome = true,
                    affectsAdjacentBiomes = true,
                    blockedDisasters = new List<DisasterKind> { DisasterKind.RainSquall, DisasterKind.Cyclone, DisasterKind.Obstacle },
                    productionSpeedBonus = 0.15f,
                    rareDropResourceId = "resource.rare.prism_feather",
                    rareDropDisplayName = "Prism Feather",
                    rareDropChance = 0.22f,
                    effectTitle = "Prismatic Gale Ward",
                    effectShortDesc = "1-Biome Aura: Blocks Rain Squall, Cyclone & Obstacle, +15% Production speed & drops Prism Feather.",
                    vfxTheme = new LegendVfxTheme
                    {
                        primaryColor = HexColor("#45D9C8"),
                        secondaryColor = HexColor("#FFE27A"),
                        accentColor = HexColor("#B89EFF")
                    }
                },
                new HybridPassiveDefinition
                {
                    speciesId = "seraphin",
                    displayName = "Seraphin",
                    rarity = CardRarity.Legend,
                    primaryAffinity = BiomeAffinity.Lilywater,
                    requiresPrimaryBiome = true,
                    affectsAdjacentBiomes = true,
                    blockedDisasters = new List<DisasterKind> { DisasterKind.Drought, DisasterKind.BarrenLand },
                    productionSpeedBonus = 0.10f,
                    rareDropResourceId = "resource.rare.lotus_dew_pearl",
                    rareDropDisplayName = "Lotus Dew Pearl",
                    rareDropChance = 0.22f,
                    effectTitle = "Lotus Spring Blessing",
                    effectShortDesc = "1-Biome Aura: Blocks Drought & Barren Land, +10% Production speed & drops Lotus Dew Pearl.",
                    vfxTheme = new LegendVfxTheme
                    {
                        primaryColor = HexColor("#FF85B3"),
                        secondaryColor = HexColor("#FFF7F2"),
                        accentColor = HexColor("#6BF2E8")
                    }
                },
                new HybridPassiveDefinition
                {
                    speciesId = "tropiflora",
                    displayName = "Tropiflora",
                    rarity = CardRarity.Legend,
                    primaryAffinity = BiomeAffinity.Rainleaf,
                    requiresPrimaryBiome = true,
                    affectsAdjacentBiomes = true,
                    blockedDisasters = new List<DisasterKind> { DisasterKind.ForestFire },
                    doubleHarvestChance = 0.25f,
                    rareDropResourceId = "resource.rare.golden_canopy_fruit",
                    rareDropDisplayName = "Golden Canopy Fruit",
                    rareDropChance = 0.22f,
                    effectTitle = "Sunlit Canopy Sovereign",
                    effectShortDesc = "1-Biome Aura: Blocks Forest Fire, 25% Double Harvest & drops Golden Canopy Fruit.",
                    vfxTheme = new LegendVfxTheme
                    {
                        primaryColor = HexColor("#9CE848"),
                        secondaryColor = HexColor("#FFE055"),
                        accentColor = HexColor("#FF9E44")
                    }
                },

                // --- 2 SOLUMBRA LEGEND GUARDIANS (Island 5 Day/Night Symmetry — 1-Biome Adjacent Aura) ---
                new HybridPassiveDefinition
                {
                    speciesId = "seraphleo",
                    displayName = "Seraphleo",
                    rarity = CardRarity.Legend,
                    primaryAffinity = BiomeAffinity.EdenDay,
                    requiresPrimaryBiome = true,
                    affectsAdjacentBiomes = true,
                    blockedDisasters = new List<DisasterKind> { DisasterKind.SolarEclipse, DisasterKind.SolarStorm },
                    productionSpeedBonus = 0.15f,
                    effectTitle = "Solar Sovereign Ward",
                    effectShortDesc = "1-Biome Aura: Blocks Solar Eclipse & Solar Storm and grants +15% Production speed (Active Day).",
                    vfxTheme = new LegendVfxTheme
                    {
                        primaryColor = HexColor("#FFD966"),
                        secondaryColor = HexColor("#FFF8E6"),
                        accentColor = HexColor("#F794A4")
                    }
                },
                new HybridPassiveDefinition
                {
                    speciesId = "eclipsar",
                    displayName = "Eclipsar",
                    rarity = CardRarity.Legend,
                    primaryAffinity = BiomeAffinity.StarwellNight,
                    requiresPrimaryBiome = true,
                    affectsAdjacentBiomes = true,
                    blockedDisasters = new List<DisasterKind> { DisasterKind.LunarEclipse, DisasterKind.UmbralCorruption },
                    productionSpeedBonus = 0.15f,
                    effectTitle = "Umbral Eclipse Ward",
                    effectShortDesc = "1-Biome Aura: Blocks Lunar Eclipse & Umbral Corruption and grants +15% Production speed (Active Night).",
                    vfxTheme = new LegendVfxTheme
                    {
                        primaryColor = HexColor("#9B6BFF"),
                        secondaryColor = HexColor("#FFE28A"),
                        accentColor = HexColor("#4A3285")
                    }
                }
            };
        }

        private static Color HexColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
