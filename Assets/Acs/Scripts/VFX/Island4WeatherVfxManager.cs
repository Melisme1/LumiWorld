using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    /// <summary>World-space weather and persistent ice caps. Gameplay owns tile state and lifetimes.</summary>
    public sealed class Island4WeatherVfxManager : MonoBehaviour
    {
        private static Island4WeatherVfxManager active;
        private DisasterRuntimeManager source;
        private Island4WeatherVfxVisuals visuals;
        private readonly Dictionary<string, FrostWeatherCluster> storms = new();
        private readonly Dictionary<HexCoordinates, Transform> caps = new();
        private readonly List<GameObject> tiles = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active = null;

        public static void AttachWhenReady(DisasterRuntimeManager manager)
        {
            if (!Application.isPlaying || manager == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;
            if (active != null)
            {
                if (active.source == manager) return;
                active.Unbind();
                Destroy(active.gameObject);
            }
            active = new GameObject(nameof(Island4WeatherVfxManager)).AddComponent<Island4WeatherVfxManager>();
            active.Bind(manager);
        }

        private void Bind(DisasterRuntimeManager manager)
        {
            source = manager;
            visuals = new Island4WeatherVfxVisuals();
            source.DisasterStarted += Sync;
            source.DisasterChanged += Sync;
            source.DisasterEnded += Ended;
            source.FrostTileRuined += Ruined;
            source.FrostTileRestored += Restored;
            foreach (var instance in source.ActiveDisasters) Sync(instance);
            RestoreCaps();
        }

        // The host may import save records after AttachWhenReady, without a ruin event.
        private void Start()
        {
            if (source != null) RestoreCaps();
        }

        private void RestoreCaps()
        {
            source.FillFrozenRuinsTiles(tiles);
            foreach (var tile in tiles)
                if (tile.TryGetComponent<TileDisasterState>(out var state)) Ruined(state.coordinates, tile);
            tiles.Clear();
        }

        private void Ruined(HexCoordinates hex, GameObject tile)
        {
            if (tile == null) return;
            if (!caps.TryGetValue(hex, out var cap) || cap == null)
            {
                cap = visuals.Model(transform, "FrozenRuins", visuals.Cap, visuals.Ruin).transform;
                caps[hex] = cap;
            }
            var mesh = visuals.Cap.bounds;
            cap.position = Island4WeatherVfxVisuals.Top(tile) + Vector3.up * (.012f - mesh.min.y);
        }

        private void Restored(HexCoordinates hex, GameObject tile)
        {
            if (caps.Remove(hex, out var cap) && cap != null) Destroy(cap.gameObject);
        }

        private void Sync(DisasterInstance instance)
        {
            if (instance == null || !DisasterRuntimeManager.IsFrostDisasterKind(instance.kind)) return;
            source.FillInstanceTiles(instance, tiles);
            tiles.RemoveAll(tile => tile == null ||
                (tile.TryGetComponent<TileDisasterState>(out var state) && state.isFrozenRuins));
            if (tiles.Count == 0)
            {
                Ended(instance);
                return;
            }

            if (!storms.TryGetValue(instance.instanceId, out var cluster))
            {
                cluster = instance.kind switch
                {
                    DisasterKind.FrostGale => new FrostGaleClusterVfx(transform, visuals),
                    DisasterKind.Blizzard => new BlizzardClusterVfx(transform, visuals),
                    _ => new HailstormClusterVfx(transform, visuals)
                };
                storms.Add(instance.instanceId, cluster);
            }
            cluster.SyncTiles(tiles, instance.origin);
            tiles.Clear();
        }

        private void Ended(DisasterInstance instance)
        {
            if (instance != null && storms.Remove(instance.instanceId, out var cluster))
                cluster.Dispose();
        }

        private void Update()
        {
            if (source == null)
            {
                Destroy(gameObject);
                return;
            }
            foreach (var storm in storms.Values) storm.Tick(Time.deltaTime);
        }

        public static void ClearAllActive()
        {
            if (active != null) active.Clear();
        }

        private void Clear()
        {
            foreach (var storm in storms.Values) storm.Dispose();
            storms.Clear();
            foreach (var cap in caps.Values)
                if (cap != null) Destroy(cap.gameObject);
            caps.Clear();
            tiles.Clear();
        }

        private void Unbind()
        {
            if (source != null)
            {
                source.DisasterStarted -= Sync;
                source.DisasterChanged -= Sync;
                source.DisasterEnded -= Ended;
                source.FrostTileRuined -= Ruined;
                source.FrostTileRestored -= Restored;
                source = null;
            }
            Clear();
        }

        private void OnDestroy()
        {
            Unbind();
            visuals?.Dispose();
            if (active == this) active = null;
        }
    }
}
