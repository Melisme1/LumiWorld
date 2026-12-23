namespace LumiWorld.Acs
{
    public enum BiomeAffinity
    {
        None = 0,
        Leafwood = 1,
        Bloomfield = 2,
        Windheath = 3,
        Reedmarsh = 4,
        Lilywater = 5,
        Streamstone = 6,
        Rainleaf = 7,
        Sundunes = 8,
        Savannah = 9,
        Oasis = 10,
        Ember = 11,
        Crystalglade = 12,
        Frostspire = 13,
        Driftfloe = 14,
        Aurorafield = 15,
        EdenDay = 16,
        EdenNight = 17,
        MothhavenDay = 18,
        MothhavenNight = 19,
        StarwellDay = 20,
        StarwellNight = 21
    }

    public enum HabitatIsland { None = 0, Starter = 1, Wet = 2, Arid = 3, Frost = 4, Solumbra = 5 }
    public enum AffinityRole { None = 0, Primary = 1, Secondary = 2 }
    public enum SpeciesIntegrationStatus { Active = 0, PendingData = 1, PendingModel = 2 }
    public enum ResourceTier { Tier1 = 1, Tier2 = 2 }

    public static class HabitatDataRules
    {
        public const float SolumbraActiveProductivityMultiplier = 1.3f;

        public static HabitatIsland GetIsland(BiomeAffinity affinity)
        {
            switch (affinity)
            {
                case BiomeAffinity.Leafwood:
                case BiomeAffinity.Bloomfield:
                case BiomeAffinity.Windheath:
                    return HabitatIsland.Starter;
                case BiomeAffinity.Reedmarsh:
                case BiomeAffinity.Lilywater:
                case BiomeAffinity.Streamstone:
                case BiomeAffinity.Rainleaf:
                    return HabitatIsland.Wet;
                case BiomeAffinity.Sundunes:
                case BiomeAffinity.Savannah:
                case BiomeAffinity.Oasis:
                case BiomeAffinity.Ember:
                    return HabitatIsland.Arid;
                case BiomeAffinity.Crystalglade:
                case BiomeAffinity.Frostspire:
                case BiomeAffinity.Driftfloe:
                case BiomeAffinity.Aurorafield:
                    return HabitatIsland.Frost;
                case BiomeAffinity.EdenDay:
                case BiomeAffinity.EdenNight:
                case BiomeAffinity.MothhavenDay:
                case BiomeAffinity.MothhavenNight:
                case BiomeAffinity.StarwellDay:
                case BiomeAffinity.StarwellNight:
                    return HabitatIsland.Solumbra;
                default:
                    return HabitatIsland.None;
            }
        }

        public static bool UsesTriangleFormation(HabitatIsland island) =>
            island == HabitatIsland.Wet || island == HabitatIsland.Solumbra;

        public static bool IsSolumbraDayAffinity(BiomeAffinity affinity) =>
            affinity == BiomeAffinity.EdenDay ||
            affinity == BiomeAffinity.MothhavenDay ||
            affinity == BiomeAffinity.StarwellDay;

        public static bool IsSolumbraNightAffinity(BiomeAffinity affinity) =>
            affinity == BiomeAffinity.EdenNight ||
            affinity == BiomeAffinity.MothhavenNight ||
            affinity == BiomeAffinity.StarwellNight;

        /// <summary>
        /// Islands 1-4 remain active regardless of global Day/Night phase.
        /// Island 5 (Solumbra) Day biomes are active during Day; Night biomes are active during Night.
        /// </summary>
        public static bool IsBiomeActiveForPhase(BiomeAffinity affinity, bool isNight)
        {
            if (IsSolumbraDayAffinity(affinity)) return !isNight;
            if (IsSolumbraNightAffinity(affinity)) return isNight;
            return true;
        }

        public static float GetPhaseProductivityMultiplier(BiomeAffinity affinity, bool isNight)
        {
            if (GetIsland(affinity) != HabitatIsland.Solumbra) return 1f;
            return IsBiomeActiveForPhase(affinity, isNight) ? SolumbraActiveProductivityMultiplier : 0f;
        }
    }
}
