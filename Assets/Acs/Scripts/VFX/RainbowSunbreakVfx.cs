using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    internal sealed class RainbowSunbreakVfx : Island12Effect
    {
        private readonly MeshRenderer arc, halo, sun, wash;
        private readonly MeshRenderer[] rays = new MeshRenderer[3];
        private readonly CloudBank clouds;
        private readonly ParticleSystem stars, dew, glints;
        private readonly float span;
        private float motes;
        private Vector3 rise, origin;

        internal RainbowSunbreakVfx(Transform parent, Island12WeatherVfxVisuals fx, List<GameObject> tiles)
            : base(parent,fx,"Rainbow Sunbreak",tiles)
        {
            span = Mathf.Clamp(Radius + .3f,1.84f,4.6f);
            clouds = new CloudBank(this, "Cozy", 3, true);
            sun = Plane("Butter sun", Island12WeatherVfxVisuals.Sun,0);
            halo = Plane("Apricot glow","Kenney_flare_01");
            for (int i=0; i<rays.Length; i++) rays[i] = Plane("Shaft",Island12WeatherVfxVisuals.Sun,1);
            wash = Plane("Sunwash","Kenney_circle_02");
            stars = Layer("Pastel stars",Island12WeatherVfxVisuals.Sun,2,44);
            glints = Layer("Dew glints","Kenney_spark_02",-1,32);
            dew = Layer("Warm spray",Island12WeatherVfxVisuals.Sun,3,64);
            var mesh = Arch();
            Meshes.Add(mesh);
            arc = Model("Sunbreak bow",mesh,fx.Surface("Arc"));
        }

        private Mesh Arch()
        {
            const int n = 96;
            var vertices = new Vector3[2*n+2];
            var uv = new Vector2[vertices.Length];
            var indices = new int[n*6];
            for (int i = 0; i <= n; i++)
            {
                float u = i/(float)n;
                for (int j=0; j<2; j++)
                {
                    var p = Point(u);
                    vertices[i*2+j] = (p + (j-.5f)*.215f*p.normalized) * span;
                    uv[i*2+j] = new Vector2(u,j);
                }
                if (i == n) break;
                indices[i*6] = i*2;
                indices[i*6+1] = indices[i*6+4] = i*2+1;
                indices[i*6+2] = indices[i*6+3] = i*2+2;
                indices[i*6+5] = i*2+3;
            }
            return new Mesh {name = "Sunbreak pastel arch", vertices=vertices, uv=uv, triangles=indices};
        }

        private static Vector3 Point(float u) =>
            new(-Mathf.Cos(u*Mathf.PI), Mathf.Sin(u*Mathf.PI)*.93f,0);

        protected override bool Animate(float dt)
        {
            if (Age >= 3.05f) return false;
            float appear = Ease(0,.28f,Age);
            float warm = Ease(.09f,.46f,Age);
            float draw = Ease(.30f,1.2f,Age);
            float fade = Ease(2.25f,3.05f,Age);
            Fade = 1 - fade;
            rise = (Vector3.up + Away * .2493f).normalized;
            origin = Center + Vector3.up*.21f;
            arc.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(Vector3.Cross(Right,rise),rise));
            Block.Clear();
            Block.SetFloat("_DrawProgress",draw);
            Block.SetFloat("_Dissolve",fade);
            Block.SetFloat("_Age",Age);
            arc.SetPropertyBlock(Block);

            float bob = .06f * Mathf.Sin(Age*4) + .16f*Mathf.Sin(appear*Mathf.PI);
            var bank = origin - Right*span*(.69f+.32f*warm) + rise*(span*.58f+bob);
            float unit = Mathf.Clamp(span*.43f,.92f,1.42f);
            clouds.Draw(bank + rise * .10f, unit * (1.5f + .68f * appear), unit * .93f, appear);

            Vector3 light = bank + Right*(.65f*unit) + rise*(unit*(.14f+.69f*warm));
            Quaternion flatToView = Facing*Quaternion.Euler(90,0,0);
            float size = (.54f+.45f*warm)*unit;
            Show(halo,light + Away*.06f,flatToView,Vector3.one*(size*1.67f),new Color(1,.73f,.33f),warm*.64f);
            Show(sun,light, Facing*Quaternion.Euler(0,0,8*Age)*Quaternion.Euler(90,0,0),
                Vector3.one*size,Color.white,warm);
            for (int i=0; i<3; i++)
            {
                float tilt = 16+i*12+Mathf.Sin(Age*1.2f)*4;
                Quaternion beam = Facing*Quaternion.Euler(0,0,tilt);
                float len = span*(i==1?.58f:.49f);
                Show(rays[i],light-beam*Vector3.up*len,beam*Quaternion.Euler(90,0,0),
                    new Vector3(.39f*unit,1,len*1.43f),new Color(1,.92f,.57f),warm*.45f);
            }
            float pulse = Ease(.28f,1.19f,Age);
            Show(wash,Center+Vector3.up*.045f,Quaternion.identity,Vector3.one*(span*1.32f*pulse),
                new Color(1,.84f,.42f),Mathf.Sin(pulse*Mathf.PI)*.8f);

            motes += dt * (Age < 1.2f ? 49 : 35);
            while (motes >= 1)
            {
                motes--;
                if (Age < .31f || Age > 2.55f) continue;
                float u = Age < 1.2f ? draw : Rand();
                var p = origin + arc.transform.rotation * (Point(u)*span) + Scatter(.26f);
                if (Rand() > .42f)
                    Emit(Rand() < .38f ? glints : stars,p,Vector3.up*.42f,.48f+Rand()*.46f,
                        .31f+Rand()*.36f,new Color(1,.95f,.78f),Rand()*45);
                else Emit(dew,Tops[Pick(Tops.Length)]+Scatter(.65f),Vector3.up*(.51f+Rand()*.65f),
                    1.08f,.14f+Rand()*.21f,new Color(1,1,.84f,.78f));
            }
            return true;
        }
    }
}
