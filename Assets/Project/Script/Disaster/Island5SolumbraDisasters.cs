using System;
using System.Collections.Generic;
using LumiWorld.Acs.Islands;
using LumiWorld.Acs.TimeSystem;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Island 5 (Solumbra) Phase-Bound Disasters, SolumbraShift Runtime, Overflip Instability,
    /// and Legend Full-Biome Revival cluster collection:
    /// - SolarEclipse (Day Tier 2): Covers ALL active Day biomes on Solumbra, 0x harvest, 25% HP floor (non-destructive).
    /// - LunarEclipse (Night Tier 2): Covers ALL active Night biomes on Solumbra, 0x harvest, 25% HP floor (non-destructive).
    /// - SolarStorm (Day Tier 3): Local to 1 active Day biome cluster, drains HP to 0% -> Solumbra Ruins + EclipseSickness.
    /// - UmbralCorruption (Night Tier 3): Local to 1 active Night biome cluster, drains HP to 0% -> Solumbra Ruins + EclipseSickness.
    /// - SolumbraShift (Special Tool): Dispels ALL active Solumbra calamities AND flips global Day <-> Night phase.
    ///   Clean manual flips accumulate Overflip Instability (rolling window); dispelling calamities does NOT add Instability.
    /// </summary>
    public sealed partial class DisasterRuntimeManager
    {
        private const string SolumbraIslandId = "solumbra";

        private readonly List<double> solumbraShiftUses = new List<double>();
        private GlobalDayNightRuntime subscribedDayNight;

        /// <summary>Fired when SolarStorm or UmbralCorruption destroys a Solumbra tile to 0% HP.</summary>
        public event Action<HexCoordinates, GameObject> SolumbraTileRuined;

        /// <summary>Fired when Legend Divine Revival restores a Solumbra Ruins tile.</summary>
        public event Action<HexCoordinates, GameObject> SolumbraTileRestored;

        /// <summary>
        /// Fired whenever SolumbraShift is cast on Solumbra (VFX hook for Phase V).
        /// Parameters: (originHex, originTile, newPhase, dispelledCount, triggeredOverflip, overflipKind).
        /// </summary>
        public event Action<HexCoordinates, GameObject, DayNightPhase, int, bool, DisasterKind> SolumbraShiftCast;

        /// <summary>Fired whenever Legend Divine Revival restores a biome cluster (or single tile).</summary>
        public event Action<IReadOnlyList<GameObject>> BiomeRevived;

        public static bool IsSolumbraDisasterKind(DisasterKind kind) => DisasterCatalog.IsSolumbraDisaster(kind);

        public static bool HasActiveSolumbraDisaster(TileDisasterState state) =>
            state != null &&
            (state.Has(DisasterKind.SolarEclipse) ||
             state.Has(DisasterKind.LunarEclipse) ||
             state.Has(DisasterKind.SolarStorm) ||
             state.Has(DisasterKind.UmbralCorruption));

        public bool HasAnyActiveSolumbraDisasterOnMap()
        {
            for (int i = 0; i < activeList.Count; i++)
            {
                if (activeList[i] != null && IsSolumbraDisasterKind(activeList[i].kind))
                    return true;
            }
            return false;
        }

        public int GetSolumbraInstabilityCount()
        {
            if (clock == null) return 0;
            PruneSolumbraShiftWindow(clock.NowSeconds);
            return solumbraShiftUses.Count;
        }

        private static bool OnSolumbra(HexCoordinates hex)
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null &&
                   string.Equals(islands.IslandAt(hex), SolumbraIslandId, StringComparison.OrdinalIgnoreCase) &&
                   islands.IsUnlocked(SolumbraIslandId);
        }

        private static bool IsSolumbraUnlocked()
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null && islands.IsUnlocked(SolumbraIslandId);
        }

        private void ConnectSolumbraPhaseHook()
        {
            if (WorldLaunch.IsVisit) return;
            var dayNight = GlobalDayNightRuntime.Instance;
            if (dayNight == null || subscribedDayNight == dayNight) return;
            DisconnectSolumbraPhaseHook();
            subscribedDayNight = dayNight;
            subscribedDayNight.PhaseChanged += HandleGlobalPhaseChangedForSolumbra;
        }

        private void DisconnectSolumbraPhaseHook()
        {
            if (subscribedDayNight != null)
            {
                subscribedDayNight.PhaseChanged -= HandleGlobalPhaseChangedForSolumbra;
                subscribedDayNight = null;
            }
        }

        /// <summary>
        /// When the global clock transitions Day -> Night or Night -> Day, any Solumbra calamities
        /// belonging to the outgoing phase dissipate automatically.
        /// </summary>
        private void HandleGlobalPhaseChangedForSolumbra(DayNightPhase previous, DayNightPhase current, bool manual)
        {
            if (WorldLaunch.IsVisit || activeList == null || activeList.Count == 0) return;

            bool nowNight = current == DayNightPhase.Night;
            var toEnd = new List<DisasterInstance>();
            for (int i = 0; i < activeList.Count; i++)
            {
                var inst = activeList[i];
                if (inst == null || !IsSolumbraDisasterKind(inst.kind)) continue;
                bool isDayDisaster = DisasterCatalog.IsSolumbraDayDisaster(inst.kind);
                bool isNightDisaster = DisasterCatalog.IsSolumbraNightDisaster(inst.kind);
                if ((nowNight && isDayDisaster) || (!nowNight && isNightDisaster))
                {
                    toEnd.Add(inst);
                }
            }

            for (int i = 0; i < toEnd.Count; i++)
            {
                EndDisaster(toEnd[i]);
            }
        }

        private void CaptureSolumbraForSave(DisasterSaveData data, double now)
        {
            if (data == null) return;
            PruneSolumbraShiftWindow(now);
            data.solumbraShiftUseAges = solumbraShiftUses.ConvertAll(time => Math.Max(0, now - time));
        }

        private void RestoreSolumbraFromSave(DisasterSaveData data, double now)
        {
            solumbraShiftUses.Clear();
            if (data == null || data.solumbraShiftUseAges == null) return;
            double window = balance != null ? Math.Max(1.0, balance.solumbraOverflipWindowSeconds) : 45.0;
            for (int i = 0; i < data.solumbraShiftUseAges.Count; i++)
            {
                double age = data.solumbraShiftUseAges[i];
                if (age >= 0 && age <= window) solumbraShiftUses.Add(now - age);
            }
        }

        private void ShiftSolumbraClocksDuringPause(double pausedDelta)
        {
            if (pausedDelta <= 0) return;
            for (int i = 0; i < solumbraShiftUses.Count; i++)
                solumbraShiftUses[i] += pausedDelta;
        }

        private void PruneSolumbraShiftWindow(double now)
        {
            double window = balance != null ? Math.Max(1.0, balance.solumbraOverflipWindowSeconds) : 45.0;
            double cutoff = now - window;
            solumbraShiftUses.RemoveAll(t => t < cutoff);
        }

        // ------------------------------------------------------------------
        // Eligibility & Coverage (All-Phase Eclipses vs Local Storm/Corruption)
        // ------------------------------------------------------------------

        private static bool MatchesSolumbraDisasterPhase(DisasterKind kind, BiomeAffinity affinity)
        {
            if (DisasterCatalog.IsSolumbraDayDisaster(kind))
                return HabitatDataRules.IsSolumbraDayAffinity(affinity);
            if (DisasterCatalog.IsSolumbraNightDisaster(kind))
                return HabitatDataRules.IsSolumbraNightAffinity(affinity);
            return false;
        }

        private bool CanCoverSolumbraTile(DisasterKind kind, HexCoordinates hex, GameObject tile, bool checkLegendWard = true)
        {
            if (tile == null || !OnSolumbra(hex) || HasBuilding(tile)) return false;

            if (tile.TryGetComponent<TileDisasterState>(out var state) &&
                (state.Has(kind) || state.hasObstacle || state.IsDestroyed))
            {
                return false;
            }

            if (!IsBiomeTile(hex, tile)) return false;

            BiomeAffinity aff = ResolveAffinity(tile);
            if (!MatchesSolumbraDisasterPhase(kind, aff)) return false;

            if (checkLegendWard &&
                HybridAuraResolver.TryGetActive(out var aura) &&
                aura.TryBlockDisasterAtHex(kind, hex, out _))
            {
                return false;
            }

            return true;
        }

        private bool TryPickSolumbraSpawnTile(DisasterKind kind, out HexCoordinates origin, bool ignoreCurrentPhase = false)
        {
            origin = default;
            if (!IsSolumbraUnlocked() || worldGenerator == null || worldGenerator.MapTiles == null)
                return false;

            if (!ignoreCurrentPhase)
            {
                bool isNight = GlobalDayNightRuntime.Instance != null && GlobalDayNightRuntime.Instance.IsNight;
                if (DisasterCatalog.IsSolumbraDayDisaster(kind) && isNight) return false;
                if (DisasterCatalog.IsSolumbraNightDisaster(kind) && !isNight) return false;
            }

            var candidates = new List<HexCoordinates>();
            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null) continue;
                if (!CanCoverSolumbraTile(kind, pair.Key, pair.Value)) continue;
                var state = pair.Value.GetComponent<TileDisasterState>();
                if (state != null && state.HasAnyDisaster) continue;
                candidates.Add(pair.Key);
            }

            if (candidates.Count == 0) return false;
            origin = candidates[rng.Next(candidates.Count)];
            return true;
        }

        /// <summary>
        /// SolarEclipse (Day) &amp; LunarEclipse (Night): wraps EVERY active same-phase biome tile across Solumbra!
        /// </summary>
        private void CoverSolumbraEclipseAllMatchingBiomes(DisasterInstance instance)
        {
            if (worldGenerator == null || instance == null || worldGenerator.MapTiles == null) return;
            int maxTiles = balance != null ? Mathf.Max(30, balance.ResolveMaxTiles(instance.kind)) : 60;
            int covered = 1;

            foreach (var pair in worldGenerator.MapTiles)
            {
                if (covered >= maxTiles) break;
                if (pair.Key.Equals(instance.origin) || pair.Value == null) continue;
                if (!CanCoverSolumbraTile(instance.kind, pair.Key, pair.Value)) continue;
                ApplyToTile(instance, pair.Value);
                covered++;
            }
        }

        /// <summary>
        /// SolarStorm (Day) &amp; UmbralCorruption (Night): wraps 1 local matching-phase biome cluster on Solumbra.
        /// </summary>
        private void CoverSolumbraLocalCluster(DisasterInstance instance)
        {
            if (worldGenerator == null || instance == null || worldGenerator.MapTiles == null) return;
            int maxTiles = balance != null ? balance.ResolveMaxTiles(instance.kind) : 10;
            int covered = 1;

            if (HabitatRuntimeManager.TryGetActive(out var hm))
            {
                HabitatState habitat = hm.FindHabitatByHex(instance.origin);
                if (habitat != null && habitat.members != null && habitat.members.Count > 1)
                {
                    for (int i = 0; i < habitat.members.Count && covered < maxTiles; i++)
                    {
                        var member = habitat.members[i];
                        if (member == null || member.hex.Equals(instance.origin)) continue;
                        if (!worldGenerator.MapTiles.TryGetValue(member.hex, out GameObject tile)) continue;
                        if (!CanCoverSolumbraTile(instance.kind, member.hex, tile)) continue;
                        ApplyToTile(instance, tile);
                        covered++;
                    }
                    return;
                }
            }

            // Fallback BFS across connected matching terrain cards if cluster isn't confirmed yet
            if (!worldGenerator.MapTiles.TryGetValue(instance.origin, out GameObject originTile) || originTile == null)
                return;
            var clusterTiles = new List<(HexCoordinates hex, GameObject tile)>();
            CollectBiomeRevivalCluster(instance.origin, originTile, clusterTiles);
            for (int i = 0; i < clusterTiles.Count && covered < maxTiles; i++)
            {
                var entry = clusterTiles[i];
                if (entry.hex.Equals(instance.origin)) continue;
                if (!CanCoverSolumbraTile(instance.kind, entry.hex, entry.tile)) continue;
                ApplyToTile(instance, entry.tile);
                covered++;
            }
        }

        private void DestroyTileBySolumbra(DisasterInstance instance, GameObject tileObj)
        {
            if (instance == null || tileObj == null) return;
            WorldSaveSystem.MarkDirty();
            instance.destroyedCount++;

            var shrinkScope = new HashSet<HexCoordinates>();
            if (TryResolveTileHex(tileObj, out var hex) && HabitatRuntimeManager.TryGetActive(out var habitatsBefore))
            {
                var before = habitatsBefore.FindHabitatByHex(hex);
                if (before != null && before.members != null)
                    foreach (var member in before.members) shrinkScope.Add(member.hex);
            }

            ReturnCreaturesOnTile(tileObj);

            var state = TileDisasterState.Ensure(tileObj);
            if (state != null)
            {
                state.isSolumbraRuins = true;
                state.health = 0f;
                state.RefreshVisual();
            }

            SuppressHabitatOnTile(tileObj);
            if (TryResolveTileHex(tileObj, out var ruinedHex))
            {
                SolumbraTileRuined?.Invoke(ruinedHex, tileObj);
            }

            HabitatRuntimeManager.NotifyWorldChanged();
            if (HabitatRuntimeManager.TryGetActive(out var habitatsAfter)) habitatsAfter.RefreshNow();

            int excessReturned = CreatureRecall.ReturnExcessCreatures(shrinkScope);
            if (excessReturned > 0)
            {
                string cause = DisasterCatalog.DisplayName(instance.kind);
                HexPlacementPreviewHUD.ShowFeedbackToast(excessReturned == 1
                    ? $"{cause} ruined a Solumbra tile, returning 1 creature to your deck."
                    : $"{cause} ruined a Solumbra tile, returning {excessReturned} creatures to your deck.");
            }
            DisasterChanged?.Invoke(instance);
        }

        // ------------------------------------------------------------------
        // SolumbraShift Special Card (Dispel ALL Solumbra Calamities + Flip Phase + Overflip)
        // ------------------------------------------------------------------

        public bool CanUseSolumbraShift(HexCoordinates hex, GameObject tile, out string reason)
        {
            reason = string.Empty;
            if (!runtimeReady || tile == null || worldGenerator == null ||
                !worldGenerator.MapTiles.TryGetValue(hex, out var mapped) || mapped != tile)
            {
                reason = "Solumbra Shift is unavailable.";
                return false;
            }
            if (WorldLaunch.IsVisit || SaveSync.SavesSuspended || WorldSaveSystem.Instance?.SavesBlocked == true)
            {
                reason = "Solumbra Shift cannot be used while visiting another world.";
                return false;
            }
            if (!OnSolumbra(hex))
            {
                reason = "Use Solumbra Shift on Solumbra island.";
                return false;
            }
            var dayNight = GlobalDayNightRuntime.Instance;
            if (dayNight == null)
            {
                reason = "Global Day/Night clock is unavailable.";
                return false;
            }
            if (dayNight.IsPaused)
            {
                reason = "Resume gameplay before shifting Day and Night.";
                return false;
            }
            return true;
        }

        public bool TryUseSolumbraShift(HexCoordinates hex, GameObject tile, int fee)
        {
            if (!CanUseSolumbraShift(hex, tile, out string reason))
            {
                if (!string.IsNullOrEmpty(reason)) HexPlacementPreviewHUD.ShowFeedbackToast(reason);
                return false;
            }

            var dayNight = GlobalDayNightRuntime.Instance;
            if (fee > 0 && (CurrencyWallet.Instance == null || !CurrencyWallet.Instance.TrySpend(fee, CoinReason.PlacementFee)))
            {
                return false;
            }

            // 1. Dispel ALL active Solumbra calamities BEFORE flipping (zero Overflip penalty when cleansing!)
            var toDispel = new List<DisasterInstance>();
            for (int i = 0; i < activeList.Count; i++)
            {
                var inst = activeList[i];
                if (inst != null && IsSolumbraDisasterKind(inst.kind))
                    toDispel.Add(inst);
            }

            int dispelledCount = toDispel.Count;
            for (int i = 0; i < toDispel.Count; i++)
            {
                EndDisaster(toDispel[i]);
            }

            // 2. Flip global Day <-> Night phase (confirmed rule: dispels calamities AND flips island phase!)
            if (!dayNight.TryManualFlip(out string flipBlock))
            {
                if (!string.IsNullOrEmpty(flipBlock)) HexPlacementPreviewHUD.ShowFeedbackToast(flipBlock);
                return false;
            }

            DayNightPhase newPhase = dayNight.CurrentPhase;
            bool triggeredOverflip = false;
            DisasterKind overflipKind = DisasterKind.Obstacle;

            // 3. Overflip Instability: ONLY clean manual flips accumulate risk; cleansing eases instability!
            double now = clock.NowSeconds;
            PruneSolumbraShiftWindow(now);

            if (dispelledCount > 0)
            {
                if (solumbraShiftUses.Count > 0)
                    solumbraShiftUses.RemoveAt(0);
            }
            else if (balance != null && balance.spawnSolumbraCalamityOnOverflip)
            {
                solumbraShiftUses.Add(now);
                int threshold = Mathf.Max(2, balance.solumbraOverflipThreshold);
                if (solumbraShiftUses.Count >= threshold)
                {
                    solumbraShiftUses.Clear();
                    DisasterKind[] newPhaseKinds = newPhase == DayNightPhase.Night
                        ? new[] { DisasterKind.LunarEclipse, DisasterKind.UmbralCorruption }
                        : new[] { DisasterKind.SolarEclipse, DisasterKind.SolarStorm };
                    DisasterKind pick = newPhaseKinds[rng.Next(newPhaseKinds.Length)];
                    if (TryPickSolumbraSpawnTile(pick, out HexCoordinates overflipOrigin, ignoreCurrentPhase: true))
                    {
                        if (SpawnDisaster(pick, overflipOrigin) != null)
                        {
                            triggeredOverflip = true;
                            overflipKind = pick;
                        }
                    }
                }
            }

            WorldSaveSystem.MarkDirty();
            SolumbraShiftCast?.Invoke(hex, tile, newPhase, dispelledCount, triggeredOverflip, overflipKind);

            string phaseLabel = newPhase == DayNightPhase.Night ? "Night" : "Day";
            if (triggeredOverflip)
            {
                HexPlacementPreviewHUD.ShowFeedbackToast(
                    $"Solumbra shifted to {phaseLabel} — rapid phase shifts triggered {DisasterCatalog.DisplayName(overflipKind)}!");
            }
            else if (dispelledCount > 0)
            {
                HexPlacementPreviewHUD.ShowFeedbackToast(
                    $"Solumbra Shift dispelled {dispelledCount} {(dispelledCount == 1 ? "calamity" : "calamities")} and shifted the island to {phaseLabel}!");
            }
            else
            {
                int risk = solumbraShiftUses.Count;
                int limit = balance != null ? Mathf.Max(2, balance.solumbraOverflipThreshold) : 3;
                HexPlacementPreviewHUD.ShowFeedbackToast(
                    risk >= limit - 1
                        ? $"Solumbra shifted to {phaseLabel}! Warning: Phase instability is high ({risk}/{limit})."
                        : $"Solumbra shifted to {phaseLabel}!");
            }

            return true;
        }

        /// <summary>Debug/QA helper to spawn a specific Solumbra calamity directly on the active matching-phase biomes.</summary>
        public DisasterInstance TestSpawnSolumbraDisaster(DisasterKind kind)
        {
            if (!IsSolumbraDisasterKind(kind)) return null;
            if (TryPickSolumbraSpawnTile(kind, out HexCoordinates origin, ignoreCurrentPhase: true))
            {
                return SpawnDisaster(kind, origin);
            }
            return null;
        }

        // ------------------------------------------------------------------
        // Legend Divine Revival — Full-Biome BFS Cluster Collector (All 5 Islands!)
        // ------------------------------------------------------------------

        private static string ResolveTerrainCardIdForRevival(GameObject tileObj)
        {
            if (tileObj == null) return string.Empty;
            var placed = tileObj.GetComponentsInChildren<PlacedCard>(true);
            for (int i = 0; i < placed.Length; i++)
            {
                if (placed[i] == null || placed[i].cardData == null) continue;
                if (placed[i].CardType == CardType.Terrain &&
                    !placed[i].cardData.isRiverCard &&
                    !placed[i].cardData.IsSettlementCard())
                {
                    return placed[i].cardData.EffectiveCardId;
                }
            }
            return string.Empty;
        }

        private static int ResolveClusterIdForRevival(GameObject tileObj)
        {
            if (tileObj == null) return 0;
            var placed = tileObj.GetComponentsInChildren<PlacedCard>(true);
            for (int i = 0; i < placed.Length; i++)
            {
                if (placed[i] != null && placed[i].CardType == CardType.Terrain && placed[i].clusterId > 0)
                    return placed[i].clusterId;
            }
            return 0;
        }

        /// <summary>
        /// Collects every tile belonging to the same connected biome cluster as <paramref name="originHex"/>,
        /// including tiles already destroyed (burned / frozenRuins / solumbraRuins) whose Habitat props are suppressed.
        /// Falls back cleanly to the single target tile if it has no terrain biome card (e.g. bare arid tile).
        /// </summary>
        public void CollectBiomeRevivalCluster(
            HexCoordinates originHex,
            GameObject originTile,
            List<(HexCoordinates hex, GameObject tile)> results)
        {
            if (results == null) return;
            results.Clear();
            if (originTile == null) return;
            if (worldGenerator == null || worldGenerator.MapTiles == null)
            {
                results.Add((originHex, originTile));
                return;
            }

            string originCardId = ResolveTerrainCardIdForRevival(originTile);
            if (string.IsNullOrEmpty(originCardId))
            {
                results.Add((originHex, originTile));
                return;
            }

            int originClusterId = ResolveClusterIdForRevival(originTile);
            var originInfo = originTile.GetComponent<HexTileInfo>();
            int originElevation = originInfo != null ? originInfo.ElevationLevel : -1;
            string originRegion = IslandRuntimeManager.Instance?.IslandAt(originHex);

            var visited = new HashSet<HexCoordinates> { originHex };
            var queue = new Queue<(HexCoordinates hex, GameObject tile)>();
            queue.Enqueue((originHex, originTile));

            const int MaxBiomeReviveTiles = 10;
            while (queue.Count > 0 && results.Count < MaxBiomeReviveTiles)
            {
                var current = queue.Dequeue();
                results.Add(current);

                for (int dir = 0; dir < 6; dir++)
                {
                    HexCoordinates neighborHex = current.hex.GetNeighbor(dir);
                    if (visited.Contains(neighborHex)) continue;
                    if (!worldGenerator.MapTiles.TryGetValue(neighborHex, out GameObject neighborTile) || neighborTile == null)
                        continue;

                    if (originRegion != null &&
                        !string.Equals(IslandRuntimeManager.Instance?.IslandAt(neighborHex), originRegion, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string neighborCardId = ResolveTerrainCardIdForRevival(neighborTile);
                    if (!string.Equals(neighborCardId, originCardId, StringComparison.OrdinalIgnoreCase))
                        continue;

                    // If both tiles carry an explicit clusterId, require same cluster so adjacent distinct clusters don't bleed together.
                    int neighborClusterId = ResolveClusterIdForRevival(neighborTile);
                    if (originClusterId > 0 && neighborClusterId > 0 && neighborClusterId != originClusterId)
                        continue;

                    // For elevation-tiered islands (Wet / Frost / Solumbra), require matching elevation tier.
                    if (originElevation >= 0)
                    {
                        var nInfo = neighborTile.GetComponent<HexTileInfo>();
                        if (nInfo != null && nInfo.ElevationLevel >= 0 && nInfo.ElevationLevel != originElevation)
                            continue;
                    }

                    visited.Add(neighborHex);
                    queue.Enqueue((neighborHex, neighborTile));
                }
            }
        }
    }
}
