using UnityEngine;

namespace LumiWorld.Acs.Islands
{
    public static class IslandPlacementRules
    {
        private static bool terraforming;
        public static bool UsesPreparedNaturePlacement(CardData card)
        {
            if (card == null || card.cardType != CardType.Terrain) return false;
            var definition = IslandRuntimeManager.Instance?.Catalog.Find(card.islandId);
            return definition != null ? definition.allowsTerraform : (card.islandId == "wet" || card.islandId == "frost");
        }

        public static bool CanCardBelongToIsland(CardData card, string islandId)
        {
            if (card == null) return false;
            string target = string.IsNullOrEmpty(islandId) ? "starter" : islandId;
            var island = IslandRuntimeManager.Instance?.Catalog.Find(target);
            if (island?.startingTools != null && System.Array.Exists(island.startingTools,
                tool => tool != null && !string.IsNullOrEmpty(tool.cardID) &&
                    string.Equals(tool.cardID, card.cardID, System.StringComparison.Ordinal)))
                return IslandRuntimeManager.Instance.IsUnlocked(target);
            if (island?.allowsSharedSettlements == true && card.IsSettlementCard())
                return IslandRuntimeManager.Instance.IsUnlocked(target);
            if (card.sharedAcrossUnlockedIslands)
            {
                var mgr = IslandRuntimeManager.Instance;
                return target == "starter" || (mgr != null && mgr.IsUnlocked(target));
            }
            if (card.IsPouringRainCard())
            {
                bool allowedRegion = string.Equals(target, "wet", System.StringComparison.OrdinalIgnoreCase)
                    || string.Equals(target, "desert", System.StringComparison.OrdinalIgnoreCase);
                if (!allowedRegion) return false;
                var mgr = IslandRuntimeManager.Instance;
                return mgr == null || mgr.IsUnlocked(target);
            }
            if (card.IsRainbowSunbreak())
            {
                bool allowedRegion = string.Equals(target, "wet", System.StringComparison.OrdinalIgnoreCase)
                    || string.Equals(target, "starter", System.StringComparison.OrdinalIgnoreCase);
                if (!allowedRegion) return false;
                var mgr = IslandRuntimeManager.Instance;
                return mgr == null || mgr.IsUnlocked(target);
            }
            if (card.IsSharedRainCard())
            {
                var catalog = IslandRuntimeManager.Instance != null ? IslandRuntimeManager.Instance.Catalog : null;
                return catalog == null || catalog.AllowsRain(target);
            }
            string owner = string.IsNullOrEmpty(card.islandId) ? "starter" : card.islandId;
            return string.Equals(owner, target, System.StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsEmptyWetTerraformableTile(CardData card, HexCoordinates hex, GameObject tile, out int elevationLevel, out string reason)
        {
            elevationLevel = -1;
            reason = string.Empty;
            var islands = IslandRuntimeManager.Instance;
            if (card == null || tile == null)
            {
                reason = "Invalid tile.";
                return false;
            }
            if (islands != null)
            {
                string region = islands.IslandAt(hex);
                if (region == null || !islands.IsUnlocked(region) || islands.Catalog.Find(region)?.allowsTerraform != true)
                {
                    reason = "Use Raise / Lower Land on an unlocked island that supports terraforming.";
                    return false;
                }
            }

            var info = tile.GetComponent<HexTileInfo>();
            if (info == null || info.ElevationLevel < 0 || info.ElevationLevel > 2)
            {
                reason = "This tile cannot be raised or lowered.";
                return false;
            }

            foreach (var placed in tile.GetComponentsInChildren<PlacedCard>(true))
            {
                if (placed.CardType != CardType.Special || placed.cardData.IsRiverCard())
                {
                    reason = "Raise or lower an empty tile first.";
                    return false;
                }
            }

            var disaster = tile.GetComponent<TileDisasterState>();
            if ((disaster != null && (disaster.HasAnyDisaster || disaster.isBurned || disaster.isFrozenRuins || disaster.hasObstacle)) ||
                (RiverNetworkManager.Instance != null && RiverNetworkManager.Instance.HasRiver(hex)))
            {
                reason = "Clear the tile before changing its elevation.";
                return false;
            }

            elevationLevel = info.ElevationLevel;
            return true;
        }

        public static bool CanTerraformTile(CardData card, HexCoordinates hex, GameObject tile, int direction, out string reason)
        {
            if (Mathf.Abs(direction) != 1)
            {
                reason = "Invalid terraform direction.";
                return false;
            }

            if (!IsEmptyWetTerraformableTile(card, hex, tile, out int elevationLevel, out reason))
            {
                return false;
            }

            int nextLevel = elevationLevel + direction;
            if (nextLevel < 0 || nextLevel > 2)
            {
                reason = direction > 0
                    ? "Tile is already at High — switch to Lower."
                    : "Tile is already at Low — switch to Raise.";
                return false;
            }

            return true;
        }

        public static bool CanUse(CardData card, HexCoordinates hex, GameObject tile, out string reason)
        {
            reason = string.Empty;
            var islands = IslandRuntimeManager.Instance;
            if (card == null) return true;
            var info = tile != null ? tile.GetComponent<HexTileInfo>() : null;
            if (islands == null)
            {
                if (card.cardType == CardType.Terrain && info != null &&
                    HabitatRuntimeManager.TryGetActive(out var standaloneHabitat) &&
                    standaloneHabitat.Catalog.TryGetHabitat(card.cardID, out var standaloneDef) &&
                    BiomeElevationRules.HasElevationRule(standaloneDef.affinity) &&
                    !BiomeElevationRules.AllowsElevation(standaloneDef.affinity, info.ElevationLevel))
                {
                    reason = BiomeElevationRules.DescribeRequirement(standaloneDef.affinity);
                    return false;
                }
                return true;
            }
            string region = islands.IslandAt(hex);
            if (region == null || !islands.IsUnlocked(region))
            { reason = "Use this card on an unlocked island."; return false; }
            if (!CanCardBelongToIsland(card, region))
            {
                reason = card.IsSharedRainCard() ? "Rain cannot be used on this island." : "Use this card on its own unlocked island.";
                return false;
            }
            var state = tile.GetComponent<TileDisasterState>();
            if (state != null && (state.Has(DisasterKind.Sandstorm) ||
                                  state.Has(DisasterKind.Heatwave) ||
                                  state.Has(DisasterKind.VolcanicEruption)))
            {
                if (!card.IsPouringRainCard() && !card.IsDivineRevival())
                {
                    reason = card.IsRainCard()
                        ? "Requires Pouring Rain (Wet Island) to stop this disaster."
                        : "Clear this disaster with Pouring Rain first.";
                    return false;
                }
            }
            bool burnedOrClearableByAnyTool = state != null && state.isBurned &&
                (card.IsWindSweep() || card.IsPouringRainCard() || card.IsDivineRevival());
            if (!burnedOrClearableByAnyTool && !card.IsWindSweep() && !card.IsDivineRevival() && region == "desert" &&
                (DisasterRuntimeManager.IsReclamation(state) || (state != null && state.IsArid && !state.HasAnyDisaster && !state.isBurned)))
            { reason = "Use Wind Sweep to reclaim this tile."; return false; }
            if (!card.IsThermalWarmth() && !card.IsDivineRevival() && region == "frost" &&
                DisasterRuntimeManager.IsFrostIceBlock(state))
            { reason = "Use Thermal Warmth to melt this ice block first."; return false; }
            if (state != null && DisasterRuntimeManager.HasActiveSunbreakCurableDisaster(state))
            {
                bool allowRainOnMixed = card.IsRainCard() &&
                    (state.Has(DisasterKind.ForestFire) || state.Has(DisasterKind.Drought) || state.isBurned);
                if (!card.IsRainbowSunbreak() && !card.IsDivineRevival() && !allowRainOnMixed)
                {
                    reason = card.IsRainCard()
                        ? "Use Rainbow Sunbreak (Wet Island) to dispel this storm."
                        : "Dispel this storm with Rainbow Sunbreak first.";
                    return false;
                }
            }
            if (state != null && DisasterRuntimeManager.HasActiveFrostDisaster(state))
            {
                if (!card.IsThermalWarmth() && !card.IsDivineRevival())
                {
                    reason = "Clear this cold disaster with Thermal Warmth first.";
                    return false;
                }
            }
            if (state != null && (state.isFrozenRuins || state.isSolumbraRuins) && !card.IsDivineRevival())
            {
                reason = state.isSolumbraRuins
                    ? "Use Divine Revival (Legend) to restore this ruined Solumbra biome."
                    : "Use Divine Revival (Legend) to restore this frozen ruin.";
                return false;
            }
            if (state != null && DisasterRuntimeManager.HasActiveSolumbraDisaster(state))
            {
                if (!card.IsSolumbraShift() && !card.IsDivineRevival())
                {
                    reason = "Dispel this Solumbra calamity with Solumbra Shift first.";
                    return false;
                }
            }
            if (card.IsTerraformTool() && card.elevationChange != 0)
            {
                if (!CanTerraformTile(card, hex, tile, card.elevationChange, out reason)) return false;
            }
            if (card.cardType == CardType.Terrain && HabitatRuntimeManager.TryGetActive(out var habitat) &&
                habitat.Catalog.TryGetHabitat(card.cardID, out var definition))
            {
                if (UsesPreparedNaturePlacement(card))
                {
                    bool requiresWatering = islands.Catalog == null || islands.Catalog.AllowsRain(region);
                    if (requiresWatering && (info == null || !info.hasLushEnvironment))
                    { reason = "Use Rain to prepare this tile first."; return false; }
                }
                if (BiomeElevationRules.HasElevationRule(definition.affinity) &&
                    (info == null || !BiomeElevationRules.AllowsElevation(definition.affinity, info.ElevationLevel)))
                {
                    reason = BiomeElevationRules.DescribeRequirement(definition.affinity);
                    return false;
                }
            }
            return true;
        }

        public static bool TryTerraform(CardData card, HexCoordinates hex, HexWorldGenerator world)
        {
            int dir = card != null ? card.elevationChange : 0;
            return TryTerraform(card, hex, world, dir);
        }

        public static bool TryTerraform(CardData card, HexCoordinates hex, HexWorldGenerator world, int directionOverride)
        {
            if (terraforming || WorldLaunch.IsVisit || SaveSync.SavesSuspended ||
                WorldSaveSystem.Instance?.SavesBlocked == true || world == null ||
                card == null || Mathf.Abs(directionOverride) != 1 || !world.MapTiles.TryGetValue(hex, out var oldTile) ||
                !CanTerraformTile(card, hex, oldTile, directionOverride, out _) || CurrencyWallet.Instance == null) return false;
            var info = oldTile.GetComponent<HexTileInfo>();
            if (!info.hasOriginalTileState)
                info.CaptureOriginalState(info.sourcePrefab, info.terrainTypeIndex, info.ElevationLevel, info.hasLushEnvironment);
            int level = info.ElevationLevel + directionOverride;
            var islands = IslandRuntimeManager.Instance;
            var island = islands?.Catalog.Find(islands.IslandAt(hex));
            if (island == null) return false;
            var palette = island.terrainZones?.Length > 0
                ? island.TerrainAt(hex)
                // Đảo không có mưa (Frostveil, Solumbra) tạo ô sẵn trạng thái lush nhưng chỉ có một bộ ô (dryTiles).
                : info.hasLushEnvironment && island.lushTiles != null && island.lushTiles.Length > 0
                    ? island.lushTiles : island.dryTiles;
            var prefab = palette != null && palette.Length > level ? palette[level] : null;
            if (prefab == null) return false;
            terraforming = true;
            try
            {
                if (!CurrencyWallet.Instance.TrySpend(card.placementFee, CoinReason.PlacementFee)) return false;
                HabitatRuntimeManager.PrepareForWorldChange();
                world.MapTiles.Remove(hex);
                var tile = world.CreateTile(hex, prefab, level, info.hasLushEnvironment, oldTile.transform.rotation);
                if (tile == null)
                {
                    world.MapTiles[hex] = oldTile;
                    CurrencyWallet.Instance.Add(card.placementFee, CoinReason.PlacementFee);
                    return false;
                }
                HexTileInfo newInfo = tile.GetComponent<HexTileInfo>();
                newInfo.CaptureOriginalState(info.originalSourcePrefab, info.originalTerrainTypeIndex,
                    info.originalElevationLevel, info.originalHasLushEnvironment);
                var previous = oldTile.GetComponent<TileDisasterState>();
                if (previous != null)
                {
                    var state = TileDisasterState.Ensure(tile);
                    state.coordinates = hex;
                    state.aridity = previous.aridity;
                    state.hasReceivedWater = previous.hasReceivedWater;
                    state.affinity = previous.affinity;
                    state.isChilled = previous.isChilled;
                    state.chillSourceCount = previous.chillSourceCount;
                    state.chillIntensity = previous.chillIntensity;
                    state.chillExposureSeconds = previous.chillExposureSeconds;
                    state.warmthShieldRemainingSeconds = previous.warmthShieldRemainingSeconds;
                    state.RefreshVisual();
                }
                foreach (var record in oldTile.GetComponentsInChildren<PlacedCard>(true))
                    record.transform.SetParent(tile.transform, false);
                oldTile.SetActive(false);
                Object.Destroy(oldTile);
                HabitatRuntimeManager.NotifyWorldChanged();
                WorldSaveSystem.MarkDirty();
                return true;
            }
            finally { terraforming = false; }
        }
    }
}
