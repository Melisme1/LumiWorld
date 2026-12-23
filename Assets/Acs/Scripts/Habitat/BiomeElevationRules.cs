namespace LumiWorld.Acs
{
    /// <summary>
    /// Shared, pure-C# hex elevation validation rules for biomes that require specific terrain tiers
    /// (0 = Low, 1 = Med, 2 = High). Keeps elevation validation reusable across islands without tying
    /// it to Wet Island's manual triangle formation flow.
    /// </summary>
    public static class BiomeElevationRules
    {
        public const int LowElevation = 0;
        public const int MedElevation = 1;
        public const int HighElevation = 2;

        public static bool HasElevationRule(BiomeAffinity affinity)
        {
            switch (affinity)
            {
                case BiomeAffinity.Lilywater:
                case BiomeAffinity.Reedmarsh:
                case BiomeAffinity.Rainleaf:
                case BiomeAffinity.Streamstone:
                case BiomeAffinity.Driftfloe:
                case BiomeAffinity.Crystalglade:
                case BiomeAffinity.Frostspire:
                case BiomeAffinity.EdenDay:
                case BiomeAffinity.EdenNight:
                case BiomeAffinity.MothhavenDay:
                case BiomeAffinity.MothhavenNight:
                case BiomeAffinity.StarwellDay:
                case BiomeAffinity.StarwellNight:
                    return true;
                // Aurorafield (Frostveil Secret Biome) and Starter/Arid biomes allow any valid elevation.
                default:
                    return false;
            }
        }

        public static bool AllowsElevation(BiomeAffinity affinity, int elevation)
        {
            switch (affinity)
            {
                // Wet Island (Island 2)
                case BiomeAffinity.Lilywater:
                case BiomeAffinity.Reedmarsh:
                    return elevation == LowElevation;
                case BiomeAffinity.Rainleaf:
                    return elevation == MedElevation || elevation == HighElevation;
                case BiomeAffinity.Streamstone:
                    return elevation == HighElevation;

                // Frostveil (Island 4): Low = Driftfloe, Med = Crystalglade, High = Frostspire, Any = Aurorafield
                case BiomeAffinity.Driftfloe:
                    return elevation == LowElevation;
                case BiomeAffinity.Crystalglade:
                    return elevation == MedElevation;
                case BiomeAffinity.Frostspire:
                    return elevation == HighElevation;
                case BiomeAffinity.Aurorafield:
                    return elevation >= LowElevation && elevation <= HighElevation;

                // Solumbra (Island 5): Low = Starwell, Med = Mothhaven, High = Eden (both Day & Night variants)
                case BiomeAffinity.StarwellDay:
                case BiomeAffinity.StarwellNight:
                    return elevation == LowElevation;
                case BiomeAffinity.MothhavenDay:
                case BiomeAffinity.MothhavenNight:
                    return elevation == MedElevation;
                case BiomeAffinity.EdenDay:
                case BiomeAffinity.EdenNight:
                    return elevation == HighElevation;

                default:
                    return true;
            }
        }

        public static string DescribeRequirement(BiomeAffinity affinity)
        {
            switch (affinity)
            {
                case BiomeAffinity.Driftfloe:
                    return "Driftfloe can only be placed on Low elevation tiles.";
                case BiomeAffinity.Crystalglade:
                    return "Crystalglade can only be placed on Medium elevation tiles.";
                case BiomeAffinity.Frostspire:
                    return "Frostspire can only be placed on High elevation tiles.";
                case BiomeAffinity.StarwellDay:
                case BiomeAffinity.StarwellNight:
                    return "Starwell can only be placed on Low elevation tiles.";
                case BiomeAffinity.MothhavenDay:
                case BiomeAffinity.MothhavenNight:
                    return "Mothhaven can only be placed on Medium elevation tiles.";
                case BiomeAffinity.EdenDay:
                case BiomeAffinity.EdenNight:
                    return "Eden can only be placed on High elevation tiles.";
                default:
                    return "This Nature needs a different elevation.";
            }
        }
    }
}
