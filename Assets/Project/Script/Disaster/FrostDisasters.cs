using System;
using System.Collections.Generic;
using LumiWorld.Acs.Islands;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Island 4 (Frostveil) Cold Weather Disasters:
    /// - Tier 1 (Light): FrostGale (25% HP floor, never destroys tiles, accelerates chill exposure)
    /// - Tier 2 (Medium): Blizzard (encircles biome cluster, drains HP & strongly accelerates chill)
    /// - Tier 3 (Heavy): Hailstorm (3D crystal barrage, destroys tiles at 0% HP into Frozen Ruins -> Divine Revival)
    /// All 3 are countered cleanly by ThermalWarmth (no overdose penalty) and plug into
    /// ThermalExposureCore + IslandAtmosphericEdgeOverlayUI (Modes 3, 4, 5).
    /// </summary>
    public sealed partial class DisasterRuntimeManager
    {
        private readonly Dictionary<HexCoordinates, int> frostDisasterColdWeights = new Dictionary<HexCoordinates, int>(32);

        /// <summary>Fired when Hailstorm or Blizzard drops a Frostveil tile to 0% HP (Frozen Ruins).</summary>
        public event Action<HexCoordinates, GameObject> FrostTileRuined;

        /// <summary>Fired when Divine Revival (or QA clear) restores a Frozen Ruins tile.</summary>
        public event Action<HexCoordinates, GameObject> FrostTileRestored;

        /// <summary>Fired when Thermal Warmth dispels an active FrostGale, Blizzard, or Hailstorm.</summary>
        public event Action<DisasterInstance, HexCoordinates, GameObject> FrostDisasterCuredByWarmth;

        public static bool IsFrostDisasterKind(DisasterKind kind) => DisasterCatalog.IsFrostDisaster(kind);

        public static bool HasActiveFrostDisaster(TileDisasterState state) =>
            state != null &&
            (state.Has(DisasterKind.FrostGale) ||
             state.Has(DisasterKind.Blizzard) ||
             state.Has(DisasterKind.Hailstorm));

        public void FillFrozenRuinsTiles(List<GameObject> destination)
        {
            if (destination == null) return;
            destination.Clear();
            if (worldGenerator == null || worldGenerator.MapTiles == null) return;

            for (int i = 0; i < TileDisasterState.All.Count; i++)
            {
                var st = TileDisasterState.All[i];
                if (st != null && st.isFrozenRuins && st.gameObject != null)
                    destination.Add(st.gameObject);
            }
        }

        private bool CanCoverFrostTile(DisasterKind kind, HexCoordinates hex, GameObject tile)
        {
            if (tile == null || !OnFrostveil(hex) || HasBuilding(tile)) return false;

            if (tile.TryGetComponent<TileDisasterState>(out var state) &&
                (state.Has(kind) || state.hasObstacle || state.isBurned || state.isFrozenRuins))
            {
                return false;
            }

            if (HybridAuraResolver.TryGetActive(out var aura) &&
                aura.TryBlockDisasterAtHex(kind, hex, out _))
            {
                return false;
            }

            return true;
        }

        private bool TryPickFrostveilSpawnTile(DisasterKind kind, out HexCoordinates origin)
        {
            origin = default;
            if (!IsFrostveilUnlocked() || worldGenerator == null || worldGenerator.MapTiles == null)
                return false;

            var biomeCandidates = new List<HexCoordinates>();
            var bareCandidates = new List<HexCoordinates>();

            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null) continue;
                if (!CanCoverFrostTile(kind, pair.Key, pair.Value)) continue;

                if (IsBiomeTile(pair.Key, pair.Value)) biomeCandidates.Add(pair.Key);
                else bareCandidates.Add(pair.Key);
            }

            if (biomeCandidates.Count > 0)
            {
                origin = biomeCandidates[rng.Next(biomeCandidates.Count)];
                return true;
            }
            if (bareCandidates.Count > 0)
            {
                origin = bareCandidates[rng.Next(bareCandidates.Count)];
                return true;
            }
            return false;
        }

        private void CoverFrostCluster(DisasterInstance instance)
        {
            if (worldGenerator == null || instance == null) return;
            int maxTiles = balance != null ? balance.ResolveMaxTiles(instance.kind) : 10;
            int covered = 1;

            // Prefer wrapping the entire formed/placed Frostveil biome cluster cleanly.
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
                        if (!CanCoverFrostTile(instance.kind, member.hex, tile)) continue;
                        ApplyToTile(instance, tile);
                        covered++;
                    }
                    return;
                }
            }

            // Fallback (testing on bare Frostveil land): wrap immediate hex ring.
            int fallbackLimit = Mathf.Min(maxTiles, 7);
            for (int dir = 0; dir < 6 && covered < fallbackLimit; dir++)
            {
                HexCoordinates neighbor = instance.origin.GetNeighbor(dir);
                if (!worldGenerator.MapTiles.TryGetValue(neighbor, out GameObject tile)) continue;
                if (!CanCoverFrostTile(instance.kind, neighbor, tile)) continue;
                ApplyToTile(instance, tile);
                covered++;
            }
        }

        private void CoverWithHailstorm(DisasterInstance hailstorm)
        {
            if (worldGenerator == null || hailstorm == null) return;
            int maxTiles = balance != null ? balance.ResolveMaxTiles(DisasterKind.Hailstorm) : 5;
            if (maxTiles <= 1) return;

            int covered = 1;
            var picked = new List<HexCoordinates> { hailstorm.origin };
            var habitatPool = new List<KeyValuePair<HexCoordinates, GameObject>>();
            var nearbyPool = new List<KeyValuePair<HexCoordinates, GameObject>>();

            // First target members of the same biome cluster (compact dramatic hail barrage), then nearby Frostveil hexes.
            if (HabitatRuntimeManager.TryGetActive(out var hm))
            {
                HabitatState habitat = hm.FindHabitatByHex(hailstorm.origin);
                if (habitat != null && habitat.members != null)
                {
                    for (int i = 0; i < habitat.members.Count; i++)
                    {
                        var member = habitat.members[i];
                        if (member == null || member.hex.Equals(hailstorm.origin)) continue;
                        if (!worldGenerator.MapTiles.TryGetValue(member.hex, out GameObject tile)) continue;
                        if (!CanCoverFrostTile(DisasterKind.Hailstorm, member.hex, tile)) continue;
                        habitatPool.Add(new KeyValuePair<HexCoordinates, GameObject>(member.hex, tile));
                    }
                }
            }

            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Key.Equals(hailstorm.origin) || pair.Value == null) continue;
                if (pair.Key.DistanceTo(hailstorm.origin) > 2) continue;
                if (!CanCoverFrostTile(DisasterKind.Hailstorm, pair.Key, pair.Value)) continue;

                bool alreadyInHabitat = false;
                for (int i = 0; i < habitatPool.Count; i++)
                {
                    if (habitatPool[i].Key.Equals(pair.Key)) { alreadyInHabitat = true; break; }
                }
                if (!alreadyInHabitat) nearbyPool.Add(pair);
            }

            PickFrostHailTargets(hailstorm, habitatPool, picked, ref covered, maxTiles);
            PickFrostHailTargets(hailstorm, nearbyPool, picked, ref covered, maxTiles);
        }

        private void PickFrostHailTargets(
            DisasterInstance hailstorm,
            List<KeyValuePair<HexCoordinates, GameObject>> pool,
            List<HexCoordinates> picked,
            ref int covered,
            int maxTiles)
        {
            if (pool == null || pool.Count == 0 || covered >= maxTiles) return;

            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var tmp = pool[i];
                pool[i] = pool[j];
                pool[j] = tmp;
            }

            for (int i = 0; i < pool.Count && covered < maxTiles; i++)
            {
                var item = pool[i];
                if (picked.Contains(item.Key)) continue;
                ApplyToTile(hailstorm, item.Value);
                picked.Add(item.Key);
                covered++;
            }
        }

        /// <summary>
        /// Destroys a Frostveil tile at 0% HP under Hailstorm/Blizzard into Frozen Ruins:
        /// returns creatures safely to the player's deck, hides biome props cleanly for Divine Revival,
        /// and sets isFrozenRuins = true (distinct from charcoal burned ash).
        /// </summary>
        private void DestroyTileByFrost(DisasterInstance instance, GameObject tileObj)
        {
            if (instance == null || tileObj == null) return;
            WorldSaveSystem.MarkDirty();
            instance.destroyedCount++;

            var shrinkScope = new HashSet<HexCoordinates>();
            bool hasHex = TryResolveTileHex(tileObj, out HexCoordinates hex);
            if (hasHex && HabitatRuntimeManager.TryGetActive(out var habitatsBefore))
            {
                HabitatState before = habitatsBefore.FindHabitatByHex(hex);
                if (before != null && before.members != null)
                {
                    for (int i = 0; i < before.members.Count; i++)
                        shrinkScope.Add(before.members[i].hex);
                }
            }

            ReturnCreaturesOnTile(tileObj);

            var state = TileDisasterState.Ensure(tileObj);
            if (state != null)
            {
                if (hasHex) state.coordinates = hex;
                state.isFrozenRuins = true;
                state.health = 0f;
                state.RefreshVisual();
            }

            SuppressHabitatOnTile(tileObj);
            if (hasHex) FrostTileRuined?.Invoke(hex, tileObj);

            HabitatRuntimeManager.NotifyWorldChanged();
            if (HabitatRuntimeManager.TryGetActive(out var habitatsAfter)) habitatsAfter.RefreshNow();

            int excessReturned = CreatureRecall.ReturnExcessCreatures(shrinkScope);
            if (excessReturned > 0)
            {
                string cause = DisasterCatalog.DisplayName(instance.kind);
                HexPlacementPreviewHUD.ShowFeedbackToast(excessReturned == 1
                    ? $"{cause} froze a tile into ruins, returning 1 creature safely to your deck."
                    : $"{cause} froze a tile into ruins, returning {excessReturned} creatures safely to your deck.");
            }
            DisasterChanged?.Invoke(instance);
        }

        /// <summary>
        /// Aggregates active FrostGale / Blizzard / Hailstorm tiles into per-hex cold exposure weights
        /// so cold disasters accelerate ThermalExposureCore seamlessly (feeds Phase 5C Illness Core).
        /// </summary>
        private Dictionary<HexCoordinates, int> CollectFrostDisasterColdWeights()
        {
            frostDisasterColdWeights.Clear();
            if (balance == null) return frostDisasterColdWeights;

            int galeWeight = Mathf.Clamp(balance.frostGaleColdSources, 1, 3);
            int blizzardWeight = Mathf.Clamp(balance.blizzardColdSources, 1, 3);
            int hailWeight = Mathf.Clamp(balance.hailstormColdSources, 1, 3);

            for (int i = 0; i < TileDisasterState.All.Count; i++)
            {
                var st = TileDisasterState.All[i];
                if (st == null || !st.HasAnyDisaster) continue;

                int weight = 0;
                if (st.Has(DisasterKind.FrostGale)) weight = Math.Max(weight, galeWeight);
                if (st.Has(DisasterKind.Blizzard)) weight = Math.Max(weight, blizzardWeight);
                if (st.Has(DisasterKind.Hailstorm)) weight = Math.Max(weight, hailWeight);

                if (weight <= 0) continue;
                frostDisasterColdWeights.TryGetValue(st.coordinates, out int existing);
                frostDisasterColdWeights[st.coordinates] = existing + weight;
            }

            return frostDisasterColdWeights;
        }

        /// <summary>
        /// Dispels all active Frostveil cold disasters touching the warmed tile, returning
        /// the primary cured disaster name and adding every rescued tile to warmed hex/tile buffers.
        /// </summary>
        private bool TryCureFrostDisastersOnTile(
            HexCoordinates originHex,
            GameObject originTile,
            List<HexCoordinates> extraWarmedHexes,
            List<GameObject> extraWarmedTiles,
            out string curedDisasterName)
        {
            curedDisasterName = null;
            if (originTile == null) return false;
            var state = originTile.GetComponent<TileDisasterState>();
            if (!HasActiveFrostDisaster(state)) return false;

            var toCure = new List<DisasterInstance>();
            foreach (var pair in state.ActiveDisasters)
            {
                if (!IsFrostDisasterKind(pair.Key)) continue;
                if (disasters.TryGetValue(pair.Value, out DisasterInstance inst) && inst != null && !toCure.Contains(inst))
                    toCure.Add(inst);
            }

            if (toCure.Count == 0) return false;

            var affectedBuffer = new List<GameObject>(12);
            for (int i = 0; i < toCure.Count; i++)
            {
                DisasterInstance inst = toCure[i];
                if (string.IsNullOrEmpty(curedDisasterName))
                    curedDisasterName = DisasterCatalog.DisplayName(inst.kind);

                FillInstanceTiles(inst, affectedBuffer);
                for (int t = 0; t < affectedBuffer.Count; t++)
                {
                    GameObject tileObj = affectedBuffer[t];
                    if (tileObj == null) continue;
                    if (TryResolveTileHex(tileObj, out HexCoordinates h) && !extraWarmedHexes.Contains(h))
                    {
                        extraWarmedHexes.Add(h);
                        extraWarmedTiles.Add(tileObj);
                    }
                    var tileState = tileObj.GetComponent<TileDisasterState>();
                    if (tileState != null && !tileState.isFrozenRuins && !tileState.isBurned)
                    {
                        tileState.health = Mathf.Max(tileState.health, 60f);
                    }
                }

                EndDisaster(inst);
                FrostDisasterCuredByWarmth?.Invoke(inst, originHex, originTile);
            }

            return true;
        }
    }
}
