using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static LumiWorld.Acs.Island5SolumbraVfxVisuals;
using static UnityEngine.Mathf;

namespace LumiWorld.Acs
{
    internal sealed class SolumbraCalamityVfx : SolumbraEffect
    {
        // All paths for one calamity share one dynamic mesh. Vertices are local to the footprint.
        const int Steps=32, Stride=2*(Steps+1);
        readonly Vector3[] vertices, targets;
        readonly List<Vector4> uv;
        readonly Mesh mesh;
        readonly Material material;
        readonly bool solar;
        readonly MeshRenderer[] ripples, glows, clouds;
        readonly MeshRenderer sun, halo, inkWave;
        readonly ParticleSystem motes, sparks;
        readonly int[] impacts={-1,-1,-1};
        float next, lastSlam;
        int cursor;

        internal SolumbraCalamityVfx(Transform parent,Island5SolumbraVfxVisuals fx,List<GameObject> tiles,DisasterKind kind)
            : base(parent,fx,tiles,kind)
        {
            solar=kind==DisasterKind.SolarStorm;
            targets=new Vector3[tiles.Count];
            for(int i=0;i<tiles.Count;i++) targets[i]=Top(tiles[i])+Vector3.up*.087f;
            int count=solar ? 6 : 14;
            vertices=new Vector3[Stride*count];
            uv=new List<Vector4>(new Vector4[vertices.Length]);
            var indices=new int[Steps*6*count];
            for(int path=0;path<count;path++)
            for(int j=0;j<Steps;j++)
            {
                int k=(path*Steps+j)*6, v=path*Stride+j*2;
                indices[k]=v; indices[k+1]=v+1; indices[k+2]=v+2;
                indices[k+3]=v+2; indices[k+4]=v+1; indices[k+5]=v+3;
            }
            mesh=new Mesh {name="Solumbra currents",hideFlags=HideFlags.DontSave};
            mesh.MarkDynamic();
            mesh.vertices=vertices;
            mesh.triangles=indices;
            // Vertices animate in local space without per-frame RecalculateBounds; keep generous bounds so
            // plasma bolts and outer umbral tendrils never frustum-cull when Center leaves the viewport edge.
            float boundSpan=Radius*2.5f+8f;
            mesh.bounds=new Bounds(Vector3.up*2.5f,new Vector3(boundSpan,12f,boundSpan));
            material=new Material(Resources.Load<Shader>("VFX/LumiWorld_SolumbraRibbon")) {hideFlags=HideFlags.DontSave};
            material.SetFloat("_Solar",solar ? 1 : 0);
            Root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=Root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            if(solar)
            {
                halo=fx.Element(Root,"Sunfire",Glow,-1,1);
                sun=fx.Element(Root,"Photosphere",Sky,0,5);
                sparks=fx.Particles(Root,"Ejecta","T_VFX_FireStreak",-1,64);
                motes=fx.Particles(Root,"Solar ash","Kenney_spark_02",-1,48);
                ripples=new MeshRenderer[3];
                glows=new MeshRenderer[3];
                for(int i=0;i<3;i++)
                {
                    ripples[i]=fx.Element(Root,"Shock",mode:2);
                    glows[i]=fx.Element(Root,"Ignition",Glow,-1,1);
                }
            }
            else
            {
                motes=fx.Particles(Root,"Spores",Storm,2,54);
                inkWave=fx.Element(Root,"Ink surge",mode:2);
                clouds=new MeshRenderer[9];
                for(int i=0;i<clouds.Length;i++)
                    clouds[i]=fx.Element(Root,"Ink mist","T_VFX_StylizedSmokePuff");
            }
        }

        internal override void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
            base.Dispose();
        }

        void Point(int path,int j,Vector3 p,Vector3 tangent,Vector3 normal,float width,float opacity)
        {
            int k=path*Stride+j*2;
            var side=Vector3.Cross(normal,tangent).normalized*width;
            // Preserve the edge ordering through projected bends.
            if(j>0 && Vector3.Dot(side,vertices[k-1]-vertices[k-2])<0) side=-side;
            vertices[k]=p-Center-side;
            vertices[k+1]=p-Center+side;
            uv[k]=new Vector4(-1,j/(float)Steps,opacity,path*4.13f);
            uv[k+1]=new Vector4(1,j/(float)Steps,opacity,path*4.13f);
        }

