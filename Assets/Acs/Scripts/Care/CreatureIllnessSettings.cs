using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Inspector-configurable balance settings for the 4-island Creature Illness System (Phase 5C).
    /// Translates cozy gameplay timings and Type-B medicine IDs into pure-C# rules for CreatureIllnessService.
    /// </summary>
    [Serializable]
    public sealed class CreatureIllnessSettings
    {
        // Verified CraftingCategory.Herbal output resource IDs across Islands 1-4.
        public const string HerbalFlowerPowderId = "resource.bloomfield.herbal_flower_powder";
        public const string ForestHerbalSyrupId = "resource.forest.wild_herbal_syrup";
        public const string LotusMintTeaId = "resource.herbal.lotus_mint_tea";
        public const string SylvanElixirId = "resource.herbal.sylvan_elixir";
        public const string SaffronCactusElixirId = "resource.herbal.saffron_cactus_elixir";
        public const string DesertMyrrhIncenseId = "resource.herbal.desert_myrrh_incense";
        public const string HearthBellWarmingTonicId = "resource.herbal.hearth_bell_warming_tonic";
        public const string AuroraPanaceaElixirId = "resource.herbal.aurora_panacea_elixir";
        public const string LunarMistCalmingDraughtId = "resource.herbal.lunar_mist_calming_draught";
        public const string GoldenDawnVitalityElixirId = "resource.herbal.golden_dawn_vitality_elixir";

        [Header("Master Toggle")]
        [Tooltip("Enable/disable the 4-island creature illness & contagion system.")]
        public bool enableIllnessSystem = true;

        [Header("Recovery & Post-Cure Immunity")]
        [Tooltip("Recovery duration (seconds) after administering matching standard medicine for Normal illnesses.")]
        [Min(0.5f)] public float normalRecoverySeconds = 5f;
        [Tooltip("Recovery duration (seconds) for Severe Frost Cold on Island 4 (Frostveil). F7 Aurora Panacea is always instant (0s).")]
        [Min(0.5f)] public float severeRecoverySeconds = 8f;
        [Tooltip("Grace period (seconds) after recovery during which a creature cannot fall sick or catch contagion again (3-5 min).")]
        [Min(10f)] public float postCureImmunitySeconds = 240f;
        [Tooltip("Bonus immunity (seconds) added when cured with F7 Aurora Panacea Elixir.")]
        [Min(0f)] public float panaceaBonusImmunitySeconds = 60f;
        [Tooltip("Base Care Progress bonus granted when curing an ill creature with F7 Aurora Panacea Elixir.")]
        [Range(0, 100)] public int panaceaCareBonus = 35;

        [Header("Biome Contagion (Never All At Once)")]
        [Tooltip("Seconds of active play before an uncured Normal illness spreads to 1 more eligible creature in the same biome.")]
        [Min(10f)] public float normalContagionIntervalSeconds = 90f;
        [Tooltip("Seconds of active play before uncured Heat Fever spreads to 1 more creature in the same biome.")]
        [Min(10f)] public float heatFeverContagionIntervalSeconds = 75f;
        [Tooltip("Seconds of active play before uncured Severe Cold (Island 4) spreads to 1 more creature in the same biome.")]
        [Min(10f)] public float severeFrostContagionIntervalSeconds = 45f;

        [Header("Hazard Exposure Thresholds (Active Play Seconds)")]
        [Tooltip("Seconds of active hazard exposure in a biome before 1 random eligible creature (Patient Zero) falls sick.")]
        [Min(5f)] public float baseHazardExposureThresholdSeconds = 45f;
        [Tooltip("Exposure buildup multiplier on Island 4 (Frostveil) where Frost Cold is more severe.")]
        [Min(1f)] public float island4SevereColdExposureMultiplier = 1.75f;
        [Tooltip("Exposure added per Rain card cast directly on a Starter biome once Island 4 is unlocked (so 2-3 rain casts can chill a Starter biome).")]
        [Min(0f)] public float starterRainCardExposureBurstSeconds = 18f;
        [Tooltip("How quickly biome hazard exposure decays per second once the hazard is cleared or shielded.")]
        [Min(0.1f)] public float exposureDecayPerSecond = 2.0f;

        [Header("Mild Spontaneous Risk (Quality Rank I -> V)")]
        [Tooltip("Enable mild background illness chance during active play, scaled down by Quality Rank I -> V.")]
        public bool enableSpontaneousRankRisk = true;
        [Tooltip("Interval (seconds of active play) between mild spontaneous health checks per formed biome.")]
        [Min(15f)] public float spontaneousCheckIntervalSeconds = 75f;
        [Tooltip("Base probability per check for a Rank I biome with no active illness (cozy & low).")]
        [Range(0f, 0.25f)] public float spontaneousBaseChance = 0.03f;

        [Header("Visual Feedback")]
        [Tooltip("Animation speed multiplier applied to sick creatures in the 3D scene (0.5 = sluggish/drooping).")]
        [Range(0.2f, 1f)] public float sickAnimationSpeedMultiplier = 0.5f;

        public CreatureIllnessProfile GetProfile(CreatureIllnessKind kind, CreatureIllnessSeverity severity)
        {
            double recovery = severity == CreatureIllnessSeverity.Severe
                ? Math.Max(0.5, severeRecoverySeconds)
                : Math.Max(0.5, normalRecoverySeconds);

            double contagion;
            if (kind == CreatureIllnessKind.FrostCold && severity == CreatureIllnessSeverity.Severe)
                contagion = Math.Max(10.0, severeFrostContagionIntervalSeconds);
            else if (kind == CreatureIllnessKind.EclipseSickness && severity == CreatureIllnessSeverity.Severe)
                contagion = Math.Max(10.0, heatFeverContagionIntervalSeconds);
            else if (kind == CreatureIllnessKind.HeatFever)
                contagion = Math.Max(10.0, heatFeverContagionIntervalSeconds);
            else
                contagion = Math.Max(10.0, normalContagionIntervalSeconds);

            return new CreatureIllnessProfile(
                kind,
                severity,
                recovery,
                contagion,
                Math.Max(0.0, postCureImmunitySeconds));
        }

        public float GetQualityRankSpontaneousMultiplier(CreatureQualityRank rank)
        {
            switch (rank)
            {
                case CreatureQualityRank.RankI: return 1.00f;
                case CreatureQualityRank.RankII: return 0.78f;
                case CreatureQualityRank.RankIII: return 0.58f;
                case CreatureQualityRank.RankIV: return 0.40f;
                case CreatureQualityRank.RankV: return 0.25f;
                default: return 1.00f;
            }
        }

        /// <summary>
        /// Builds Type-B medicine matching rules across all 4 islands:
        /// - GeneralDamp (Islands 1-2): Island 1-2 Herbals OR F7 Aurora Panacea Elixir
        /// - HeatFever (unlocked after Island 3): Saffron Cactus Elixir / Desert Myrrh Incense OR F7
        /// - FrostCold (unlocked after Island 4 — Normal on Starter, Severe on Frostveil): F6 Hearth-Bell Warming Tonic OR F7
        /// </summary>
        public CreatureMedicineRules BuildMedicineRules()
        {
            var list = new List<CreatureMedicineRule>
            {
                // Island 1-2 Herbals (GeneralDamp)
                new CreatureMedicineRule(
                    HerbalFlowerPowderId,
                    "Herbal Flower Powder",
                    new[] { CreatureIllnessKind.GeneralDamp }),
                new CreatureMedicineRule(
                    ForestHerbalSyrupId,
                    "Forest Herbal Syrup",
                    new[] { CreatureIllnessKind.GeneralDamp }),
                new CreatureMedicineRule(
                    LotusMintTeaId,
                    "Lotus-Mint Herbal Tea",
                    new[] { CreatureIllnessKind.GeneralDamp }),
                new CreatureMedicineRule(
                    SylvanElixirId,
                    "Sylvan Revitalizing Elixir",
                    new[] { CreatureIllnessKind.GeneralDamp }),

                // Island 3 Herbals (HeatFever — unlocked after Island 3)
                new CreatureMedicineRule(
                    SaffronCactusElixirId,
                    "Saffron Cactus Elixir",
                    new[] { CreatureIllnessKind.HeatFever }),
                new CreatureMedicineRule(
                    DesertMyrrhIncenseId,
                    "Desert Myrrh Incense",
                    new[] { CreatureIllnessKind.HeatFever }),

                // Island 4 Specific Medicine (FrostCold — unlocked after Island 4)
                new CreatureMedicineRule(
                    HearthBellWarmingTonicId,
                    "Hearth-Bell Warming Tonic",
                    new[] { CreatureIllnessKind.FrostCold }),

                // Island 5 Specific Medicines (EclipseSickness — BOTH Night S7 & Day S8 cure EclipseSickness!)
                new CreatureMedicineRule(
                    LunarMistCalmingDraughtId,
                    "Lunar Mist Calming Draught",
                    new[] { CreatureIllnessKind.EclipseSickness }),
                new CreatureMedicineRule(
                    GoldenDawnVitalityElixirId,
                    "Golden Dawn Vitality Elixir",
                    new[] { CreatureIllnessKind.EclipseSickness }),

                // Island 4 Endgame Panacea (Instant 0s cure for ALL illnesses across all 5 islands + Care bonus)
                new CreatureMedicineRule(
                    AuroraPanaceaElixirId,
                    "Aurora Panacea Elixir",
                    new[]
                    {
                        CreatureIllnessKind.GeneralDamp,
                        CreatureIllnessKind.HeatFever,
                        CreatureIllnessKind.FrostCold,
                        CreatureIllnessKind.EclipseSickness
                    },
                    isInstantCure: true,
                    careBonus: Math.Max(0, panaceaCareBonus),
                    bonusImmunitySeconds: Math.Max(0f, panaceaBonusImmunitySeconds))
            };

            return new CreatureMedicineRules(list);
        }

        public static string GetIllnessDisplayName(CreatureIllnessKind kind, CreatureIllnessSeverity severity)
        {
            switch (kind)
            {
                case CreatureIllnessKind.GeneralDamp:
                    return "Damp Chill";
                case CreatureIllnessKind.HeatFever:
                    return "Heat Fever";
                case CreatureIllnessKind.FrostCold:
                    return severity == CreatureIllnessSeverity.Severe ? "Severe Cold" : "Cold";
                case CreatureIllnessKind.EclipseSickness:
                    return "Eclipse Sickness";
                default:
                    return "Healthy";
            }
        }

        public static string GetIllnessShortBadge(CreatureIllnessKind kind, CreatureIllnessSeverity severity)
        {
            switch (kind)
            {
                case CreatureIllnessKind.GeneralDamp:
                    return "Sick";
                case CreatureIllnessKind.HeatFever:
                    return "Heat Fever";
                case CreatureIllnessKind.FrostCold:
                    return severity == CreatureIllnessSeverity.Severe ? "Severe Cold" : "Cold";
                case CreatureIllnessKind.EclipseSickness:
                    return "Eclipse";
                default:
                    return "Healthy";
            }
        }

        public static string GetRequiredMedicineHint(CreatureIllnessKind kind)
        {
            switch (kind)
            {
                case CreatureIllnessKind.GeneralDamp:
                    return "Cure with Herbal Powder, Forest Syrup, Lotus-Mint Tea, Sylvan Elixir, or Aurora Panacea.";
                case CreatureIllnessKind.HeatFever:
                    return "Cure with Saffron Cactus Elixir, Desert Myrrh Incense, or Aurora Panacea.";
                case CreatureIllnessKind.FrostCold:
                    return "Cure with Hearth-Bell Warming Tonic (F6) or Aurora Panacea Elixir (F7).";
                case CreatureIllnessKind.EclipseSickness:
                    return "Cure with Lunar Mist Calming Draught (S7), Golden Dawn Vitality Elixir (S8), or Aurora Panacea (F7).";
                default:
                    return string.Empty;
            }
        }
    }
}
