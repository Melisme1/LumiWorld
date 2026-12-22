using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs.Islands;

namespace LumiWorld.Acs
{
    // Shared by card casts and sustained storms. Assets belong to Resources, transient
    // materials and the cloud quad belong to the binding that created this cache.
    internal sealed class Island12WeatherVfxVisuals
    {
        private readonly Dictionary<(string, int), Material> surfaces = new();
        private readonly Mesh[] cloudShapes = new Mesh[2];
        internal Mesh CloudShape(bool round)
        {
            int variant = round ? 1 : 0;
            return cloudShapes[variant] ??= CozyCloudSdfMeshBuilder.CreateSmoothSdfCloudMesh(variant);
        }

        internal readonly Mesh Puff = CozyCloudSdfMeshBuilder.CreateBillboardQuadMesh();
        internal readonly MaterialPropertyBlock Props = new();
        internal const string Rain = "T_VFX_IS12_RainSplashAtlas_2x2";
        internal const string Sun = "T_VFX_IS12_SunbreakElements_2x2";
        internal const string Leaf = "T_VFX_IS12_WetLeafAtlas_2x2";

        internal static Vector3 Top(GameObject tile)
        {
            var p = tile.transform.position;
            p.y = HexBiomeClusterConnector.GetTileHeightLevels(tile).topY;
            return p;
        }

        internal static Vector4 Rect(int index) => index < 0 ? new Vector4(1,1,0,0) :
            new Vector4(.5f,.5f,(index % 2) * .5f, index < 2 ? .5f : 0);

        internal Material Surface(string key, int cell = -1)
        {
            if (surfaces.TryGetValue((key, cell), out var mat)) return mat;
            string asset = key == "Veil" ? "CycloneVeil" : key == "Arc" ? "SunbreakVfx" : key == "Wind" ? "StylizedWindRibbon" : "Island12Weather";
            mat = new Material(Resources.Load<Shader>("VFX/LumiWorld_" + asset))
                { name = "IS12 " + key, hideFlags = HideFlags.DontSave };
            if (key == "Veil")
                mat.SetTexture("_Streak", Resources.Load<Texture2D>("VFX/Textures/T_VFX_IS12_RainWindStreak"));
            else if (key == "Wind")
            {
                mat.SetTexture("_StreakTex", Resources.Load<Texture2D>("VFX/Textures/T_VFX_IS12_RainWindStreak"));
                mat.SetColor("_ColorCore", new Color(.93f,1,1));
                mat.SetColor("_ColorMid", new Color(.48f,.89f,1));
                mat.SetColor("_ColorEdge", new Color(.13f,.62f,.75f));
                mat.SetFloat("_SparkleStrength", .11f);
                mat.SetFloat("_Intensity", 1.16f);
            }
            else if (key != "Arc")
            {
                if (key == "Cracks") mat.SetFloat("_Dry", 1);
                else if (key == "StormWreck")
                {
                    mat.SetFloat("_Wreck", 1);
                    mat.SetFloat("_Depth", 1);
                    mat.renderQueue = 2450;
                }
                else if (key != "Bolt") mat.mainTexture = Resources.Load<Texture2D>("VFX/Textures/" + key);
                mat.SetVector("_Cell", Rect(cell));
                if (key == "Bolt" || (key == Sun && cell == 2) || key == "Kenney_spark_02") mat.renderQueue = 3017;
            }
            surfaces.Add((key,cell), mat);
            return mat;
        }

        internal void Dispose()
        {
            foreach (var mat in surfaces.Values) Object.Destroy(mat);
            foreach (var mesh in cloudShapes) if (mesh) Object.Destroy(mesh);
            Object.Destroy(Puff);
        }
    }

    internal abstract class Island12Effect
    {
        internal readonly Transform Root;
        internal readonly Island12WeatherVfxVisuals Fx;
        protected readonly Vector3[] Tops;
        protected readonly Vector3 Center;
        internal readonly float Radius;
        internal readonly List<Mesh> Meshes = new();
        internal float Age;
        internal float Fade = 1;
        internal Vector3 Right = Vector3.right, Away = Vector3.forward;
        internal Quaternion Facing = Quaternion.identity;
        internal MaterialPropertyBlock Block => Fx.Props;
        private Camera view;
        private readonly System.Random random = new();
        private readonly List<ParticleSystemRenderer> layers = new();
        private float remaining = -1;
        internal float Rand() => (float)random.NextDouble();
        internal int Pick(int n) => random.Next(n);
        protected static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        internal Vector3 Scatter(float radius)
        {
            float a = Rand() * 6.283f;
            return new Vector3(Mathf.Sin(a),0,Mathf.Cos(a)) * (radius * Mathf.Sqrt(Rand()));
        }

