using UnityEngine;
using LumiWorld.Acs.TimeSystem;
using static LumiWorld.Acs.Island5SolumbraVfxVisuals;

namespace LumiWorld.Acs
{
    // Owned by the phase visual. Authored night emitters keep their own lifetime and assets.
    internal sealed class SolumbraBiomeAmbientVfx
    {
        readonly SolumbraClusterPhaseVisual owner;
        readonly Island5SolumbraVfxVisuals fx;
        readonly Transform root;
        readonly ParticleSystem[] systems;
        readonly ParticleSystem burst;
        readonly bool day;
        readonly float radius;
        bool active;

        internal SolumbraBiomeAmbientVfx(SolumbraClusterPhaseVisual visual)
        {
            owner=visual;
            day=visual.ActivePhase==DayNightPhase.Day;
            fx=Island5SolumbraVfxVisuals.Acquire();
            var renderers=owner.GetComponentsInChildren<MeshRenderer>(true);
            Bounds b=new Bounds(owner.transform.position,Vector3.zero);
            foreach(var renderer in renderers) b.Encapsulate(renderer.bounds);
            radius=Mathf.Clamp(Mathf.Max(b.extents.x,b.extents.z),.76f,6f);
            root=new GameObject("Solumbra ambient").transform;
            root.SetParent(owner.transform,false);
            bool eden=owner.name.Contains("Eden");
            bool grove=owner.name.Contains("Mothhaven");
            root.position=new Vector3(b.center.x,Mathf.Lerp(b.min.y,b.max.y,grove ? .63f : eden ? .43f : .24f),b.center.z);
            var authored=day ? null : System.Array.FindAll(owner.GetComponentsInChildren<ParticleSystem>(true),
                ps => ps.transform.parent && ps.transform.parent.name!="Solumbra ambient");
            // The three single-hex night prefabs ship without a particle system.
            if(day || authored.Length==0)
            {
                var ps=fx.Particles(root,day ? "Day motes" : "Moon motes",eden ? "Kenney_spark_02" : grove ? Glow : Sky,
                    eden || grove ? -1 : 3,28);
                systems=new[]{ps};
                var main=ps.main;
                main.simulationSpace=ParticleSystemSimulationSpace.Local;
                main.scalingMode=ParticleSystemScalingMode.Shape;
                main.startLifetime=new ParticleSystem.MinMaxCurve(1.6f,3.1f);
                main.startSize=new ParticleSystem.MinMaxCurve(.085f,grove ? .31f : .22f);
                main.startColor=new ParticleSystem.MinMaxGradient(
                    day ? (eden ? new Color(1,.43f,.39f) : Gold) : Silver,
                    day ? new Color(1,.93f,.66f) : new Color(.77f,.62f,1));
                var shape=ps.shape;
                shape.enabled=true;
                shape.shapeType=ParticleSystemShapeType.Sphere;
                shape.radius=radius*.84f;
                shape.scale=new Vector3(1,grove ? .32f : .13f,1);
                var speed=ps.velocityOverLifetime;
                speed.enabled=true;
                speed.space=ParticleSystemSimulationSpace.World;
                speed.x=new ParticleSystem.MinMaxCurve(-.09f,.09f);
                speed.y=new ParticleSystem.MinMaxCurve(.035f,grove ? .26f : .17f);
                speed.z=new ParticleSystem.MinMaxCurve(-.12f,.12f);
                var emission=ps.emission;
                emission.rateOverTime=Mathf.Clamp(2.7f*radius,3,10);
            }
            else systems=authored;

            burst=fx.Particles(root,"Phase dust",Sky,3,24);
            SetEmission(visual.IsCurrentlyActive);
            owner.ActiveStateChanged+=Change;
        }

        void SetEmission(bool value)
        {
            active=value;
            foreach(var ps in systems)
            {
                if(!ps) continue;
                var emission=ps.emission;
                emission.enabled=value;
                if(value && !ps.isPlaying && ps.gameObject.activeInHierarchy) ps.Play(false);
            }
        }

        void Change(bool now)
        {
            if(active==now) return;
            SetEmission(now);
            var tint=day ? Gold : Silver;
            if(!now) tint=Color.Lerp(tint,new Color(.36f,.27f,.52f,.38f),.65f);
            int count=now ? 12 : 8;
            for(int i=0;i<count;i++)
            {
                var d=Radial(i*2.4f);
                var pos=root.position+d*radius*Random.Range(.32f,.94f);
                Emit(burst,pos,d*.18f+Vector3.up*(now ? Random.Range(.4f,1.3f) : -.26f),
                    tint,Random.Range(.13f,now ? .34f : .23f),now ? .86f : 1.43f);
            }
        }

        internal void Dispose()
        {
            owner.ActiveStateChanged-=Change;
            if(root)
            {
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            fx.Dispose();
        }
    }
}
