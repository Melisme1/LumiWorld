using UnityEngine;
using LumiWorld.Acs.Islands;
using LumiWorld.Acs.TimeSystem;
using static LumiWorld.Acs.Island5SolumbraVfxVisuals;

namespace LumiWorld.Acs
{
    internal sealed class SolumbraShiftVfx : SolumbraEffect
    {
        readonly MeshRenderer popup, wave, cleanse, fracture;
        readonly Color primary, secondary, warning;
        readonly float range;
        readonly bool day;
        readonly Material sky;
        readonly AudioClip chime;
        bool sounded;

        internal SolumbraShiftVfx(Transform parent, Island5SolumbraVfxVisuals fx, GameObject origin,
            DayNightPhase phase, int cleared, bool backlash, DisasterKind penalty)
            : base(parent,fx,"Solumbra Shift",Top(origin))
        {
            day = phase == DayNightPhase.Day;
            primary = day ? Gold : Silver;
            secondary = day ? new Color(1,.37f,.48f) : new Color(.48f,.35f,1);
            warning = DisasterCatalog.IsSolumbraDayDisaster(penalty) ? new Color(1,.21f,.025f) : new Color(.58f,.085f,1);
            float far = 6;
            var islands = IslandRuntimeManager.Instance;
            foreach (var state in TileDisasterState.All)
                if (state && islands && islands.IslandAt(state.coordinates)=="solumbra")
                    far = Mathf.Max(far,Vector3.Distance(Center,state.transform.position)+HexMetrics.OuterRadius);
            // Outer edge is still visible when the crest reaches the farthest tile.
            range = far * 1.5f;
            popup=fx.Element(Root,"Celestial transformation");
            sky=new Material(Resources.Load<Shader>("VFX/LumiWorld_SolumbraShift"))
            {
                hideFlags=HideFlags.DontSave,
                mainTexture=Resources.Load<Texture2D>("VFX/Textures/T_VFX_IS5_Shift")
            };
            popup.sharedMaterial=sky;
            sky.SetFloat("_Day",day ? 1 : 0);
            chime=Resources.Load<AudioClip>(day ? "VFX/ShiftDay" : "VFX/ShiftNight");
            wave=fx.Element(Root,"Phase front",mode:2);
            if (cleared>0) cleanse=fx.Element(Root,"Cleanse",mode:2);
            if (backlash) fracture=fx.Element(Root,"Backlash",Storm,3,1,true);
            var stars=fx.Particles(Root,"Shift sparks",Sky,3,56);
            int count=cleared>0 ? 50 : 28;
            for(int i=0;i<count;i++)
            {
                Vector3 dir=Radial(i*2.4f);
                Emit(stars,Center+Vector3.up*1.1f+dir*.25f,
                    dir*Random.Range(.7f,3.1f)+Vector3.up*Random.Range(-.6f,2.5f),
                    i<18 ? primary : cleared>0 ? (i%2==0 ? Silver : Gold) : secondary,
                    Random.Range(.15f,.49f),Random.Range(.68f,1.53f));
            }
        }

        internal override void Dispose()
        {
            Object.Destroy(sky);
            base.Dispose();
        }

        protected override void Animate(Quaternion view)
        {
            float p=Mathf.Clamp01(Age/1.6f);
            // A camera-sized transparent plane keeps the popup behind the HUD and out of UI hit testing.
            var cam=Camera.main;
            popup.enabled=cam;
            if(cam)
            {
                float depth=cam.nearClipPlane+.12f;
                float h=2*(cam.orthographic ? cam.orthographicSize :
                    depth*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f));
                popup.transform.SetPositionAndRotation(cam.ViewportToWorldPoint(new Vector3(.5f,.5f,depth)),view);
                popup.transform.localScale=new Vector3(h*cam.aspect,h,1);
                sky.SetFloat("_Aspect",cam.aspect);
                sky.SetFloat("_Age",Age);
            }
            if(!sounded && Age>=.73f)
            {
                sounded=true;
                if(chime && GameAudioManager.HasInstance)
                    GameAudioManager.Instance.PlayOneShotClip(chime,.65f);
            }
            Vector3 ground=Center+Vector3.up*.16f;
            Fx.Draw(wave,ground,Quaternion.identity,p*range,1,primary,.46f,Age,p,secondary);
            if (cleanse)
            {
                float c=Mathf.Clamp01((Age-.2f)/1.17f);
                Fx.Draw(cleanse,ground,Quaternion.identity,c*range*.80f,1,Gold,c>0 ? .87f : 0,Age,c,Silver);
            }
            if (fracture)
            {
                float flash=Mathf.Clamp01(1-Age/.45f)*(.65f+.35f*Mathf.Cos(Age*36));
                Fx.Draw(fracture,ground,Quaternion.Euler(0,90,0),4+Age*5,1,warning,flash*1.6f,Age);
            }
            if(p>=1) Done=true;
        }
    }
}
