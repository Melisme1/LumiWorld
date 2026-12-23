using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    [DisallowMultipleComponent]
    public sealed class RainCardVfxManager : MonoBehaviour
    {
        private DisasterRuntimeManager source;
        private Island12WeatherVfxVisuals fx;
        private readonly List<Island12Effect> casts = new();
        private readonly HashSet<HexCoordinates> heavyCures = new();
        private int impactFrame = -1;

        internal static void AttachWhenReady(DisasterRuntimeManager manager)
        {
            if (!Application.isPlaying || WorldLaunch.IsVisit || !manager || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (!manager.TryGetComponent<RainCardVfxManager>(out _))
                manager.gameObject.AddComponent<RainCardVfxManager>();
        }

        private void OnEnable()
        {
            if (!TryGetComponent(out source)) return;
            fx = new Island12WeatherVfxVisuals();
            source.RainAppliedOnTile += Impact;
            source.RainCardCast += Rain;
            source.RainbowSunbreakApplied += Sunbreak;
            DisasterRuntimeManager.ExternalRainCardVfxActive = true;
        }

        // Pouring Rain can both extinguish and transform. ApplyRain publishes each
        // accepted cure before the single card notification, within the same frame.
        private void Impact(HexCoordinates hex, DisasterRainStrength strength)
        {
            if (strength != DisasterRainStrength.Heavy) return;
            if (impactFrame != Time.frameCount) heavyCures.Clear();
            impactFrame = Time.frameCount;
            heavyCures.Add(hex);
        }

        private void Rain(DisasterRainStrength strength, IReadOnlyList<GameObject> tiles, bool cured)
        {
            var valid = new List<GameObject>(tiles.Count);
            var steam = new List<bool>();
            var lush = new List<bool>();
            bool heavy = strength == DisasterRainStrength.Heavy;
            foreach (var tile in tiles)
            {
                if (!tile || valid.Contains(tile)) continue;
                valid.Add(tile);
                bool treated = cured && (!heavy || impactFrame != Time.frameCount || heavyCures.Count == 0 ||
                    (tile.TryGetComponent<TileDisasterState>(out var state) && heavyCures.Contains(state.coordinates)));
                steam.Add(treated);
                lush.Add(!treated && tile.TryGetComponent<HexTileInfo>(out var info) && info.hasLushEnvironment);
            }
            heavyCures.Clear();
            if (valid.Count != 0)
                casts.Add(new Island12RainVfx(transform, fx, valid, heavy ? Shower.PouringRain : Shower.Rain, steam, lush));
        }

        private void Sunbreak(HexCoordinates hex, GameObject tile, DisasterKind cleared, IReadOnlyList<GameObject> tiles)
        {
            var valid = new List<GameObject>();
            foreach (var t in tiles) if (t && !valid.Contains(t)) valid.Add(t);
            if (valid.Count == 0 && tile) valid.Add(tile);
            if (valid.Count > 0) casts.Add(new RainbowSunbreakVfx(transform, fx, valid));
        }

        private void LateUpdate()
        {
            for (int i = casts.Count-1; i >= 0; i--)
                if (!casts[i].Step(Time.deltaTime))
                {
                    casts[i].Dispose();
                    casts.RemoveAt(i);
                }
        }

        internal void Clear()
        {
            foreach (var cast in casts) cast.Dispose();
            casts.Clear();
            heavyCures.Clear();
        }

        private void OnDisable()
        {
            if (source)
            {
                source.RainAppliedOnTile -= Impact;
                source.RainCardCast -= Rain;
                source.RainbowSunbreakApplied -= Sunbreak;
            }
            Clear();
            fx?.Dispose();
            DisasterRuntimeManager.ExternalRainCardVfxActive = false;
        }
    }
}