        protected Island12Effect(Transform parent, Island12WeatherVfxVisuals fx, string name, IReadOnlyList<GameObject> tiles)
        {
            Fx = fx;
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            Tops = new Vector3[tiles.Count];
            float high = float.MinValue;
            for (int i = 0; i < tiles.Count; i++)
            {
                Tops[i] = Island12WeatherVfxVisuals.Top(tiles[i]);
                Center += Tops[i];
                high = Mathf.Max(high, Tops[i].y);
            }
            Center = new Vector3(Center.x / tiles.Count, high, Center.z / tiles.Count);
            Root.position = Center;
            foreach (var p in Tops)
                Radius = Mathf.Max(Radius, new Vector2(p.x - Center.x, p.z - Center.z).magnitude + .89f);
        }

        internal bool Matches(List<GameObject> tiles)
        {
            if (tiles.Count != Tops.Length) return false;
            for (int i = 0; i < tiles.Count; i++)
                if (Tops[i] != Island12WeatherVfxVisuals.Top(tiles[i])) return false;
            return true;
        }

        internal void Dissolve() => remaining = .55f;
        internal bool Step(float dt)
        {
            if (!view || !view.isActiveAndEnabled) view = Camera.main;
            if (view)
            {
                Facing = view.transform.rotation;
                Right = Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized;
                Away = Vector3.Cross(Right, Vector3.up);
            }
            Age += dt;
            if (remaining >= 0)
            {
                remaining -= dt;
                if (remaining <= 0) return false;
                Fade = Ease(0,.55f,remaining);
            }
            if (!Animate(dt)) return false;
            if (Fade < 1)
            {
                Block.Clear();
                Block.SetFloat("_Fade", Fade);
                foreach (var r in layers) r.SetPropertyBlock(Block);
            }
            return true;
        }
        protected abstract bool Animate(float dt);

        internal void Dispose()
        {
            Root.gameObject.SetActive(false);
            Object.Destroy(Root.gameObject);
            foreach (var m in Meshes) Object.Destroy(m);
        }

        internal MeshRenderer Model(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            Island4WeatherVfxVisuals.Configure(r, mat);
            return r;
        }

        protected MeshRenderer Plane(string name, string texture, int cell = -1) =>
            Model(name, Island3VfxMeshFactory.GetImpactQuadMesh(), Fx.Surface(texture,cell));

        protected void Show(Renderer r, Vector3 p, Quaternion rotation, Vector3 size, Color tint, float opacity)
        {
            r.transform.SetPositionAndRotation(p, rotation);
            r.transform.localScale = size;
            tint.a *= Fade * opacity;
            Block.Clear();
            Block.SetColor("_Tint",tint);
            r.SetPropertyBlock(Block);
        }

