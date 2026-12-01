using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using LumiWorld.Acs;
using LumiWorld.Acs.TimeSystem;
using LumiWorld.Economy.Crafting;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LumiWorld.Tests.Editor
{
    public class PlayModeUIWorkflowTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<UnityEngine.Object> createdAssets = new List<UnityEngine.Object>();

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
            public bool Save(EconomySaveData data) { Saved = data; return true; }
        }

        private static void IsolateEconomySave()
        {
            var econ = EconomySaveSystem.Instance;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(EconomySaveSystem).GetField("store", flags)?.SetValue(econ, new MemoryEconomySaveStore());
            typeof(EconomySaveSystem).GetField("data", flags)?.SetValue(econ, new EconomySaveData());
            typeof(EconomySaveSystem).GetField("isDirty", flags)?.SetValue(econ, false);
        }

        private static void SetWalletBalance(CurrencyWallet wallet, int target)
        {
            if (wallet.Balance > 0) wallet.TrySpend(wallet.Balance, CoinReason.PlacementFee);
            if (target > 0) wallet.Add(target, CoinReason.OrderReward);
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

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            target.GetType()
                .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(target, value);
        }

        private static GameDialogUI FindDialogUI()
        {
            return UnityEngine.Object.FindAnyObjectByType<GameDialogUI>(FindObjectsInactive.Include);
        }

        private static string GetGameDialogMessage()
        {
            var dialog = FindDialogUI();
            if (dialog == null) return string.Empty;
            var msg = FindChildComponent<TextMeshProUGUI>(dialog.transform, "Message");
            return msg != null ? msg.text : string.Empty;
        }

        private static void ClickGameDialogButton(string buttonName)
        {
            var dialog = FindDialogUI();
            Assert.IsNotNull(dialog, "GameDialogUI instance must exist.");
            var btn = FindChildComponent<Button>(dialog.transform, buttonName);
            Assert.IsNotNull(btn, $"Button '{buttonName}' must exist inside GameDialogUI.");
            btn.onClick.Invoke();
        }

        private static Dictionary<string, (bool exists, string strVal, int intVal)> BackupPrefs(params string[] keys)
        {
            var backup = new Dictionary<string, (bool, string, int)>();
            foreach (string k in keys)
            {
                bool exists = PlayerPrefs.HasKey(k);
                string s = PlayerPrefs.GetString(k, "");
                int i = PlayerPrefs.GetInt(k, 0);
                backup[k] = (exists, s, i);
            }
            return backup;
        }

        private static void RestorePrefs(Dictionary<string, (bool exists, string strVal, int intVal)> backup, string[] intKeys)
        {
            var intKeySet = new HashSet<string>(intKeys ?? Array.Empty<string>());
            foreach (var kvp in backup)
            {
                if (!kvp.Value.exists)
                {
                    PlayerPrefs.DeleteKey(kvp.Key);
                }
                else if (intKeySet.Contains(kvp.Key))
                {
                    PlayerPrefs.SetInt(kvp.Key, kvp.Value.intVal);
                }
                else
                {
                    PlayerPrefs.SetString(kvp.Key, kvp.Value.strVal);
                }
            }
            PlayerPrefs.Save();
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return new EnterPlayMode();
            WorldLaunch.OpenOwn("playmode_ui_tester");
            IsolateEconomySave();
            Assert.IsFalse(SaveSync.SavesSuspended, "SavesSuspended must be false at test start.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null) UnityEngine.Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();

            for (int i = createdAssets.Count - 1; i >= 0; i--)
            {
                if (createdAssets[i] != null) UnityEngine.Object.DestroyImmediate(createdAssets[i]);
            }
            createdAssets.Clear();

            var dialog = FindDialogUI();
            if (dialog != null) UnityEngine.Object.DestroyImmediate(dialog.gameObject);

            if (BuildingConstructionRuntime.HasInstance)
            {
                UnityEngine.Object.DestroyImmediate(BuildingConstructionRuntime.Instance.gameObject);
            }

            if (OrderBoardSystem.HasInstance)
            {
                UnityEngine.Object.DestroyImmediate(OrderBoardSystem.Instance.gameObject);
            }

            if (EconomySaveSystem.HasInstance)
            {
                IsolateEconomySave();
                UnityEngine.Object.DestroyImmediate(EconomySaveSystem.Instance.gameObject);
            }

            WorldLaunch.OpenOwn("playmode_ui_tester");
            yield return new ExitPlayMode();
        }

        private void RegisterTestBuildingCluster(
            SettlementClusterManager clusterMgr,
            HexCoordinates coords,
            int clusterId,
            string typeId,
            string displayName,
            BuildingFunctionKind kind,
            int level,
            int maxLevel,
            string clusterKey)
        {
            var tileGo = new GameObject($"TestBuildingTile_{clusterKey}");
            spawned.Add(tileGo);
            var sTile = tileGo.AddComponent<SettlementTile>();
            sTile.Coordinates = coords;
            sTile.BuildingTypeId = typeId;
            sTile.BuildingDisplayName = displayName;
            sTile.UpgradeMethod = BuildingUpgradeMethod.DirectUpgrade;
            sTile.FunctionKind = kind;
            sTile.BuildingLevel = level;
            sTile.MaxLevel = maxLevel;
            sTile.ClusterKey = clusterKey;

            var tileDict = GetPrivateField<Dictionary<HexCoordinates, SettlementTile>>(clusterMgr, "_settlementTiles");
            var clusterMap = GetPrivateField<Dictionary<HexCoordinates, int>>(clusterMgr, "_tileClusterMap");
            Assert.IsNotNull(tileDict, "_settlementTiles dictionary must exist on SettlementClusterManager.");
            tileDict[coords] = sTile;
            if (clusterMap != null) clusterMap[coords] = clusterId;
        }

        // =========================================================
        // WF-19 (TC-19-07): CardShopUI quantity stepper clamp [1..99]
        // =========================================================
        [UnityTest]
        public IEnumerator TC_19_07_CardShopUI_QuantityClamped1To99_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 500);
            var shop = SpawnOnCanvas<CardShopUI>("TestCardShopUI");
            yield return null;

            shop.Open();
            yield return null;
            Assert.IsTrue(shop.IsOpen, "CardShopUI must open cleanly.");

            var qtyInput = FindChildComponent<TMP_InputField>(shop.transform, "QtyBox");
            var minusBtn = FindChildComponent<Button>(shop.transform, "MinusBtn");
            var plusBtn = FindChildComponent<Button>(shop.transform, "PlusBtn");
            Assert.IsNotNull(qtyInput, "QtyBox TMP_InputField must exist.");
            Assert.IsNotNull(minusBtn, "MinusBtn Button must exist.");
            Assert.IsNotNull(plusBtn, "PlusBtn Button must exist.");

            Assert.AreEqual("1", qtyInput.text, "Initial quantity must be 1.");
            minusBtn.onClick.Invoke();
            Assert.AreEqual("1", qtyInput.text, "Minus at 1 must clamp at 1.");

            qtyInput.onEndEdit.Invoke("0");
            Assert.AreEqual("1", qtyInput.text, "TC-19-07: Setting quantity to 0 must clamp to 1.");

            qtyInput.onEndEdit.Invoke("120");
            Assert.AreEqual("99", qtyInput.text, "TC-19-07: Setting quantity to 120 must clamp to 99.");

            plusBtn.onClick.Invoke();
            Assert.AreEqual("99", qtyInput.text, "Plus at 99 must stay clamped at 99.");

            minusBtn.onClick.Invoke();
            Assert.AreEqual("98", qtyInput.text, "Minus from 99 must step down to 98.");
        }

        // =========================================================
        // WF-20 (TC-20-02 & TC-20-03): OrderBoardUI empty hint & short-item Deliver guard
        // =========================================================
        [UnityTest]
        public IEnumerator TC_20_02_OrderBoardUI_EmptyBoardShowsUnlockHint_PlayMode()
        {
            Spawn<GameTimeRuntime>("TestGameTime");
            Spawn<ResourceInventory>("TestInventory");
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 100);
            Spawn<OrderBoardSystem>("TestOrderBoard");
            var ui = SpawnOnCanvas<OrderBoardUI>("TestOrderBoardUI");
            yield return null;

            ui.Open();
            yield return null;
            Assert.IsTrue(ui.IsOpen, "OrderBoardUI must open cleanly.");

            var emptyLabel = FindChildComponent<TextMeshProUGUI>(ui.transform, "EmptyLabel");
            Assert.IsNotNull(emptyLabel, "EmptyLabel must exist on empty order row.");
            Assert.AreEqual(
                "Place creatures on habitats to unlock customer orders",
                emptyLabel.text,
                "TC-20-02: OrderBoardUI with 0 producing biomes must show unlock hint.");
        }

        [UnityTest]
        public IEnumerator TC_20_03_OrderBoardUI_ShortItemShowsNotEnough_PlayMode()
        {
            Spawn<GameTimeRuntime>("TestGameTime");
            var inventory = Spawn<ResourceInventory>("TestInventory");
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 50);
            var board = Spawn<OrderBoardSystem>("TestOrderBoard");
            var ui = SpawnOnCanvas<OrderBoardUI>("TestOrderBoardUI");
            yield return null;

            OrderTemplate[] templates = Resources.LoadAll<OrderTemplate>(string.Empty);
            Assert.IsNotNull(templates, "Orders Resources must load.");
            Assert.Greater(templates.Length, 0, "At least one OrderTemplate must exist in Resources.");

            OrderTemplate picked = templates[0];
            ResourceData reqResource = null;
            string reqResourceId = null;
            foreach (OrderTemplate t in templates)
            {
                if (t != null && t.requirements != null && t.requirements.Count > 0 && t.requirements[0]?.resource != null)
                {
                    picked = t;
                    reqResource = t.requirements[0].resource;
                    reqResourceId = reqResource.resourceID;
                    break;
                }
            }
            Assert.IsNotNull(reqResource, "Selected OrderTemplate must define a valid resource.");
            Assert.IsFalse(string.IsNullOrEmpty(reqResourceId), "Selected OrderTemplate must define a valid resourceID.");

            int requiredAmount = 5;
            inventory.Add(reqResource, 4); // Short by 1 unit

            EconomySaveSystem.Instance.OpenOrders.Clear();
            EconomySaveSystem.Instance.OpenOrders.Add(new ActiveOrder
            {
                orderId = "ui_test_order_01",
                templateId = picked.templateId,
                slot = 0,
                rewardCoins = 25,
                createdAtUtc = DateTime.UtcNow.ToString("O"),
                requirements = new List<ResourceStack>
                {
                    new ResourceStack { resourceId = reqResourceId, amount = requiredAmount }
                }
            });

            ui.Open();
            yield return null;

            var deliverBtn = FindChildComponent<Button>(ui.transform, "DeliverBtn");
            Assert.IsNotNull(deliverBtn, "DeliverBtn must exist.");
            var deliverLbl = deliverBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            Assert.IsNotNull(deliverLbl, "DeliverBtn must have a TMP label.");

            Assert.IsFalse(deliverBtn.interactable, "TC-20-03: DeliverBtn must be disabled when item is short.");
            Assert.AreEqual("Not enough", deliverLbl.text, "TC-20-03: DeliverBtn must read 'Not enough'.");

            deliverBtn.onClick.Invoke();
            Assert.AreEqual(4, inventory.GetAmount(reqResourceId), "Inventory must remain unchanged.");
            Assert.AreEqual(50, wallet.Balance, "Coins must remain unchanged.");
        }

        // =========================================================
        // WF-07 (TC-07-03 + Register client validation): AuthScreen guards without network calls
        // =========================================================
        [UnityTest]
        public IEnumerator TC_07_03_AuthScreen_ClientValidationGuards_PlayMode()
        {
            var auth = Spawn<AuthScreen>("TestAuthScreen");
            yield return null;

            var usernameField = FindChildComponent<TMP_InputField>(auth.transform, "Username Field");
            var passwordField = FindChildComponent<TMP_InputField>(auth.transform, "Password Field");
            var confirmField = FindChildComponent<TMP_InputField>(auth.transform, "Confirm password Field");
            var submitBtn = FindChildComponent<Button>(auth.transform, "Submit Button");
            var registerTab = FindChildComponent<Button>(auth.transform, "Register Button");
            var msgText = GetPrivateField<TMP_Text>(auth, "messageText");

            Assert.IsNotNull(usernameField, "Username Field must exist.");
            Assert.IsNotNull(passwordField, "Password Field must exist.");
            Assert.IsNotNull(confirmField, "Confirm password Field must exist.");
            Assert.IsNotNull(submitBtn, "Submit Button must exist.");
            Assert.IsNotNull(registerTab, "Register Button must exist.");
            Assert.IsNotNull(msgText, "AuthScreen messageText must exist.");

            // Login validation (TC-07-03)
            usernameField.text = "";
            passwordField.text = "";
            submitBtn.onClick.Invoke();
            Assert.AreEqual("Enter your username.", msgText.text, "TC-07-03: Empty username must prompt locally.");

            usernameField.text = "tester_01";
            passwordField.text = "";
            submitBtn.onClick.Invoke();
            Assert.AreEqual("Enter your password.", msgText.text, "TC-07-03: Empty password must prompt locally.");

            // Register client validation (no HTTP sent)
            registerTab.onClick.Invoke();
            usernameField.text = "ab";
            passwordField.text = "12345678";
            confirmField.text = "12345678";
            submitBtn.onClick.Invoke();
            Assert.AreEqual(
                "Usernames must be 3–20 characters, using only letters, numbers and underscores.",
                msgText.text,
                "Register tab must validate username length locally.");

            usernameField.text = "tester_01";
            passwordField.text = "short7";
            confirmField.text = "short7";
            submitBtn.onClick.Invoke();
            Assert.AreEqual(
                "Passwords must be at least 8 characters.",
                msgText.text,
                "Register tab must validate minimum password length locally.");

            passwordField.text = "password123";
            confirmField.text = "password456";
            submitBtn.onClick.Invoke();
            Assert.AreEqual(
                "The passwords don't match.",
                msgText.text,
                "Register tab must validate password confirmation locally.");
        }

        // =========================================================
        // WF-08 (TC-08-02): MainMenuController New Game KEEP WORLD cancels dialog safely
        // =========================================================
        [UnityTest]
        public IEnumerator TC_08_02_MainMenuController_KeepWorldCancelsNewGameDialog_PlayMode()
        {
            var backup = BackupPrefs(
                "LumiWorld.Auth.Token",
                "LumiWorld.Auth.PlayerId",
                "LumiWorld.Auth.Username",
                "LumiWorld.Auth.DisplayName",
                "LumiWorld.Auth.ExpiresAt");

            try
            {
                AuthSession.Save(new AuthResponse
                {
                    accessToken = "playmode_test_token",
                    playerId = "pm_ui_player",
                    username = "pm_ui_tester",
                    displayName = "PM UI Tester",
                    expiresAt = DateTimeOffset.UtcNow.AddHours(1).ToString("O")
                });

                var menu = SpawnOnCanvas<MainMenuController>("TestMainMenu");
                yield return null;

                menu.OnNewGame();
                yield return null;

                Assert.IsTrue(GameDialogUI.IsAnyOpen, "TC-08-02: Confirmation dialog must open for New Game.");
                ClickGameDialogButton("CancelBtn");
                yield return null;

                Assert.IsFalse(GameDialogUI.IsAnyOpen, "TC-08-02: Clicking KEEP WORLD (CancelBtn) must close dialog.");
            }
            finally
            {
                RestorePrefs(backup, Array.Empty<string>());
            }
        }

        // =========================================================
        // WF-05 (TC-05-04, TC-05-07, TC-05-11): CreationLabUI Coins & Ad UI guards
        // =========================================================
        private (CurrencyWallet wallet, BreedingManager mgr, CreationLabUI ui, CardData pA, CardData pB, BreedingRecipe recipe) CreateLabHarness(int startCoins)
        {
            var clusterMgr = Spawn<SettlementClusterManager>("TestClusterMgr");
            RegisterTestBuildingCluster(
                clusterMgr,
                new HexCoordinates(1, 0),
                clusterId: 2,
                BuildingRules.BreedingTowerTypeId,
                BuildingRules.BreedingTowerDisplayName,
                BuildingFunctionKind.Breeding,
                level: 1,
                BuildingRules.BreedingTowerMaxLevel,
                "test_breeding_tower");

            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, startCoins);
            var mgr = Spawn<BreedingManager>("TestBreedingMgr");
            var ui = SpawnOnCanvas<CreationLabUI>("TestCreationLabUI");

            var pA = ScriptableObject.CreateInstance<CardData>();
            pA.cardID = "creature_deer"; pA.cardName = "Bramblet";
            var pB = ScriptableObject.CreateInstance<CardData>();
            pB.cardID = "creature_caterpillar"; pB.cardName = "Petaluff";
            var child = ScriptableObject.CreateInstance<CardData>();
            child.cardID = "creature_braluff"; child.cardName = "Braluff";
            createdAssets.Add(pA);
            createdAssets.Add(pB);
            createdAssets.Add(child);

            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>();
            recipe.name = "Test_Bramblet_Petaluff_UI";
            recipe.parentA = pA;
            recipe.parentB = pB;
            recipe.offspring = child;
            recipe.incubationSeconds = 3600f;
            recipe.feeCoins = 40;
            createdAssets.Add(recipe);
            mgr.SetRecipes(new[] { recipe });

            return (wallet, mgr, ui, pA, pB, recipe);
        }

        [UnityTest]
        public IEnumerator TC_05_04_07_CreationLabUI_InsufficientCoinsDialogs_PlayMode()
        {
            var (wallet, mgr, ui, pA, pB, recipe) = CreateLabHarness(startCoins: 30);
            yield return null;

            // TC-05-04: Confirm breed with 30 Coins (< 40 fee) shows notice & leaves balance unchanged
            SetPrivateField(ui, "activeChamberIndex", 0);
            SetPrivateField(ui, "selectedParentA", pA);
            SetPrivateField(ui, "selectedParentB", pB);
            SetPrivateField(ui, "activeRecipe", recipe);

            var btnConfirm = GetPrivateField<Button>(ui, "btnConfirmBreed");
            Assert.IsNotNull(btnConfirm, "btnConfirmBreed must exist.");
            btnConfirm.onClick.Invoke();
            yield return null;

            Assert.IsTrue(GameDialogUI.IsAnyOpen, "TC-05-04: Insufficient coins must show GameDialogUI notice.");
            Assert.AreEqual(
                "Not enough coins! You need 40 Coins to start breeding.",
                GetGameDialogMessage(),
                "TC-05-04: Notice text must match fee requirement.");
            Assert.AreEqual(30, wallet.Balance, "Wallet balance must remain 30.");

            ClickGameDialogButton("OkBtn");
            yield return null;

            // TC-05-07: Speed up with Coins when balance < 300 shows notice & preserves progress
            SetWalletBalance(wallet, 100);
            Assert.IsTrue(mgr.StartBreeding(0, pA, pB, recipe), "Chamber 0 must start incubating.");
            float progressBefore = mgr.GetChamber(0).progress;

            var btnSpeedCoins = GetPrivateField<Button>(ui, "btnSpeedUpCoins");
            Assert.IsNotNull(btnSpeedCoins, "btnSpeedUpCoins must exist.");
            btnSpeedCoins.onClick.Invoke();
            yield return null;

            Assert.IsTrue(GameDialogUI.IsAnyOpen, "TC-05-07: Insufficient Coins speed-up must show GameDialogUI notice.");
            Assert.AreEqual(
                "Not enough coins! Need 300 Coins to speed up.",
                GetGameDialogMessage(),
                "TC-05-07: Speed-up notice text must match 300 Coins.");
            Assert.AreEqual(100, wallet.Balance, "Wallet balance must remain 100.");
            Assert.AreEqual(progressBefore, mgr.GetChamber(0).progress, 0.0001f, "Progress must remain unchanged.");
        }

        [UnityTest]
        public IEnumerator TC_05_11_CreationLabUI_EarlyAdCancelAndDailyLimit_PlayMode()
        {
            const string dateKey = "LumiWorld_BreedingAd_Date";
            const string countKey = "LumiWorld_BreedingAd_Count";
            var backup = BackupPrefs(dateKey, countKey);

            try
            {
                PlayerPrefs.DeleteKey(dateKey);
                PlayerPrefs.DeleteKey(countKey);
                PlayerPrefs.Save();

                var (_, mgr, ui, pA, pB, recipe) = CreateLabHarness(startCoins: 500);
                yield return null;

                Assert.IsTrue(mgr.StartBreeding(0, pA, pB, recipe), "Chamber 0 must start incubating.");
                SetPrivateField(ui, "activeChamberIndex", 0);

                var btnAd = GetPrivateField<Button>(ui, "btnSpeedUpAd");
                var btnAdClose = GetPrivateField<Button>(ui, "btnAdCloseEarly");
                var adOverlay = GetPrivateField<GameObject>(ui, "adOverlay");
                Assert.IsNotNull(btnAd, "btnSpeedUpAd must exist.");
                Assert.IsNotNull(btnAdClose, "btnAdCloseEarly must exist.");
                Assert.IsNotNull(adOverlay, "adOverlay must exist.");

                // Start ad & close early
                btnAd.onClick.Invoke();
                yield return null;
                Assert.IsTrue(adOverlay.activeSelf, "adOverlay must open when starting ad.");

                btnAdClose.onClick.Invoke();
                yield return null;
                Assert.IsFalse(adOverlay.activeSelf, "adOverlay must close when cancelled early.");
                Assert.IsTrue(GameDialogUI.IsAnyOpen, "TC-05-11: Early ad cancel must open GameDialogUI notice.");
                Assert.AreEqual(
                    "Ad cancelled. Watch full 20s video to claim reward.",
                    GetGameDialogMessage(),
                    "TC-05-11: Early close notice must match.");

                ClickGameDialogButton("OkBtn");
                yield return null;

                // Simulate 2/2 daily ad views already used today -> 3rd attempt blocked
                PlayerPrefs.SetString(dateKey, DateTime.Now.ToString("yyyy-MM-dd"));
                PlayerPrefs.SetInt(countKey, 2);
                PlayerPrefs.Save();

                btnAd.onClick.Invoke();
                yield return null;
                Assert.IsFalse(adOverlay.activeSelf, "TC-05-11: Daily limit must prevent opening adOverlay.");
                Assert.IsTrue(GameDialogUI.IsAnyOpen, "TC-05-11: Daily limit must show GameDialogUI notice.");
                Assert.AreEqual(
                    "Daily video limit reached (2/2 views per day). Come back tomorrow!",
                    GetGameDialogMessage(),
                    "TC-05-11: Daily limit message must match.");
            }
            finally
            {
                RestorePrefs(backup, new[] { countKey });
            }
        }

        // =========================================================
        // WF-18 (TC-18-02, TC-18-03, TC-18-04, TC-18-07): AutoFeedUI slot & visit guards
        // =========================================================
        [UnityTest]
        public IEnumerator TC_18_02_03_04_07_AutoFeedUI_SlotGuardsAndVisitBlock_PlayMode()
        {
            const string foodId = "resource.leafwood.raspberries";

            Spawn<GameTimeRuntime>("TestGameTime");
            var inventory = Spawn<ResourceInventory>("TestInventory");
            Spawn<CurrencyWallet>("TestWallet");

            // Load real project catalog so HabitatRuntimeManager & ResourceProductionRuntime start cleanly with FoodTypes
            string[] catalogGuids = AssetDatabase.FindAssets("t:ResourceProductionCatalog");
            Assert.Greater(catalogGuids.Length, 0, "A ResourceProductionCatalog asset must exist in project.");
            var catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
            Assert.IsNotNull(catalog, "ResourceProductionCatalog asset must load.");

            var prodGo = new GameObject("TestProductionHost");
            spawned.Add(prodGo);
            var habMgr = prodGo.AddComponent<HabitatRuntimeManager>();
            SetPrivateField(habMgr, "catalog", catalog);
            var prodRuntime = prodGo.AddComponent<ResourceProductionRuntime>();
            SetPrivateField(prodRuntime, "habitatManager", habMgr);
            SetPrivateField(prodRuntime, "inventory", inventory);

            // Register an operational Lv.2 Granary Post cluster (2 unlocked slots) at (0,0)
            var clusterMgr = Spawn<SettlementClusterManager>("TestClusterMgr");
            RegisterTestBuildingCluster(
                clusterMgr,
                new HexCoordinates(0, 0),
                clusterId: 1,
                BuildingRules.GranaryPostTypeId,
                BuildingRules.GranaryPostDisplayName,
                BuildingFunctionKind.AutoFeeding,
                level: 2,
                BuildingRules.GranaryPostMaxLevel,
                "test_granary_cluster");

            ResourceData foodRes = ResourceCatalog.Find(foodId);
            if (foodRes == null)
            {
                foodRes = ScriptableObject.CreateInstance<ResourceData>();
                foodRes.resourceID = foodId;
                foodRes.resourceName = "Raspberries";
                createdAssets.Add(foodRes);
            }
            inventory.Add(foodRes, 30);

            var autoFeedUI = SpawnOnCanvas<AutoFeedUI>("TestAutoFeedUI");
            yield return null;
            yield return null; // Allow ResourceProductionRuntime LateUpdate to populate simulation.FoodRules

            try
            {
                for (int s = 0; s < 3; s++)
                {
                    autoFeedUI.ClearClusterSlot("test_granary_cluster", s);
                }

                autoFeedUI.OpenForCluster("test_granary_cluster");
                yield return null;
                Assert.IsTrue(autoFeedUI.IsOpen, "AutoFeedUI must open for test_granary_cluster.");

                var foodRowBtn = FindChildComponent<Button>(autoFeedUI.transform, "FoodRow_" + foodId);
                Assert.IsNotNull(foodRowBtn, $"FoodRow_{foodId} button must render for stocked food.");
                foodRowBtn.onClick.Invoke();

                // Assign food to Slot 0 via UI button
                var slot0Root = FindChildComponent<RectTransform>(autoFeedUI.transform, "AssignedSlot_0");
                var slot1Root = FindChildComponent<RectTransform>(autoFeedUI.transform, "AssignedSlot_1");
                Assert.IsNotNull(slot0Root, "AssignedSlot_0 must exist.");
                Assert.IsNotNull(slot1Root, "AssignedSlot_1 must exist.");

                var slot0AssignBtn = FindChildComponent<Button>(slot0Root, "AddFoodBtn");
                var slot1AssignBtn = FindChildComponent<Button>(slot1Root, "AddFoodBtn");
                var feedbackTxt = FindChildComponent<TextMeshProUGUI>(autoFeedUI.transform, "FeedbackNotify");
                var applyBtn = FindChildComponent<Button>(autoFeedUI.transform, "ApplySetupBtn");
                Assert.IsNotNull(slot0AssignBtn);
                Assert.IsNotNull(slot1AssignBtn);
                Assert.IsNotNull(feedbackTxt);
                Assert.IsNotNull(applyBtn);

                slot0AssignBtn.onClick.Invoke();
                Assert.IsTrue(autoFeedUI.HasUnsavedChanges(), "Assigning slot 0 must mark draft changes.");

                // TC-18-02: Trying to assign same food to slot 1 via UI must reject duplicate
                slot1AssignBtn.onClick.Invoke();
                Assert.AreEqual(
                    "This food already has a slot. Select another food.",
                    feedbackTxt.text,
                    "TC-18-02: Duplicate food assignment in slot 1 must be rejected.");

                // TC-18-04: Save setup when biome has 0 residents
                applyBtn.onClick.Invoke();
                Assert.IsTrue(
                    feedbackTxt.text.StartsWith("Saved setup (no biome residents within ", StringComparison.Ordinal),
                    $"TC-18-04: Expected empty-biome feedback, got '{feedbackTxt.text}'.");

                // TC-18-03: Assign out-of-stock food
                bool outOfStockOk = autoFeedUI.SetClusterSlot("test_granary_cluster", 1, "resource.wildmeadow.acorns", 10, out string oosMsg);
                Assert.IsFalse(outOfStockOk, "TC-18-03: Assigning 0-stock food must fail.");
                Assert.AreEqual("Out of stock in Inventory.", oosMsg);

                // TC-18-07: Visit mode blocks editing & auto-feed execution
                WorldLaunch.OpenVisit("visit_owner_01");
                bool visitAssignOk = autoFeedUI.SetClusterSlot("test_granary_cluster", 0, foodId, 5, out string visitMsg);
                Assert.IsFalse(visitAssignOk, "TC-18-07: Visit mode must refuse Auto-Feed slot changes.");
                Assert.AreEqual("Cannot edit on visiting island.", visitMsg);

                int fedDuringVisit = autoFeedUI.TriggerClusterFeedingNow("test_granary_cluster", out _, out _);
                Assert.AreEqual(0, fedDuringVisit, "TC-18-07: Visit mode must run 0 automatic feeding.");
            }
            finally
            {
                WorldLaunch.OpenOwn("playmode_ui_tester");
                for (int s = 0; s < 3; s++)
                {
                    autoFeedUI.ClearClusterSlot("test_granary_cluster", s);
                }
            }
        }
    }
}
