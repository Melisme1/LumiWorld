using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    /// <summary>Shared render resources for one Frostveil manager. Particle colours are supplied in sRGB.</summary>
    internal sealed class Island4FrostVfxVisuals
    {
        // Order matches LumiWorld_FrostveilVfx.shader.
        internal enum Layer { Chill, Shield, Melt, Pulse, Mist, Shard, Snow, Ember,
            HeatRay, Flare, Fissure, VaporRing, Steam }

        private static readonly int LayerId = Shader.PropertyToID("_Layer");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int WaveId = Shader.PropertyToID("_Wave");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly Color Blue = new Color32(143, 227, 255, 255);
        private static readonly Color Ice = new Color32(214, 244, 255, 255);
        private static readonly Color Amber = new Color32(255, 184, 77, 255);
        private static readonly Color Honey = new Color32(255, 228, 160, 255);

        private readonly MaterialPropertyBlock properties = new();
        private readonly Material frost;
        private readonly Material silk;
        private readonly Mesh ribbon;

        internal Island4FrostVfxVisuals(Shader shader)
        {
            frost = new Material(shader) { name = "Frostveil Light" };
            // Kenney Particle Pack 1.1, CC0 (https://kenney.nl/assets/particle-pack).
            frost.SetTexture("_Trace", Resources.Load<Texture2D>("VFX/Textures/Kenney_trace_01"));
            frost.SetTexture("_Flare", Resources.Load<Texture2D>("VFX/Textures/Kenney_flare_01"));
            frost.SetTexture("_Spark", Resources.Load<Texture2D>("VFX/Textures/Kenney_spark_02"));
            frost.SetTexture("_Cloud", Resources.Load<Texture2D>("VFX/Textures/Kenney_smoke_04"));
            frost.SetTexture("_Plume", Resources.Load<Texture2D>("VFX/Textures/Kenney_smoke_10"));
            var wind = Resources.Load<Material>("VFX/Mat_VFX_WindSweepRibbon");
            if (wind == null || !wind.shader.isSupported) return;
            silk = new Material(wind) { name = "Hearth Silk", renderQueue = (int)RenderQueue.Transparent + 19 };
            silk.SetColor("_ColorCore", Honey);
            silk.SetColor("_ColorMid", Amber);
            silk.SetColor("_ColorEdge", new Color32(230, 99, 32, 255));
            silk.SetFloat("_Intensity", 1.02f);
            silk.SetFloat("_SparkleStrength", .12f);
            ribbon = Island3VfxMeshFactory.BuildHelixRibbonMesh(84, 5.65f, .28f, 1.01f,
                .075f, .91f, .06f, .39f, .45f, .08f);
        }

        internal void Release()
        {
            Object.Destroy(frost);
            if (silk != null) Object.Destroy(silk);
            if (ribbon != null) Object.Destroy(ribbon);
        }

        private static void Configure(Renderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Paint(Renderer renderer, Layer layer, float opacity, Vector4 wave = default)
        {
            properties.Clear();
            properties.SetFloat(LayerId, (float)layer);
            properties.SetFloat(OpacityId, opacity);
            properties.SetVector(WaveId, wave);
            renderer.SetPropertyBlock(properties);
        }

        internal MeshRenderer Ground(Transform root)
        {
            var go = new GameObject("Ground");
            go.transform.SetParent(root, false);
            go.transform.localScale = Vector3.one * HexMetrics.OuterRadius;
            go.AddComponent<MeshFilter>().sharedMesh = Island3VfxMeshFactory.GetImpactQuadMesh();
            var renderer = go.AddComponent<MeshRenderer>();
            Configure(renderer, frost);
            return renderer;
        }

        // Render-only copy. The original obstacle and its colliders are removed by gameplay.
        internal MeshRenderer IceShell(Transform root, Transform source)
        {
            if (source == null || !source.TryGetComponent<MeshFilter>(out var filter)
                || !source.TryGetComponent<MeshRenderer>(out var model) || filter.sharedMesh == null)
                return null;
            var shell = new GameObject("ThawingIce");
            shell.transform.SetParent(root, false);
            shell.transform.SetPositionAndRotation(source.position, source.rotation);
            shell.transform.localScale = source.lossyScale;
            shell.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var cracks = shell.AddComponent<MeshRenderer>();
            Configure(cracks, frost);
            var body = new GameObject("Ice");
            body.transform.SetParent(shell.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            Configure(body.AddComponent<MeshRenderer>(), model.sharedMaterial);
            return cracks;
        }

        internal LineRenderer HeatRay(Transform root)
        {
            var beam = new GameObject("HeatRay").AddComponent<LineRenderer>();
            beam.transform.SetParent(root, false);
            Configure(beam, frost);
            beam.alignment = LineAlignment.View;
            beam.useWorldSpace = false;
            beam.textureMode = LineTextureMode.Stretch;
            beam.positionCount = 2;
            beam.SetPosition(1, Vector3.up * 7.5f);

            var motes = Particles(root, Layer.Ember, .43f, false, 48, .194f, .74f, Amber, Honey);
            motes.transform.localPosition = Vector3.up * 4.35f;
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(motes, yMin: -9.3f, yMax: -5.8f,
                orbitalYMin: 1.8f, orbitalYMax: 4f);
            motes.Play();
            return beam;
        }

        internal void AnimateRay(LineRenderer beam, MeshRenderer flare, float tip, float age,
            float size, float opacity)
        {
            beam.enabled = flare.enabled = opacity > 0f;
            if (!beam.enabled) return;
            beam.SetPosition(0, Vector3.up * tip);
            beam.widthMultiplier = .96f * size;
            Paint(beam, Layer.HeatRay, opacity, new Vector4(0, 0, 0, age));
            flare.transform.localPosition = Vector3.up * tip;
            flare.transform.localScale = Vector3.one * (1.12f * size);
            Paint(flare, Layer.Flare, opacity);
        }

        internal void Steam(Transform root, bool shattered)
        {
            var steam = Particles(root, Layer.Steam, .32f, false, shattered ? 18 : 12,
                shattered ? 1.26f : 1.04f, 1.14f, Color.white, Color.white);
            var main = steam.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
            var shape = steam.shape;
            shape.radiusThickness = .22f;
            var spin = steam.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-1.1f, 1.1f);
            var colours = steam.colorOverLifetime;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color32(255, 121, 36, 255), 0),
                    new GradientColorKey(new Color32(255, 208, 142, 255), .34f),
                    new GradientColorKey(new Color32(248, 249, 255, 255), .74f) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.88f, .17f),
                    new GradientAlphaKey(.62f, .53f), new GradientAlphaKey(0, 1) });
            colours.color = gradient;
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(steam, yMin: .35f, yMax: 1.15f,
                orbitalYMin: -.35f, orbitalYMax: .35f, radialMin: 1.05f, radialMax: 1.79f);
            steam.Play();
        }

        internal MeshRenderer Silk(Transform root)
        {
            if (ribbon == null) return null;
            var go = new GameObject("HearthSilk");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = ribbon;
            var renderer = go.AddComponent<MeshRenderer>();
            Configure(renderer, silk);
            return renderer;
        }

        internal void AnimateSilk(MeshRenderer renderer, float progress)
        {
            if (renderer == null) return;
            renderer.transform.localRotation = Quaternion.Euler(0f, 205f * progress, 0f);
            renderer.transform.localScale = Vector3.one * (.48f + progress);
            properties.Clear();
            properties.SetFloat(AlphaId, .83f * Mathf.Sin(Mathf.PI * progress));
            renderer.SetPropertyBlock(properties);
        }

        internal ParticleSystemRenderer Ambient(Transform root, Layer layer, float radius)
        {
            bool fog = layer == Layer.Mist;
            bool warm = layer == Layer.Ember;
            var ps = Particles(root, layer, radius, true, fog ? 7 : 6,
                fog ? .77f : .17f, 1.6f, warm ? Amber : Blue, warm ? Honey : Ice);
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(ps, yMin: .025f, yMax: fog ? .1f : .19f,
                orbitalYMin: .24f, orbitalYMax: .62f, radialMin: -.05f, radialMax: .035f);
            ps.Play();
            return ps.GetComponent<ParticleSystemRenderer>();
        }

        internal void IceBurst(Transform root, bool melt, bool withMist = true)
        {
            var chips = Particles(root, Layer.Shard, melt ? .37f : .63f, false, melt ? 26 : 18,
                melt ? .22f : .18f, melt ? .82f : .54f, Blue, Ice);
            chips.transform.localPosition = Vector3.up * (melt ? .48f : .05f);
            var main = chips.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(-1.1f, 1.1f);
            main.gravityModifier = melt ? .79f : .67f;
            var spin = chips.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(chips, yMin: 1f, yMax: 2.65f,
                radialMin: .55f, radialMax: 1.31f);
            chips.Play();
            if (!withMist) return;

            var mist = Particles(root, Layer.Mist, .63f, false, 12, .96f, melt ? .85f : .53f,
                melt ? Color.white : Blue, melt ? Color.white : Ice);
            if (melt)
            {
                var colours = mist.colorOverLifetime;
                var steam = new Gradient();
                steam.SetKeys(new[] { new GradientColorKey(new Color32(255, 226, 168, 255), 0f),
                        new GradientColorKey(new Color32(230, 244, 249, 255), .85f) },
                    new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .24f),
                        new GradientAlphaKey(.7f, .57f), new GradientAlphaKey(0, 1) });
                colours.color = steam;
            }
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(mist, yMin: .33f, yMax: 1.12f,
                radialMin: .19f, radialMax: .72f);
            mist.Play();
        }

        internal void Sparks(Transform root, float delay, bool origin)
        {
            var sparks = Particles(root, Layer.Ember, .74f, false, origin ? 19 : 8,
                .21f, .98f - delay, Amber, Honey);
            var main = sparks.main;
            main.startDelay = delay;
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(sparks, yMin: .57f, yMax: 1.54f,
                orbitalYMin: .65f, orbitalYMax: 1.7f, radialMin: .02f, radialMax: .32f);
            sparks.Play();
        }

        private ParticleSystem Particles(Transform root, Layer layer, float radius, bool loop,
            int count, float size, float lifetime, Color first, Color second)
        {
            var go = new GameObject(layer.ToString());
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.up * .063f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = loop;
            main.duration = lifetime;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.66f * lifetime, lifetime);
            main.startSpeed = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(first, second);
            main.startSize = new ParticleSystem.MinMaxCurve(.49f * size, size);
            main.maxParticles = loop ? count * 2 : count;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.radius = radius;
            shape.radiusThickness = loop ? .19f : 1f;
            var emission = ps.emission;
            emission.rateOverTime = loop ? count : 0;
            if (!loop) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            bool mist = layer == Layer.Mist;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, loop ? .38f : .13f),
                    new GradientAlphaKey(.82f, .51f), new GradientAlphaKey(0, 1) });
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            colour.color = gradient;
            var scale = ps.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1f, mist || layer == Layer.Steam
                ? AnimationCurve.EaseInOut(0f, .55f, 1f, 1.47f)
                : AnimationCurve.EaseInOut(0f, 1f, 1f, .14f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            Configure(renderer, frost);
            Paint(renderer, layer, mist ? (loop ? .26f : .38f) : .95f);
            return ps;
        }
    }
}
