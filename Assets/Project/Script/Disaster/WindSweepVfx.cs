using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    /// <summary>
    /// World-space 3D Wind Sweep painted silk ribbons & sand-sparkle burst for Ember Dune clearing.
    /// Stays outside the tile hierarchy so tile bounds and click raycasts are never polluted.
    /// </summary>
    internal sealed class WindSweepVfx : MonoBehaviour
    {
        private const float SweepDuration = 0.96f;
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropPhaseOffset = Shader.PropertyToID("_PhaseOffset");
        private static readonly int PropStreakTex = Shader.PropertyToID("_StreakTex");

        private readonly Transform[] ribbonTransforms = new Transform[3];
        private readonly Material[] ribbonMaterials = new Material[3];
        private readonly Mesh[] ribbonMeshes = new Mesh[3];
        private readonly float[] spinSpeeds = { 305f, -215f, 355f };

        private TileDisasterState owner;
        private bool stormFallback;
        private float elapsed;

        internal static void Show(GameObject tile, bool sandstorm)
        {
            if (tile == null || !Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            var root = new GameObject(sandstorm ? "SandstormTileFallback" : "VFX_WindSweep");
            var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
            Vector3 pos = tile.transform.position;
            root.transform.position = new Vector3(pos.x, height + 0.08f, pos.z);

            var fx = root.AddComponent<WindSweepVfx>();
            fx.owner = tile.GetComponent<TileDisasterState>();
            fx.stormFallback = sandstorm;
            fx.BuildVisuals(sandstorm);
        }

        private void BuildVisuals(bool isSand)
        {
            Material baseMat = Island3VfxMeshFactory.LoadMaterial(
                isSand ? "VFX/Mat_VFX_SandstormRibbon" : "VFX/Mat_VFX_WindSweepRibbon",
                "LumiWorld/VFX/StylizedWindRibbon");
            Texture2D streakTex = Island3VfxMeshFactory.GetPaintedWindStreakTexture();

            // 3 broad silky painted ribbons hugging the swept hex tightly & spiraling cleanly upward
            float[] startR = { 0.44f, 0.62f, 0.78f };
            float[] endR   = { 0.94f, 1.12f, 1.04f };
            float[] startY = { 0.04f, 0.14f, 0.28f };
            float[] endY   = { 0.80f, 1.08f, 1.28f };
            float[] width  = { 0.48f, 0.44f, 0.38f };
            float[] arcs   = { 4.55f, 4.05f, 3.45f };

            for (int i = 0; i < ribbonTransforms.Length; i++)
            {
                Mesh mesh = Island3VfxMeshFactory.BuildHelixRibbonMesh(
                    segments: 34,
                    arcRadians: arcs[i],
                    radiusStart: startR[i],
                    radiusEnd: endR[i],
                    heightStart: startY[i],
                    heightEnd: endY[i],
                    widthMin: width[i] * 0.25f,
                    widthMax: width[i],
                    tiltRadians: (i - 1) * 0.16f,
                    yWaveAmp: 0.055f);
                ribbonMeshes[i] = mesh;

                var go = new GameObject($"WindRibbon_{i}");
                go.transform.SetParent(transform, false);
                go.transform.localRotation = Quaternion.Euler(0f, i * 122f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;

                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.allowOcclusionWhenDynamic = false;

                Material instMat = baseMat != null ? new Material(baseMat) : Island3VfxMeshFactory.CreateFallbackTransparentMaterial(
                    isSand ? new Color(0.96f, 0.76f, 0.34f, 0.85f) : new Color(0.30f, 0.94f, 0.89f, 0.90f));
                if (streakTex != null && instMat.HasProperty(PropStreakTex) && instMat.GetTexture(PropStreakTex) == null)
                    instMat.SetTexture(PropStreakTex, streakTex);
                instMat.SetFloat(PropPhaseOffset, i * 1.9f);
                mr.sharedMaterial = instMat;

                ribbonTransforms[i] = go.transform;
                ribbonMaterials[i] = instMat;
            }

            CreateSweepSparkParticles(isSand);
        }

        private void CreateSweepSparkParticles(bool isSand)
        {
            var go = new GameObject("WindSweepSparks");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.12f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = isSand;
            main.duration = SweepDuration;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.20f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.065f, 0.14f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 48;
            main.startColor = isSand
                ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.62f, 0.95f), new Color(0.95f, 0.68f, 0.24f, 0.85f))
                : new ParticleSystem.MinMaxGradient(new Color(0.55f, 1f, 0.96f, 0.98f), new Color(1f, 0.96f, 0.80f, 0.95f));

            var emission = ps.emission;
            if (isSand)
            {
                emission.rateOverTime = 20f;
            }
            else
            {
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0.02f, 28) });
            }

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.78f;
            shape.radiusThickness = 0.45f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(
                ps,
                xMin: 0f, xMax: 0f,
                yMin: 0.60f, yMax: 1.35f,
                zMin: 0f, zMax: 0f,
                orbitalYMin: 3.2f, orbitalYMax: 4.2f,
                radialMin: 0.12f, radialMax: 0.26f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true);
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            ps.Play();
        }

        private void Update()
        {
            if (stormFallback)
            {
                if (owner == null || !owner.Has(DisasterKind.Sandstorm))
                {
                    Destroy(gameObject);
                    return;
                }
            }
            else if (elapsed >= SweepDuration)
            {
                Destroy(gameObject);
                return;
            }

            elapsed += Time.deltaTime;
            float t = stormFallback ? 0.5f : Mathf.Clamp01(elapsed / SweepDuration);
            float alphaEnv = stormFallback
                ? 0.88f
                : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.16f)) *
                  (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.58f) / 0.42f)));
            float scalePulse = stormFallback ? 1f : Mathf.Lerp(0.74f, 1.18f, Mathf.SmoothStep(0f, 1f, t));
            float liftY = stormFallback ? 0f : Mathf.SmoothStep(0f, 0.36f, t);

            for (int i = 0; i < ribbonTransforms.Length; i++)
            {
                if (ribbonTransforms[i] != null)
                {
                    ribbonTransforms[i].Rotate(Vector3.up, spinSpeeds[i] * Time.deltaTime, Space.Self);
                    ribbonTransforms[i].localScale = new Vector3(scalePulse, 0.92f + 0.18f * t, scalePulse);
                    ribbonTransforms[i].localPosition = new Vector3(0f, liftY * (0.75f + 0.22f * i), 0f);
                }
                if (ribbonMaterials[i] != null)
                {
                    ribbonMaterials[i].SetFloat(PropAlpha, alphaEnv * (0.96f - 0.08f * i));
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ribbonMaterials.Length; i++)
            {
                if (ribbonMaterials[i] != null) Destroy(ribbonMaterials[i]);
            }
            for (int i = 0; i < ribbonMeshes.Length; i++)
            {
                if (ribbonMeshes[i] != null) Destroy(ribbonMeshes[i]);
            }
        }
    }
}
