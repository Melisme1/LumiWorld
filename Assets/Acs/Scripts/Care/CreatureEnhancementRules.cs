using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    public readonly struct HerbalTreatOption
    {
        public readonly string ResourceId;
        public readonly string DisplayName;
        public readonly int BaseCareGain;
        public readonly int EffectiveCareGain;

        public HerbalTreatOption(string resourceId, string displayName, int baseCareGain, int effectiveCareGain)
        {
            ResourceId = resourceId;
            DisplayName = displayName;
            BaseCareGain = baseCareGain;
            EffectiveCareGain = effectiveCareGain;
        }
    }

    public readonly struct FodderCardInput
    {
        public readonly string CardKey;
        public readonly string SpeciesId;
        public readonly CardRarity CardRarity;

        public FodderCardInput(string cardKey, string speciesId, CardRarity cardRarity)
        {
            CardKey = cardKey ?? string.Empty;
            SpeciesId = speciesId ?? string.Empty;
            CardRarity = cardRarity;
        }
    }

    public readonly struct EnhancementEvaluation
    {
        public readonly CreatureQualityRank CurrentRank;
        public readonly CreatureQualityRank TargetRank;
        public readonly HybridTier TargetRarityTier;
        public readonly bool CanAttempt;
        public readonly string BlockReason;
        public readonly float SuccessChancePct;
        public readonly float FodderChancePct;
        public readonly float CareBonusPct;
        public readonly int CoinsCost;
        public readonly IReadOnlyList<ResourceStack> Materials;
        public readonly IReadOnlyList<float> PerFodderChancePct;

        public EnhancementEvaluation(
            CreatureQualityRank currentRank,
            CreatureQualityRank targetRank,
            HybridTier targetRarityTier,
            bool canAttempt,
            string blockReason,
            float successChancePct,
            int coinsCost,
            IReadOnlyList<ResourceStack> materials,
            IReadOnlyList<float> perFodderChancePct,
            float fodderChancePct = 0f,
            float careBonusPct = 0f)
        {
            CurrentRank = currentRank;
            TargetRank = targetRank;
            TargetRarityTier = targetRarityTier;
            CanAttempt = canAttempt;
            BlockReason = blockReason ?? string.Empty;
            SuccessChancePct = successChancePct;
            FodderChancePct = fodderChancePct;
            CareBonusPct = careBonusPct;
            CoinsCost = coinsCost;
            Materials = materials ?? Array.Empty<ResourceStack>();
            PerFodderChancePct = perFodderChancePct ?? Array.Empty<float>();
        }
    }

    /// <summary>
    /// Pure rules for Care gain (via Favorite/Crafted feeding and Herbal Treats) and
    /// 5-Rank Card Enhancement (fodder probabilities, Coins + Crafted Material costs, Rank difficulty).
    /// No dependency on MonoBehaviour, UI, wallet/inventory singletons, or save storage.
    /// </summary>
    public static class CreatureEnhancementRules
    {
        public const int MaxFodderSlots = 5;
        public const int CareRequiredForEnhancement = 100;
        public const float MaxCareBonusPct = 20f;

        /// <summary>
        /// Converts current Care (0..100) into an additive Enhancement Success Bonus (0..+20%).
        /// Players can attempt enhancement at any Care level, while raising Care via Favorite/Crafted food
        /// or Herbal Treats grants up to +20% bonus success rate.
        /// </summary>
        public static float GetCareBonusPct(int currentCare)
        {
            int clamped = Mathf.Clamp(currentCare, 0, CareRequiredForEnhancement);
            if (clamped <= 0) return 0f;
            return Mathf.Round((clamped / (float)CareRequiredForEnhancement) * MaxCareBonusPct * 100f) / 100f;
        }

        public const string HerbalFlowerPowderId = "resource.bloomfield.herbal_flower_powder";
        public const string WildHerbalSyrupId = "resource.forest.wild_herbal_syrup";

        private const string FoodCrispyLeaves = "resource.leafwood.tender_leaves_crispy";
        private const string FoodDaisyPollenBites = "resource.bloomfield.daisy_pollen_bites";
        private const string FoodToastedLichenCrisps = "resource.windheath.toasted_lichen_crisps";
        private const string FoodRoastedAcorns = "resource.leafwood.roasted_acorns";
        private const string FoodDriedRaspberries = "resource.leafwood.dried_raspberries";
        private const string FoodDriedBlueberries = "resource.windheath.dried_mountain_blueberries";
        private const string FoodDriedFruitMix = "resource.food.dried_wild_berries_mix";
        private const string FoodHoneyAcorns = "resource.leafwood.honey_glazed_acorns";
        private const string FoodBerryNutCake = "resource.food.wild_berry_nut_cake";

        private const string MatNectarEssence = "resource.bloomfield.nectar_essence";
        private const string MatBarkPaper = "resource.leafwood.bark_paper";
        private const string MatPressedFlowerPaper = "resource.craft.pressed_flower_paper";
        private const string MatScentedPaper = "resource.craft.scented_paper";

        private static readonly Dictionary<string, int> CraftedFoodBaseCare =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { FoodCrispyLeaves, 12 },
                { FoodDaisyPollenBites, 12 },
                { FoodToastedLichenCrisps, 12 },
                { FoodRoastedAcorns, 12 },
                { FoodDriedRaspberries, 12 },
                { FoodDriedBlueberries, 12 },
                { FoodDriedFruitMix, 18 },
                { FoodHoneyAcorns, 18 },
                { FoodBerryNutCake, 25 },
            };

        private static readonly (string resourceId, string displayName, int baseCare)[] HerbalCatalog =
        {
            (HerbalFlowerPowderId, "Herbal Flower Powder", 30),
            (WildHerbalSyrupId, "Forest Herbal Syrup", 60),
        };

        public static HybridTier ResolveRarityTier(string speciesId, CardRarity fallbackCardRarity = CardRarity.Common)
        {
            HybridTier hybridTier = HybridCreatureTraitService.GetTier(speciesId);
            if (hybridTier != HybridTier.None)
                return hybridTier;

            // Hybrids not registered in HybridCreatureTraitService (e.g. Sylvaegis, Karstshell,
            // Tropiflora) still carry a rarity in the hybrid passive catalog.
            if (HybridPassiveCatalog.LoadOrDefault().TryFind(speciesId, out var passiveDef) && passiveDef != null)
                fallbackCardRarity = passiveDef.rarity;

            return fallbackCardRarity switch
            {
                CardRarity.Legend => HybridTier.Legendary,
                CardRarity.Epic => HybridTier.Epic,
                _ => HybridTier.None,
            };
        }

        public static float GetCareGainMultiplier(string speciesId, CardRarity fallbackCardRarity = CardRarity.Common)
        {
            return ResolveRarityTier(speciesId, fallbackCardRarity) switch
            {
                HybridTier.Good => 0.85f,
                HybridTier.Epic => 0.70f,
                HybridTier.Legendary => 0.55f,
                _ => 1.00f,
            };
        }

        public static string GetRarityLabel(HybridTier tier)
        {
            return tier switch
            {
                HybridTier.Good => "Good",
                HybridTier.Epic => "Epic",
                HybridTier.Legendary => "Legendary",
                _ => "Common",
            };
        }

        public static string GetRankRoman(CreatureQualityRank rank)
        {
            return rank switch
            {
                CreatureQualityRank.RankI => "I",
                CreatureQualityRank.RankII => "II",
                CreatureQualityRank.RankIII => "III",
                CreatureQualityRank.RankIV => "IV",
                CreatureQualityRank.RankV => "V",
                _ => "I",
            };
        }

        /// <summary>
        /// Computes Care gained from feeding a food item to a creature.
        /// Normal raw food and Disliked food give 0 Care.
        /// Favorite raw food (+8 base) and Crafted T1/T2/T3 foods (+12/+18/+25 base, x1.5 if also Favorite)
        /// scale down gently for rarer/hybrid creatures.
        /// </summary>
        public static int GetCareGainFromFood(
            string speciesId,
            string foodId,
            CreatureFoodPreference preference,
            int unitsFed = 1,
            CardRarity fallbackCardRarity = CardRarity.Common)
        {
            if (unitsFed <= 0 || string.IsNullOrWhiteSpace(foodId))
                return 0;

            if (preference == CreatureFoodPreference.Disliked)
                return 0;

            bool isCrafted = CraftedFoodBaseCare.TryGetValue(foodId.Trim(), out int craftedBase);
            bool isFavorite = preference == CreatureFoodPreference.Favorite;

            if (!isCrafted && !isFavorite)
                return 0;

            float basePerUnit;
            if (isCrafted)
                basePerUnit = isFavorite ? craftedBase * 1.5f : craftedBase;
            else
                basePerUnit = 8f;

            float mult = GetCareGainMultiplier(speciesId, fallbackCardRarity);
            int perUnit = Mathf.Max(1, Mathf.RoundToInt(basePerUnit * mult));
            return perUnit * unitsFed;
        }

        public static IReadOnlyList<HerbalTreatOption> GetHerbalTreatOptions(
            string speciesId,
            CardRarity fallbackCardRarity = CardRarity.Common)
        {
            float mult = GetCareGainMultiplier(speciesId, fallbackCardRarity);
            var list = new List<HerbalTreatOption>(HerbalCatalog.Length);
            for (int i = 0; i < HerbalCatalog.Length; i++)
            {
                var entry = HerbalCatalog[i];
                int effective = Mathf.Max(1, Mathf.RoundToInt(entry.baseCare * mult));
                list.Add(new HerbalTreatOption(entry.resourceId, entry.displayName, entry.baseCare, effective));
            }
            return list;
        }

        public static bool TryGetHerbalCareGain(
            string resourceId,
            string speciesId,
            out int careGain,
            out string displayName,
            CardRarity fallbackCardRarity = CardRarity.Common)
        {
            if (!string.IsNullOrWhiteSpace(resourceId))
            {
                string trimmed = resourceId.Trim();
                float mult = GetCareGainMultiplier(speciesId, fallbackCardRarity);
                for (int i = 0; i < HerbalCatalog.Length; i++)
                {
                    if (string.Equals(HerbalCatalog[i].resourceId, trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        careGain = Mathf.Max(1, Mathf.RoundToInt(HerbalCatalog[i].baseCare * mult));
                        displayName = HerbalCatalog[i].displayName;
                        return true;
                    }
                }
            }

            careGain = 0;
            displayName = string.Empty;
            return false;
        }

        public static float GetRankChanceMultiplier(CreatureQualityRank targetRank)
        {
            return targetRank switch
            {
                CreatureQualityRank.RankII => 1.00f,
                CreatureQualityRank.RankIII => 0.75f,
                CreatureQualityRank.RankIV => 0.55f,
                CreatureQualityRank.RankV => 0.40f,
                _ => 0f,
            };
        }

        public static string DescribeFodderRelation(
            string targetSpeciesId,
            string fodderSpeciesId,
            CardRarity fodderRarity = CardRarity.Common)
        {
            string normTarget = HybridCreatureTraitService.NormalizeSpeciesKey(targetSpeciesId);
            string normFodder = HybridCreatureTraitService.NormalizeSpeciesKey(fodderSpeciesId);
            if (!string.IsNullOrEmpty(normTarget) && string.Equals(normTarget, normFodder, StringComparison.Ordinal))
                return "Same Species";

            if (!string.IsNullOrEmpty(normTarget) && !string.IsNullOrEmpty(normFodder) &&
                (HybridCreatureTraitService.CanSatisfySpecies(targetSpeciesId, fodderSpeciesId) ||
                 HybridCreatureTraitService.CanSatisfySpecies(fodderSpeciesId, targetSpeciesId)))
            {
                return "Parent / Lineage";
            }

            HybridTier fodderTier = ResolveRarityTier(fodderSpeciesId, fodderRarity);
            return fodderTier switch
            {
                HybridTier.Legendary => "Other Legendary",
                HybridTier.Epic => "Other Epic",
                HybridTier.Good => "Other Good",
                _ => "Other Common",
            };
        }

        public static float GetFodderContributionPct(
            string targetSpeciesId,
            CreatureQualityRank targetRank,
            string fodderSpeciesId,
            CardRarity fodderRarity = CardRarity.Common)
        {
            float rankMult = GetRankChanceMultiplier(targetRank);
            if (rankMult <= 0f)
                return 0f;

            string normTarget = HybridCreatureTraitService.NormalizeSpeciesKey(targetSpeciesId);
            string normFodder = HybridCreatureTraitService.NormalizeSpeciesKey(fodderSpeciesId);

            bool isExactSame = !string.IsNullOrEmpty(normTarget) &&
                               string.Equals(normTarget, normFodder, StringComparison.Ordinal);

            bool isLineage = !isExactSame &&
                             !string.IsNullOrEmpty(normTarget) &&
                             !string.IsNullOrEmpty(normFodder) &&
                             (HybridCreatureTraitService.CanSatisfySpecies(targetSpeciesId, fodderSpeciesId) ||
                              HybridCreatureTraitService.CanSatisfySpecies(fodderSpeciesId, targetSpeciesId));

            float basePct;
            if (isExactSame)
            {
                basePct = 50f;
            }
            else if (isLineage)
            {
                basePct = 38f;
            }
            else
            {
                basePct = ResolveRarityTier(fodderSpeciesId, fodderRarity) switch
                {
                    HybridTier.Legendary => 32f,
                    HybridTier.Epic => 25f,
                    HybridTier.Good => 20f,
                    _ => 15f,
                };
            }

            return Mathf.Round(basePct * rankMult * 100f) / 100f;
        }

        public static (CreatureQualityRank targetRank, int coinsCost, List<ResourceStack> materials) GetEnhancementCost(
            string speciesId,
            CreatureQualityRank currentRank,
            CardRarity fallbackCardRarity = CardRarity.Common)
        {
            if (currentRank >= CreatureQualityRank.RankV)
                return (CreatureQualityRank.RankV, 0, new List<ResourceStack>());

            var targetRank = (CreatureQualityRank)((int)currentRank + 1);
            HybridTier tier = ResolveRarityTier(speciesId, fallbackCardRarity);

            int baseCoins = targetRank switch
            {
                CreatureQualityRank.RankII => 25,
                CreatureQualityRank.RankIII => 60,
                CreatureQualityRank.RankIV => 120,
                CreatureQualityRank.RankV => 250,
                _ => 25,
            };

            float tierCoinMult = tier switch
            {
                HybridTier.Good => 1.5f,
                HybridTier.Epic => 2.2f,
                HybridTier.Legendary => 3.2f,
                _ => 1.0f,
            };

            int coinsCost = Mathf.Max(5, Mathf.RoundToInt((baseCoins * tierCoinMult) / 5f) * 5);
            int tierBonus = (int)tier; // 0, 1, 2, 3

            var materials = new List<ResourceStack>();
            switch (targetRank)
            {
                case CreatureQualityRank.RankII:
                    materials.Add(new ResourceStack { resourceId = MatNectarEssence, amount = tier >= HybridTier.Legendary ? 3 : (tier >= HybridTier.Epic ? 2 : 1) });
                    if (tier >= HybridTier.Good)
                        materials.Add(new ResourceStack { resourceId = MatBarkPaper, amount = tier >= HybridTier.Legendary ? 2 : 1 });
                    break;
                case CreatureQualityRank.RankIII:
                    materials.Add(new ResourceStack { resourceId = HerbalFlowerPowderId, amount = 1 + (tierBonus >= 3 ? 2 : (tierBonus >= 1 ? 1 : 0)) });
                    materials.Add(new ResourceStack { resourceId = MatPressedFlowerPaper, amount = 1 + (tierBonus >= 3 ? 2 : (tierBonus >= 2 ? 1 : 0)) });
                    break;
                case CreatureQualityRank.RankIV:
                    materials.Add(new ResourceStack { resourceId = WildHerbalSyrupId, amount = 1 + (tierBonus >= 3 ? 2 : (tierBonus >= 1 ? 1 : 0)) });
                    materials.Add(new ResourceStack { resourceId = MatScentedPaper, amount = 1 + (tierBonus >= 3 ? 2 : (tierBonus >= 2 ? 1 : 0)) });
                    break;
                case CreatureQualityRank.RankV:
                    materials.Add(new ResourceStack { resourceId = WildHerbalSyrupId, amount = tier >= HybridTier.Legendary ? 4 : (tier >= HybridTier.Epic ? 3 : 2) });
                    materials.Add(new ResourceStack { resourceId = MatScentedPaper, amount = tier >= HybridTier.Legendary ? 4 : (tier >= HybridTier.Epic ? 3 : 2) });
                    materials.Add(new ResourceStack { resourceId = FoodBerryNutCake, amount = tier >= HybridTier.Legendary ? 3 : (tier >= HybridTier.Epic ? 2 : 1) });
                    break;
            }

            return (targetRank, coinsCost, materials);
        }

        public static EnhancementEvaluation EvaluateEnhancement(
            string targetSpeciesId,
            CreatureQualityRank currentRank,
            int currentCare,
            IReadOnlyList<FodderCardInput> fodders,
            CardRarity fallbackTargetRarity = CardRarity.Common)
        {
            HybridTier targetTier = ResolveRarityTier(targetSpeciesId, fallbackTargetRarity);
            if (currentRank >= CreatureQualityRank.RankV)
            {
                return new EnhancementEvaluation(
                    currentRank,
                    CreatureQualityRank.RankV,
                    targetTier,
                    false,
                    "Creature has reached Maximum Rank (Rank V).",
                    0f,
                    0,
                    Array.Empty<ResourceStack>(),
                    Array.Empty<float>());
            }

            var (targetRank, coinsCost, materials) = GetEnhancementCost(targetSpeciesId, currentRank, fallbackTargetRarity);

            var perFodder = new List<float>();
            float totalFodderChance = 0f;
            if (fodders != null)
            {
                int count = Mathf.Min(fodders.Count, MaxFodderSlots);
                for (int i = 0; i < count; i++)
                {
                    float pct = GetFodderContributionPct(targetSpeciesId, targetRank, fodders[i].SpeciesId, fodders[i].CardRarity);
                    perFodder.Add(pct);
                    totalFodderChance += pct;
                }
            }

            float cappedFodderChance = Mathf.Clamp(Mathf.Round(totalFodderChance * 100f) / 100f, 0f, 100f);
            float careBonusPct = GetCareBonusPct(currentCare);
            float totalChance = Mathf.Clamp(Mathf.Round((cappedFodderChance + careBonusPct) * 100f) / 100f, 0f, 100f);

            string blockReason = string.Empty;
            bool canAttempt = true;
            if (fodders == null || fodders.Count == 0)
            {
                canAttempt = false;
                blockReason = "Select at least 1 fodder creature card from your Hand.";
            }
            else if (fodders.Count > MaxFodderSlots)
            {
                canAttempt = false;
                blockReason = $"Maximum {MaxFodderSlots} fodder cards allowed.";
            }
            else if (totalChance <= 0f)
            {
                canAttempt = false;
                blockReason = "Success chance must be greater than 0%.";
            }

            return new EnhancementEvaluation(
                currentRank,
                targetRank,
                targetTier,
                canAttempt,
                blockReason,
                totalChance,
                coinsCost,
                materials,
                perFodder,
                cappedFodderChance,
                careBonusPct);
        }
    }
}
