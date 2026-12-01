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
            Assert.AreEqual(15, all.Count, "Expected 15 standard crafting recipes.");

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
            Assert.AreEqual(4, restored.version);
            Assert.AreEqual(450, restored.coins);
            Assert.Contains("inbox-123", restored.appliedInboxIds);
            Assert.Contains("starter:ACH_FIRST_NATURE", restored.claimedAchievementIds);
            Assert.AreEqual("op-1", restored.pendingMarketOps[0].opKey);
        }
    }
}