        internal ParticleSystem Layer(string name, string texture, int cell, int max, bool flat = false, bool expand = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root,false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.startSpeed = 0;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var shape = ps.shape;
            shape.enabled = false;
            var emission = ps.emission;
            emission.enabled = false;
            var sizes = ps.sizeOverLifetime;
            sizes.enabled = true;
            sizes.size = new ParticleSystem.MinMaxCurve(1, expand ?
                AnimationCurve.EaseInOut(0,.12f,1,1) : AnimationCurve.Linear(0,.84f,1,1.09f));
            var colors = ps.colorOverLifetime;
            colors.enabled = true;
            var ramp = new Gradient();
            ramp.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,expand ? .08f : .19f),
                    new GradientAlphaKey(.85f,.54f),new GradientAlphaKey(0,1)});
            colors.color = ramp;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            Island4WeatherVfxVisuals.Configure(renderer,Fx.Surface(texture,cell));
            renderer.renderMode = flat ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            renderer.maxParticleSize = 1;
            layers.Add(renderer);
            ps.Play();
            return ps;
        }

        protected static void Emit(ParticleSystem ps, Vector3 p, Vector3 velocity, float life, float size, Color color, float roll = 0)
        {
            ps.Emit(new ParticleSystem.EmitParams { position = p, velocity = velocity, startLifetime = life,
                startSize = size, startColor = color, rotation = roll },1);
        }

        // One silhouette and one light direction. Only the cotton detail is billboarded.
        protected sealed class CloudBank
        {
            private readonly Island12Effect owner;
            private readonly MeshRenderer volume;
            private readonly MeshRenderer[] paint;
            private readonly Color top, shade, rim;
            private readonly bool thunder;
            private readonly bool cozy;

            internal CloudBank(Island12Effect owner, string kind, int layers, bool round)
            {
                this.owner = owner;
                cozy = kind == "Cozy";
                thunder = kind == "Monsoon";
                var palette = Resources.Load<Material>("VFX/Mat_VFX_IS12_" + kind + "Cloud25D");
                top = palette.GetColor("_TopColor");
                shade = palette.GetColor("_ShadowColor");
                rim = palette.GetColor("_RimColor");
                volume = owner.Model("Cloud body", owner.Fx.CloudShape(round),
                    Resources.Load<Material>("VFX/Mat_VFX_IS12_CozyCloudSmoothSDF"));
                paint = new MeshRenderer[layers];
                for (int i = 0; i < layers; i++)
                {
                    paint[i] = owner.Model("Cotton", owner.Fx.Puff, palette);
                    paint[i].sortingOrder = i == 0 ? 1 : 0;
                }
            }

            internal void Draw(Vector3 origin, float width, float height, float alpha, float lightning = 0, float strike = 0)
            {
                float t = owner.Age;
                float breath = Mathf.Sin(1.9f * t);
                float w = width * (1 + .018f * breath);
                float h = height * (1 + .045f * Mathf.Sin(t * 2.1f + .45f));
                var right = owner.Right;
                var center = origin + Vector3.up * (.07f * breath) + right * (.063f * Mathf.Sin(1.32f * t));
                var block = owner.Block;
                float opacity = alpha * owner.Fade;
                var pulse = new Color(.26f, .79f, 1, 0) * lightning;
                volume.transform.SetPositionAndRotation(center, Quaternion.LookRotation(owner.Away));
                volume.transform.localScale = new Vector3(.295f * w, .54f * h, .26f * h);
                block.Clear();
                block.SetVector("_TintAlpha", new Vector4(1, 1, 1, opacity));
                block.SetFloat("_OverallOpacity", .80f);
                block.SetFloat("_EdgeFadeStart", .04f);
                block.SetFloat("_EdgeFadeEnd", .56f);
                block.SetColor("_TopColor", top + pulse * .61f);
                block.SetColor("_ShadowColor", shade + pulse * .86f);
                block.SetColor("_RimColor", rim + pulse);
                block.SetFloat("_RimStrength", cozy ? .36f : .18f);
                volume.SetPropertyBlock(block);

                for (int i = 0; i < paint.Length; i++)
                {
                    // Keep shoulders tucked into the crown even when the bank is very wide.
                    float x = i == 0 ? 0 : (i % 2 == 0 ? 1 : -1) * (i <= 2 ? .263f : i <= 4 ? .158f : .322f);
                    float y = i == 0 ? .018f : i <= 2 ? .055f : i <= 4 ? .173f : .088f;
                    float drift = Mathf.Sin(t * 1.57f + i * 2.21f);
                    var tr = paint[i].transform;
                    tr.position = center + right * (w * (x + .018f * drift)) +
                        Vector3.up * (h * (y + .029f * drift)) - owner.Away * (.024f * h * i);
                    tr.localScale = new Vector3(w * (i == 0 ? 1.06f : i <= 2 ? .532f : .38f),
                        h * (i == 0 ? 1.57f : i <= 2 ? 1.04f : .78f), 1);
                    var tile = Island12WeatherVfxVisuals.Rect(i == 0 ? (cozy ? 3 : 0) : (i % 2 == 0 ? 3 : 1));
                    if (i % 2 == 0) tile.x *= -1;
                    float weight = i == 0 ? 1.03f : i <= 2 ? .94f : .68f;
                    block.Clear();
                    block.SetVector("_TileRect", tile);
                    block.SetVector("_TintAlpha", new Vector4(1, 1, 1, weight * opacity));
                    float spread = Mathf.Clamp01(1 - Mathf.Abs(x - strike) * 1.84f);
                    block.SetFloat("_FlashStrength", lightning * (.19f + .68f * spread * spread));
                    block.SetFloat("_InnerDetailStrength", .35f);
                    if (i != 0)
                    {
                        // Match the underside of the distant shoulders to the main bank.
                        block.SetColor("_TopColor", Color.Lerp(top, shade, thunder ? .47f : .24f));
                        block.SetFloat("_RimStrength", .12f);
                    }
                    if (thunder) block.SetColor("_ShadowColor", shade + pulse * .12f);
                    paint[i].SetPropertyBlock(block);
                }
            }
        }
    }
}

