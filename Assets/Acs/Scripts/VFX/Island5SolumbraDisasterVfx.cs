using System.Collections.Generic;
using UnityEngine;
using static LumiWorld.Acs.Island5SolumbraVfxVisuals;

namespace LumiWorld.Acs
{
    internal abstract class SolumbraEffect
    {
        protected readonly Transform Root;
        protected readonly Island5SolumbraVfxVisuals Fx;
        protected readonly Vector3 Center;
        protected readonly float Radius;
        protected float Age, Opacity;
        protected bool Ending;
        internal bool Done { get; private protected set; }
        float fade;
        readonly HashSet<GameObject> footprint;
        ParticleSystem[] fading;

        protected SolumbraEffect(Transform parent,Island5SolumbraVfxVisuals fx,string name,Vector3 center)
        {
            Root=new GameObject(name).transform;
            Root.SetParent(parent,false);
            Root.position=center;
            Center=center;
            Fx=fx;
        }

        protected SolumbraEffect(Transform parent,Island5SolumbraVfxVisuals fx,List<GameObject> tiles,DisasterKind kind)
            : this(parent,fx,kind.ToString(),Mean(tiles))
        {
            footprint=new HashSet<GameObject>(tiles);
            Radius=Reach(tiles,Center);
        }

        protected static Vector3 Mean(List<GameObject> tiles)
        {
            Vector3 sum=Vector3.zero;
            foreach(var tile in tiles) sum+=Top(tile);
            return sum/tiles.Count;
        }

        protected static float Reach(List<GameObject> tiles,Vector3 center)
        {
            float r=0;
            foreach(var tile in tiles)
            {
                Vector3 d=tile.transform.position-center;
                d.y=0;
                r=Mathf.Max(r,d.magnitude);
            }
            return r+HexMetrics.OuterRadius;
        }

        internal bool Matches(List<GameObject> tiles) => footprint.SetEquals(tiles);

        internal void Dissolve()
        {
            Ending=true;
            fading=Root.GetComponentsInChildren<ParticleSystem>();
        }

        internal void Tick(float dt,Quaternion view)
        {
            Age+=dt;
            if(Ending)
            {
                fade=Mathf.Min(1,fade+dt/.55f);
                foreach(var ps in fading) Fx.Fade(ps,Mathf.SmoothStep(1,0,fade));
                Done=fade>=1;
            }
            Opacity=Mathf.SmoothStep(0,1,(Age-fade*.55f)/.38f)*Mathf.SmoothStep(1,0,fade);
            Animate(view);
        }

        protected abstract void Animate(Quaternion view);
        internal virtual void Dispose()
        {
            if(!Root) return;
            Root.gameObject.SetActive(false);
            Object.Destroy(Root.gameObject);
        }
    }

    internal sealed class SolumbraEclipseVfx : SolumbraEffect
    {
        readonly MeshRenderer body, halo;
        readonly ParticleSystem dust;
        readonly List<(Vector3 center,float radius,MeshRenderer shade)> groups=new();
        readonly bool night;
        float next;
        int cursor;

        internal SolumbraEclipseVfx(Transform parent,Island5SolumbraVfxVisuals fx,List<GameObject> tiles,DisasterKind kind)
            : base(parent,fx,tiles,kind)
        {
            night=kind==DisasterKind.LunarEclipse;
            body=fx.Element(Root,"Eclipse disc",Sky,night ? 1 : 0);
            halo=fx.Element(Root,"Corona",Glow,-1,1);
            // A single particle budget is shared across all covered groups.
            dust=fx.Particles(Root,"Eclipse dust",Sky,3,54);
            var pending=new Dictionary<HexCoordinates,(GameObject tile,int id)>();
            foreach(var tile in tiles)
            {
                int id=0;
                foreach(var card in tile.GetComponentsInChildren<PlacedCard>(true))
                    if(card.CardType==CardType.Terrain && card.clusterId>0) { id=card.clusterId; break; }
                pending[tile.GetComponent<TileDisasterState>().coordinates]=(tile,id);
            }
            var cluster=new List<GameObject>();
            var queue=new Queue<HexCoordinates>();
            foreach(var tile in tiles)
            {
                var seed=tile.GetComponent<TileDisasterState>().coordinates;
                if(!pending.Remove(seed,out var first)) continue;
                cluster.Clear();
                cluster.Add(tile);
                queue.Enqueue(seed);
                while(queue.Count!=0)
                {
                    var hex=queue.Dequeue();
                    for(int i=0;i<6;i++)
                    {
                        var h=hex.GetNeighbor(i);
                        if(!pending.TryGetValue(h,out var other) || first.id!=other.id) continue;
                        pending.Remove(h);
                        queue.Enqueue(h);
                        cluster.Add(other.tile);
                    }
                }
                var c=Mean(cluster);
                groups.Add((c,Reach(cluster,c),fx.Element(Root,"Cluster shroud",mode:3,flat:true)));
            }
        }

