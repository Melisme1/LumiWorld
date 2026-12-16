using System;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs.Islands;

namespace LumiWorld.Acs
{
    public sealed partial class DisasterRuntimeManager
    {
        private readonly List<double> windUses = new List<double>();

        public static bool IsReclamation(TileDisasterState state) =>
            state != null && state.ActiveDisasters.TryGetValue(DisasterKind.Obstacle, out var id) &&
            id != null && id.StartsWith(ReclamationPrefix, StringComparison.Ordinal);

        private static bool OnEmberDune(HexCoordinates hex)
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null && islands.IslandAt(hex) == "desert" && islands.IsUnlocked("desert");
        }

        public bool CanSweep(HexCoordinates hex, GameObject tile, out string reason)
        {
            reason = "Use Wind Sweep on an unlocked Ember Dune tile.";
            if (!runtimeReady || WorldLaunch.IsVisit || SaveSync.SavesSuspended ||
                WorldSaveSystem.Instance?.SavesBlocked == true || !OnEmberDune(hex) ||
                tile == null || worldGenerator == null || !worldGenerator.MapTiles.TryGetValue(hex, out var target) ||
                target != tile || !tile.TryGetComponent<HexTileInfo>(out var info)) return false;

            var state = tile.GetComponent<TileDisasterState>();
            bool reclamation = IsReclamation(state);
            bool hasAnyObstacle = reclamation || (state != null && state.hasObstacle);
            bool isBurned = state != null && state.isBurned;

            if (state != null && (state.Has(DisasterKind.Sandstorm) ||
                                  state.Has(DisasterKind.Heatwave) ||
                                  state.Has(DisasterKind.VolcanicEruption)))
            {
                reason = "Clear the active disaster with Pouring Rain first.";
                return false;
            }
            reason = "Wind Sweep clears desert debris, burned ruins, or dry arid sand.";
            int nonObstacleDisasters = 0;
            if (state != null)
            {
                foreach (var pair in state.ActiveDisasters)
                    if (pair.Key != DisasterKind.Obstacle) nonObstacleDisasters++;
            }
            if (IsTilePendingFire(tile) || nonObstacleDisasters > 0) return false;

            if (hasAnyObstacle || isBurned)
            {
                reason = string.Empty;
                return true;
            }

            if ((info.hasLushEnvironment && (state == null || !state.IsArid)) ||
                tile.GetComponentInChildren<PlacedCard>(true) != null ||
                (RiverNetworkManager.Instance != null && RiverNetworkManager.Instance.HasRiver(hex)))
            {
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public bool TrySweep(HexCoordinates hex, GameObject tile, int fee)
        {
            if (!CanSweep(hex, tile, out _) ||
                (fee > 0 && (CurrencyWallet.Instance == null || !CurrencyWallet.Instance.TrySpend(fee, CoinReason.PlacementFee))))
                return false;

            HabitatRuntimeManager.PrepareForWorldChange();
            var state = TileDisasterState.Ensure(tile);
            state.coordinates = hex;

            if (state.ActiveDisasters.TryGetValue(DisasterKind.Obstacle, out var obsId) &&
                disasters.TryGetValue(obsId, out var obsInstance))
            {
                EndDisaster(obsInstance);
            }
            state.hasObstacle = false;

            var info = tile.GetComponent<HexTileInfo>();
            if (!info.hasOriginalTileState)
                info.CaptureOriginalState(info.sourcePrefab, info.terrainTypeIndex, info.ElevationLevel, info.hasLushEnvironment);

            if (state.isBurned)
            {
                state.isBurned = false;
                state.health = 100f;
                ClearParticlesOnTile(hex);

                Transform own = tile.transform;
                for (int i = own.childCount - 1; i >= 0; i--)
                {
                    Transform child = own.GetChild(i);
                    if (child != null && (child.name.StartsWith("Habitat_", StringComparison.Ordinal) ||
                                          child.name.StartsWith("PlacedCard_", StringComparison.Ordinal)))
                    {
                        foreach (var placed in child.GetComponentsInChildren<PlacedCard>(true))
                            WorldSaveSystem.ForgetPlacement(placed);
                        Destroy(child.gameObject);
                    }
                }
                if (tile.GetComponent<SettlementTile>() == null)
                    info.isOccupied = false;
                else
                    SettlementClusterManager.Instance?.RefreshSettlementAt(hex);
                HexBiomeClusterConnector.Instance?.RestoreMissingBridges();
            }

            info.hasLushEnvironment = true;
            state.aridity = 0f;
            state.RefreshVisual();
            WindSweepVfx.Show(tile, false);
            RecordWindUse(hex);
            HabitatRuntimeManager.NotifyWorldChanged();
            if (HabitatRuntimeManager.TryGetActive(out var hm)) hm.RefreshNow();
            WorldSaveSystem.MarkDirty();
            return true;
        }

        private void RecordWindUse(HexCoordinates hex)
        {
            var rule = balance.GetRule(DisasterKind.Sandstorm);
            if (rule == null || !rule.enabled) return;
            double now = clock.NowSeconds;
            windUses.RemoveAll(t => now - t > balance.sandstormWindWindowSeconds);
            windUses.Add(now);
            int threshold = Mathf.Max(2, balance.sandstormWindThreshold);
            if (windUses.Count < threshold)
            {
                if (windUses.Count == threshold - 1)
                    HexPlacementPreviewHUD.ShowFeedbackToast("Strong winds! Another quick sweep may trigger a sandstorm.");
                return;
            }
            windUses.Clear();
            var storm = SpawnDisaster(DisasterKind.Sandstorm, hex);
            if (storm != null)
                HexPlacementPreviewHUD.ShowFeedbackToast($"Sandstorm! Affected tiles slow production for {storm.totalSeconds:0} seconds.");
        }

        private static bool CanCoverWithSand(HexCoordinates hex, GameObject tile) =>
            tile != null && OnEmberDune(hex) &&
            (!tile.TryGetComponent<TileDisasterState>(out var state) || !state.Has(DisasterKind.Sandstorm));

        // A single burst, including bare land. Never replace an existing storm's ownership of a tile.
        private void CoverWithSand(DisasterInstance storm)
        {
            var rule = balance.GetRule(DisasterKind.Sandstorm);
            if (rule == null || rule.spreadRadius <= 0) return;
            int covered = 1;
            for (int i = 0; i < 6 && covered < rule.maxTiles; i++)
            {
                var hex = storm.origin.GetNeighbor(i);
                if (!worldGenerator.MapTiles.TryGetValue(hex, out var tile) || !CanCoverWithSand(hex, tile)) continue;
                ApplyToTile(storm, tile);
                covered++;
            }
        }
    }
}
