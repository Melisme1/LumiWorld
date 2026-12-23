using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LumiWorld.Acs;
using LumiWorld.Acs.Islands;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LumiWorld.Tests.Editor
{
    public class Island12WeatherTests
    {
        private sealed class SelectiveIslands : IIslandAccessStore
        {
            private readonly HashSet<string> unlocked;
            public SelectiveIslands(params string[] ids) => unlocked = new HashSet<string>(ids);
            public IslandAccessStage Read(string id) =>
                unlocked.Contains(id) ? IslandAccessStage.Unlocked : IslandAccessStage.Hidden;
            public bool TryDiscover(string id) => false;
            public IslandUnlockResult TryPurchase(string id, int coins) => IslandUnlockResult.AlreadyUnlocked;
        }

        private sealed class FakeClock : IDisasterClock
        {
            public double NowSeconds { get; set; }
        }

        [Test]
        public void Island12_AssetsAndCatalogs_AreWiredAndSynced()
        {
            var dataBal = AssetDatabase.LoadAssetAtPath<DisasterBalance>("Assets/Data/Disaster/DisasterBalance.asset");
            var resBal = Resources.Load<DisasterBalance>("DisasterBalance");
            Assert.That(dataBal, Is.Not.Null, "Assets/Data/Disaster/DisasterBalance.asset must exist");
            Assert.That(resBal, Is.Not.Null, "Assets/Resources/DisasterBalance.asset must exist");

            foreach (var bal in new[] { dataBal, resBal })
            {
                Assert.That(bal.IsValid(out string err), Is.True, $"{bal.name} invalid: {err}");
                Assert.That(bal.GetRule(DisasterKind.RainSquall), Is.Not.Null);
                Assert.That(bal.GetRule(DisasterKind.Drought), Is.Not.Null);
                Assert.That(bal.GetRule(DisasterKind.ForestFire), Is.Not.Null);
                Assert.That(bal.GetRule(DisasterKind.DampMist), Is.Not.Null);
                Assert.That(bal.GetRule(DisasterKind.Cyclone), Is.Not.Null);
                Assert.That(bal.GetRule(DisasterKind.MonsoonTempest), Is.Not.Null);

                Assert.That(bal.AffectsBiome(DisasterKind.ForestFire, BiomeAffinity.Reedmarsh), Is.False,
                    "ForestFire must NOT include Wet Reedmarsh");
                Assert.That(bal.AffectsBiome(DisasterKind.Cyclone, BiomeAffinity.Leafwood), Is.False,
                    "Cyclone must NOT target Starter Leafwood");
                Assert.That(bal.AffectsBiome(DisasterKind.Cyclone, BiomeAffinity.Lilywater), Is.True,
                    "Cyclone must target Wet Lilywater");
                Assert.That(bal.CanBeCuredByRain(DisasterKind.Drought), Is.True);
                Assert.That(bal.CanBeCuredByRain(DisasterKind.RainSquall), Is.False);
                Assert.That(bal.CanBeCuredByRain(DisasterKind.DampMist), Is.False);
                Assert.That(bal.CanBeCuredByRain(DisasterKind.Cyclone), Is.False);
                Assert.That(bal.CanBeCuredByRain(DisasterKind.MonsoonTempest), Is.False);

                float pre = bal.ResolveEffectiveWeight(bal.GetRule(DisasterKind.ForestFire), isIsland3Unlocked: false);
                float post = bal.ResolveEffectiveWeight(bal.GetRule(DisasterKind.ForestFire), isIsland3Unlocked: true);
                Assert.That(post, Is.GreaterThan(pre * 3f), "ForestFire scales up significantly after Island 3");
            }

            var sunbreak = AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/RainbowSunbreak.asset");
            Assert.That(sunbreak, Is.Not.Null, "RainbowSunbreak.asset must exist");
            Assert.That(sunbreak.IsRainbowSunbreak(), Is.True);
            Assert.That(sunbreak.cardName, Is.EqualTo("Rainbow Sunbreak"));
            Assert.That(sunbreak.islandId, Is.EqualTo("wet"));
            Assert.That(sunbreak.cardImage, Is.Not.Null);

            var islandCatalog = AssetDatabase.LoadAssetAtPath<IslandCatalog>("Assets/Acs/Data/Islands/IslandCatalog.asset");
            Assert.That(islandCatalog.Find("starter").startingTools, Is.Empty, "Starter must not grant RainbowSunbreak");
            Assert.That(islandCatalog.Find("wet").startingTools.Any(c => c != null && c.IsRainbowSunbreak()), Is.True,
                "Wet Island startingTools must include RainbowSunbreak");

            var saveCards = AssetDatabase.LoadAssetAtPath<CardCatalog>("Assets/Data/Save/CardCatalog.asset");
            var resCards = AssetDatabase.LoadAssetAtPath<CardCatalog>("Assets/Project/Resources/CardCatalog.asset");
            var shop = AssetDatabase.LoadAssetAtPath<ShopCatalog>("Assets/Data/Resources/Shop/ShopCatalog.asset");
            Assert.That(saveCards.Find("RainbowSunbreak"), Is.EqualTo(sunbreak));
            Assert.That(resCards.Find("RainbowSunbreak"), Is.EqualTo(sunbreak));
            Assert.That(shop.cards.Contains(sunbreak), Is.True);
        }

        [Test]
        public void Island12_OptionB_HealthDrainFloor_And_RainbowSunbreak_Lifecycle()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var previousIslands = IslandRuntimeManager.Instance;
            var root = new GameObject("Island12WeatherTestRoot");
            var islands = root.AddComponent<IslandRuntimeManager>();
            var world = root.AddComponent<HexWorldGenerator>();
            var mgr = root.AddComponent<DisasterRuntimeManager>();
            var clock = new FakeClock();
            var catalog = AssetDatabase.LoadAssetAtPath<IslandCatalog>("Assets/Acs/Data/Islands/IslandCatalog.asset");
            var balance = Resources.Load<DisasterBalance>("DisasterBalance");
            var sunbreak = AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/RainbowSunbreak.asset");

            typeof(AuthSession).GetMethod("BeginLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            try
            {
                typeof(IslandRuntimeManager).GetField("catalog", flags).SetValue(islands, catalog);
                typeof(IslandRuntimeManager).GetField("access", flags).SetValue(islands,
                    new IslandAccessService(new SelectiveIslands("starter", "wet")));
                typeof(IslandRuntimeManager).GetMethod("Awake", flags).Invoke(islands, null);

                typeof(DisasterRuntimeManager).GetField("worldGenerator", flags).SetValue(mgr, world);
                typeof(DisasterRuntimeManager).GetField("balance", flags).SetValue(mgr, balance);
                typeof(DisasterRuntimeManager).GetField("clock", flags).SetValue(mgr, clock);
                typeof(DisasterRuntimeManager).GetField("runtimeReady", flags).SetValue(mgr, true);

                // Cross-island card rules for Rainbow Sunbreak
                Assert.That(IslandPlacementRules.CanCardBelongToIsland(sunbreak, "starter"), Is.True);
                Assert.That(IslandPlacementRules.CanCardBelongToIsland(sunbreak, "wet"), Is.True);
                Assert.That(IslandPlacementRules.CanCardBelongToIsland(sunbreak, "desert"), Is.False);
                Assert.That(IslandPlacementRules.CanCardBelongToIsland(sunbreak, "frost"), Is.False);

                // Seed 1 cluster on Starter & 1 cluster on Wet
                HexCoordinates starterCenter = catalog.Find("starter").center;
                HexCoordinates wetCenter = catalog.Find("wet").center;
                GameObject MakeTile(HexCoordinates hex, BiomeAffinity aff)
                {
                    var go = new GameObject($"TestHex_{hex.Q}_{hex.R}_{aff}");
                    go.transform.SetParent(root.transform);
                    var info = go.AddComponent<HexTileInfo>();
                    info.coordinates = hex;
                    info.hasLushEnvironment = true;
                    var st = TileDisasterState.Ensure(go);
                    st.coordinates = hex;
                    st.affinity = aff;
                    typeof(TileDisasterState).GetMethod("OnEnable", flags).Invoke(st, null);
                    world.MapTiles.Add(hex, go);
                    return go;
                }

                var starterTile = MakeTile(starterCenter, BiomeAffinity.Leafwood);
                MakeTile(starterCenter.GetNeighbor(0), BiomeAffinity.Leafwood);
                var wetTile = MakeTile(wetCenter, BiomeAffinity.Lilywater);
                MakeTile(wetCenter.GetNeighbor(0), BiomeAffinity.Lilywater);

                var tickLifecycle = typeof(DisasterRuntimeManager).GetMethod("TickLifecycle", flags);

                // 1. Starter T1 RainSquall: slows harvest (0.65x), rejects Rain, stops at 25% HP floor, cured by Rainbow Sunbreak
                var squall = mgr.SpawnDisaster(DisasterKind.RainSquall, starterCenter);
                Assert.That(squall, Is.Not.Null);
                Assert.That(mgr.GetHarvestMultiplier(starterTile), Is.EqualTo(0.65f).Within(0.01f));
                Assert.That(mgr.ApplyRain(starterTile, DisasterRainStrength.Heavy), Is.False, "Rain cannot dispel RainSquall");
                clock.NowSeconds += 38;
                tickLifecycle.Invoke(mgr, new object[] { clock.NowSeconds });
                var starterState = starterTile.GetComponent<TileDisasterState>();
                Assert.That(starterState.health, Is.GreaterThanOrEqualTo(25f).And.LessThan(60f));
                Assert.That(starterState.isBurned, Is.False);

                int sunbreakEvents = 0;
                DisasterKind lastDispelled = DisasterKind.Obstacle;
                mgr.RainbowSunbreakApplied += (_, _, kind, _) => { sunbreakEvents++; lastDispelled = kind; };

                Assert.That(mgr.CanUseRainbowSunbreak(starterCenter, starterTile, out _), Is.True);
                Assert.That(mgr.TryUseRainbowSunbreak(starterCenter, starterTile, 0), Is.True);
                Assert.That(sunbreakEvents, Is.EqualTo(1));
                Assert.That(lastDispelled, Is.EqualTo(DisasterKind.RainSquall));
                Assert.That(starterState.Has(DisasterKind.RainSquall), Is.False);
                Assert.That(starterState.health, Is.GreaterThanOrEqualTo(60f));
                starterState.health = 100f;

                // 2. Starter T2 Drought (Option B): halts harvest (0x), stops at 25% HP floor, cured by Light Rain
                var drought = mgr.SpawnDisaster(DisasterKind.Drought, starterCenter);
                Assert.That(drought, Is.Not.Null);
                Assert.That(mgr.GetHarvestMultiplier(starterTile), Is.EqualTo(0f).Within(0.001f));
                Assert.That(mgr.CanUseRainbowSunbreak(starterCenter, starterTile, out _), Is.False, "Sunbreak does not cure Drought");
                clock.NowSeconds += 40;
                tickLifecycle.Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(starterState.health, Is.EqualTo(25f).Within(0.1f), "Drought (Option B) must stop at 25% HP floor");
                Assert.That(starterState.isBurned, Is.False);
                Assert.That(mgr.ApplyRain(starterTile, DisasterRainStrength.Light), Is.True, "Light Rain cures Drought");
                Assert.That(starterState.Has(DisasterKind.Drought), Is.False);

                // 3. Wet T1 DampMist: slows harvest (0.70x), cured by Rainbow Sunbreak
                var mist = mgr.SpawnDisaster(DisasterKind.DampMist, wetCenter);
                Assert.That(mist, Is.Not.Null);
                Assert.That(mgr.GetHarvestMultiplier(wetTile), Is.EqualTo(0.70f).Within(0.01f));
                Assert.That(mgr.ApplyRain(wetTile, DisasterRainStrength.Heavy), Is.False);
                Assert.That(mgr.TryUseRainbowSunbreak(wetCenter, wetTile, 0), Is.True);
                Assert.That(lastDispelled, Is.EqualTo(DisasterKind.DampMist));

                // 4. Wet T2 Cyclone (Option B): halts harvest (0x), stops at 25% HP floor, cured by Rainbow Sunbreak
                var wetState = wetTile.GetComponent<TileDisasterState>();
                wetState.health = 100f;
                var cyclone = mgr.SpawnDisaster(DisasterKind.Cyclone, wetCenter);
                Assert.That(cyclone, Is.Not.Null);
                Assert.That(mgr.GetHarvestMultiplier(wetTile), Is.EqualTo(0f).Within(0.001f));
                Assert.That(mgr.ApplyRain(wetTile, DisasterRainStrength.Heavy), Is.False);
                clock.NowSeconds += 40;
                tickLifecycle.Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(wetState.health, Is.EqualTo(25f).Within(0.1f), "Cyclone (Option B) must stop at 25% HP floor");
                Assert.That(wetState.isBurned, Is.False);
                Assert.That(mgr.TryUseRainbowSunbreak(wetCenter, wetTile, 0), Is.True);
                Assert.That(lastDispelled, Is.EqualTo(DisasterKind.Cyclone));
                Assert.That(mgr.ActiveDisasters, Is.Empty, "Zero overdose disasters after repeated Rainbow Sunbreak casts");

                // 5. Wet T3 MonsoonTempest: halts harvest (0x), destroys tile at 0% HP if uncured!
                wetState.health = 100f;
                var monsoon = mgr.SpawnDisaster(DisasterKind.MonsoonTempest, wetCenter);
                Assert.That(monsoon, Is.Not.Null);
                Assert.That(mgr.GetHarvestMultiplier(wetTile), Is.EqualTo(0f).Within(0.001f));
                clock.NowSeconds += 30;
                tickLifecycle.Invoke(mgr, new object[] { clock.NowSeconds });
                Assert.That(wetState.health, Is.EqualTo(0f).Within(0.01f), "MonsoonTempest must drain HP to 0%");
                Assert.That(wetState.isBurned, Is.True, "MonsoonTempest destroys tile at 0% HP");

                // 6. Divine Revival restores destroyed Monsoon tile
                Assert.That(mgr.CanReviveTile(wetCenter, wetTile, out _), Is.True);
                Assert.That(mgr.TryReviveTile(wetCenter, wetTile, 0), Is.True);
                Assert.That(wetState.isBurned, Is.False);
                Assert.That(wetState.health, Is.EqualTo(100f).Within(0.01f));
            }
            finally
            {
                foreach (var st in root.GetComponentsInChildren<TileDisasterState>())
                    typeof(TileDisasterState).GetMethod("OnDisable", flags).Invoke(st, null);
                Object.DestroyImmediate(root);
                typeof(IslandRuntimeManager).GetProperty("Instance").SetValue(null, previousIslands);
                typeof(AuthSession).GetMethod("ResetLaunch", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            }
        }

        [Test]
        public void Island12_IllnessProgressionGates_StarterAndWet()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var root = new GameObject("Island12IllnessGateTest");
            var world = root.AddComponent<HexWorldGenerator>();
            var mgr = root.AddComponent<DisasterRuntimeManager>();
            var prod = root.AddComponent<ResourceProductionRuntime>();

            try
            {
                typeof(ResourceProductionRuntime).GetField("worldGenerator", flags).SetValue(prod, world);
                typeof(ResourceProductionRuntime).GetField("creatureIllness", flags).SetValue(prod, new CreatureIllnessSettings());

                var hex = new HexCoordinates(0, 0);
                var tile = new GameObject("HazardHex");
                tile.transform.SetParent(root.transform);
                var st = TileDisasterState.Ensure(tile);
                st.coordinates = hex;
                world.MapTiles.Add(hex, tile);

                var evalMethod = typeof(ResourceProductionRuntime).GetMethod("EvaluateHabitatHazard", flags);
                Assert.That(evalMethod, Is.Not.Null);

                (CreatureIllnessKind kind, float rate) Eval(HabitatIsland island, DisasterKind disaster, bool wetUnlocked, bool heatUnlocked, bool frostUnlocked, bool isVisitor = false)
                {
                    st.ClearAll();
                    var inst = new DisasterInstance { instanceId = "t1", kind = disaster, isFromVisitor = isVisitor };
                    var dict = (Dictionary<string, DisasterInstance>)typeof(DisasterRuntimeManager).GetField("disasters", flags).GetValue(mgr);
                    dict["t1"] = inst;
                    st.Mark(disaster, "t1");

                    var habitat = new HabitatState
                    {
                        habitatId = "hab_test",
                        island = island,
                        members = new List<HabitatHexMember> { new HabitatHexMember { hex = hex } }
                    };

                    object[] args = { habitat, mgr, wetUnlocked, heatUnlocked, frostUnlocked, false, CreatureIllnessKind.None, CreatureIllnessSeverity.Normal, 0f, false };
                    evalMethod.Invoke(prod, args);
                    return ((CreatureIllnessKind)args[6], (float)args[8]);
                }

                // Starter RainSquall: locked before Island 2, mild GeneralDamp after Island 2
                var sqBeforeWet = Eval(HabitatIsland.Starter, DisasterKind.RainSquall, wetUnlocked: false, heatUnlocked: false, frostUnlocked: false);
                Assert.That(sqBeforeWet.kind, Is.EqualTo(CreatureIllnessKind.None));
                Assert.That(sqBeforeWet.rate, Is.EqualTo(0f));

                var sqAfterWet = Eval(HabitatIsland.Starter, DisasterKind.RainSquall, wetUnlocked: true, heatUnlocked: false, frostUnlocked: false);
                Assert.That(sqAfterWet.kind, Is.EqualTo(CreatureIllnessKind.GeneralDamp));
                Assert.That(sqAfterWet.rate, Is.GreaterThan(0f).And.LessThan(0.75f));

                // Starter Drought: locked before Island 3, HeatFever after Island 3
                var drBeforeDesert = Eval(HabitatIsland.Starter, DisasterKind.Drought, wetUnlocked: true, heatUnlocked: false, frostUnlocked: false);
                Assert.That(drBeforeDesert.kind, Is.EqualTo(CreatureIllnessKind.None));

                var drAfterDesert = Eval(HabitatIsland.Starter, DisasterKind.Drought, wetUnlocked: true, heatUnlocked: true, frostUnlocked: false);
                Assert.That(drAfterDesert.kind, Is.EqualTo(CreatureIllnessKind.HeatFever));
                Assert.That(drAfterDesert.rate, Is.GreaterThan(0f));

                // Wet Island 3-tier escalating GeneralDamp rates
                var wetMist = Eval(HabitatIsland.Wet, DisasterKind.DampMist, wetUnlocked: true, heatUnlocked: false, frostUnlocked: false);
                var wetCyclone = Eval(HabitatIsland.Wet, DisasterKind.Cyclone, wetUnlocked: true, heatUnlocked: false, frostUnlocked: false);
                var wetMonsoon = Eval(HabitatIsland.Wet, DisasterKind.MonsoonTempest, wetUnlocked: true, heatUnlocked: false, frostUnlocked: false);
                Assert.That(wetMist.kind, Is.EqualTo(CreatureIllnessKind.GeneralDamp));
                Assert.That(wetCyclone.kind, Is.EqualTo(CreatureIllnessKind.GeneralDamp));
                Assert.That(wetMonsoon.kind, Is.EqualTo(CreatureIllnessKind.GeneralDamp));
                Assert.That(wetMist.rate, Is.LessThan(wetCyclone.rate));
                Assert.That(wetCyclone.rate, Is.LessThan(wetMonsoon.rate));

                // Visitor-sent disasters NEVER trigger illness
                var visitorMonsoon = Eval(HabitatIsland.Wet, DisasterKind.MonsoonTempest, wetUnlocked: true, heatUnlocked: true, frostUnlocked: true, isVisitor: true);
                Assert.That(visitorMonsoon.kind, Is.EqualTo(CreatureIllnessKind.None));
                Assert.That(visitorMonsoon.rate, Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Island12_Prismagale_BlocksRainSquall_AndUpdatesHudCatalog()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;

            // 1. Verify BOTH serialized Resources asset and code defaults include RainSquall + updated HUD description
            var assetCatalog = AssetDatabase.LoadAssetAtPath<HybridPassiveCatalog>("Assets/Acs/Data/Resources/HybridPassiveCatalog.asset");
            Assert.That(assetCatalog, Is.Not.Null, "HybridPassiveCatalog.asset must exist");
            Assert.That(assetCatalog.TryFind("prismagale", out var assetDef), Is.True);
            Assert.That(assetDef.blockedDisasters, Does.Contain(DisasterKind.RainSquall));
            Assert.That(assetDef.blockedDisasters, Does.Contain(DisasterKind.Cyclone));
            Assert.That(assetDef.blockedDisasters, Does.Contain(DisasterKind.Obstacle));
            Assert.That(assetDef.effectShortDesc, Does.Contain("Rain Squall"));

            var codeDefaults = HybridPassiveCatalog.CreateDefaultDefinitions();
            var codeDef = codeDefaults.Single(d => d.speciesId == "prismagale");
            Assert.That(codeDef.blockedDisasters, Does.Contain(DisasterKind.RainSquall));
            Assert.That(codeDef.effectShortDesc, Does.Contain("Rain Squall"));

            // 2. Verify runtime HybridAuraResolver + DisasterRuntimeManager block RainSquall and emit LegendBlockedDisaster
            var previousIslands = IslandRuntimeManager.Instance;
            var previousAura = HybridAuraResolver.Instance;
            var root = new GameObject("PrismagaleRainSquallBlockTest");
            var islands = root.AddComponent<IslandRuntimeManager>();
            var world = root.AddComponent<HexWorldGenerator>();
            var mgr = root.AddComponent<DisasterRuntimeManager>();
            var aura = root.AddComponent<HybridAuraResolver>();
            var clock = new FakeClock();
            var islandCatalog = AssetDatabase.LoadAssetAtPath<IslandCatalog>("Assets/Acs/Data/Islands/IslandCatalog.asset");
            var balance = Resources.Load<DisasterBalance>("DisasterBalance");

            try
            {
                typeof(IslandRuntimeManager).GetField("catalog", flags).SetValue(islands, islandCatalog);
                typeof(IslandRuntimeManager).GetField("access", flags).SetValue(islands,
                    new IslandAccessService(new SelectiveIslands("starter")));
                typeof(IslandRuntimeManager).GetMethod("Awake", flags).Invoke(islands, null);

                typeof(DisasterRuntimeManager).GetField("worldGenerator", flags).SetValue(mgr, world);
                typeof(DisasterRuntimeManager).GetField("balance", flags).SetValue(mgr, balance);
                typeof(DisasterRuntimeManager).GetField("clock", flags).SetValue(mgr, clock);
                typeof(DisasterRuntimeManager).GetField("runtimeReady", flags).SetValue(mgr, true);

                var hex = islandCatalog.Find("starter").center;
                var tile = new GameObject("WindheathHex");
                tile.transform.SetParent(root.transform);
                var info = tile.AddComponent<HexTileInfo>();
                info.coordinates = hex;
                info.hasLushEnvironment = true;
                var st = TileDisasterState.Ensure(tile);
                st.coordinates = hex;
                st.affinity = BiomeAffinity.Windheath;
                typeof(TileDisasterState).GetMethod("OnEnable", flags).Invoke(st, null);
                world.MapTiles.Add(hex, tile);

                // Seed active Prismagale aura summary directly on Windheath hex
                typeof(HybridAuraResolver).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, aura);
                var vm = new ActiveHybridEffectViewModel
                {
                    SpeciesId = assetDef.speciesId,
                    DisplayName = assetDef.displayName,
                    Tier = assetDef.rarity,
                    PrimaryAffinity = assetDef.primaryAffinity,
                    HostHabitatId = "hab_windheath",
                    HostAffinity = BiomeAffinity.Windheath,
                    IsEffectActive = true,
                    EffectTitle = assetDef.effectTitle,
                    EffectShortDesc = assetDef.effectShortDesc,
                    Theme = assetDef.vfxTheme
                };
                var summary = new BiomeHybridAuraSummary { HabitatId = "hab_windheath", ResidentEffect = vm };
                foreach (var dk in assetDef.blockedDisasters) summary.BlockedDisasters[dk] = vm;

                var summaries = (Dictionary<string, BiomeHybridAuraSummary>)typeof(HybridAuraResolver).GetField("summariesByHabitat", flags).GetValue(aura);
                var hexMap = (Dictionary<HexCoordinates, string>)typeof(HybridAuraResolver).GetField("hexToFormedHabitatId", flags).GetValue(aura);
                summaries["hab_windheath"] = summary;
                hexMap[hex] = "hab_windheath";

                int blockedCount = 0;
                DisasterKind blockedKind = DisasterKind.Obstacle;
                mgr.LegendBlockedDisaster += (_, kind, _) => { blockedCount++; blockedKind = kind; };

                Assert.That(aura.TryBlockDisasterAtHex(DisasterKind.RainSquall, hex, out var blocker), Is.True);
                Assert.That(blocker.SpeciesId, Is.EqualTo("prismagale"));

                var spawned = mgr.SpawnDisaster(DisasterKind.RainSquall, hex);
                Assert.That(spawned, Is.Null, "Prismagale must block RainSquall from spawning on warded biome");
                Assert.That(blockedCount, Is.EqualTo(1), "LegendBlockedDisaster event must fire");
                Assert.That(blockedKind, Is.EqualTo(DisasterKind.RainSquall));
            }
            finally
            {
                foreach (var st in root.GetComponentsInChildren<TileDisasterState>())
                    typeof(TileDisasterState).GetMethod("OnDisable", flags).Invoke(st, null);
                Object.DestroyImmediate(root);
                typeof(HybridAuraResolver).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, previousAura);
                typeof(IslandRuntimeManager).GetProperty("Instance").SetValue(null, previousIslands);
            }
        }

        [Test]
        public void Island12_Phase2VfxTexturesAndOverlays_LoadFromResources()
        {
            string[] requiredTextures =
            {
                "VFX/Textures/T_VFX_IS12_WetLeafAtlas_2x2",
                "VFX/Textures/T_VFX_IS12_RainSplashAtlas_2x2",
                "VFX/Textures/T_VFX_IS12_SunbreakElements_2x2",
                "VFX/Textures/T_VFX_IS12_RainWindStreak",
                "VFX/Textures/T_Overlay_RainSquall_Frame",
                "VFX/Textures/T_Overlay_Drought_Frame",
                "VFX/Textures/T_Overlay_DampMist_Frame",
                "VFX/Textures/T_Overlay_Cyclone_Frame",
                "VFX/Textures/T_Overlay_Monsoon_Frame",
                "VFX/Textures/T_Overlay_Monsoon_Emissive",
                "VFX/Textures/Kenney_circle_02",
                "VFX/Textures/Kenney_circle_03",
                "VFX/Textures/Kenney_twirl_02",
                "VFX/Textures/Kenney_spark_05",
                "VFX/Textures/Kenney_spark_06"
            };

            foreach (string resPath in requiredTextures)
            {
                Texture2D tex = Resources.Load<Texture2D>(resPath);
                Assert.That(tex, Is.Not.Null, $"Phase 2 texture missing in Resources: {resPath}");
            }

            string[] requiredMaterials =
            {
                "VFX/Mat_VFX_IS12_CozyCloud25D",
                "VFX/Mat_VFX_IS12_RainCloud25D",
                "VFX/Mat_VFX_IS12_MonsoonCloud25D",
                "VFX/Mat_VFX_IS12_CozyCloudSmoothSDF"
            };
            foreach (string matPath in requiredMaterials)
            {
                Material mat = Resources.Load<Material>(matPath);
                Assert.That(mat, Is.Not.Null, $"Phase 2 cloud VFX material missing in Resources: {matPath}");
                Assert.That(mat.shader != null && mat.shader.isSupported, Is.True, $"Cloud shader unsupported on {matPath}");
                if (matPath.EndsWith("25D"))
                    Assert.That(mat.GetTexture("_MainTex"), Is.Not.Null, $"T_CozyCloudPuffs_Atlas missing on {matPath}");
            }

            // Mid-Poly Smooth-SDF cloud builder (native LumiWorld island cloud tech, ~3000 verts, zero plastic seams)
            Mesh smoothSdfCloud = CozyCloudSdfMeshBuilder.CreateSmoothSdfCloudMesh(0);
            try
            {
                Assert.That(smoothSdfCloud, Is.Not.Null);
                Assert.That(smoothSdfCloud.vertexCount, Is.GreaterThan(1200), "Mid-poly Smooth SDF cloud should have rich smooth topology");
            }
            finally
            {
                Object.DestroyImmediate(smoothSdfCloud);
            }

            GameObject stormWreck = Resources.Load<GameObject>("VFX/Meshes/Island12/IS12_VFX_StormWreck_Cap");
            Assert.That(stormWreck, Is.Not.Null, "IS12_VFX_StormWreck_Cap mesh missing in Resources");
            MeshFilter wreckMf = stormWreck.GetComponentInChildren<MeshFilter>();
            Assert.That(wreckMf != null && wreckMf.sharedMesh != null && wreckMf.sharedMesh.vertexCount > 50, Is.True);

            var sunbreakCard = AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/RainbowSunbreak.asset");
            Assert.That(sunbreakCard.cardImage, Is.Not.Null);
            Assert.That(sunbreakCard.cardImage.name, Is.EqualTo("RainbowSunbreak"),
                "RainbowSunbreak.asset must reference dedicated RainbowSunbreak.png card art");

            Texture2D windStreak = Resources.Load<Texture2D>("VFX/Textures/T_VFX_IS12_RainWindStreak");
            Assert.That(windStreak.wrapModeU, Is.EqualTo(TextureWrapMode.Repeat), "RainWindStreak must tile horizontally (Repeat U)");
            Assert.That(windStreak.wrapModeV, Is.EqualTo(TextureWrapMode.Clamp), "RainWindStreak must clamp vertically (Clamp V)");

            var overlayShader = Shader.Find("LumiWorld/UI/AtmosphericEdgeOverlay");
            Assert.That(overlayShader, Is.Not.Null, "AtmosphericEdgeOverlay shader must compile cleanly");
        }
    }
}
