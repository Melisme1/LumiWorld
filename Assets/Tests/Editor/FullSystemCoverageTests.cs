using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LumiWorld.Acs;
using LumiWorld.Acs.Islands;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Tests.Editor
{
    /// <summary>
    /// Full-system EditMode tests added for Round 3 baseline coverage (Islands 1-5,
    /// Solumbra triangle & Day/Night rules, CardShop escalating pricing, BreedingRecipe odds,
    /// and Illness settings integrity).
    /// </summary>
    public class FullSystemCoverageTests
    {
        [Test]
        public void AllFiveIslands_CatalogChain_AndUnlockCosts_AreConsistent()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<IslandCatalog>("Assets/Acs/Data/Islands/IslandCatalog.asset");
            Assert.That(catalog, Is.Not.Null, "IslandCatalog.asset must exist");

            var expected = new[]
            {
                ("starter", "starter", 200, true),
                ("wet", "starter", 200, true),
                ("desert", "wet", 300, false),
                ("frost", "desert", 400, false),
                ("solumbra", "frost", 500, false)
            };

            foreach (var (id, prereq, cost, allowsRain) in expected)
            {
                var island = catalog.Find(id);
                Assert.That(island, Is.Not.Null, $"Island '{id}' missing from IslandCatalog");
                Assert.That(island.prerequisiteIsland, Is.EqualTo(prereq), $"{id} prerequisite");
                Assert.That(island.unlockCoins, Is.EqualTo(cost), $"{id} unlockCoins");
                Assert.That(island.allowsRain, Is.EqualTo(allowsRain), $"{id} allowsRain");
                if (id != "starter")
                {
                    Assert.That(island.startingNature, Is.Not.Empty, $"{id} startingNature");
                    Assert.That(island.startingTools, Is.Not.Empty, $"{id} startingTools");
                }
            }
        }

        [Test]
        public void Frostveil_And_Solumbra_Assets_And_SolumbraTriangleRules_Pass()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<IslandCatalog>("Assets/Acs/Data/Islands/IslandCatalog.asset");
            var frost = catalog.Find("frost");
            var solumbra = catalog.Find("solumbra");

            Assert.That(frost.habitatIsland, Is.EqualTo(HabitatIsland.Frost));
            Assert.That(frost.startingNature, Has.Length.EqualTo(3));
            Assert.That(frost.reclamationObstacles, Has.Length.EqualTo(2));
            Assert.That(HabitatDataRules.UsesTriangleFormation(HabitatIsland.Frost), Is.False);

            Assert.That(solumbra.habitatIsland, Is.EqualTo(HabitatIsland.Solumbra));
            Assert.That(solumbra.startingNature, Has.Length.EqualTo(3));
            Assert.That(HabitatDataRules.UsesTriangleFormation(HabitatIsland.Solumbra), Is.True);

            // Day/Night productivity multipliers on Solumbra (1.3x active, 0x inactive)
            Assert.That(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.EdenDay, isNight: false), Is.EqualTo(1.3f).Within(1e-4f));
            Assert.That(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.EdenDay, isNight: true), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.StarwellNight, isNight: true), Is.EqualTo(1.3f).Within(1e-4f));
            Assert.That(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.StarwellNight, isNight: false), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(HabitatDataRules.GetPhaseProductivityMultiplier(BiomeAffinity.Leafwood, isNight: true), Is.EqualTo(1f).Within(1e-4f));

            // Equal-height 3-hex triangle passes at valid tier (Eden = High/2, Mothhaven = Med/1, Starwell = Low/0); wrong or mixed elevation fails
            var triEqual = new List<HabitatHexMember>
            {
                Member("s1", 0, 0, BiomeAffinity.EdenDay, HabitatIsland.Solumbra, BiomeElevationRules.HighElevation),
                Member("s2", 1, 0, BiomeAffinity.EdenDay, HabitatIsland.Solumbra, BiomeElevationRules.HighElevation),
                Member("s3", 0, 1, BiomeAffinity.EdenDay, HabitatIsland.Solumbra, BiomeElevationRules.HighElevation)
            };
            Assert.That(WetBiomeFormation.IsValidFootprint(triEqual), Is.True, "Equal-height High (2) 3-hex EdenDay triangle valid");
            Assert.That(BiomeElevationRules.AllowsElevation(BiomeAffinity.MothhavenDay, BiomeElevationRules.MedElevation), Is.True);
            Assert.That(BiomeElevationRules.AllowsElevation(BiomeAffinity.StarwellDay, BiomeElevationRules.LowElevation), Is.True);
            Assert.That(BiomeElevationRules.AllowsElevation(BiomeAffinity.EdenDay, BiomeElevationRules.MedElevation), Is.False, "EdenDay rejects Med elevation");
            Assert.That(HabitatState.CalculateCreatureCapacity(3), Is.EqualTo(2));
            Assert.That(HabitatState.CalculateCreatureCapacity(6), Is.EqualTo(4));
            Assert.That(HabitatState.CalculateCreatureCapacity(10), Is.EqualTo(6));

            var triMixedHeight = new List<HabitatHexMember>
            {
                Member("m1", 0, 0, BiomeAffinity.EdenDay, HabitatIsland.Solumbra, BiomeElevationRules.HighElevation),
                Member("m2", 1, 0, BiomeAffinity.EdenDay, HabitatIsland.Solumbra, BiomeElevationRules.HighElevation),
                Member("m3", 0, 1, BiomeAffinity.EdenDay, HabitatIsland.Solumbra, BiomeElevationRules.MedElevation)
            };
            Assert.That(WetBiomeFormation.IsValidFootprint(triMixedHeight), Is.False, "Mixed-height Solumbra triangle rejected");
        }

        [Test]
        public void CardShop_EscalatingCoinAndGemPricing_MatchesCaps()
        {
            var scale = typeof(CardShop).GetMethod("ScaleEscalatingPrice", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(scale, Is.Not.Null, "CardShop.ScaleEscalatingPrice must exist");

            int Scale(int basePrice, int index, float step, float cap) =>
                (int)scale.Invoke(null, new object[] { basePrice, index, step, cap });

            // Coins: +15%/purchase, capped at 2.0x
            Assert.That(Scale(100, 0, CardShop.CoinEscalatingStepRate, CardShop.MaxCoinPriceMultiplier), Is.EqualTo(100));
            Assert.That(Scale(100, 1, CardShop.CoinEscalatingStepRate, CardShop.MaxCoinPriceMultiplier), Is.EqualTo(115));
            Assert.That(Scale(100, 10, CardShop.CoinEscalatingStepRate, CardShop.MaxCoinPriceMultiplier), Is.EqualTo(200));

            // Gems: +25%/purchase, capped at 2.5x
            Assert.That(Scale(100, 0, CardShop.GemEscalatingStepRate, CardShop.MaxGemPriceMultiplier), Is.EqualTo(100));
            Assert.That(Scale(100, 2, CardShop.GemEscalatingStepRate, CardShop.MaxGemPriceMultiplier), Is.EqualTo(150));
            Assert.That(Scale(100, 20, CardShop.GemEscalatingStepRate, CardShop.MaxGemPriceMultiplier), Is.EqualTo(250));
        }

        [Test]
        public void BreedingRecipe_EffectiveRates_RespectCatalysts_AndSumToOne()
        {
            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>();
            var common = ScriptableObject.CreateInstance<CardData>();
            var epic = ScriptableObject.CreateInstance<CardData>();
            var legend = ScriptableObject.CreateInstance<CardData>();
            try
            {
                recipe.offspring = common;
                recipe.epicOffspring = epic;
                recipe.legendOffspring = legend;
                recipe.goodRate = 0.96f;
                recipe.epicRate = 0.02f;
                recipe.legendRate = 0.02f;

                recipe.GetEffectiveRates(BreedingCatalystType.None, out float g0, out float e0, out float l0);
                Assert.That(g0, Is.EqualTo(0.96f).Within(1e-4f));
                Assert.That(e0, Is.EqualTo(0.02f).Within(1e-4f));
                Assert.That(l0, Is.EqualTo(0.02f).Within(1e-4f));
                Assert.That(g0 + e0 + l0, Is.EqualTo(1f).Within(1e-4f));

                // Silver: 3x Epic only
                recipe.GetEffectiveRates(BreedingCatalystType.Silver, out float g1, out float e1, out float l1);
                Assert.That(e1, Is.EqualTo(0.06f).Within(1e-4f));
                Assert.That(l1, Is.EqualTo(0.02f).Within(1e-4f));
                Assert.That(g1 + e1 + l1, Is.EqualTo(1f).Within(1e-4f));

                // Gold: 3x Epic and 3x Legend
                recipe.GetEffectiveRates(BreedingCatalystType.Gold, out float g2, out float e2, out float l2);
                Assert.That(e2, Is.EqualTo(0.06f).Within(1e-4f));
                Assert.That(l2, Is.EqualTo(0.06f).Within(1e-4f));
                Assert.That(g2 + e2 + l2, Is.EqualTo(1f).Within(1e-4f));
            }
            finally
            {
                Object.DestroyImmediate(legend);
                Object.DestroyImmediate(epic);
                Object.DestroyImmediate(common);
                Object.DestroyImmediate(recipe);
            }
        }

        [Test]
        public void CreatureIllnessSettings_AllFourIllnesses_HaveMatchingMedicineRules()
        {
            var settings = new CreatureIllnessSettings();
            var rules = settings.BuildMedicineRules();
            foreach (var kind in new[]
            {
                CreatureIllnessKind.GeneralDamp,
                CreatureIllnessKind.HeatFever,
                CreatureIllnessKind.FrostCold,
                CreatureIllnessKind.EclipseSickness
            })
            {
                var matches = rules.GetMatchingMedicines(kind);
                Assert.That(matches.Count, Is.GreaterThanOrEqualTo(2), $"{kind} must have dedicated cure + Aurora Panacea");
                Assert.That(matches.Any(m => m.IsInstantCure && m.ResourceId == CreatureIllnessSettings.AuroraPanaceaElixirId),
                    Is.True, $"{kind} must be curable by Aurora Panacea");
            }
        }

        private static HabitatHexMember Member(string id, int q, int r, BiomeAffinity aff, HabitatIsland island, int elevation)
        {
            return new HabitatHexMember
            {
                placementId = id,
                hex = new HexCoordinates(q, r),
                islandId = "solumbra",
                natureCardId = "nature.eden",
                affinity = aff,
                island = island,
                elevationLevel = elevation
            };
        }
    }
}
