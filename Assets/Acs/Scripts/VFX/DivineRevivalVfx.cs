using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Harmonious, serene Divine Revival 3D VFX (2.45s):
    /// 1) Soft descending warm champagne-gold & pastel emerald sunlit ray veil.
    /// 2) Expanding golden-emerald botanical revival halo across the hex floor.
    /// 3) Spiralling upward warm-ivory & mint-emerald divine light motes (firefly blessing orbs)
    ///    paired with delicate descending sunbeam sparkles.
    /// </summary>
    public sealed class DivineRevivalVfx : MonoBehaviour
    {
        private const float TotalDuration = 2.45f;
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropMode = Shader.PropertyToID("_Mode");
        private static readonly int PropStreakTex = Shader.PropertyToID("_StreakTex");

        private static Mesh cachedSunbeamMesh;

        private Transform sunbeamTransform;
        private Transform groundRingTransform;
        private Material sunbeamMat;
        private Material groundRingMat;
        private float elapsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => cachedSunbeamMesh = null;

        public static void Show(GameObject tile)
        {
            if (tile == null || !Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            var root = new GameObject("VFX_DivineRevival");
            var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
            Vector3 pos = tile.transform.position;
            root.transform.position = new Vector3(pos.x, height + 0.04f, pos.z);

            var fx = root.AddComponent<DivineRevivalVfx>();
            fx.BuildVisuals();
        }

        private void BuildVisuals()
        {
            Material baseMat = Island3VfxMeshFactory.LoadMaterial(
                "VFX/Mat_VFX_DivineRevivalBeam",
                "LumiWorld/VFX/DivineRevivalLight");
            Texture2D streakTex = Island3VfxMeshFactory.GetPaintedWindStreakTexture();

            // 1. Soft descending tapered divine sunbeam veil (gentle feathered silhouette, never harsh sci-fi laser)
            sunbeamMat = baseMat != null
                ? new Material(baseMat)
                : Island3VfxMeshFactory.CreateFallbackTransparentMaterial(new Color(1f, 0.95f, 0.78f, 0.32f));
            if (streakTex != null && sunbeamMat.HasProperty(PropStreakTex) && sunbeamMat.GetTexture(PropStreakTex) == null)
                sunbeamMat.SetTexture(PropStreakTex, streakTex);
            sunbeamMat.SetFloat(PropMode, 0f);
            sunbeamMat.SetFloat(PropAlpha, 0f);

            var beamGo = new GameObject("DivineSunbeamVeil");
            beamGo.transform.SetParent(transform, false);
            beamGo.AddComponent<MeshFilter>().sharedMesh = GetSunbeamMesh();
            var beamMr = beamGo.AddComponent<MeshRenderer>();
            beamMr.sharedMaterial = sunbeamMat;
            beamMr.shadowCastingMode = ShadowCastingMode.Off;
            beamMr.receiveShadows = false;
            beamMr.allowOcclusionWhenDynamic = false;
            sunbeamTransform = beamGo.transform;

            // 2. Blooming golden-emerald botanical revival ring expanding across the hex surface
            groundRingMat = baseMat != null
                ? new Material(baseMat)
                : Island3VfxMeshFactory.CreateFallbackTransparentMaterial(new Color(0.66f, 0.96f, 0.78f, 0.48f));
            groundRingMat.SetFloat(PropMode, 1f);
            groundRingMat.SetFloat(PropAlpha, 0f);
            groundRingMat.SetFloat(PropProgress, 0f);

            var ringGo = new GameObject("DivineGroundBloomHalo");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            ringGo.transform.localScale = Vector3.one * 1.32f;
            ringGo.AddComponent<MeshFilter>().sharedMesh = Island3VfxMeshFactory.GetImpactQuadMesh();
            var ringMr = ringGo.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = groundRingMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;
            ringMr.allowOcclusionWhenDynamic = false;
            groundRingTransform = ringGo.transform;

            // 3. Spiralling upward divine light motes (warm champagne-gold & serene emerald-mint firefly orbs)
            BuildAscendingDivineMotes();

            // 4. Delicate cascading sunbeam glimmer flecks descending gently onto the revived tile
            BuildDescendingBlessingSparkles();
        }

        private void BuildAscendingDivineMotes()
        {
            var go = new GameObject("DivineAscendingMotes");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.08f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = 1.65f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 1.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.36f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.065f, 0.165f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 64;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.96f, 0.76f, 0.98f),   // warm champagne-gold light mote
                new Color(0.62f, 0.98f, 0.80f, 0.94f));  // serene botanical mint-emerald mote

            var emission = ps.emission;
            emission.rateOverTime = 24f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.05f, 22),
                new ParticleSystem.Burst(0.45f, 14)
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.88f;
            shape.radiusThickness = 0.85f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(
                ps,
                xMin: -0.08f, xMax: 0.08f,
                yMin: 0.65f, yMax: 1.45f,
                zMin: -0.08f, zMax: 0.08f,
                orbitalYMin: 1.45f, orbitalYMax: 2.35f,
                radialMin: -0.08f, radialMax: 0.10f);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.15f),
                new Keyframe(0.24f, 1.05f),
                new Keyframe(0.68f, 0.82f),
                new Keyframe(1f, 0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.99f, 0.92f), 0f),
                    new GradientColorKey(new Color(1f, 0.92f, 0.66f), 0.5f),
                    new GradientColorKey(new Color(0.68f, 0.98f, 0.82f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.98f, 0.18f),
                    new GradientAlphaKey(0.82f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true);
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void BuildDescendingBlessingSparkles()
        {
            var go = new GameObject("DivineSunbeamSparkles");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.85f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = 1.25f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.105f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 42;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.99f, 0.90f, 0.96f),
                new Color(1f, 0.90f, 0.58f, 0.90f));

            var emission = ps.emission;
            emission.rateOverTime = 20f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.02f, 16) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.68f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(
                ps,
                xMin: -0.10f, xMax: 0.10f,
                yMin: -1.65f, yMax: -0.85f,
                zMin: -0.10f, zMax: 0.10f,
                orbitalYMin: -1.1f, orbitalYMax: -0.5f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.95f, 0.72f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true);
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= TotalDuration)
            {
                Destroy(gameObject);
                return;
            }

            float t = Mathf.Clamp01(elapsed / TotalDuration);

            // Soft sunlit ray curtain: descends smoothly, blooms, dissolves gracefully
            float beamIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.20f));
            float beamOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.52f) / 0.48f));
            float beamAlpha = beamIn * beamOut;
            if (sunbeamTransform != null)
            {
                float r = Mathf.Lerp(0.76f, 1.04f, beamIn) * Mathf.Lerp(1f, 0.70f, Mathf.Clamp01((t - 0.58f) / 0.42f));
                sunbeamTransform.localScale = new Vector3(r, 1f, r);
                sunbeamTransform.Rotate(Vector3.up, 18f * Time.deltaTime, Space.Self);
            }
            if (sunbeamMat != null) sunbeamMat.SetFloat(PropAlpha, beamAlpha);

            // Ground botanical revival halo: blooms outward during the first 1.5s
            float ringT = Mathf.Clamp01(elapsed / 1.55f);
            float ringAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ringT / 0.18f)) *
                              (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((ringT - 0.45f) / 0.55f)));
            if (groundRingMat != null)
            {
                groundRingMat.SetFloat(PropProgress, Mathf.SmoothStep(0f, 1f, ringT));
                groundRingMat.SetFloat(PropAlpha, ringAlpha);
            }
            if (groundRingTransform != null)
            {
                groundRingTransform.Rotate(Vector3.up, -14f * Time.deltaTime, Space.Self);
            }
        }

        private static Mesh GetSunbeamMesh()
        {
            if (cachedSunbeamMesh != null) return cachedSunbeamMesh;

            const int segs = 32;
            const float bottomRadius = 1.02f;
            const float topRadius = 0.62f;
            const float height = 4.2f;

            int vertCount = (segs + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                Vector3 n = new Vector3(ca, 0f, sa);

                int vi = i * 2;
                verts[vi] = new Vector3(ca * bottomRadius, 0f, sa * bottomRadius);
                verts[vi + 1] = new Vector3(ca * topRadius, height, sa * topRadius);
                norms[vi] = n;
                norms[vi + 1] = n;
                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);

                if (i < segs)
                {
                    int ti = i * 6;
                    tris[ti] = vi;
                    tris[ti + 1] = vi + 1;
                    tris[ti + 2] = vi + 2;
                    tris[ti + 3] = vi + 2;
                    tris[ti + 4] = vi + 1;
                    tris[ti + 5] = vi + 3;
                }
            }

            cachedSunbeamMesh = new Mesh { name = "VFX_DivineSunbeamCone" };
            cachedSunbeamMesh.vertices = verts;
            cachedSunbeamMesh.normals = norms;
            cachedSunbeamMesh.uv = uvs;
            cachedSunbeamMesh.triangles = tris;
            cachedSunbeamMesh.RecalculateBounds();
            return cachedSunbeamMesh;
        }

        private void OnDestroy()
        {
            if (sunbeamMat != null) Destroy(sunbeamMat);
            if (groundRingMat != null) Destroy(groundRingMat);
        }
    }
}
