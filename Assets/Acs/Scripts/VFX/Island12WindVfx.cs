using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    internal sealed class Island12WindVfx : Island12Effect
    {
        private readonly DisasterKind kind;
        private readonly MeshRenderer[] planes;
        private readonly ParticleSystem low, high, flecks;
        private readonly StormRibbons wind;
        private float budget;

        internal Island12WindVfx(Transform parent, Island12WeatherVfxVisuals fx, List<GameObject> tiles, DisasterKind kind)
            : base(parent,fx,kind.ToString(),tiles)
        {
            this.kind = kind;
            if (kind == DisasterKind.Cyclone)
            {
                wind = new StormRibbons(this, false);
                planes = new[]{Plane("Eye","Kenney_twirl_02")};
                return;
            }
            bool dry = kind == DisasterKind.Drought;
            if (dry)
            {
                planes = new MeshRenderer[Tops.Length];
                for (int i=0; i<Tops.Length; i++) planes[i]=Plane("Clay fissures","Cracks");
            }
            low = Layer(dry ? "Straw haze" : "Water mist","Kenney_smoke_04",-1,108);
            high = Layer(dry ? "Chaff" : "Drifting veil",dry ? Island12WeatherVfxVisuals.Leaf : "Kenney_smoke_08",dry ? 2 : -1,74);
            flecks = Layer(dry ? "Dust" : "Spore","Kenney_flare_01",-1,148);
        }

        protected override bool Animate(float dt)
        {
            if (wind != null)
            {
                wind.Update(dt);
                Show(planes[0],Center+Vector3.up*.095f,Quaternion.Euler(0,-Age*125,0),
                    Vector3.one*Radius,new Color(.56f,1,1),.35f);
                return true;
            }
            bool dry = kind == DisasterKind.Drought;
            if (dry)
                for (int i=0; i<Tops.Length; i++)
                    Show(planes[i],Tops[i]+Vector3.up*.027f,Quaternion.Euler(0,i*137,0),
                        Vector3.one*.952f,Color.white,.9f);
            float gust = Mathf.PerlinNoise(.43f*Age,6.3f);
            budget += dt * (dry ? 7 : 10.4f) * Mathf.Min(10,Tops.Length);
            while (budget >= 1)
            {
                budget--;
                var p = Tops[Pick(Tops.Length)] + Scatter(.78f);
                var air = Right*(.16f+.32f*gust) + Away*(.1f*Rand());
                var straw = new Color(.847f,.667f,.329f,.39f);
                float choice = Rand();
                if (choice < .40f)
                    Emit(low,p+Vector3.up*.09f,air*.35f + Vector3.up*(dry?.36f:.068f),1.94f,1.42f+Rand()*1.13f,
                        dry ? straw : new Color(.47f,1,.89f,.32f),Rand()*360);
                else if (choice < .65f)
                {
                    if (!dry && (p-Center).sqrMagnitude < Radius*Radius*.24f) continue;
                    Emit(high,p+Vector3.up*(dry?.22f:.38f),air + Vector3.up*(dry?.3f:.11f),
                        1.81f,dry?.23f+Rand()*.22f:2.38f+Rand()*.9f,
                        dry ? new Color(1,.63f,.15f,.84f) : new Color(.92f,1,.96f,.30f),Rand()*360);
                }
                else Emit(flecks,p+Vector3.up*.16f,air*.48f+Vector3.up*(.32f+Rand()*.38f),1.66f,
                    .18f+.21f*Rand(),dry ? new Color(1,.76f,.31f,.83f) : new Color(.57f,1,.82f,.96f));
            }
            return true;
        }
    }

    internal sealed class StormRibbons
    {
        // Horizontal gusts stay independent of the cyclone's vertical wind field.
        private const int Samples = 72;
        private sealed class Strand
        {
            internal readonly MeshRenderer Silk;
            internal readonly Mesh Mesh;
            internal readonly Vector3[] Path;
            private readonly Color[] tint;

            internal Strand(MeshRenderer silk, Mesh mesh, bool ground)
            {
                Silk = silk;
                Mesh = mesh;
                if (ground) return;
                mesh.MarkDynamic();
                Path = new Vector3[Samples + 1];
                tint = mesh.colors;
                var vertices = mesh.vertices;
                int stride = vertices.Length / Path.Length;
                for (int i = 0; i < Path.Length; i++)
                    Path[i] = (vertices[i*stride] + vertices[(i+1)*stride-1]) * .5f;
            }

            // Fade only the near arc as it crosses the projected eye, including at grazing angles.
            internal void RevealEye(Island12Effect owner)
            {
                var view = Quaternion.Inverse(owner.Facing);
                var rotation = view * Silk.transform.rotation;
                var offset = view * (Silk.transform.position - owner.Root.position - Vector3.up * .31f);
                int stride = tint.Length / Path.Length;
                for (int i = 0; i < Path.Length; i++)
                {
                    Vector3 v = (rotation * Path[i] + offset) / owner.Radius;
                    float d = v.x * v.x + v.y * v.y;
                    float coverage = Mathf.SmoothStep(0, 1, (d - .043f) / .25f);
                    float alpha = Mathf.Lerp(1, .07f + .87f * coverage, Mathf.Clamp01(-v.z * 4));
                    for (int j = 0; j < stride; j++) tint[i*stride + j].a = alpha;
                }
                Mesh.colors = tint;
            }
        }

        private readonly Strand[] ribbons;
        private readonly ParticleSystem[] leaves;
        private readonly ParticleSystem spray;
        private readonly ParticleSystem.Particle[] moving;
        private readonly MeshRenderer veil;
        private readonly Island12Effect owner;
        private readonly bool ground;
        private readonly float radius, height;
        private float phase, budget;

        // The cone, silk and airborne leaves share a gently bent axis and a flared mouth.
        private Vector3 Axis(float t) => new Vector3(radius * .093f * Mathf.Sin(5.5f*t),
            .08f + t * height, .045f * radius * Mathf.Sin(t*7.8f));

        private float Width(float t) => radius * (.346f + .617f * Mathf.Pow(t, 1.66f));

        private Vector3 Point(float t, float angle, float scale)
        {
            return Axis(t) + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (Width(t) * scale);
        }

        private Mesh BuildVeil()
        {
            const int segments = 48, rows = 20, stride = segments + 1;
            var pos = new Vector3[stride * (rows+1)];
            var uv = new Vector2[pos.Length];
            var faces = new int[segments * rows * 6];
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= segments; i++)
            {
                float t = j / (float)rows, u = i / (float)segments;
                int k = j * stride + i;
                uv[k] = new Vector2(u, t);
                pos[k] = Point(t, u * 2 * Mathf.PI, .985f);
                if (i == segments || j == rows) continue;
                int s = (j * segments + i) * 6;
                faces[s] = k;
                faces[s+1] = faces[s+4] = k + stride;
                faces[s+2] = faces[s+3] = k + 1;
                faces[s+5] = k + stride + 1;
            }
            var mesh = new Mesh { name = "Cyclone mist", vertices = pos, uv = uv, triangles = faces };
            owner.Meshes.Add(mesh);
            return mesh;
        }

        internal StormRibbons(Island12Effect owner, bool ground)
        {
            this.owner = owner;
            this.ground = ground;
            radius = owner.Radius;
            height = Mathf.Clamp(radius * 1.14f, 2.27f, 5.1f);
            ribbons = new Strand[ground ? 3 : 10];
            for (int i = 0; i < ribbons.Length; i++)
            {
                float width = ground ? .74f : i < 3 ? 1.33f : i < 7 ? .84f : .54f;
                var knots = new Vector3[16];
                for (int j = 0; j < knots.Length; j++)
                {
                    float u = j / (float)(knots.Length - 1);
                    if (ground)
                    {
                        float a = u * 2.48f;
                        float r = radius * (.88f + .19f*u + .065f*Mathf.Sin(7*u+i*2));
                        float y = .16f + .31f*u + .1f*Mathf.Sin(i + u*6.2f);
                        knots[j] = new Vector3(Mathf.Cos(a)*r, y, Mathf.Sin(a)*r);
                        continue;
                    }
                    float t = i < 3 ? .51f + .46f*u : i < 7 ? .056f + .84f*u : .41f*u;
                    t += .024f * Mathf.Sin(5*u+i);
                    t = Mathf.Max(0,t);
                    float angle = u * (i < 3 ? 4.64f : i < 7 ? 5.76f : 4.12f);
                    float distance = 1 + .048f * Mathf.Sin(8*u+i) + (i < 3 ? .12f*u*u : 0);
                    knots[j] = Point(t, angle, distance);
                }
                var m = Island3VfxMeshFactory.BuildSplineRibbonMesh(knots, Samples, .04f, width, .02f,
                    .24f + .18f*(i%4), 1.52f - .23f*(i%3));
                owner.Meshes.Add(m);
                ribbons[i] = new Strand(owner.Model("Wind silk", m, owner.Fx.Surface("Wind")), m, ground);
            }
            if (ground) return;
            veil = owner.Model("Cyclone veil", BuildVeil(), owner.Fx.Surface("Veil"));
            spray = owner.Layer("Foot spray", "Kenney_smoke_04", -1, 32);
            moving = new ParticleSystem.Particle[36];
            leaves = new ParticleSystem[4];
            for (int i=0; i<4; i++)
            {
                var ps = leaves[i] = owner.Layer("Tumbling leaf",Island12WeatherVfxVisuals.Leaf,i,36);
                var main = ps.main;
                main.startRotation3D = true;
                var spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.separateAxes = true;
                spin.x = new ParticleSystem.MinMaxCurve(-4f,4f);
                spin.y = new ParticleSystem.MinMaxCurve(-6f,5f);
                spin.z = new ParticleSystem.MinMaxCurve(-7f,7f);
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = .32f;
                noise.frequency = 1.37f;
                noise.scrollSpeed = .87f;
                noise.quality = ParticleSystemNoiseQuality.Medium;
            }
        }

        internal void Update(float dt)
        {
            float gust = Mathf.PerlinNoise(owner.Age*1.48f,.63f);
            phase += dt*(.87f+gust*1.67f);
            for (int i=0; i<ribbons.Length; i++)
            {
                var tr = ribbons[i].Silk;
                float angle = phase*(.81f+.092f*(i%5))+i*2.29f;
                tr.transform.localRotation = Quaternion.Euler(0,-angle*Mathf.Rad2Deg,0);
                tr.transform.localPosition = Vector3.up*(ground?.07f:.21f)*Mathf.Sin(angle*1.7f);
                var block = owner.Block;
                block.Clear();
                block.SetFloat("_Alpha",owner.Fade*(ground?.68f:.98f)*(.87f+.13f*Mathf.Cos(i+phase*2)));
                block.SetFloat("_PhaseOffset",i*1.71f);
                if (i < 3)
                {
                    block.SetFloat("_StormLayer", ground ? 2 : 3);
                    block.SetColor("_SandHoney",new Color(.19f,.64f,.78f));
                    block.SetColor("_SandLight",new Color(.46f,.94f,.96f));
                    block.SetColor("_SandSilk",new Color(1,1,1));
                }
                block.SetFloat("_ScrollSpeed",(ground ? 1.37f : .73f)+.12f*(i%4));
                if (!ground)
                {
                    block.SetFloat("_Intensity", 1.34f);
                    block.SetFloat("_HeadSoftness", .10f);
                    block.SetFloat("_TailSoftness", .28f);
                }
                tr.SetPropertyBlock(block);
                if (!ground) ribbons[i].RevealEye(owner);
            }
            if (ground) return;

            veil.transform.localRotation = Quaternion.Euler(0, -phase * 32, 0);
            var props = owner.Block;
            props.Clear();
            props.SetFloat("_Phase", phase);
            props.SetFloat("_Radius", radius);
            props.SetFloat("_Fade", owner.Fade);
            veil.SetPropertyBlock(props);

            budget += Mathf.Min(dt,.1f) * (9 + 19 * gust * gust);
            while (budget >= 1)
            {
                budget--;
                // Enter through a moving lower strand, then follow the ascending flow.
                var strand = ribbons[7 + owner.Pick(3)];
                var pos = strand.Silk.transform.TransformPoint(strand.Path[owner.Pick(14)]);
                float startAngle = Mathf.Atan2(pos.z-owner.Root.position.z, pos.x-owner.Root.position.x);
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos,
                    velocity = Vector3.zero,
                    randomSeed = (uint)(1 + (startAngle+Mathf.PI)*10000),
                    startLifetime = 1.48f + owner.Rand()*.96f,
                    startSize = .32f + owner.Rand()*.30f,
                    rotation3D = new Vector3(85*owner.Rand(), 120*owner.Rand(), 360*owner.Rand())
                };
                leaves[owner.Pick(4)].Emit(ep,1);
                var tangent = new Vector3(-Mathf.Sin(startAngle), 0, Mathf.Cos(startAngle));
                spray.Emit(new ParticleSystem.EmitParams {
                    position = pos, velocity = tangent * 1.35f + Vector3.up * .3f,
                    startLifetime = .57f, startSize = 1.12f + owner.Rand()*.82f,
                    startColor = new Color(.62f,.98f,.99f,.48f)
                },1);
            }
            foreach (var layer in leaves)
            {
                int count = layer.GetParticles(moving);
                for (int j = 0; j < count; j++)
                {
                    ref var p = ref moving[j];
                    float u = 1 - p.remainingLifetime / p.startLifetime;
                    float seed = p.randomSeed;
                    float a = (seed-1) * .0001f - Mathf.PI;
                    float turn = u * (9.1f + 1.65f * Mathf.Sin(seed)) + .21f*Mathf.Sin(u*14);
                    float fly = Mathf.Clamp01((u - .78f) / .22f);
                    float lift = Mathf.Clamp01((u - .08f) / .75f);
                    float reach = .75f + .22f * Mathf.Sin(seed * .8f);
                    float t = lift * reach + .037f;
                    float scale = 1.04f + .40f * (1 - Mathf.Clamp01(u*6)) + .09f * Mathf.Sin(turn*2+seed);
                    Vector3 path = Point(t, a + turn, scale + .36f*fly);
                    path.y += .073f * Mathf.Cos(seed + turn) - height*.24f*fly*fly;
                    p.position = owner.Root.position + path;
                }
                if (count > 0) layer.SetParticles(moving,count);
            }
        }
    }
}

