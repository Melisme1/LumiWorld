using System;
using System.Collections.Generic;
using LumiWorld.Acs.Islands;
using LumiWorld.Economy.Crafting;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Tests.EditMode
{
    public class EditModeWorkflowTests
    {
        [TestCase(null, "https://lumiworld-tanh.vercel.app")]
        [TestCase("http://localhost:8080/", "https://lumiworld-tanh.vercel.app")]
        [TestCase("https://old-link.trycloudflare.com/", "https://lumiworld-tanh.vercel.app")]
        [TestCase("https://demo.example.org:8443/", "https://demo.example.org:8443")]
        [TestCase("https://old.trycloudflare.com.example.org", "https://old.trycloudflare.com.example.org")]
        public void ApiAddress_MigratesLegacySettingsOnce_AndKeepsManualChoices(string legacy, string expected)
        {
            const string addressKey = "lumi.api.baseUrl";
            const string versionKey = "lumi.api.addressVersion";
            bool hadAddress = PlayerPrefs.HasKey(addressKey);
            bool hadVersion = PlayerPrefs.HasKey(versionKey);
            string original = PlayerPrefs.GetString(addressKey);
            int version = PlayerPrefs.GetInt(versionKey);
            try
            {
                PlayerPrefs.DeleteKey(versionKey);
                if (legacy == null) PlayerPrefs.DeleteKey(addressKey);
                else PlayerPrefs.SetString(addressKey, legacy);
                Assert.AreEqual(expected, ApiClient.BaseUrl);
                Assert.AreEqual(expected, ApiClient.BaseUrl);

                ApiClient.BaseUrl = "https://manual.trycloudflare.com/";
                Assert.AreEqual("https://manual.trycloudflare.com", ApiClient.BaseUrl);
                ApiClient.BaseUrl = "http://localhost:8080";
                Assert.AreEqual("http://localhost:8080", ApiClient.BaseUrl);
            }
            finally
            {
                if (hadAddress) PlayerPrefs.SetString(addressKey, original);
                else PlayerPrefs.DeleteKey(addressKey);
                if (hadVersion) PlayerPrefs.SetInt(versionKey, version);
                else PlayerPrefs.DeleteKey(versionKey);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void TC_01_01_TilePrefabs_HaveMeshForRuntimeCollider()
        {
            string[] guids = AssetDatabase.FindAssets("Tile_ t:Prefab");
            Assert.Greater(guids.Length, 0, "Expected at least one Tile_*.prefab asset in project.");

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Failed to load prefab at {path}");
                var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                var col = prefab.GetComponentInChildren<Collider>(true);
                Assert.IsTrue(col != null || (mf != null && mf.sharedMesh != null),
                    $"Tile prefab '{path}' must have a Collider or MeshFilter.sharedMesh so HexWorldGenerator can attach a MeshCollider at runtime.");
            }
        }

        [Test]
        public void TC_01_02_CraftingCatalog_And_Icons_LoadInEditor()
        {
            CraftingCatalog.ResetCache();
            var all = CraftingCatalog.All;
            Assert.AreEqual(17, all.Count, "Expected 17 standard crafting recipes.");

            foreach (var recipe in all)
            {
                Assert.IsNotNull(recipe, "Recipe entry must not be null.");
                Assert.IsFalse(string.IsNullOrEmpty(recipe.recipeID), "Recipe ID must not be empty.");
                Assert.IsNotNull(recipe.outputResource, $"Recipe '{recipe.recipeID}' must have outputResource.");
                Assert.IsNotNull(recipe.GetIcon(), $"Recipe '{recipe.recipeID}' must resolve a Sprite icon.");
            }

            var wheat = CraftingCatalog.GetResource("resource.bloomfield.wheat");
            Assert.IsNotNull(wheat, "Wheat resource must resolve.");
            Assert.IsNotNull(wheat.icon, "Wheat resource icon must load from Assets/Acs/Icons/Bloomfield/lumi_t2_bloomfield_wheet.png.");
        }

        [Test]
        public void TC_05_01_BreedingRecipes_AssetsValid()
        {
            var recipes = Resources.LoadAll<BreedingRecipe>("Breeding");
            if (recipes == null || recipes.Length == 0)
            {
                // Fallback: verify default recipes via temporary BreedingManager in EditMode
                var go = new GameObject("TempBreedingMgr");
                try
                {
                    var mgr = go.AddComponent<BreedingManager>();
                    mgr.EnsureDefaultRecipes();
                    var list = mgr.GetAllRecipes();
                    Assert.GreaterOrEqual(list.Count, 6, "Expected at least 6 default breeding recipes.");
                    foreach (var r in list)
                    {
                        Assert.IsNotNull(r.parentA, $"Recipe {r.name} missing parentA.");
                        Assert.IsNotNull(r.parentB, $"Recipe {r.name} missing parentB.");
                        Assert.IsNotNull(r.offspring, $"Recipe {r.name} missing offspring.");
                        Assert.Greater(r.feeCoins, 0, $"Recipe {r.name} feeCoins must be > 0.");
                        Assert.Greater(r.incubationSeconds, 0f, $"Recipe {r.name} incubationSeconds must be > 0.");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
                return;
            }

            foreach (var r in recipes)
            {
                Assert.IsNotNull(r.parentA, $"BreedingRecipe '{r.name}' missing parentA.");
                Assert.IsNotNull(r.parentB, $"BreedingRecipe '{r.name}' missing parentB.");
                Assert.IsNotNull(r.offspring, $"BreedingRecipe '{r.name}' missing offspring.");
                Assert.Greater(r.feeCoins, 0, $"BreedingRecipe '{r.name}' feeCoins must be > 0.");
            }
        }

        [Test]
        public void TC_11_01_IslandCatalog_HasStarterAndWetDefinitions()
        {
            var catalogs = Resources.LoadAll<IslandCatalog>("");
            if (catalogs == null || catalogs.Length == 0)
            {
                Assert.Pass("No IslandCatalog asset in Resources; skipping asset-specific check.");
                return;
            }

            var catalog = catalogs[0];
            var starter = catalog.Find("starter");
            var wet = catalog.Find("wet");
            Assert.IsNotNull(starter, "IslandCatalog must contain 'starter'.");
            Assert.IsNotNull(wet, "IslandCatalog must contain 'wet'.");
            Assert.IsTrue(wet.allowsRain, "Wet island must allow Rain cards.");
            Assert.AreEqual(200, wet.unlockCoins, "Wet island unlock cost must be 200 Coins.");
            Assert.IsNotNull(wet.dryTiles, "Wet island must define dryTiles.");
            Assert.AreEqual(3, wet.dryTiles.Length, "Wet island dryTiles must have 3 elevations (Low/Mid/High).");
            Assert.IsNotNull(wet.lushTiles, "Wet island must define lushTiles.");
            Assert.AreEqual(3, wet.lushTiles.Length, "Wet island lushTiles must have 3 elevations (Low/Mid/High).");
        }

        [Test]
        public void TC_09_01_WorldSaveData_UnityJsonRoundTrip()
        {
            var save = new WorldSaveData
            {
                playerId = "unity_edit_test",
                nextClusterId = 5,
                initializeNewWorld = false
            };
            save.placements.Add(new PlacementRecord
            {
                cardID = "River",
                q = 1,
                r = -2,
                clusterId = 2,
                riverFlowStep = 3,
                riverIsOrigin = false,
                qualityRank = 2,
                animalName = "Bramblet Jr"
            });
            save.creatures.Add(new CreatureSaveRecord
            {
                individualId = "pet_1",
                qualityRank = 2,
                careProgress = 75,
                customName = "Bramblet Jr"
            });

            string json = JsonUtility.ToJson(save);
            var restored = JsonUtility.FromJson<WorldSaveData>(json);
            Assert.IsNotNull(restored);
            Assert.AreEqual("unity_edit_test", restored.playerId);
            Assert.AreEqual(5, restored.nextClusterId);
            Assert.AreEqual(1, restored.placements.Count);
            Assert.AreEqual(3, restored.placements[0].riverFlowStep);
            Assert.AreEqual("Bramblet Jr", restored.placements[0].animalName);
            Assert.AreEqual(1, restored.creatures.Count);
            Assert.AreEqual(75, restored.creatures[0].careProgress);
            Assert.AreEqual("Bramblet Jr", restored.creatures[0].customName);
        }

        [Test]
        public void TC_03_13_EconomySaveData_UnityJsonRoundTrip()
        {
            var econ = new EconomySaveData { coins = 450, totalHarmony = 65 };
            econ.appliedInboxIds.Add("inbox-123");
            econ.claimedAchievementIds.Add("starter:ACH_FIRST_NATURE");
            econ.pendingMarketOps.Add(new PendingMarketOp { opKey = "op-1", kind = "BuyListing", listingId = "lot-9", priceCoins = 50 });

            string json = JsonUtility.ToJson(econ);
            var restored = JsonUtility.FromJson<EconomySaveData>(json);
            Assert.IsNotNull(restored);
            Assert.AreEqual(5, restored.version);
            Assert.AreEqual(450, restored.coins);
            Assert.Contains("inbox-123", restored.appliedInboxIds);
            Assert.Contains("starter:ACH_FIRST_NATURE", restored.claimedAchievementIds);
            Assert.AreEqual("op-1", restored.pendingMarketOps[0].opKey);
        }

        [Test]
        public void TC_CareBalance_SettingsDefaultsAndAntiWasteRules()
        {
            var settings = new LumiWorld.Acs.CreatureCareSettings();
            Assert.AreEqual(600f, settings.rankIHungerSeconds, 0.01f);
            Assert.AreEqual(750f, settings.rankIIHungerSeconds, 0.01f);
            Assert.AreEqual(950f, settings.rankIIIHungerSeconds, 0.01f);
            Assert.AreEqual(1200f, settings.rankIVHungerSeconds, 0.01f);
            Assert.AreEqual(1500f, settings.rankVHungerSeconds, 0.01f);
            Assert.AreEqual(20f, settings.autoFeedAtSatiety, 0.01f);
            Assert.AreEqual(5, settings.seedFoodUnitsToFull);

            Assert.IsTrue(settings.TryGetRules(out var rules, out _));
            Assert.AreEqual(600d, rules.Threshold(LumiWorld.Acs.CreatureQualityRank.RankI), 0.01d);
            Assert.AreEqual(1500d, rules.Threshold(LumiWorld.Acs.CreatureQualityRank.RankV), 0.01d);
            Assert.AreEqual(20d, rules.AutoFeedAtSatiety, 0.01d);

            Assert.IsTrue(settings.TryGetFoodRules(out var foodRules, out _));
            Assert.IsFalse(foodRules.ContainsFood("resource.leafwood.raspberries"), "Raw gathered raspberries must not be creature food.");
            Assert.IsFalse(foodRules.ContainsFood("resource.leafwood.acorns"), "Raw gathered acorns must not be creature food.");
            Assert.IsFalse(foodRules.ContainsFood("resource.windheath.mountain_blueberries"), "Raw gathered blueberries must not be creature food.");

            var t1FavChoice = foodRules.EvaluateFood("bramblet", "resource.leafwood.dried_raspberries");
            Assert.IsNotNull(t1FavChoice);
            Assert.AreEqual(20d, t1FavChoice.BaseSatietyPerUnit, 0.01d);
            Assert.AreEqual(40d, t1FavChoice.SatietyPerUnit, 0.01d); // 20 base * 2x favorite

            var bloomStarterChoice = foodRules.EvaluateFood("petaluff", "resource.bloomfield.daisy_pollen_bites");
            Assert.IsNotNull(bloomStarterChoice);
            Assert.AreEqual(40d, bloomStarterChoice.SatietyPerUnit, 0.01d);

            var windStarterChoice = foodRules.EvaluateFood("heathorn", "resource.windheath.toasted_lichen_crisps");
            Assert.IsNotNull(windStarterChoice);
            Assert.AreEqual(40d, windStarterChoice.SatietyPerUnit, 0.01d);

            var t2Choice = foodRules.EvaluateFood("peacock", "resource.food.dried_wild_berries_mix");
            Assert.IsNotNull(t2Choice);
            Assert.AreEqual(35d, t2Choice.BaseSatietyPerUnit, 0.01d);

            var cakeChoice = foodRules.EvaluateFood("petaluff", "resource.food.wild_berry_nut_cake");
            Assert.IsNotNull(cakeChoice);
            Assert.AreEqual(60d, cakeChoice.BaseSatietyPerUnit, 0.01d);
            Assert.AreEqual(120d, cakeChoice.SatietyPerUnit, 0.01d); // 60 base * 2x favorite -> instant full from any deficit

            // Verify feeding caps strictly at 100 max and partial feeding immediately resumes work
            var care = new LumiWorld.Acs.CreatureCareService(0);
            care.Register("pet_cap", LumiWorld.Acs.CreatureQualityRank.RankI, rules);
            var workers = new HashSet<string> { "pet_cap" };

            // Work 120s out of 600s -> 80% satiety
            care.AdvanceTo(120, workers);
            Assert.AreEqual(80d, care.Read("pet_cap").Satiety, 0.01d);

            // Feed +40% at 80% -> caps at 100% max (no reserve stored)
            Assert.IsTrue(care.ApplyFoodNutrition("pet_cap", 40d));
            var afterCap = care.Read("pet_cap");
            Assert.AreEqual(100d, afterCap.Satiety, 0.01d);
            Assert.AreEqual(LumiWorld.Acs.CreatureHungerStatus.Healthy, afterCap.Status);

            // Work 600s from 100% -> drops completely to 0% -> Hungry (stopped)
            care.AdvanceTo(720, workers);
            Assert.AreEqual(0d, care.Read("pet_cap").Satiety, 0.01d);
            Assert.AreEqual(LumiWorld.Acs.CreatureHungerStatus.Hungry, care.Read("pet_cap").Status);
            Assert.IsFalse(care.CanProduce("pet_cap"));

            // Feed +20% -> immediately Healthy (resumes work)
            Assert.IsTrue(care.ApplyFoodNutrition("pet_cap", 20d));
            Assert.AreEqual(20d, care.Read("pet_cap").Satiety, 0.01d);
            Assert.AreEqual(LumiWorld.Acs.CreatureHungerStatus.Healthy, care.Read("pet_cap").Status);
            Assert.IsTrue(care.CanProduce("pet_cap"));
        }

        [Test]
        public void TC_Enhancement_RankProgressionCareAndOdds()
        {
            var prodSettings = new LumiWorld.Acs.ProductionRuntimeSettings();
            Assert.IsTrue(prodSettings.TryValidate(out _));
            Assert.AreEqual(1.0f, prodSettings.GetContribution(LumiWorld.Acs.CreatureQualityRank.RankI), 0.001f);
            Assert.AreEqual(1.25f, prodSettings.GetContribution(LumiWorld.Acs.CreatureQualityRank.RankII), 0.001f);
            Assert.AreEqual(1.55f, prodSettings.GetContribution(LumiWorld.Acs.CreatureQualityRank.RankIII), 0.001f);
            Assert.AreEqual(1.9f, prodSettings.GetContribution(LumiWorld.Acs.CreatureQualityRank.RankIV), 0.001f);
            Assert.AreEqual(2.3f, prodSettings.GetContribution(LumiWorld.Acs.CreatureQualityRank.RankV), 0.001f);

            // Care from food: Non-crafted Normal & Disliked = 0; Crafted T1/T2/T3 = +12/+18/+25 (x1.5 if Favorite); hybrids scale slower
            Assert.AreEqual(0, LumiWorld.Acs.CreatureEnhancementRules.GetCareGainFromFood(
                "caterpillar", "resource.leafwood.acorns", LumiWorld.Acs.CreatureFoodPreference.Normal, 1));
            Assert.AreEqual(0, LumiWorld.Acs.CreatureEnhancementRules.GetCareGainFromFood(
                "caterpillar", "resource.windheath.dried_mountain_blueberries", LumiWorld.Acs.CreatureFoodPreference.Disliked, 1));
            Assert.AreEqual(12, LumiWorld.Acs.CreatureEnhancementRules.GetCareGainFromFood(
                "caterpillar", "resource.bloomfield.daisy_pollen_bites", LumiWorld.Acs.CreatureFoodPreference.Normal, 1));
            Assert.AreEqual(18, LumiWorld.Acs.CreatureEnhancementRules.GetCareGainFromFood(
                "caterpillar", "resource.leafwood.dried_raspberries", LumiWorld.Acs.CreatureFoodPreference.Favorite, 1));
            Assert.AreEqual(25, LumiWorld.Acs.CreatureEnhancementRules.GetCareGainFromFood(
                "peacock", "resource.food.wild_berry_nut_cake", LumiWorld.Acs.CreatureFoodPreference.Normal, 1));

            // Legendary hybrid gets 0.55x multiplier on Care gain (e.g. Herbal Syrup 60 * 0.55 = 33)
            Assert.IsTrue(LumiWorld.Acs.CreatureEnhancementRules.TryGetHerbalCareGain(
                LumiWorld.Acs.CreatureEnhancementRules.WildHerbalSyrupId, "caterpillar", out int commonSyrupCare, out _));
            Assert.AreEqual(60, commonSyrupCare);
            Assert.IsTrue(LumiWorld.Acs.CreatureEnhancementRules.TryGetHerbalCareGain(
                LumiWorld.Acs.CreatureEnhancementRules.WildHerbalSyrupId, "prismagale", out int legendSyrupCare, out _));
            Assert.AreEqual(33, legendSyrupCare);

            // Fodder % scales by lineage/rarity & target Rank difficulty (Rank II..V)
            float exactRankII = LumiWorld.Acs.CreatureEnhancementRules.GetFodderContributionPct(
                "caterpillar", LumiWorld.Acs.CreatureQualityRank.RankII, "caterpillar");
            float exactRankV = LumiWorld.Acs.CreatureEnhancementRules.GetFodderContributionPct(
                "caterpillar", LumiWorld.Acs.CreatureQualityRank.RankV, "caterpillar");
            float parentForHybridRankII = LumiWorld.Acs.CreatureEnhancementRules.GetFodderContributionPct(
                "pinepang", LumiWorld.Acs.CreatureQualityRank.RankII, "caterpillar");
            float diffCommonRankV = LumiWorld.Acs.CreatureEnhancementRules.GetFodderContributionPct(
                "caterpillar", LumiWorld.Acs.CreatureQualityRank.RankV, "cow");
            Assert.AreEqual(50f, exactRankII, 0.01f);
            Assert.AreEqual(20f, exactRankV, 0.01f);
            Assert.AreEqual(38f, parentForHybridRankII, 0.01f);
            Assert.AreEqual(6f, diffCommonRankV, 0.01f);

            // 5 exact duplicates reach 100% even at Rank IV -> V
            var fiveFodders = new LumiWorld.Acs.FodderCardInput[5];
            for (int i = 0; i < 5; i++)
                fiveFodders[i] = new LumiWorld.Acs.FodderCardInput("creature_caterpillar", "caterpillar", CardRarity.Common);
            var evalRankV = LumiWorld.Acs.CreatureEnhancementRules.EvaluateEnhancement(
                "caterpillar", LumiWorld.Acs.CreatureQualityRank.RankIV, 100, fiveFodders);
            Assert.IsTrue(evalRankV.CanAttempt);
            Assert.AreEqual(LumiWorld.Acs.CreatureQualityRank.RankV, evalRankV.TargetRank);
            Assert.AreEqual(100f, evalRankV.SuccessChancePct, 0.01f);

            // Hybrid Legendary costs significantly more Coins & Materials than Common
            var commonCost = LumiWorld.Acs.CreatureEnhancementRules.GetEnhancementCost(
                "caterpillar", LumiWorld.Acs.CreatureQualityRank.RankIV);
            var legendCost = LumiWorld.Acs.CreatureEnhancementRules.GetEnhancementCost(
                "prismagale", LumiWorld.Acs.CreatureQualityRank.RankIV);
            Assert.Greater(legendCost.coinsCost, commonCost.coinsCost * 2);
        }
    }
}
