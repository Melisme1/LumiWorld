using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    /// <summary>Immutable shared assets per manager. Imported meshes stay owned by Resources.</summary>
    internal sealed class Island4WeatherVfxVisuals
    {
        private readonly List<Material> materials = new();
        internal readonly Mesh Cloud = LoadMesh("HailCloud_3D");
        internal readonly Mesh Stone = LoadMesh("Hailstone_Small");
        internal readonly Mesh Shard = LoadMesh("IceShard_Small");
        internal readonly Mesh Cap = LoadMesh("FrozenRuins_Cap");
        internal readonly Material Gale, Blizzard, Storm, Billows, Ice, Ruin, Crack, Snow, Vapor, Trail;
        internal readonly MaterialPropertyBlock Props = new();

        private static Mesh LoadMesh(string name) =>
            Resources.Load<GameObject>("VFX/Meshes/Island4/IS4_VFX_" + name).GetComponentInChildren<MeshFilter>().sharedMesh;

        private Material Make(string shader)
        {
            var material = new Material(Resources.Load<Shader>("VFX/LumiWorld_" + shader));
            materials.Add(material);
            return material;
        }

        internal Island4WeatherVfxVisuals()
        {
            Gale = Wind(new Color32(244,250,255,255), new Color32(203,231,247,255), new Color32(94,146,184,255));
            Blizzard = Wind(new Color32(242,250,255,255), new Color32(191,226,247,255), new Color32(74,127,168,255));
            Storm = Make("StylizedStormCloud");
            Storm.SetTexture("_Billow", Resources.Load<Texture2D>("VFX/Textures/Kenney_smoke_07"));
            Billows = new Material(Storm) { renderQueue = (int)RenderQueue.Transparent + 16 };
            materials.Add(Billows);
            Billows.SetTexture("_Vapor", Resources.Load<Texture2D>("VFX/Textures/Kenney_smoke_08"));
            Billows.SetFloat("_Puffs", 1);
            Crack = Make("CryoImpactCrack");
            Ice = Surface(0);
            Ruin = Surface(1, "Kenney_spark_02");
            Snow = Surface(2, "T_VFX_IS4_SnowCrystalAtlas_2x2");
            Vapor = Surface(3, "Kenney_smoke_04");
            Trail = Surface(4, "T_VFX_IS4_SnowWindStreak");
            Trail.renderQueue = (int)RenderQueue.Transparent + 14;
        }

        private Material Surface(int mode, string texture = null)
        {
            var mat = Make("FrostWeather");
            mat.SetFloat("_Mode", mode);
            if (mode < 2)
            {
                mat.SetFloat("_Depth", 1);
                mat.renderQueue = (int)RenderQueue.Geometry + 1;
            }
            if (texture != null) mat.SetTexture("_MainTex", Resources.Load<Texture2D>("VFX/Textures/" + texture));
            return mat;
        }

        private Material Wind(Color core, Color mid, Color edge)
        {
            var mat = Make("StylizedWindRibbon");
            mat.renderQueue = (int)RenderQueue.Transparent + 16;
            mat.SetTexture("_StreakTex", Resources.Load<Texture2D>("VFX/Textures/T_VFX_IS4_SnowWindStreak"));
            mat.SetColor("_ColorCore", core);
            mat.SetColor("_ColorMid", mid);
            mat.SetColor("_ColorEdge", edge);
            mat.SetColor("_SandHoney", edge);
            mat.SetColor("_SandLight", mid);
            mat.SetColor("_SandSilk", core);
            mat.SetFloat("_Intensity", 1.01f);
            mat.SetFloat("_StreakScale", .74f);
            mat.SetFloat("_WaveAmp", .019f);
            mat.SetFloat("_SparkleStrength", .27f);
            return mat;
        }

        internal static Vector3 Top(GameObject tile)
        {
            var point = tile.transform.position;
            point.y = HexBiomeClusterConnector.GetTileHeightLevels(tile).topY;
            return point;
        }

        internal static void Configure(Renderer renderer, Material mat)
        {
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal MeshRenderer Model(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            Configure(renderer, mat);
            return renderer;
        }

        // Atlas indices are row-major from the top left. Pick once per flake, never flipbook across silhouettes.
        internal ParticleSystem Flakes(Transform root, string name, int frame, float radius,
            int count, float life, float size, float alpha, bool burst = false)
        {
            bool fog = frame < 0;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = !burst;
            main.playOnAwake = false;
            main.duration = life;
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(size * .48f, size);
            main.startLifetime = new ParticleSystem.MinMaxCurve(.72f * life, life);
            main.startRotation = new ParticleSystem.MinMaxCurve(-2.8f, 2.8f);
            main.maxParticles = burst ? count : Mathf.CeilToInt(count * life) + 2;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(-90, 0, 0);
            shape.radius = radius;
            shape.radiusThickness = burst ? 1 : .23f;
            var emission = ps.emission;
            emission.rateOverTime = burst ? 0 : count;
            if (burst) emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            if (!fog)
            {
                var sheet = ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = sheet.numTilesY = 2;
                sheet.frameOverTime = (frame + .1f) * .25f;
            }
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color32(175,217,243,255),0),
                    new GradientColorKey(Color.white,.6f) },
                new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(alpha,burst ? .11f : .24f),
                    new GradientAlphaKey(alpha * .85f,.64f), new GradientAlphaKey(0,1) });
            fade.color = gradient;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-.9f, .9f);
            var scale = ps.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, fog ? .53f : 1, 1, fog ? 1.42f : .65f));
            Configure(go.GetComponent<ParticleSystemRenderer>(), fog ? Vapor : Snow);
            return ps;
        }

        // Manual emission allows a moving source while retaining Unity's atlas, lifetime and spin modules.
        internal ParticleSystem DriftingSnow(Transform parent, string name, int frame, int budget,
            float size, float opacity, float life, float turbulence)
        {
            var ps = Flakes(parent, name, frame, .1f, budget, life, size, opacity);
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var main = ps.main;
            main.maxParticles = budget;
            var spin = ps.rotationOverLifetime;
            spin.z = new ParticleSystem.MinMaxCurve(-2.6f, 2.6f);
            if (frame == 0 || frame == 1)
            {
                main.startRotation3D = true;
                spin.separateAxes = true;
                spin.x = new ParticleSystem.MinMaxCurve(-3.2f, 3.2f);
                spin.y = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);
            }
            var noise = ps.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            noise.strength = turbulence;
            noise.frequency = .67f;
            noise.scrollSpeed = .39f;
            noise.damping = false;
            noise.rotationAmount = .38f;
            return ps;
        }

        internal void Dispose()
        {
            foreach (var mat in materials) Object.Destroy(mat);
            materials.Clear();
        }
    }

    /// <summary>Build once per distinct terrain footprint. The paired Started/Changed callbacks share one build.</summary>
    internal abstract class FrostWeatherCluster
    {
        protected readonly Island4WeatherVfxVisuals Fx;
        protected readonly Transform Root;
        protected readonly List<Vector3> Points = new();
        protected Vector3 Center;
        protected HexCoordinates Origin;
        protected float Age;
        private readonly List<Mesh> geometry = new();

        protected FrostWeatherCluster(Transform parent, Island4WeatherVfxVisuals fx, string name)
        {
            Fx = fx;
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
        }

        internal void SyncTiles(List<GameObject> tiles, HexCoordinates origin)
        {
            bool dirty = tiles.Count != Points.Count || !Origin.Equals(origin);
            Vector3 sum = Vector3.zero;
            float highest = float.MinValue;
            for (int i = 0; i < tiles.Count; i++)
            {
                var top = Island4WeatherVfxVisuals.Top(tiles[i]);
                if (i == Points.Count) Points.Add(top);
                else if (Points[i] != top) { Points[i] = top; dirty = true; }
                sum += top;
                highest = Mathf.Max(highest, top.y);
            }
            if (Points.Count > tiles.Count) Points.RemoveRange(tiles.Count, Points.Count - tiles.Count);
            Origin = origin;
            if (!RefreshCoverage() && !dirty) return;
            Center = sum / Points.Count;
            Center.y = highest;
            ReleaseGeometry();
            foreach (Transform child in Root)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
            Root.position = Center;
            Build();
        }

        protected virtual bool RefreshCoverage() => false;
        protected abstract void Build();
        internal virtual void Tick(float dt) { }

        protected Mesh OwnedMesh(string name)
        {
            var mesh = new Mesh { name = name };
            geometry.Add(mesh);
            return mesh;
        }

        protected float Terrace(Vector3 p)
        {
            float offset = 0, total = 0;
            foreach (var point in Points)
            {
                var d = Center + p - point;
                float w = 1 / (.83f + d.x * d.x + d.z * d.z);
                w *= w;
                offset += w * (point.y - Center.y);
                total += w;
            }
            return offset / total;
        }

        private void ReleaseGeometry()
        {
            foreach (var mesh in geometry) Object.Destroy(mesh);
            geometry.Clear();
        }

        internal void Dispose()
        {
            ReleaseGeometry();
            if (Root == null) return;
            Root.gameObject.SetActive(false);
            Object.Destroy(Root.gameObject);
        }
    }

    // A strand is a moving section of a longer air path. Each sample follows the one
    // ahead of it, so the tail continues around a bend after the head has passed.
    internal sealed class SnowStrand
    {
        private const int Steps = 64;
        private const int Across = 4;
        private readonly Vector3[] vertices = new Vector3[(Across + 1) * (Steps + 1)];
        private readonly Vector3[] line = new Vector3[Steps + 1];
        private readonly float[] envelope = new float[Steps + 1];
        private readonly Mesh mesh;
        private readonly Vector3[] path;
        private readonly bool closed;
        private readonly float width, length, phase, speed;

        internal SnowStrand(Mesh target, Vector3[] route, bool loop, float span,
            float thickness, float offset, float rate, float opacity)
        {
            mesh = target;
            path = route;
            closed = loop;
            width = thickness;
            length = span;
            speed = rate;
            phase = offset;
            var uv = new Vector2[vertices.Length];
            var colors = new Color[vertices.Length];
            var normals = new Vector3[vertices.Length];
            var indices = new int[Steps * Across * 6];
            for (int i = 0; i <= Steps; i++)
            {
                float t = i / (float)Steps;
                for (int j = 0; j <= Across; j++)
                {
                    int k = (Across + 1) * i + j;
                    float v = j / (float)Across;
                    uv[k] = new Vector2(t, v);
                    colors[k] = new Color(1, 1, 1, opacity * Mathf.Clamp01(Mathf.Min(v, 1 - v) * 4));
                    normals[k] = Vector3.up;
                    if (i == Steps || j == Across) continue;
                    int index = (i * Across + j) * 6;
                    indices[index] = k;
                    indices[index+1] = indices[index+4] = k+1;
                    indices[index+2] = indices[index+3] = k+Across+1;
                    indices[index+5] = k+Across+2;
                }
            }
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.colors = colors;
            mesh.normals = normals;
            mesh.triangles = indices;
        }

        // Sample the moving centreline rather than emitting uniformly around each tile.
        internal bool TryLift(float fraction, out Vector3 position, out float runway)
        {
            int index = Mathf.Clamp(Mathf.RoundToInt(fraction * Steps), 1, Steps - 1);
            position = line[index];
            runway = closed ? float.PositiveInfinity : Vector3.Distance(position, path[path.Length - 1]);
            return envelope[index] > .055f && runway > .7f;
        }

        internal void Move(float age)
        {
            float time = age * speed + phase + .031f * Mathf.Sin(age * 2.15f + phase * 5);
            float head = closed ? time : (time % 1) * (1 + length);
            float breath = .89f + .11f * Mathf.Sin(3.3f * age + phase * 21);
            for (int i = 0; i <= Steps; i++)
            {
                float u = i / (float)Steps;
                float s = head - length * (1 - u);
                float t = closed ? s - Mathf.Floor(s) : Mathf.Clamp01(s);
                float sample = t * (path.Length - 1);
                int k = Mathf.Min((int)sample, path.Length - 2);
                var p = Vector3.LerpUnclamped(path[k], path[k+1], sample - k);
                float edge = closed ? 1 : Mathf.SmoothStep(0, 1, Mathf.Min(t, 1 - t) * 6);
                float roll = 6.283185f * (time - 1.35f * s + phase);
                p.y += .085f * Mathf.Sin(roll) + .06f * Mathf.Sin(roll * 1.83f + age * 1.24f);
                line[i] = p;
                envelope[i] = edge * width * breath * (.19f + .81f * Mathf.Sin(u * Mathf.PI)) * .5f;
            }
            for (int i = 0; i <= Steps; i++)
            {
                var tangent = line[Mathf.Min(Steps, i + 1)] - line[Mathf.Max(0, i - 1)];
                var side = Vector3.Cross(Vector3.up, tangent).normalized;
                float bank = Mathf.Sin(age * 1.35f + phase * 15 + i * .066f);
                var across = (side + Vector3.up * (.28f * bank)) * envelope[i];
                float curl = .12f * Mathf.Sin(phase * 6.3f + age * 1.7f - i * .055f);
                var center = line[i] + side * curl;
                for (int j = 0; j <= Across; j++)
                    vertices[i * (Across + 1) + j] = center + across * (2f * j / Across - 1);
            }
            mesh.SetVertices(vertices);
        }
    }

    internal abstract class SnowWindCluster : FrostWeatherCluster
    {
        private readonly List<SnowStrand> strands = new();
        protected static readonly Vector3 Wind = new Vector3(.965f, 0, -.26f).normalized;
        private readonly System.Random random = new();
        private float driftBudget;
        private ParticleSystem powder, flakes, glitter;
        private bool swirling;

        private float Next() => (float)random.NextDouble();

        private void SnowLayer(ParticleSystem ps)
        {
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(ps,
                yMin: -.32f, yMax: .21f, orbitalYMin: swirling ? 1.07f : 0,
                orbitalYMax: swirling ? 1.57f : 0, radialMin: -.12f, radialMax: .18f);
            ps.Play();
        }

        private void LiftSnow(float dt)
        {
            // A shared gust front releases small groups. Larger flakes tumble out of the
            // moving air sooner, while fine suspended snow traces its direction.
            float gust = Mathf.PerlinNoise(Age * 1.28f, 4.7f);
            driftBudget += Mathf.Min(dt, .1f) * (swirling ? 62 : 77) * (.41f + 1.32f * gust);
            while (driftBudget >= 1)
            {
                driftBudget--;
                var strand = strands[random.Next(strands.Count)];
                float fraction = .18f + .66f * Next();
                if (!strand.TryLift(fraction, out var center, out float runway)) continue;
                float lift = Next() * 1.19f - .35f;
                float speed = (2.65f + 1.32f * gust) * (.86f + Next() * .31f);
                var velocity = swirling ? Vector3.zero : Wind * speed;
                int count = random.Next(2, 6);
                for (int i = 0; i < count; i++)
                {
                    float kind = Next();
                    var ps = kind < .55f ? powder : kind < .87f ? flakes : glitter;
                    var jitter = new Vector3(Next() - .5f, Next() - .5f, Next() - .5f);
                    float life = (swirling ? 1.04f : .61f) * (.62f + .68f * Next());
                    life = Mathf.Min(life, runway / (speed + .3f));
                    float size = Next();
                    float peak = ps == glitter ? .37f : ps == flakes ? .31f : .36f;
                    var particle = new ParticleSystem.EmitParams
                    {
                        position = center + jitter * .44f,
                        velocity = velocity + jitter * .78f + Vector3.up * (lift - .48f * kind),
                        startLifetime = life,
                        startSize = peak * (.32f + .76f * size * size),
                        rotation3D = new Vector3(Next() * 82 - 41, Next() * 55 - 27, 360 * Next())
                    };
                    ps.Emit(particle, 1);
                }
            }
        }


        protected SnowWindCluster(Transform parent, Island4WeatherVfxVisuals fx, string name)
            : base(parent, fx, name) { }

        protected sealed override void Build()
        {
            strands.Clear();
            BuildWind();
            powder = Fx.DriftingSnow(Root, "Powder", 0, 250, .20f, .83f, 1.3f, .16f);
            flakes = Fx.DriftingSnow(Root, "Flakes", 1, 120, .235f, .93f, 1.3f, .23f);
            glitter = Fx.DriftingSnow(Root, "Glints", 3, 48, .29f, .98f, .86f, .17f);
            SnowLayer(powder);
            SnowLayer(flakes);
            SnowLayer(glitter);
            Tick(0);
        }

        protected abstract void BuildWind();

        protected void Stream(Vector3[] path, bool orbit, float length, float width, float phase,
            float speed, float opacity)
        {
            swirling = orbit;
            var mesh = OwnedMesh("Frostveil_SnowStrand");
            strands.Add(new SnowStrand(mesh, path, orbit, length, width, phase, speed, opacity));
            var renderer = Fx.Model(Root, "SnowSilk", mesh, orbit ? Fx.Blizzard : Fx.Gale);
            Fx.Props.Clear();
            // Alternate broad diffuse wakes and fine textured filaments.
            if (strands.Count % 2 == 0) Fx.Props.SetFloat("_StormLayer", 2);
            Fx.Props.SetFloat("_PhaseOffset", phase * 8);
            Fx.Props.SetFloat("_ScrollSpeed", .22f + speed * .36f);
            Fx.Props.SetFloat("_StreakScale", .4f + phase * .18f);
            renderer.SetPropertyBlock(Fx.Props);
        }

        internal override void Tick(float dt)
        {
            Age += dt;
            foreach (var strand in strands) strand.Move(Age);
            LiftSnow(dt);
        }
    }

    internal sealed class FrostGaleClusterVfx : SnowWindCluster
    {
        internal FrostGaleClusterVfx(Transform parent, Island4WeatherVfxVisuals fx)
            : base(parent, fx, "FrostGale") { }

        protected override void BuildWind()
        {
            var wind = Wind;
            var side = Vector3.Cross(wind, Vector3.up);
            float lo = 0, hi = 0;
            foreach (var point in Points)
            {
                float cross = Vector3.Dot(point - Center, side);
                lo = Mathf.Min(lo, cross);
                hi = Mathf.Max(hi, cross);
            }

            void Gust(float lane, float bend, float lift, float width, float phase, float speed)
            {
                float cross = Mathf.Lerp(lo - .63f, hi + .63f, lane);
                float left = float.MaxValue, right = float.MinValue;
                foreach (var point in Points)
                {
                    float d = Mathf.Abs(Vector3.Dot(point - Center, side) - cross);
                    if (d > 1.49f) continue;
                    float span = Mathf.Sqrt(1.5f * 1.5f - d * d);
                    float along = Vector3.Dot(point - Center, wind);
                    left = Mathf.Min(left, along - span);
                    right = Mathf.Max(right, along + span);
                }
                if (left >= right) return;
                var path = new Vector3[65];
                for (int j = 0; j < path.Length; j++)
                {
                    float t = j / (path.Length - 1f);
                    float arc = 4 * t * (1 - t);
                    float sway = bend * arc * (1.7f * t - .65f) + .31f * (t - .5f);
                    var p = wind * Mathf.Lerp(left, right, t) + side * (cross + sway);
                    p.y = Terrace(p) * .61f + .25f + lift * (.32f + .68f * arc)
                        + bend * .19f * Mathf.SmoothStep(0, 1, t);
                    path[j] = p;
                }
                Stream(path, false, .56f + .31f * lift, width * 1.22f, phase, speed, .84f);
            }
            Gust(.06f, .67f, .39f, .83f, .09f, .51f);
            Gust(.25f, -.93f, .61f, 1.02f, .43f, .56f);
            Gust(.37f, .69f, .78f, .58f, .77f, .47f);
            Gust(.49f, -1.03f, .37f, 1.28f, .24f, .58f);
            Gust(.59f, .47f, .72f, .89f, .59f, .45f);
            Gust(.75f, 1.08f, .55f, 1.17f, .86f, .52f);
            Gust(.94f, -.68f, .44f, .84f, .36f, .62f);

            foreach (var top in Points)
            {
                var dust = Fx.Flakes(Root, "Spindrift", -1, .48f, 7, .89f, 1.13f, .33f);
                dust.transform.position = top - wind * .85f + Vector3.up * .095f;
                Island3VfxMeshFactory.ConfigureVelocityOverLifetime(dust, 1.82f, 2.87f, -.08f, .39f, -.85f, -.43f);
                dust.Play();
            }
        }
    }

    internal sealed class BlizzardClusterVfx : SnowWindCluster
    {
        internal BlizzardClusterVfx(Transform parent, Island4WeatherVfxVisuals fx)
            : base(parent, fx, "Blizzard") { }

        protected override void BuildWind()
        {
            // Fit one continuous oval to the cluster. Keep the inner eye free of high strands.
            float rx = 0, rz = 0;
            foreach (var point in Points)
            {
                var delta = point - Center;
                rx = Mathf.Max(rx, Mathf.Abs(delta.x) + .83f);
                rz = Mathf.Max(rz, Mathf.Abs(delta.z) + .93f);
            }
            float mean = (rx + rz) * .5f;
            rx = Mathf.Lerp(rx, mean, .24f);
            rz = Mathf.Lerp(rz, mean, .24f);
            for (int i = 0; i < 7; i++)
            {
                float layer = (i * 3 % 7) / 6f;
                var path = new Vector3[129];
                for (int j = 0; j < path.Length; j++)
                {
                    float a = 2 * Mathf.PI * j / (path.Length - 1);
                    float lift = .5f + .5f * Mathf.Cos(a + i * .78f);
                    float r = .88f + layer * .17f + .06f * Mathf.Sin(a * 2 + i * .53f);
                    var p = new Vector3(rx * r * Mathf.Cos(a), 0, -rz * r * Mathf.Sin(a));
                    p.y = Terrace(p) * Mathf.Lerp(.72f, .26f, layer)
                        + .22f + layer * 1.26f + lift * (.32f + layer * .22f);
                    path[j] = p;
                }
                Stream(path, true, .31f + .14f * (1 - layer), i % 3 == 0 ? 1.45f : .91f,
                    i / 7f, .185f + .058f * layer, .69f + .13f * layer);
            }
            var mist = Fx.Flakes(Root, "SnowOrbit", -1, 1, 38, 1.68f, 1.53f, .31f);
            mist.transform.localPosition = Vector3.up * .12f;
            mist.transform.localScale = new Vector3(rx, 1, rz);
            var main = mist.main;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(mist, yMin: -.09f, yMax: .35f,
                orbitalYMin: .89f, orbitalYMax: 1.41f, radialMin: -.06f, radialMax: .18f);
            mist.Play();
        }
    }

    internal sealed class HailstormClusterVfx : FrostWeatherCluster
    {
        private sealed class TargetCrackSlot
        {
            internal MeshRenderer Crack;
            internal ParticleSystem Puff;
            internal float SleetBudget;
            internal Transform Stone, Shard;
            internal readonly Transform[] Pellets = new Transform[3];
            internal LineRenderer StoneTrail, ShardTrail;
            internal readonly Transform[] Chips = new Transform[6];
            internal float Flash, ImpactAge = 1, ImpactSeed;
            internal int Volley = -1;
            internal bool Hit;
        }

        private readonly List<TargetCrackSlot> slots = new();
        private MeshRenderer cloud, billows;
        private readonly System.Random random = new();
        private ParticleSystem sleet, grains;
        private Camera view;
        private float cloudHeight;
        private float Next() => (float)random.NextDouble();
        private const float Period = .79f;

        internal HailstormClusterVfx(Transform parent, Island4WeatherVfxVisuals fx)
            : base(parent, fx, "Hailstorm") { }

        protected override void Build()
        {
            slots.Clear();
            Age = 0;
            cloud = Fx.Model(Root, "HailCloud", Fx.Cloud, Fx.Storm);
            sleet = Fx.DriftingSnow(Root, "Sleet", 2, Points.Count * 32, .43f, .98f, .73f, .054f);
            grains = Fx.DriftingSnow(Root, "Graupel", 1, Points.Count * 28, .216f, .97f, .72f, .091f);
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(sleet);
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(grains);
            var spin = sleet.rotationOverLifetime;
            spin.z = new ParticleSystem.MinMaxCurve(-.3f, .3f);
            sleet.Play();
            grains.Play();
            foreach (var top in Points)
            {
                var slot = new TargetCrackSlot();
                slots.Add(slot);
                var crack = Fx.Model(Root, "CryoImpact", Island3VfxMeshFactory.GetImpactQuadMesh(), Fx.Crack);
                slot.Crack = crack;
                crack.transform.position = top + Vector3.up * .038f;
                crack.enabled = false;
                slot.Puff = Fx.Flakes(crack.transform, "IcePuff", -1, .21f, 10, .63f, .82f, .69f, true);
                Island3VfxMeshFactory.ConfigureVelocityOverLifetime(slot.Puff, yMin: .36f, yMax: 1.35f,
                    radialMin: .23f, radialMax: .96f);
                slot.Stone = Projectile(Fx.Stone, "Hailstone", out slot.StoneTrail);
                slot.Shard = Projectile(Fx.Shard, "IceShard", out slot.ShardTrail);
                for (int j = 0; j < slot.Pellets.Length; j++)
                {
                    var pellet = Fx.Model(Root, "Pellet", j == 1 ? Fx.Shard : Fx.Stone, Fx.Ice);
                    slot.Pellets[j] = pellet.transform;
                    pellet.gameObject.SetActive(false);
                }
                for (int i = 0; i < slot.Chips.Length; i++)
                {
                    var chip = Fx.Model(crack.transform, "IceChip", i % 2 == 0 ? Fx.Shard : Fx.Stone, Fx.Ice);
                    chip.gameObject.SetActive(false);
                    slot.Chips[i] = chip.transform;
                }
            }
            BuildBillows();
            Tick(0);
        }

        private readonly List<Vector3> footprint = new();
        private readonly List<Vector3> pending = new();
        private HexWorldGenerator world;

        protected override bool RefreshCoverage()
        {
            // Cover the originating habitat, plus any separately selected targets. Only the
            // disaster's own slots emit hail or receive an impact.
            pending.Clear();
            pending.AddRange(Points);
            if (HabitatRuntimeManager.TryGetActive(out var habitats))
            {
                var habitat = habitats.FindHabitatByHex(Origin);
                if (habitat != null && habitat.IsFormedBiome)
                {
                    if (world == null) world = Object.FindAnyObjectByType<HexWorldGenerator>();
                    foreach (var member in habitat.members)
                    {
                        if (member == null || world == null ||
                            !world.MapTiles.TryGetValue(member.hex, out var tile) || tile == null) continue;
                        var top = Island4WeatherVfxVisuals.Top(tile);
                        if (!pending.Contains(top)) pending.Add(top);
                    }
                }
            }

            bool changed = footprint.Count != pending.Count;
            for (int i = 0; !changed && i < pending.Count; i++)
                changed = footprint[i] != pending[i];
            if (!changed) return false;
            footprint.Clear();
            footprint.AddRange(pending);
            return true;
        }

        private void BuildBillows()
        {
            var bounds = new Bounds(Center, Vector3.zero);
            foreach (var top in footprint) bounds.Encapsulate(top);
            cloudHeight = bounds.max.y - Center.y + 3.97f;
            cloud.transform.localScale = new Vector3(Mathf.Max(1, bounds.extents.x / 1.46f),
                .63f, Mathf.Max(1, bounds.extents.z / 1.13f));
            const int layers = 7;
            int count = layers * footprint.Count;
            var centers = new Vector3[count * 4];
            var uv = new Vector2[centers.Length];
            var data = new Vector2[centers.Length];
            var indices = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                int layer = i / footprint.Count;
                float band = layer / (layers - 1f);
                float a = i * 2.4f + layer * .93f;
                float radius = layer == 6 ? .11f : .82f - .39f * band;
                var offset = footprint[i % footprint.Count] - Center;
                // Pull the upper bank inward so neighbouring puffs merge over patchy terrain.
                if (layer >= 4) offset *= .78f;
                var center = new Vector3(offset.x + radius * Mathf.Cos(a),
                    .03f + band * .75f + .14f * Mathf.Sin(i * 2.31f), offset.z + radius * Mathf.Sin(a));
                int k = i * 4;
                for (int corner = 0; corner < 4; corner++)
                {
                    centers[k + corner] = center;
                    uv[k + corner] = new Vector2(corner % 2, corner / 2);
                    data[k + corner] = new Vector2(2.14f + .31f * Mathf.Cos(i * 4.2f) + .32f * band, i * 1.81f);
                }
                int j = i * 6;
                indices[j] = k;
                indices[j+1] = indices[j+4] = k+2;
                indices[j+2] = indices[j+3] = k+1;
                indices[j+5] = k+3;
            }
            var mesh = OwnedMesh("Frostveil_CloudBillows");
            mesh.vertices = centers;
            mesh.uv = uv;
            mesh.uv2 = data;
            mesh.triangles = indices;
            var cloudBounds = mesh.bounds;
            cloudBounds.Expand(4f);
            mesh.bounds = cloudBounds;
            billows = Fx.Model(Root, "CloudBillows", mesh, Fx.Billows);
        }

        private void Spray(TargetCrackSlot slot, Vector3 start, Vector3 target, float rate, float dt)
        {
            // Independent launch times prevent a whole sheet of sleet from crossing at once.
            slot.SleetBudget += Mathf.Min(dt, .1f) * rate;
            while (slot.SleetBudget >= 1)
            {
                slot.SleetBudget--;
                var spread = new Vector3(Next() - .5f, 0, Next() - .5f);
                float duration = .44f + .24f * Next();
                var from = start + spread * 1.56f + Vector3.up * (.24f * Next());
                var to = target + spread * 1.17f;
                bool needle = Next() < .49f;
                var particle = new ParticleSystem.EmitParams
                {
                    position = from - Root.position,
                    velocity = (to - from) / duration,
                    startLifetime = duration,
                    rotation = needle ? 18f + 17f * Next() : 360f * Next()
                };
                (needle ? sleet : grains).Emit(particle, 1);
            }
        }

        private Transform Projectile(Mesh mesh, string name, out LineRenderer trail)
        {
            var body = Fx.Model(Root, name, mesh, Fx.Ice);
            trail = new GameObject("ColdWake").AddComponent<LineRenderer>();
            trail.transform.SetParent(body.transform, false);
            trail.useWorldSpace = true;
            trail.positionCount = 2;
            trail.startWidth = .235f;
            trail.endWidth = .012f;
            Island4WeatherVfxVisuals.Configure(trail, Fx.Trail);
            body.gameObject.SetActive(false);
            return body.transform;
        }

        private static void Fly(Transform body, LineRenderer trail, Vector3 start, Vector3 target,
            float t, float seed, bool shard)
        {
            bool flying = t >= 0 && t < 1;
            if (body.gameObject.activeSelf != flying) body.gameObject.SetActive(flying);
            if (!flying) return;
            float progress = t * (.61f + .39f * t);
            body.position = Vector3.Lerp(start, target, progress);
            body.localScale = Vector3.one * (1 + (shard ? .07f : .15f) * Mathf.Sin(seed));
            body.rotation = shard
                ? Quaternion.FromToRotation(Vector3.up, start - target) * Quaternion.Euler(0, seed * 78 + t * 290, 0)
                : Quaternion.Euler(210 * t, seed * 53, 270 * t);
            if (trail == null) return;
            trail.SetPosition(0, body.position);
            trail.SetPosition(1, Vector3.MoveTowards(body.position, start, .69f + .49f * t));
        }

        internal override void Tick(float dt)
        {
            Age += dt;
            if (view == null || !view.isActiveAndEnabled) view = Camera.main;
            var right = view != null ? Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized : Vector3.right;
            var cross = Vector3.Cross(Vector3.up, right);
            var wind = .37f + .045f * Mathf.Sin(Age * 2.4f);
            cloud.transform.localPosition = Vector3.up * (cloudHeight + .074f * Mathf.Sin(Age * 1.8f)) + right * .57f;
            billows.transform.localPosition = cloud.transform.localPosition;
            float phase = Age % Period;
            var props = Fx.Props;
            props.Clear();
            props.SetFloat("_Flash", .74f * Mathf.Exp(-phase * 6) + .53f * Mathf.Exp(-Mathf.Abs(phase - .25f) * 14));
            props.SetVector("_Upwind", right);
            cloud.SetPropertyBlock(props);
            billows.SetPropertyBlock(props);
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                float elapsed = Age - .07f - i * .42f / slots.Count;
                if (elapsed < 0) continue;
                int volley = Mathf.FloorToInt(elapsed / Period);
                float time = elapsed - volley * Period;
                float seed = volley * 4.71f + i * 2.4f;
                var target = slot.Crack.transform.position;
                float drop = cloud.transform.position.y - target.y;
                var start = target + (Vector3.up + right * wind) * drop;
                float surge = Mathf.PerlinNoise(Age * 1.58f, i * .44f);
                Spray(slot, start, target, 22 + 55 * surge, dt);
                if (slot.Volley != volley)
                {
                    slot.Volley = volley;
                    slot.Hit = false;
                }
                Fly(slot.Stone, slot.StoneTrail, start, target, time / .54f, seed, false);
                Fly(slot.Shard, slot.ShardTrail, start + cross * .37f, target + cross * .19f,
                    (time - .19f) / .49f, seed + 1, true);

                // A second, staggered shower bridges the pauses between the two bright leads.
                for (int j = 0; j < slot.Pellets.Length; j++)
                {
                    float local = elapsed - .12f - j * .21f;
                    if (local < 0) continue;
                    float id = Mathf.Floor(local / Period) * 2.37f + j * 2.1f + i;
                    float u = local % Period / (.51f + .07f * Mathf.Sin(id));
                    Vector3 spread = cross * Mathf.Sin(id) + right * Mathf.Cos(id);
                    Fly(slot.Pellets[j], null, start + spread * .47f,
                        target + spread * (.35f + .12f * j), u, id, j == 1);
                }

                slot.Flash = Mathf.MoveTowards(slot.Flash, 0, dt * 3.3f);
                slot.ImpactAge += dt;
                if (time >= .54f && !slot.Hit)
                {
                    slot.Hit = true;
                    slot.Flash = 1;
                    slot.ImpactAge = 0;
                    slot.ImpactSeed = seed;
                    slot.Crack.enabled = true;
                    slot.Puff.Play();
                    foreach (var chip in slot.Chips) chip.gameObject.SetActive(true);
                }
                if (!slot.Crack.enabled) continue;
                props.Clear();
                props.SetFloat("_Flash", slot.Flash);
                props.SetFloat("_Seed", 1.7f * i);
                slot.Crack.SetPropertyBlock(props);
                Bounce(slot, slot.ImpactSeed);
            }
        }

        private static void Bounce(TargetCrackSlot slot, float seed)
        {
            for (int j = 0; j < slot.Chips.Length; j++)
            {
                var chip = slot.Chips[j];
                if (!chip.gameObject.activeSelf) continue;
                float t = slot.ImpactAge / (.37f + .034f * j);
                if (t >= 1)
                {
                    chip.gameObject.SetActive(false);
                    continue;
                }
                float angle = j * 1.0472f + seed;
                float arc = t < .68f ? t / .68f : (t - .68f) / .32f;
                float y = 4 * arc * (1 - arc) * (t < .68f ? .22f + .025f * j : .072f);
                float radius = .07f + (.48f + .046f * j) * t;
                chip.localPosition = new Vector3(radius * Mathf.Cos(angle), .036f + y, radius * Mathf.Sin(angle));
                chip.localRotation = Quaternion.Euler(t * 315, j * 75, t * 240);
                chip.localScale = Vector3.one * ((j % 2 == 0 ? .28f : .43f) * Mathf.Clamp01((1 - t) * 5));
            }
        }
    }
}
