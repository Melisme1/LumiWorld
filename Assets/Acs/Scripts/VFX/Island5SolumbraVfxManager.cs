using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using LumiWorld.Acs.TimeSystem;

namespace LumiWorld.Acs
{
    [DisallowMultipleComponent]
    public sealed class Island5SolumbraVfxManager : MonoBehaviour
    {
        DisasterRuntimeManager source;
        Island5SolumbraVfxVisuals fx;
        readonly Dictionary<string,SolumbraEffect> active=new();
        readonly List<SolumbraEffect> transient=new();
        readonly List<GameObject> tiles=new();
        readonly Dictionary<TileDisasterState,SolumbraRuinsCap> ruins=new();
        readonly List<TileDisasterState> removed=new();

        internal static void AttachWhenReady(DisasterRuntimeManager manager)
        {
            if (!Application.isPlaying || !manager || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            if (!manager.TryGetComponent<Island5SolumbraVfxManager>(out _))
                manager.gameObject.AddComponent<Island5SolumbraVfxManager>();
        }

        void OnEnable()
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null || !TryGetComponent(out source)) return;
            fx=Island5SolumbraVfxVisuals.Acquire();
            source.SolumbraTileRuined+=Ruin;
            source.SolumbraTileRestored+=Restore;
            if (!WorldLaunch.IsVisit)
            {
                source.SolumbraShiftCast+=Shift;
                source.DisasterStarted+=Sync;
                source.DisasterChanged+=Sync;
                source.DisasterEnded+=End;
                foreach (var i in source.ActiveDisasters) Sync(i);
            }
            RestoreRuins();
        }

        // The disaster manager hydrates saved tile flags after attaching components.
        void Start() => RestoreRuins();

        void RestoreRuins()
        {
            if (fx==null) return;
            foreach(var state in TileDisasterState.All)
                if(state && state.isSolumbraRuins) Ruin(state.coordinates,state.gameObject);
        }

        void Ruin(HexCoordinates hex,GameObject tile)
        {
            if(tile && tile.TryGetComponent<TileDisasterState>(out var state) && !ruins.ContainsKey(state))
                ruins.Add(state,new SolumbraRuinsCap(transform,fx,tile));
        }

        void Restore(HexCoordinates hex,GameObject tile)
        {
            if(tile && tile.TryGetComponent<TileDisasterState>(out var state) && ruins.Remove(state,out var cap))
                cap.Dispose();
        }

        void Shift(HexCoordinates hex,GameObject tile,DayNightPhase phase,int count,bool overflip,DisasterKind kind)
        {
            if (tile) transient.Add(new SolumbraShiftVfx(transform,fx,tile,phase,count,overflip,kind));
        }

        void Sync(DisasterInstance instance)
        {
            if (instance==null || !DisasterRuntimeManager.IsSolumbraDisasterKind(instance.kind)) return;
            source.FillInstanceTiles(instance,tiles);
            for (int i=tiles.Count-1;i>=0;i--)
                if (tiles[i].TryGetComponent<TileDisasterState>(out var state) && state.isSolumbraRuins)
                    tiles.RemoveAt(i);
            if(tiles.Count==0) { End(instance); return; }
            if(active.TryGetValue(instance.instanceId,out var old))
            {
                if(old.Matches(tiles)) { tiles.Clear(); return; }
                old.Dispose();
            }
            active[instance.instanceId] = DisasterCatalog.IsSolumbraEclipse(instance.kind)
                ? new SolumbraEclipseVfx(transform,fx,tiles,instance.kind)
                : new SolumbraCalamityVfx(transform,fx,tiles,instance.kind);
            tiles.Clear();
        }

        void End(DisasterInstance instance)
        {
            if(instance==null || !active.Remove(instance.instanceId,out var effect)) return;
            effect.Dissolve();
            transient.Add(effect);
        }

        void LateUpdate()
        {
            float dt=Time.deltaTime;
            var camera=Camera.main;
            Quaternion view=camera ? camera.transform.rotation : Quaternion.identity;
            foreach(var effect in active.Values) effect.Tick(dt,view);
            for(int i=transient.Count-1;i>=0;i--)
            {
                var effect=transient[i];
                effect.Tick(dt,view);
                if (!effect.Done) continue;
                effect.Dispose();
                transient.RemoveAt(i);
            }
            foreach(var pair in ruins)
                if(pair.Key && pair.Key.isSolumbraRuins) pair.Value.Tick(dt,view);
                else
                {
                    pair.Value.Dispose();
                    removed.Add(pair.Key);
                }
            foreach(var state in removed) ruins.Remove(state);
            removed.Clear();
        }

        void OnDisable()
        {
            if(source)
            {
                source.SolumbraTileRuined-=Ruin;
                source.SolumbraTileRestored-=Restore;
                source.SolumbraShiftCast-=Shift;
                source.DisasterStarted-=Sync;
                source.DisasterChanged-=Sync;
                source.DisasterEnded-=End;
            }
            foreach(var effect in active.Values) effect.Dispose();
            foreach(var effect in transient) effect.Dispose();
            foreach(var cap in ruins.Values) cap.Dispose();
            active.Clear();
            transient.Clear();
            ruins.Clear();
            tiles.Clear();
            fx?.Dispose();
            fx=null;
        }
    }
}
