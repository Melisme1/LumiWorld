using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Renders living, iridescent Hologram/Gradient URP VFX for Legend & Epic hybrid placements,
    /// 1-Biome Aura sweep waves, and Reactive Disaster Block pulses.
    /// Uses lightweight procedural meshes + shared LumiWorld/VFX/LegendHologramAura shader.
    /// </summary>
    public sealed class LegendSummonAuraVfx : MonoBehaviour
    {
        private const string ShaderName = "LumiWorld/VFX/LegendHologramAura";
        private const string ShaderResourcePath = "VFX/LegendHologramAura";

        private static readonly int PropPrimary = Shader.PropertyToID("_ColorPrimary");
        private static readonly int PropSecondary = Shader.PropertyToID("_ColorSecondary");
        private static readonly int PropAccent = Shader.PropertyToID("_ColorAccent");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropScrollSpeed = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int PropStreakCount = Shader.PropertyToID("_StreakCount");
        private static readonly int PropMode = Shader.PropertyToID("_Mode");
        private static readonly int PropWaveProgress = Shader.PropertyToID("_WaveProgress");
        private static readonly int PropWaveWidth = Shader.PropertyToID("_WaveWidth");

        private static LegendSummonAuraVfx runner;
        private static Mesh cachedPillarMesh;
        private static Mesh cachedRippleDiscMesh;
        private static Shader cachedAuraShader;
        private static Texture2D cachedSoftDotTex;
        private static Material cachedGlowParticleMat;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            runner = null;
            cachedPillarMesh = null;
            cachedRippleDiscMesh = null;
            cachedAuraShader = null;
            cachedSoftDotTex = null;
            cachedGlowParticleMat = null;
        }

        private static LegendSummonAuraVfx EnsureRunner()
        {
            if (runner != null) return runner;
            runner = FindAnyObjectByType<LegendSummonAuraVfx>();
            if (runner == null && Application.isPlaying)
            {
                var go = new GameObject("LegendSummonAuraVfxRunner");
                runner = go.AddComponent<LegendSummonAuraVfx>();
            }
            return runner;
        }

        public static void TryPlaySummonForPlacedCard(CardData card, Vector3 worldPos, string hostHabitatId)
        {
            if (!Application.isPlaying || card == null || card.animalSpeciesData == null) return;
            if (!HybridAuraResolver.TryGetActive(out var resolver)) return;
            if (!resolver.TryGetDefinition(card.animalSpeciesData.speciesID, out var def)) return;

            BiomeHybridAuraSummary summary = resolver.GetBiomeSummary(hostHabitatId);
            ActiveHybridEffectViewModel effect = summary?.ResidentEffect;
            if (effect == null || !effect.IsEffectActive) return;

            LegendSummonAuraVfx host = EnsureRunner();
            if (host == null) return;

            List<Vector3> affectedTiles = resolver.GetAffectedBiomeTilePositions(hostHabitatId);
            if (def.rarity == CardRarity.Legend)
            {
                host.StartCoroutine(host.LegendSummonRoutine(effect.Theme, worldPos, affectedTiles));
            }
            else if (def.rarity == CardRarity.Epic)
            {
                host.StartCoroutine(host.EpicSummonRoutine(effect.Theme, worldPos));
            }
        }

        public static void TryPlayReactiveBlockPulse(ActiveHybridEffectViewModel blocker, Vector3 blockedWorldPos)
        {
            if (!Application.isPlaying || blocker == null) return;
            LegendSummonAuraVfx host = EnsureRunner();
            if (host == null) return;
            host.StartCoroutine(host.ReactiveBlockRoutine(blocker.Theme, blocker.HostWorldPosition, blockedWorldPos));
        }

        private IEnumerator LegendSummonRoutine(LegendVfxTheme theme, Vector3 origin, List<Vector3> affectedTilePositions)
        {
            theme = theme ?? new LegendVfxTheme();
            var root = new GameObject("VFX_LegendSummon");
            root.transform.position = origin + Vector3.up * 0.08f;

            // 1. Two counter-rotating iridescent hologram light pillars
            GameObject innerPillar = CreateMeshObject("Pillar_Inner", root.transform, GetPillarMesh(),
                CreateAuraMaterial(theme, mode: 0f, intensity: 1.85f, scrollSpeed: 1.8f, streaks: 5f));
            GameObject outerPillar = CreateMeshObject("Pillar_Outer", root.transform, GetPillarMesh(),
                CreateAuraMaterial(theme, mode: 0f, intensity: 1.35f, scrollSpeed: -1.35f, streaks: 8f));
            outerPillar.transform.localScale = new Vector3(1.48f, 1.15f, 1.48f);

            // 2. Ground expanding hologram ripple wave
            GameObject rippleObj = CreateMeshObject("Aura_RippleWave", root.transform, GetRippleDiscMesh(),
                CreateAuraMaterial(theme, mode: 1f, intensity: 1.9f, scrollSpeed: 2.1f, streaks: 6f));
            rippleObj.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            rippleObj.transform.localScale = Vector3.zero;

            // 3. Rising luminous particles
            ParticleSystem ps = CreateGlowParticles(root.transform, theme, burstCount: 38, radius: 0.75f, riseSpeed: 2.4f);

            Material innerMat = innerPillar.GetComponent<Renderer>().sharedMaterial;
            Material outerMat = outerPillar.GetComponent<Renderer>().sharedMaterial;
            Material rippleMat = rippleObj.GetComponent<Renderer>().sharedMaterial;

            // Calculate max sweep radius covering host + adjacent biomes
            float maxSweepRadius = 4.6f;
            if (affectedTilePositions != null && affectedTilePositions.Count > 0)
            {
                for (int i = 0; i < affectedTilePositions.Count; i++)
                {
                    float d = Vector3.Distance(
                        new Vector3(origin.x, 0f, origin.z),
                        new Vector3(affectedTilePositions[i].x, 0f, affectedTilePositions[i].z));
                    maxSweepRadius = Mathf.Max(maxSweepRadius, d + 1.25f);
                }
            }

            bool spawnedNeighborPulses = false;
            float elapsed = 0f;
            const float totalDuration = 1.65f;

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;

                // Phase 1: 0.00s -> 1.25s Light Pillar descent, swirl, and gentle upward fade
                float pT = Mathf.Clamp01(elapsed / 1.25f);
                float pIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pT / 0.22f));
                float pOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((pT - 0.62f) / 0.38f));
                float pillarAlpha = pIn * pOut;

                float radiusPulse = Mathf.Lerp(0.45f, 1.05f, pIn) * Mathf.Lerp(1f, 0.38f, Mathf.Clamp01((pT - 0.65f) / 0.35f));
                float heightStretch = Mathf.Lerp(5.8f, 4.4f, pIn) + Mathf.Clamp01((pT - 0.65f) / 0.35f) * 2.2f;

                innerPillar.transform.localScale = new Vector3(radiusPulse, heightStretch, radiusPulse);
                outerPillar.transform.localScale = new Vector3(radiusPulse * 1.48f, heightStretch * 1.08f, radiusPulse * 1.48f);
                innerPillar.transform.Rotate(Vector3.up, 72f * Time.deltaTime, Space.Self);
                outerPillar.transform.Rotate(Vector3.up, -48f * Time.deltaTime, Space.Self);

                innerMat.SetFloat(PropAlpha, pillarAlpha * 0.92f);
                outerMat.SetFloat(PropAlpha, pillarAlpha * 0.68f);

                // Phase 2: 0.85s -> 1.55s Aura Wave sweep covering Host + 1-Biome Neighbors
                if (elapsed >= 0.82f)
                {
                    if (!spawnedNeighborPulses && affectedTilePositions != null && affectedTilePositions.Count > 0)
                    {
                        spawnedNeighborPulses = true;
                        StartCoroutine(SpawnBiomeEdgeShimmerRoutine(theme, origin, affectedTilePositions));
                    }

                    float wT = Mathf.Clamp01((elapsed - 0.82f) / 0.72f);
                    float eased = 1f - Mathf.Pow(1f - wT, 2.2f);
                    float currentDiameter = Mathf.Lerp(1.2f, maxSweepRadius * 2f, eased);
                    rippleObj.transform.localScale = new Vector3(currentDiameter, 1f, currentDiameter);
                    rippleMat.SetFloat(PropWaveProgress, Mathf.Lerp(0.18f, 0.92f, eased));
                    rippleMat.SetFloat(PropWaveWidth, Mathf.Lerp(0.32f, 0.14f, eased));
                    rippleMat.SetFloat(PropAlpha, Mathf.Sin(wT * Mathf.PI) * 0.95f);
                }
                else
                {
                    rippleMat.SetFloat(PropAlpha, 0f);
                }

                yield return null;
            }

            if (ps != null)
            {
                yield return new WaitForSeconds(0.55f);
            }

            Destroy(innerMat);
            Destroy(outerMat);
            Destroy(rippleMat);
            Destroy(root);
        }

        private IEnumerator EpicSummonRoutine(LegendVfxTheme theme, Vector3 origin)
        {
            theme = theme ?? new LegendVfxTheme();
            var root = new GameObject("VFX_EpicSummon");
            root.transform.position = origin + Vector3.up * 0.08f;

            GameObject pillar = CreateMeshObject("Epic_Pillar", root.transform, GetPillarMesh(),
                CreateAuraMaterial(theme, mode: 0f, intensity: 1.35f, scrollSpeed: 1.4f, streaks: 4f));
            GameObject ring = CreateMeshObject("Epic_Ring", root.transform, GetRippleDiscMesh(),
                CreateAuraMaterial(theme, mode: 1f, intensity: 1.4f, scrollSpeed: 1.6f, streaks: 5f));
            ring.transform.localPosition = new Vector3(0f, 0.12f, 0f);

            CreateGlowParticles(root.transform, theme, burstCount: 18, radius: 0.55f, riseSpeed: 1.6f);

            Material pMat = pillar.GetComponent<Renderer>().sharedMaterial;
            Material rMat = ring.GetComponent<Renderer>().sharedMaterial;

            float elapsed = 0f;
            const float duration = 0.95f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float env = Mathf.Sin(t * Mathf.PI);

                pillar.transform.localScale = new Vector3(0.68f, Mathf.Lerp(2.4f, 3.2f, t), 0.68f);
                pillar.transform.Rotate(Vector3.up, 55f * Time.deltaTime, Space.Self);
                pMat.SetFloat(PropAlpha, env * 0.65f);

                float diam = Mathf.Lerp(0.8f, 3.6f, t);
                ring.transform.localScale = new Vector3(diam, 1f, diam);
                rMat.SetFloat(PropWaveProgress, Mathf.Lerp(0.2f, 0.88f, t));
                rMat.SetFloat(PropAlpha, env * 0.78f);

                yield return null;
            }

            yield return new WaitForSeconds(0.45f);
            Destroy(pMat);
            Destroy(rMat);
            Destroy(root);
        }

        private IEnumerator SpawnBiomeEdgeShimmerRoutine(LegendVfxTheme theme, Vector3 origin, List<Vector3> tilePositions)
        {
            // Spawn staggered gentle shimmer discs on affected tiles (capped cleanly for lightweight frame budget)
            int maxTiles = Mathf.Min(tilePositions.Count, 24);
            var mat = CreateAuraMaterial(theme, mode: 1f, intensity: 1.45f, scrollSpeed: 1.8f, streaks: 4f);
            mat.SetFloat(PropWaveProgress, 0.55f);
            mat.SetFloat(PropWaveWidth, 0.36f);

            var rings = new List<(Transform tr, float delay)>(maxTiles);
            var container = new GameObject("VFX_LegendAffectedTiles");

            for (int i = 0; i < maxTiles; i++)
            {
                Vector3 pos = tilePositions[i];
                float dist = Vector3.Distance(new Vector3(origin.x, 0f, origin.z), new Vector3(pos.x, 0f, pos.z));
                float delay = Mathf.Clamp(dist * 0.055f, 0f, 0.42f);

                GameObject tileRing = CreateMeshObject($"TileShimmer_{i}", container.transform, GetRippleDiscMesh(), mat);
                tileRing.transform.position = pos + Vector3.up * 0.16f;
                tileRing.transform.localScale = Vector3.zero;
                rings.Add((tileRing.transform, delay));
            }

            float elapsed = 0f;
            const float total = 1.05f;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;
                for (int i = 0; i < rings.Count; i++)
                {
                    float localT = Mathf.Clamp01((elapsed - rings[i].delay) / 0.55f);
                    float scale = localT > 0f && localT < 1f ? Mathf.Lerp(0.4f, 1.95f, localT) : 0f;
                    rings[i].tr.localScale = new Vector3(scale, 1f, scale);
                }
                mat.SetFloat(PropAlpha, Mathf.Sin(Mathf.Clamp01(elapsed / total) * Mathf.PI) * 0.72f);
                yield return null;
            }

            Destroy(mat);
            Destroy(container);
        }

        private IEnumerator ReactiveBlockRoutine(LegendVfxTheme theme, Vector3 legendPos, Vector3 blockedPos)
        {
            theme = theme ?? new LegendVfxTheme();
            var root = new GameObject("VFX_LegendBlockWard");
            root.transform.position = blockedPos + Vector3.up * 0.18f;

            Material ringMat = CreateAuraMaterial(theme, mode: 1f, intensity: 2.1f, scrollSpeed: 2.6f, streaks: 6f);
            GameObject ring = CreateMeshObject("Ward_Ring", root.transform, GetRippleDiscMesh(), ringMat);
            CreateGlowParticles(root.transform, theme, burstCount: 22, radius: 0.6f, riseSpeed: 1.9f);

            // Optional brief pulse at Legend host to visually connect source -> protected neighbor
            Material hostMat = null;
            GameObject hostRing = null;
            if (Vector3.Distance(legendPos, blockedPos) > 0.5f)
            {
                hostMat = CreateAuraMaterial(theme, mode: 1f, intensity: 1.5f, scrollSpeed: 2.0f, streaks: 4f);
                hostRing = CreateMeshObject("Ward_HostEcho", null, GetRippleDiscMesh(), hostMat);
                hostRing.transform.position = legendPos + Vector3.up * 0.18f;
            }

            float elapsed = 0f;
            const float duration = 0.85f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float env = Mathf.Sin(t * Mathf.PI);

                float diam = Mathf.Lerp(0.7f, 2.8f, t);
                ring.transform.localScale = new Vector3(diam, 1f, diam);
                ringMat.SetFloat(PropWaveProgress, Mathf.Lerp(0.18f, 0.90f, t));
                ringMat.SetFloat(PropAlpha, env * 0.95f);

                if (hostRing != null && hostMat != null)
                {
                    float hDiam = Mathf.Lerp(0.6f, 2.2f, t);
                    hostRing.transform.localScale = new Vector3(hDiam, 1f, hDiam);
                    hostMat.SetFloat(PropWaveProgress, Mathf.Lerp(0.25f, 0.85f, t));
                    hostMat.SetFloat(PropAlpha, env * 0.65f);
                }

                yield return null;
            }

            yield return new WaitForSeconds(0.35f);
            Destroy(ringMat);
            Destroy(root);
            if (hostMat != null) Destroy(hostMat);
            if (hostRing != null) Destroy(hostRing);
        }

        private static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static Material CreateAuraMaterial(LegendVfxTheme theme, float mode, float intensity, float scrollSpeed, float streaks)
        {
            Shader shader = ResolveAuraShader();
            var mat = new Material(shader);
            mat.SetColor(PropPrimary, theme.primaryColor);
            mat.SetColor(PropSecondary, theme.secondaryColor);
            mat.SetColor(PropAccent, theme.accentColor);
            mat.SetFloat(PropIntensity, intensity);
            mat.SetFloat(PropAlpha, 0f);
            mat.SetFloat(PropScrollSpeed, scrollSpeed);
            mat.SetFloat(PropStreakCount, streaks);
            mat.SetFloat(PropMode, mode);
            mat.SetFloat(PropWaveProgress, 0.3f);
            mat.SetFloat(PropWaveWidth, 0.25f);
            return mat;
        }

        private static Shader ResolveAuraShader()
        {
            if (cachedAuraShader != null) return cachedAuraShader;
            cachedAuraShader = Shader.Find(ShaderName)
                ?? Resources.Load<Shader>(ShaderResourcePath)
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            return cachedAuraShader;
        }

        private static ParticleSystem CreateGlowParticles(Transform parent, LegendVfxTheme theme, int burstCount, float radius, float riseSpeed)
        {
            var go = new GameObject("VFX_GlowParticles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * 0.15f;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = 1.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(riseSpeed * 0.55f, riseSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.19f);
            main.maxParticles = burstCount + 10;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(theme.primaryColor, theme.secondaryColor);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(theme.secondaryColor, 0f),
                    new GradientColorKey(theme.primaryColor, 0.45f),
                    new GradientColorKey(theme.accentColor, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.22f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.3f, 1f),
                new Keyframe(1f, 0f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (cachedGlowParticleMat == null)
            {
                Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                cachedGlowParticleMat = new Material(pShader) { name = "M_LegendGlowParticle" };
                cachedGlowParticleMat.mainTexture = GetSoftDotTexture();
                cachedGlowParticleMat.color = Color.white;
                if (cachedGlowParticleMat.HasProperty("_Surface")) cachedGlowParticleMat.SetFloat("_Surface", 1f);
                if (cachedGlowParticleMat.HasProperty("_Blend")) cachedGlowParticleMat.SetFloat("_Blend", 2f); // Additive
            }
            renderer.sharedMaterial = cachedGlowParticleMat;

            ps.Play();
            return ps;
        }

        private static Texture2D GetSoftDotTexture()
        {
            if (cachedSoftDotTex != null) return cachedSoftDotTex;
            const int size = 64;
            cachedSoftDotTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "T_LegendSoftGlowDot",
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    // Subtle 4-point star sparkle blended with radial glow
                    float radial = Mathf.Clamp01(1f - dist);
                    float star = Mathf.Clamp01(1f - Mathf.Min(Mathf.Abs(dx) * 3.5f + Mathf.Abs(dy) * 0.85f,
                                                              Mathf.Abs(dy) * 3.5f + Mathf.Abs(dx) * 0.85f));
                    float a = Mathf.Clamp01(Mathf.Pow(radial, 2.2f) * 0.82f + Mathf.Pow(star, 2.5f) * 0.55f);
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }
            cachedSoftDotTex.SetPixels32(pixels);
            cachedSoftDotTex.Apply(false, true);
            return cachedSoftDotTex;
        }

        private static Mesh GetPillarMesh()
        {
            if (cachedPillarMesh != null) return cachedPillarMesh;

            const int segs = 28;
            const float bottomR = 0.65f;
            const float topR = 0.92f;
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float rad = u * Mathf.PI * 2f;
                float c = Mathf.Cos(rad);
                float s = Mathf.Sin(rad);
                Vector3 n = new Vector3(c, 0f, s);

                int idx = i * 2;
                verts[idx] = new Vector3(c * bottomR, 0f, s * bottomR);
                norms[idx] = n;
                uvs[idx] = new Vector2(u, 0f);

                verts[idx + 1] = new Vector3(c * topR, 1f, s * topR);
                norms[idx + 1] = n;
                uvs[idx + 1] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int b0 = i * 2;
                int t0 = b0 + 1;
                int b1 = b0 + 2;
                int t1 = b0 + 3;

                tris[ti++] = b0;
                tris[ti++] = t0;
                tris[ti++] = t1;
                tris[ti++] = b0;
                tris[ti++] = t1;
                tris[ti++] = b1;
            }

            cachedPillarMesh = new Mesh { name = "SM_VFX_LightPillar" };
            cachedPillarMesh.vertices = verts;
            cachedPillarMesh.normals = norms;
            cachedPillarMesh.uv = uvs;
            cachedPillarMesh.triangles = tris;
            cachedPillarMesh.RecalculateBounds();
            return cachedPillarMesh;
        }

        private static Mesh GetRippleDiscMesh()
        {
            if (cachedRippleDiscMesh != null) return cachedRippleDiscMesh;

            cachedRippleDiscMesh = new Mesh { name = "SM_VFX_AuraRippleRing" };
            cachedRippleDiscMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3(0.5f, 0f, -0.5f),
                new Vector3(0.5f, 0f, 0.5f),
                new Vector3(-0.5f, 0f, 0.5f)
            };
            cachedRippleDiscMesh.normals = new[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };
            cachedRippleDiscMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            cachedRippleDiscMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            cachedRippleDiscMesh.RecalculateBounds();
            return cachedRippleDiscMesh;
        }
    }
}
