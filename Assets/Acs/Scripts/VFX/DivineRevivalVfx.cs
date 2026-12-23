using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Legend-tier Divine Revival VFX: a radiant golden-ivory sanctum bloom followed by rising divine
    /// motes and four-point star glints. Supports both single-tile revival and full-biome cluster revival
    /// with a radial staggered blessing wave across all restored hexes.
    /// </summary>
    public sealed class DivineRevivalVfx : MonoBehaviour
    {
        private const float TotalDuration = 2.85f;
        private const float FlashDuration = .38f;
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropFlash = Shader.PropertyToID("_Flash");

        private enum Layer { Ground, Motes, Stars, Bloom }
        private readonly Material[] materials = new Material[4];
        private float elapsed;
        private float delaySeconds;
        private bool started;

        public static void Show(GameObject tile)
        {
            if (tile == null) return;
            ShowCluster(new[] { tile });
        }

        public static void ShowCluster(IReadOnlyList<GameObject> tiles)
        {
            if (tiles == null || tiles.Count == 0 || !Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            var source = Resources.Load<Material>("VFX/Mat_VFX_DivineRevivalBeam");
            if (source == null || source.shader == null || !source.shader.isSupported) return;

            var validTiles = new List<GameObject>(tiles.Count);
            Vector3 centroid = Vector3.zero;
            float maxHeight = float.NegativeInfinity;
            for (int i = 0; i < tiles.Count; i++)
            {
                GameObject tile = tiles[i];
                if (tile == null) continue;
                validTiles.Add(tile);
                var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
                Vector3 pos = tile.transform.position;
                centroid += new Vector3(pos.x, height, pos.z);
                if (height > maxHeight) maxHeight = height;
            }
            if (validTiles.Count == 0) return;
            centroid /= validTiles.Count;

            if (validTiles.Count == 1)
            {
                SpawnInstance(source, new Vector3(centroid.x, maxHeight + 0.035f, centroid.z),
                    scaleMult: 1.15f, particleBudgetScale: 1.0f, startDelay: 0f, isClusterCenter: false);
                return;
            }

            // Compute outer radius of the biome cluster for the Legend central sanctum aura
            float maxDist = 0f;
            for (int i = 0; i < validTiles.Count; i++)
            {
                Vector3 p = validTiles[i].transform.position;
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(centroid.x, centroid.z));
                if (d > maxDist) maxDist = d;
            }

            // 1. Grand Legend Central Blessing (covers the full biome center with an elevated golden bloom)
            float centerScale = Mathf.Clamp(1.35f + maxDist / Mathf.Max(0.5f, HexMetrics.OuterRadius) * 0.52f, 1.55f, 3.1f);
            SpawnInstance(source, new Vector3(centroid.x, maxHeight + 0.055f, centroid.z),
                scaleMult: centerScale, particleBudgetScale: 1.35f, startDelay: 0f, isClusterCenter: true);

            // 2. Radial Staggered Per-Tile Revival Wave (ripples cleanly outward across every tile in the biome!)
            float perTileBudget = Mathf.Clamp(6f / validTiles.Count, 0.35f, 0.72f);
            for (int i = 0; i < validTiles.Count; i++)
            {
                GameObject tile = validTiles[i];
                var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
                Vector3 pos = tile.transform.position;
                float dist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(centroid.x, centroid.z));
                float ringDelay = Mathf.Clamp(dist * 0.042f, 0.02f, 0.28f);
                SpawnInstance(source, new Vector3(pos.x, height + 0.035f, pos.z),
                    scaleMult: 1.06f, particleBudgetScale: perTileBudget, startDelay: ringDelay, isClusterCenter: false);
            }
        }

        private static void SpawnInstance(
            Material source, Vector3 worldPos, float scaleMult, float particleBudgetScale, float startDelay, bool isClusterCenter)
        {
            var root = new GameObject(isClusterCenter ? "VFX_DivineRevival_LegendCenter" : "VFX_DivineRevival");
            root.transform.position = worldPos;
            var fx = root.AddComponent<DivineRevivalVfx>();
            fx.delaySeconds = Mathf.Max(0f, startDelay);
            fx.BuildVisuals(source, scaleMult, particleBudgetScale, isClusterCenter);
        }

        private ParticleSystem[] ownedParticles;

        private void BuildVisuals(Material source, float scaleMult, float budgetScale, bool isClusterCenter)
        {
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = new Material(source);
                materials[i].SetFloat("_Mode", i);
            }

            var ground = new GameObject("GroundBlessingGlow");
            ground.transform.SetParent(transform, false);
            ground.transform.localScale = Vector3.one * (HexMetrics.OuterRadius * scaleMult);
            // The factory owns this shared XZ quad. No per-cast mesh allocation.
            ground.AddComponent<MeshFilter>().sharedMesh = Island3VfxMeshFactory.GetImpactQuadMesh();
            var renderer = ground.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials[(int)Layer.Ground];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            float bloomSize = (isClusterCenter ? 2.15f : 1.72f) * Mathf.Clamp(scaleMult * 0.82f, 0.9f, 1.85f);
            var bloom = CreateParticles("InitialBloomFlash", Layer.Bloom, isClusterCenter ? .22f : .14f, 1,
                new ParticleSystem.MinMaxCurve(isClusterCenter ? FlashDuration * 1.25f : FlashDuration),
                new ParticleSystem.MinMaxCurve(bloomSize),
                new ParticleSystem.Burst(0f, 1));
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(bloom, yMin: .48f, yMax: .48f);

            int moteCount = Mathf.Max(10, Mathf.RoundToInt(40 * budgetScale));
            int m1 = Mathf.Max(4, Mathf.RoundToInt(moteCount * 0.40f));
            int m2 = Mathf.Max(3, Mathf.RoundToInt(moteCount * 0.33f));
            int m3 = Mathf.Max(3, moteCount - m1 - m2);
            var motes = CreateParticles("AscendingDivineMotes", Layer.Motes, .045f, moteCount,
                new ParticleSystem.MinMaxCurve(1.30f, 2.05f),
                new ParticleSystem.MinMaxCurve(.115f, isClusterCenter ? .36f : .31f),
                new ParticleSystem.Burst(.02f, (short)m1),
                new ParticleSystem.Burst(.26f, (short)m2),
                new ParticleSystem.Burst(.57f, (short)m3));
            var shape = motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = .83f * Mathf.Clamp(scaleMult * 0.85f, 0.9f, 2.4f);
            shape.radiusThickness = 1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(motes,
                xMin: -.045f, xMax: .045f, yMin: isClusterCenter ? .90f : .68f, yMax: isClusterCenter ? 1.65f : 1.27f, zMin: -.045f, zMax: .045f,
                orbitalYMin: .48f, orbitalYMax: 1.17f, radialMin: -.045f, radialMax: .035f);
            var noise = motes.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            noise.strength = .095f;
            noise.frequency = .78f;
            noise.scrollSpeed = .24f;

            int starCount = Mathf.Max(6, Mathf.RoundToInt(16 * budgetScale));
            int sPer = Mathf.Max(2, starCount / 4);
            var stars = CreateParticles("DivineStarGlints", Layer.Stars, isClusterCenter ? 1.18f : .87f, starCount,
                new ParticleSystem.MinMaxCurve(.45f, .86f),
                new ParticleSystem.MinMaxCurve(.20f, isClusterCenter ? .48f : .405f),
                new ParticleSystem.Burst(.18f, (short)sPer),
                new ParticleSystem.Burst(.56f, (short)sPer),
                new ParticleSystem.Burst(1.00f, (short)sPer),
                new ParticleSystem.Burst(1.52f, (short)Mathf.Max(1, starCount - sPer * 3)));
            var canopy = stars.shape;
            canopy.enabled = true;
            canopy.shapeType = ParticleSystemShapeType.Sphere;
            canopy.radius = .78f * Mathf.Clamp(scaleMult * 0.85f, 0.9f, 2.2f);
            canopy.radiusThickness = .72f;
            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(stars, yMin: .10f, yMax: .28f);

            ownedParticles = new[] { bloom, motes, stars };
            if (delaySeconds <= 0.001f)
            {
                BeginPlayback();
            }
            else
            {
                materials[(int)Layer.Ground].SetFloat(PropAlpha, 0f);
            }
        }

        private void BeginPlayback()
        {
            if (started) return;
            started = true;
            UpdateGlow();
            if (ownedParticles != null)
            {
                for (int i = 0; i < ownedParticles.Length; i++)
                    if (ownedParticles[i] != null) ownedParticles[i].Play();
            }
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
                ? AnimationCurve.EaseInOut(0f, .36f, 1f, 1.18f)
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
            if (!started)
            {
                delaySeconds -= Time.deltaTime;
                if (delaySeconds > 0f) return;
                BeginPlayback();
            }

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
            float fade = 1f - Mathf.SmoothStep(0f, 1f, (elapsed - .92f) / 1.55f);
            ground.SetFloat(PropFlash, flash);
            ground.SetFloat(PropProgress, Mathf.SmoothStep(0f, 1f, elapsed / 1.12f));
            ground.SetFloat(PropAlpha, Mathf.SmoothStep(0f, 1f, elapsed / .14f) * fade);
        }

        private void OnDestroy()
        {
            foreach (var material in materials)
                if (material != null) Destroy(material);
        }
    }
}
