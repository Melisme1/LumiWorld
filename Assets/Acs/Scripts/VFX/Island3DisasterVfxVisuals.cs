using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Shared procedural mesh, painted VFX texture loader, and particle helpers for Island 3 VFX.
    /// Keeps all resources lightweight, headless-safe, and reset cleanly across domain reloads.
    /// </summary>
    internal static class Island3VfxMeshFactory
    {
        private static Texture2D cachedSoftCircleTex;
        private static Texture2D cachedCloudPuffTex;
        private static Texture2D cachedWindStreakTex;
        private static Texture2D cachedFireStreakTex;
        private static Material cachedAlphaParticleMat;
        private static Material cachedAdditiveParticleMat;
        private static Material cachedCloudSmokeMat;
        private static Material cachedFireTrailMat;
        private static Mesh cachedDomeMesh;
        private static Mesh cachedImpactQuadMesh;
        private static Mesh cachedSphereMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cachedSoftCircleTex = null;
            cachedCloudPuffTex = null;
            cachedWindStreakTex = null;
            cachedFireStreakTex = null;
            cachedAlphaParticleMat = null;
            cachedAdditiveParticleMat = null;
            cachedCloudSmokeMat = null;
            cachedFireTrailMat = null;
            cachedDomeMesh = null;
            cachedImpactQuadMesh = null;
            cachedSphereMesh = null;
        }

        /// <summary>
        /// Safely configures VelocityOverLifetime with ALL 7 curves locked to TwoConstants mode.
        /// Prevents Unity's "Particle Velocity curves must all be in the same mode" runtime error.
        /// </summary>
        public static void ConfigureVelocityOverLifetime(
            ParticleSystem ps,
            float xMin = 0f, float xMax = 0f,
            float yMin = 0f, float yMax = 0f,
            float zMin = 0f, float zMax = 0f,
            float orbitalYMin = 0f, float orbitalYMax = 0f,
            float radialMin = 0f, float radialMax = 0f)
        {
            if (ps == null) return;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(xMin, xMax);
            vel.y = new ParticleSystem.MinMaxCurve(yMin, yMax);
            vel.z = new ParticleSystem.MinMaxCurve(zMin, zMax);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(orbitalYMin, orbitalYMax);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalOffsetX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalOffsetY = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalOffsetZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.radial = new ParticleSystem.MinMaxCurve(radialMin, radialMax);
            vel.speedModifier = new ParticleSystem.MinMaxCurve(1f, 1f);
        }

        public static Material LoadMaterial(string resourcePath, string fallbackShaderName)
        {
            Material loaded = Resources.Load<Material>(resourcePath);
            if (loaded != null && loaded.shader != null && loaded.shader.isSupported)
                return loaded;

            Shader shader = Shader.Find(fallbackShaderName);
            if (shader != null && shader.isSupported)
                return new Material(shader);

            return null;
        }

        public static Material CreateFallbackTransparentMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.renderQueue = (int)RenderQueue.Transparent;
            return mat;
        }

        public static Texture2D GetPaintedWindStreakTexture()
        {
            if (cachedWindStreakTex != null) return cachedWindStreakTex;
            cachedWindStreakTex = Resources.Load<Texture2D>("VFX/Textures/T_VFX_SandWindStreak");
            return cachedWindStreakTex;
        }

        public static Texture2D GetPaintedFireStreakTexture()
        {
            if (cachedFireStreakTex != null) return cachedFireStreakTex;
            cachedFireStreakTex = Resources.Load<Texture2D>("VFX/Textures/T_VFX_FireStreak");
            return cachedFireStreakTex;
        }

        public static Texture2D GetSoftCircleTexture()
        {
            if (cachedSoftCircleTex != null) return cachedSoftCircleTex;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "VFX_SoftCircleTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            float inv = 1f / (size - 1f);
            for (int y = 0; y < size; y++)
            {
                float ny = y * inv * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            cachedSoftCircleTex = tex;
            return cachedSoftCircleTex;
        }

        /// <summary>Loads our hand-painted stylized cumulus smoke puff sprite (with safe procedural fallback).</summary>
        public static Texture2D GetCloudPuffTexture()
        {
            if (cachedCloudPuffTex != null) return cachedCloudPuffTex;

            Texture2D painted = Resources.Load<Texture2D>("VFX/Textures/T_VFX_StylizedSmokePuff");
            if (painted != null)
            {
                cachedCloudPuffTex = painted;
                return cachedCloudPuffTex;
            }

            const int size = 96;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "VFX_StylizedCloudPuffFallback",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Vector3[] lobes =
            {
                new Vector3(0.00f,  0.04f, 0.56f),
                new Vector3(-0.28f, -0.06f, 0.42f),
                new Vector3( 0.28f, -0.08f, 0.42f),
                new Vector3(-0.14f,  0.22f, 0.38f),
                new Vector3( 0.16f,  0.20f, 0.36f)
            };
            var pixels = new Color32[size * size];
            float inv = 1f / (size - 1f);
            for (int y = 0; y < size; y++)
            {
                float ny = y * inv * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv * 2f - 1f;
                    float density = 0f;
                    for (int i = 0; i < lobes.Length; i++)
                    {
                        float dx = nx - lobes[i].x;
                        float dy = ny - lobes[i].y;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / lobes[i].z;
                        float v = Mathf.Clamp01(1f - d);
                        density = Mathf.Max(density, v * v * (3f - 2f * v));
                    }
                    float shade = Mathf.Lerp(0.76f, 1.0f, Mathf.Clamp01(ny * 0.5f + 0.55f));
                    byte rgb = (byte)Mathf.RoundToInt(shade * 255f);
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(density * 1.1f) * 255f);
                    pixels[y * size + x] = new Color32(rgb, rgb, rgb, alpha);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            cachedCloudPuffTex = tex;
            return cachedCloudPuffTex;
        }

        public static Material GetSoftParticleMaterial(bool additive)
        {
            if (additive && cachedAdditiveParticleMat != null) return cachedAdditiveParticleMat;
            if (!additive && cachedAlphaParticleMat != null) return cachedAlphaParticleMat;

            Material mat = CreateParticleUnlitMaterial(GetSoftCircleTexture(), additive);
            if (additive) cachedAdditiveParticleMat = mat;
            else cachedAlphaParticleMat = mat;
            return mat;
        }

        public static Material GetCloudSmokeMaterial()
        {
            if (cachedCloudSmokeMat != null) return cachedCloudSmokeMat;
            cachedCloudSmokeMat = CreateParticleUnlitMaterial(GetCloudPuffTexture(), additive: false);
            return cachedCloudSmokeMat;
        }

        public static Material GetFireTrailMaterial()
        {
            if (cachedFireTrailMat != null) return cachedFireTrailMat;
            Texture2D fireTex = GetPaintedFireStreakTexture() ?? GetSoftCircleTexture();
            // Alpha-blended blazing painted flame trail reads crisply even against bright cyan ocean!
            cachedFireTrailMat = CreateParticleUnlitMaterial(fireTex, additive: false);
            if (cachedFireTrailMat.HasProperty("_BaseColor"))
                cachedFireTrailMat.SetColor("_BaseColor", new Color(1.35f, 1.15f, 0.95f, 1f));
            return cachedFireTrailMat;
        }

        private static Material CreateParticleUnlitMaterial(Texture2D tex, bool additive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                            Shader.Find("Particles/Standard Unlit") ??
                            Shader.Find("Sprites/Default");
            var mat = new Material(shader)
            {
                name = additive ? "VFX_SharedParticleAdd" : "VFX_SharedParticleAlpha"
            };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent + (additive ? 22 : 14);
            return mat;
        }

        /// <summary>Builds a curved 3D wind/sand ribbon mesh with smooth tapered width and outward normals.</summary>
        public static Mesh BuildHelixRibbonMesh(
            int segments,
            float arcRadians,
            float radiusStart,
            float radiusEnd,
            float heightStart,
            float heightEnd,
            float widthMin,
            float widthMax,
            float tiltRadians,
            float yWaveAmp)
        {
            segments = Mathf.Max(8, segments);
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float angle = u * arcRadians;
                float r = Mathf.Lerp(radiusStart, radiusEnd, u);
                float y = Mathf.Lerp(heightStart, heightEnd, u) + Mathf.Sin(u * Mathf.PI * 2f) * yWaveAmp;

                Vector3 center = new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0.12f, Mathf.Cos(angle)).normalized;
                Vector3 upDir = Vector3.Cross(tangent, radial).normalized;
                Vector3 bandDir = (upDir * Mathf.Cos(tiltRadians) + radial * Mathf.Sin(tiltRadians)).normalized;
                Vector3 normal = Vector3.Cross(bandDir, tangent).normalized;

                float profile = Mathf.Sin(u * Mathf.PI);
                float halfW = Mathf.Lerp(widthMin, widthMax, profile) * 0.5f;

                int vi = i * 2;
                verts[vi] = center - bandDir * halfW;
                verts[vi + 1] = center + bandDir * halfW;
                norms[vi] = normal;
                norms[vi + 1] = normal;
                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);
                colors[vi] = Color.white;
                colors[vi + 1] = Color.white;

                if (i < segments)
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

            var mesh = new Mesh { name = "VFX_HelixRibbon" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds an organic sculpted 3D spline ribbon along arbitrary Catmull-Rom control points.
        /// Produces natural sweeping windswept S-curves & dune-hugging veils instead of rigid circles.
        /// </summary>
        public static Mesh BuildSplineRibbonMesh(
            Vector3[] controlPoints,
            int subdivisions,
            float widthStart,
            float widthPeak,
            float widthEnd,
            float bankRadiansStart,
            float bankRadiansEnd,
            float edgeAlpha = 1f)
        {
            if (controlPoints == null || controlPoints.Length < 2) return null;
            subdivisions = Mathf.Max(16, subdivisions);
            int vertCount = (subdivisions + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var tris = new int[subdivisions * 6];

            for (int i = 0; i <= subdivisions; i++)
            {
                float u = i / (float)subdivisions;
                Vector3 pos = EvaluateCatmullRom(controlPoints, u);
                Vector3 posNext = EvaluateCatmullRom(controlPoints, Mathf.Min(1f, u + 0.015f));
                Vector3 posPrev = EvaluateCatmullRom(controlPoints, Mathf.Max(0f, u - 0.015f));
                Vector3 tangent = (posNext - posPrev).normalized;
                if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.forward;

                Vector3 side = Vector3.Cross(Vector3.up, tangent);
                if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
                side.Normalize();
                Vector3 binormal = Vector3.Cross(tangent, side).normalized;

                float bank = Mathf.Lerp(bankRadiansStart, bankRadiansEnd, u);
                Vector3 bandDir = (side * Mathf.Cos(bank) + binormal * Mathf.Sin(bank)).normalized;
                Vector3 normal = Vector3.Cross(bandDir, tangent).normalized;

                // Smooth organic width taper: flares wide through the sweep, feathers cleanly at ends
                float env = Mathf.Sin(u * Mathf.PI);
                float baseW = u < 0.5f
                    ? Mathf.Lerp(widthStart, widthPeak, Mathf.SmoothStep(0f, 1f, u * 2f))
                    : Mathf.Lerp(widthPeak, widthEnd, Mathf.SmoothStep(0f, 1f, (u - 0.5f) * 2f));
                float halfW = baseW * Mathf.Lerp(0.45f, 1f, env) * 0.5f;

                int vi = i * 2;
                verts[vi] = pos - bandDir * halfW;
                verts[vi + 1] = pos + bandDir * halfW;
                norms[vi] = normal;
                norms[vi + 1] = normal;
                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);
                colors[vi] = new Color(1f, 1f, 1f, edgeAlpha);
                colors[vi + 1] = new Color(1f, 1f, 1f, edgeAlpha);

                if (i < subdivisions)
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

            var mesh = new Mesh { name = "VFX_OrganicSplineRibbon" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 EvaluateCatmullRom(Vector3[] pts, float t)
        {
            int count = pts.Length;
            float scaled = Mathf.Clamp01(t) * (count - 1);
            int seg = Mathf.Min(count - 2, Mathf.FloorToInt(scaled));
            float u = scaled - seg;

            Vector3 p0 = pts[Mathf.Max(0, seg - 1)];
            Vector3 p1 = pts[seg];
            Vector3 p2 = pts[Mathf.Min(count - 1, seg + 1)];
            Vector3 p3 = pts[Mathf.Min(count - 1, seg + 2)];

            float u2 = u * u;
            float u3 = u2 * u;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * u +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
        }

        /// <summary>Builds a flat hollow annulus ring (used for Sandstorm perimeter haze & Heatwave ground glow ring).</summary>
        public static Mesh BuildHollowAnnulusMesh(int segments, float innerRadius, float outerRadius, float uvRepeat = 2f)
        {
            segments = Mathf.Max(16, segments);
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);

                int vi = i * 2;
                verts[vi] = new Vector3(ca * innerRadius, 0f, sa * innerRadius);
                verts[vi + 1] = new Vector3(ca * outerRadius, 0f, sa * outerRadius);
                norms[vi] = Vector3.up;
                norms[vi + 1] = Vector3.up;
                uvs[vi] = new Vector2(u * uvRepeat, 0f);
                uvs[vi + 1] = new Vector2(u * uvRepeat, 1f);
                colors[vi] = Color.white;
                colors[vi + 1] = Color.white;

                if (i < segments)
                {
                    int ti = i * 6;
                    tris[ti] = vi;
                    tris[ti + 1] = vi + 2;
                    tris[ti + 2] = vi + 1;
                    tris[ti + 3] = vi + 2;
                    tris[ti + 4] = vi + 3;
                    tris[ti + 5] = vi + 1;
                }
            }

            var mesh = new Mesh { name = "VFX_HollowAnnulus" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Unit hemisphere dome (radius=1, height=1) with clean base-to-apex uv.y for Option H1 Solar Mirage Dome.</summary>
        public static Mesh GetHemisphereDomeMesh()
        {
            if (cachedDomeMesh != null) return cachedDomeMesh;

            const int lonSegs = 48;
            const int latSegs = 22;
            int vertCount = (lonSegs + 1) * (latSegs + 1);
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var tris = new int[lonSegs * latSegs * 6];

            int vIdx = 0;
            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = lat / (float)latSegs;
                float phi = v * (Mathf.PI * 0.5f);
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    float x = cosPhi * Mathf.Cos(theta);
                    float y = sinPhi;
                    float z = cosPhi * Mathf.Sin(theta);

                    verts[vIdx] = new Vector3(x, y, z);
                    norms[vIdx] = new Vector3(x, y, z).normalized;
                    uvs[vIdx] = new Vector2(u, v);
                    colors[vIdx] = Color.white;
                    vIdx++;
                }
            }

            int tIdx = 0;
            int ringStride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * ringStride + lon;
                    int b = a + ringStride;
                    int c = a + 1;
                    int d = b + 1;

                    tris[tIdx++] = a;
                    tris[tIdx++] = c;
                    tris[tIdx++] = b;
                    tris[tIdx++] = c;
                    tris[tIdx++] = d;
                    tris[tIdx++] = b;
                }
            }

            var mesh = new Mesh { name = "VFX_HeatwaveHemisphereDome" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            cachedDomeMesh = mesh;
            return cachedDomeMesh;
        }

        public static Mesh BuildVerticalWispMesh(int heightSegments, float width, float height, float phaseSeed)
        {
            heightSegments = Mathf.Max(6, heightSegments);
            int vertCount = (heightSegments + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var tris = new int[heightSegments * 6];

            for (int i = 0; i <= heightSegments; i++)
            {
                float v = i / (float)heightSegments;
                float halfW = width * 0.5f * Mathf.Lerp(0.75f, 1.32f, Mathf.Sin(v * Mathf.PI));
                float y = v * height;

                int vi = i * 2;
                verts[vi] = new Vector3(-halfW, y, 0f);
                verts[vi + 1] = new Vector3(halfW, y, 0f);
                norms[vi] = Vector3.back;
                norms[vi + 1] = Vector3.back;
                uvs[vi] = new Vector2(0f, v);
                uvs[vi + 1] = new Vector2(1f, v);
                colors[vi] = new Color(phaseSeed, 1f, 1f, 1f);
                colors[vi + 1] = new Color(phaseSeed, 1f, 1f, 1f);

                if (i < heightSegments)
                {
                    int ti = i * 6;
                    tris[ti] = vi;
                    tris[ti + 1] = vi + 2;
                    tris[ti + 2] = vi + 1;
                    tris[ti + 3] = vi + 2;
                    tris[ti + 4] = vi + 3;
                    tris[ti + 5] = vi + 1;
                }
            }

            var mesh = new Mesh { name = "VFX_HeatwaveVerticalWisp" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh GetImpactQuadMesh()
        {
            if (cachedImpactQuadMesh != null) return cachedImpactQuadMesh;
            var mesh = new Mesh { name = "VFX_ImpactCrackQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-1f, 0f, -1f),
                new Vector3( 1f, 0f, -1f),
                new Vector3(-1f, 0f,  1f),
                new Vector3( 1f, 0f,  1f)
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            cachedImpactQuadMesh = mesh;
            return cachedImpactQuadMesh;
        }

        public static Mesh GetUnitSphereMesh()
        {
            if (cachedSphereMesh != null) return cachedSphereMesh;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mf = temp.GetComponent<MeshFilter>();
            cachedSphereMesh = mf != null ? mf.sharedMesh : null;
            Object.Destroy(temp);
            return cachedSphereMesh;
        }
    }

    internal interface IIsland3DisasterVfxController
    {
        void SyncTiles(List<GameObject> tiles);
        void BeginDismiss();
    }

    /// <summary>
    /// Studio-grade organic Sandstorm 3D VFX matching locked Sandstorm mockup:
    /// sculpted asymmetrical Catmull-Rom sweeping S-curve wind-sand ribbons (NO rigid circular hoops!)
    /// + broad low dune-hugging translucent golden sand veils keeping center ~55% open
    /// + flowing directional golden sand-cloud wisps & glittering wind-driven grains.
    /// </summary>
    internal sealed class SandstormClusterVfx : MonoBehaviour, IIsland3DisasterVfxController
    {
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropPhaseOffset = Shader.PropertyToID("_PhaseOffset");
        private static readonly int PropStreakTex = Shader.PropertyToID("_StreakTex");

        private readonly List<Transform> swayPivots = new List<Transform>();
        private readonly List<float> swayPhase = new List<float>();
        private readonly List<float> baseWeights = new List<float>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<ParticleSystem> particleSystems = new List<ParticleSystem>();

        private Transform clusterRoot;
        private float clusterRadius = 2.0f;
        private float fadeAlpha;
        private float windTime;
        private bool dismissing;

        public void Initialize(List<GameObject> tiles)
        {
            clusterRoot = new GameObject("SandstormClusterRoot").transform;
            clusterRoot.SetParent(transform, false);
            BuildStormLayers();
            SyncTiles(tiles);
        }

        public void SyncTiles(List<GameObject> tiles)
        {
            if (tiles == null || tiles.Count == 0) return;

            Vector3 sum = Vector3.zero;
            float maxY = float.MinValue;
            int valid = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                if (tile == null) continue;
                var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
                Vector3 pos = tile.transform.position;
                sum += new Vector3(pos.x, 0f, pos.z);
                if (height > maxY) maxY = height;
                valid++;
            }
            if (valid == 0) return;

            Vector3 centroid = sum / valid;
            float maxDist = 0f;
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                if (tile == null) continue;
                Vector3 pos = tile.transform.position;
                float d = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(centroid.x, centroid.z));
                if (d > maxDist) maxDist = d;
            }

            clusterRadius = Mathf.Clamp(maxDist + 1.15f, 1.55f, 3.95f);
            transform.position = new Vector3(centroid.x, maxY + 0.08f, centroid.z);
            float normalizedScale = clusterRadius / 2.25f;
            clusterRoot.localScale = new Vector3(normalizedScale, Mathf.Clamp(normalizedScale, 0.90f, 1.40f), normalizedScale);
        }

        public void BeginDismiss()
        {
            if (dismissing) return;
            dismissing = true;
            for (int i = 0; i < particleSystems.Count; i++)
            {
                if (particleSystems[i] != null)
                    particleSystems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void BuildStormLayers()
        {
            Material baseMat = Island3VfxMeshFactory.LoadMaterial(
                "VFX/Mat_VFX_SandstormRibbon",
                "LumiWorld/VFX/StylizedWindRibbon");
            Texture2D streakTex = Island3VfxMeshFactory.GetPaintedWindStreakTexture();

            // 1. HERO ORGANIC S-CURVE GUST: sweeps in low around the perimeter, then curls gracefully upward in an asymmetric painterly hook!
            Vector3[] heroGust =
            {
                new Vector3(-2.65f, 0.14f, -0.75f),
                new Vector3(-1.55f, 0.18f, -1.92f),
                new Vector3( 0.55f, 0.24f, -2.05f),
                new Vector3( 2.15f, 0.42f, -0.75f),
                new Vector3( 2.05f, 0.88f,  1.25f),
                new Vector3( 0.55f, 1.55f,  2.10f),
                new Vector3(-1.05f, 2.25f,  1.45f),
                new Vector3(-0.35f, 2.75f,  0.15f),
                new Vector3( 0.85f, 2.55f, -0.45f)
            };
            AddOrganicSandRibbon("SandstormHeroSCurve", heroGust, 52, 0.38f, 1.35f, 0.16f, 0.18f, 0.85f, 0.84f, 0.0f, baseMat, streakTex);

            // 2. BROAD LOW DUNE-HUGGING VEIL A (near-horizontal backlit sand sheet sweeping across left/front hexes, center stays open!)
            Vector3[] lowVeilA =
            {
                new Vector3(-2.55f, 0.10f,  0.85f),
                new Vector3(-2.10f, 0.14f, -1.25f),
                new Vector3(-0.35f, 0.18f, -2.28f),
                new Vector3( 1.65f, 0.22f, -1.68f),
                new Vector3( 2.55f, 0.34f,  0.15f),
                new Vector3( 1.75f, 0.62f,  1.88f)
            };
            AddOrganicSandRibbon("SandstormLowVeilA", lowVeilA, 42, 0.52f, 1.52f, 0.42f, 0.08f, 0.28f, 0.62f, 2.1f, baseMat, streakTex);

            // 3. BROAD LOW DUNE-HUGGING VEIL B (sweeps around back/upper-left side with organic upward lift)
            Vector3[] lowVeilB =
            {
                new Vector3( 2.48f, 0.12f, -0.55f),
                new Vector3( 1.92f, 0.22f,  1.42f),
                new Vector3( 0.15f, 0.36f,  2.26f),
                new Vector3(-1.72f, 0.56f,  1.65f),
                new Vector3(-2.45f, 0.92f,  0.05f),
                new Vector3(-1.65f, 1.48f, -1.35f)
            };
            AddOrganicSandRibbon("SandstormLowVeilB", lowVeilB, 42, 0.48f, 1.38f, 0.26f, 0.12f, 0.52f, 0.60f, 4.3f, baseMat, streakTex);

            // 4. SECONDARY HIGH CURLING EDDY FILAMENT (adds rich depth & natural turbulence like the mockup)
            Vector3[] eddyGust =
            {
                new Vector3(-1.95f, 0.32f, -1.45f),
                new Vector3( 0.25f, 0.52f, -1.85f),
                new Vector3( 1.95f, 0.85f, -0.35f),
                new Vector3( 1.35f, 1.42f,  1.55f),
                new Vector3(-0.65f, 1.88f,  1.65f),
                new Vector3(-1.55f, 2.18f,  0.45f)
            };
            AddOrganicSandRibbon("SandstormEddyFilament", eddyGust, 40, 0.22f, 0.82f, 0.14f, 0.42f, 0.95f, 0.72f, 6.7f, baseMat, streakTex);

            // 5. SOFT PERIMETER GROUND SAND-FOG RING (hollow center r < 1.18 keeps Oasis/biome clearly visible)
            Mesh annulus = Island3VfxMeshFactory.BuildHollowAnnulusMesh(48, innerRadius: 1.18f, outerRadius: 2.60f, uvRepeat: 2.2f);
            ownedMeshes.Add(annulus);
            var hazeGo = new GameObject("SandstormGroundSandVeil");
            hazeGo.transform.SetParent(clusterRoot, false);
            hazeGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            hazeGo.AddComponent<MeshFilter>().sharedMesh = annulus;
            var hazeMr = hazeGo.AddComponent<MeshRenderer>();
            hazeMr.shadowCastingMode = ShadowCastingMode.Off;
            hazeMr.receiveShadows = false;
            hazeMr.allowOcclusionWhenDynamic = false;
            Material hazeMat = baseMat != null
                ? new Material(baseMat)
                : Island3VfxMeshFactory.CreateFallbackTransparentMaterial(new Color(0.95f, 0.74f, 0.34f, 0.35f));
            if (streakTex != null && hazeMat.HasProperty(PropStreakTex) && hazeMat.GetTexture(PropStreakTex) == null)
                hazeMat.SetTexture(PropStreakTex, streakTex);
            hazeMat.SetFloat(PropPhaseOffset, 8.9f);
            hazeMat.SetFloat(PropAlpha, 0f);
            hazeMr.sharedMaterial = hazeMat;
            swayPivots.Add(hazeGo.transform);
            swayPhase.Add(9.2f);
            baseWeights.Add(0.40f);
            ownedMaterials.Add(hazeMat);

            // Particle Layer 1: Sparkling sunlit sand grains whipping briskly around & across the dune perimeter
            particleSystems.Add(CreateFlowingSandParticles(
                "SandWindSparkles",
                rate: 56f,
                minSize: 0.055f,
                maxSize: 0.135f,
                orbitalSpeed: 2.4f,
                crossWindX: 1.35f,
                riseMin: 0.25f,
                riseMax: 0.78f,
                additive: true,
                colA: new Color(1f, 0.96f, 0.78f, 0.95f),
                colB: new Color(0.98f, 0.75f, 0.30f, 0.88f)));

            // Particle Layer 2: Soft translucent golden sand-dust clouds skimming across the outer rim
            particleSystems.Add(CreateFlowingSandParticles(
                "SandBillowingDust",
                rate: 22f,
                minSize: 0.75f,
                maxSize: 1.45f,
                orbitalSpeed: 1.15f,
                crossWindX: 0.95f,
                riseMin: 0.08f,
                riseMax: 0.34f,
                additive: false,
                colA: new Color(0.96f, 0.78f, 0.42f, 0.24f),
                colB: new Color(0.90f, 0.65f, 0.28f, 0.18f)));
        }

        private void AddOrganicSandRibbon(
            string goName,
            Vector3[] points,
            int subdivisions,
            float wStart,
            float wPeak,
            float wEnd,
            float bankStart,
            float bankEnd,
            float alphaWeight,
            float phase,
            Material baseMat,
            Texture2D streakTex)
        {
            Mesh mesh = Island3VfxMeshFactory.BuildSplineRibbonMesh(
                points, subdivisions, wStart, wPeak, wEnd, bankStart, bankEnd, 1f);
            if (mesh == null) return;
            ownedMeshes.Add(mesh);

            var go = new GameObject(goName);
            go.transform.SetParent(clusterRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;

            Material mat = baseMat != null
                ? new Material(baseMat)
                : Island3VfxMeshFactory.CreateFallbackTransparentMaterial(new Color(0.96f, 0.74f, 0.34f, 0.72f));
            if (streakTex != null && mat.HasProperty(PropStreakTex) && mat.GetTexture(PropStreakTex) == null)
                mat.SetTexture(PropStreakTex, streakTex);
            mat.SetFloat(PropPhaseOffset, phase);
            mat.SetFloat(PropAlpha, 0f);
            mr.sharedMaterial = mat;

            swayPivots.Add(go.transform);
            swayPhase.Add(phase);
            baseWeights.Add(alphaWeight);
            ownedMaterials.Add(mat);
        }

        private ParticleSystem CreateFlowingSandParticles(
            string goName,
            float rate,
            float minSize,
            float maxSize,
            float orbitalSpeed,
            float crossWindX,
            float riseMin,
            float riseMax,
            bool additive,
            Color colA,
            Color colB)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(clusterRoot, false);
            go.transform.localPosition = new Vector3(0f, 0.22f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 140;
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = 2.02f;
            shape.donutRadius = 0.55f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(
                ps,
                xMin: crossWindX * 0.4f, xMax: crossWindX,
                yMin: riseMin, yMax: riseMax,
                zMin: -0.35f, zMax: 0.45f,
                orbitalYMin: orbitalSpeed * 0.75f, orbitalYMax: orbitalSpeed * 1.15f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.20f), new GradientAlphaKey(0.80f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = additive
                ? Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true)
                : Island3VfxMeshFactory.GetCloudSmokeMaterial();
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            windTime += dt;
            if (!dismissing)
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 1f, dt / 0.45f);
            }
            else
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, dt / 0.60f);
                if (fadeAlpha <= 0.001f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            // Gentle organic drift + breathing gust oscillation instead of rigid carousel hoop spinning!
            if (clusterRoot != null)
            {
                clusterRoot.Rotate(Vector3.up, 14f * dt, Space.Self);
            }

            for (int i = 0; i < swayPivots.Count; i++)
            {
                if (swayPivots[i] != null)
                {
                    float ph = swayPhase[i];
                    float bobY = Mathf.Sin(windTime * 1.45f + ph) * 0.07f;
                    float tiltX = Mathf.Sin(windTime * 1.15f + ph * 0.7f) * 3.5f;
                    float tiltZ = Mathf.Cos(windTime * 0.95f + ph * 1.1f) * 3.5f;
                    swayPivots[i].localPosition = new Vector3(0f, (i == swayPivots.Count - 1 ? 0.05f : 0f) + bobY, 0f);
                    swayPivots[i].localRotation = Quaternion.Euler(tiltX, Mathf.Sin(windTime * 0.55f + ph) * 14f, tiltZ);
                }

                if (i < ownedMaterials.Count && ownedMaterials[i] != null)
                {
                    float gustPulse = 0.86f + 0.14f * Mathf.Sin(windTime * 2.2f + swayPhase[i]);
                    ownedMaterials[i].SetFloat(PropAlpha, fadeAlpha * baseWeights[i] * gustPulse);
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedMaterials.Count; i++)
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            for (int i = 0; i < ownedMeshes.Count; i++)
                if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
        }
    }

    /// <summary>
    /// LOCKED Option H1 — Solar Mirage Thermal Dome:
    /// Crystal-clear interior hemisphere dome + warm amber-coral Fresnel rim + sunlit specular crescent
    /// + luminous ground-contact thermal ring + 12 painted curly rising heat-air wisps + drifting sun-sparks.
    /// </summary>
    internal sealed class HeatwaveDomeVfx : MonoBehaviour, IIsland3DisasterVfxController
    {
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropMode = Shader.PropertyToID("_Mode");
        private static readonly int PropWispTex = Shader.PropertyToID("_WispTex");

        private Transform domeTransform;
        private Transform groundRingTransform;
        private Transform wispsRoot;
        private Material domeMaterial;
        private Material wispMaterial;
        private Material groundRingMaterial;
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private ParticleSystem sparkParticles;

        private float targetRadius = 2.6f;
        private float targetHeight = 2.4f;
        private float fadeAlpha;
        private bool dismissing;

        public void Initialize(List<GameObject> tiles)
        {
            BuildDomeAndWisps();
            SyncTiles(tiles);
        }

        public void SyncTiles(List<GameObject> tiles)
        {
            if (tiles == null || tiles.Count == 0) return;

            Vector3 sum = Vector3.zero;
            float maxY = float.MinValue;
            int valid = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                if (tile == null) continue;
                var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
                Vector3 pos = tile.transform.position;
                sum += new Vector3(pos.x, 0f, pos.z);
                if (height > maxY) maxY = height;
                valid++;
            }
            if (valid == 0) return;

            Vector3 centroid = sum / valid;
            float maxDist = 0f;
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                if (tile == null) continue;
                Vector3 pos = tile.transform.position;
                float d = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(centroid.x, centroid.z));
                if (d > maxDist) maxDist = d;
            }

            targetRadius = Mathf.Clamp(maxDist + 1.15f, 1.95f, 5.45f);
            targetHeight = Mathf.Clamp(targetRadius * 0.86f, 2.05f, 4.35f);
            transform.position = new Vector3(centroid.x, maxY + 0.04f, centroid.z);

            if (wispsRoot != null)
            {
                float wScale = targetRadius / 2.6f;
                wispsRoot.localScale = new Vector3(wScale, Mathf.Clamp(targetHeight / 2.2f, 0.90f, 1.75f), wScale);
            }
            if (sparkParticles != null)
            {
                var shape = sparkParticles.shape;
                shape.radius = targetRadius * 0.98f;
            }
        }

        public void BeginDismiss()
        {
            if (dismissing) return;
            dismissing = true;
            if (sparkParticles != null)
                sparkParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void BuildDomeAndWisps()
        {
            Texture2D streakTex = Island3VfxMeshFactory.GetPaintedWindStreakTexture();

            // 1. Hemisphere Dome (Option H1 Solar Mirage)
            Material baseDomeMat = Island3VfxMeshFactory.LoadMaterial(
                "VFX/Mat_VFX_HeatwaveDome",
                "LumiWorld/VFX/HeatwaveMirageDome");
            domeMaterial = baseDomeMat != null
                ? new Material(baseDomeMat)
                : Island3VfxMeshFactory.CreateFallbackTransparentMaterial(new Color(1f, 0.62f, 0.24f, 0.28f));
            if (streakTex != null && domeMaterial.HasProperty(PropWispTex) && domeMaterial.GetTexture(PropWispTex) == null)
                domeMaterial.SetTexture(PropWispTex, streakTex);
            domeMaterial.SetFloat(PropAlpha, 0f);

            var domeGo = new GameObject("SolarMirageDome");
            domeGo.transform.SetParent(transform, false);
            domeGo.AddComponent<MeshFilter>().sharedMesh = Island3VfxMeshFactory.GetHemisphereDomeMesh();
            var domeMr = domeGo.AddComponent<MeshRenderer>();
            domeMr.sharedMaterial = domeMaterial;
            domeMr.shadowCastingMode = ShadowCastingMode.Off;
            domeMr.receiveShadows = false;
            domeMr.allowOcclusionWhenDynamic = false;
            domeTransform = domeGo.transform;

            // 2. Luminous Ground-Contact Thermal Halo Ring hugging the sand tiles around dome base
            Mesh ringMesh = Island3VfxMeshFactory.BuildHollowAnnulusMesh(52, innerRadius: 0.84f, outerRadius: 1.14f, uvRepeat: 2f);
            ownedMeshes.Add(ringMesh);
            groundRingMaterial = baseDomeMat != null
                ? new Material(baseDomeMat)
                : Island3VfxMeshFactory.CreateFallbackTransparentMaterial(new Color(1f, 0.80f, 0.36f, 0.55f));
            if (streakTex != null && groundRingMaterial.HasProperty(PropWispTex) && groundRingMaterial.GetTexture(PropWispTex) == null)
                groundRingMaterial.SetTexture(PropWispTex, streakTex);
            groundRingMaterial.SetFloat(PropMode, 2f);
            groundRingMaterial.SetFloat(PropAlpha, 0f);

            var ringGo = new GameObject("SolarMirageGroundRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            ringGo.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            var ringMr = ringGo.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = groundRingMaterial;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;
            ringMr.allowOcclusionWhenDynamic = false;
            groundRingTransform = ringGo.transform;

            // 3. 12 painted curly rising thermal-air wisps distributed around the outer dome skirt
            Material baseWispMat = Island3VfxMeshFactory.LoadMaterial(
                "VFX/Mat_VFX_HeatwaveWisp",
                "LumiWorld/VFX/HeatwaveMirageDome");
            wispMaterial = baseWispMat != null
                ? new Material(baseWispMat)
                : Island3VfxMeshFactory.CreateFallbackTransparentMaterial(new Color(1f, 0.88f, 0.58f, 0.45f));
            if (streakTex != null && wispMaterial.HasProperty(PropWispTex) && wispMaterial.GetTexture(PropWispTex) == null)
                wispMaterial.SetTexture(PropWispTex, streakTex);
            wispMaterial.SetFloat(PropMode, 1f);
            wispMaterial.SetFloat(PropAlpha, 0f);

            wispsRoot = new GameObject("ThermalAirWisps").transform;
            wispsRoot.SetParent(transform, false);

            const int wispCount = 12;
            for (int i = 0; i < wispCount; i++)
            {
                float angle = (i / (float)wispCount) * Mathf.PI * 2f + (i % 2) * 0.14f;
                float r = (i % 2 == 0) ? 2.52f : 2.76f;
                float h = (i % 2 == 0) ? 1.85f : 1.45f;
                float w = (i % 2 == 0) ? 0.54f : 0.42f;

                Mesh wispMesh = Island3VfxMeshFactory.BuildVerticalWispMesh(12, w, h, i / (float)wispCount);
                ownedMeshes.Add(wispMesh);

                var wGo = new GameObject($"HeatWisp_{i}");
                wGo.transform.SetParent(wispsRoot, false);
                wGo.transform.localPosition = new Vector3(Mathf.Cos(angle) * r, 0.08f, Mathf.Sin(angle) * r);
                wGo.transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg + 90f, 0f);
                wGo.AddComponent<MeshFilter>().sharedMesh = wispMesh;

                var wMr = wGo.AddComponent<MeshRenderer>();
                wMr.sharedMaterial = wispMaterial;
                wMr.shadowCastingMode = ShadowCastingMode.Off;
                wMr.receiveShadows = false;
                wMr.allowOcclusionWhenDynamic = false;
            }

            // 4. Floating golden sun-spark motes drifting lazily upward around the dome silhouette
            var psGo = new GameObject("SolarMirageSparks");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            sparkParticles = psGo.AddComponent<ParticleSystem>();

            var main = sparkParticles.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.065f, 0.14f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 60;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.96f, 0.78f, 0.95f),
                new Color(1f, 0.74f, 0.30f, 0.90f));

            var emission = sparkParticles.emission;
            emission.rateOverTime = 18f;

            var shape = sparkParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = targetRadius * 0.98f;
            shape.radiusThickness = 0.08f;

            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(
                sparkParticles,
                xMin: -0.08f, xMax: 0.08f,
                yMin: 0.36f, yMax: 0.78f,
                zMin: -0.08f, zMax: 0.08f);

            var col = sparkParticles.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = psGo.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true);
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!dismissing)
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 1f, dt / 0.55f);
            }
            else
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, dt / 0.65f);
                if (fadeAlpha <= 0.001f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            float swell = Mathf.SmoothStep(0.76f, 1f, fadeAlpha);
            float pulse = 1f + Mathf.Sin(Time.time * 1.9f) * 0.012f;
            if (domeTransform != null)
            {
                domeTransform.localScale = new Vector3(
                    targetRadius * swell * pulse,
                    targetHeight * swell * pulse,
                    targetRadius * swell * pulse);
            }
            if (groundRingTransform != null)
            {
                float rScale = targetRadius * swell * pulse;
                groundRingTransform.localScale = new Vector3(rScale, 1f, rScale);
            }
            if (wispsRoot != null)
            {
                wispsRoot.Rotate(Vector3.up, 12f * dt, Space.Self);
            }
            if (domeMaterial != null) domeMaterial.SetFloat(PropAlpha, fadeAlpha);
            if (groundRingMaterial != null) groundRingMaterial.SetFloat(PropAlpha, fadeAlpha * 0.92f);
            if (wispMaterial != null) wispMaterial.SetFloat(PropAlpha, fadeAlpha * 0.92f);
        }

        private void OnDestroy()
        {
            if (domeMaterial != null) Destroy(domeMaterial);
            if (groundRingMaterial != null) Destroy(groundRingMaterial);
            if (wispMaterial != null) Destroy(wispMaterial);
            for (int i = 0; i < ownedMeshes.Count; i++)
                if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
        }
    }

    /// <summary>
    /// AAA Volcanic Eruption 3D VFX matching locked mockup:
    /// 1) Sculpted chunky stylized violet-charcoal smoke plume underlit in blazing molten orange-gold.
    /// 2) Blazing crater eruption fire core + sparks shooting out of VL-01 mouth.
    /// 3) Rapid parabolic lava bomb barrage with hand-painted fiery comet trails + glowing halos + 32-spark impact fountains.
    /// 4) Pulsing glowing radial molten impact fissure decals + sizzling embers & scorch smoke on affected tiles.
    /// </summary>
    internal sealed class VolcanicEruptionVfx : MonoBehaviour, IIsland3DisasterVfxController
    {
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropFlash = Shader.PropertyToID("_Flash");
        private static readonly int PropSeed = Shader.PropertyToID("_Seed");

        private sealed class TargetCrackSlot
        {
            public GameObject Tile;
            public Vector3 ImpactPos;
            public GameObject DecalGo;
            public Material DecalMat;
            public ParticleSystem SizzlePs;
            public float Flash;
        }

        private sealed class LavaBombFlight
        {
            public GameObject Root;
            public Transform CoreSpin;
            public Vector3 Start;
            public Vector3 End;
            public Vector3 SideCurveOffset;
            public float ApexHeight;
            public float Duration;
            public float Elapsed;
            public TargetCrackSlot TargetSlot;
        }

        private readonly List<TargetCrackSlot> targetSlots = new List<TargetCrackSlot>();
        private readonly List<LavaBombFlight> activeBombs = new List<LavaBombFlight>();
        private readonly List<ParticleSystem> craterParticles = new List<ParticleSystem>();

        private Vector3 craterMouthPos;
        private Material baseCrackMat;
        private Material bombCoreMat;
        private Material bombHaloMat;
        private Material bombTrailMat;
        private float fadeAlpha;
        private float nextBombTimer = 0.08f;
        private int initialSalvoRemaining = 3;
        private int bombSequenceIndex;
        private bool dismissing;

        public void Initialize(List<GameObject> tiles)
        {
            baseCrackMat = Island3VfxMeshFactory.LoadMaterial(
                "VFX/Mat_VFX_VolcanicEmberCrack",
                "LumiWorld/VFX/VolcanicImpactCrack");
            bombCoreMat = Island3VfxMeshFactory.CreateFallbackTransparentMaterial(new Color(2.2f, 1.45f, 0.45f, 1f));
            bombHaloMat = Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true);
            bombTrailMat = Island3VfxMeshFactory.GetFireTrailMaterial();

            craterMouthPos = ResolveVolcanoCraterMouth(tiles);
            BuildCraterPlume(craterMouthPos);
            SyncTiles(tiles);
        }

        public void SyncTiles(List<GameObject> tiles)
        {
            if (tiles == null || tiles.Count == 0) return;

            var desired = new HashSet<GameObject>();
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i] != null) desired.Add(tiles[i]);

            for (int i = targetSlots.Count - 1; i >= 0; i--)
            {
                if (!desired.Contains(targetSlots[i].Tile))
                {
                    DestroySlot(targetSlots[i]);
                    targetSlots.RemoveAt(i);
                }
            }

            for (int i = 0; i < tiles.Count; i++)
            {
                GameObject tile = tiles[i];
                if (tile == null || HasSlotFor(tile)) continue;
                targetSlots.Add(CreateTargetCrackSlot(tile, targetSlots.Count + 1));
            }
        }

        public void BeginDismiss()
        {
            if (dismissing) return;
            dismissing = true;
            for (int i = 0; i < craterParticles.Count; i++)
            {
                if (craterParticles[i] != null)
                    craterParticles[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            for (int i = 0; i < targetSlots.Count; i++)
            {
                if (targetSlots[i].SizzlePs != null)
                    targetSlots[i].SizzlePs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private bool HasSlotFor(GameObject tile)
        {
            for (int i = 0; i < targetSlots.Count; i++)
                if (targetSlots[i].Tile == tile) return true;
            return false;
        }

        private static Vector3 ResolveVolcanoCraterMouth(List<GameObject> fallbackTiles)
        {
            var islands = Islands.IslandRuntimeManager.Instance;
            var desert = islands?.Catalog?.Find("desert");
            if (desert != null)
            {
                Vector3 centerWorld = HexMetrics.HexToWorldPosition(desert.center, HexMetrics.DefaultTileY + HexMetrics.TileHeight);

                if (desert.centerLandmark != null)
                {
                    GameObject landmark = GameObject.Find(desert.centerLandmark.name);
                    if (landmark != null)
                    {
                        var rends = landmark.GetComponentsInChildren<Renderer>(true);
                        if (rends.Length > 0)
                        {
                            Bounds b = rends[0].bounds;
                            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                            return new Vector3(b.center.x, b.max.y - 0.14f, b.center.z);
                        }
                    }
                }

                var world = Object.FindAnyObjectByType<HexWorldGenerator>();
                if (world != null && world.MapTiles.TryGetValue(desert.center, out var centerTile) && centerTile != null)
                {
                    var (tileTopY, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(centerTile);
                    return new Vector3(centerTile.transform.position.x, tileTopY + 2.35f, centerTile.transform.position.z);
                }

                return centerWorld + Vector3.up * 2.35f;
            }

            if (fallbackTiles != null && fallbackTiles.Count > 0 && fallbackTiles[0] != null)
            {
                var (h, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(fallbackTiles[0]);
                return new Vector3(fallbackTiles[0].transform.position.x, h + 2.35f, fallbackTiles[0].transform.position.z);
            }
            return Vector3.up * 2.4f;
        }

        private void BuildCraterPlume(Vector3 craterPos)
        {
            var anchor = new GameObject("VolcanoCraterPlume");
            anchor.transform.SetParent(transform, false);
            anchor.transform.position = craterPos;

            // 1. Sculpted chunky stylized lavender-violet-charcoal smoke column (startColor=White prevents double-darkening!)
            var smokeGo = new GameObject("CraterStylizedSmokePlume");
            smokeGo.transform.SetParent(anchor.transform, false);
            var smokePs = smokeGo.AddComponent<ParticleSystem>();
            var sMain = smokePs.main;
            sMain.loop = true;
            sMain.prewarm = true;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(2.9f, 4.0f);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(1.05f, 1.75f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(1.35f, 2.25f);
            sMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;
            sMain.maxParticles = 96;
            sMain.startColor = Color.white; // Driven purely by colorOverLifetime so cumulus billows never turn black!

            var sEmit = smokePs.emission;
            sEmit.rateOverTime = 18f;

            var sShape = smokePs.shape;
            sShape.shapeType = ParticleSystemShapeType.Cone;
            sShape.angle = 19f;
            sShape.radius = 0.48f;
            sShape.rotation = new Vector3(-90f, 0f, 0f);

            var sRot = smokePs.rotationOverLifetime;
            sRot.enabled = true;
            sRot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            Island3VfxMeshFactory.ConfigureVelocityOverLifetime(
                smokePs,
                xMin: 0.45f, xMax: 1.05f,
                yMin: 0.48f, yMax: 0.92f,
                zMin: 0.22f, zMax: 0.62f);

            var sSize = smokePs.sizeOverLifetime;
            sSize.enabled = true;
            sSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.56f),
                new Keyframe(0.32f, 1.12f),
                new Keyframe(0.76f, 1.68f),
                new Keyframe(1f, 2.10f)));

            var sCol = smokePs.colorOverLifetime;
            sCol.enabled = true;
            var sGrad = new Gradient();
            sGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.68f, 0.30f), 0f),    // warm molten crater underlight
                    new GradientColorKey(new Color(0.84f, 0.52f, 0.56f), 0.16f), // rose-amber transition
                    new GradientColorKey(new Color(0.62f, 0.48f, 0.70f), 0.42f), // lush stylized violet-plum cloud
                    new GradientColorKey(new Color(0.50f, 0.43f, 0.60f), 1f)     // soft smoky lavender top
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.86f, 0.12f),
                    new GradientAlphaKey(0.76f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                });
            sCol.color = sGrad;

            var sRend = smokeGo.GetComponent<ParticleSystemRenderer>();
            sRend.sharedMaterial = Island3VfxMeshFactory.GetCloudSmokeMaterial();
            sRend.shadowCastingMode = ShadowCastingMode.Off;
            sRend.receiveShadows = false;
            craterParticles.Add(smokePs);

            // 2. Blazing molten crater fire core underlighting the smoke column
            var fireGo = new GameObject("CraterMoltenFireCore");
            fireGo.transform.SetParent(anchor.transform, false);
            fireGo.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            var firePs = fireGo.AddComponent<ParticleSystem>();
            var fMain = firePs.main;
            fMain.loop = true;
            fMain.prewarm = true;
            fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            fMain.startSpeed = new ParticleSystem.MinMaxCurve(1.3f, 2.4f);
            fMain.startSize = new ParticleSystem.MinMaxCurve(0.95f, 1.65f);
            fMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            fMain.simulationSpace = ParticleSystemSimulationSpace.World;
            fMain.maxParticles = 48;
            fMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.92f, 0.46f, 0.95f),
                new Color(1f, 0.42f, 0.08f, 0.92f));

            var fEmit = firePs.emission;
            fEmit.rateOverTime = 24f;

            var fShape = firePs.shape;
            fShape.shapeType = ParticleSystemShapeType.Cone;
            fShape.angle = 22f;
            fShape.radius = 0.42f;
            fShape.rotation = new Vector3(-90f, 0f, 0f);

            var fSize = firePs.sizeOverLifetime;
            fSize.enabled = true;
            fSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.9f, 1f, 0.2f));

            var fCol = firePs.colorOverLifetime;
            fCol.enabled = true;
            var fGrad = new Gradient();
            fGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.96f, 0.62f), 0f), new GradientColorKey(new Color(1f, 0.36f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            fCol.color = fGrad;

            var fRend = fireGo.GetComponent<ParticleSystemRenderer>();
            fRend.sharedMaterial = Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true);
            fRend.shadowCastingMode = ShadowCastingMode.Off;
            fRend.receiveShadows = false;
            craterParticles.Add(firePs);

            // 3. Shooting bright volcanic crater sparks
            var sparkGo = new GameObject("CraterMoltenSparks");
            sparkGo.transform.SetParent(anchor.transform, false);
            var sparkPs = sparkGo.AddComponent<ParticleSystem>();
            var gMain = sparkPs.main;
            gMain.loop = true;
            gMain.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
            gMain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.4f);
            gMain.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.26f);
            gMain.gravityModifier = 0.52f;
            gMain.simulationSpace = ParticleSystemSimulationSpace.World;
            gMain.maxParticles = 96;
            gMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.94f, 0.48f, 1f),
                new Color(1f, 0.40f, 0.06f, 0.98f));

            var gEmit = sparkPs.emission;
            gEmit.rateOverTime = 34f;

            var gShape = sparkPs.shape;
            gShape.shapeType = ParticleSystemShapeType.Cone;
            gShape.angle = 36f;
            gShape.radius = 0.40f;
            gShape.rotation = new Vector3(-90f, 0f, 0f);

            var gCol = sparkPs.colorOverLifetime;
            gCol.enabled = true;
            var gGrad = new Gradient();
            gGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.95f, 0.60f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.88f, 0.65f), new GradientAlphaKey(0f, 1f) });
            gCol.color = gGrad;

            var gRend = sparkGo.GetComponent<ParticleSystemRenderer>();
            gRend.sharedMaterial = Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true);
            gRend.shadowCastingMode = ShadowCastingMode.Off;
            gRend.receiveShadows = false;
            craterParticles.Add(sparkPs);
        }

        private TargetCrackSlot CreateTargetCrackSlot(GameObject tile, int seedIndex)
        {
            var (tileTopY, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
            Vector3 impactPos = new Vector3(tile.transform.position.x, tileTopY + 0.028f, tile.transform.position.z);

            var decalGo = new GameObject($"VolcanicImpactCrack_{seedIndex}");
            decalGo.transform.SetParent(transform, false);
            decalGo.transform.position = impactPos;
            decalGo.transform.localScale = Vector3.one * 0.98f;
            decalGo.AddComponent<MeshFilter>().sharedMesh = Island3VfxMeshFactory.GetImpactQuadMesh();

            var mr = decalGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;

            Material instMat = baseCrackMat != null
                ? new Material(baseCrackMat)
                : Island3VfxMeshFactory.CreateFallbackTransparentMaterial(new Color(1f, 0.42f, 0.08f, 0.82f));
            instMat.SetFloat(PropSeed, seedIndex * 1.73f);
            instMat.SetFloat(PropAlpha, fadeAlpha);
            mr.sharedMaterial = instMat;

            // Sizzling ember sparks rising off each struck tile
            var sizzleGo = new GameObject("TileEmberSizzle");
            sizzleGo.transform.SetParent(decalGo.transform, false);
            sizzleGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var sizzlePs = sizzleGo.AddComponent<ParticleSystem>();
            var main = sizzlePs.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.40f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.92f, 0.46f, 0.98f),
                new Color(1f, 0.36f, 0.06f, 0.94f));

            var emission = sizzlePs.emission;
            emission.rateOverTime = 12f;

            var shape = sizzlePs.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.60f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var col = sizzlePs.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.32f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.18f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = sizzleGo.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true);
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            return new TargetCrackSlot
            {
                Tile = tile,
                ImpactPos = impactPos,
                DecalGo = decalGo,
                DecalMat = instMat,
                SizzlePs = sizzlePs,
                Flash = 1.0f
            };
        }

        private void LaunchLavaBomb(TargetCrackSlot slot)
        {
            if (slot == null) return;

            var bombGo = new GameObject("VolcanicLavaBomb");
            bombGo.transform.SetParent(transform, false);
            bombGo.transform.position = craterMouthPos;

            Transform coreSpin = null;
            Mesh sphere = Island3VfxMeshFactory.GetUnitSphereMesh();
            if (sphere != null)
            {
                var coreGo = new GameObject("Core");
                coreGo.transform.SetParent(bombGo.transform, false);
                coreGo.transform.localScale = new Vector3(0.46f, 0.38f, 0.52f); // Chunky irregular molten boulder
                coreGo.AddComponent<MeshFilter>().sharedMesh = sphere;
                var mr = coreGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = bombCoreMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                coreSpin = coreGo.transform;
            }

            // 1. World-space Molten Ember & Flame Droplet Wake peeling off behind the curved arc!
            var wakeGo = new GameObject("MeteorEmberWake");
            wakeGo.transform.SetParent(bombGo.transform, false);
            var wakePs = wakeGo.AddComponent<ParticleSystem>();
            var wMain = wakePs.main;
            wMain.loop = true;
            wMain.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            wMain.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            wMain.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.38f);
            wMain.gravityModifier = 0.55f;
            wMain.simulationSpace = ParticleSystemSimulationSpace.World;
            wMain.maxParticles = 60;
            wMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.94f, 0.55f, 1f),
                new Color(1f, 0.42f, 0.06f, 0.95f));
            var wEmit = wakePs.emission;
            wEmit.rateOverTime = 52f;
            var wShape = wakePs.shape;
            wShape.shapeType = ParticleSystemShapeType.Sphere;
            wShape.radius = 0.18f;
            var wSize = wakePs.sizeOverLifetime;
            wSize.enabled = true;
            wSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));
            var wCol = wakePs.colorOverLifetime;
            wCol.enabled = true;
            var wGrad = new Gradient();
            wGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.95f, 0.62f), 0f), new GradientColorKey(new Color(0.95f, 0.25f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
            wCol.color = wGrad;
            var wRend = wakeGo.GetComponent<ParticleSystemRenderer>();
            wRend.sharedMaterial = bombHaloMat;
            wRend.shadowCastingMode = ShadowCastingMode.Off;
            wRend.receiveShadows = false;

            // 2. World-space Stylized Smoke Wake curling gently along the parabolic arc!
            var trailSmokeGo = new GameObject("MeteorSmokeWake");
            trailSmokeGo.transform.SetParent(bombGo.transform, false);
            var tsPs = trailSmokeGo.AddComponent<ParticleSystem>();
            var tsMain = tsPs.main;
            tsMain.loop = true;
            tsMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.78f);
            tsMain.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.30f);
            tsMain.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.78f);
            tsMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            tsMain.simulationSpace = ParticleSystemSimulationSpace.World;
            tsMain.maxParticles = 36;
            tsMain.startColor = Color.white;
            var tsEmit = tsPs.emission;
            tsEmit.rateOverTime = 24f;
            var tsSize = tsPs.sizeOverLifetime;
            tsSize.enabled = true;
            tsSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.45f));
            var tsCol = tsPs.colorOverLifetime;
            tsCol.enabled = true;
            var tsGrad = new Gradient();
            tsGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.65f, 0.28f), 0f), new GradientColorKey(new Color(0.55f, 0.42f, 0.62f), 0.55f) },
                new[] { new GradientAlphaKey(0.68f, 0f), new GradientAlphaKey(0.35f, 0.55f), new GradientAlphaKey(0f, 1f) });
            tsCol.color = tsGrad;
            var tsRend = trailSmokeGo.GetComponent<ParticleSystemRenderer>();
            tsRend.sharedMaterial = Island3VfxMeshFactory.GetCloudSmokeMaterial();
            tsRend.shadowCastingMode = ShadowCastingMode.Off;
            tsRend.receiveShadows = false;

            // 3. Short blazing tapered comet tail (0.24s) — avoids straight island-wide laser beam artifact!
            var trail = bombGo.AddComponent<TrailRenderer>();
            trail.time = 0.24f;
            trail.minVertexDistance = 0.05f;
            trail.textureMode = LineTextureMode.Stretch;
            trail.sharedMaterial = bombTrailMat;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.52f),
                new Keyframe(0.42f, 0.30f),
                new Keyframe(1f, 0.01f));
            var tGrad = new Gradient();
            tGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.98f, 0.72f), 0f),
                    new GradientColorKey(new Color(1f, 0.58f, 0.12f), 0.45f),
                    new GradientColorKey(new Color(0.92f, 0.20f, 0.04f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.5f),
                    new GradientAlphaKey(0f, 1f)
                });
            trail.colorGradient = tGrad;

            // Dramatic high curved ballistic arc + subtle sideways sweep so arcs always look curved from top-down camera!
            Vector3 deltaXZ = new Vector3(slot.ImpactPos.x - craterMouthPos.x, 0f, slot.ImpactPos.z - craterMouthPos.z);
            float horizDist = deltaXZ.magnitude;
            Vector3 perp = horizDist > 0.05f
                ? new Vector3(-deltaXZ.z, 0f, deltaXZ.x) / horizDist
                : Vector3.right;
            float sideSign = (bombSequenceIndex % 2 == 0) ? 1f : -1f;
            Vector3 sideCurve = perp * (sideSign * Mathf.Clamp(horizDist * 0.24f, 0.65f, 2.4f));

            float apex = Mathf.Max(craterMouthPos.y, slot.ImpactPos.y) + Mathf.Clamp(3.8f + horizDist * 0.52f, 4.0f, 8.6f);
            float flightDuration = Mathf.Clamp(0.92f + horizDist * 0.09f, 0.95f, 1.55f);

            activeBombs.Add(new LavaBombFlight
            {
                Root = bombGo,
                CoreSpin = coreSpin,
                Start = craterMouthPos + new Vector3(Random.Range(-0.24f, 0.24f), 0f, Random.Range(-0.24f, 0.24f)),
                End = slot.ImpactPos,
                SideCurveOffset = sideCurve,
                ApexHeight = apex,
                Duration = flightDuration,
                Elapsed = 0f,
                TargetSlot = slot
            });
        }

        private void SpawnImpactSparkBurst(Vector3 pos)
        {
            var burstGo = new GameObject("LavaBombImpactBurst");
            burstGo.transform.SetParent(transform, false);
            burstGo.transform.position = pos + Vector3.up * 0.08f;

            var ps = burstGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = 0.80f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.76f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
            main.gravityModifier = 1.05f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.96f, 0.62f, 1f),
                new Color(1f, 0.38f, 0.06f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 32) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.22f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.28f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = burstGo.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = Island3VfxMeshFactory.GetSoftParticleMaterial(additive: true);
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!dismissing)
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 1f, dt / 0.45f);
                nextBombTimer -= dt;
                if (nextBombTimer <= 0f && targetSlots.Count > 0 && activeBombs.Count < 8)
                {
                    TargetCrackSlot slot = targetSlots[bombSequenceIndex % targetSlots.Count];
                    bombSequenceIndex++;
                    LaunchLavaBomb(slot);

                    if (initialSalvoRemaining > 0)
                    {
                        initialSalvoRemaining--;
                        nextBombTimer = 0.16f; // Dramatic opening salvo of 3 arcs!
                    }
                    else
                    {
                        nextBombTimer = Random.Range(0.38f, 0.68f);
                    }
                }
            }
            else
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, dt / 0.85f);
                if (fadeAlpha <= 0.001f && activeBombs.Count == 0)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            // Update parabolic curved lava bombs
            for (int i = activeBombs.Count - 1; i >= 0; i--)
            {
                var bomb = activeBombs[i];
                bomb.Elapsed += dt;
                float u = Mathf.Clamp01(bomb.Elapsed / Mathf.Max(0.1f, bomb.Duration));
                Vector3 linear = Vector3.Lerp(bomb.Start, bomb.End, u);
                float arcFactor = 4f * u * (1f - u);
                float arcOffset = arcFactor * Mathf.Max(0.5f, bomb.ApexHeight - Mathf.Lerp(bomb.Start.y, bomb.End.y, u));
                Vector3 sideOffset = bomb.SideCurveOffset * Mathf.Sin(u * Mathf.PI);
                if (bomb.Root != null)
                {
                    bomb.Root.transform.position = new Vector3(linear.x + sideOffset.x, linear.y + arcOffset, linear.z + sideOffset.z);
                    if (bomb.CoreSpin != null)
                        bomb.CoreSpin.Rotate(new Vector3(240f, 310f, 175f) * dt, Space.Self);
                }

                if (u >= 1f)
                {
                    if (!dismissing)
                    {
                        SpawnImpactSparkBurst(bomb.End);
                        if (bomb.TargetSlot != null) bomb.TargetSlot.Flash = 1.95f;
                    }
                    if (bomb.Root != null)
                    {
                        foreach (var ps in bomb.Root.GetComponentsInChildren<ParticleSystem>())
                            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                        Destroy(bomb.Root, 0.85f);
                    }
                    activeBombs.RemoveAt(i);
                }
            }

            for (int i = 0; i < targetSlots.Count; i++)
            {
                var slot = targetSlots[i];
                slot.Flash = Mathf.MoveTowards(slot.Flash, 0f, dt * 2.2f);
                if (slot.DecalMat != null)
                {
                    slot.DecalMat.SetFloat(PropAlpha, fadeAlpha);
                    slot.DecalMat.SetFloat(PropFlash, slot.Flash);
                }
            }
        }

        private static void DestroySlot(TargetCrackSlot slot)
        {
            if (slot == null) return;
            if (slot.DecalGo != null) Destroy(slot.DecalGo);
            if (slot.DecalMat != null) Destroy(slot.DecalMat);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < targetSlots.Count; i++) DestroySlot(targetSlots[i]);
            targetSlots.Clear();
            for (int i = 0; i < activeBombs.Count; i++)
                if (activeBombs[i].Root != null) Destroy(activeBombs[i].Root);
            activeBombs.Clear();
            if (bombCoreMat != null) Destroy(bombCoreMat);
        }
    }
}
