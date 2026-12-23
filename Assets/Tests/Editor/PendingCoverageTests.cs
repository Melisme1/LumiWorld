using System;
using System.Collections.Generic;
using System.Reflection;
using LumiWorld.Acs;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LumiWorld.Tests.Editor
{
    public class PendingCoverageTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        private T Spawn<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go.AddComponent<T>();
        }

        private T SpawnOnCanvas<T>(string name) where T : Component
        {
            var canvasGo = new GameObject(
                "TestCanvas_" + name,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            spawned.Add(canvasGo);

            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(canvasGo.transform, false);
            return child.AddComponent<T>();
        }

        private sealed class MemoryEconomySaveStore : IEconomySaveStore
        {
            public EconomySaveData Saved = new EconomySaveData();
            public EconomySaveData Load() => Saved;
            public bool Save(EconomySaveData data)
            {
                string json = JsonUtility.ToJson(data);
                Saved = JsonUtility.FromJson<EconomySaveData>(json);
                return true;
            }
        }

        private MemoryEconomySaveStore IsolateEconomySave()
        {
            var econ = EconomySaveSystem.Instance;
            if (econ == null)
                econ = Spawn<EconomySaveSystem>("TestEconomySaveSystem");
            var store = new MemoryEconomySaveStore();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(EconomySaveSystem).GetField("store", flags)?.SetValue(econ, store);
            typeof(EconomySaveSystem).GetField("data", flags)?.SetValue(econ, new EconomySaveData());
            typeof(EconomySaveSystem).GetField("isDirty", flags)?.SetValue(econ, false);
            return store;
        }

        private static T FindChildComponent<T>(Transform root, string objectName) where T : Component
        {
            if (root == null) return null;
            foreach (T c in root.GetComponentsInChildren<T>(true))
            {
                if (c != null && c.gameObject.name == objectName)
                    return c;
            }
            return null;
        }

        private static T GetPrivateField<T>(object target, string fieldName) where T : class
        {
            return target.GetType()
                .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(target) as T;
        }

        private static void CleanupOptionalSingleton<T>() where T : Component
        {
            var existing = UnityEngine.Object.FindAnyObjectByType<T>();
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        [TearDown]
        public void TearDown()
        {
            WorldLaunch.OpenOwn("pending_cov_tester");
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null) UnityEngine.Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
            CleanupOptionalSingleton<SettlementClusterManager>();
            CleanupOptionalSingleton<EconomySaveSystem>();
            CleanupOptionalSingleton<CurrencyWallet>();
            CleanupOptionalSingleton<ResourceInventory>();
            CleanupOptionalSingleton<CardDeskController>();
        }

        // WF-04 (TC-04-10): Pending Obstacle in inbox is deferred while not on owner's active island
        [Test]
        public void TC_04_10_EconomySaveSystem_ObstacleInboxDeferredWhenNotOnOwnerIsland()
        {
            IsolateEconomySave();
            EconomySaveSystem econ = EconomySaveSystem.Instance;

            string payload = "{\"kind\":\"BarrenLand\",\"senderName\":\"Tester\"}";
            bool applied = econ.ApplyInboxItem("inbox_obs_01", "Obstacle", payload);

            Assert.IsFalse(applied, "TC-04-10: Obstacle inbox item must not be applied when owner island/DisasterRuntimeManager is inactive.");
        }

        // WF-11 (TC-11-06): Starter grant idempotency survives two save/reload cycles
        [Test]
        public void TC_11_06_EconomySaveSystem_StarterGrantIdempotentAcrossReloads()
        {
            MemoryEconomySaveStore store = IsolateEconomySave();
            EconomySaveSystem econ = EconomySaveSystem.Instance;

            Assert.IsFalse(econ.SavedHandReady, "Fresh save must have SavedHandReady == false.");
            econ.AddSavedHandCards("nature.leafwood", 3);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var curData = typeof(EconomySaveSystem).GetField("data", flags)?.GetValue(econ) as EconomySaveData;
            Assert.IsNotNull(curData);
            curData.starterHandGranted = true;
            econ.SaveNow();

            for (int restart = 0; restart < 2; restart++)
            {
                typeof(EconomySaveSystem).GetField("data", flags)?.SetValue(econ, null);
                Assert.IsTrue(econ.SavedHandReady,
                    $"TC-11-06: Restart #{restart + 1} must preserve SavedHandReady=true so starting cards are not granted again.");
            }
        }

        // WF-17 (TC-17-11): CreatureRecall blocks during Visit and StoredCreatureRecord preserves full identity
        [Test]
        public void TC_17_11_CreatureRecall_VisitBlockAndStoredRecordRoundTrip()
        {
            IsolateEconomySave();
            EconomySaveSystem econ = EconomySaveSystem.Instance;

            WorldLaunch.OpenVisit("owner_1");
            bool canRecallInVisit = CreatureRecall.CanRecall("hab_01", "ind_01", out string visitReason);
            Assert.IsFalse(canRecallInVisit, "TC-17-11: CreatureRecall must block during Visit.");
            Assert.AreEqual("You can't return creatures while visiting another island.", visitReason);
            WorldLaunch.OpenOwn("pending_cov_tester");

            var record = new StoredCreatureRecord
            {
                cardId = "card.bramblet",
                placementId = "place_bramblet_42",
                qualityRank = (int)CreatureQualityRank.RankII,
                careProgress = 75,
                satiety = 60f,
                customName = "Bramblet-II"
            };
            econ.StoreCreature(record);
            Assert.AreEqual(1, econ.CountStoredCreatures("card.bramblet"));

            bool taken = econ.TryTakeStoredCreature("card.bramblet", out StoredCreatureRecord restored);
            Assert.IsTrue(taken, "TC-17-11: StoredCreatureRecord must be retrievable by cardId.");
            Assert.AreEqual("place_bramblet_42", restored.placementId);
            Assert.AreEqual((int)CreatureQualityRank.RankII, restored.qualityRank);
            Assert.AreEqual(75, restored.careProgress);
            Assert.AreEqual(60f, restored.satiety, 0.01f);
            Assert.AreEqual("Bramblet-II", restored.customName);
        }

        // WF-18 (TC-18-09): AutoFeedUI Per-Cluster Granary Post opens and tracks unsaved state
        [Test]
        public void TC_18_09_AutoFeedUI_ClusterSlotsAndUnsavedDraft()
        {
            IsolateEconomySave();
            var clusterMgr = Spawn<SettlementClusterManager>("TestClusterMgr");

            var tileGo = new GameObject("TestBuildingTile_granary_l1");
            spawned.Add(tileGo);
            var sTile = tileGo.AddComponent<SettlementTile>();
            sTile.Coordinates = new HexCoordinates(0, 0);
            sTile.BuildingTypeId = BuildingRules.GranaryPostTypeId;
            sTile.BuildingDisplayName = BuildingRules.GranaryPostDisplayName;
            sTile.UpgradeMethod = BuildingUpgradeMethod.DirectUpgrade;
            sTile.FunctionKind = BuildingFunctionKind.AutoFeeding;
            sTile.BuildingLevel = 1;
            sTile.MaxLevel = BuildingRules.GranaryPostMaxLevel;
            sTile.ClusterKey = "granary_l1";

            var tileDict = GetPrivateField<Dictionary<HexCoordinates, SettlementTile>>(clusterMgr, "_settlementTiles");
            var clusterMap = GetPrivateField<Dictionary<HexCoordinates, int>>(clusterMgr, "_tileClusterMap");
            Assert.IsNotNull(tileDict, "_settlementTiles dictionary must exist on SettlementClusterManager.");
            tileDict[sTile.Coordinates] = sTile;
            if (clusterMap != null) clusterMap[sTile.Coordinates] = 1;

            var autoFeedUI = SpawnOnCanvas<AutoFeedUI>("TestAutoFeedUI");
            bool prevIgnore = UnityEngine.TestTools.LogAssert.ignoreFailingMessages;
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            try
            {
                autoFeedUI.ClearClusterSlot("granary_l1", 0);
                autoFeedUI.OpenForCluster("granary_l1");
                Assert.IsTrue(autoFeedUI.IsOpen, "TC-18-09: AutoFeedUI must open for Granary cluster.");
                Assert.IsFalse(autoFeedUI.HasUnsavedChanges(), "TC-18-09: Freshly opened AutoFeedUI has no unsaved changes.");
            }
            finally
            {
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = prevIgnore;
            }
        }

        // WF-22 (TC-22-02): WorldShareService refuses sharing before island is opened once
        [Test]
        public void TC_22_02_WorldShareService_RequiresOpenedIslandBeforeSharing()
        {
            string playerId = SaveSlot.PlayerId;
            string scoreKey = "lumi.world.lastScore." + playerId;
            PlayerPrefs.DeleteKey(scoreKey);
            PlayerPrefs.Save();

            new LocalWorldSaveStore(playerId).Save(new WorldSaveData());

            MethodInfo buildMethod = typeof(WorldShareService).GetMethod(
                "BuildSnapshotJson",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(buildMethod, "WorldShareService.BuildSnapshotJson must exist.");

            object[] args = new object[] { null };
            object json = buildMethod.Invoke(null, args);
            string error = args[0] as string;

            Assert.IsNull(json, "TC-22-02: Snapshot must be null when island has never been opened.");
            Assert.AreEqual("Open your island once before sharing it.", error);
        }

        // WF-23 (TC-23-06): TradeOffersWindow disables Accept and shows missing-card message
        [Test]
        public void TC_23_06_TradeOffersWindow_MissingCardsDisablesAcceptAndShowsNeedMessage()
        {
            IsolateEconomySave();
            var canvasGo = new GameObject("TestCanvas_TradeOffers", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            spawned.Add(canvasGo);
            MethodInfo buildMethod = typeof(TradeOffersWindow).GetMethod("Build", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(buildMethod, "TradeOffersWindow.Build must exist.");
            var win = buildMethod.Invoke(null, new object[] { canvasGo.transform }) as TradeOffersWindow;
            Assert.IsNotNull(win, "TradeOffersWindow.Build must return instance.");
            spawned.Add(win.gameObject);

            var trade = new TradeDto
            {
                id = "trade_23_06",
                fromName = "Alice",
                toName = "Bob",
                offerCardId = "card.sunberry",
                offerCount = 1,
                requestCardId = "card.bramblet",
                requestCount = 3,
                createdAt = DateTime.UtcNow.ToString("o")
            };

            MethodInfo buildRow = typeof(TradeOffersWindow).GetMethod(
                "BuildRow",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(buildRow, "TradeOffersWindow.BuildRow must exist.");
            buildRow.Invoke(win, new object[] { trade, 0 });

            var found = FindChildComponent<RectTransform>(win.transform, "Trade0");
            Assert.IsNotNull(found, "TC-23-06: Trade0 row must be built.");
            Transform row = found.transform;

            TextMeshProUGUI noteTxt = FindChildComponent<TextMeshProUGUI>(row, "Note");
            Button acceptBtn = FindChildComponent<Button>(row, "Accept");
            Assert.IsNotNull(noteTxt, "TC-23-06: Note label must exist.");
            Assert.IsNotNull(acceptBtn, "TC-23-06: Accept button must exist.");
            StringAssert.StartsWith("You need 3 ", noteTxt.text, "TC-23-06: Missing-cards prompt must appear.");
            Assert.IsFalse(acceptBtn.interactable, "TC-23-06: Accept button must be disabled when owner lacks cards.");
        }
    }
}
