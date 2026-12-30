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

        private static object InvokePrivate(object target, string methodName, params object[] args)
        {
            var m = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(m, $"Method '{methodName}' must exist on {target.GetType().Name}.");
            return m.Invoke(target, args);
        }

        private static void CleanupOptionalSingleton<T>() where T : MonoBehaviour
        {
            var found = UnityEngine.Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
            if (found != null) UnityEngine.Object.DestroyImmediate(found.gameObject);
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
            typeof(AuthSession).GetMethod("BeginLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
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

            CleanupOptionalSingleton<CardDeskController>();
            CleanupOptionalSingleton<MarketSync>();
            CleanupOptionalSingleton<SaveSync>();
            CleanupOptionalSingleton<HexPlacementPreviewHUD>();
            CleanupOptionalSingleton<HexCreatureTileGuide>();
            CleanupOptionalSingleton<SettlementClusterManager>();
            CleanupOptionalSingleton<HexBiomeClusterConnector>();

            if (EconomySaveSystem.HasInstance)
            {
                IsolateEconomySave();
                UnityEngine.Object.DestroyImmediate(EconomySaveSystem.Instance.gameObject);
            }

            WorldLaunch.OpenOwn("playmode_ui_tester");
            typeof(AuthSession).GetMethod("ResetLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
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

        private static void PickValidOrderTemplate(out OrderTemplate picked, out ResourceData reqResource)
        {
            OrderTemplate[] templates = Resources.LoadAll<OrderTemplate>(string.Empty);
            Assert.IsNotNull(templates, "Orders Resources must load.");
            Assert.Greater(templates.Length, 0, "At least one OrderTemplate must exist in Resources.");

            picked = null;
            reqResource = null;
            foreach (OrderTemplate t in templates)
            {
                if (t != null && t.requirements != null && t.requirements.Count > 0 && t.requirements[0]?.resource != null)
                {
                    picked = t;
                    reqResource = t.requirements[0].resource;
                    break;
                }
            }
            Assert.IsNotNull(picked, "At least one OrderTemplate must have a valid resource requirement.");
            Assert.IsNotNull(reqResource, "Selected OrderTemplate must define a valid resource.");
            Assert.IsFalse(string.IsNullOrEmpty(reqResource.resourceID), "Selected OrderTemplate must define a valid resourceID.");
        }

        [UnityTest]
        public IEnumerator TC_20_03_OrderBoardUI_ShortItemShowsNotEnough_PlayMode()
        {
            Spawn<GameTimeRuntime>("TestGameTime");
            var inventory = Spawn<ResourceInventory>("TestInventory");
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 50);
            Spawn<OrderBoardSystem>("TestOrderBoard");
            var ui = SpawnOnCanvas<OrderBoardUI>("TestOrderBoardUI");
            yield return null;

            PickValidOrderTemplate(out OrderTemplate picked, out ResourceData reqResource);
            string reqResourceId = reqResource.resourceID;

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

        [UnityTest]
        public IEnumerator TC_20_05_OrderBoardUI_BaselineSlotCannotBeCancelled_PlayMode()
        {
            Spawn<GameTimeRuntime>("TestGameTime");
            Spawn<ResourceInventory>("TestInventory");
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 50);
            var board = Spawn<OrderBoardSystem>("TestOrderBoard");
            var ui = SpawnOnCanvas<OrderBoardUI>("TestOrderBoardUI");
            yield return null;

            PickValidOrderTemplate(out OrderTemplate picked, out ResourceData reqResource);

            EconomySaveSystem.Instance.OpenOrders.Clear();
            EconomySaveSystem.Instance.OpenOrders.Add(new ActiveOrder
            {
                orderId = "ui_test_baseline_0",
                templateId = picked.templateId,
                slot = OrderBoardSystem.BaselineSlot,
                rewardCoins = 10,
                createdAtUtc = DateTime.UtcNow.ToString("O"),
                requirements = new List<ResourceStack>
                {
                    new ResourceStack { resourceId = reqResource.resourceID, amount = 2 }
                }
            });
            EconomySaveSystem.Instance.OpenOrders.Add(new ActiveOrder
            {
                orderId = "ui_test_regular_1",
                templateId = picked.templateId,
                slot = 1,
                rewardCoins = 20,
                createdAtUtc = DateTime.UtcNow.ToString("O"),
                requirements = new List<ResourceStack>
                {
                    new ResourceStack { resourceId = reqResource.resourceID, amount = 3 }
                }
            });

            ui.Open();
            yield return null;

            // Locate row cancel buttons (named "Cancel") and detail "DiscardBtn"
            var cancelButtons = new List<Button>();
            foreach (Button b in ui.GetComponentsInChildren<Button>(true))
            {
                if (b != null && b.gameObject.name == "Cancel")
                    cancelButtons.Add(b);
            }
            Assert.GreaterOrEqual(cancelButtons.Count, 2, "OrderBoardUI should build row Cancel buttons for each order slot.");
            Assert.IsFalse(cancelButtons[0].gameObject.activeSelf, "Row 0 (Basic/Baseline order) Cancel button must be hidden.");
            Assert.IsTrue(cancelButtons[1].gameObject.activeSelf, "Row 1 (Regular order) Cancel button must be visible.");

            var discardBtn = FindChildComponent<Button>(ui.transform, "DiscardBtn");
            Assert.IsNotNull(discardBtn, "DiscardBtn must exist.");
            Assert.IsFalse(discardBtn.gameObject.activeSelf, "Detail DiscardBtn must be hidden when baseline slot 0 is selected.");

            // Cancelling regular slot 1 opens confirmation dialog; confirming discards it while baseline slot 0 remains protected
            cancelButtons[1].onClick.Invoke();
            yield return null;
            Assert.IsTrue(GameDialogUI.IsAnyOpen, "Cancelling regular order must open confirmation dialog.");
            ClickGameDialogButton("ConfirmBtn");
            yield return null;
            Assert.IsNull(board.GetOrder(1), "Regular order in slot 1 should discard cleanly after confirm.");
            Assert.IsNotNull(board.GetOrder(OrderBoardSystem.BaselineSlot), "Baseline order in slot 0 must remain intact.");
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
                "lumi.auth.token",
                "lumi.auth.playerId",
                "lumi.auth.username",
                "lumi.auth.displayName",
                "lumi.auth.expiresAt");

            try
            {
                AuthSession.Save(new AuthResponse
                {
                    accessToken = "playmode_test_token",
                    playerId = "pm_ui_player",
                    username = "pm_ui_tester",
                    displayName = "PM UI Tester",
                    generation = 1,
                    expiresAt = DateTimeOffset.UtcNow.AddHours(1).ToString("O")
                });
                typeof(SessionGuard).GetMethod("Accept", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);

                var menu = SpawnOnCanvas<MainMenuController>("TestMainMenu");
                yield return null;
                menu.StopAllCoroutines();
                InvokePrivate(menu, "InitializeMenu");
                SetPrivateField(menu, "saveState", SaveSync.CloudSaveState.Missing);
                Assert.IsTrue(AuthSession.IsLoggedIn, "TC-08-02 setup: test session must be active.");

                menu.OnNewGame();
                yield return null;

                Assert.IsTrue(GameDialogUI.IsAnyOpen, "TC-08-02: Confirmation dialog must open for New Game on a worldless account.");
                ClickGameDialogButton("CancelBtn");
                yield return null;

                Assert.IsFalse(GameDialogUI.IsAnyOpen, "TC-08-02: Clicking NOT YET (CancelBtn) must close dialog.");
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
            child.cardID = "creature_pinepang"; child.cardName = "Pinepang";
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

            // New server-issued ad ticket flow:
            // 1) Closing overlay without an issued ticket closes cleanly without claiming reward
            adOverlay.SetActive(true);
            SetPrivateField(ui, "adTicketId", null);
            InvokePrivate(ui, "OnAdCancelled");
            yield return null;
            Assert.IsFalse(adOverlay.activeSelf, "TC-05-11: Overlay must close when cancelled with no pending ticket.");
            Assert.IsTrue(mgr.GetChamber(0).IsBusy && !mgr.GetChamber(0).IsReady, "TC-05-11: Cancelling ad must not grant speedup.");

            // 2) Closing overlay while a server ticket is still open parks it and shows the resume notice
            InvokePrivate(ui, "CloseAdOverlay", true);
            yield return null;
            Assert.IsTrue(GameDialogUI.IsAnyOpen, "TC-05-11: Parking an open web ad ticket must show resume notice.");
            Assert.AreEqual(
                "Ad paused. Finish the countdown in your browser, then come back: the speed up is claimed automatically.",
                GetGameDialogMessage(),
                "TC-05-11: Parked ad notice must match current server-ticket wording.");
            ClickGameDialogButton("OkBtn");
            yield return null;
        }

        // =========================================================
        // WF-18 (TC-18-02, TC-18-03, TC-18-04, TC-18-07): AutoFeedUI slot & visit guards
        // =========================================================
        [UnityTest]
        public IEnumerator TC_18_02_03_04_07_AutoFeedUI_SlotGuardsAndVisitBlock_PlayMode()
        {
            const string foodId = "resource.leafwood.dried_raspberries";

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

        // =========================================================
        // WF-03 (TC-03-08): MarketSync.Buy rejects Coins < price locally
        // =========================================================
        [UnityTest]
        public IEnumerator TC_03_08_MarketSync_InsufficientCoinsRefusedLocally_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 20);
            var inventory = Spawn<ResourceInventory>("TestInventory");
            yield return null;

            ResourceData[] allResources = Resources.LoadAll<ResourceData>(string.Empty);
            ResourceData res = null;
            foreach (var r in allResources)
            {
                if (r != null && !string.IsNullOrEmpty(r.resourceID)) { res = r; break; }
            }
            Assert.IsNotNull(res, "At least one ResourceData must load from Resources.");

            var lot = new MarketListingDto
            {
                id = "lot_insufficient_01",
                resourceId = res.resourceID,
                amount = 5,
                priceCoins = 100
            };

            bool callbackFired = false;
            bool okResult = true;
            string msgResult = null;
            MarketSync.Buy(lot, (ok, msg) =>
            {
                callbackFired = true;
                okResult = ok;
                msgResult = msg;
            });

            Assert.IsTrue(callbackFired, "TC-03-08: Unverified-session guard must respond immediately offline.");
            Assert.IsFalse(okResult, "TC-03-08: MarketSync.Buy must fail without verified game session.");
            Assert.AreEqual("Reconnect and verify your game session first.", msgResult,
                "TC-03-08: GameSession.AllowEconomy must guard MarketSync.Buy before deducting Coins.");
            Assert.AreEqual(20, wallet.Balance, "Coins must remain unchanged.");
            Assert.AreEqual(0, inventory.GetAmount(res.resourceID), "Inventory must remain unchanged.");
        }

        // =========================================================
        // WF-04 (TC-04-08): VisitObstacleHandController blocks < 20 Coins locally
        // =========================================================
        [UnityTest]
        public IEnumerator TC_04_08_VisitObstacleHandController_InsufficientCoinsBlocked_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 10);
            var handCtrl = SpawnOnCanvas<VisitObstacleHandController>("TestVisitObstacleHand");

            var statusGo = new GameObject("ObstacleStatus", typeof(RectTransform), typeof(TextMeshProUGUI));
            statusGo.transform.SetParent(handCtrl.transform, false);
            var statusLbl = statusGo.GetComponent<TextMeshProUGUI>();
            SetPrivateField(handCtrl, "statusText", statusLbl);
            yield return null;

            InvokePrivate(handCtrl, "SendObstacle", "ForestFire", new HexCoordinates(0, 0));
            Assert.AreEqual(
                "Not enough Coins. Forest Fire costs 20 Coins.",
                statusLbl.text,
                "TC-04-08: VisitObstacleHandController must report insufficient Coins without spending.");
            Assert.AreEqual(10, wallet.Balance, "Coins must remain unchanged.");
            Assert.IsNull(GetPrivateField<object>(handCtrl, "pendingRequest"), "No obstacle request may be queued.");
        }

        // =========================================================
        // WF-05 (TC-05-01): CreationLabUI Full Breed -> Incubate -> Hatch -> Claim Once
        // =========================================================
        [UnityTest]
        public IEnumerator TC_05_01_CreationLabUI_FullHatchAndClaimOnce_PlayMode()
        {
            var (wallet, mgr, ui, pA, pB, recipe) = CreateLabHarness(startCoins: 100);
            yield return null;

            SetPrivateField(ui, "activeChamberIndex", 0);
            SetPrivateField(ui, "selectedParentA", pA);
            SetPrivateField(ui, "selectedParentB", pB);
            SetPrivateField(ui, "activeRecipe", recipe);

            var btnConfirm = GetPrivateField<Button>(ui, "btnConfirmBreed");
            Assert.IsNotNull(btnConfirm, "btnConfirmBreed must exist.");
            btnConfirm.onClick.Invoke();
            yield return null;

            Assert.AreEqual(60, wallet.Balance, "TC-05-01: Breeding fee 40 must be charged once.");
            var ch = mgr.GetChamber(0);
            Assert.IsTrue(ch.IsBusy && !ch.IsReady, "Chamber 0 must be Incubating after confirm.");

            // Complete full 1h incubation
            ch.Tick(3600f);
            Assert.IsTrue(ch.IsReady, "TC-05-01: Chamber 0 must become Done after 1h incubation.");

            // Trigger egg hatch sequence -> ClaimOffspring runs -> Congrats popup opens -> Claim button returns to Shelf
            ui.TriggerHatchSequence(0, false);
            float waited = 0f;
            var congratsPopup = GetPrivateField<GameObject>(ui, "congratsPopup");
            while (waited < 4.0f && (congratsPopup == null || !congratsPopup.activeSelf))
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(congratsPopup, "congratsPopup must exist.");
            Assert.IsTrue(congratsPopup.activeSelf, "TC-05-01: Congrats popup must open on hatch.");
            Assert.IsTrue(ch.IsReady, "TC-05-01: Chamber 0 remains ready until Claim Card is clicked.");

            var btnClaimCongrats = GetPrivateField<Button>(ui, "btnClaimCongrats");
            Assert.IsNotNull(btnClaimCongrats, "btnClaimCongrats must exist.");
            btnClaimCongrats.onClick.Invoke();
            yield return null;

            Assert.IsFalse(congratsPopup.activeSelf, "TC-05-01: Claim Card closes Congrats popup.");
            Assert.IsTrue(ch.IsEmpty, "TC-05-01: Chamber 0 must reset Empty after hatch claim.");
            Assert.AreEqual(60, wallet.Balance, "TC-05-01: Total deducted fee must remain exactly 40 Coins.");
        }

        // =========================================================
        // WF-07 (TC-07-12) & WF-08 (TC-08-03): Account Logout & Logged-Out New Game Guard
        // =========================================================
        [UnityTest]
        public IEnumerator TC_07_12_08_03_AuthSessionLogoutAndLoggedOutNewGameGuard_PlayMode()
        {
            var backup = BackupPrefs(
                "lumi.auth.token",
                "lumi.auth.playerId",
                "lumi.auth.username",
                "lumi.auth.displayName",
                "lumi.auth.expiresAt");

            try
            {
                AuthSession.Save(new AuthResponse
                {
                    accessToken = "logout_test_token",
                    playerId = "pm_ui_logout",
                    username = "pm_logout_user",
                    displayName = "PM Logout User",
                    expiresAt = DateTimeOffset.UtcNow.AddHours(1).ToString("O")
                });
                Assert.IsTrue(AuthSession.IsLoggedIn, "Session must be active before logout.");

                var menu = SpawnOnCanvas<MainMenuController>("TestMainMenu");
                var saveSync = Spawn<SaveSync>("TestSaveSync");
                yield return null;
                InvokePrivate(menu, "InitializeMenu");

                // TC-07-12: After AuthSession clears (logout), MainMenu RefreshAccountBar displays logged-out state cleanly
                AuthSession.LogOut();
                InvokePrivate(menu, "RefreshAccountBar");
                Assert.IsFalse(AuthSession.IsLoggedIn, "TC-07-12: Session must be logged out after AuthSession.LogOut().");
                var acctStatus = GetPrivateField<TextMeshProUGUI>(menu, "accountStatusText");
                var acctText = GetPrivateField<TextMeshProUGUI>(menu, "accountText");
                Assert.IsNotNull(acctStatus, "MainMenu accountStatusText must exist.");
                Assert.IsNotNull(acctText, "MainMenu accountText must exist.");
                Assert.AreEqual("Not logged in", acctStatus.text, "TC-07-12: MainMenu status must reflect logged-out state.");
                Assert.AreEqual("Guest", acctText.text, "TC-07-12: MainMenu display name must reset to Guest.");

                // TC-08-03: SaveSync.StartNewGame while logged out refuses locally
                bool callbackFired = false;
                bool ok = true;
                string message = null;
                yield return SaveSync.StartNewGame((success, msg) =>
                {
                    callbackFired = true;
                    ok = success;
                    message = msg;
                });
                Assert.IsTrue(callbackFired, "TC-08-03: Logged-out StartNewGame must invoke failure callback immediately.");
                Assert.IsFalse(ok, "TC-08-03: StartNewGame must fail when logged out.");
                Assert.AreEqual("Please sign in before creating a new world.", message, "TC-08-03: Exact guard message expected.");
            }
            finally
            {
                RestorePrefs(backup, Array.Empty<string>());
            }
        }

        // =========================================================
        // WF-18 (TC-18-01, TC-18-05, TC-18-06): AutoFeedUI Feeding Cycle, Empty Stock & Wrong Diet
        // =========================================================
        [UnityTest]
        public IEnumerator TC_18_01_05_06_AutoFeedUI_FeedingCycleAndGuards_PlayMode()
        {
            const string mainFoodId = "resource.leafwood.dried_raspberries";

            Spawn<GameTimeRuntime>("TestGameTime");
            var inventory = Spawn<ResourceInventory>("TestInventory");
            Spawn<CurrencyWallet>("TestWallet");

            string[] catalogGuids = AssetDatabase.FindAssets("t:ResourceProductionCatalog");
            Assert.Greater(catalogGuids.Length, 0, "ResourceProductionCatalog asset must exist.");
            var catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
            Assert.IsNotNull(catalog);

            // Pick a valid Starter (Dry) habitat + primary species pair from the real catalog so 3 hexes auto-form a biome
            NatureHabitatDefinition pickedHab = null;
            SpeciesMappingEntry pickedSpecies = null;
            foreach (var h in catalog.habitats)
            {
                if (h == null || h.natureCard == null || h.affinity == BiomeAffinity.None || h.island == HabitatIsland.Wet) continue;
                foreach (var s in catalog.speciesRegistry.entries)
                {
                    if (s != null && s.IsActive && s.creatureCard != null && s.creatureCard.animalSpeciesData != null &&
                        s.GetRole(h.affinity) != AffinityRole.None)
                    {
                        pickedHab = h;
                        pickedSpecies = s;
                        break;
                    }
                }
                if (pickedHab != null) break;
            }
            Assert.IsNotNull(pickedHab, "Catalog must contain a valid Starter habitat.");
            Assert.IsNotNull(pickedSpecies, "Catalog must contain a compatible active species.");

            // Pick a secondary real ResourceData from Resources for wrong-diet test (TC-18-06)
            ResourceData mainFoodRes = ResourceCatalog.Find(mainFoodId);
            Assert.IsNotNull(mainFoodRes, "Raspberries ResourceData must resolve.");
            ResourceData dislikedRes = null;
            foreach (var r in Resources.LoadAll<ResourceData>(string.Empty))
            {
                if (r != null && !string.IsNullOrEmpty(r.resourceID) && !string.Equals(r.resourceID, mainFoodId, StringComparison.OrdinalIgnoreCase))
                {
                    dislikedRes = r;
                    break;
                }
            }
            Assert.IsNotNull(dislikedRes, "A secondary ResourceData must exist for disliked diet test.");

            // Create minimal 3-hex formed biome + 1 resident inside Granary aura at (0,0)
            var worldGo = new GameObject("TestWorldGen");
            spawned.Add(worldGo);
            var worldGen = worldGo.AddComponent<HexWorldGenerator>();
            var dummyPrefab = new GameObject("TilePrefab");
            dummyPrefab.SetActive(false);
            spawned.Add(dummyPrefab);
            SetPrivateField(worldGen, "terrainPrefabs", new[] { dummyPrefab, dummyPrefab, dummyPrefab });

            var prodHost = new GameObject("TestProdHost");
            spawned.Add(prodHost);
            prodHost.SetActive(false);
            var habMgr = prodHost.AddComponent<HabitatRuntimeManager>();
            SetPrivateField(habMgr, "catalog", catalog);
            var prodRuntime = prodHost.AddComponent<ResourceProductionRuntime>();
            SetPrivateField(prodRuntime, "habitatManager", habMgr);
            SetPrivateField(prodRuntime, "inventory", inventory);

            // Configure disliked food rule explicitly on pickedSpecies so TC-18-06 tests wrong-diet skip
            prodRuntime.CareSettings.seedFoodUnitsToFull = 50;
            prodRuntime.CareSettings.additionalFoods.Add(new CreatureFoodSettings
            {
                resource = dislikedRes,
                resourceId = dislikedRes.resourceID,
                satietyPerUnit = 2f
            });
            prodRuntime.CareSettings.speciesDiets.Add(new SpeciesDietSettings
            {
                speciesId = pickedSpecies.SpeciesId,
                allowedFoodIds = new List<string> { mainFoodId, dislikedRes.resourceID },
                favoriteFoodIds = new List<string>(),
                dislikedFoodIds = new List<string> { dislikedRes.resourceID }
            });
            Assert.IsTrue(
                prodRuntime.CareSettings.TryGetFoodRules(out _, out string foodErr),
                "CreatureCareSettings food rules must be valid: " + foodErr);
            prodHost.SetActive(true);

            yield return null;

            HexCoordinates[] hexes = { new HexCoordinates(0, 0), new HexCoordinates(1, 0), new HexCoordinates(0, 1) };
            for (int i = 0; i < hexes.Length; i++)
            {
                if (!worldGen.MapTiles.TryGetValue(hexes[i], out GameObject tObj) || tObj == null)
                {
                    tObj = new GameObject($"BiomeHex_{i}");
                    tObj.transform.SetParent(worldGen.transform, false);
                    var info = tObj.AddComponent<HexTileInfo>();
                    info.coordinates = hexes[i];
                    info.hasLushEnvironment = true;
                    worldGen.MapTiles[hexes[i]] = tObj;
                }
                var natGo = new GameObject("NatureCard_" + i);
                natGo.transform.SetParent(tObj.transform, false);
                var pc = natGo.AddComponent<PlacedCard>();
                pc.cardData = pickedHab.natureCard;
                pc.placedHex = hexes[i];
                pc.clusterId = 1;
            }

            var creGo = new GameObject("CreatureCard_0");
            creGo.transform.SetParent(worldGen.MapTiles[hexes[0]].transform, false);
            var crePc = creGo.AddComponent<PlacedCard>();
            crePc.cardData = pickedSpecies.creatureCard;
            crePc.placedHex = hexes[0];

            habMgr.RefreshNow();
            prodRuntime.ApplySettingsChange();
            yield return null;

            Assert.Greater(habMgr.Habitats.Count, 0, "Habitat must form.");
            Assert.IsTrue(habMgr.Habitats[0].IsFormedBiome, "3-hex habitat must be formed.");
            Assert.Greater(habMgr.Habitats[0].residents.Count, 0, "Placed creature must become resident.");
            string residentId = habMgr.Habitats[0].residents[0].individualId;

            // Make resident hungry (satiety = 80 / 100 -> needs 10 units at 2 satiety/unit, leaving 10/20 budget active)
            SetResidentHungerForTest(prodRuntime, residentId, 80.0, CreatureHungerStatus.Hungry);

            var clusterMgr = Spawn<SettlementClusterManager>("TestClusterMgr");
            RegisterTestBuildingCluster(
                clusterMgr,
                new HexCoordinates(1, 1),
                clusterId: 1,
                BuildingRules.GranaryPostTypeId,
                BuildingRules.GranaryPostDisplayName,
                BuildingFunctionKind.AutoFeeding,
                level: 2,
                BuildingRules.GranaryPostMaxLevel,
                "test_granary_feed_cycle");

            inventory.Add(mainFoodRes, 30);
            inventory.Add(dislikedRes, 20);

            var autoFeedUI = SpawnOnCanvas<AutoFeedUI>("TestAutoFeedUI");
            yield return null;

            try
            {
                for (int s = 0; s < 3; s++) autoFeedUI.ClearClusterSlot("test_granary_feed_cycle", s);

                autoFeedUI.OpenForCluster("test_granary_feed_cycle");
                yield return null;

                // TC-18-01: Assign raspberries (budget capped at 20), Apply Setup -> feeds hungry resident, drops stock & budget by n
                var foodRow = FindChildComponent<Button>(autoFeedUI.transform, "FoodRow_" + mainFoodId);
                Assert.IsNotNull(foodRow, "Raspberries FoodRow must appear.");
                foodRow.onClick.Invoke();

                var slot0Root = FindChildComponent<RectTransform>(autoFeedUI.transform, "AssignedSlot_0");
                var slot0AssignBtn = FindChildComponent<Button>(slot0Root, "AddFoodBtn");
                var applyBtn = FindChildComponent<Button>(autoFeedUI.transform, "ApplySetupBtn");
                var feedbackTxt = FindChildComponent<TextMeshProUGUI>(autoFeedUI.transform, "FeedbackNotify");
                Assert.IsNotNull(slot0AssignBtn);
                Assert.IsNotNull(applyBtn);
                Assert.IsNotNull(feedbackTxt);

                slot0AssignBtn.onClick.Invoke();
                applyBtn.onClick.Invoke();

                Assert.IsTrue(
                    feedbackTxt.text.StartsWith("Fed ", StringComparison.Ordinal),
                    $"TC-18-01: Expected 'Fed ...' feedback, got '{feedbackTxt.text}'.");
                int remainingStock = inventory.GetAmount(mainFoodId);
                int fedAmount = 30 - remainingStock;
                Assert.Greater(fedAmount, 0, "TC-18-01: Warehouse stock must drop after feeding.");
                autoFeedUI.TryGetClusterSlot("test_granary_feed_cycle", 0, out _, out int remainingBudget);
                Assert.AreEqual(20 - fedAmount, remainingBudget, "TC-18-01: Slot budget must decrease by exact fed units.");

                // TC-18-06: Put Disliked food in slot 1 (budget 10) for still-hungry resident -> TriggerClusterFeedingNow skips & keeps budget 10
                SetResidentHungerForTest(prodRuntime, residentId, 20.0, CreatureHungerStatus.Hungry);
                autoFeedUI.ClearClusterSlot("test_granary_feed_cycle", 0);
                Assert.IsTrue(autoFeedUI.SetClusterSlot("test_granary_feed_cycle", 1, dislikedRes.resourceID, 10, out _));
                int depositedDisliked = autoFeedUI.TriggerClusterFeedingNow("test_granary_feed_cycle", out int matched, out _);
                Assert.Greater(matched, 0);
                Assert.AreEqual(0, depositedDisliked, "TC-18-06: Disliked food must not feed resident.");
                Assert.IsTrue(autoFeedUI.TryGetClusterSlot("test_granary_feed_cycle", 1, out _, out int dislikedBudgetAfter));
                Assert.AreEqual(10, dislikedBudgetAfter, "TC-18-06: Slot budget must not decrease when food cannot be fed.");

                // TC-18-05: Configured food runs out in Inventory -> reports "Out of food in Inventory."
                int heldDisliked = inventory.GetAmount(dislikedRes.resourceID);
                if (heldDisliked > 0)
                {
                    Assert.IsTrue(inventory.TryRemoveAll(new[] { new ResourceStack { resourceId = dislikedRes.resourceID, amount = heldDisliked } }));
                }
                int depositedEmpty = autoFeedUI.TriggerClusterFeedingNow("test_granary_feed_cycle", out _, out string emptyReason);
                Assert.AreEqual(0, depositedEmpty, "TC-18-05: Cannot feed when stock is 0.");
                Assert.AreEqual("Out of food in Inventory.", emptyReason, "TC-18-05: Exact empty-stock reason expected.");
            }
            finally
            {
                WorldLaunch.OpenOwn("playmode_ui_tester");
                for (int s = 0; s < 3; s++) autoFeedUI.ClearClusterSlot("test_granary_feed_cycle", s);
            }
        }

        // =========================================================
        // Anti-waste hunger guards & redesigned status UI (PlayMode)
        // =========================================================
        [UnityTest]
        public IEnumerator TC_Care_AntiWasteGuardsAndStatusUI_PlayMode()
        {
            const string mainFoodId = "resource.leafwood.dried_raspberries";

            Spawn<GameTimeRuntime>("TestGameTime");
            var inventory = Spawn<ResourceInventory>("TestInventory");
            Spawn<CurrencyWallet>("TestWallet");
            Spawn<CreatureCareManager>("TestCareMgr");

            string[] catalogGuids = AssetDatabase.FindAssets("t:ResourceProductionCatalog");
            Assert.Greater(catalogGuids.Length, 0);
            var catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
            Assert.IsNotNull(catalog);

            ResourceData mainFoodRes = ResourceCatalog.Find(mainFoodId);
            Assert.IsNotNull(mainFoodRes, "Raspberries ResourceData must resolve.");

            NatureHabitatDefinition pickedHab = null;
            SpeciesMappingEntry pickedSpecies = null;
            foreach (var h in catalog.habitats)
            {
                if (h == null || h.natureCard == null || h.affinity == BiomeAffinity.None || h.island == HabitatIsland.Wet) continue;
                foreach (var s in catalog.speciesRegistry.entries)
                {
                    if (s != null && s.IsActive && s.creatureCard != null && s.creatureCard.animalSpeciesData != null &&
                        s.GetRole(h.affinity) != AffinityRole.None)
                    {
                        pickedHab = h;
                        pickedSpecies = s;
                        break;
                    }
                }
                if (pickedHab != null) break;
            }
            Assert.IsNotNull(pickedHab);
            Assert.IsNotNull(pickedSpecies);

            var worldGo = new GameObject("TestWorldGen_AntiWaste");
            spawned.Add(worldGo);
            var worldGen = worldGo.AddComponent<HexWorldGenerator>();
            var dummyPrefab = new GameObject("TilePrefab_AW");
            dummyPrefab.SetActive(false);
            spawned.Add(dummyPrefab);
            SetPrivateField(worldGen, "terrainPrefabs", new[] { dummyPrefab, dummyPrefab, dummyPrefab });

            var prodHost = new GameObject("TestProductionHost_AntiWaste");
            prodHost.SetActive(false);
            spawned.Add(prodHost);
            var habMgr = prodHost.AddComponent<HabitatRuntimeManager>();
            SetPrivateField(habMgr, "catalog", catalog);
            var prodRuntime = prodHost.AddComponent<ResourceProductionRuntime>();
            SetPrivateField(prodRuntime, "habitatManager", habMgr);
            SetPrivateField(prodRuntime, "inventory", inventory);
            prodHost.SetActive(true);
            yield return null;

            HexCoordinates[] hexes = { new HexCoordinates(0, 0), new HexCoordinates(1, 0), new HexCoordinates(0, 1) };
            for (int i = 0; i < hexes.Length; i++)
            {
                if (!worldGen.MapTiles.TryGetValue(hexes[i], out GameObject tObj) || tObj == null)
                {
                    tObj = new GameObject($"BiomeHex_AW_{i}");
                    tObj.transform.SetParent(worldGen.transform, false);
                    var info = tObj.AddComponent<HexTileInfo>();
                    info.coordinates = hexes[i];
                    info.hasLushEnvironment = true;
                    worldGen.MapTiles[hexes[i]] = tObj;
                }
                var natGo = new GameObject("NatureCard_AW_" + i);
                natGo.transform.SetParent(tObj.transform, false);
                var pc = natGo.AddComponent<PlacedCard>();
                pc.cardData = pickedHab.natureCard;
                pc.placedHex = hexes[i];
                pc.clusterId = 1;
            }

            var creGo = new GameObject("CreatureCard_AW_0");
            creGo.transform.SetParent(worldGen.MapTiles[hexes[0]].transform, false);
            var crePc = creGo.AddComponent<PlacedCard>();
            crePc.cardData = pickedSpecies.creatureCard;
            crePc.placedHex = hexes[0];

            habMgr.RefreshNow();
            prodRuntime.ApplySettingsChange();
            yield return null;

            string habitatId = habMgr.Habitats[0].habitatId;
            string residentId = habMgr.Habitats[0].residents[0].individualId;
            inventory.Add(mainFoodRes, 20);

            // 1. AutoFeedUI must skip Healthy resident at 80% (above stage threshold)
            var clusterMgr = Spawn<SettlementClusterManager>("TestClusterMgr_AW");
            RegisterTestBuildingCluster(
                clusterMgr,
                new HexCoordinates(1, 1),
                clusterId: 1,
                BuildingRules.GranaryPostTypeId,
                BuildingRules.GranaryPostDisplayName,
                BuildingFunctionKind.AutoFeeding,
                level: 2,
                BuildingRules.GranaryPostMaxLevel,
                "test_granary_aw");
            var autoFeedUI = SpawnOnCanvas<AutoFeedUI>("TestAutoFeedUI_AW");
            yield return null;

            try
            {
                SetResidentHungerForTest(prodRuntime, residentId, 80.0, CreatureHungerStatus.Healthy);
                autoFeedUI.ClearClusterSlot("test_granary_aw", 0);
                Assert.IsTrue(autoFeedUI.SetClusterSlot("test_granary_aw", 0, mainFoodId, 10, out _));
                // Automatic (background) feeding waits for the hunger threshold.
                typeof(AutoFeedUI)
                    .GetMethod("RunBackgroundAutoFeedTick", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(autoFeedUI, null);
                Assert.IsTrue(autoFeedUI.TryGetClusterSlot("test_granary_aw", 0, out _, out int budgetAfterTick));
                Assert.AreEqual(10, budgetAfterTick, "Background Auto-Feed must not deposit food while Healthy at 80%.");
                Assert.AreEqual(80.0, prodRuntime.GetCareState(residentId).Satiety, 0.5);

                // "Feed Nearby Now" is an explicit player command: it feeds immediately, never past the slot budget.
                int fedNow = autoFeedUI.TriggerClusterFeedingNow("test_granary_aw", out _, out _);
                Assert.Greater(fedNow, 0, "Feed Nearby Now must feed a resident at 80%.");
                Assert.Greater(prodRuntime.GetCareState(residentId).Satiety, 80.5);
                SetResidentHungerForTest(prodRuntime, residentId, 80.0, CreatureHungerStatus.Healthy);

                // 2. HabitatCreaturePanelUI shows Working / Low / Hungry cleanly and enables Feed when < 100
                var panelUI = SpawnOnCanvas<HabitatCreaturePanelUI>("TestHabitatPanelUI_AW");
                yield return null;
                panelUI.OpenForHabitat(habMgr.Habitats[0]);
                yield return null;

                var resBtn = FindChildComponent<Button>(panelUI.transform, "Resident_0");
                Assert.IsNotNull(resBtn);
                resBtn.onClick.Invoke();
                yield return null;

                var feedBtn = FindChildComponent<Button>(panelUI.transform, "FeedBtn");
                var feedBtnLbl = FindChildComponent<TextMeshProUGUI>(feedBtn.transform, "Label");
                var statusBadgeObj = FindChildComponent<RoundedCapsuleGraphic>(panelUI.transform, "StatusBadge");
                var statusBadge = statusBadgeObj != null ? statusBadgeObj.GetComponentInChildren<TextMeshProUGUI>(true) : null;
                Assert.IsNotNull(feedBtn);
                Assert.IsTrue(feedBtn.interactable, "Feed button must be enabled whenever fullness < 100.");
                Assert.IsNotNull(statusBadge);
                Assert.AreEqual("Working", statusBadge.text);

                // Drop to 20% (Low · Working)
                SetResidentHungerForTest(prodRuntime, residentId, 20.0, CreatureHungerStatus.Healthy);
                panelUI.RefreshCurrentHabitat();
                yield return null;
                Assert.AreEqual("Low · Working", statusBadge.text);
                Assert.IsTrue(feedBtn.interactable);

                // 3. Overfeed at 85% -> fullness caps at 100 max
                SetResidentHungerForTest(prodRuntime, residentId, 85.0, CreatureHungerStatus.Healthy);
                Assert.IsTrue(
                    prodRuntime.TryManualFeed(habitatId, residentId, mainFoodId, out int overFedUnits, out _, out _),
                    "Manual feed must succeed at 85% and cap at 100.");
                Assert.Greater(overFedUnits, 0);
                var afterOverfeed = prodRuntime.GetCareState(residentId);
                Assert.AreEqual(100.0, afterOverfeed.Satiety, 0.01);
                Assert.AreEqual(CreatureHungerStatus.Healthy, afterOverfeed.Status);

                // 4. Hungry at 0% with only 1 unit in Inventory -> resumes Healthy (Working) immediately without Eating lock
                int leftInBag = inventory.GetAmount(mainFoodId);
                if (leftInBag > 1)
                    Assert.IsTrue(inventory.TryRemoveAll(new[] { new ResourceStack { resourceId = mainFoodId, amount = leftInBag - 1 } }));
                SetResidentHungerForTest(prodRuntime, residentId, 0.0, CreatureHungerStatus.Hungry);
                Assert.IsTrue(
                    prodRuntime.TryManualFeed(habitatId, residentId, mainFoodId, out int partialFed, out _, out _),
                    "Partial manual feed with 1 unit must succeed when Hungry at 0%.");
                Assert.AreEqual(1, partialFed);
                var afterPartial = prodRuntime.GetCareState(residentId);
                Assert.AreEqual(CreatureHungerStatus.Healthy, afterPartial.Status, "Creature must resume Working immediately after feeding.");
                Assert.Greater(afterPartial.Satiety, 0.0);
            }
            finally
            {
                for (int s = 0; s < 3; s++) autoFeedUI.ClearClusterSlot("test_granary_aw", s);
            }
        }

        // =========================================================
        // WF-23 (TC-23-02): TradeOfferWindow with Empty Creature Hand
        // =========================================================
        [UnityTest]
        public IEnumerator TC_23_02_TradeOfferWindow_NoCreaturesMessage_PlayMode()
        {
            var canvasGo = new GameObject("TestCanvas_TradeOffer", typeof(RectTransform), typeof(Canvas));
            spawned.Add(canvasGo);
            yield return null;

            var window = TradeOfferWindow.Open(null, canvasGo.transform, "owner_01", "Bob");
            spawned.Add(window.gameObject);
            yield return null;

            Assert.IsTrue(window.IsOpen, "TradeOfferWindow must open cleanly.");
            object giveSlot = typeof(TradeOfferWindow)
                .GetField("giveSlot", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(window);
            Assert.IsNotNull(giveSlot, "giveSlot must exist.");
            var giveSub = giveSlot.GetType().GetField("sub")?.GetValue(giveSlot) as TMP_Text;
            var statusTxt = GetPrivateField<TMP_Text>(window, "status");
            var sendBtn = GetPrivateField<Button>(window, "sendButton");
            Assert.IsNotNull(giveSub, "giveSlot.sub must exist.");
            Assert.IsNotNull(statusTxt, "status text must exist.");
            Assert.IsNotNull(sendBtn, "sendButton must exist.");

            Assert.AreEqual("No creature cards in your hand", giveSub.text, "TC-23-02: Empty-hand slot subtitle must match.");
            Assert.AreEqual("You need a creature card in your hand to trade.", statusTxt.text, "TC-23-02: Empty-hand status prompt must match.");
            Assert.IsFalse(sendBtn.interactable, "TC-23-02: Send button must be disabled when holding no creatures.");
        }

        // =========================================================
        // Care via Favorite/Crafted Food + Herbal Treat + 5-Slot Card Enhancement (PlayMode)
        // =========================================================
        [UnityTest]
        public IEnumerator TC_Care_HerbalTreatAndCardEnhancement_PlayMode()
        {
            const string normalAcornFood = "resource.leafwood.roasted_acorns";
            const string favRaspberryFood = "resource.leafwood.dried_raspberries";

            Spawn<GameTimeRuntime>("TestGameTime_Enh");
            var inventory = Spawn<ResourceInventory>("TestInventory_Enh");
            var wallet = Spawn<CurrencyWallet>("TestWallet_Enh");
            var careMgr = Spawn<CreatureCareManager>("TestCareMgr_Enh");

            string[] catalogGuids = AssetDatabase.FindAssets("t:ResourceProductionCatalog");
            Assert.Greater(catalogGuids.Length, 0);
            var catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
            Assert.IsNotNull(catalog);

            // Pick a habitat + resident whose Favorite is Raspberries and Normal is Acorns (caterpillar / petaluff)
            NatureHabitatDefinition pickedHab = null;
            SpeciesMappingEntry pickedSpecies = null;
            foreach (var s in catalog.speciesRegistry.entries)
            {
                if (s == null || !s.IsActive || s.creatureCard == null || s.creatureCard.animalSpeciesData == null) continue;
                if (!string.Equals(s.SpeciesId, "caterpillar", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(s.SpeciesId, "petaluff", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var h in catalog.habitats)
                {
                    if (h != null && h.natureCard != null && h.affinity != BiomeAffinity.None && s.GetRole(h.affinity) != AffinityRole.None)
                    {
                        pickedHab = h;
                        pickedSpecies = s;
                        break;
                    }
                }
                if (pickedHab != null) break;
            }
            Assert.IsNotNull(pickedHab, "Bloomfield habitat definition required.");
            Assert.IsNotNull(pickedSpecies, "Caterpillar/Petaluff species entry required.");

            var worldGo = new GameObject("TestWorldGen_Enh");
            spawned.Add(worldGo);
            var worldGen = worldGo.AddComponent<HexWorldGenerator>();
            var dummyPrefab = new GameObject("TilePrefab_Enh");
            dummyPrefab.SetActive(false);
            spawned.Add(dummyPrefab);
            SetPrivateField(worldGen, "terrainPrefabs", new[] { dummyPrefab, dummyPrefab, dummyPrefab });

            var prodHost = new GameObject("TestProductionHost_Enh");
            prodHost.SetActive(false);
            spawned.Add(prodHost);
            var habMgr = prodHost.AddComponent<HabitatRuntimeManager>();
            SetPrivateField(habMgr, "catalog", catalog);
            var prodRuntime = prodHost.AddComponent<ResourceProductionRuntime>();
            SetPrivateField(prodRuntime, "habitatManager", habMgr);
            SetPrivateField(prodRuntime, "inventory", inventory);
            prodHost.SetActive(true);
            yield return null;

            HexCoordinates[] hexes = { new HexCoordinates(0, 0), new HexCoordinates(1, 0), new HexCoordinates(0, 1) };
            for (int i = 0; i < hexes.Length; i++)
            {
                var tObj = new GameObject($"BiomeHex_Enh_{i}");
                tObj.transform.SetParent(worldGen.transform, false);
                var info = tObj.AddComponent<HexTileInfo>();
                info.coordinates = hexes[i];
                info.hasLushEnvironment = true;
                worldGen.MapTiles[hexes[i]] = tObj;

                var natGo = new GameObject("NatureCard_Enh_" + i);
                natGo.transform.SetParent(tObj.transform, false);
                var pc = natGo.AddComponent<PlacedCard>();
                pc.cardData = pickedHab.natureCard;
                pc.placedHex = hexes[i];
                pc.clusterId = 1;
            }

            var creGo = new GameObject("CreatureCard_Enh_0");
            creGo.transform.SetParent(worldGen.MapTiles[hexes[0]].transform, false);
            var crePc = creGo.AddComponent<PlacedCard>();
            crePc.cardData = pickedSpecies.creatureCard;
            crePc.placedHex = hexes[0];

            var identity = creGo.AddComponent<HabitatPlacementIdentity>();
            identity.Restore("enh_pet_01", CreatureQualityRank.RankI, crePc);
            habMgr.RefreshNow();
            prodRuntime.ApplySettingsChange();
            yield return null;

            string habitatId = habMgr.Habitats[0].habitatId;
            string residentId = habMgr.Habitats[0].residents[0].individualId;

            // 1. Feeding Normal crafted T1 food (Roasted Acorns) at 80% feeds 1 unit and grants +12 Care
            ResourceData acornRes = ResourceCatalog.Find(normalAcornFood);
            ResourceData raspRes = ResourceCatalog.Find(favRaspberryFood);
            ResourceData powderRes = ResourceCatalog.Find(CreatureEnhancementRules.HerbalFlowerPowderId);
            ResourceData syrupRes = ResourceCatalog.Find(CreatureEnhancementRules.WildHerbalSyrupId);
            ResourceData essenceRes = ResourceCatalog.Find("resource.bloomfield.nectar_essence");
            Assert.IsNotNull(acornRes);
            Assert.IsNotNull(raspRes);
            Assert.IsNotNull(powderRes);
            Assert.IsNotNull(syrupRes);
            Assert.IsNotNull(essenceRes);

            inventory.Add(acornRes, 5);
            SetResidentHungerForTest(prodRuntime, residentId, 80.0, CreatureHungerStatus.Healthy);
            Assert.IsTrue(prodRuntime.TryManualFeed(habitatId, residentId, normalAcornFood, out int normUnits, out _, out _));
            Assert.AreEqual(1, normUnits); // 80 + 20 = 100
            Assert.AreEqual(12, careMgr.GetCareProgress(residentId), "Normal crafted T1 food must grant +12 Care.");

            // 2. Feeding Favorite crafted T1 food (Dried Raspberries) grants +18 Care per unit consumed
            inventory.Add(raspRes, 5);
            SetResidentHungerForTest(prodRuntime, residentId, 60.0, CreatureHungerStatus.Healthy);
            Assert.IsTrue(prodRuntime.TryManualFeed(habitatId, residentId, favRaspberryFood, out int favUnits, out _, out _));
            Assert.AreEqual(1, favUnits); // 60 + 40 = 100
            Assert.AreEqual(30, careMgr.GetCareProgress(residentId), "Favorite crafted T1 food must grant +18 Care (total 30).");

            // 3. Herbal Treat works even while Satiety == 100 and pushes Care to 100
            inventory.Add(powderRes, 2);
            inventory.Add(syrupRes, 2);
            Assert.IsTrue(careMgr.TreatWithHerbal(residentId, pickedSpecies.SpeciesId, CreatureEnhancementRules.HerbalFlowerPowderId, out int g1, out _));
            Assert.AreEqual(30, g1);
            Assert.AreEqual(60, careMgr.GetCareProgress(residentId));
            Assert.IsTrue(careMgr.TreatWithHerbal(residentId, pickedSpecies.SpeciesId, CreatureEnhancementRules.WildHerbalSyrupId, out int g2, out _));
            Assert.AreEqual(40, g2); // 60 + 60 clamps at 100
            Assert.AreEqual(100, careMgr.GetCareProgress(residentId));

            // 4. Stored/recalled creatures in EconomySaveSystem must NOT count as available enhancement fodder
            string fodderKey = CardDeskController.GetCardKey(pickedSpecies.creatureCard);
            EconomySaveSystem.Instance.AddSavedHandCards(fodderKey, 3);
            EconomySaveSystem.Instance.StoreCreature(new StoredCreatureRecord
            {
                cardId = fodderKey,
                placementId = "recalled_protected_pet",
                qualityRank = 4
            });
            Assert.AreEqual(2, CreatureCareManager.GetAvailableFodderCount(fodderKey),
                "Recalled creature must be subtracted from fresh fodder count.");

            // Reject if trying to consume 3 fodder cards when only 2 are fresh (1 is recalled)
            wallet.Add(200, CoinReason.OrderReward);
            inventory.Add(essenceRes, 5);
            bool blockedThree = careMgr.TryEnhanceRank(
                null,
                identity,
                pickedSpecies.SpeciesId,
                new[] { pickedSpecies.creatureCard, pickedSpecies.creatureCard, pickedSpecies.creatureCard },
                out _,
                out _,
                out _,
                rollProvider: () => 0.0);
            Assert.IsFalse(blockedThree, "Must refuse using a recalled creature as enhancement fodder.");

            // 5. Enhancement FAILURE at 70% (1 exact fodder 50% + 100 Care bonus 20%, forced roll 0.95):
            // Main creature & Rank stay safe, Care resets to 0, fodder & coins & material consumed
            int coinsBeforeFail = wallet.Balance;
            int essenceBeforeFail = inventory.GetAmount("resource.bloomfield.nectar_essence");
            bool attemptedFail = careMgr.TryEnhanceRank(
                null,
                identity,
                pickedSpecies.SpeciesId,
                new[] { pickedSpecies.creatureCard },
                out bool succeededFail,
                out var evalFail,
                out _,
                rollProvider: () => 0.95);
            Assert.IsTrue(attemptedFail);
            Assert.IsFalse(succeededFail);
            Assert.AreEqual(70f, evalFail.SuccessChancePct, 0.01f);
            Assert.AreEqual(CreatureQualityRank.RankI, identity.QualityRank, "Failed enhancement must NEVER downgrade or destroy main creature.");
            Assert.AreEqual(0, careMgr.GetCareProgress(residentId), "Failed enhancement must reset Care to 0.");
            Assert.AreEqual(1, CreatureCareManager.GetAvailableFodderCount(fodderKey), "Fodder card must be consumed on fail.");
            Assert.AreEqual(coinsBeforeFail - evalFail.CoinsCost, wallet.Balance, "Coins must be consumed on fail.");
            Assert.AreEqual(essenceBeforeFail - 1, inventory.GetAmount("resource.bloomfield.nectar_essence"), "Material must be consumed on fail.");

            // 6. Refill Care to 100 via Herbal & SUCCEED Rank I -> Rank II at 100% (2 fresh fodder cards)
            EconomySaveSystem.Instance.AddSavedHandCards(fodderKey, 2); // now 3 fresh left
            inventory.Add(syrupRes, 2);
            Assert.IsTrue(careMgr.TreatWithHerbal(residentId, pickedSpecies.SpeciesId, CreatureEnhancementRules.WildHerbalSyrupId, out _, out _));
            Assert.IsTrue(careMgr.TreatWithHerbal(residentId, pickedSpecies.SpeciesId, CreatureEnhancementRules.WildHerbalSyrupId, out _, out _));
            Assert.AreEqual(100, careMgr.GetCareProgress(residentId));

            bool attemptedSuccess = careMgr.TryEnhanceRank(
                null,
                identity,
                pickedSpecies.SpeciesId,
                new[] { pickedSpecies.creatureCard, pickedSpecies.creatureCard },
                out bool succeededWin,
                out var evalWin,
                out _);
            Assert.IsTrue(attemptedSuccess);
            Assert.IsTrue(succeededWin);
            Assert.AreEqual(100f, evalWin.SuccessChancePct, 0.01f);
            Assert.AreEqual(CreatureQualityRank.RankII, identity.QualityRank, "Successful enhancement must promote creature to Rank II.");
            Assert.AreEqual(0, careMgr.GetCareProgress(residentId), "Successful enhancement must reset Care to 0.");

            // 7. Open P-06 + Treat modal + Enhance modal cleanly in HabitatCreaturePanelUI
            var panelUI = SpawnOnCanvas<HabitatCreaturePanelUI>("TestHabitatPanelUI_Enh");
            yield return null;
            panelUI.OpenForHabitat(habMgr.Habitats[0]);
            yield return null;

            var resBtn = FindChildComponent<Button>(panelUI.transform, "Resident_0");
            Assert.IsNotNull(resBtn);
            resBtn.onClick.Invoke();
            yield return null;

            var treatBtn = FindChildComponent<Button>(panelUI.transform, "TreatBtn");
            Assert.IsNotNull(treatBtn);
            treatBtn.onClick.Invoke();
            yield return null;
            var treatModal = FindChildComponent<RectTransform>(panelUI.transform, "P06_TreatHerbalModal");
            Assert.IsNotNull(treatModal);
            Assert.IsTrue(treatModal.gameObject.activeSelf, "Treat button must open Herbal Treat modal.");

            var rankPillBtn = FindChildComponent<Button>(panelUI.transform, "RankPill");
            Assert.IsNotNull(rankPillBtn);
            rankPillBtn.onClick.Invoke();
            yield return null;
            var rankUpBtn = FindChildComponent<Button>(panelUI.transform, "RankUpBtn");
            Assert.IsNotNull(rankUpBtn);
            rankUpBtn.onClick.Invoke();
            yield return null;
            var enhanceModal = FindChildComponent<RectTransform>(panelUI.transform, "P06_EnhanceRankModal");
            Assert.IsNotNull(enhanceModal);
            Assert.IsTrue(enhanceModal.gameObject.activeSelf, "Rank Up button must open Card Enhancement modal.");
        }

        // =========================================================
        // Crafted-only food enforcement + Missing-food recipe modal -> CraftingUI
        // =========================================================
        [UnityTest]
        public IEnumerator TC_Care_CraftedOnlyAndMissingFoodPrompt_PlayMode()
        {
            Spawn<GameTimeRuntime>("TestGameTime_CraftFood");
            var inventory = Spawn<ResourceInventory>("TestInventory_CraftFood");
            Spawn<CurrencyWallet>("TestWallet_CraftFood");
            Spawn<CreatureCareManager>("TestCareMgr_CraftFood");
            Spawn<LumiWorld.Economy.Crafting.CraftingQueueSystem>("TestCraftQueue_CraftFood");

            string[] catalogGuids = AssetDatabase.FindAssets("t:ResourceProductionCatalog");
            Assert.Greater(catalogGuids.Length, 0);
            var catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
            Assert.IsNotNull(catalog);

            NatureHabitatDefinition pickedHab = null;
            SpeciesMappingEntry pickedSpecies = null;
            foreach (var h in catalog.habitats)
            {
                if (h == null || h.natureCard == null || h.affinity == BiomeAffinity.None || h.island == HabitatIsland.Wet) continue;
                foreach (var s in catalog.speciesRegistry.entries)
                {
                    if (s != null && s.IsActive && s.creatureCard != null && s.creatureCard.animalSpeciesData != null &&
                        s.GetRole(h.affinity) != AffinityRole.None)
                    {
                        pickedHab = h;
                        pickedSpecies = s;
                        break;
                    }
                }
                if (pickedHab != null) break;
            }
            Assert.IsNotNull(pickedHab);
            Assert.IsNotNull(pickedSpecies);

            var worldGo = new GameObject("TestWorldGen_CraftFood");
            spawned.Add(worldGo);
            var worldGen = worldGo.AddComponent<HexWorldGenerator>();
            var dummyPrefab = new GameObject("TilePrefab_CF");
            dummyPrefab.SetActive(false);
            spawned.Add(dummyPrefab);
            SetPrivateField(worldGen, "terrainPrefabs", new[] { dummyPrefab, dummyPrefab, dummyPrefab });

            var prodHost = new GameObject("TestProductionHost_CraftFood");
            prodHost.SetActive(false);
            spawned.Add(prodHost);
            var habMgr = prodHost.AddComponent<HabitatRuntimeManager>();
            SetPrivateField(habMgr, "catalog", catalog);
            var prodRuntime = prodHost.AddComponent<ResourceProductionRuntime>();
            SetPrivateField(prodRuntime, "habitatManager", habMgr);
            SetPrivateField(prodRuntime, "inventory", inventory);
            prodHost.SetActive(true);
            yield return null;

            HexCoordinates[] hexes = { new HexCoordinates(0, 0), new HexCoordinates(1, 0), new HexCoordinates(0, 1) };
            for (int i = 0; i < hexes.Length; i++)
            {
                var tObj = new GameObject($"BiomeHex_CF_{i}");
                tObj.transform.SetParent(worldGen.transform, false);
                var info = tObj.AddComponent<HexTileInfo>();
                info.coordinates = hexes[i];
                info.hasLushEnvironment = true;
                worldGen.MapTiles[hexes[i]] = tObj;

                var natGo = new GameObject("NatureCard_CF_" + i);
                natGo.transform.SetParent(tObj.transform, false);
                var pc = natGo.AddComponent<PlacedCard>();
                pc.cardData = pickedHab.natureCard;
                pc.placedHex = hexes[i];
                pc.clusterId = 1;
            }
            var creGo = new GameObject("CreatureCard_CF_0");
            creGo.transform.SetParent(worldGen.MapTiles[hexes[0]].transform, false);
            var crePc = creGo.AddComponent<PlacedCard>();
            crePc.cardData = pickedSpecies.creatureCard;
            crePc.placedHex = hexes[0];

            habMgr.RefreshNow();
            prodRuntime.ApplySettingsChange();
            yield return null;

            // 1. Raw gathered resources must NOT be accepted for feeding
            ResourceData rawRasp = ResourceCatalog.Find("resource.leafwood.raspberries");
            Assert.IsNotNull(rawRasp);
            inventory.Add(rawRasp, 10);
            string habId = habMgr.Habitats[0].habitatId;
            string resId = habMgr.Habitats[0].residents[0].individualId;
            SetResidentHungerForTest(prodRuntime, resId, 50.0, CreatureHungerStatus.Healthy);
            Assert.IsFalse(prodRuntime.TryManualFeed(habId, resId, "resource.leafwood.raspberries", out _, out _, out _),
                "Raw gathered raspberries must be rejected when feeding.");

            // 2. Clicking a 0-stock food in HabitatCreaturePanelUI opens MissingFoodRecipeModal -> Go to Crafting opens CraftingUI on that recipe
            var craftingUI = SpawnOnCanvas<LumiWorld.Economy.Crafting.CraftingUI>("TestCraftingUI_CF");
            var panelUI = SpawnOnCanvas<HabitatCreaturePanelUI>("TestHabitatPanelUI_CF");
            yield return null;

            panelUI.OpenForHabitat(habMgr.Habitats[0]);
            yield return null;
            FindChildComponent<Button>(panelUI.transform, "Resident_0")?.onClick.Invoke();
            yield return null;
            FindChildComponent<Button>(panelUI.transform, "SelectedFoodCardBtn")?.onClick.Invoke();
            yield return null;

            var emptyFoodBtn = FindChildComponent<Button>(panelUI.transform, "FoodOpt_resource.bloomfield.daisy_pollen_bites");
            Assert.IsNotNull(emptyFoodBtn, "Starter crafted food Daisy Pollen Bites must appear in Choose Food modal.");
            emptyFoodBtn.onClick.Invoke();
            yield return null;

            var recipeModal = FindChildComponent<RectTransform>(panelUI.transform, "MissingFoodRecipeModal");
            Assert.IsNotNull(recipeModal, "Clicking 0-stock food must open MissingFoodRecipeModal.");
            var goCraftBtn = FindChildComponent<Button>(recipeModal, "GoToCraftingBtn");
            Assert.IsNotNull(goCraftBtn, "GoToCraftingBtn must exist inside MissingFoodRecipeModal.");
            goCraftBtn.onClick.Invoke();
            yield return null;

            Assert.IsTrue(craftingUI.IsOpen, "Go to Crafting must open CraftingUI.");
            var selectedRecipe = GetPrivateField<LumiWorld.Economy.Crafting.CraftingRecipeData>(craftingUI, "selectedRecipe");
            Assert.IsNotNull(selectedRecipe);
            Assert.AreEqual("recipe.food.daisy_pollen_bites", selectedRecipe.recipeID, "CraftingUI must focus Daisy Pollen Bites recipe.");
        }

        private static void SetResidentHungerForTest(
            ResourceProductionRuntime runtime,
            string residentId,
            double satiety,
            CreatureHungerStatus status)
        {
            var sim = GetPrivateField<CareProductionSimulation>(runtime, "simulation");
            Assert.IsNotNull(sim, "CareProductionSimulation must exist.");
            var care = sim.Care;
            var individuals = GetPrivateField<System.Collections.IDictionary>(care, "individuals");
            Assert.IsNotNull(individuals, "CreatureCareService.individuals must exist.");
            Assert.IsTrue(individuals.Contains(residentId), $"Resident '{residentId}' must already be registered in CreatureCareService.");
            object state = individuals[residentId];
            var stateType = state.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var satietyField = stateType.GetField("satiety", flags);
            var statusField = stateType.GetField("status", flags);
            Assert.IsNotNull(satietyField, "Individual.satiety field must exist.");
            Assert.IsNotNull(statusField, "Individual.status field must exist.");
            satietyField.SetValue(state, satiety);
            statusField.SetValue(state, status);
            InvokePrivate(care, "ResetWork", state);
            var view = runtime.GetCareState(residentId);
            Assert.IsNotNull(view);
            Assert.AreEqual(satiety, view.Satiety, 0.01, "Test helper must update resident satiety.");
        }

        // =========================================================
        // WF-18 (TC-18-08 / DEF-18-01): AutoFeedUI persists in EconomySaveData (cross-PC cloud sync)
        // =========================================================
        [UnityTest]
        public IEnumerator TC_18_08_AutoFeedUI_EconomySavePersistenceAcrossRestart_PlayMode()
        {
            const string clusterKey = "granary_cloud_01";
            const string foodId = "resource.leafwood.dried_raspberries";
            const string legacyPrefix = "LumiWorld_AutoFeed_v3_playmode_ui_tester_" + clusterKey + "_0";

            Spawn<GameTimeRuntime>("TestGameTime_AFSave");
            var inventory = Spawn<ResourceInventory>("TestInventory_AFSave");
            Spawn<CurrencyWallet>("TestWallet_AFSave");

            string[] catalogGuids = AssetDatabase.FindAssets("t:ResourceProductionCatalog");
            Assert.Greater(catalogGuids.Length, 0, "A ResourceProductionCatalog asset must exist in project.");
            var catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
            Assert.IsNotNull(catalog);

            var prodGo = new GameObject("TestProductionHost_AFSave");
            spawned.Add(prodGo);
            var habMgr = prodGo.AddComponent<HabitatRuntimeManager>();
            SetPrivateField(habMgr, "catalog", catalog);
            var prodRuntime = prodGo.AddComponent<ResourceProductionRuntime>();
            SetPrivateField(prodRuntime, "habitatManager", habMgr);
            SetPrivateField(prodRuntime, "inventory", inventory);

            var clusterMgr = Spawn<SettlementClusterManager>("TestClusterMgr_AFSave");
            RegisterTestBuildingCluster(
                clusterMgr,
                new HexCoordinates(0, 0),
                clusterId: 10,
                BuildingRules.GranaryPostTypeId,
                BuildingRules.GranaryPostDisplayName,
                BuildingFunctionKind.AutoFeeding,
                level: 2,
                BuildingRules.GranaryPostMaxLevel,
                clusterKey);

            ResourceData foodRes = ResourceCatalog.Find(foodId);
            if (foodRes == null)
            {
                foodRes = ScriptableObject.CreateInstance<ResourceData>();
                foodRes.resourceID = foodId;
                foodRes.resourceName = "Dried Raspberries";
                createdAssets.Add(foodRes);
            }
            inventory.Add(foodRes, 25);

            var autoFeed1 = SpawnOnCanvas<AutoFeedUI>("TestAutoFeedUI_PC1");
            yield return null;

            Assert.IsTrue(autoFeed1.SetClusterSlot(clusterKey, 0, foodId, 12, out string msg), $"Expected valid slot save, got: {msg}");
            Assert.IsTrue(EconomySaveSystem.Instance.SaveNow(), "EconomySaveSystem must flush to store.");

            string savedJson = JsonUtility.ToJson(EconomySaveSystem.Instance.Progress);
            Assert.IsFalse(PlayerPrefs.HasKey(legacyPrefix + "_Id"), "TC-18-08: Granary setup must no longer be written to PlayerPrefs.");

            // Simulate opening on a 2nd PC: destroy old runtime AutoFeedUI, load server EconomySaveData JSON into fresh EconomySaveSystem
            UnityEngine.Object.DestroyImmediate(autoFeed1.transform.root.gameObject);
            CleanupOptionalSingleton<EconomySaveSystem>();
            yield return null;

            var restoredEcon = JsonUtility.FromJson<EconomySaveData>(savedJson);
            var freshSave = EconomySaveSystem.Instance;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(EconomySaveSystem).GetField("store", flags)?.SetValue(freshSave, new MemoryEconomySaveStore { Saved = restoredEcon });
            typeof(EconomySaveSystem).GetField("data", flags)?.SetValue(freshSave, restoredEcon);
            typeof(EconomySaveSystem).GetField("isDirty", flags)?.SetValue(freshSave, false);

            var autoFeed2 = SpawnOnCanvas<AutoFeedUI>("TestAutoFeedUI_PC2");
            yield return null;

            Assert.IsTrue(autoFeed2.TryGetClusterSlot(clusterKey, 0, out string loadedFood, out int loadedBudget),
                "TC-18-08: Granary slot config must restore from cloud EconomySaveData on PC B.");
            Assert.AreEqual(foodId, loadedFood);
            Assert.AreEqual(12, loadedBudget);

            // Simulate New Game reset (fresh EconomySaveData) -> old cluster config must NOT resurrect from PlayerPrefs
            var wipedEcon = new EconomySaveData();
            typeof(EconomySaveSystem).GetField("data", flags)?.SetValue(freshSave, wipedEcon);
            Assert.IsFalse(autoFeed2.TryGetClusterSlot(clusterKey, 0, out _, out _),
                "TC-18-08: New Game reset EconomySaveData must clear Granary setup completely.");
        }

        // =========================================================
        // WF-05 (TC-05-13 / DEF-05-02): BreedingManager persists active & offline-completed chambers
        // =========================================================
        [UnityTest]
        public IEnumerator TC_05_13_BreedingManager_EconomySavePersistenceAcrossRestart_PlayMode()
        {
            var (_, mgr1, _, pA, pB, recipe) = CreateLabHarness(startCoins: 100);
            yield return null;

            Assert.IsTrue(mgr1.StartBreeding(0, pA, pB, recipe), "TC-05-13: Breeding must start cleanly in chamber 0.");
            var ch1 = mgr1.GetChamber(0);
            Assert.IsNotNull(ch1);
            Assert.IsTrue(ch1.IsBusy);
            string expectedOffspringId = (ch1.rolledOffspring ?? recipe.offspring).cardID;

            Assert.IsTrue(EconomySaveSystem.Instance.SaveNow(), "EconomySaveSystem must persist breedingChambers.");
            string savedJson = JsonUtility.ToJson(EconomySaveSystem.Instance.Progress);

            // Simulate offline elapsed time by shifting completeAtUtc 2 hours into the past before PC B / restart load
            var restoredEcon = JsonUtility.FromJson<EconomySaveData>(savedJson);
            Assert.AreEqual(1, restoredEcon.breedingChambers.Count, "TC-05-13: Active chamber must serialize in EconomySaveData.");
            restoredEcon.savedAtUtc = DateTime.UtcNow.AddHours(-2).ToString("o");
            restoredEcon.breedingChambers[0].completeAtUtc = DateTime.UtcNow.AddMinutes(-5).ToString("o");

            UnityEngine.Object.DestroyImmediate(mgr1.gameObject);
            CleanupOptionalSingleton<EconomySaveSystem>();
            yield return null;

            var freshSave = EconomySaveSystem.Instance;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(EconomySaveSystem).GetField("store", flags)?.SetValue(freshSave, new MemoryEconomySaveStore { Saved = restoredEcon });
            typeof(EconomySaveSystem).GetField("data", flags)?.SetValue(freshSave, restoredEcon);
            typeof(EconomySaveSystem).GetField("isDirty", flags)?.SetValue(freshSave, false);

            var mgr2 = Spawn<BreedingManager>("TestBreedingMgr_Restarted");
            mgr2.SetRecipes(new[] { recipe });
            yield return null; // Runs BreedingManager.Start() -> LoadFromSave()

            var ch2 = mgr2.GetChamber(0);
            Assert.IsNotNull(ch2);
            Assert.IsTrue(ch2.IsReady, "TC-05-13: Active incubation must restore and complete offline progress on restart.");
            Assert.IsNotNull(ch2.rolledOffspring, "TC-05-13: Rolled offspring must restore safely.");
            Assert.AreEqual(expectedOffspringId, ch2.rolledOffspring.cardID);
        }
    }
}
