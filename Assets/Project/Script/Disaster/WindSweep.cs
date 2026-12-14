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
            if (state != null && state.Has(DisasterKind.Sandstorm))
            {
                reason = "Wait for the sandstorm to pass.";
                return false;
            }
            reason = "Wind Sweep clears desert debris or prepares empty dry land.";
            if (IsTilePendingFire(tile) || (state != null && (state.isBurned ||
                state.ActiveDisasters.Count > (reclamation ? 1 : 0) || (state.hasObstacle && !reclamation)))) return false;
            if (reclamation)
            {
                if (!disasters.ContainsKey(state.ActiveDisasters[DisasterKind.Obstacle])) return false;
            }
            else if ((info.hasLushEnvironment && (state == null || !state.IsArid)) ||
                     tile.GetComponentInChildren<PlacedCard>(true) != null ||
                     (RiverNetworkManager.Instance != null && RiverNetworkManager.Instance.HasRiver(hex))) return false;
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
            if (IsReclamation(state))
                EndDisaster(disasters[state.ActiveDisasters[DisasterKind.Obstacle]]);
            var info = tile.GetComponent<HexTileInfo>();
            if (!info.hasOriginalTileState)
                info.CaptureOriginalState(info.sourcePrefab, info.terrainTypeIndex, info.ElevationLevel, info.hasLushEnvironment);
            info.hasLushEnvironment = true;
            state.aridity = 0f;
            state.RefreshVisual();
            WindSweepVfx.Show(tile, false);
            RecordWindUse(hex);
            HabitatRuntimeManager.NotifyWorldChanged();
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
