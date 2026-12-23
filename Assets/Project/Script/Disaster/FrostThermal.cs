using System;
using System.Collections.Generic;
using LumiWorld.Acs.Islands;
using LumiWorld.Acs.Thermal;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Frostveil (Island 4) Growing Ice Blocks (Frost Encroachment), radiating Chill Aura,
    /// and Thermal Warmth card logic.
    /// Delegates pure thermal exposure/shield math to <see cref="ThermalExposureCore{TKey}"/>
    /// so the core remains reusable for Phase 5C (4-island Illness Core) and future cold/heat disasters.
    /// Exposes clean events and read-only queries for Codex VFX managers without coupling to particle code.
    /// </summary>
    public sealed partial class DisasterRuntimeManager
    {
        public const string FrostIcePrefix = "FrostIce_";
        private const string FrostIslandId = "frost";
        private const int MinFreeFrostTilesSafetyBuffer = 3;

        private readonly ThermalExposureCore<HexCoordinates> thermalCore = new ThermalExposureCore<HexCoordinates>();
        private readonly List<HexCoordinates> frostChangedHexBuffer = new List<HexCoordinates>(32);
        private readonly List<HexCoordinates> frostSourceHexBuffer = new List<HexCoordinates>(8);
        private readonly List<HexCoordinates> frostNeighborBuffer = new List<HexCoordinates>(19);
        private readonly List<HexCoordinates> frostWarmHexBuffer = new List<HexCoordinates>(16);
        private readonly List<GameObject> frostWarmTileBuffer = new List<GameObject>(16);
        private readonly Dictionary<string, bool> lastHabitatChilledState = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly List<ThermalEntryRecord<HexCoordinates>> thermalSaveBuffer = new List<ThermalEntryRecord<HexCoordinates>>(32);

        private double nextFrostIceSpawnRemainingSeconds = -1d;
        private int lastObservedTileCountForFrost = -1;
        private bool lastObservedFrostUnlocked;
        private bool frostThermalInitialized;

        // ------------------------------------------------------------------
        // Public Events for VFX (Codex) & UI / Phase 5C Illness
        // ------------------------------------------------------------------

        /// <summary>
        /// Fired when a Growing Ice Block spawns or is restored on Frostveil.
        /// Parameters: (hex, tileObj, iceVisualObj, isRestoredFromSave).
        /// When isRestoredFromSave is false, VFX should play an ice emerge / freeze burst;
        /// when true, attach ambient frost calmly without an explosion.
        /// </summary>
        public event Action<HexCoordinates, GameObject, GameObject, bool> FrostIceBlockSpawned;

        /// <summary>
        /// Fired when a Growing Ice Block is melted by Thermal Warmth.
        /// Parameters: (hex, tileObj).
        /// </summary>
        public event Action<HexCoordinates, GameObject> FrostIceBlockMelted;

        /// <summary>
        /// Fired when Thermal Warmth is cast on Frostveil.
        /// Parameters: (originHex, originTile, warmedTiles, meltedIceBlock, shieldDurationSeconds).
        /// </summary>
        public event Action<HexCoordinates, GameObject, IReadOnlyList<GameObject>, bool, float> ThermalWarmthApplied;

        /// <summary>
        /// Fired whenever a tile's discrete chill / warmth-shield state or chill intensity changes.
        /// Parameters: (hex, tileObj, snapshot).
        /// </summary>
        public event Action<HexCoordinates, GameObject, TileThermalSnapshot> TileChillStateChanged;

        /// <summary>
        /// Fired when a Frostveil habitat enters or exits chilled state (ready for Biome HUD & Phase 5C Illness).
        /// Parameters: (habitatId, isChilled, maxExposureRatio).
        /// </summary>
        public event Action<string, bool, float> HabitatThermalChanged;

        // ------------------------------------------------------------------
        // Static Classification Helpers
        // ------------------------------------------------------------------

        public static bool IsFrostIceInstance(string instanceId) =>
            !string.IsNullOrEmpty(instanceId) &&
            instanceId.StartsWith(FrostIcePrefix, StringComparison.Ordinal);

        public static bool IsFrostIceBlock(TileDisasterState state) =>
            state != null &&
            state.ActiveDisasters.TryGetValue(DisasterKind.Obstacle, out string id) &&
            IsFrostIceInstance(id);

        private static bool IsIslandStaticObstacleInstance(string instanceId) =>
            !string.IsNullOrEmpty(instanceId) &&
            (instanceId.StartsWith(ReclamationPrefix, StringComparison.Ordinal) ||
             instanceId.StartsWith(FrostIcePrefix, StringComparison.Ordinal));

        private static bool OnFrostveil(HexCoordinates hex)
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null &&
                   string.Equals(islands.IslandAt(hex), FrostIslandId, StringComparison.OrdinalIgnoreCase) &&
                   islands.IsUnlocked(FrostIslandId);
        }

        private static bool IsFrostveilUnlocked()
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null && islands.IsUnlocked(FrostIslandId);
        }

        // ------------------------------------------------------------------
        // Read-Only Queries (for Codex VFX, UI, Phase 5C, QA)
        // ------------------------------------------------------------------

        public int ActiveFrostIceCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < activeList.Count; i++)
                {
                    var inst = activeList[i];
                    if (inst != null && inst.kind == DisasterKind.Obstacle && IsFrostIceInstance(inst.instanceId))
                        count++;
                }
                return count;
            }
        }

        public double NextFrostIceSpawnInSeconds => nextFrostIceSpawnRemainingSeconds;

        public void FillActiveFrostIceBlocks(List<HexCoordinates> destination)
        {
            if (destination == null) return;
            destination.Clear();
            for (int i = 0; i < activeList.Count; i++)
            {
                var inst = activeList[i];
                if (inst != null && inst.kind == DisasterKind.Obstacle && IsFrostIceInstance(inst.instanceId))
                    destination.Add(inst.origin);
            }
        }

        public void FillChilledTiles(List<GameObject> destination)
        {
            if (destination == null) return;
            destination.Clear();
            if (worldGenerator == null || worldGenerator.MapTiles == null) return;

            frostChangedHexBuffer.Clear();
            thermalCore.FillChilledKeys(frostChangedHexBuffer);
            for (int i = 0; i < frostChangedHexBuffer.Count; i++)
            {
                if (worldGenerator.MapTiles.TryGetValue(frostChangedHexBuffer[i], out GameObject tile) && tile != null)
                    destination.Add(tile);
            }
        }

        public void FillWarmthShieldedTiles(List<GameObject> destination)
        {
            if (destination == null) return;
            destination.Clear();
            if (worldGenerator == null || worldGenerator.MapTiles == null) return;

            frostChangedHexBuffer.Clear();
            thermalCore.FillShieldedKeys(frostChangedHexBuffer);
            for (int i = 0; i < frostChangedHexBuffer.Count; i++)
            {
                if (worldGenerator.MapTiles.TryGetValue(frostChangedHexBuffer[i], out GameObject tile) && tile != null)
                    destination.Add(tile);
            }
        }

        public bool TryGetTileThermalSnapshot(HexCoordinates hex, out TileThermalSnapshot snapshot)
        {
            return thermalCore.TryGetState(hex, out snapshot);
        }

        public bool TryGetFrostIceVisual(HexCoordinates hex, out GameObject visual)
        {
            visual = null;
            for (int i = 0; i < activeList.Count; i++)
            {
                var inst = activeList[i];
                if (inst == null || inst.kind != DisasterKind.Obstacle || !IsFrostIceInstance(inst.instanceId))
                    continue;
                if (!inst.origin.Equals(hex)) continue;
                return spawnedVisuals.TryGetValue(inst.instanceId, out visual) && visual != null;
            }
            return false;
        }

        /// <summary>
        /// Computes the exact list of Frostveil tiles that would be warmed and shielded
        /// if Thermal Warmth were cast on originHex (useful for hover preview ring VFX).
        /// </summary>
        public bool TryGetWarmthPreviewTiles(HexCoordinates originHex, GameObject originTile, List<GameObject> previewTiles)
        {
            if (previewTiles == null) return false;
            previewTiles.Clear();
            if (!CanUseThermalWarmth(originHex, originTile, out _)) return false;

            CollectWarmthTargets(originHex, originTile, frostWarmHexBuffer, previewTiles);
            return previewTiles.Count > 0;
        }

        // ------------------------------------------------------------------
        // Lifecycle Hooks (called by DisasterRuntimeManager)
        // ------------------------------------------------------------------

        private void InitializeFrostThermal()
        {
            if (balance != null)
                thermalCore.Configure(balance.CreateThermalSettings());

            if (nextFrostIceSpawnRemainingSeconds < 0d)
                ScheduleNextFrostIceSpawn();

            lastObservedTileCountForFrost = worldGenerator != null && worldGenerator.MapTiles != null
                ? worldGenerator.MapTiles.Count
                : -1;
            lastObservedFrostUnlocked = IsFrostveilUnlocked();

            frostThermalInitialized = true;
            RebuildFrostChillAura();
        }

        private void TickFrostThermal(float playDeltaSeconds)
        {
            if (balance == null || WorldLaunch.IsVisit) return;
            if (!frostThermalInitialized) InitializeFrostThermal();

            // Strictly valid active play time only (zero progress while paused, off main screen, or offline).
            if (Time.timeScale <= 0f || playDeltaSeconds <= 0f) return;

            float clampedDelta = Mathf.Min(playDeltaSeconds, 0.25f);
            thermalCore.Configure(balance.CreateThermalSettings());

            // Resync aura coverage automatically if tiles were added/replaced or Frostveil access became ready post-load.
            int currentTileCount = worldGenerator != null && worldGenerator.MapTiles != null
                ? worldGenerator.MapTiles.Count
                : -1;
            bool currentFrostUnlocked = IsFrostveilUnlocked();
            if (currentTileCount != lastObservedTileCountForFrost || currentFrostUnlocked != lastObservedFrostUnlocked)
            {
                lastObservedTileCountForFrost = currentTileCount;
                lastObservedFrostUnlocked = currentFrostUnlocked;
                RebuildFrostChillAura();
            }

            // 1. Advance exposure accumulation, decay, and warmth shield countdowns.
            frostChangedHexBuffer.Clear();
            thermalCore.Tick(clampedDelta, frostChangedHexBuffer);
            SyncThermalStatesToTiles(frostChangedHexBuffer, refreshVisual: true);
            SyncAllTrackedTileTimers();

            // 2. Dynamic Growing Ice Block spawning (Trigger 3: valid active play time only).
            if (!balance.enableFrostIceAutoGrowth || !IsFrostveilUnlocked()) return;

            int maxBlocks = Mathf.Max(0, balance.frostIceMaxActiveBlocks);
            if (maxBlocks <= 0) return;

            if (ActiveFrostIceCount >= maxBlocks)
            {
                // Hold a breathing buffer at cap so melting a block never spawns a replacement on the same frame.
                if (nextFrostIceSpawnRemainingSeconds < 30d)
                    nextFrostIceSpawnRemainingSeconds = 30d;
                return;
            }

            if (nextFrostIceSpawnRemainingSeconds < 0d)
                ScheduleNextFrostIceSpawn();

            nextFrostIceSpawnRemainingSeconds -= clampedDelta;
            if (nextFrostIceSpawnRemainingSeconds > 0d) return;

            TrySpawnDynamicFrostIceBlock(out _, showToastIfFocused: true);
            ScheduleNextFrostIceSpawn();
        }

        private void ScheduleNextFrostIceSpawn()
        {
            if (balance == null)
            {
                nextFrostIceSpawnRemainingSeconds = 210d;
                return;
            }
            float minMinutes = Mathf.Max(0.1f, balance.frostIceMinGrowthMinutes);
            float maxMinutes = Mathf.Max(minMinutes, balance.frostIceMaxGrowthMinutes);
            nextFrostIceSpawnRemainingSeconds = Mathf.Lerp(minMinutes, maxMinutes, (float)rng.NextDouble()) * 60.0;
        }

        private void OnFrostIceInstanceEnded(DisasterInstance instance)
        {
            if (instance == null || !IsFrostIceInstance(instance.instanceId)) return;
            RebuildFrostChillAura();
        }

        private void ClearFrostThermal()
        {
            thermalCore.Clear();
            lastHabitatChilledState.Clear();
            ScheduleNextFrostIceSpawn();

            if (worldGenerator != null && worldGenerator.MapTiles != null)
            {
                foreach (var pair in worldGenerator.MapTiles)
                {
                    if (pair.Value == null) continue;
                    var state = pair.Value.GetComponent<TileDisasterState>();
                    if (state == null) continue;
                    state.ClearThermalState();
                    state.RefreshVisual();
                    TileChillStateChanged?.Invoke(pair.Key, pair.Value, TileThermalSnapshot.Neutral);
                }
            }
        }

        // ------------------------------------------------------------------
        // 3 Natural Growing Ice Block Spawn Triggers
        // ------------------------------------------------------------------

        /// <summary>
        /// Trigger 1: Called when Frostveil's initial land cluster is first created.
        /// Seeds well-spaced Growing Ice Blocks on the outer ring while keeping the island center
        /// and opening 3-hex triangle completely clear so the player can never soft-lock.
        /// </summary>
        public int SeedInitialFrostIceBlocks(HexCoordinates center, int clusterRadius)
        {
            if (WorldLaunch.IsVisit || balance == null || worldGenerator == null || worldGenerator.MapTiles == null)
                return 0;

            int desired = Mathf.Max(0, balance.frostIceInitialCount);
            int maxAllowed = Mathf.Max(0, balance.frostIceMaxActiveBlocks);
            int remainingBudget = Mathf.Min(desired, Math.Max(0, maxAllowed - ActiveFrostIceCount));
            if (remainingBudget <= 0) return 0;

            int targetRing = Mathf.Max(1, clusterRadius);
            var candidates = new List<HexCoordinates>();
            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Key.DistanceTo(center) != targetRing) continue;
                if (!CanSpawnFrostIceOnTile(pair.Key, pair.Value, protectOpeningTriangle: true)) continue;
                candidates.Add(pair.Key);
            }

            if (candidates.Count == 0) return 0;
            ShuffleHexList(candidates);

            int spawned = 0;
            var picked = new List<HexCoordinates>(remainingBudget);
            for (int i = 0; i < candidates.Count && spawned < remainingBudget; i++)
            {
                HexCoordinates hex = candidates[i];
                bool spaced = true;
                for (int p = 0; p < picked.Count; p++)
                {
                    if (picked[p].DistanceTo(hex) < 2) { spaced = false; break; }
                }
                if (!spaced) continue;

                if (TrySpawnFrostIceAt(hex, isRestored: false))
                {
                    picked.Add(hex);
                    spawned++;
                }
            }

            if (spawned > 0)
            {
                RebuildFrostChillAura();
                WorldSaveSystem.MarkDirty();
                Debug.Log($"[LumiWorld Frostveil] Seeded {spawned} initial Growing Ice Block(s) around {center}.");
            }

            return spawned;
        }

        /// <summary>
        /// Trigger 2: Called when expanding a new land cluster on Frostveil.
        /// Spawns Growing Ice Blocks randomly on the new cluster's outer ring without adding desert aridity.
        /// </summary>
        private void SeedFrostIceOnClusterExpansion(HexCoordinates hex, HexCoordinates clusterCenter)
        {
            if (WorldLaunch.IsVisit || balance == null || worldGenerator == null) return;
            if (!OnFrostveil(hex) || hex.DistanceTo(clusterCenter) != 2) return;

            int maxBlocks = Mathf.Max(0, balance.frostIceMaxActiveBlocks);
            if (ActiveFrostIceCount >= maxBlocks) return;

            int maxPerCluster = Mathf.Max(0, balance.frostIceExpansionMaxPerCluster);
            if (maxPerCluster <= 0) return;

            int existingOnCluster = 0;
            for (int i = 0; i < activeList.Count; i++)
            {
                var inst = activeList[i];
                if (inst == null || inst.kind != DisasterKind.Obstacle || !IsFrostIceInstance(inst.instanceId))
                    continue;
                if (inst.origin.DistanceTo(clusterCenter) <= 2)
                {
                    existingOnCluster++;
                    if (inst.origin.DistanceTo(hex) < 2) return; // keep blocks well-spaced
                }
            }
            if (existingOnCluster >= maxPerCluster) return;

            if (!worldGenerator.MapTiles.TryGetValue(hex, out GameObject tile) || tile == null) return;
            if (!CanSpawnFrostIceOnTile(hex, tile, protectOpeningTriangle: false)) return;

            if (rng.NextDouble() > Mathf.Clamp01(balance.frostIceExpansionSpawnChance)) return;

            if (TrySpawnFrostIceAt(hex, isRestored: false))
            {
                RebuildFrostChillAura();
                WorldSaveSystem.MarkDirty();
            }
        }

        /// <summary>
        /// Trigger 3 (and QA menu): Spawns 1 Growing Ice Block on an eligible empty Frostveil tile.
        /// Gently favors tiles adjacent to unshielded Frostveil habitats so Chill Aura feels tactical,
        /// while still spreading organically across open land and respecting the anti-softlock buffer.
        /// </summary>
        public bool TrySpawnDynamicFrostIceBlock(out HexCoordinates spawnedHex, bool showToastIfFocused = false)
        {
            spawnedHex = default;
            if (WorldLaunch.IsVisit || balance == null || worldGenerator == null || worldGenerator.MapTiles == null)
                return false;

            if (!IsFrostveilUnlocked()) return false;
            if (ActiveFrostIceCount >= Mathf.Max(0, balance.frostIceMaxActiveBlocks)) return false;

            var nearHabitatCandidates = new List<HexCoordinates>();
            var generalCandidates = new List<HexCoordinates>();
            int totalEmptyFrostTiles = 0;

            HabitatRuntimeManager.TryGetActive(out var habitats);

            foreach (var pair in worldGenerator.MapTiles)
            {
                GameObject tile = pair.Value;
                if (tile == null || !OnFrostveil(pair.Key)) continue;

                if (IsEmptyUnblockedFrostTile(pair.Key, tile, habitats))
                    totalEmptyFrostTiles++;

                if (!CanSpawnFrostIceOnTile(pair.Key, tile, protectOpeningTriangle: true)) continue;

                bool touchesHabitat = HasAdjacentFrostHabitat(pair.Key, habitats);
                if (touchesHabitat) nearHabitatCandidates.Add(pair.Key);
                generalCandidates.Add(pair.Key);
            }

            // Anti-softlock guarantee: always keep at least MinFreeFrostTilesSafetyBuffer empty tiles open.
            if (totalEmptyFrostTiles <= MinFreeFrostTilesSafetyBuffer || generalCandidates.Count == 0)
                return false;

            List<HexCoordinates> pool = nearHabitatCandidates.Count > 0 && rng.NextDouble() < 0.60
                ? nearHabitatCandidates
                : generalCandidates;

            HexCoordinates chosen = pool[rng.Next(pool.Count)];
            if (!TrySpawnFrostIceAt(chosen, isRestored: false)) return false;

            spawnedHex = chosen;
            RebuildFrostChillAura();
            WorldSaveSystem.MarkDirty();

            if (showToastIfFocused &&
                IslandRuntimeManager.Instance != null &&
                string.Equals(IslandRuntimeManager.Instance.ActiveIslandId, FrostIslandId, StringComparison.OrdinalIgnoreCase))
            {
                HexPlacementPreviewHUD.ShowFeedbackToast("A Growing Ice Block formed on Frostveil! Melt it with Thermal Warmth.");
            }

            return true;
        }

        private bool TrySpawnFrostIceAt(HexCoordinates hex, bool isRestored)
        {
            if (worldGenerator == null || !worldGenerator.MapTiles.TryGetValue(hex, out GameObject tile) || tile == null)
                return false;

            var state = TileDisasterState.Ensure(tile);
            if (state == null) return false;
            state.coordinates = hex;
            if (state.hasObstacle || state.HasAnyDisaster || state.isBurned) return false;

            var instance = new DisasterInstance
            {
                instanceId = $"{FrostIcePrefix}{hex.Q}_{hex.R}",
                kind = DisasterKind.Obstacle,
                origin = hex,
                startedAtUnscaledTime = Time.unscaledTime,
                totalSeconds = float.MaxValue,
                remainingSeconds = float.MaxValue
            };

            // Avoid duplicate key collision if an identical coordinate was cleared cleanly before.
            if (disasters.ContainsKey(instance.instanceId))
                instance.instanceId = $"{FrostIcePrefix}{hex.Q}_{hex.R}_{++instanceCounter}";

            disasters[instance.instanceId] = instance;
            activeList.Add(instance);
            ApplyToTile(instance, tile);
            state.Mark(instance.kind, instance.instanceId);

            spawnedVisuals.TryGetValue(instance.instanceId, out GameObject iceVisual);
            FrostIceBlockSpawned?.Invoke(hex, tile, iceVisual, isRestored);
            DisasterStarted?.Invoke(instance);
            return true;
        }

        private bool CanSpawnFrostIceOnTile(HexCoordinates hex, GameObject tile, bool protectOpeningTriangle)
        {
            if (tile == null || !OnFrostveil(hex)) return false;
            if (!tile.TryGetComponent<HexTileInfo>(out _)) return false;

            var islands = IslandRuntimeManager.Instance;
            var frostDef = islands?.Catalog?.Find(FrostIslandId);
            if (frostDef != null)
            {
                if (hex.Equals(frostDef.center)) return false;
                if (protectOpeningTriangle && IsInOpeningTriangle(hex, frostDef.center))
                    return false;
            }

            // Warmth Shield keeps tiles frost-free while active.
            if (thermalCore.TryGetState(hex, out var thermal) && thermal.IsWarmthShielded)
                return false;

            HabitatRuntimeManager.TryGetActive(out var habitats);
            return IsEmptyUnblockedFrostTile(hex, tile, habitats);
        }

        private static bool IsInOpeningTriangle(HexCoordinates hex, HexCoordinates center)
        {
            int dq = hex.Q - center.Q;
            int dr = hex.R - center.R;
            return (dq == 0 && dr == 0) || (dq == 1 && dr == 0) || (dq == 0 && dr == 1);
        }

        private static bool IsEmptyUnblockedFrostTile(HexCoordinates hex, GameObject tile, HabitatRuntimeManager habitats)
        {
            if (tile == null) return false;

            var state = tile.GetComponent<TileDisasterState>();
            if (state != null && (state.hasObstacle || state.isBurned || state.HasAnyDisaster))
                return false;

            if (tile.GetComponent<SettlementTile>() != null) return false;
            if (RiverNetworkManager.Instance != null && RiverNetworkManager.Instance.HasRiver(hex)) return false;
            if (habitats != null && habitats.FindHabitatByHex(hex) != null) return false;

            if (tile.GetComponentInChildren<PlacedCard>(true) != null) return false;

            Transform tr = tile.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                Transform child = tr.GetChild(i);
                if (child != null && child.name.StartsWith("Habitat_", StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        private bool HasAdjacentFrostHabitat(HexCoordinates hex, HabitatRuntimeManager habitats)
        {
            if (habitats == null) return false;
            for (int dir = 0; dir < 6; dir++)
            {
                HexCoordinates neighbor = hex.GetNeighbor(dir);
                if (habitats.FindHabitatByHex(neighbor) != null) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Chill Aura Calculation & Tile/Habitat Synchronization
        // ------------------------------------------------------------------

        /// <summary>
        /// Recomputes Frostveil Chill Aura coverage from all active Growing Ice Blocks
        /// and synchronizes TileDisasterState, TileDisasterVisualTint, and VFX events.
        /// </summary>
        public void RebuildFrostChillAura()
        {
            if (worldGenerator == null || worldGenerator.MapTiles == null) return;

            if (balance != null)
                thermalCore.Configure(balance.CreateThermalSettings());

            int auraRadius = balance != null ? Mathf.Clamp(balance.frostChillAuraRadius, 1, 2) : 1;

            frostSourceHexBuffer.Clear();
            FillActiveFrostIceBlocks(frostSourceHexBuffer);
            var coldDisasterWeights = CollectFrostDisasterColdWeights();

            frostChangedHexBuffer.Clear();
            thermalCore.RebuildColdCoverage(
                frostSourceHexBuffer,
                sourceHex => EnumerateFrostTilesInRadius(sourceHex, auraRadius),
                frostChangedHexBuffer,
                coldDisasterWeights);

            SyncThermalStatesToTiles(frostChangedHexBuffer, refreshVisual: true);
            NotifyHabitatThermalChanges();
        }

        private IEnumerable<HexCoordinates> EnumerateFrostTilesInRadius(HexCoordinates origin, int radius)
        {
            frostNeighborBuffer.Clear();
            if (worldGenerator == null || worldGenerator.MapTiles == null) return frostNeighborBuffer;

            for (int dq = -radius; dq <= radius; dq++)
            {
                int rMin = Math.Max(-radius, -dq - radius);
                int rMax = Math.Min(radius, -dq + radius);
                for (int dr = rMin; dr <= rMax; dr++)
                {
                    if (dq == 0 && dr == 0) continue; // aura radiates onto surrounding tiles, not the ice tile itself
                    var target = new HexCoordinates(origin.Q + dq, origin.R + dr);
                    if (!worldGenerator.MapTiles.ContainsKey(target)) continue;
                    if (!OnFrostveil(target)) continue;
                    frostNeighborBuffer.Add(target);
                }
            }
            return frostNeighborBuffer;
        }

        private void SyncThermalStatesToTiles(List<HexCoordinates> hexes, bool refreshVisual)
        {
            if (worldGenerator == null || worldGenerator.MapTiles == null || hexes == null || hexes.Count == 0)
                return;

            for (int i = 0; i < hexes.Count; i++)
            {
                HexCoordinates hex = hexes[i];
                if (!worldGenerator.MapTiles.TryGetValue(hex, out GameObject tile) || tile == null) continue;

                TileThermalSnapshot snapshot = thermalCore.GetStateOrNeutral(hex);
                var state = TileDisasterState.Ensure(tile);
                if (state == null) continue;

                state.coordinates = hex;
                state.ApplyThermalSnapshot(snapshot);
                if (refreshVisual) state.RefreshVisual();

                TileChillStateChanged?.Invoke(hex, tile, snapshot);
            }

            NotifyHabitatThermalChanges();
        }

        private void SyncAllTrackedTileTimers()
        {
            if (worldGenerator == null || worldGenerator.MapTiles == null) return;

            for (int i = 0; i < TileDisasterState.All.Count; i++)
            {
                TileDisasterState state = TileDisasterState.All[i];
                if (state == null) continue;

                if (thermalCore.TryGetState(state.coordinates, out TileThermalSnapshot snapshot))
                {
                    state.ApplyThermalSnapshot(snapshot);
                }
                else if (state.isChilled || state.chillExposureSeconds > 0f || state.warmthShieldRemainingSeconds > 0f)
                {
                    state.ClearThermalState();
                    state.RefreshVisual();
                }
            }
        }

        private void NotifyHabitatThermalChanges()
        {
            if (!HabitatRuntimeManager.TryGetActive(out var habitats) || habitats.Habitats == null) return;

            for (int i = 0; i < habitats.Habitats.Count; i++)
            {
                HabitatState habitat = habitats.Habitats[i];
                if (habitat == null || string.IsNullOrEmpty(habitat.habitatId) || habitat.members == null)
                    continue;
                if (habitat.island != HabitatIsland.Frost) continue;

                bool chilled = false;
                float maxRatio = 0f;
                for (int m = 0; m < habitat.members.Count; m++)
                {
                    var member = habitat.members[m];
                    if (member == null) continue;
                    TileThermalSnapshot snap = thermalCore.GetStateOrNeutral(member.hex);
                    if (snap.IsChilled) chilled = true;
                    if (snap.ExposureRatio > maxRatio) maxRatio = snap.ExposureRatio;
                }

                bool hadPrev = lastHabitatChilledState.TryGetValue(habitat.habitatId, out bool prevChilled);
                if (!hadPrev || prevChilled != chilled)
                {
                    lastHabitatChilledState[habitat.habitatId] = chilled;
                    HabitatThermalChanged?.Invoke(habitat.habitatId, chilled, maxRatio);
                }
            }
        }

        // ------------------------------------------------------------------
        // Thermal Warmth Card Logic (NO Overdose Penalty - Confirmed Gate 5)
        // ------------------------------------------------------------------

        /// <summary>
        /// Validates whether Thermal Warmth can be cast on the hovered tile.
        /// 3-in-1 behavior:
        ///  1) Melt a Growing Ice Block (and simultaneously thaw its chill ring).
        ///  2) Warm &amp; shield a chilled tile / biome (clears chill exposure + grants 90s Warmth Shield).
        ///  3) Proactively warm a Frostveil biome whose warmth shield is absent or below 50% (and future cold disasters).
        /// </summary>
        public bool CanUseThermalWarmth(HexCoordinates hex, GameObject tile, out string reason)
        {
            reason = "Use Thermal Warmth on an unlocked Frostveil tile.";
            if (!runtimeReady || WorldLaunch.IsVisit || SaveSync.SavesSuspended ||
                WorldSaveSystem.Instance?.SavesBlocked == true || !OnFrostveil(hex) ||
                tile == null || worldGenerator == null ||
                !worldGenerator.MapTiles.TryGetValue(hex, out GameObject target) || target != tile)
            {
                return false;
            }

            var state = tile.GetComponent<TileDisasterState>();

            // Case 1: Target holds a Growing Ice Block (or Frostveil obstacle).
            if (IsFrostIceBlock(state) || (state != null && state.hasObstacle))
            {
                reason = string.Empty;
                return true;
            }

            // Case 2: Future cold disaster hook (Phase 5B-2: FrostGale / Blizzard / Hailstorm).
            if (HasWarmableColdDisaster(state))
            {
                reason = string.Empty;
                return true;
            }

            // Case 3: Target tile, its biome, or its immediate warmth radius has chill / exposure.
            CollectWarmthTargets(hex, tile, frostWarmHexBuffer, frostWarmTileBuffer);
            for (int i = 0; i < frostWarmHexBuffer.Count; i++)
            {
                TileThermalSnapshot snap = thermalCore.GetStateOrNeutral(frostWarmHexBuffer[i]);
                if (snap.IsChilled || snap.ExposureSeconds > 0.01f)
                {
                    reason = string.Empty;
                    return true;
                }
            }

            // Case 4: Proactive warming on a Frostveil biome whose Warmth Shield is inactive or below half.
            bool isFrostBiomeTile = IsBiomeTile(hex, tile);
            if (!isFrostBiomeTile && HabitatRuntimeManager.TryGetActive(out var habitats))
                isFrostBiomeTile = habitats.FindHabitatByHex(hex) != null;

            if (isFrostBiomeTile)
            {
                float halfShield = (balance != null ? balance.thermalWarmthShieldSeconds : 90f) * 0.5f;
                for (int i = 0; i < frostWarmHexBuffer.Count; i++)
                {
                    TileThermalSnapshot snap = thermalCore.GetStateOrNeutral(frostWarmHexBuffer[i]);
                    if (snap.WarmthShieldRemainingSeconds < halfShield)
                    {
                        reason = string.Empty;
                        return true;
                    }
                }
                reason = "This biome is already warmly shielded.";
                return false;
            }

            reason = "Use Thermal Warmth on a Growing Ice Block, a chilled tile, or a Frostveil biome.";
            return false;
        }

        /// <summary>
        /// Executes Thermal Warmth on Frostveil: melts an ice block if present, clears chill exposure,
        /// applies a temporary Warmth Shield across the biome/area, and fires VFX events.
        /// Explicitly has NO overdose penalty (confirmed Gate 5).
        /// </summary>
        public bool TryUseThermalWarmth(HexCoordinates hex, GameObject tile, int fee)
        {
            if (!CanUseThermalWarmth(hex, tile, out _) ||
                (fee > 0 && (CurrencyWallet.Instance == null || !CurrencyWallet.Instance.TrySpend(fee, CoinReason.PlacementFee))))
            {
                return false;
            }

            HabitatRuntimeManager.PrepareForWorldChange();
            var state = TileDisasterState.Ensure(tile);
            if (state != null) state.coordinates = hex;

            // 1. Melt Growing Ice Block (if present on target tile).
            bool meltedIce = false;
            if (state != null && (IsFrostIceBlock(state) || state.hasObstacle))
            {
                if (state.ActiveDisasters.TryGetValue(DisasterKind.Obstacle, out string obsId) &&
                    disasters.TryGetValue(obsId, out DisasterInstance obsInstance))
                {
                    EndDisaster(obsInstance);
                }
                state.hasObstacle = false;
                meltedIce = true;
                FrostIceBlockMelted?.Invoke(hex, tile);
            }

            // 2. Collect warmed tiles (entire biome if dropped on a biome, plus immediate area ring,
            // plus every tile belonging to any active FrostGale / Blizzard / Hailstorm dispelled on target).
            CollectWarmthTargets(hex, tile, frostWarmHexBuffer, frostWarmTileBuffer);
            bool curedFrostDisaster = TryCureFrostDisastersOnTile(
                hex, tile, frostWarmHexBuffer, frostWarmTileBuffer, out string curedDisasterName);

            float shieldSeconds = balance != null ? Mathf.Max(5f, balance.thermalWarmthShieldSeconds) : 90f;
            frostChangedHexBuffer.Clear();
            thermalCore.ApplyWarmth(frostWarmHexBuffer, shieldSeconds, frostChangedHexBuffer);

            // 3. Rebuild aura coverage (reflecting any melted ice block or cured cold storm) and sync tile visuals.
            RebuildFrostChillAura();
            SyncThermalStatesToTiles(frostChangedHexBuffer, refreshVisual: true);

            // Snapshot warmed tiles into a clean readonly list for VFX subscribers.
            var warmedTilesSnapshot = new List<GameObject>(frostWarmTileBuffer);
            ThermalWarmthApplied?.Invoke(hex, tile, warmedTilesSnapshot, meltedIce, shieldSeconds);

            HabitatRuntimeManager.NotifyWorldChanged();
            if (HabitatRuntimeManager.TryGetActive(out var hm)) hm.RefreshNow();
            WorldSaveSystem.MarkDirty();

            if (curedFrostDisaster)
            {
                HexPlacementPreviewHUD.ShowFeedbackToast(
                    $"Thermal Warmth dispelled {curedDisasterName} and shielded the area ({Mathf.RoundToInt(shieldSeconds)}s)!");
            }
            else
            {
                HexPlacementPreviewHUD.ShowFeedbackToast(meltedIce
                    ? $"Thermal Warmth melted the ice block and warmed nearby tiles ({Mathf.RoundToInt(shieldSeconds)}s shield)!"
                    : $"Thermal Warmth cleared the chill and shielded the area for {Mathf.RoundToInt(shieldSeconds)}s!");
            }

            return true;
        }

        private void CollectWarmthTargets(
            HexCoordinates originHex,
            GameObject originTile,
            List<HexCoordinates> outHexes,
            List<GameObject> outTiles)
        {
            outHexes.Clear();
            outTiles.Clear();
            if (worldGenerator == null || worldGenerator.MapTiles == null) return;

            var seen = new HashSet<HexCoordinates>();
            void TryAdd(HexCoordinates coord)
            {
                if (!seen.Add(coord)) return;
                if (!OnFrostveil(coord)) return;
                if (!worldGenerator.MapTiles.TryGetValue(coord, out GameObject tileObj) || tileObj == null) return;
                outHexes.Add(coord);
                outTiles.Add(tileObj);
            }

            TryAdd(originHex);

            // If target belongs to a Frostveil habitat, warm the entire habitat cluster in one cast.
            if (HabitatRuntimeManager.TryGetActive(out var habitats))
            {
                HabitatState habitat = habitats.FindHabitatByHex(originHex);
                if (habitat != null && habitat.members != null)
                {
                    for (int i = 0; i < habitat.members.Count; i++)
                    {
                        var member = habitat.members[i];
                        if (member != null) TryAdd(member.hex);
                    }
                }
            }

            // Also warm immediate area radius (default 1 hex ring) so melting an ice block
            // simultaneously thaws and shields all 6 surrounding tiles it was chilling.
            int areaRadius = balance != null ? Mathf.Clamp(balance.thermalWarmthAreaRadius, 0, 2) : 1;
            if (areaRadius > 0)
            {
                for (int dq = -areaRadius; dq <= areaRadius; dq++)
                {
                    int rMin = Math.Max(-areaRadius, -dq - areaRadius);
                    int rMax = Math.Min(areaRadius, -dq + areaRadius);
                    for (int dr = rMin; dr <= rMax; dr++)
                    {
                        if (dq == 0 && dr == 0) continue;
                        TryAdd(new HexCoordinates(originHex.Q + dq, originHex.R + dr));
                    }
                }
            }
        }

        private static bool HasWarmableColdDisaster(TileDisasterState state)
        {
            return HasActiveFrostDisaster(state);
        }

        // ------------------------------------------------------------------
        // Save / Load Integration (100% Backwards-Compatible)
        // ------------------------------------------------------------------

        private void CaptureFrostThermalForSave(DisasterSaveData data)
        {
            if (data == null) return;
            data.nextFrostIceSpawnInSeconds = nextFrostIceSpawnRemainingSeconds >= 0d
                ? nextFrostIceSpawnRemainingSeconds
                : -1d;
        }

        private void RestoreFrostThermalFromSave(DisasterSaveData data)
        {
            thermalCore.Clear();
            if (balance != null)
                thermalCore.Configure(balance.CreateThermalSettings());

            thermalSaveBuffer.Clear();
            if (data != null && data.tiles != null)
            {
                for (int i = 0; i < data.tiles.Count; i++)
                {
                    DisasterTileRecord rec = data.tiles[i];
                    if (rec == null) continue;
                    if (rec.chillExposureSeconds <= 0.0001f && rec.warmthShieldRemainingSeconds <= 0.0001f)
                        continue;

                    thermalSaveBuffer.Add(new ThermalEntryRecord<HexCoordinates>(
                        new HexCoordinates(rec.q, rec.r),
                        rec.chillExposureSeconds,
                        rec.warmthShieldRemainingSeconds));
                }
            }

            thermalCore.ImportRecords(thermalSaveBuffer);

            if (data != null && data.nextFrostIceSpawnInSeconds >= 0d)
                nextFrostIceSpawnRemainingSeconds = data.nextFrostIceSpawnInSeconds;
            else
                ScheduleNextFrostIceSpawn();

            lastObservedTileCountForFrost = worldGenerator != null && worldGenerator.MapTiles != null
                ? worldGenerator.MapTiles.Count
                : -1;
            lastObservedFrostUnlocked = IsFrostveilUnlocked();
            frostThermalInitialized = true;

            // Recompute Chill Aura from restored FrostIce_ instances & notify VFX subscribers cleanly.
            RebuildFrostChillAura();
            SyncAllTrackedTileTimers();

            for (int i = 0; i < activeList.Count; i++)
            {
                var inst = activeList[i];
                if (inst == null || inst.kind != DisasterKind.Obstacle || !IsFrostIceInstance(inst.instanceId))
                    continue;
                if (worldGenerator != null && worldGenerator.MapTiles.TryGetValue(inst.origin, out GameObject tile) && tile != null)
                {
                    spawnedVisuals.TryGetValue(inst.instanceId, out GameObject visual);
                    FrostIceBlockSpawned?.Invoke(inst.origin, tile, visual, true);
                }
            }
        }

        // ------------------------------------------------------------------
        // QA / Play Mode Test Helpers
        // ------------------------------------------------------------------

        [ContextMenu("Test: Spawn Frostveil Growing Ice Block")]
        public bool TestSpawnFrostIceBlock()
        {
            if (TrySpawnDynamicFrostIceBlock(out HexCoordinates hex, showToastIfFocused: true))
            {
                Debug.Log($"[LumiWorld Frostveil] TEST spawned Growing Ice Block at {hex} (active={ActiveFrostIceCount}/{balance?.frostIceMaxActiveBlocks}).");
                return true;
            }
            Debug.LogWarning($"[LumiWorld Frostveil] Could not spawn Growing Ice Block (unlocked={IsFrostveilUnlocked()}, active={ActiveFrostIceCount}/{balance?.frostIceMaxActiveBlocks}).");
            return false;
        }

        [ContextMenu("Test: Clear All Frostveil Ice Blocks & Chill")]
        public int TestClearFrostIceBlocks()
        {
            var toEnd = new List<DisasterInstance>();
            for (int i = 0; i < activeList.Count; i++)
            {
                var inst = activeList[i];
                if (inst != null && inst.kind == DisasterKind.Obstacle && IsFrostIceInstance(inst.instanceId))
                    toEnd.Add(inst);
            }

            for (int i = 0; i < toEnd.Count; i++)
            {
                DisasterInstance inst = toEnd[i];
                GameObject tile = null;
                if (worldGenerator != null) worldGenerator.MapTiles.TryGetValue(inst.origin, out tile);
                EndDisaster(inst);
                if (tile != null) FrostIceBlockMelted?.Invoke(inst.origin, tile);
            }

            ClearFrostThermal();
            WorldSaveSystem.MarkDirty();
            Debug.Log($"[LumiWorld Frostveil] Cleared {toEnd.Count} Growing Ice Block(s) and reset Chill Aura.");
            return toEnd.Count;
        }

        private void ShuffleHexList(List<HexCoordinates> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                HexCoordinates tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
