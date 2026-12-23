using System;
using System.Collections.Generic;
using LumiWorld.Acs.Islands;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Starter Island (Island 1) &amp; Wet Island (Island 2) 3-Tier Weather Disasters &amp; Rainbow Sunbreak Cure Card:
    /// - Starter Island:
    ///   * Tier 1 (Light):  RainSquall (0.65x harvest, 25% HP floor, mild damp illness after Island 2 unlocks)
    ///   * Tier 2 (Medium): Drought    (cluster-wrap, 0x harvest, 25% HP floor [Option B], HeatFever after Island 3 unlocks)
    ///   * Tier 3 (Heavy):  ForestFire (Lush-only, water-safe, destroys tiles at 0% HP, weight scales up after Island 3 unlocks)
    /// - Wet Island:
    ///   * Tier 1 (Light):  DampMist       (cluster-wrap, 0.70x harvest, 25% HP floor, mild GeneralDamp exposure)
    ///   * Tier 2 (Medium): Cyclone        (cluster-wrap, 0x harvest, 25% HP floor [Option B], medium GeneralDamp exposure)
    ///   * Tier 3 (Heavy):  MonsoonTempest (cluster-wrap, 0x harvest, 0% HP destroys tiles -> Divine Revival, high GeneralDamp exposure)
    /// - Rainbow Sunbreak (Island 2 Cure Card, cross-island usable on Starter):
    ///   Dispels RainSquall / DampMist / Cyclone / MonsoonTempest &amp; clears GeneralDamp exposure with ZERO overdose penalty.
    ///   Emits clean VFX events for Phase 3 (Codex) without coupling gameplay logic to particle prefabs.
    /// </summary>
    public sealed partial class DisasterRuntimeManager
    {
        private const string StarterIslandId = "starter";
        private const string WetIslandId = "wet";
        private const string DesertIslandId = "desert";

        private string lastRainIslandId = StarterIslandId;

        /// <summary>
        /// Set to true by Phase 3 Island12WeatherVfxManager when active so legacy per-tile Cyclone particles
        /// and flat DisasterWarningUI highlight discs are suppressed without double-rendering.
        /// </summary>
        public static bool ExternalIsland12VfxActive { get; set; }

        /// <summary>
        /// Set to true by Phase 3 RainCardVfxManager when active so legacy Rain.prefab is suppressed
        /// and upgraded 1-hex Light / 3-hex Heavy Rain VFX play via <see cref="RainCardCast"/>.
        /// </summary>
        public static bool ExternalRainCardVfxActive { get; set; }

        /// <summary>
        /// Fired when Rainbow Sunbreak is cast on Starter or Wet Island.
        /// Parameters: (originHex, originTile, dispelledKind, affectedTiles).
        /// If only damp exposure was cleared (no active storm), dispelledKind is <see cref="DisasterKind.Obstacle"/>.
        /// </summary>
        public event Action<HexCoordinates, GameObject, DisasterKind, IReadOnlyList<GameObject>> RainbowSunbreakApplied;

        /// <summary>
        /// Fired whenever a Rain (Light 1-hex) or Pouring Rain (Heavy 3-hex) card successfully executes.
        /// Parameters: (strength, affectedTiles, curedAnyDisasterOrBurned).
        /// </summary>
        public event Action<DisasterRainStrength, IReadOnlyList<GameObject>, bool> RainCardCast;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetIsland12WeatherStatics()
        {
            ExternalIsland12VfxActive = false;
            ExternalRainCardVfxActive = false;
        }

        // ------------------------------------------------------------------
        // Static Classification & Island Access Helpers
        // ------------------------------------------------------------------

        public static bool IsStarterWeatherKind(DisasterKind kind) => DisasterCatalog.IsStarterWeatherDisaster(kind);

        public static bool IsWetWeatherKind(DisasterKind kind) => DisasterCatalog.IsWetWeatherDisaster(kind);

        public static bool IsSunbreakCurableKind(DisasterKind kind) => DisasterCatalog.IsSunbreakCurable(kind);

        public static bool IsIsland12ClusterWeatherKind(DisasterKind kind) => DisasterCatalog.IsIsland12ClusterWeather(kind);

        public static bool HasActiveSunbreakCurableDisaster(TileDisasterState state) =>
            state != null &&
            (state.Has(DisasterKind.RainSquall) ||
             state.Has(DisasterKind.DampMist) ||
             state.Has(DisasterKind.Cyclone) ||
             state.Has(DisasterKind.MonsoonTempest));

        private static bool OnStarterIsland(HexCoordinates hex)
        {
            var islands = IslandRuntimeManager.Instance;
            if (islands == null) return true;
            string region = islands.IslandAt(hex);
            return string.IsNullOrEmpty(region) || string.Equals(region, StarterIslandId, StringComparison.OrdinalIgnoreCase);
        }

        private static bool OnWetIsland(HexCoordinates hex)
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null &&
                   string.Equals(islands.IslandAt(hex), WetIslandId, StringComparison.OrdinalIgnoreCase) &&
                   islands.IsUnlocked(WetIslandId);
        }

        private static bool IsWetIslandUnlocked()
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null && islands.IsUnlocked(WetIslandId);
        }

        private static bool IsEmberDuneUnlocked()
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null && islands.IsUnlocked(DesertIslandId);
        }

        /// <summary>Notifies VFX listeners that a Rain / Pouring Rain card was cast over one or more tiles.</summary>
        public void NotifyRainCardCast(DisasterRainStrength strength, IReadOnlyList<GameObject> affectedTiles, bool curedDisaster)
        {
            if (WorldLaunch.IsVisit || affectedTiles == null || affectedTiles.Count == 0) return;
            RainCardCast?.Invoke(strength, affectedTiles, curedDisaster);
        }

        // ------------------------------------------------------------------
        // Eligibility & Cluster Coverage (Starter RainSquall/Drought & Wet 3-Tier)
        // ------------------------------------------------------------------

        private bool CanCoverStarterWeatherTile(DisasterKind kind, HexCoordinates hex, GameObject tile, bool checkLegendWard = true)
        {
            if (tile == null || !OnStarterIsland(hex) || HasBuilding(tile)) return false;

            if (tile.TryGetComponent<TileDisasterState>(out var state) &&
                (state.Has(kind) || state.hasObstacle || state.isBurned || state.isFrozenRuins))
            {
                return false;
            }

            if (checkLegendWard &&
                HybridAuraResolver.TryGetActive(out var aura) &&
                aura.TryBlockDisasterAtHex(kind, hex, out _))
            {
                return false;
            }

            return true;
        }

        private bool CanCoverWetWeatherTile(DisasterKind kind, HexCoordinates hex, GameObject tile, bool checkLegendWard = true)
        {
            if (tile == null || !OnWetIsland(hex) || HasBuilding(tile)) return false;

            if (tile.TryGetComponent<TileDisasterState>(out var state) &&
                (state.Has(kind) || state.hasObstacle || state.isBurned || state.isFrozenRuins))
            {
                return false;
            }

            if (checkLegendWard &&
                HybridAuraResolver.TryGetActive(out var aura) &&
                aura.TryBlockDisasterAtHex(kind, hex, out _))
            {
                return false;
            }

            return true;
        }

        private bool TryPickStarterWeatherSpawnTile(DisasterKind kind, out HexCoordinates origin, bool allowBareFallback)
        {
            origin = default;
            if (worldGenerator == null || worldGenerator.MapTiles == null) return false;

            var biomeCandidates = new List<HexCoordinates>();
            var bareCandidates = new List<HexCoordinates>();

            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null) continue;
                if (!CanCoverStarterWeatherTile(kind, pair.Key, pair.Value)) continue;

                var state = pair.Value.GetComponent<TileDisasterState>();
                if (state != null && state.HasAnyDisaster) continue;

                if (IsBiomeTile(pair.Key, pair.Value))
                {
                    BiomeAffinity aff = ResolveAffinity(pair.Value);
                    if (balance == null || balance.AffectsBiome(kind, aff))
                        biomeCandidates.Add(pair.Key);
                }
                else if (allowBareFallback)
                {
                    bareCandidates.Add(pair.Key);
                }
            }

            if (biomeCandidates.Count > 0)
            {
                origin = biomeCandidates[rng.Next(biomeCandidates.Count)];
                return true;
            }
            if (allowBareFallback && bareCandidates.Count > 0)
            {
                origin = bareCandidates[rng.Next(bareCandidates.Count)];
                return true;
            }
            return false;
        }

        private bool TryPickWetWeatherSpawnTile(DisasterKind kind, out HexCoordinates origin, bool allowBareFallback)
        {
            origin = default;
            if (!IsWetIslandUnlocked() || worldGenerator == null || worldGenerator.MapTiles == null)
                return false;

            var biomeCandidates = new List<HexCoordinates>();
            var bareCandidates = new List<HexCoordinates>();

            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null) continue;
                if (!CanCoverWetWeatherTile(kind, pair.Key, pair.Value)) continue;

                var state = pair.Value.GetComponent<TileDisasterState>();
                if (state != null && state.HasAnyDisaster) continue;

                if (IsBiomeTile(pair.Key, pair.Value))
                {
                    BiomeAffinity aff = ResolveAffinity(pair.Value);
                    if (balance == null || balance.AffectsBiome(kind, aff))
                        biomeCandidates.Add(pair.Key);
                }
                else if (allowBareFallback)
                {
                    bareCandidates.Add(pair.Key);
                }
            }

            if (biomeCandidates.Count > 0)
            {
                origin = biomeCandidates[rng.Next(biomeCandidates.Count)];
                return true;
            }
            if (allowBareFallback && bareCandidates.Count > 0)
            {
                origin = bareCandidates[rng.Next(bareCandidates.Count)];
                return true;
            }
            return false;
        }

        private void CoverStarterOrWetCluster(DisasterInstance instance)
        {
            if (worldGenerator == null || instance == null) return;

            bool isWet = IsWetWeatherKind(instance.kind);
            int maxTiles = balance != null ? balance.ResolveMaxTiles(instance.kind) : 10;
            int covered = 1;

            bool CanCover(HexCoordinates hex, GameObject tile) =>
                isWet
                    ? CanCoverWetWeatherTile(instance.kind, hex, tile)
                    : CanCoverStarterWeatherTile(instance.kind, hex, tile);

            // Prefer wrapping the entire formed/placed biome cluster cleanly.
            if (HabitatRuntimeManager.TryGetActive(out var hm))
            {
                HabitatState habitat = hm.FindHabitatByHex(instance.origin);
                if (habitat != null && habitat.members != null && habitat.members.Count > 1)
                {
                    for (int i = 0; i < habitat.members.Count && covered < maxTiles; i++)
                    {
                        var member = habitat.members[i];
                        if (member == null || member.hex.Equals(instance.origin)) continue;
                        if (!worldGenerator.MapTiles.TryGetValue(member.hex, out GameObject tile) || tile == null) continue;
                        if (!CanCover(member.hex, tile)) continue;
                        ApplyToTile(instance, tile);
                        covered++;
                    }
                    return;
                }
            }

            // Fallback (testing on bare/unformed land): wrap immediate hex ring up to maxTiles.
            int fallbackLimit = Mathf.Min(maxTiles, 7);
            for (int dir = 0; dir < 6 && covered < fallbackLimit; dir++)
            {
                HexCoordinates neighbor = instance.origin.GetNeighbor(dir);
                if (!worldGenerator.MapTiles.TryGetValue(neighbor, out GameObject tile) || tile == null) continue;
                if (!CanCover(neighbor, tile)) continue;
                ApplyToTile(instance, tile);
                covered++;
            }
        }

        // ------------------------------------------------------------------
        // Rainbow Sunbreak Card Logic (Island 2 + Cross-Island Starter, ZERO Overdose)
        // ------------------------------------------------------------------

        /// <summary>
        /// Validates whether Rainbow Sunbreak can be cast on the hovered tile.
        /// Allowed on unlocked Wet Island and Starter Island whenever an active damp/storm disaster
        /// (RainSquall, DampMist, Cyclone, MonsoonTempest) or accumulated GeneralDamp exposure is present.
        /// </summary>
        public bool CanUseRainbowSunbreak(HexCoordinates hex, GameObject tile, out string reason)
        {
            reason = "Use Rainbow Sunbreak on Starter or unlocked Wet Island.";
            if (!runtimeReady || WorldLaunch.IsVisit || SaveSync.SavesSuspended ||
                WorldSaveSystem.Instance?.SavesBlocked == true || tile == null ||
                worldGenerator == null ||
                !worldGenerator.MapTiles.TryGetValue(hex, out GameObject target) || target != tile)
            {
                return false;
            }

            bool onStarter = OnStarterIsland(hex);
            bool onWet = OnWetIsland(hex);
            if (!onStarter && !onWet)
                return false;

            var state = tile.GetComponent<TileDisasterState>();
            if (HasActiveSunbreakCurableDisaster(state))
            {
                reason = string.Empty;
                return true;
            }

            if (ResourceProductionRuntime.Instance != null &&
                ResourceProductionRuntime.Instance.HasHabitatDampExposure(hex))
            {
                reason = string.Empty;
                return true;
            }

            reason = "Use Rainbow Sunbreak on Rain Squall, Damp Mist, Cyclone, Monsoon Tempest, or a damp biome.";
            return false;
        }

        /// <summary>
        /// Executes Rainbow Sunbreak: dispels active storm/mist disasters across their full cluster,
        /// stabilizes tile HP to at least 60%, clears accumulated GeneralDamp illness exposure on the biome,
        /// and emits <see cref="RainbowSunbreakApplied"/> for Phase 3 cozy sun+cloud+rainbow VFX.
        /// Explicitly has ZERO overdose penalty.
        /// </summary>
        public bool TryUseRainbowSunbreak(HexCoordinates hex, GameObject tile, int fee)
        {
            if (!CanUseRainbowSunbreak(hex, tile, out _) ||
                (fee > 0 && (CurrencyWallet.Instance == null || !CurrencyWallet.Instance.TrySpend(fee, CoinReason.PlacementFee))))
            {
                return false;
            }

            HabitatRuntimeManager.PrepareForWorldChange();
            var state = TileDisasterState.Ensure(tile);
            if (state != null) state.coordinates = hex;

            var toDispel = new List<DisasterInstance>();
            if (state != null)
            {
                foreach (var pair in state.ActiveDisasters)
                {
                    if (!IsSunbreakCurableKind(pair.Key)) continue;
                    if (disasters.TryGetValue(pair.Value, out DisasterInstance inst) &&
                        inst != null && !toDispel.Contains(inst))
                    {
                        toDispel.Add(inst);
                    }
                }
            }

            var affectedTiles = new List<GameObject>(12);
            var affectedHexes = new List<HexCoordinates>(12);
            var seenHexes = new HashSet<HexCoordinates>();

            void AddAffected(HexCoordinates coord, GameObject tileObj)
            {
                if (tileObj == null || !seenHexes.Add(coord)) return;
                affectedHexes.Add(coord);
                affectedTiles.Add(tileObj);
            }

            AddAffected(hex, tile);

            DisasterKind primaryKind = DisasterKind.Obstacle;
            string dispelledName = null;
            var instanceTileBuffer = new List<GameObject>(12);

            for (int i = 0; i < toDispel.Count; i++)
            {
                DisasterInstance inst = toDispel[i];
                if (primaryKind == DisasterKind.Obstacle ||
                    inst.kind == DisasterKind.MonsoonTempest ||
                    (inst.kind == DisasterKind.Cyclone && primaryKind != DisasterKind.MonsoonTempest))
                {
                    primaryKind = inst.kind;
                    dispelledName = DisasterCatalog.DisplayName(inst.kind);
                }

                FillInstanceTiles(inst, instanceTileBuffer);
                for (int t = 0; t < instanceTileBuffer.Count; t++)
                {
                    GameObject tObj = instanceTileBuffer[t];
                    if (tObj == null) continue;
                    if (TryResolveTileHex(tObj, out HexCoordinates tHex))
                        AddAffected(tHex, tObj);

                    var tileState = tObj.GetComponent<TileDisasterState>();
                    if (tileState != null && !tileState.isBurned && !tileState.isFrozenRuins)
                    {
                        tileState.health = Mathf.Max(tileState.health, 60f);
                    }
                }

                EndDisaster(inst);
            }

            if (HabitatRuntimeManager.TryGetActive(out var habitats))
            {
                HabitatState habitat = habitats.FindHabitatByHex(hex);
                if (habitat != null && habitat.members != null)
                {
                    for (int i = 0; i < habitat.members.Count; i++)
                    {
                        var member = habitat.members[i];
                        if (member == null) continue;
                        if (worldGenerator != null && worldGenerator.MapTiles.TryGetValue(member.hex, out GameObject mTile))
                            AddAffected(member.hex, mTile);
                    }
                }
            }

            ResourceProductionRuntime.Instance?.ClearHabitatDampExposure(affectedHexes);

            RainbowSunbreakApplied?.Invoke(hex, tile, primaryKind, affectedTiles);

            HabitatRuntimeManager.NotifyWorldChanged();
            if (HabitatRuntimeManager.TryGetActive(out var hm)) hm.RefreshNow();
            WorldSaveSystem.MarkDirty();

            if (!string.IsNullOrEmpty(dispelledName))
            {
                HexPlacementPreviewHUD.ShowFeedbackToast(
                    $"Rainbow Sunbreak dispelled {dispelledName} and brightened the biome!");
            }
            else
            {
                HexPlacementPreviewHUD.ShowFeedbackToast(
                    "Rainbow Sunbreak warmed the biome and cleared lingering dampness!");
            }

            return true;
        }

        // ------------------------------------------------------------------
        // QA / Play Mode Test Helpers
        // ------------------------------------------------------------------

        [ContextMenu("Test: Spawn Rain Squall Now (Starter)")]
        public void TestSpawnRainSquall() => TestSpawn(DisasterKind.RainSquall);

        [ContextMenu("Test: Spawn Damp Mist Now (Wet)")]
        public void TestSpawnDampMist() => TestSpawn(DisasterKind.DampMist);

        [ContextMenu("Test: Spawn Monsoon Tempest Now (Wet)")]
        public void TestSpawnMonsoonTempest() => TestSpawn(DisasterKind.MonsoonTempest);
    }
}
