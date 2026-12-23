using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LumiWorld.Acs
{
    // Ambient and disaster lifetimes are independent. Last user releases the runtime assets.
    internal sealed class Island5SolumbraVfxVisuals
    {
        internal const string Sky = "T_VFX_IS5_CelestialElements_2x2";
        internal const string Storm = "T_VFX_IS5_StormUmbralRuins_2x2";
        internal const string Glow = "Kenney_flare_01";
        internal static readonly Color Gold = new(1f,.67f,.21f);
        internal static readonly Color Silver = new(.57f,.86f,1f);
        internal static readonly int Alpha = Shader.PropertyToID("_Alpha");
        static readonly int Age = Shader.PropertyToID("_Age");
        static readonly int Progress = Shader.PropertyToID("_Progress");
        static readonly int Tint = Shader.PropertyToID("_Color");
        static readonly int Second = Shader.PropertyToID("_TintB");
        static Island5SolumbraVfxVisuals cache;
        int users;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache = null;
        readonly Dictionary<(string,int,int),Material> materials = new();
        readonly MaterialPropertyBlock props = new();
        readonly Mesh face = Plane(false), ground = Plane(true), wave = Ring();
        readonly Shader shader = Resources.Load<Shader>("VFX/LumiWorld_SolumbraVfx");

        internal static Island5SolumbraVfxVisuals Acquire()
        {
            cache ??= new Island5SolumbraVfxVisuals();
            cache.users++;
            return cache;
        }

        internal void Dispose()
        {
            if (--users != 0) return;
            foreach (var mat in materials.Values) Object.Destroy(mat);
            materials.Clear();
            Object.Destroy(face);
            Object.Destroy(ground);
            Object.Destroy(wave);
            cache = null;
        }

        internal static Vector3 Top(GameObject tile)
        {
            var p = tile.transform.position;
            p.y = HexBiomeClusterConnector.GetTileHeightLevels(tile).topY;
            return p;
        }

        static Mesh Plane(bool flat)
        {
            var m = new Mesh { name = flat ? "IS5 ground" : "IS5 billboard", hideFlags = HideFlags.DontSave };
            var u = Vector3.right * .5f;
            var v = (flat ? Vector3.forward : Vector3.up) * .5f;
            m.vertices = new[] { -u-v,u-v,u+v,-u+v };
            m.uv = new[] { Vector2.zero,Vector2.right,Vector2.one,Vector2.up };
            m.triangles = new[] { 0,2,1,0,3,2 };
            return m;
        }

        // Annulus avoids shading the entire island as the phase front expands.
        static Mesh Ring()
        {
            const int segments = 144;
            var v = new Vector3[2*(segments+1)];
            var uv = new Vector2[v.Length];
            var triangles = new int[segments*6];
            for (int i=0; i<=segments; i++)
            {
                float f = (float)i/segments;
                Vector3 dir = Quaternion.Euler(0,360*f,0)*Vector3.forward;
                int k = i*2, j = i*6;
                v[k] = dir*.83f;
                v[k+1] = dir;
                uv[k] = new Vector2(f,0);
                uv[k+1] = new Vector2(f,1);
                if (i==segments) break;
                triangles[j]=k; triangles[j+1]=k+1; triangles[j+2]=k+2;
                triangles[j+3]=k+2; triangles[j+4]=k+1; triangles[j+5]=k+3;
            }
            return new Mesh { name="IS5 wave", hideFlags=HideFlags.DontSave, vertices=v, uv=uv, triangles=triangles };
        }

        static Vector4 Rect(int index) => index<0 ? new Vector4(1,1,0,0) :
            new Vector4(.5f,.5f,(index%2)*.5f,index<2 ? .5f : 0);

        // The ocean (StylizedWater_Mat) renders at queue 3010. Airborne elements must come after it, otherwise the sea
        // paints over whatever part of them hangs past the island's edge. Ground decals (3 shroud, 4 ruins cap) stay before it.
        static int QueueFor(int mode) => mode switch
        {
            3 or 4 => 2995,
            5 => 3012,       // photosphere, behind its own ribbons and corona
            1 or 2 => 3018,  // additive glow, waves
            _ => 3014        // painted discs, mist
        };

        Material Surface(string texture, int cell, int mode)
        {
            var key = (texture,cell,mode);
            if (materials.TryGetValue(key,out var mat)) return mat;
            bool add = mode==1 || mode==2;
            mat = new Material(shader) { name="IS5 "+texture+" "+cell, hideFlags=HideFlags.DontSave,
                enableInstancing=true, renderQueue=QueueFor(mode) };
            if (texture!=null) mat.mainTexture=Resources.Load<Texture2D>("VFX/Textures/"+texture);
            mat.SetVector("_Cell",Rect(cell));
            mat.SetFloat("_Mode",mode);
            mat.SetFloat("_Dst",(float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            materials.Add(key,mat);
            return mat;
        }

        static GameObject Child(Transform parent,string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent,false);
            return go;
        }

        internal MeshRenderer Element(Transform parent,string name,string texture=null,int cell=-1,int mode=0,bool flat=false)
        {
            var go = Child(parent,name);
            go.AddComponent<MeshFilter>().sharedMesh = mode==2 ? wave : flat ? ground : face;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Surface(texture,cell,mode);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        internal void Draw(MeshRenderer r, Vector3 position, Quaternion rotation, float width,
            float height, Color tint, float alpha, float time, float progress=0, Color? secondary=null)
        {
            if (!r) return;
            r.enabled = alpha>.001f;
            if (!r.enabled) return;
            r.transform.SetPositionAndRotation(position,rotation);
            r.transform.localScale = new Vector3(width,height,width);
            props.Clear();
            props.SetColor(Tint,tint);
            props.SetColor(Second,secondary ?? tint);
            props.SetFloat(Alpha,alpha);
            props.SetFloat(Age,time);
            props.SetFloat(Progress,progress);
            r.SetPropertyBlock(props);
        }

        internal ParticleSystem Particles(Transform parent,string name,string texture,int cell,int limit,bool glow=true)
        {
            var ps=Child(parent,name).AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.loop=true;
            main.playOnAwake=false;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startSpeed=0;
            main.maxParticles=limit;
            main.cullingMode=ParticleSystemCullingMode.Pause;
            var emission=ps.emission;
            emission.enabled=false;
            var shape=ps.shape;
            shape.enabled=false;
            var fade=ps.colorOverLifetime;
            fade.enabled=true;
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.16f),new GradientAlphaKey(.72f,.57f),new GradientAlphaKey(0,1)});
            fade.color=g;
            var r=ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial=Surface(texture,cell,glow ? 1 : 0);
            r.maxParticleSize=.45f;
            r.shadowCastingMode=ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        internal void Fade(ParticleSystem ps,float alpha)
        {
            props.Clear();
            props.SetFloat(Alpha,alpha);
            ps.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(props);
        }

        internal static void Emit(ParticleSystem ps, Vector3 p, Vector3 velocity, Color tint, float size, float life)
        {
            var e=new ParticleSystem.EmitParams {position=p,velocity=velocity,startColor=tint,startSize=size,
                startLifetime=life,rotation=Random.Range(-30f,30f)};
            ps.Emit(e,1);
        }

        internal static Vector3 Radial(float angle) => new(Mathf.Cos(angle),0,Mathf.Sin(angle));
    }
}
