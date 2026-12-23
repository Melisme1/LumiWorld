using UnityEngine;

namespace LumiWorld.Acs.VFX
{
    /// <summary>
    /// Reusable procedural translucent Aurora Light Curtain ribbon VFX.
    /// Attaches cleanly either to an Epic creature anchor bone (e.g. Auroradon's AuroraCurtain_Anchor)
    /// or to a sanctuary diorama prop (Aurorafield's AF-VFX_Aurora_Curtain).
    /// Zero external shader dependencies: uses URP Particles/Unlit (fallback URP/Unlit) additive blending
    /// with animated vertex waves and smooth emerald-cyan-violet-rose iridescent color shifts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AuroraCurtainRibbonVfx : MonoBehaviour
    {
        [Header("Anchor & Layout")]
        [Tooltip("Optional child bone name to parent the ribbon under (e.g. AuroraCurtain_Anchor). Empty = attach directly to this Transform.")]
        [SerializeField] private string anchorBoneName = "AuroraCurtain_Anchor";
        [SerializeField] private Vector3 localOffset = new Vector3(0f, 0.08f, -0.04f);
        [SerializeField] private Vector3 localEuler = Vector3.zero;
        [SerializeField] private int ribbonCount = 2;
        [SerializeField] private float ribbonLength = 0.72f;
        [SerializeField] private float ribbonHeight = 0.48f;
        [SerializeField] private float ribbonSeparation = 0.14f;
        [SerializeField] private int lengthSegments = 14;

        [Header("Wave & Aurora Iridescence")]
        [SerializeField] private Texture2D curtainTexture;
        [SerializeField] private float waveSpeed = 1.65f;
        [SerializeField] private float waveFrequency = 4.2f;
        [SerializeField] private float waveAmplitude = 0.055f;
        [SerializeField] private float colorCycleSpeed = 0.38f;
        [SerializeField] [Range(0.05f, 1f)] private float opacity = 0.42f;
        [SerializeField] private Color colorEmerald = new Color(0.31f, 0.90f, 0.72f, 1f);
        [SerializeField] private Color colorCyan = new Color(0.49f, 0.91f, 1.00f, 1f);
        [SerializeField] private Color colorViolet = new Color(0.71f, 0.51f, 1.00f, 1f);
        [SerializeField] private Color colorRose = new Color(1.00f, 0.61f, 0.89f, 1f);

        private Transform _ribbonRoot;
        private Mesh[] _meshes;
        private Vector3[][] _baseVerts;
        private Vector3[][] _workVerts;
        private Color[][] _workColors;
        private Material _runtimeMaterial;
        private Texture2D _proceduralTex;
        private float _phaseSeed;

        public void ConfigureForCreature(string boneName = "AuroraCurtain_Anchor", Texture2D optionalTexture = null)
        {
            anchorBoneName = boneName;
            curtainTexture = optionalTexture;
            localOffset = new Vector3(0f, 0.06f, -0.05f);
            localEuler = Vector3.zero;
            ribbonCount = 2;
            ribbonLength = 0.72f;
            ribbonHeight = 0.46f;
            ribbonSeparation = 0.13f;
            waveAmplitude = 0.05f;
            opacity = 0.42f;
        }

        public void ConfigureForBiomeBackdrop(Texture2D optionalTexture = null)
        {
            anchorBoneName = string.Empty;
            curtainTexture = optionalTexture;
            localOffset = new Vector3(0f, 0.25f, 0f);
            localEuler = Vector3.zero;
            ribbonCount = 2;
            ribbonLength = 2.15f;
            ribbonHeight = 1.45f;
            ribbonSeparation = 0.26f;
            waveAmplitude = 0.12f;
            opacity = 0.36f;
        }

        private void Awake()
        {
            _phaseSeed = (GetHashCode() & 255) * 0.137f;
        }

        private void OnEnable()
        {
            EnsureBuilt();
        }

        private void OnDestroy()
        {
            if (_meshes != null)
            {
                for (int i = 0; i < _meshes.Length; i++)
                {
                    if (_meshes[i] != null) Destroy(_meshes[i]);
                }
                _meshes = null;
            }
            if (_runtimeMaterial != null)
            {
                Destroy(_runtimeMaterial);
                _runtimeMaterial = null;
            }
            if (_proceduralTex != null)
            {
                Destroy(_proceduralTex);
                _proceduralTex = null;
            }
        }

        private void Update()
        {
            if (_meshes == null || _baseVerts == null) return;

            float t = Time.time;
            int segs = Mathf.Max(4, lengthSegments);
            int cols = segs + 1;

            for (int r = 0; r < _meshes.Length; r++)
            {
                Mesh mesh = _meshes[r];
                if (mesh == null) continue;

                Vector3[] src = _baseVerts[r];
                Vector3[] dst = _workVerts[r];
                Color[] col = _workColors[r];
                float rOffset = r * 1.7f + _phaseSeed;

                for (int i = 0; i < cols; i++)
                {
                    float u = i / (float)segs;
                    float edgeFade = Mathf.Sin(u * Mathf.PI);
                    float wave = Mathf.Sin(u * waveFrequency - t * waveSpeed + rOffset) * waveAmplitude * edgeFade;
                    float swayTop = Mathf.Cos(u * (waveFrequency * 0.7f) + t * (waveSpeed * 0.85f) + rOffset) * (waveAmplitude * 0.65f);

                    float hueT = Mathf.Repeat(u * 0.85f + t * colorCycleSpeed + r * 0.28f, 1f);
                    Color bandColor = EvaluateAuroraPalette(hueT);

                    int bIdx = i * 2;
                    int tIdx = bIdx + 1;

                    dst[bIdx] = new Vector3(src[bIdx].x + wave * 0.35f, src[bIdx].y, src[bIdx].z);
                    dst[tIdx] = new Vector3(src[tIdx].x + wave + swayTop, src[tIdx].y, src[tIdx].z);

                    col[bIdx] = new Color(bandColor.r, bandColor.g, bandColor.b, opacity * 0.85f * edgeFade);
                    col[tIdx] = new Color(bandColor.r, bandColor.g, bandColor.b, opacity * 0.12f * edgeFade);
                }

                mesh.vertices = dst;
                mesh.colors = col;
                mesh.RecalculateBounds();
            }
        }

        private void EnsureBuilt()
        {
            if (_meshes != null && _ribbonRoot != null) return;

            Transform parent = ResolveAnchorTransform();
            Transform existing = parent.Find("AuroraCurtain_RuntimeVFX");
            if (existing != null)
            {
                _ribbonRoot = existing;
                for (int i = _ribbonRoot.childCount - 1; i >= 0; i--)
                    Destroy(_ribbonRoot.GetChild(i).gameObject);
            }
            else
            {
                GameObject rootGo = new GameObject("AuroraCurtain_RuntimeVFX");
                rootGo.transform.SetParent(parent, false);
                _ribbonRoot = rootGo.transform;
            }

            _ribbonRoot.localPosition = localOffset;
            _ribbonRoot.localRotation = Quaternion.Euler(localEuler);
            _ribbonRoot.localScale = Vector3.one;

            _runtimeMaterial = CreateAuroraMaterial();

            int count = Mathf.Clamp(ribbonCount, 1, 3);
            int segs = Mathf.Max(4, lengthSegments);
            int cols = segs + 1;

            _meshes = new Mesh[count];
            _baseVerts = new Vector3[count][];
            _workVerts = new Vector3[count][];
            _workColors = new Color[count][];

            for (int r = 0; r < count; r++)
            {
                float lat = count == 1 ? 0f : (r - (count - 1) * 0.5f) * ribbonSeparation;
                float len = ribbonLength * (r == 0 ? 1f : 0.88f);
                float h = ribbonHeight * (r == 0 ? 1f : 0.86f);

                var mesh = new Mesh { name = $"AuroraRibbon_{r}" };
                var verts = new Vector3[cols * 2];
                var uvs = new Vector2[cols * 2];
                var colors = new Color[cols * 2];
                var tris = new int[segs * 6];

                for (int i = 0; i < cols; i++)
                {
                    float u = i / (float)segs;
                    float z = (0.5f - u) * len;
                    float archY = Mathf.Sin(u * Mathf.PI) * (h * 0.18f);
                    float localH = h * (0.65f + 0.35f * Mathf.Sin(u * Mathf.PI));

                    int bIdx = i * 2;
                    int tIdx = bIdx + 1;
                    verts[bIdx] = new Vector3(lat, archY, z);
                    verts[tIdx] = new Vector3(lat, archY + localH, z);
                    uvs[bIdx] = new Vector2(u, 0f);
                    uvs[tIdx] = new Vector2(u, 1f);
                    colors[bIdx] = new Color(1f, 1f, 1f, opacity);
                    colors[tIdx] = new Color(1f, 1f, 1f, 0f);

                    if (i < segs)
                    {
                        int ti = i * 6;
                        tris[ti] = bIdx;
                        tris[ti + 1] = tIdx;
                        tris[ti + 2] = bIdx + 2;
                        tris[ti + 3] = tIdx;
                        tris[ti + 4] = tIdx + 2;
                        tris[ti + 5] = bIdx + 2;
                    }
                }

                mesh.vertices = verts;
                mesh.uv = uvs;
                mesh.colors = colors;
                mesh.triangles = tris;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();

                var childGo = new GameObject($"Ribbon_{r}", typeof(MeshFilter), typeof(MeshRenderer));
                childGo.transform.SetParent(_ribbonRoot, false);
                childGo.GetComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = childGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _runtimeMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                _meshes[r] = mesh;
                _baseVerts[r] = verts;
                _workVerts[r] = (Vector3[])verts.Clone();
                _workColors[r] = (Color[])colors.Clone();
            }
        }

        private Transform ResolveAnchorTransform()
        {
            if (string.IsNullOrEmpty(anchorBoneName)) return transform;
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] != null && string.Equals(children[i].name, anchorBoneName, System.StringComparison.OrdinalIgnoreCase))
                    return children[i];
            }
            return transform;
        }

        private Material CreateAuroraMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "Mat_AuroraCurtain_Runtime" };

            Texture2D tex = curtainTexture != null ? curtainTexture : GetOrCreateProceduralTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

            // Transparent Additive + Double-Sided so the curtain shimmers cleanly from any orbital camera angle.
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 12; // after the ocean (3010)
            return mat;
        }

        private Texture2D GetOrCreateProceduralTexture()
        {
            if (_proceduralTex != null) return _proceduralTex;
            const int w = 64;
            const int h = 64;
            _proceduralTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "T_AuroraCurtain_Fallback",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float vFade = Mathf.Pow(1f - v, 1.35f) * Mathf.SmoothStep(0f, 0.16f, v);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float uFade = Mathf.Sin(u * Mathf.PI);
                    float streak = 0.65f + 0.35f * Mathf.Sin(u * Mathf.PI * 10f);
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(vFade * uFade * streak));
                }
            }
            _proceduralTex.SetPixels(px);
            _proceduralTex.Apply();
            return _proceduralTex;
        }

        private Color EvaluateAuroraPalette(float t)
        {
            float scaled = Mathf.Repeat(t, 1f) * 4f;
            if (scaled < 1f) return Color.Lerp(colorEmerald, colorCyan, scaled);
            if (scaled < 2f) return Color.Lerp(colorCyan, colorViolet, scaled - 1f);
            if (scaled < 3f) return Color.Lerp(colorViolet, colorRose, scaled - 2f);
            return Color.Lerp(colorRose, colorEmerald, scaled - 3f);
        }
    }
}
