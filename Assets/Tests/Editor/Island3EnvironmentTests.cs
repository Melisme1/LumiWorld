using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using LumiWorld.Acs;
using LumiWorld.Acs.Islands;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LumiWorld.Tests.Editor
{
    public class Island3EnvironmentTests
    {
        private const string Region = "desert";
        private const string ScenePath = "Assets/Scenes/MapBuilding.unity";

        [Test]
        public void Island3CatalogResolvesAllTerrainAndNature()
        {
            var islands = AssetDatabase.LoadAssetAtPath<IslandCatalog>("Assets/Acs/Data/Islands/IslandCatalog.asset");
            var production = AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>("Assets/Acs/Data/Definitions/ResourceProductionCatalog.asset");
            var tiles = AssetDatabase.LoadAssetAtPath<TileCatalog>("Assets/Data/Save/TileCatalog.asset");
            var island = islands.Find(Region);
            Assert.That(island.habitatIsland, Is.EqualTo(HabitatIsland.Arid));
            Assert.That(island.prerequisiteIsland, Is.EqualTo("wet"));
            Assert.That(island.reclamationObstacles, Has.Length.EqualTo(5));
            Assert.That(island.reclamationObstacles, Has.All.Not.Null);
            var prefabs = island.terrainZones.SelectMany(zone => zone.tiles).Distinct().ToArray();
            Assert.That(prefabs, Has.Length.EqualTo(9));
            foreach (var tile in prefabs)
                Assert.That(tiles.Find(tiles.KeyOf(tile)), Is.EqualTo(tile), tile.name);
            Assert.That(island.startingNature, Has.Length.EqualTo(4));
            var wind = island.startingTools.Single(c => c.IsWindSweep());
            Assert.That(wind.cardImage, Is.Not.Null);
            Assert.That(wind.cardImage.rect.size, Is.EqualTo(new Vector2(1024, 1536)));
            Assert.That(wind.IsRainCard(), Is.False);
            Assert.That(wind.islandId, Is.EqualTo(Region));
            Assert.That(island.allowsRain, Is.False);
            Assert.That(island.startingTools.Any(c => c.IsRainCard()), Is.False);
            var validation = ResourceCatalogValidator.Validate(production, requireCompleteDesignReference: true);
            Assert.That(validation.IsValid, Is.True, string.Join("\n", validation.errors));
            foreach (var aff in new[] { BiomeAffinity.Sundunes, BiomeAffinity.Savannah, BiomeAffinity.Oasis, BiomeAffinity.Ember })
            {
                Assert.That(production.GetResources(aff, ResourceTier.Tier1).Count(), Is.EqualTo(4), $"{aff} T1 count");
                Assert.That(production.GetResources(aff, ResourceTier.Tier2).Count(), Is.EqualTo(2), $"{aff} T2 count");
            }
            var balance = Resources.Load<DisasterBalance>("DisasterBalance");
            Assert.That(balance.CanBeCuredByRain(DisasterKind.Sandstorm), Is.True);
            Assert.That(DisasterCatalog.RequiredRainStrength(DisasterKind.Sandstorm), Is.EqualTo((int)DisasterRainStrength.Heavy));
            Assert.That(DisasterCatalog.RequiredRainStrength(DisasterKind.Heatwave), Is.EqualTo((int)DisasterRainStrength.Heavy));
            Assert.That(DisasterCatalog.RequiredRainStrength(DisasterKind.VolcanicEruption), Is.EqualTo((int)DisasterRainStrength.Heavy));
            Assert.That(DisasterCatalog.DestroysTiles(DisasterKind.Sandstorm), Is.True);
            Assert.That(DisasterCatalog.DestroysTiles(DisasterKind.VolcanicEruption), Is.True);
            Assert.That(DisasterCatalog.DestroysTiles(DisasterKind.Heatwave), Is.False);
            Assert.That(DisasterCatalog.DestroysTiles(DisasterKind.Cyclone), Is.False);
            Assert.That(balance.ResolveHarvestMultiplier(DisasterKind.Sandstorm), Is.EqualTo(.5f));
            Assert.That(balance.GetRule(DisasterKind.Sandstorm).spawnByTime, Is.False);
            foreach (var card in island.startingNature)
            {
                Assert.That(card.cardImage, Is.Not.Null, card.cardID);
                Assert.That(production.TryGetHabitat(card.cardID, out var habitat), Is.True, card.cardID);
                Assert.That(habitat.layoutProfile.layers.Length, Is.GreaterThan(0));
                Assert.That(HabitatDataRules.GetIsland(habitat.affinity), Is.EqualTo(HabitatIsland.Arid));
            }
        }

        private sealed class OpenIslands : IIslandAccessStore
        {
            public IslandAccessStage Read(string id) => IslandAccessStage.Unlocked;
            public bool TryDiscover(string id) => false;
            public IslandUnlockResult TryPurchase(string id, int coins) => IslandUnlockResult.AlreadyUnlocked;
        }

        private sealed class WindClock : IDisasterClock
        {
            public double NowSeconds { get; set; }
        }

        [Test]
        public void WindSweepClearsOnlyOnceAndStormExpiresWithoutRain()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var previous = IslandRuntimeManager.Instance;
            var root = new GameObject("Wind test");
            var islands = root.AddComponent<IslandRuntimeManager>();
            var world = root.AddComponent<HexWorldGenerator>();
            var mgr = root.AddComponent<DisasterRuntimeManager>();
            var clock = new WindClock();
            var catalog = AssetDatabase.LoadAssetAtPath<IslandCatalog>("Assets/Acs/Data/Islands/IslandCatalog.asset");
            var center = catalog.Find(Region).center;
            var wind = catalog.Find(Region).startingTools.Single(c => c.IsWindSweep());
            typeof(AuthSession).GetMethod("BeginLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            try
            {
                typeof(IslandRuntimeManager).GetField("catalog", flags).SetValue(islands, catalog);
                typeof(IslandRuntimeManager).GetField("access", flags).SetValue(islands, new IslandAccessService(new OpenIslands()));
                typeof(IslandRuntimeManager).GetMethod("Awake", flags).Invoke(islands, null);
                typeof(DisasterRuntimeManager).GetField("worldGenerator", flags).SetValue(mgr, world);
                typeof(DisasterRuntimeManager).GetField("balance", flags).SetValue(mgr, Resources.Load<DisasterBalance>("DisasterBalance"));
                typeof(DisasterRuntimeManager).GetField("clock", flags).SetValue(mgr, clock);
                typeof(DisasterRuntimeManager).GetField("runtimeReady", flags).SetValue(mgr, true);
                for (int i = -1; i < 6; i++)
                {
                    var hex = i < 0 ? center : center.GetNeighbor(i);
                    var tile = new GameObject("Wind test hex");
                    tile.transform.SetParent(root.transform);
                    tile.AddComponent<HexTileInfo>().coordinates = hex;
                    var state = TileDisasterState.Ensure(tile);
                    typeof(TileDisasterState).GetMethod("OnEnable", flags).Invoke(state, null);
                    world.MapTiles.Add(hex, tile);
                }
                var first = center.GetNeighbor(0);
                var initial = world.MapTiles[first];
                initial.GetComponent<TileDisasterState>().aridity = 1f;
                Assert.That(IslandPlacementRules.CanCardBelongToIsland(wind, "wet"), Is.False);
                Assert.That(mgr.TrySweep(first, initial, 0), Is.True);
                Assert.That(mgr.TrySweep(first, initial, 0), Is.False);
                Assert.That(initial.GetComponent<HexTileInfo>().hasLushEnvironment, Is.True);
                clock.NowSeconds = 11;
                for (int i = 1; i <= 3; i++)
                {
                    var hex = center.GetNeighbor(i);
                    Assert.That(mgr.TrySweep(hex, world.MapTiles[hex], 0), Is.True);
                }
                Assert.That(mgr.ActiveDisasters, Is.Empty, "Expired and rejected sweeps do not count");
                Assert.That(mgr.TrySweep(center, world.MapTiles[center], 0), Is.True);
                Assert.That(mgr.ActiveDisasters.Single().kind, Is.EqualTo(DisasterKind.Sandstorm));
                Assert.That(world.MapTiles.Values.All(t => mgr.GetHarvestMultiplier(t) == .5f), Is.True);
                Assert.That(mgr.ApplyRain(initial, DisasterRainStrength.Light), Is.False);
                Assert.That(mgr.TrySweep(center.GetNeighbor(4), world.MapTiles[center.GetNeighbor(4)], 0), Is.False);
                var snapshot = new DisasterSaveData();
                mgr.CaptureForSave(snapshot);
                Assert.That(snapshot.active.Single().kind, Is.EqualTo("Sandstorm"));
                Assert.That(snapshot.tiles.Count(t => t.marks.Any(mark => mark.kind == "Sandstorm")), Is.EqualTo(7));
                clock.NowSeconds += 10;
                typeof(DisasterRuntimeManager).GetMethod("TickLifecycle", flags).Invoke(mgr, new object[] { clock.NowSeconds });
                float damagedHp = initial.GetComponent<TileDisasterState>().health;
                Assert.That(damagedHp, Is.LessThan(99f).And.GreaterThan(0f));
                Assert.That(mgr.ApplyRain(initial, DisasterRainStrength.Heavy), Is.True);
                Assert.That(mgr.ActiveDisasters, Is.Empty);
                Assert.That(world.MapTiles.Values.All(t => mgr.GetHarvestMultiplier(t) == 1f), Is.True);
                Assert.That(initial.GetComponent<TileDisasterState>().health, Is.LessThan(99f), "Biome HP recovers gradually after curing");
                clock.NowSeconds += 25;
                typeof(DisasterRuntimeManager).GetMethod("TickLifecycle", flags).Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(initial.GetComponent<TileDisasterState>().health, Is.EqualTo(100f).Within(0.1f));
                Assert.That(DisasterRuntimeManager.IsFireFreeIslandTile(center), Is.True, "Ember Dune must be fire-free");
                // Burned + obstacle deadlock prevention: WindSweep & PouringRain can both clear it
                var deadlockedHex = center.GetNeighbor(5);
                var deadlockedTile = world.MapTiles[deadlockedHex];
                var deadState = deadlockedTile.GetComponent<TileDisasterState>();
                deadState.isBurned = true;
                deadState.hasObstacle = true;
                deadState.Mark(DisasterKind.Obstacle, $"Reclamation_{deadlockedHex.Q}_{deadlockedHex.R}");
                Assert.That(mgr.CanSweep(deadlockedHex, deadlockedTile, out _), Is.True, "Wind Sweep clears burned+obstacle tile");
                Assert.That(mgr.ApplyRain(deadlockedTile, DisasterRainStrength.Heavy), Is.True, "Pouring Rain clears burned+obstacle tile");
                Assert.That(deadState.isBurned, Is.False);
                Assert.That(deadState.hasObstacle, Is.False);
            }
            finally
            {
                foreach (var state in root.GetComponentsInChildren<TileDisasterState>())
                    typeof(TileDisasterState).GetMethod("OnDisable", flags).Invoke(state, null);
                Object.DestroyImmediate(root);
                typeof(IslandRuntimeManager).GetProperty("Instance").SetValue(null, previous);
                typeof(AuthSession).GetMethod("ResetLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            }
        }

        [UnityTest]
        public IEnumerator Island3EnvironmentSurvivesSaveReload()
        {
            if (PlayerSettings.productName != "Island3QA" || PlayerSettings.companyName != "LumiWorldQA")
                Assert.Ignore("Run the scene test in the copied Island3QA project with an isolated save.");
            EditorSceneManager.OpenScene(ScenePath);
            yield return new EnterPlayMode();
            yield return RunSceneChecks();
            yield return new ExitPlayMode();
        }

        internal static IEnumerator RunSceneChecks()
        {
            Assert.That(SaveSlot.IsAccount, Is.False);
            float startupDeadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < startupDeadline &&
                (IslandRuntimeManager.Instance == null || CardDeskController.Instance?.HandReady != true))
                yield return null;

            var islands = IslandRuntimeManager.Instance;
            if (islands == null) Assert.Fail("MapBuilding did not initialize IslandRuntimeManager.");
            if (islands.Catalog == null) Assert.Fail("MapBuilding IslandRuntimeManager has no catalog.");
            var island = islands.Catalog.Find(Region);
            if (island == null) Assert.Fail("The runtime catalog has no desert region.");
            var wallet = CurrencyWallet.Instance;
            if (wallet == null) Assert.Fail("MapBuilding did not initialize the wallet.");
            Debug.Log("[Island3 QA] Island catalog and wallet ready.");
            wallet.Add(1500, CoinReason.StarterKit);
            if (!islands.IsUnlocked(Region))
            {
                int before = CurrencyWallet.Instance.Balance;
                if (islands.Stage(Region) == IslandAccessStage.Hidden)
                    Assert.That(islands.DiscoverForEditor(Region), Is.True);
                else
                {
                    islands.FocusIsland(Region);
                    islands.RequestUnlock(Region);
                }
                float deadline = Time.realtimeSinceStartup + 8f;
                while (Time.realtimeSinceStartup < deadline && !GameDialogUI.IsAnyOpen) yield return null;
                var confirm = Object.FindObjectsByType<Button>().FirstOrDefault(button =>
                    button.name == "ConfirmBtn" &&
                    button.GetComponentsInChildren<TMP_Text>().Any(label => label.text == $"Open · {island.unlockCoins} Coins"));
                Assert.That(confirm, Is.Not.Null, "Unlock confirmation appears after discovery");
                confirm.onClick.Invoke();
                Assert.That(CurrencyWallet.Instance.Balance, Is.EqualTo(before - island.unlockCoins));
            }

            float focusDeadline = Time.realtimeSinceStartup + 8f;
            while (islands.ActiveIslandId != Region && Time.realtimeSinceStartup < focusDeadline)
                yield return null;
            var world = Object.FindAnyObjectByType<HexWorldGenerator>();
            Assert.That(world.MapTiles.Count(kv => islands.IslandAt(kv.Key) == Region), Is.EqualTo(19));
            var raise = island.startingTools.Single(c => c.elevationChange == 1);
            var lower = island.startingTools.Single(c => c.elevationChange == -1);
            var terraformHex = island.center + new HexCoordinates(1, 0);
            Assert.That(IslandPlacementRules.TryTerraform(raise, terraformHex, world), Is.True);
            Assert.That(world.MapTiles[terraformHex].GetComponent<HexTileInfo>().ElevationLevel, Is.EqualTo(1));
            Assert.That(IslandPlacementRules.TryTerraform(lower, terraformHex, world), Is.True);

            var controller = HexSinglePlacementController.Instance;
            Assert.That(islands.ActiveIslandId, Is.EqualTo(Region));
            var expansion = HexPlacementController.Instance;
            expansion.AddExpansionCharge();
            expansion.StartPlacement();
            var expansionCenter = island.center + HexPlacementController.GetSuperHexOffsets(island.clusterRadius)[0];
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(HexPlacementController).GetField("currentHoverHex", fields).SetValue(expansion, expansionCenter);
            typeof(HexPlacementController).GetMethod("ConfirmPlacement", fields).Invoke(expansion, null);
            Assert.That(world.MapTiles.ContainsKey(expansionCenter), Is.True, "Expansion places new land");
            var obstacle = world.MapTiles.First(kv => kv.Value.GetComponent<TileDisasterState>()?.hasObstacle == true &&
                kv.Key.DistanceTo(expansionCenter) == 2);
            Assert.That(IslandPlacementRules.CanTerraformTile(raise, obstacle.Key, obstacle.Value, 1, out _), Is.False);
            var disasters = DisasterRuntimeManager.Instance;
            var wind = island.startingTools.Single(c => c.IsWindSweep());
            Assert.That(CardDeskController.Instance.GetHeldCount(wind.cardID), Is.GreaterThan(0));
            Assert.That(disasters.ApplyRain(obstacle.Value, DisasterRainStrength.Heavy), Is.False);
            int funds = wallet.Balance;
            Assert.That(Place(controller, wind, obstacle.Key), Is.True);
            Assert.That(obstacle.Value.GetComponent<TileDisasterState>().hasObstacle, Is.False);
            Assert.That(Place(controller, wind, obstacle.Key), Is.False, "Cannot sweep the cleared hex twice");
            Assert.That(wallet.Balance, Is.EqualTo(funds - wind.placementFee));
            var targets = world.MapTiles.Where(kv => kv.Key.DistanceTo(expansionCenter) == 2 &&
                disasters.CanSweep(kv.Key, kv.Value, out _)).Take(3).ToList();
            Assert.That(targets.Count, Is.EqualTo(3));
            foreach (var target in targets)
                Assert.That(Place(controller, wind, target.Key), Is.True);
            var storm = disasters.ActiveDisasters.Single(a => a.kind == DisasterKind.Sandstorm);
            Assert.That(storm.origin, Is.EqualTo(targets.Last().Key));
            var sandTiles = world.MapTiles.Where(kv => kv.Value.GetComponent<TileDisasterState>()?.Has(DisasterKind.Sandstorm) == true).ToList();
            Assert.That(sandTiles.Count, Is.InRange(1, 7));
            Assert.That(sandTiles.All(kv => islands.IslandAt(kv.Key) == Region && kv.Key.DistanceTo(storm.origin) <= 1), Is.True);
            Assert.That(disasters.GetHarvestMultiplier(targets.Last().Value), Is.EqualTo(.5f));
            Assert.That(disasters.ApplyRain(targets.Last().Value, DisasterRainStrength.Light), Is.False);
            var snapshot = new DisasterSaveData();
            disasters.CaptureForSave(snapshot);
            Assert.That(snapshot.active.Any(a => a.kind == "Sandstorm"), Is.True);
            Assert.That(disasters.ApplyRain(targets.Last().Value, DisasterRainStrength.Heavy), Is.True);
            yield return null;
            yield return null;
            Assert.That(sandTiles.Any(kv => kv.Value.GetComponent<TileDisasterState>().Has(DisasterKind.Sandstorm)), Is.False);
            Assert.That(disasters.GetHarvestMultiplier(targets.Last().Value), Is.EqualTo(1f));

            var origins = new[] { new HexCoordinates(-2, 0), new HexCoordinates(0, -2),
                new HexCoordinates(0, 1), new HexCoordinates(2, -2) };
            var offsets = new[] { new HexCoordinates(0, 0), new HexCoordinates(1, 0), new HexCoordinates(0, 1) };
            for (int i = 0; i < island.startingNature.Length; i++)
            {
                var card = island.startingNature[i];
                var home = island.center + origins[i];
                foreach (var offset in offsets)
                {
                    var hex = home + offset;
                    if (!world.MapTiles.ContainsKey(hex))
                    {
                        Assert.That(islands.IslandAt(hex), Is.EqualTo(Region));
                        world.CreateTile(hex, island.TerrainAt(hex)[0], 0, true, Quaternion.identity);
                    }
                    Assert.That(Place(controller, card, hex), Is.True, $"{card.cardID} at {hex}");
                    yield return null;
                }
            }
            Assert.That(HabitatRuntimeManager.TryGetActive(out var habitats), Is.True);
            habitats.RefreshNow();
            foreach (var card in island.startingNature)
                Assert.That(habitats.Habitats.Any(h => h.natureCardId == card.cardID && h.HexCount == 3), Is.True, card.cardID);
            Assert.That(world.MapTiles.Where(kv => islands.IslandAt(kv.Key) == Region)
                .Any(kv => kv.Value.GetComponent<HexTileInfo>()?.biomeSurface?.HasWaterSurface == true), Is.True);
            var camera = Object.FindAnyObjectByType<HexCameraController>();
            var panel = HabitatCreaturePanelUI.Instance;
            Assert.That(panel, Is.Not.Null);
            var screenshotDirectory = System.Environment.GetEnvironmentVariable("LUMIWORLD_ISLAND3_EVIDENCE");
            for (int i = 0; i < origins.Length; i++)
            {
                var hex = island.center + origins[i];
                var habitat = habitats.FindHabitatByHex(hex);
                Assert.That(habitat, Is.Not.Null);
                Assert.That(Physics.Raycast(HexMetrics.HexToWorldPosition(hex, 20f), Vector3.down, 40f), Is.True);
                panel.OpenForHabitat(habitat);
                Assert.That(panel.IsOpen, Is.True, island.startingNature[i].cardID);
                panel.ClosePanels();
                if (!string.IsNullOrEmpty(screenshotDirectory) && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    var focus = Vector3.zero;
                    foreach (var member in habitat.members)
                    {
                        var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(world.MapTiles[member.hex]);
                        focus += HexMetrics.HexToWorldPosition(member.hex, height);
                    }
                    focus /= habitat.HexCount;
                    camera.FocusOnTarget(focus, 8f, .35f);
                    yield return new WaitForSecondsRealtime(.6f);
                    Capture(Camera.main, focus, Path.Combine(screenshotDirectory, island.startingNature[i].cardName + ".png"));
                }
            }
            if (!islands.IsUnlocked("wet"))
            {
                Assert.That(islands.DiscoverForEditor("wet"), Is.True);
                float deadline = Time.realtimeSinceStartup + 8f;
                while (!GameDialogUI.IsAnyOpen && Time.realtimeSinceStartup < deadline) yield return null;
                var confirm = Object.FindObjectsByType<Button>().SingleOrDefault(button => button.name == "ConfirmBtn");
                Assert.That(confirm, Is.Not.Null, "Wet Island unlock dialog");
                confirm.onClick.Invoke();
                Assert.That(islands.IsUnlocked("wet"), Is.True);
            }
            var overlay = WorldMapOverlayUI.EnsureInstance();
            foreach (string region in new[] { "starter", "wet", Region })
            {
                overlay.Open(region);
                var go = Object.FindObjectsByType<Button>().SingleOrDefault(button => button.name == "HomeRegion");
                Assert.That(go, Is.Not.Null, $"World Map local navigation for {region}");
                go.onClick.Invoke();
                float deadline = Time.realtimeSinceStartup + 8f;
                while (islands.ActiveIslandId != region && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(islands.ActiveIslandId, Is.EqualTo(region));
            }
            var existingTiles = world.MapTiles.Keys.Where(hex => islands.IslandAt(hex) != Region).ToHashSet();
            var beforeReload = world.MapTiles.Where(kv => islands.IslandAt(kv.Key) == Region)
                .ToDictionary(kv => kv.Key, kv => kv.Value.GetComponent<HexTileInfo>().ElevationLevel);
            Assert.That(WorldSaveSystem.Instance.SaveNow(), Is.True);
            yield return SceneManager.LoadSceneAsync("MapBuilding");
            yield return new WaitForSecondsRealtime(2f);
            world = Object.FindAnyObjectByType<HexWorldGenerator>();
            Assert.That(IslandRuntimeManager.Instance.IsUnlocked(Region), Is.True);
            Assert.That(world.MapTiles.Keys.Where(hex => IslandRuntimeManager.Instance.IslandAt(hex) != Region),
                Is.EquivalentTo(existingTiles));
            foreach (var kv in beforeReload)
                Assert.That(world.MapTiles[kv.Key].GetComponent<HexTileInfo>().ElevationLevel, Is.EqualTo(kv.Value));
            Assert.That(HabitatRuntimeManager.TryGetActive(out habitats), Is.True);
            foreach (var card in island.startingNature)
                Assert.That(habitats.Habitats.Any(h => h.natureCardId == card.cardID && h.HexCount == 3), Is.True, card.cardID);
        }

        private static void Capture(Camera camera, Vector3 focus, string path)
        {
            var target = RenderTexture.GetTemporary(1280, 800, 24);
            var previous = RenderTexture.active;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            try
            {
                camera.transform.position = focus + new Vector3(2.2f, 8.5f, -3.5f);
                camera.transform.LookAt(focus);
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                camera.transform.SetPositionAndRotation(position, rotation);
                RenderTexture.active = previous;
                Object.Destroy(pixels);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static bool Place(HexSinglePlacementController controller, CardData card, HexCoordinates hex)
        {
            controller.StartPreview(card);
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(HexSinglePlacementController).GetField("isHoveringValidTile", fields).SetValue(controller, true);
            typeof(HexSinglePlacementController).GetField("currentHoverHex", fields).SetValue(controller, hex);
            return controller.TryConfirmPlacement(card, out _);
        }
    }
}