        protected override void Animate(Quaternion view)
        {
            Vector3 p=Center+Vector3.up*(Mathf.Clamp(6.6f+Radius*.10f,6.65f,7.8f)+.13f*Mathf.Sin(Age*1.5f));
            float d=Mathf.Clamp(3.7f+Radius*.29f,4,6.6f);
            Fx.Draw(halo,p+view*Vector3.forward*.13f,view,d*1.75f,d*1.75f,
                night ? new Color(1,.12f,.26f) : Gold,Opacity*(.19f+.13f*Mathf.Sin(Age*2)),Age);
            Fx.Draw(body,p,view*Quaternion.Euler(0,0,Age*(night ? -3 : 6)),d,d,Color.white,Opacity,Age);
            foreach(var g in groups)
                Fx.Draw(g.shade,g.center+Vector3.up*.06f,Quaternion.identity,2.6f*g.radius,1,
                    night ? new Color(.24f,.01f,.12f) : new Color(.12f,.042f,.026f),Opacity*.72f,Age);
            while(!Ending && Age>=next)
            {
                var g=groups[cursor++%groups.Count];
                var dir=Radial(Random.value*6.283f);
                Emit(dust,g.center+dir*(Random.value*g.radius)+Vector3.up*Random.Range(1.8f,3.8f),
                    Vector3.down*Random.Range(.38f,.75f)+dir*.08f,
                    night ? Color.Lerp(Silver,new Color(1,.16f,.31f),Random.value) : Gold,
                    Random.Range(.12f,.32f),Random.Range(2.7f,4.3f));
                next+=.088f;
            }
        }
    }

    internal sealed class SolumbraRuinsCap : SolumbraEffect
    {
        readonly MeshRenderer cap;
        readonly ParticleSystem smoke;
        readonly Transform tile;
        Vector3 previous;
        readonly HexTileInfo info;
        BiomeSurface surface;
        float next;

        internal SolumbraRuinsCap(Transform parent,Island5SolumbraVfxVisuals fx,GameObject target)
            : base(parent,fx,"Solumbra Ruins",Top(target))
        {
            tile=target.transform;
            previous=tile.position;
            info=target.GetComponent<HexTileInfo>();
            surface=info ? info.biomeSurface : null;
            cap=fx.Element(Root,"Scorched hex",Storm,3,4,true);
            smoke=fx.Particles(Root,"Ash","Kenney_smoke_04",-1,5,false);
        }

        protected override void Animate(Quaternion view)
        {
            if(!tile) return;
            // Destruction can replace a composed surface with the underlying hex
            // a frame after the event. Resample while the ground settles.
            var current=info ? info.biomeSurface : null;
            if(Age<.48f || tile.position!=previous || !ReferenceEquals(current,surface))
            {
                surface=current;
                previous=tile.position;
                Root.position=Top(tile.gameObject);
            }
            Vector3 top=Root.position+Vector3.up*.018f;
            Fx.Draw(cap,top,Quaternion.Euler(0,90,0),2.82f,1,Color.white,1,Age);
            if(Age<next) return;
            next=Age+.71f;
            Emit(smoke,top+Radial(Age*4)*.31f,new Vector3(.13f,.44f,.04f),
                new Color(.43f,.24f,.66f,.42f),.86f,2.1f);
        }
    }
}

