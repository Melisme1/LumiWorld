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
            foreach (var card in island.startingNature)
            {
                Assert.That(card.cardImage, Is.Not.Null, card.cardID);
                Assert.That(production.TryGetHabitat(card.cardID, out var habitat), Is.True, card.cardID);
                Assert.That(habitat.layoutProfile.layers.Length, Is.GreaterThan(0));
                Assert.That(HabitatDataRules.GetIsland(habitat.affinity), Is.EqualTo(HabitatIsland.Arid));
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
            var rain = island.startingTools.Single(c => c.IsRainCard() && !c.isTriangleRain);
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
            for (int attempt = 0; attempt < 4 && obstacle.Value.GetComponent<TileDisasterState>().hasObstacle; attempt++)
                Assert.That(disasters.ApplyRain(obstacle.Value, DisasterRainStrength.Heavy), Is.True);
            Assert.That(obstacle.Value.GetComponent<TileDisasterState>().hasObstacle, Is.False);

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
                        world.CreateTile(hex, island.TerrainAt(hex)[0], 0, false, Quaternion.identity);
                    }
                    Assert.That(Place(controller, rain, hex), Is.True, $"Rain at {hex}");
                    yield return null;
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
