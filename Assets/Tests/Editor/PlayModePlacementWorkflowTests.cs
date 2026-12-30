using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using LumiWorld.Acs;
using LumiWorld.Acs.TimeSystem;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LumiWorld.Tests.Editor
{
    public class PlayModePlacementWorkflowTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<UnityEngine.Object> createdAssets = new List<UnityEngine.Object>();

        private T Spawn<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go.AddComponent<T>();
        }

        private GameObject Track(GameObject go)
        {
            if (go != null) spawned.Add(go);
            return go;
        }

        private T TrackAsset<T>(T asset) where T : UnityEngine.Object
        {
            if (asset != null) createdAssets.Add(asset);
            return asset;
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

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            var val = target.GetType()
                .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(target);
            return val is T typed ? typed : default;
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

        private GameObject CreateDummyTilePrefab(string name, float colliderHeight = 1.0f)
        {
            var prefab = new GameObject(name);
            prefab.SetActive(false);
            var col = prefab.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, colliderHeight * 0.5f, 0f);
            col.size = new Vector3(2f, colliderHeight, 2f);
            Track(prefab);
            return prefab;
        }

        private (HexWorldGenerator worldGen, GameObject[] prefabs) CreateTestWorldGenerator(int initialRadius = 0)
        {
            GameObject[] prefabs =
            {
                CreateDummyTilePrefab("Prefab_Low_Arid", 1.0f),
                CreateDummyTilePrefab("Prefab_Mid_Arid", 1.8f),
                CreateDummyTilePrefab("Prefab_High_Arid", 2.6f)
            };

            var worldGo = new GameObject("TestWorldGenerator");
            Track(worldGo);
            var worldGen = worldGo.AddComponent<HexWorldGenerator>();
            SetPrivateField(worldGen, "terrainPrefabs", prefabs);
            SetPrivateField(worldGen, "minRadius", initialRadius);
            SetPrivateField(worldGen, "maxRadius", initialRadius);
            return (worldGen, prefabs);
        }

        private GameObject AddTile(
            HexWorldGenerator worldGen,
            GameObject[] prefabs,
            HexCoordinates coords,
            int terrainTypeIndex = 0,
            bool isLush = false)
        {
            if (worldGen.MapTiles.TryGetValue(coords, out GameObject existing) && existing != null)
            {
                worldGen.MapTiles.Remove(coords);
                UnityEngine.Object.DestroyImmediate(existing);
            }

            Vector3 pos = HexMetrics.HexToWorldPosition(coords, HexMetrics.DefaultTileY);
            var tile = new GameObject($"Hex_{coords.Q}_{coords.R}_{(isLush ? "Lush" : "Arid")}");
            tile.transform.position = pos;
            tile.transform.SetParent(worldGen.transform, true);

            var col = tile.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.5f, 0f);
            col.size = new Vector3(2f, 1.0f, 2f);

            var info = tile.AddComponent<HexTileInfo>();
            info.coordinates = coords;
            info.terrainTypeIndex = terrainTypeIndex;
            info.hasLushEnvironment = isLush;
            info.sourcePrefab = prefabs[Mathf.Clamp(terrainTypeIndex, 0, prefabs.Length - 1)];

            worldGen.MapTiles[coords] = tile;
            return tile;
        }

        private static PlacedCard AttachPlacedCard(GameObject tile, HexCoordinates coords, CardData card)
        {
            var child = new GameObject("Placed_" + card.cardName);
            child.transform.SetParent(tile.transform, false);
            var pc = child.AddComponent<PlacedCard>();
            pc.cardData = card;
            pc.placedHex = coords;
            return pc;
        }

        private CardData CreateCard(string id, string name, CardType type, int fee = 0)
        {
            var c = TrackAsset(ScriptableObject.CreateInstance<CardData>());
            c.cardID = id;
            c.cardName = name;
            c.cardType = type;
            c.placementFee = fee;
            return c;
        }

        private Camera SpawnOverheadCamera(Vector3 lookTarget)
        {
            var camGo = new GameObject("TestMainCamera");
            camGo.tag = "MainCamera";
            Track(camGo);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 60f;
            cam.transform.position = lookTarget + new Vector3(0f, 12f, 0f);
            cam.transform.LookAt(lookTarget, Vector3.forward);
            return cam;
        }

        private static void CleanupOptionalSingleton<T>() where T : MonoBehaviour
        {
            var found = UnityEngine.Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
            if (found != null) UnityEngine.Object.DestroyImmediate(found.gameObject);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return new EnterPlayMode();
            typeof(AuthSession).GetMethod("BeginLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            WorldLaunch.OpenOwn("playmode_placement_tester");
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

            CleanupOptionalSingleton<HexPlacementPreviewHUD>();
            CleanupOptionalSingleton<HexCreatureTileGuide>();
            CleanupOptionalSingleton<RiverNetworkManager>();
            CleanupOptionalSingleton<SettlementClusterManager>();
            CleanupOptionalSingleton<DisasterRuntimeManager>();
            CleanupOptionalSingleton<LumiWorld.Acs.Islands.IslandRuntimeManager>();
            CleanupOptionalSingleton<CardDeskController>();
            CleanupOptionalSingleton<ResourceProductionRuntime>();
            CleanupOptionalSingleton<HabitatRuntimeManager>();
            CleanupOptionalSingleton<CreatureCareManager>();
            CleanupOptionalSingleton<HexBiomeClusterConnector>();

            if (EconomySaveSystem.HasInstance)
            {
                IsolateEconomySave();
                UnityEngine.Object.DestroyImmediate(EconomySaveSystem.Instance.gameObject);
            }

            WorldLaunch.OpenOwn("playmode_placement_tester");
            typeof(AuthSession).GetMethod("ResetLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            yield return new ExitPlayMode();
        }

        // =========================================================
        // WF-01 (TC-01-03 & TC-01-07): Preview, Insufficient Coins Drop Guard & Cancel
        // =========================================================
        [UnityTest]
        public IEnumerator TC_01_03_07_HexSinglePlacement_InsufficientCoinsAndCancel_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 10);

            var (worldGen, prefabs) = CreateTestWorldGenerator(0);
            var validator = Spawn<HexPlacementValidator>("TestValidator");
            var controller = Spawn<HexSinglePlacementController>("TestSinglePlacement");
            var cam = SpawnOverheadCamera(Vector3.zero);
            SetPrivateField(controller, "worldGenerator", worldGen);
            SetPrivateField(controller, "validator", validator);
            SetPrivateField(controller, "mainCamera", cam);

            yield return null;

            GameObject tile0 = AddTile(worldGen, prefabs, new HexCoordinates(0, 0), terrainTypeIndex: 0, isLush: true);
            CardData natureCard = CreateCard("Nature_Leafwood_Test", "Leafwood", CardType.Terrain, fee: 25);

            // TC-01-07: Start dragging/previewing over hex, then cancel preview
            controller.StartPreview(natureCard);
            Assert.IsTrue(controller.IsPreviewing, "TC-01-07: Preview must become active.");
            controller.UpdatePreview(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            controller.CancelPreview();
            Assert.IsFalse(controller.IsPreviewing, "TC-01-07: CancelPreview must end preview state.");
            Assert.AreEqual(10, wallet.Balance, "TC-01-07: Coins must remain unchanged after cancel.");
            Assert.AreEqual(0, tile0.GetComponentsInChildren<PlacedCard>(true).Length, "TC-01-07: No card placed on cancel.");

            // TC-01-03: Drop Nature card over valid lush hex when Coins (10) < fee (25)
            controller.StartPreview(natureCard);
            SetPrivateField(controller, "isHoveringValidTile", true);
            SetPrivateField(controller, "currentHoverHex", new HexCoordinates(0, 0));

            bool placed = controller.TryConfirmPlacement(natureCard, out _);
            Assert.IsFalse(placed, "TC-01-03: Placement must fail when Coins < fee.");
            Assert.IsFalse(controller.IsPreviewing, "TC-01-03: Preview closes when insufficient-coin drop fails.");
            Assert.AreEqual(10, wallet.Balance, "TC-01-03: Zero Coins deducted when below fee.");
            Assert.AreEqual(0, tile0.GetComponentsInChildren<PlacedCard>(true).Length, "TC-01-03: Tile remains empty.");
        }

        // =========================================================
        // WF-01 (TC-01-05): Mismatched Creature Species Affinity Rejected
        // =========================================================
        [UnityTest]
        public IEnumerator TC_01_05_HabitatRuntimeManager_MismatchedSpeciesAffinity_PlayMode()
        {
            string[] catalogGuids = AssetDatabase.FindAssets("t:ResourceProductionCatalog");
            Assert.Greater(catalogGuids.Length, 0, "ResourceProductionCatalog asset must exist.");
            var catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
            Assert.IsNotNull(catalog, "ResourceProductionCatalog must load cleanly.");

            NatureHabitatDefinition pickedHabitat = null;
            SpeciesMappingEntry mismatchedSpecies = null;
            foreach (var h in catalog.habitats)
            {
                if (h == null || h.natureCard == null || h.affinity == BiomeAffinity.None) continue;
                foreach (var s in catalog.speciesRegistry.entries)
                {
                    if (s != null && s.IsActive && s.creatureCard != null && s.creatureCard.animalSpeciesData != null &&
                        s.GetRole(h.affinity) == AffinityRole.None)
                    {
                        pickedHabitat = h;
                        mismatchedSpecies = s;
                        break;
                    }
                }
                if (pickedHabitat != null) break;
            }
            Assert.IsNotNull(pickedHabitat, "Catalog must contain a valid habitat definition.");
            Assert.IsNotNull(mismatchedSpecies, "Catalog must contain an active species with AffinityRole.None for a biome.");

            var (worldGen, prefabs) = CreateTestWorldGenerator(0);
            var validator = Spawn<HexPlacementValidator>("TestValidator");
            var habMgr = Spawn<HabitatRuntimeManager>("TestHabitatMgr");
            SetPrivateField(habMgr, "catalog", catalog);
            yield return null;

            HexCoordinates[] coords =
            {
                new HexCoordinates(0, 0),
                new HexCoordinates(1, 0),
                new HexCoordinates(0, 1)
            };
            foreach (var c in coords)
            {
                GameObject tile = AddTile(worldGen, prefabs, c, terrainTypeIndex: 0, isLush: true);
                AttachPlacedCard(tile, c, pickedHabitat.natureCard);
            }
            habMgr.RefreshNow();

            bool allowed = validator.ValidatePlacement(coords[0], worldGen, mismatchedSpecies.creatureCard, out _);
            Assert.IsFalse(allowed, "TC-01-05: Mismatched species must be refused on incompatible biome.");
            Assert.AreEqual(
                $"This creature cannot live in {pickedHabitat.affinity} biomes.",
                validator.LastValidationError,
                "TC-01-05: Exact affinity rejection message must be reported.");
        }

        // =========================================================
        // WF-10 (TC-10-02, 03, 04, 05, 07): Land Expansion Rules & Fee Curve
        // =========================================================
        [UnityTest]
        public IEnumerator TC_10_02_03_04_05_07_HexPlacementController_ExpansionRules_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 50);

            var (worldGen, prefabs) = CreateTestWorldGenerator(0);
            var controller = Spawn<HexPlacementController>("TestHexPlacementController");
            var cam = SpawnOverheadCamera(Vector3.zero);
            SetPrivateField(controller, "mainCamera", cam);

            var canvasGo = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            Track(canvasGo);
            var btnGo = new GameObject("CreateBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(canvasGo.transform, false);
            var createBtn = btnGo.GetComponent<Button>();
            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(btnGo.transform, false);
            var createLbl = lblGo.GetComponent<TextMeshProUGUI>();

            SetPrivateField(controller, "worldGenerator", worldGen);
            SetPrivateField(controller, "terrainPrefabs", prefabs);
            SetPrivateField(controller, "createLandButton", createBtn);
            SetPrivateField(controller, "createLandButtonText", createLbl);

            // 1-hex deterministic expansion cluster so steps at (1,0), (2,0), (3,0) stay clean and adjacent
            var unitCluster = TrackAsset(ScriptableObject.CreateInstance<HexClusterData>());
            unitCluster.tiles = new List<HexTileData>
            {
                new HexTileData { relativeCoord = new HexCoordinates(0, 0), prefabIndex = 0, heightLevel = 0 }
            };

            yield return null;

            AddTile(worldGen, prefabs, new HexCoordinates(0, 0), terrainTypeIndex: 0, isLush: false);
            controller.RegisterClusterCenter(new HexCoordinates(0, 0));

            // TC-10-02: 0 expansion charges -> "Create (Locked)" and non-interactable
            controller.ResetExpansionCharges();
            Assert.IsFalse(createBtn.interactable, "TC-10-02: Create button must be disabled when charges == 0.");
            Assert.AreEqual("Create (Locked)", createLbl.text, "TC-10-02: Button label must read 'Create (Locked)'.");
            controller.StartPlacement(unitCluster);
            Assert.IsFalse(GetPrivateField<bool>(controller, "isInPlacementMode"), "TC-10-02: StartPlacement must refuse at 0 charges.");

            // TC-10-03: 1 charge, 50 Coins (< 80 required) -> refused, 0 tiles, 0 Coins spent
            controller.AddExpansionCharge(1);
            int tileCountBefore = worldGen.MapTiles.Count;
            controller.StartPlacement(unitCluster);
            Assert.IsFalse(GetPrivateField<bool>(controller, "isInPlacementMode"), "TC-10-03: StartPlacement must refuse when Coins < 80.");
            Assert.AreEqual(tileCountBefore, worldGen.MapTiles.Count, "TC-10-03: No tiles added when Coins insufficient.");
            Assert.AreEqual(50, wallet.Balance, "TC-10-03: Balance must stay 50.");

            // TC-10-07: Open expansion preview then Cancel -> Coins & charge intact
            SetWalletBalance(wallet, 1000);
            controller.StartPlacement(unitCluster);
            Assert.IsTrue(GetPrivateField<bool>(controller, "isInPlacementMode"), "TC-10-07: Preview mode must open when charges & Coins suffice.");
            controller.CancelPlacement();
            Assert.IsFalse(GetPrivateField<bool>(controller, "isInPlacementMode"), "TC-10-07: CancelPlacement must close preview.");
            Assert.AreEqual(1, controller.AvailableExpansionCharges, "TC-10-07: Charge must not be consumed on cancel.");
            Assert.AreEqual(1000, wallet.Balance, "TC-10-07: Coins must not be charged on cancel.");

            // TC-10-04: Invalid overlapping (0,0) or disconnected (50,50) center -> nothing placed/charged
            controller.StartPlacement(unitCluster);
            Assert.IsFalse((bool)InvokePrivate(controller, "IsRegionPlacementValid", new HexCoordinates(0, 0)),
                "TC-10-04: Overlapping existing land must be rejected.");
            Assert.IsFalse((bool)InvokePrivate(controller, "IsRegionPlacementValid", new HexCoordinates(50, 50)),
                "TC-10-04: Disconnected center must be rejected.");
            SetPrivateField(controller, "currentHoverHex", new HexCoordinates(0, 0));
            InvokePrivate(controller, "ConfirmPlacement");
            Assert.AreEqual(1000, wallet.Balance, "TC-10-04: Invalid ConfirmPlacement must charge 0 Coins.");
            Assert.AreEqual(1, controller.AvailableExpansionCharges, "TC-10-04: Invalid ConfirmPlacement must keep charge.");
            controller.CancelPlacement();

            // TC-10-05: 3 paid expansions charge 80, 130, 220 Coins respectively (total 430)
            controller.AddExpansionCharge(2); // total 3 charges
            int[] expectedFees = { 80, 130, 220 };
            for (int step = 0; step < 3; step++)
            {
                Assert.AreEqual(expectedFees[step], controller.GetNextExpansionCoinCost(), $"TC-10-05 step {step + 1} cost mismatch.");
                int before = wallet.Balance;
                controller.StartPlacement(unitCluster);
                SetPrivateField(controller, "currentHoverHex", new HexCoordinates(step + 1, 0));
                InvokePrivate(controller, "ConfirmPlacement");
                Assert.AreEqual(before - expectedFees[step], wallet.Balance, $"TC-10-05 step {step + 1} deduction mismatch.");
                Assert.IsTrue(worldGen.MapTiles.ContainsKey(new HexCoordinates(step + 1, 0)), $"TC-10-05 step {step + 1} tile must be created.");
            }
            Assert.AreEqual(0, controller.AvailableExpansionCharges, "All 3 charges consumed cleanly.");
            Assert.AreEqual("Create (Locked)", createLbl.text, "Button locks again after spending all charges.");
        }

        // =========================================================
        // WF-13 (TC-13-02, 03, 04, 05): River Placement Validator Guards
        // =========================================================
        [UnityTest]
        public IEnumerator TC_13_02_03_04_05_HexPlacementValidator_RiverGuards_PlayMode()
        {
            var (worldGen, prefabs) = CreateTestWorldGenerator(0);
            var validator = Spawn<HexPlacementValidator>("TestValidator");
            var riverMgr = Spawn<RiverNetworkManager>("TestRiverMgr");
            yield return null;

            CardData riverCard = CreateCard("River", "River", CardType.Special);
            riverCard.isRiverCard = true;
            CardData natureCard = CreateCard("Leafwood_Test", "Leafwood", CardType.Terrain);

            // (0,0) empty Low-tier land
            GameObject emptyLowTile = AddTile(worldGen, prefabs, new HexCoordinates(0, 0), terrainTypeIndex: 0, isLush: true);
            // (1,0) Mid-tier land with biome + existing stream
            GameObject midStreamTile = AddTile(worldGen, prefabs, new HexCoordinates(1, 0), terrainTypeIndex: 1, isLush: true);
            AttachPlacedCard(midStreamTile, new HexCoordinates(1, 0), natureCard);
            var segObj = new GameObject("RiverSeg_1_0");
            segObj.transform.SetParent(midStreamTile.transform, false);
            var seg = segObj.AddComponent<RiverTileSegment>();
            seg.placedHex = new HexCoordinates(1, 0);
            seg.isOrigin = true;
            yield return null;
            riverMgr.IndexExistingRivers();
            Assert.AreSame(riverMgr, RiverNetworkManager.Instance, "TC-13 setup: RiverNetworkManager.Instance must match test riverMgr.");
            Assert.IsTrue(riverMgr.HasRiver(new HexCoordinates(1, 0)), "TC-13 setup: (1,0) stream segment must be indexed.");

            // (2,0) High-tier land with biome next to Mid-tier (1,0)
            GameObject highTile = AddTile(worldGen, prefabs, new HexCoordinates(2, 0), terrainTypeIndex: 2, isLush: true);
            AttachPlacedCard(highTile, new HexCoordinates(2, 0), natureCard);

            // (10,10) isolated Low-tier land with biome (no neighboring streams)
            GameObject lowBiomeTile = AddTile(worldGen, prefabs, new HexCoordinates(10, 10), terrainTypeIndex: 0, isLush: true);
            AttachPlacedCard(lowBiomeTile, new HexCoordinates(10, 10), natureCard);

            // TC-13-02: River on empty land (no biome or settlement)
            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(0, 0), worldGen, riverCard, out _));
            Assert.AreEqual("Must place a Biome or Settlement card before opening a stream!", validator.LastValidationError, "TC-13-02 failed.");

            // TC-13-03: River on tile that already has stream
            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(1, 0), worldGen, riverCard, out _));
            Assert.AreEqual("This tile already has a stream!", validator.LastValidationError, "TC-13-03 failed.");

            // TC-13-04: New river source on Low Tier tile
            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(10, 10), worldGen, riverCard, out _));
            Assert.AreEqual(
                "River source must start from Middle Tier (hill) or High Tier (mountain) for downstream slope!",
                validator.LastValidationError,
                "TC-13-04 failed.");

            // TC-13-05: Continue river uphill from Mid Tier (1,0) to High Tier (2,0)
            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(2, 0), worldGen, riverCard, out _));
            Assert.AreEqual("Water cannot flow uphill to a higher elevation!", validator.LastValidationError, "TC-13-05 failed.");
        }

        // =========================================================
        // WF-14 (TC-14-03): Settlement Occupancy & Creature Separation Guards
        // =========================================================
        [UnityTest]
        public IEnumerator TC_14_03_HexPlacementValidator_SettlementGuards_PlayMode()
        {
            var (worldGen, prefabs) = CreateTestWorldGenerator(0);
            var validator = Spawn<HexPlacementValidator>("TestValidator");
            yield return null;

            CardData settlementCard = CreateCard("Granary_Test", "Granary Post", CardType.Building);
            settlementCard.isSettlementCard = true;
            settlementCard.buildingTypeId = BuildingRules.GranaryPostTypeId;
            CardData creatureCard = CreateCard("creature_deer", "Bramblet", CardType.Creature);

            // (0,0) Lush tile occupied by Creature
            GameObject creatureTile = AddTile(worldGen, prefabs, new HexCoordinates(0, 0), terrainTypeIndex: 0, isLush: true);
            AttachPlacedCard(creatureTile, new HexCoordinates(0, 0), creatureCard);

            // (1,0) Lush tile already occupied by SettlementTile
            GameObject settlementTile = AddTile(worldGen, prefabs, new HexCoordinates(1, 0), terrainTypeIndex: 0, isLush: true);
            settlementTile.AddComponent<SettlementTile>().Coordinates = new HexCoordinates(1, 0);

            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(0, 0), worldGen, settlementCard, out _));
            Assert.AreEqual("Buildings and creatures cannot share a tile.", validator.LastValidationError, "TC-14-03 creature guard failed.");

            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(1, 0), worldGen, settlementCard, out _));
            Assert.AreEqual("This tile already has a settlement!", validator.LastValidationError, "TC-14-03 existing settlement guard failed.");
        }

        // =========================================================
        // WF-15 (TC-15-04, TC-15-05, TC-15-08): Rain/Disaster Guards & Concurrency Cap
        // =========================================================
        [UnityTest]
        public IEnumerator TC_15_04_05_08_DisasterValidatorAndConcurrency_PlayMode()
        {
            Spawn<GameTimeRuntime>("TestGameTime");
            var (worldGen, prefabs) = CreateTestWorldGenerator(0);
            var validator = Spawn<HexPlacementValidator>("TestValidator");
            var disasterMgr = Spawn<DisasterRuntimeManager>("TestDisasterMgr");
            yield return null;

            // Clone DisasterBalance into memory so project asset is never mutated
            var origBalance = GetPrivateField<DisasterBalance>(disasterMgr, "balance");
            Assert.IsNotNull(origBalance, "DisasterRuntimeManager must resolve DisasterBalance.");
            var balance = TrackAsset(ScriptableObject.Instantiate(origBalance));
            balance.maxConcurrentDisasters = 1;
            balance.enableAutoSpawn = true;
            SetPrivateField(disasterMgr, "balance", balance);

            GameObject lushCleanTile = AddTile(worldGen, prefabs, new HexCoordinates(0, 0), terrainTypeIndex: 0, isLush: true);
            var lushPrefab = CreateDummyTilePrefab("Tile_Lush", 1.0f);
            var dryPrefab = CreateDummyTilePrefab("Tile_Arid", 1.0f);

            CardData rainCard = CreateCard("Rain", "Rain", CardType.Special);
            rainCard.replacesTile = true;
            rainCard.transformRules.Add(new CardData.TileTransformPair
            {
                aridTilePrefab = dryPrefab,
                lushTilePrefab = lushPrefab
            });

            CardData natureCard = CreateCard("Leafwood_Test", "Leafwood", CardType.Terrain);

            // TC-15-04: Rain on already-lush tile with no disaster
            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(0, 0), worldGen, rainCard, out _));
            Assert.AreEqual(
                "This tile has no disaster and is already lush, no need for rain",
                validator.LastValidationError,
                "TC-15-04 failed.");

            // TC-15-05: Active ForestFire blocks placing regular Nature card on tile
            GameObject burningTile = AddTile(worldGen, prefabs, new HexCoordinates(1, 0), terrainTypeIndex: 0, isLush: true);
            var dState = TileDisasterState.Ensure(burningTile);
            dState.coordinates = new HexCoordinates(1, 0);
            dState.Mark(DisasterKind.ForestFire, "dis_fire_01");

            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(1, 0), worldGen, natureCard, out _));
            Assert.AreEqual(
                "A disaster is currently active on this tile, cannot place card!",
                validator.LastValidationError,
                "TC-15-05 failed.");

            // TC-15-08: When 1 disaster is already active (maxConcurrentDisasters=1), TickSpawn cannot start a second disaster
            var disastersDict = GetPrivateField<IDictionary>(disasterMgr, "disasters");
            var activeList = GetPrivateField<List<DisasterInstance>>(disasterMgr, "activeList");
            Assert.IsNotNull(disastersDict, "disasters map must exist on DisasterRuntimeManager.");
            Assert.IsNotNull(activeList, "activeList must exist on DisasterRuntimeManager.");
            var activeFire = new DisasterInstance
            {
                instanceId = "dis_fire_01",
                kind = DisasterKind.ForestFire,
                origin = new HexCoordinates(1, 0),
                remainingSeconds = 60.0
            };
            disastersDict["dis_fire_01"] = activeFire;
            activeList.Add(activeFire);

            SetPrivateField(disasterMgr, "nextSpawnAt", 0.0);
            InvokePrivate(disasterMgr, "TickSpawn", 9999.0);
            Assert.AreEqual(1, disasterMgr.ActiveDisasters.Count, "TC-15-08: Second disaster must not start while 1 is active.");
        }

        // =========================================================
        // WF-04 (TC-04-12): Read-only VisitWorld blocks Placement, Harvest & Feeding
        // =========================================================
        [UnityTest]
        public IEnumerator TC_04_12_VisitMode_BlocksPlacementHarvestAndFeeding_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 200);
            Spawn<GameTimeRuntime>("TestGameTime");
            var inventory = Spawn<ResourceInventory>("TestInventory");
            var careMgr = Spawn<CreatureCareManager>("TestCareMgr");
            var (worldGen, prefabs) = CreateTestWorldGenerator(0);
            var validator = Spawn<HexPlacementValidator>("TestValidator");
            var singleCtrl = Spawn<HexSinglePlacementController>("TestSinglePlacement");
            var cam = SpawnOverheadCamera(Vector3.zero);
            SetPrivateField(singleCtrl, "worldGenerator", worldGen);
            SetPrivateField(singleCtrl, "validator", validator);
            SetPrivateField(singleCtrl, "mainCamera", cam);

            string[] catalogGuids = AssetDatabase.FindAssets("t:ResourceProductionCatalog");
            var catalog = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
            var prodGo = new GameObject("TestProdHost");
            Track(prodGo);
            var habMgr = prodGo.AddComponent<HabitatRuntimeManager>();
            SetPrivateField(habMgr, "catalog", catalog);
            var prodRuntime = prodGo.AddComponent<ResourceProductionRuntime>();
            SetPrivateField(prodRuntime, "habitatManager", habMgr);
            SetPrivateField(prodRuntime, "inventory", inventory);
            yield return null;

            GameObject tile0 = AddTile(worldGen, prefabs, new HexCoordinates(0, 0), terrainTypeIndex: 0, isLush: true);
            CardData natureCard = CreateCard("Leafwood_VisitTest", "Leafwood", CardType.Terrain, fee: 10);

            WorldLaunch.OpenVisit("visit_target_owner");
            Assert.IsTrue(WorldLaunch.IsVisit, "WorldLaunch.IsVisit must be active.");

            // Placement blocked in Visit mode
            singleCtrl.StartPreview(natureCard);
            SetPrivateField(singleCtrl, "isHoveringValidTile", true);
            SetPrivateField(singleCtrl, "currentHoverHex", new HexCoordinates(0, 0));
            Assert.IsFalse(singleCtrl.TryConfirmPlacement(natureCard, out _), "TC-04-12: Card placement must fail during Visit.");
            Assert.AreEqual(0, tile0.GetComponentsInChildren<PlacedCard>(true).Length, "Tile must stay unmodified during Visit.");
            Assert.AreEqual(200, wallet.Balance, "No fee charged during Visit.");

            // Care & Feeding blocked in Visit mode
            Assert.IsFalse(careMgr.CareCreature("any_pet", out _), "TC-04-12: CreatureCareManager must block care during Visit.");
            bool fed = prodRuntime.DepositCreatureFood("hab_1", "pet_1", "resource.leafwood.dried_raspberries", 1, out string feedReason);
            Assert.IsFalse(fed, "TC-04-12: Feeding from warehouse must fail during Visit.");
            Assert.AreEqual("You can't feed creatures on another player's island.", feedReason);

            WorldLaunch.OpenOwn("playmode_placement_tester");
        }

        // =========================================================
        // WF-10 (TC-10-06): Wet Island Expansion Grants 3 Wet Nature + 6 Rain
        // =========================================================
        [UnityTest]
        public IEnumerator TC_10_06_HexPlacementController_WetIslandExpansionGrantsKit_PlayMode()
        {
            var wallet = Spawn<CurrencyWallet>("TestWallet");
            SetWalletBalance(wallet, 500);
            var (worldGen, prefabs) = CreateTestWorldGenerator(0);

            CardData wetNature = CreateCard("Wet_Lilywater_Test", "Lilywater", CardType.Terrain);
            CardData rainCard = CreateCard("Rain", "Rain", CardType.Special);
            rainCard.replacesTile = true;

            var catalog = TrackAsset(ScriptableObject.CreateInstance<LumiWorld.Acs.Islands.IslandCatalog>());
            catalog.islands = new List<LumiWorld.Acs.Islands.IslandDefinition>
            {
                new LumiWorld.Acs.Islands.IslandDefinition
                {
                    id = "starter",
                    displayName = "Starter",
                    center = new HexCoordinates(0, 0),
                    expansionRadius = 6,
                    clusterRadius = 1,
                    dryTiles = prefabs
                },
                new LumiWorld.Acs.Islands.IslandDefinition
                {
                    id = "wet",
                    displayName = "Wet Island",
                    center = new HexCoordinates(40, 0),
                    expansionRadius = 6,
                    clusterRadius = 1,
                    unlockCoins = 200,
                    startingNature = new[] { wetNature },
                    rainCard = rainCard,
                    startingRain = 6,
                    dryTiles = prefabs
                }
            };

            // Initialize IslandRuntimeManager with catalog BEFORE Awake fires
            var irmGo = new GameObject("TestIslandRuntime");
            Track(irmGo);
            irmGo.SetActive(false);
            var irm = irmGo.AddComponent<LumiWorld.Acs.Islands.IslandRuntimeManager>();
            SetPrivateField(irm, "catalog", catalog);
            irmGo.SetActive(true);

            // Spawn minimal CardDeskController capable of AddRewardCard
            var deskCanvas = new GameObject("TestDeskCanvas", typeof(RectTransform), typeof(Canvas));
            Track(deskCanvas);
            deskCanvas.SetActive(false);
            var containerGo = new GameObject("CardContainer", typeof(RectTransform));
            containerGo.transform.SetParent(deskCanvas.transform, false);
            var cardPrefab = new GameObject("CardPrefab", typeof(RectTransform), typeof(CardUI));
            cardPrefab.SetActive(false);
            Track(cardPrefab);
            var desk = deskCanvas.AddComponent<CardDeskController>();
            SetPrivateField(desk, "cardContainer", containerGo.transform);
            SetPrivateField(desk, "cardPrefab", cardPrefab);
            SetPrivateField(desk, "dealStarterHand", false);
            SetPrivateField(desk, "startingCards", new List<CardData>());
            deskCanvas.SetActive(true);

            var controller = Spawn<HexPlacementController>("TestHexPlacementController");
            var cam = SpawnOverheadCamera(HexMetrics.HexToWorldPosition(new HexCoordinates(40, 0), 0f));
            SetPrivateField(controller, "worldGenerator", worldGen);
            SetPrivateField(controller, "terrainPrefabs", prefabs);
            SetPrivateField(controller, "mainCamera", cam);
            SetPrivateField(controller, "landPlacementRewardCards", new List<CardData> { wetNature });

            HexClusterData wetCluster = TrackAsset(HexClusterData.CreateSampleCluster(1));

            yield return null;

            // Unlock "wet" island and switch active island to "wet"
            var access = GetPrivateField<LumiWorld.Acs.Islands.IslandAccessService>(irm, "access");
            Assert.IsNotNull(access, "IslandAccessService must initialize.");
            access.Discover("wet");
            Assert.AreEqual(LumiWorld.Acs.Islands.IslandUnlockResult.Success, access.Unlock("wet", 0));
            typeof(LumiWorld.Acs.Islands.IslandRuntimeManager).GetProperty("ActiveIslandId")?.SetValue(irm, "wet");

            // Seed Wet radius-1 cluster at (40,0) and expand onto the adjacent super-hex cluster center
            HexCoordinates wetOrigin = new HexCoordinates(40, 0);
            for (int q = -1; q <= 1; q++)
            {
                int rMin = Mathf.Max(-1, -1 - q);
                int rMax = Mathf.Min(1, 1 - q);
                for (int r = rMin; r <= rMax; r++)
                {
                    AddTile(worldGen, prefabs, new HexCoordinates(wetOrigin.Q + q, wetOrigin.R + r), terrainTypeIndex: 0, isLush: false);
                }
            }
            controller.RegisterClusterCenter(wetOrigin);
            controller.AddExpansionCharge(1);

            HexCoordinates[] superOffsets = HexPlacementController.GetSuperHexOffsets(1);
            HexCoordinates targetClusterCenter = wetOrigin + superOffsets[0];
            controller.StartPlacement(wetCluster);
            SetPrivateField(controller, "currentHoverHex", targetClusterCenter);
            InvokePrivate(controller, "ConfirmPlacement");

            Assert.AreEqual(3, desk.GetHeldCount(wetNature.cardID), "TC-10-06: Wet expansion must grant 3 copies of Wet Nature.");
            Assert.AreEqual(6, desk.GetHeldCount(rainCard.cardID), "TC-10-06: Wet expansion must grant 6 Rain cards.");
        }

        // =========================================================
        // WF-14 (TC-14-02): Non-settlement Building vs Settlement Dry-Tile Rules
        // =========================================================
        [UnityTest]
        public IEnumerator TC_14_02_HexPlacementValidator_BuildingAndSettlementRules_PlayMode()
        {
            var (worldGen, prefabs) = CreateTestWorldGenerator(0);
            var validator = Spawn<HexPlacementValidator>("TestValidator");
            yield return null;

            AddTile(worldGen, prefabs, new HexCoordinates(0, 0), terrainTypeIndex: 0, isLush: false);

            // Standard Building card (isSettlementCard = false, prefab assigned) requires Terrain first
            CardData genericBuilding = CreateCard("Building_Generic_Test", "Watchtower", CardType.Building);
            genericBuilding.isSettlementCard = false;
            genericBuilding.prefabToPlace = prefabs[0];
            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(0, 0), worldGen, genericBuilding, out _));
            Assert.AreEqual("Must place a Terrain card before placing a building.", validator.LastValidationError,
                "TC-14-02 generic Building rule failed.");

            // Settlement card (isSettlementCard = true) requires watered Lush tile (not Terrain)
            CardData settlementCard = CreateCard("Granary_Test", "Granary Post", CardType.Building);
            settlementCard.isSettlementCard = true;
            settlementCard.buildingTypeId = BuildingRules.GranaryPostTypeId;
            Assert.IsFalse(validator.ValidatePlacement(new HexCoordinates(0, 0), worldGen, settlementCard, out _));
            Assert.AreEqual("This tile is dry and arid. You must water it with a Rain card first!", validator.LastValidationError,
                "TC-14-02 Settlement dry-tile rule failed.");
        }
    }
}