        protected override void Animate(Quaternion view)
        {
            if(solar) Solar(view);
            else Umbral(view);
            mesh.vertices=vertices;
            mesh.SetUVs(0,uv);
            material.SetFloat("_Age",Age);
            material.SetFloat("_Opacity",Opacity);
            while(!Ending && Age>=next)
            {
                var dir=Radial(cursor*2.4f);
                var p=targets[cursor++%targets.Length]+dir*.68f;
                Emit(motes,p,Vector3.up*Random.Range(.42f,1.25f)-dir*.28f,
                    solar ? Gold : Color.white,Random.Range(.13f,.35f),solar ? 1.24f : 2.15f);
                next+=solar ? .07f : .115f;
            }
        }

        void Solar(Quaternion view)
        {
            // Two isolated discharges followed by a longer, three-pronged eruption.
            int cycle=FloorToInt(Age/4.72f);
            float clock=Age-cycle*4.72f;
            int beat=clock<1.38f ? 0 : clock<2.6f ? 1 : 2;
            float t=clock-(beat==0 ? 0 : beat==1 ? 1.38f : 2.6f);
            bool major=beat==2;
            float release=major ? .62f : .37f;
            float charge=SmoothStep(0,1,t/release)*SmoothStep(1,0,(t-release)/.26f);
            float burst=Exp(-90*Pow(t-release-.095f,2));
            Vector3 right=view*Vector3.right, up=view*Vector3.up, normal=view*Vector3.forward;
            Vector3 high=Center+Vector3.up*(4.22f+.125f*Sin(Age*2))+right*(.42f+.31f*Cos(Age*1.55f));
            float size=3.18f+.17f*Sin(Age*4)-.34f*charge+.61f*burst;
            Fx.Draw(halo,high,view,size*2,size*2,new Color(1,.37f,.05f),Opacity*(.52f+charge*.44f),Age);
            Fx.Draw(sun,high+normal*.09f,view*Quaternion.Euler(0,0,Age*18),
                size,size,Color.Lerp(new Color(1,.83f,.43f),Color.white,charge),Opacity,Age);
            for(int i=0;i<3;i++)
            {
                float angle=i*2.094f+Age*.43f+.36f*Sin(i*1.94f+Age*1.58f);
                Vector3 axis=right*Cos(angle)+up*Sin(angle), across=Vector3.Cross(normal,axis);
                float height=.47f+.23f*Sin(Age*3+i*2)+charge*.38f;
                for(int j=0;j<=Steps;j++)
                {
                    float u=j/(float)Steps, a=PI*u;
                    var p=high+axis*(.74f+height*Sin(a)+.075f*Sin(4*a+Age*6))+across*(.39f*Cos(a)+.13f*Sin(2*a)+.062f*Sin(6*a-Age*3+i));
                    Point(i,j,p,axis*(height*Cos(a))+across*(-.43f*Sin(a)+.32f*Cos(2*a)),
                        normal,.115f+.068f*charge,.84f*Sin(a));
                }
                int id=cycle*3+beat;
                var target=targets[(id+i)%targets.Length]+Radial(2.4f*id+i*2)*.29f;
                float flight=t-release-i*.133f;
                float head=Clamp01(flight/.32f), tail=Clamp01((flight-.22f)/.37f);
                float alpha=(major||i==0) ? SmoothStep(0,1,head*5)*(1-tail) : 0;
                float power=i==0 ? (major ? 1.22f : 1) : .65f;
                float bend=(i==1 ? -1 : 1)*(.58f+.4f*Sin(id*3.4f+i));
                Vector3 boltHead=high;
                for(int j=0;j<=Steps;j++)
                {
                    float u=j/(float)Steps, h=Lerp(tail,head*head,u);
                    var p=Vector3.Lerp(high,target,h)+right*(Sin(PI*h)*(bend+.12f*Sin(11*h-Age*11)));
                    if(j==Steps) boltHead=p;
                    Point(i+3,j,p,target-high+right*(PI*bend*Cos(PI*h)),normal,
                        (.28f+.36f*u)*power,alpha*SmoothStep(0,1,u*6));
                }
                float since=flight-.32f;
                if(!Ending && (major||i==0) && since>=0 && impacts[i]!=id)
                {
                    impacts[i]=id;
                    for(int n=0;n<13;n++)
                        Emit(sparks,target,Radial(n*2.4f)*Random.Range(.7f,3.35f)+Vector3.up*Random.Range(.6f,2.9f),
                            Gold,Random.Range(.18f,.46f),Random.Range(.23f,.61f));
                }
                float h1=Clamp01(since/.57f);
                float impact=(major||i==0) && since>=0 ? Opacity*power : 0;
                Fx.Draw(ripples[i],target,Quaternion.identity,(.16f+2.23f*(1-(1-h1)*(1-h1)))*power,1,
                    new Color(1,.24f,.025f),impact*(1-h1),Age,h1,Gold);
                float diam=(1.35f+2.42f*head)*power;
                Fx.Draw(glows[i],boltHead,
                    view,diam,diam,Gold,since<0 ? alpha*Opacity*.55f : impact*(1-h1)*1.6f,Age);
            }
        }

