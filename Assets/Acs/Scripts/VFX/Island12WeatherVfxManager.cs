using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs.Islands;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    [DisallowMultipleComponent]
    public sealed class Island12WeatherVfxManager : MonoBehaviour
    {
        private DisasterRuntimeManager source;
        private Island12WeatherVfxVisuals fx;
        private readonly Dictionary<string, Island12Effect> active = new();
        private readonly List<Island12Effect> ending = new();
        private readonly List<GameObject> tiles = new();
        private readonly Dictionary<TileDisasterState, GameObject> caps = new();
        private readonly List<TileDisasterState> restored = new();
        private GameObject capAsset;

        internal static void AttachWhenReady(DisasterRuntimeManager manager)
        {
            // Khi thăm đảo cũng gắn: mây mưa, sương, bão và model StormWreck của chủ đảo vẫn hiện (chỉ để xem).
            if (!Application.isPlaying || !manager || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (!manager.TryGetComponent<Island12WeatherVfxManager>(out _))
                manager.gameObject.AddComponent<Island12WeatherVfxManager>();
        }

        private void OnEnable()
        {
            if (!TryGetComponent(out source)) return;
            fx = new Island12WeatherVfxVisuals();
            DisasterRuntimeManager.ExternalIsland12VfxActive = true;
            source.DisasterStarted += Sync;
            source.DisasterChanged += Sync;
            source.DisasterEnded += End;
            foreach (var instance in source.ActiveDisasters) Sync(instance);
            RestoreCaps();
        }

        private void Start() => RestoreCaps();

        private void RestoreCaps()
        {
            var islands = IslandRuntimeManager.Instance;
            if (!islands || fx == null) return;
            // Saved destruction uses the shared burned bit. Forest fire cannot occur on Wet.
            foreach (var state in TileDisasterState.All)
                if (state && state.isBurned && state.health <= .01f && islands.IslandAt(state.coordinates) == "wet")
                    Wreck(state);
        }

        private void Wreck(TileDisasterState state)
        {
            if (caps.ContainsKey(state)) return;
            if (!capAsset) capAsset = Resources.Load<GameObject>("VFX/Meshes/Island12/IS12_VFX_StormWreck_Cap");
            var cap = Instantiate(capAsset, transform);
            cap.name = "StormWreck";
            cap.transform.position = Island12WeatherVfxVisuals.Top(state.gameObject);
            float bottom = float.MaxValue;
            var block = fx.Props;
            block.Clear();
            block.SetFloat("_BaseY",cap.transform.position.y);
            foreach (var r in cap.GetComponentsInChildren<Renderer>())
            {
                bottom = Mathf.Min(bottom,r.bounds.min.y);
                r.sharedMaterial = fx.Surface("StormWreck");
                r.SetPropertyBlock(block);
            }
            if (bottom != float.MaxValue) cap.transform.position += Vector3.up * (cap.transform.position.y - bottom + .012f);
            caps.Add(state,cap);
        }

        private void Sync(DisasterInstance instance)
        {
            if (instance == null || (!DisasterRuntimeManager.IsSunbreakCurableKind(instance.kind) &&
                instance.kind != DisasterKind.Drought)) return;
            source.FillInstanceTiles(instance,tiles);
            for (int i = tiles.Count - 1; i >= 0; i--)
            {
                if (!tiles[i].TryGetComponent<TileDisasterState>(out var state) || !state.isBurned) continue;
                if (instance.kind == DisasterKind.MonsoonTempest && state.health <= .01f) Wreck(state);
                tiles.RemoveAt(i);
            }
            if (tiles.Count == 0) { End(instance); return; }
            if (active.TryGetValue(instance.instanceId,out var current))
            {
                if (current.Matches(tiles))
                {
                    tiles.Clear();
                    return;
                }
                current.Dispose();
            }
            active[instance.instanceId] = instance.kind switch
            {
                DisasterKind.RainSquall => new Island12RainVfx(transform,fx,tiles,Shower.RainSquall),
                DisasterKind.MonsoonTempest => new Island12RainVfx(transform,fx,tiles,Shower.MonsoonTempest),
                _ => new Island12WindVfx(transform,fx,tiles,instance.kind)
            };
            tiles.Clear();
        }

        private void End(DisasterInstance instance)
        {
            if (instance == null || !active.Remove(instance.instanceId,out var effect)) return;
            effect.Dissolve();
            ending.Add(effect);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            foreach (var effect in active.Values) effect.Step(dt);
            for (int i = ending.Count-1; i >= 0; i--)
                if (!ending[i].Step(dt))
                {
                    ending[i].Dispose();
                    ending.RemoveAt(i);
                }
            foreach (var pair in caps)
                if (!pair.Key || !pair.Key.isBurned)
                {
                    Destroy(pair.Value);
                    restored.Add(pair.Key);
                }
            foreach (var state in restored) caps.Remove(state);
            restored.Clear();
        }

        internal void Clear()
        {
            foreach (var effect in active.Values) effect.Dispose();
            foreach (var effect in ending) effect.Dispose();
            foreach (var pair in caps) Destroy(pair.Value);
            active.Clear();
            ending.Clear();
            caps.Clear();
            tiles.Clear();
        }

        private void OnDisable()
        {
            if (source)
            {
                source.DisasterStarted -= Sync;
                source.DisasterChanged -= Sync;
                source.DisasterEnded -= End;
            }
            Clear();
            fx?.Dispose();
            DisasterRuntimeManager.ExternalIsland12VfxActive = false;
        }
    }
}

