using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    /// <summary>A brief sunlit bloom followed by rising fireflies and four-point glints.</summary>
    public sealed class DivineRevivalVfx : MonoBehaviour
    {
        private const float TotalDuration = 2.65f;
        private const float FlashDuration = .35f;
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropFlash = Shader.PropertyToID("_Flash");

        private enum Layer { Ground, Motes, Stars, Bloom }
        private readonly Material[] materials = new Material[4];
        private float elapsed;

        public static void Show(GameObject tile)
        {
            if (tile == null || !Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            var source = Resources.Load<Material>("VFX/Mat_VFX_DivineRevivalBeam");
            if (source == null || source.shader == null || !source.shader.isSupported) return;

            var root = new GameObject("VFX_DivineRevival");
            var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
            Vector3 pos = tile.transform.position;
            root.transform.position = new Vector3(pos.x, height + .035f, pos.z);
            root.AddComponent<DivineRevivalVfx>().BuildVisuals(source);
        }

        private void BuildVisuals(Material source)
        {
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = new Material(source);
                materials[i].SetFloat("_Mode", i);
            }

            var ground = new GameObject("GroundBlessingGlow");
            ground.transform.SetParent(transform, false);
            ground.transform.localScale = Vector3.one * HexMetrics.OuterRadius;
            // The factory owns this shared XZ quad. No per-cast mesh allocation.
            ground.AddComponent<MeshFilter>().sharedMesh = Island3VfxMeshFactory.GetImpactQuadMesh();
            var renderer = ground.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials[(int)Layer.Ground];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            UpdateGlow();

            var bloom = CreateParticles("InitialBloomFlash", Layer.Bloom, .14f, 1,
                new ParticleSystem.MinMaxCurve(FlashDuration), new ParticleSystem.MinMaxCurve(1.72f),
                new ParticleSystem.Burst(0f, 1));
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(bloom, yMin: .42f, yMax: .42f);
            bloom.Play();

            var motes = CreateParticles("AscendingDivineMotes", Layer.Motes, .045f, 40,
                new ParticleSystem.MinMaxCurve(1.25f, 1.94f), new ParticleSystem.MinMaxCurve(.115f, .31f),
                new ParticleSystem.Burst(.02f, 16), new ParticleSystem.Burst(.26f, 13),
                new ParticleSystem.Burst(.57f, 11));
            var shape = motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = .83f;
            shape.radiusThickness = 1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(motes,
                xMin: -.045f, xMax: .045f, yMin: .68f, yMax: 1.27f, zMin: -.045f, zMax: .045f,
                orbitalYMin: .48f, orbitalYMax: 1.17f, radialMin: -.045f, radialMax: .035f);
            var noise = motes.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            noise.strength = .095f;
            noise.frequency = .78f;
            noise.scrollSpeed = .24f;
            motes.Play();

            var stars = CreateParticles("DivineStarGlints", Layer.Stars, .87f, 15,
                new ParticleSystem.MinMaxCurve(.43f, .81f), new ParticleSystem.MinMaxCurve(.19f, .405f),
                new ParticleSystem.Burst(.19f, 4), new ParticleSystem.Burst(.58f, 4),
                new ParticleSystem.Burst(1.02f, 4), new ParticleSystem.Burst(1.55f, 3));
            var canopy = stars.shape;
            canopy.enabled = true;
            canopy.shapeType = ParticleSystemShapeType.Sphere;
            canopy.radius = .78f;
            canopy.radiusThickness = .72f;
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(stars, yMin: .08f, yMax: .24f);
            stars.Play();
        }

        private ParticleSystem CreateParticles(string name, Layer layer, float height, int count,
            ParticleSystem.MinMaxCurve lifetime, ParticleSystem.MinMaxCurve size, params ParticleSystem.Burst[] bursts)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * height;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.duration = TotalDuration;
            main.maxParticles = count;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = size;
            if (layer == Layer.Motes)
            {
                // Two discrete tint choices. The shader uses red as the palette selector.
                main.startColor = new ParticleSystem.MinMaxGradient(Color.black, Color.white);
            }
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(bursts);
            var shape = ps.shape;
            shape.enabled = false;

            var scale = ps.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1f, layer == Layer.Bloom
                ? AnimationCurve.EaseInOut(0f, .36f, 1f, 1.12f)
                : new AnimationCurve(new Keyframe(0f, .15f), new Keyframe(.31f, 1f),
                    new Keyframe(.68f, .82f), new Keyframe(1f, 0f)));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                layer == Layer.Motes
                    ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f),
                        new GradientAlphaKey(.46f, .43f), new GradientAlphaKey(.96f, .61f),
                        new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .28f),
                        new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.minParticleSize = layer == Layer.Motes ? .008f : 0f;
            renderer.sharedMaterial = materials[(int)layer];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= TotalDuration)
            {
                Destroy(gameObject);
                return;
            }
            UpdateGlow();
        }

        private void UpdateGlow()
        {
            var ground = materials[(int)Layer.Ground];
            float flash = Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / FlashDuration));
            float fade = 1f - Mathf.SmoothStep(0f, 1f, (elapsed - .85f) / 1.44f);
            ground.SetFloat(PropFlash, flash);
            ground.SetFloat(PropProgress, Mathf.SmoothStep(0f, 1f, elapsed / 1.07f));
            ground.SetFloat(PropAlpha, Mathf.SmoothStep(0f, 1f, elapsed / .14f) * fade);
        }

        private void OnDestroy()
        {
            foreach (var material in materials)
                if (material != null) Destroy(material);
        }
    }
}
