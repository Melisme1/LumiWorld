using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LumiWorld.Acs;
using LumiWorld.Acs.Islands;
using LumiWorld.Acs.TimeSystem;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace LumiWorld.Tests.Editor
{
    /// <summary>
    /// Isolated runtime lifecycle tests for Islands 3 (Ember Dune), 4 (Frostveil), and 5 (Solumbra):
    /// covers real DisasterRuntimeManager ticks, HP floors vs ruins states, ThermalWarmth,
    /// SolumbraShift + Overflip, and Legend Divine Revival.
    /// </summary>
    public class Islands345RuntimeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        private sealed class OpenAllIslands : IIslandAccessStore
        {
            public IslandAccessStage Read(string id) => IslandAccessStage.Unlocked;
            public bool TryDiscover(string id) => false;
            public IslandUnlockResult TryPurchase(string id, int coins) => IslandUnlockResult.AlreadyUnlocked;
        }

        private sealed class FakeClock : IDisasterClock
        {
            public double NowSeconds { get; set; }
        }

        private static (GameObject root, IslandRuntimeManager islands, HexWorldGenerator world, DisasterRuntimeManager mgr, FakeClock clock, IslandCatalog catalog)
            CreateHarness()
        {
            var root = new GameObject("Islands345RuntimeTestRoot");
            root.SetActive(false);
            var islands = root.AddComponent<IslandRuntimeManager>();
            var world = root.AddComponent<HexWorldGenerator>();
            var mgr = root.AddComponent<DisasterRuntimeManager>();
            var clock = new FakeClock();
            var catalog = AssetDatabase.LoadAssetAtPath<IslandCatalog>("Assets/Acs/Data/Islands/IslandCatalog.asset");
            var balance = Resources.Load<DisasterBalance>("DisasterBalance");

            typeof(AuthSession).GetMethod("BeginLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(IslandRuntimeManager).GetField("catalog", Flags)?.SetValue(islands, catalog);
            root.SetActive(true);
            typeof(IslandRuntimeManager).GetField("access", Flags)?.SetValue(islands, new IslandAccessService(new OpenAllIslands()));
            if (!Application.isPlaying)
                typeof(IslandRuntimeManager).GetMethod("Awake", Flags)?.Invoke(islands, null);

            typeof(DisasterRuntimeManager).GetField("worldGenerator", Flags)?.SetValue(mgr, world);
            typeof(DisasterRuntimeManager).GetField("balance", Flags)?.SetValue(mgr, balance);
            typeof(DisasterRuntimeManager).GetField("clock", Flags)?.SetValue(mgr, clock);
            typeof(DisasterRuntimeManager).GetField("runtimeReady", Flags)?.SetValue(mgr, true);

            return (root, islands, world, mgr, clock, catalog);
        }

        private static void CleanupHarness(GameObject root, IslandRuntimeManager previousIslands)
        {
            foreach (var st in root.GetComponentsInChildren<TileDisasterState>(true))
                typeof(TileDisasterState).GetMethod("OnDisable", Flags)?.Invoke(st, null);
            Object.DestroyImmediate(root);
            typeof(IslandRuntimeManager).GetProperty("Instance")?.SetValue(null, previousIslands);
            typeof(AuthSession).GetMethod("ResetLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
        }

        private static GameObject MakeTile(GameObject root, HexWorldGenerator world, HexCoordinates hex, BiomeAffinity affinity)
        {
            var go = new GameObject($"Hex_{hex.Q}_{hex.R}_{affinity}");
            go.transform.SetParent(root.transform);
            var info = go.AddComponent<HexTileInfo>();
            info.coordinates = hex;
            info.hasLushEnvironment = true;
            var st = TileDisasterState.Ensure(go);
            st.coordinates = hex;
            st.affinity = affinity;
            typeof(TileDisasterState).GetMethod("OnEnable", Flags)?.Invoke(st, null);
            world.MapTiles[hex] = go;
            return go;
        }

        [Test]
        public void Island3_EmberDune_Heatwave_And_VolcanicEruption_Lifecycle()
        {
            var prev = IslandRuntimeManager.Instance;
            var (root, _, world, mgr, clock, catalog) = CreateHarness();
            try
            {
                var center = catalog.Find("desert").center;
                var tile = MakeTile(root, world, center, BiomeAffinity.Ember);
                MakeTile(root, world, center.GetNeighbor(0), BiomeAffinity.Ember);
                var st = tile.GetComponent<TileDisasterState>();
                var tick = typeof(DisasterRuntimeManager).GetMethod("TickLifecycle", Flags);

                // 1. Heatwave (45s): halts harvest, non-destructive (25% HP floor), cured by Heavy Rain only
                var heat = mgr.SpawnDisaster(DisasterKind.Heatwave, center);
                Assert.That(heat, Is.Not.Null, "Heatwave should spawn on Ember tile");
                Assert.That(mgr.ApplyRain(tile, DisasterRainStrength.Light), Is.False, "Light Rain cannot cure Heatwave");
                clock.NowSeconds += 35;
                tick.Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(st.isBurned, Is.False, "Heatwave must not burn tiles");
                Assert.That(st.health, Is.GreaterThanOrEqualTo(25f), "Heatwave respects 25% HP floor");
                Assert.That(mgr.ApplyRain(tile, DisasterRainStrength.Heavy), Is.True, "Heavy Rain cures Heatwave");
                Assert.That(mgr.ActiveDisasters, Is.Empty);

                // 2. VolcanicEruption (40s): spawns off volcano center, drops HP to 0% -> Burned Ash; Divine Revival restores cleanly
                var lavaHex = center.GetNeighbor(0);
                var lavaTile = world.MapTiles[lavaHex];
                var lavaSt = lavaTile.GetComponent<TileDisasterState>();
                lavaSt.health = 100f;
                var erupt = mgr.SpawnDisaster(DisasterKind.VolcanicEruption, lavaHex);
                Assert.That(erupt, Is.Not.Null, "VolcanicEruption should spawn on Ember tile off volcano center");
                clock.NowSeconds += 35;
                tick.Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(lavaSt.health, Is.EqualTo(0f).Within(0.01f), "VolcanicEruption drains HP to 0%");
                Assert.That(lavaSt.isBurned, Is.True, "VolcanicEruption leaves Burned Ash");
                Assert.That(mgr.CanReviveTile(lavaHex, lavaTile, out _), Is.True);
                Assert.That(mgr.TryReviveTile(lavaHex, lavaTile, 0), Is.True);
                Assert.That(lavaSt.isBurned, Is.False);
                Assert.That(lavaSt.health, Is.EqualTo(100f).Within(0.01f));
            }
            finally { CleanupHarness(root, prev); }
        }

        [Test]
        public void Island4_Frostveil_FrostGale_Hailstorm_ThermalWarmth_And_FrozenRuins()
        {
            var prev = IslandRuntimeManager.Instance;
            var (root, _, world, mgr, clock, catalog) = CreateHarness();
            try
            {
                var center = catalog.Find("frost").center;
                var tile = MakeTile(root, world, center, BiomeAffinity.Frostspire);
                MakeTile(root, world, center.GetNeighbor(0), BiomeAffinity.Frostspire);
                var st = tile.GetComponent<TileDisasterState>();
                var tick = typeof(DisasterRuntimeManager).GetMethod("TickLifecycle", Flags);

                // 1. FrostGale (45s): non-destructive (25% HP floor), cured cleanly by ThermalWarmth
                var gale = mgr.SpawnDisaster(DisasterKind.FrostGale, center);
                Assert.That(gale, Is.Not.Null, "FrostGale should spawn on Frostveil");
                clock.NowSeconds += 35;
                tick.Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(st.isFrozenRuins, Is.False, "FrostGale must not freeze tile into ruins");
                Assert.That(st.health, Is.GreaterThanOrEqualTo(25f), "FrostGale respects 25% HP floor");
                Assert.That(mgr.CanUseThermalWarmth(center, tile, out _), Is.True);
                Assert.That(mgr.TryUseThermalWarmth(center, tile, 0), Is.True);
                Assert.That(mgr.ActiveDisasters, Is.Empty, "ThermalWarmth clears FrostGale");

                // 2. Hailstorm (40s): drains HP to 0% -> Frozen Ruins; basic Rain rejected; Divine Revival restores
                st.health = 100f;
                var hail = mgr.SpawnDisaster(DisasterKind.Hailstorm, center);
                Assert.That(hail, Is.Not.Null, "Hailstorm should spawn on Frostveil");
                clock.NowSeconds += 35;
                tick.Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(st.health, Is.EqualTo(0f).Within(0.01f), "Hailstorm drains HP to 0%");
                Assert.That(st.isFrozenRuins, Is.True, "Hailstorm creates Frozen Ruins");
                Assert.That(mgr.ApplyRain(tile, DisasterRainStrength.Heavy), Is.False, "Basic Rain cannot clear Frozen Ruins");
                Assert.That(mgr.CanReviveTile(center, tile, out _), Is.True);
                Assert.That(mgr.TryReviveTile(center, tile, 0), Is.True);
                Assert.That(st.isFrozenRuins, Is.False);
                Assert.That(st.health, Is.EqualTo(100f).Within(0.01f));
            }
            finally { CleanupHarness(root, prev); }
        }

        [UnityTest]
        public IEnumerator Island5_Solumbra_Eclipse_SolarStorm_Shift_Overflip_And_Ruins()
        {
            yield return new EnterPlayMode();
            var prev = IslandRuntimeManager.Instance;
            var prevTime = GameTimeRuntime.Instance;
            var (root, _, world, mgr, clock, catalog) = CreateHarness();
            LogAssert.Expect(LogType.Error, "Chưa gán Prefabs vào Terrain Prefabs!");
            if (GameTimeRuntime.Instance == null) root.AddComponent<GameTimeRuntime>();
            yield return null;
            var dayNight = GlobalDayNightRuntime.Instance;
            Assert.That(dayNight, Is.Not.Null, "GlobalDayNightRuntime singleton must initialize in PlayMode");
            try
            {
                yield return null;
                typeof(IslandRuntimeManager).GetField("access", Flags)?.SetValue(
                    IslandRuntimeManager.Instance, new IslandAccessService(new OpenAllIslands()));
                var center = catalog.Find("solumbra").center;
                var dayTile = MakeTile(root, world, center, BiomeAffinity.EdenDay);
                var nightTile = MakeTile(root, world, center.GetNeighbor(0), BiomeAffinity.EdenNight);
                var edenCard = catalog.Find("solumbra").startingNature[0];
                foreach (var t in new[] { dayTile, nightTile })
                {
                    var cardGo = new GameObject("NatureCard");
                    cardGo.transform.SetParent(t.transform, false);
                    var pc = cardGo.AddComponent<PlacedCard>();
                    pc.cardData = edenCard;
                    pc.placedHex = t.GetComponent<HexTileInfo>().coordinates;
                }
                var stDay = dayTile.GetComponent<TileDisasterState>();
                var tick = typeof(DisasterRuntimeManager).GetMethod("TickLifecycle", Flags);

                // Force Day phase first via GlobalDayNightRuntime if currently Night
                if (dayNight.IsNight) dayNight.TryManualFlip(out _);

                // 1. SolarEclipse (45s, non-destructive, 25% HP floor) -> SolumbraShift dispels with 0 Overflip penalty
                Assert.That(IslandRuntimeManager.Instance.IsUnlocked("solumbra"), Is.True, "solumbra must be unlocked");
                Assert.That(IslandRuntimeManager.Instance.IslandAt(center), Is.EqualTo("solumbra"), "center must belong to solumbra");
                Assert.That(DisasterRuntimeManager.IsBiomeTile(center, dayTile), Is.True, "dayTile must satisfy IsBiomeTile");
                Assert.That(DisasterRuntimeManager.ResolveAffinity(dayTile), Is.EqualTo(BiomeAffinity.EdenDay), "dayTile affinity must be EdenDay");
                Assert.That(world.MapTiles.ContainsKey(center), Is.True, "world.MapTiles must contain center");
                var eclipse = mgr.SpawnDisaster(DisasterKind.SolarEclipse, center);
                Assert.That(eclipse, Is.Not.Null, "SolarEclipse should spawn on EdenDay");
                clock.NowSeconds += 35;
                tick.Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(stDay.isSolumbraRuins, Is.False, "SolarEclipse must not destroy tiles");
                Assert.That(stDay.health, Is.GreaterThanOrEqualTo(25f), "SolarEclipse respects 25% HP floor");
                Assert.That(mgr.CanUseSolumbraShift(center, dayTile, out _), Is.True);
                Assert.That(mgr.TryUseSolumbraShift(center, dayTile, 0), Is.True);
                Assert.That(mgr.HasAnyActiveSolumbraDisasterOnMap(), Is.False, "SolumbraShift dispels SolarEclipse");
                Assert.That(mgr.GetSolumbraInstabilityCount(), Is.EqualTo(0), "Cleansing shift does not add Overflip risk");

                // 2. Clean manual SolumbraShift flips x3 within 45s trigger Overflip calamity
                Assert.That(mgr.TryUseSolumbraShift(center, dayTile, 0), Is.True); // 1/3
                clock.NowSeconds += 2;
                Assert.That(mgr.TryUseSolumbraShift(center, dayTile, 0), Is.True); // 2/3
                clock.NowSeconds += 2;
                Assert.That(mgr.TryUseSolumbraShift(center, dayTile, 0), Is.True); // 3/3 -> Overflip!
                Assert.That(mgr.HasAnyActiveSolumbraDisasterOnMap(), Is.True, "3 rapid manual shifts must trigger a Solumbra calamity");

                // Cleanse overflip calamity before testing SolarStorm ruins
                if (mgr.HasAnyActiveSolumbraDisasterOnMap()) mgr.TryUseSolumbraShift(center, dayTile, 0);
                if (dayNight.IsNight) dayNight.TryManualFlip(out _);

                // 3. SolarStorm (42s) drains HP to 0% -> Solumbra Ruins; basic Rain rejected; Divine Revival restores
                stDay.health = 100f;
                var storm = mgr.SpawnDisaster(DisasterKind.SolarStorm, center);
                Assert.That(storm, Is.Not.Null, "SolarStorm should spawn on EdenDay");
                clock.NowSeconds += 35;
                tick.Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(stDay.health, Is.EqualTo(0f).Within(0.01f), "SolarStorm drains HP to 0%");
                Assert.That(stDay.isSolumbraRuins, Is.True, "SolarStorm creates Solumbra Ruins");
                Assert.That(mgr.ApplyRain(dayTile, DisasterRainStrength.Heavy), Is.False, "Basic Rain cannot clear Solumbra Ruins");
                Assert.That(mgr.CanReviveTile(center, dayTile, out _), Is.True);
                Assert.That(mgr.TryReviveTile(center, dayTile, 0), Is.True);
                Assert.That(stDay.isSolumbraRuins, Is.False);
                Assert.That(stDay.health, Is.EqualTo(100f).Within(0.01f));
                _ = nightTile;
            }
            finally
            {
                if (typeof(GlobalDayNightRuntime).GetField("cycle", Flags)?.GetValue(dayNight) != null)
                    typeof(GlobalDayNightRuntime).GetMethod("OnDestroy", Flags)?.Invoke(dayNight, null);
                else
                    typeof(GlobalDayNightRuntime).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);
                typeof(GameTimeRuntime).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, prevTime);
                CleanupHarness(root, prev);
            }
            yield return new ExitPlayMode();
        }
    }
}