        void Umbral(Quaternion view)
        {
            Vector3 forward=view*Vector3.forward;
            float clock=Age%4.3f;
            float swell=SmoothStep(0,1,(clock-1.39f)/.95f)*SmoothStep(1,0,(clock-2.4f)/.46f);
            float slam=SmoothStep(0,1,(clock-2.42f)/.28f)*SmoothStep(1,0,(clock-2.81f)/.79f);
            float expansion=Clamp01((clock-2.6f)/.83f);
            Fx.Draw(inkWave,Center+Vector3.up*.14f,Quaternion.identity,Radius*1.42f*Sin(expansion*1.57f),1,
                new Color(.48f,.06f,.96f),Opacity*Sin(PI*expansion)*.83f,Age,expansion,new Color(.94f,.37f,1));
            for(int i=0;i<clouds.Length;i++)
            {
                Vector3 dir=Radial(i*2.4f);
                float size=2.23f+.34f*Sin(i*7+Age*1.6f)+slam*.91f;
                Fx.Draw(clouds[i],targets[i%targets.Length]+dir*(.66f+.28f*slam)+Vector3.up*(.29f+.14f*Sin(i*4+Age)),
                    view*Quaternion.Euler(0,0,i*71+12*Sin(Age+i)),size,size,
                    Color.Lerp(new Color(.15f,.035f,.28f),new Color(.43f,.15f,.74f),slam),
                    Opacity*(.61f+.27f*Vector3.Dot(dir,forward)),Age);
            }
            for(int i=0;i<7;i++)
            {
                bool large=i<2;
                Vector3 dir=Radial(i*2.4f+.6f), root=targets[i%targets.Length]+dir*.71f;
                float front=Clamp01(-Vector3.Dot((root-Center).normalized,forward)*1.64f);
                float phase=i*5.17f+Age*(1.36f+.29f*(i%4));
                float height=(large ? 3.48f+1.21f*swell : 1.44f+.15f*(i%3))*(1-.28f*front);
                float whip=large ? slam : .22f*slam;
                Vector3 side=Vector3.Cross(dir,Vector3.up);
                Vector3 p=root, tangent=Vector3.up;
                for(int j=0;j<=Steps;j++)
                {
                    float u=j/(float)Steps;
                    // Integrate a delayed bend along the spine so the tip trails the moving body.
                    float bend=.76f*Sin(phase-u*6)+.34f*Sin(phase*.65f+u*7)
                        +u*u*u*(3.29f+.73f*Cos(phase*.81f));
                    var outward=(dir+side*(.67f*Sin(phase*.73f-u*3))+(view*Vector3.right)*(i%2==0 ? .64f : -.64f)).normalized;
                    tangent=Vector3.up*Cos(bend)+outward*Sin(bend);
                    tangent=Vector3.Lerp(tangent,(-dir+side*(u-.4f)).normalized,whip*SmoothStep(.5f,1,u*4));
                    if(j>0)p+=tangent*(height/Steps);
                    p.y=Max(p.y,root.y);
                    Point(i,j,p,tangent,forward,(large ? .39f : .197f)*(1-.96f*u*u)*(.95f+.09f*Cos(phase*3-u*9)),1-.36f*front);
                    var vein=root-dir*u*1.12f+side*(.18f*Sin(8*u+i)*u);
                    Point(i+7,j,vein,-dir,Vector3.up,(.21f+.12f*swell)*(1-u),.85f);
                }
                if(large && !Ending && slam>=.88f && lastSlam<.88f)
                    for(int n=0;n<11;n++)
                        Emit(motes,p,Radial(n*2.4f)*1.56f+Vector3.up*Random.Range(.6f,2),Color.white,.36f,.86f);
            }
            lastSlam=slam;
        }
    }
}
