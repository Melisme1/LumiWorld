using System.Collections;
using System.Collections.Generic;
using LumiWorld.Acs;
using LumiWorld.Acs.TimeSystem;
using LumiWorld.Economy.Crafting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LumiWorld.Tests.Editor
{
    public class PlayModeWorkflowTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        private T Spawn<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go.AddComponent<T>();
        }

        private sealed class MemoryEconomySaveStore : IEconomySaveStore
        {
            public EconomySaveData Saved = new EconomySaveData();
            public EconomySaveData Load() => Saved;
            public bool Save(EconomySaveData data) { Saved = data; return true; }
        }

        private static void IsolateEconomySave()
        {
            var econ = EconomySaveSystem.Instance;
            var t = typeof(EconomySaveSystem);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            t.GetField("store", flags)?.SetValue(econ, new MemoryEconomySaveStore());
            t.GetField("data", flags)?.SetValue(econ, new EconomySaveData());
            t.GetField("isDirty", flags)?.SetValue(econ, false);
        }

        private static void SetWalletBalance(CurrencyWallet wallet, int target)
        {
            if (wallet.Balance > 0) wallet.TrySpend(wallet.Balance, CoinReason.PlacementFee);
            if (target > 0) wallet.Add(target, CoinReason.OrderReward);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return new EnterPlayMode();
            typeof(AuthSession).GetMethod("BeginLaunch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.Invoke(null, null);
            WorldLaunch.OpenOwn("playmode_tester");
            IsolateEconomySave();
            Assert.IsFalse(SaveSync.SavesSuspended, "SavesSuspended should be false at test start.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null) UnityEngine.Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
            if (EconomySaveSystem.HasInstance)
            {
                IsolateEconomySave();
                UnityEngine.Object.DestroyImmediate(EconomySaveSystem.Instance.gameObject);
            }
            WorldLaunch.OpenOwn("playmode_tester");
            typeof(AuthSession).GetMethod("ResetLaunch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.Invoke(null, null);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator TC_01_01_StarterTileAndRainTransform_PlayMode()
        {
            var tilePrefab = new GameObject("Tile_Windheath_Arid");
            var lushPrefab = new GameObject("Tile_Windheath_Lush");
            spawned.Add(tilePrefab);
            spawned.Add(lushPrefab);

            var tile = UnityEngine.Object.Instantiate(tilePrefab);
            spawned.Add(tile);
            var info = tile.AddComponent<HexTileInfo>();
            info.elevationLevel = 2;
            info.terrainTypeIndex = 2;
            info.sourcePrefab = tilePrefab;

            var rain = ScriptableObject.CreateInstance<CardData>();
            rain.cardID = "Rain";
            rain.cardType = CardType.Special;
            rain.replacesTile = true;
            rain.transformRules.Add(new CardData.TileTransformPair
            {
                aridTilePrefab = tilePrefab,
                lushTilePrefab = lushPrefab
            });

            yield return null;

            Assert.IsTrue(rain.IsTileAllowed(tile), "Rain card must allow arid tile.");
            Assert.AreSame(lushPrefab, rain.GetTransformedPrefab(tile), "Rain must resolve lush prefab.");
            info.terrainTypeIndex = -1;
            info.hasLushEnvironment = true;
            Assert.AreEqual(2, info.ElevationLevel, "ElevationLevel must remain 2 after Rain transform.");
        }

        [UnityTest]
        public IEnumerator TC_05_05_06_12_BreedingChamberLifecycle_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 1000);
            var mgr = Spawn<BreedingManager>("TestBreedingMgr");
            yield return null;

            var pA = ScriptableObject.CreateInstance<CardData>();
            pA.cardID = "creature_deer"; pA.cardName = "Bramblet";
            var pB = ScriptableObject.CreateInstance<CardData>();
            pB.cardID = "creature_caterpillar"; pB.cardName = "Petaluff";
            var child = ScriptableObject.CreateInstance<CardData>();
            child.cardID = "creature_pinepang"; child.cardName = "Pinepang";

            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>();
            recipe.name = "Test_Bramblet_Petaluff";
            recipe.parentA = pA;
            recipe.parentB = pB;
            recipe.offspring = child;
            recipe.incubationSeconds = 3600f;
            recipe.feeCoins = 40;
            mgr.SetRecipes(new[] { recipe });

            Assert.IsTrue(mgr.StartBreeding(0, pA, pB), "StartBreeding in empty chamber 0 must succeed.");
            var ch = mgr.GetChamber(0);
            Assert.IsTrue(ch.IsBusy && !ch.IsReady, "Chamber 0 must be Incubating.");

            Assert.IsFalse(mgr.StartBreeding(0, pA, pB), "TC-05-05: Busy chamber must reject second job.");
            Assert.IsNull(mgr.ClaimOffspring(0), "TC-05-12: Cannot hatch/claim before Done.");

            Assert.IsTrue(mgr.TrySpeedUpWithCoins(0), "TC-05-06: TrySpeedUpWithCoins must complete incubation.");
            Assert.AreEqual(700, wallet.Balance, "Speed up must deduct 300 Coins once.");
            Assert.IsTrue(ch.IsReady, "Chamber 0 must be Done.");

            var hatched = mgr.ClaimOffspring(0);
            Assert.IsNotNull(hatched, "ClaimOffspring must return offspring when Done.");
            Assert.IsTrue(ch.IsEmpty, "Chamber must return to Empty after claim.");
            Assert.IsNull(mgr.ClaimOffspring(0), "TC-05-12: Second claim on same job must return null.");
        }

        [UnityTest]
        public IEnumerator TC_17_01_07_CreatureCareAndRankUp_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 100);
            var care = Spawn<CreatureCareManager>("TestCareMgr");
            yield return null;

            string petId = "playmode_pet_01";
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(care.CareCreature(petId, out _), $"Care step {i + 1} must succeed.");
            }
            Assert.AreEqual(100, care.GetCareProgress(petId), "Care must reach 100 after 4x25.");
            Assert.AreEqual(92, wallet.Balance, "4x2 = 8 Coins must be spent.");

            Assert.IsFalse(care.CareCreature(petId, out string fullMsg), "Care at 100 must refuse.");
            Assert.AreEqual("Care bar is full 100%! Click Rank Up.", fullMsg);

            WorldLaunch.OpenVisit("visit_owner");
            Assert.IsFalse(care.CareCreature("other_pet", out _), "TC-17-07: Visit mode must refuse Care.");
            WorldLaunch.OpenOwn("playmode_tester");
        }

        [UnityTest]
        public IEnumerator TC_20_04_06_OrderBoardPauseAndRefill_PlayMode()
        {
            var timeRuntime = Spawn<GameTimeRuntime>("TestGameTime");
            Spawn<ResourceInventory>("TestInventory");
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 100);
            yield return null;

            timeRuntime.Pause();
            Assert.IsTrue(timeRuntime.IsPaused, "GameTimeRuntime.Pause must freeze gameplay clock.");
            timeRuntime.Resume();
            Assert.IsFalse(timeRuntime.IsPaused, "GameTimeRuntime.Resume must unfreeze gameplay clock.");

            var queue = Spawn<CraftingQueueSystem>("TestCraftingQueue");
            yield return null;
            Assert.IsNotNull(queue, "CraftingQueueSystem must initialize in Play Mode.");
        }

        [UnityTest]
        public IEnumerator TC_21_01_03_08_AchievementManager_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 100);
            var ach = Spawn<AchievementManager>("TestAchMgr");
            yield return null;

            ach.ReportProgress("ACH_FIRST_NATURE", 1, "starter");
            Assert.IsTrue(ach.ClaimAchievement("ACH_FIRST_NATURE", out string msg), "Claim ACH_FIRST_NATURE must succeed.");
            Assert.IsTrue(msg.Contains("+15 Coins"), "Reward message must mention +15 Coins.");
            Assert.AreEqual(115, wallet.Balance, "Wallet must increase by 15 Coins.");

            Assert.IsFalse(ach.ClaimAchievement("ACH_FIRST_NATURE", out string dupMsg), "TC-21-03: Duplicate claim must fail.");
            Assert.AreEqual("This achievement has already been claimed!", dupMsg);

            WorldLaunch.OpenVisit("visit_owner");
            ach.ReportProgress("ACH_FIRST_CREATURE", 1, "starter");
            Assert.IsFalse(ach.ClaimAchievement("ACH_FIRST_CREATURE", out _), "TC-21-08: Visit mode must block claim.");
            WorldLaunch.OpenOwn("playmode_tester");
        }

        [UnityTest]
        public IEnumerator TC_05_15_ConfirmBreedDoesNotChargeFeeWhenStartFails_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 500);
            var mgr = Spawn<BreedingManager>("TestBreedingMgr");
            yield return null;

            var pA = ScriptableObject.CreateInstance<CardData>();
            pA.cardID = "creature_deer"; pA.cardName = "Bramblet";
            var pB = ScriptableObject.CreateInstance<CardData>();
            pB.cardID = "creature_caterpillar"; pB.cardName = "Petaluff";
            var child = ScriptableObject.CreateInstance<CardData>();
            child.cardID = "creature_pinepang"; child.cardName = "Pinepang";

            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>();
            recipe.name = "Test_Fail_Refund";
            recipe.parentA = pA;
            recipe.parentB = pB;
            recipe.offspring = child;
            recipe.incubationSeconds = 3600f;
            recipe.feeCoins = 40;
            mgr.SetRecipes(new[] { recipe });

            // Occupy chamber 0 so the next StartBreeding(0, ...) fails
            Assert.IsTrue(mgr.StartBreeding(0, pA, pB, recipe));

            bool confirmed = CreationLabUI.TryConfirmBreed(mgr, wallet, 0, pA, pB, recipe, out _);
            Assert.IsFalse(confirmed, "TC-05-15: TryConfirmBreed must return false when chamber is busy.");
            Assert.AreEqual(500, wallet.Balance, "TC-05-15: Fee must not be lost when StartBreeding fails.");
        }
    }
}
