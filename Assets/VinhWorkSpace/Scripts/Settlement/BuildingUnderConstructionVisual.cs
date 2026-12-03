using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LumiWorld.Acs;

/// <summary>
/// Renders the active 3D Construction Site visual while BuildingConstructionRuntime is building or upgrading:
/// - Initial Lv.1 builds hide the finished structure/walls and show a fenced earthen construction plot,
///   stacked lumber, swinging wooden mallet, billowing dust/smoke puffs, and a floating countdown pill.
/// - Expansion/Upgrades keep the operational lower-level building visible while displaying hammer + smoke + stakes.
/// - Includes a static 3D celebratory Firework burst spawned when construction finishes.
/// </summary>
public sealed class BuildingUnderConstructionVisual : MonoBehaviour
{
    private const float StrikePeriodSeconds = 0.78f;

    private struct SmokePuff
    {
        public Transform transform;
        public Material material;
        public Vector3 velocity;
        public float age;
        public float lifetime;
        public float startScale;
        public float endScale;
    }

    private Transform fxRoot;
    private Transform foundationRoot;
    private Transform hammerPivot;
    private Transform ringTransform;
    private readonly List<SmokePuff> smokePuffs = new List<SmokePuff>();

    private Canvas worldCanvas;
    private TextMeshProUGUI timerLabel;
    private Image progressFillImg;
    private Transform billboardTransform;

    private Material woodMat;
    private Material stakeMat;
    private Material padMat;
    private Material ironMat;
    private Material ringMat;
    private Material smokeBaseMat;

    private string clusterKey;
    private string labelPrefix = "Build";
    private bool isInitialBuild;
    private float badgeHeight = 1.45f;
    private bool showBadge = true;
    private Vector3? customBadgeAnchorWorldPos;
    private bool isVisible;
    private int lastStrikeCycle = -1;
    private float siteTimer;

    private static Shader cachedLitShader;

    public void Configure(
        string key,
        int completedLevel,
        int targetLevel,
        float heightAboveSurface,
        float initialRemainingSeconds,
        float initialProgress01,
        bool showCountdownBadge = true,
        Vector3? badgeAnchorWorldPos = null)
    {
        clusterKey = key;
        isInitialBuild = completedLevel <= 0;
        labelPrefix = isInitialBuild ? "Building" : "Upgrading";
        badgeHeight = Mathf.Max(1.30f, heightAboveSurface);
        showBadge = showCountdownBadge;
        customBadgeAnchorWorldPos = badgeAnchorWorldPos;

        EnsureBuilt();
        ApplyVisualState(true, initialRemainingSeconds, initialProgress01);
    }

    public void ClearVisual()
    {
        ApplyVisualState(false, 0f, 1f);
    }

    public static void SpawnCompletionFirework(Vector3 surfaceCenterPos, bool isTallBuilding)
    {
        var go = new GameObject("BuildingCompletionFirework");
        go.transform.position = surfaceCenterPos;
        var fx = go.AddComponent<BuildingCompletionFireworkFx>();
        fx.Launch(isTallBuilding ? 2.1f : 1.55f);
    }

    private void OnDestroy()
    {
        if (woodMat != null) Destroy(woodMat);
        if (stakeMat != null) Destroy(stakeMat);
        if (padMat != null) Destroy(padMat);
        if (ironMat != null) Destroy(ironMat);
        if (ringMat != null) Destroy(ringMat);
        if (smokeBaseMat != null) Destroy(smokeBaseMat);
        for (int i = 0; i < smokePuffs.Count; i++)
        {
            if (smokePuffs[i].material != null) Destroy(smokePuffs[i].material);
        }
        smokePuffs.Clear();
    }

    private void EnsureBuilt()
    {
        if (fxRoot != null) return;

        Shader litShader = ResolveLitShader();
        Shader unlitTransShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? litShader;

        woodMat = new Material(litShader) { color = new Color(0.68f, 0.48f, 0.26f, 1f) };
        stakeMat = new Material(litShader) { color = new Color(0.56f, 0.39f, 0.22f, 1f) };
        padMat = new Material(litShader) { color = new Color(0.62f, 0.52f, 0.36f, 1f) };
        ironMat = new Material(litShader) { color = new Color(0.32f, 0.35f, 0.40f, 1f) };

        ringMat = new Material(litShader) { color = new Color(0.95f, 0.68f, 0.18f, 1f) };
        if (ringMat.HasProperty("_EmissionColor"))
        {
            ringMat.EnableKeyword("_EMISSION");
            ringMat.SetColor("_EmissionColor", new Color(0.95f, 0.65f, 0.15f) * 0.35f);
        }

        smokeBaseMat = new Material(unlitTransShader) { color = new Color(0.96f, 0.94f, 0.89f, 0.72f) };

        var rootGo = new GameObject("UnderConstruction_FX");
        rootGo.transform.SetParent(transform, false);
        fxRoot = rootGo.transform;

        // 1. Foundation plot (shown on initial Lv.1 build in place of finished fences/buildings)
        var foundGo = new GameObject("FoundationPlot");
        foundGo.transform.SetParent(fxRoot, false);
        foundationRoot = foundGo.transform;

        // Hexagonal earthen site pad
        GameObject dirtPad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        dirtPad.name = "WorksitePad";
        dirtPad.transform.SetParent(foundationRoot, false);
        dirtPad.transform.localPosition = new Vector3(0f, 0.015f, 0f);
        dirtPad.transform.localScale = new Vector3(1.18f, 0.025f, 1.18f);
        RemoveCollider(dirtPad);
        ApplyMaterial(dirtPad, padMat);

        // Timber beams & work crate stack in center
        for (int b = 0; b < 3; b++)
        {
            GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            log.name = $"Lumber_{b}";
            log.transform.SetParent(foundationRoot, false);
            log.transform.localPosition = new Vector3(-0.18f, 0.07f + (b == 2 ? 0.06f : 0f), (b % 2 == 0 ? -0.04f : 0.05f));
            log.transform.localRotation = Quaternion.Euler(0f, 15f, 90f);
            log.transform.localScale = new Vector3(0.08f, 0.24f, 0.08f);
            RemoveCollider(log);
            ApplyMaterial(log, woodMat);
        }

        GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        crate.name = "SupplyCrate";
        crate.transform.SetParent(foundationRoot, false);
        crate.transform.localPosition = new Vector3(0.22f, 0.11f, -0.14f);
        crate.transform.localRotation = Quaternion.Euler(0f, 24f, 0f);
        crate.transform.localScale = new Vector3(0.19f, 0.16f, 0.19f);
        RemoveCollider(crate);
        ApplyMaterial(crate, stakeMat);

        // Low perimeter construction barrier stakes & rails (hex perimeter, low height so clearly "in construction")
        Vector3[] stakes = new Vector3[6];
        for (int i = 0; i < 6; i++)
        {
            float ang = (60f * i + 30f) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(ang) * 0.72f, 0f, Mathf.Sin(ang) * 0.72f);
            stakes[i] = p;

            GameObject stake = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stake.name = $"SiteStake_{i}";
            stake.transform.SetParent(fxRoot, false);
            stake.transform.localPosition = new Vector3(p.x, 0.18f, p.z);
            stake.transform.localScale = new Vector3(0.055f, 0.36f, 0.055f);
            RemoveCollider(stake);
            ApplyMaterial(stake, stakeMat);
        }

        for (int i = 0; i < 6; i++)
        {
            if (i == 0) continue; // front opening
            Vector3 a = stakes[i];
            Vector3 b = stakes[(i + 1) % 6];
            Vector3 mid = (a + b) * 0.5f;
            float len = Vector3.Distance(a, b);
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = $"SiteRail_{i}";
            rail.transform.SetParent(fxRoot, false);
            rail.transform.localPosition = new Vector3(mid.x, 0.24f, mid.z);
            rail.transform.localRotation = Quaternion.LookRotation((b - a).normalized, Vector3.up);
            rail.transform.localScale = new Vector3(0.03f, 0.045f, len);
            RemoveCollider(rail);
            ApplyMaterial(rail, woodMat);
        }

        // 2. Pulsing amber outline ring at ground level
        GameObject ringGo = new GameObject("ConstructionRing");
        ringGo.transform.SetParent(fxRoot, false);
        ringTransform = ringGo.transform;
        for (int s = 0; s < 12; s++)
        {
            float a0 = (s * 30f) * Mathf.Deg2Rad;
            float a1 = ((s + 0.62f) * 30f) * Mathf.Deg2Rad;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * 0.80f, 0.03f, Mathf.Sin(a0) * 0.80f);
            Vector3 p1 = new Vector3(Mathf.Cos(a1) * 0.80f, 0.03f, Mathf.Sin(a1) * 0.80f);
            GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = $"RingSeg_{s}";
            seg.transform.SetParent(ringTransform, false);
            seg.transform.localPosition = (p0 + p1) * 0.5f;
            seg.transform.localRotation = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
            seg.transform.localScale = new Vector3(0.04f, 0.025f, Vector3.Distance(p0, p1));
            RemoveCollider(seg);
            ApplyMaterial(seg, ringMat);
        }

        // 3. Swinging Hammer (oversized cozy stylized mallet striking down onto work beam)
        GameObject hammerPivotGo = new GameObject("HammerPivot");
        hammerPivotGo.transform.SetParent(fxRoot, false);
        hammerPivotGo.transform.localPosition = new Vector3(0.24f, 0.42f, 0.05f);
        hammerPivotGo.transform.localRotation = Quaternion.Euler(0f, -25f, 0f);
        hammerPivot = hammerPivotGo.transform;

        GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        handle.name = "Handle";
        handle.transform.SetParent(hammerPivot, false);
        handle.transform.localPosition = new Vector3(-0.22f, 0.16f, 0f);
        handle.transform.localRotation = Quaternion.Euler(0f, 0f, 52f);
        handle.transform.localScale = new Vector3(0.055f, 0.26f, 0.055f);
        RemoveCollider(handle);
        ApplyMaterial(handle, woodMat);

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
        head.name = "HammerHead";
        head.transform.SetParent(hammerPivot, false);
        head.transform.localPosition = new Vector3(-0.36f, 0.28f, 0f);
        head.transform.localRotation = Quaternion.Euler(0f, 0f, 52f);
        head.transform.localScale = new Vector3(0.22f, 0.13f, 0.14f);
        RemoveCollider(head);
        ApplyMaterial(head, ironMat);

        // 4. Pooled Construction Smoke / Dust Puffs
        for (int i = 0; i < 8; i++)
        {
            GameObject puffObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            puffObj.name = $"SmokePuff_{i}";
            puffObj.transform.SetParent(fxRoot, false);
            RemoveCollider(puffObj);
            Material pMat = new Material(smokeBaseMat);
            ApplyMaterial(puffObj, pMat);
            puffObj.SetActive(false);
            smokePuffs.Add(new SmokePuff
            {
                transform = puffObj.transform,
                material = pMat,
                age = 99f,
                lifetime = 0.8f
            });
        }

        // 5. Floating World-Space Countdown Pill
        GameObject canvasObj = new GameObject("ConstructionWorldBadge", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObj.transform.SetParent(fxRoot, false);
        billboardTransform = canvasObj.transform;
        billboardTransform.localPosition = new Vector3(0f, badgeHeight, 0f);
        billboardTransform.localScale = Vector3.one * 0.0085f;

        worldCanvas = canvasObj.GetComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;
        worldCanvas.sortingOrder = 55;

        RectTransform cRt = canvasObj.GetComponent<RectTransform>();
        cRt.sizeDelta = new Vector2(156f, 42f);

        // Single clean vector capsule (no mismatched double sprite + outline layer)
        var pillSurface = LumiWorldUITheme.CreateVectorSurface(
            cRt, "PillCard",
            LumiWorldUITheme.Slot,
            LumiWorldUITheme.Edge,
            radius: 21f, borderThickness: 1.4f, shadowDepth: 2.5f, shadowAlpha: 0.18f, fullCapsule: true, raycastTarget: false);
        pillSurface.rectTransform.anchorMin = Vector2.zero;
        pillSurface.rectTransform.anchorMax = Vector2.one;
        pillSurface.rectTransform.offsetMin = Vector2.zero;
        pillSurface.rectTransform.offsetMax = Vector2.zero;

        GameObject txtObj = new GameObject("TimerText", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(cRt, false);
        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(12f, 11f);
        txtRt.offsetMax = new Vector2(-12f, -3f);

        timerLabel = txtObj.GetComponent<TextMeshProUGUI>();
        timerLabel.font = LumiWorldUITheme.Heading != null ? LumiWorldUITheme.Heading : LumiWorldUITheme.Body;
        timerLabel.fontSize = 14.5f;
        timerLabel.fontStyle = FontStyles.Bold;
        timerLabel.color = LumiWorldUITheme.Text;
        timerLabel.alignment = TextAlignmentOptions.Center;
        timerLabel.raycastTarget = false;

        GameObject barTrackObj = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
        barTrackObj.transform.SetParent(cRt, false);
        RectTransform barTrackRt = barTrackObj.GetComponent<RectTransform>();
        barTrackRt.anchorMin = new Vector2(0f, 0f);
        barTrackRt.anchorMax = new Vector2(1f, 0f);
        barTrackRt.pivot = new Vector2(0.5f, 0f);
        barTrackRt.offsetMin = new Vector2(18f, 6.5f);
        barTrackRt.offsetMax = new Vector2(-18f, 10.5f);
        Image trackImg = barTrackObj.GetComponent<Image>();
        trackImg.color = LumiWorldUITheme.Inset;
        trackImg.raycastTarget = false;

        GameObject barFillObj = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        barFillObj.transform.SetParent(barTrackRt, false);
        RectTransform barFillRt = barFillObj.GetComponent<RectTransform>();
        barFillRt.anchorMin = new Vector2(0f, 0f);
        barFillRt.anchorMax = new Vector2(0f, 1f);
        barFillRt.pivot = new Vector2(0f, 0.5f);
        barFillRt.offsetMin = Vector2.zero;
        barFillRt.offsetMax = Vector2.zero;
        progressFillImg = barFillObj.GetComponent<Image>();
        progressFillImg.color = new Color(0.90f, 0.58f, 0.14f, 1f);
        progressFillImg.raycastTarget = false;
    }

    private void Update()
    {
        if (!isVisible || fxRoot == null) return;

        var bcr = BuildingConstructionRuntime.HasInstance ? BuildingConstructionRuntime.Instance : null;
        if (bcr == null || string.IsNullOrEmpty(clusterKey) || !bcr.IsUnderConstruction(clusterKey))
        {
            ApplyVisualState(false, 0f, 1f);
            return;
        }

        float rem = bcr.GetRemainingSeconds(clusterKey);
        float progress = bcr.GetProgress01(clusterKey);
        ApplyVisualState(true, rem, progress);

        float dt = Time.deltaTime;
        siteTimer += dt;

        // Animate rhythmic hammer strike: slow lift (0..0.68) -> snappy strike down (0.68..0.84) -> rebound (0.84..1.0)
        int cycle = Mathf.FloorToInt(siteTimer / StrikePeriodSeconds);
        float phase = (siteTimer % StrikePeriodSeconds) / StrikePeriodSeconds;

        if (hammerPivot != null)
        {
            float swingDeg;
            if (phase < 0.65f)
            {
                float liftT = phase / 0.65f;
                swingDeg = Mathf.Lerp(14f, -44f, Mathf.SmoothStep(0f, 1f, liftT));
            }
            else if (phase < 0.82f)
            {
                float strikeT = (phase - 0.65f) / 0.17f;
                swingDeg = Mathf.Lerp(-44f, 22f, strikeT * strikeT);
            }
            else
            {
                float recovT = (phase - 0.82f) / 0.18f;
                swingDeg = Mathf.Lerp(22f, 14f, recovT);
            }
            hammerPivot.localRotation = Quaternion.Euler(0f, -25f, swingDeg);
        }

        // Emit smoke puffs right as the hammer strikes (~phase 0.80)
        if (phase >= 0.78f && cycle != lastStrikeCycle)
        {
            lastStrikeCycle = cycle;
            EmitImpactSmokeBurst();
        }

        TickSmokePuffs(dt);

        float t = Time.unscaledTime;
        if (ringTransform != null)
        {
            ringTransform.localRotation = Quaternion.Euler(0f, t * 22f, 0f);
            float pulse = 1f + Mathf.Sin(t * 3.2f) * 0.03f;
            ringTransform.localScale = new Vector3(pulse, 1f, pulse);
        }

        if (billboardTransform != null && showBadge)
        {
            float bob = Mathf.Sin(t * 2.2f) * 0.04f;
            if (customBadgeAnchorWorldPos.HasValue)
            {
                Vector3 anchor = customBadgeAnchorWorldPos.Value;
                billboardTransform.position = new Vector3(anchor.x, anchor.y + badgeHeight + bob, anchor.z);
            }
            else
            {
                billboardTransform.localPosition = new Vector3(0f, badgeHeight + bob, 0f);
            }
            Camera cam = Camera.main;
            if (cam != null)
            {
                billboardTransform.rotation = cam.transform.rotation;
            }
        }
    }

    private void EmitImpactSmokeBurst()
    {
        int spawned = 0;
        for (int i = 0; i < smokePuffs.Count && spawned < 3; i++)
        {
            var puff = smokePuffs[i];
            if (puff.age < puff.lifetime) continue;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            float speed = Random.Range(0.28f, 0.55f);
            puff.transform.localPosition = new Vector3(Random.Range(-0.14f, 0.14f), 0.18f, Random.Range(-0.14f, 0.14f));
            puff.velocity = new Vector3(Mathf.Cos(ang) * speed, Random.Range(0.45f, 0.78f), Mathf.Sin(ang) * speed);
            puff.age = 0f;
            puff.lifetime = Random.Range(0.65f, 0.95f);
            puff.startScale = Random.Range(0.11f, 0.16f);
            puff.endScale = Random.Range(0.26f, 0.36f);
            puff.transform.localScale = Vector3.one * puff.startScale;
            puff.transform.gameObject.SetActive(true);
            smokePuffs[i] = puff;
            spawned++;
        }
    }

    private void TickSmokePuffs(float dt)
    {
        for (int i = 0; i < smokePuffs.Count; i++)
        {
            var puff = smokePuffs[i];
            if (puff.age >= puff.lifetime) continue;

            puff.age += dt;
            float p = Mathf.Clamp01(puff.age / puff.lifetime);
            if (p >= 1f)
            {
                puff.transform.gameObject.SetActive(false);
                smokePuffs[i] = puff;
                continue;
            }

            puff.transform.localPosition += puff.velocity * dt;
            puff.velocity *= (1f - dt * 1.4f);
            float sc = Mathf.Lerp(puff.startScale, puff.endScale, 1f - Mathf.Pow(1f - p, 2f));
            puff.transform.localScale = Vector3.one * sc;
            if (puff.material != null)
            {
                puff.material.color = new Color(0.96f, 0.94f, 0.89f, (1f - p) * 0.72f);
            }
            smokePuffs[i] = puff;
        }
    }

    private void ApplyVisualState(bool active, float remainingSeconds, float progress01)
    {
        isVisible = active;
        if (fxRoot != null && fxRoot.gameObject.activeSelf != active)
        {
            fxRoot.gameObject.SetActive(active);
        }
        if (billboardTransform != null)
        {
            bool badgeActive = active && showBadge;
            if (billboardTransform.gameObject.activeSelf != badgeActive)
            {
                billboardTransform.gameObject.SetActive(badgeActive);
            }
            if (badgeActive && customBadgeAnchorWorldPos.HasValue)
            {
                Vector3 anchor = customBadgeAnchorWorldPos.Value;
                billboardTransform.position = new Vector3(anchor.x, anchor.y + badgeHeight, anchor.z);
            }
        }

        if (foundationRoot != null)
        {
            foundationRoot.gameObject.SetActive(active && isInitialBuild);
        }

        var st = GetComponent<SettlementTile>();
        if (st != null && st.ContentRoot != null)
        {
            float surfaceY = st.GetTileSurfaceY();
            if (fxRoot != null)
                fxRoot.position = new Vector3(transform.position.x, surfaceY, transform.position.z);

            // Initial Lv.1 construction: hide finished structure + biome decor completely so only construction site shows!
            bool showContent = !active || !isInitialBuild;
            if (st.ContentRoot.gameObject.activeSelf != showContent)
                st.ContentRoot.gameObject.SetActive(showContent);

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform ch = transform.GetChild(i);
                if (ch != null && ch.name.StartsWith("SettlementBiomeDecor_", System.StringComparison.Ordinal))
                {
                    if (ch.gameObject.activeSelf != showContent)
                        ch.gameObject.SetActive(showContent);
                }
            }

            if (showContent) st.ContentRoot.localScale = Vector3.one;
        }

        if (active && timerLabel != null)
        {
            timerLabel.text = $"{labelPrefix} · {BuildingRules.FormatDurationCompact(remainingSeconds)}";
        }

        if (active && progressFillImg != null)
        {
            progressFillImg.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(progress01), 1f);
        }
    }

    private static void ApplyMaterial(GameObject go, Material mat)
    {
        var r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
    }

    private static Shader ResolveLitShader()
    {
        if (cachedLitShader != null) return cachedLitShader;
        cachedLitShader = Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Standard")
            ?? Shader.Find("Sprites/Default");
        return cachedLitShader;
    }

    private static void RemoveCollider(GameObject go)
    {
        var col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
    }
}

/// <summary>
/// Self-contained 3D Firework Burst played above a building when construction finishes.
/// </summary>
public sealed class BuildingCompletionFireworkFx : MonoBehaviour
{
    private sealed class Spark
    {
        public Transform tr;
        public Material mat;
        public Vector3 vel;
        public Color baseColor;
        public float delay;
        public float age;
        public float life;
        public float size;
    }

    private readonly List<Spark> sparks = new List<Spark>();
    private float totalAge;

    public void Launch(float burstHeight)
    {
        Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
        Color[] palette =
        {
            new Color(1.00f, 0.84f, 0.22f, 1f),
            new Color(0.24f, 0.86f, 0.56f, 1f),
            new Color(0.35f, 0.82f, 1.00f, 1f),
            new Color(1.00f, 0.48f, 0.62f, 1f)
        };

        // 2 staggered bursts slightly offset so the celebration reads from any camera angle
        Vector3[] burstOrigins =
        {
            new Vector3(-0.18f, burstHeight, 0.08f),
            new Vector3(0.24f, burstHeight + 0.35f, -0.10f)
        };
        float[] burstDelays = { 0f, 0.22f };

        for (int b = 0; b < burstOrigins.Length; b++)
        {
            Color burstCol = palette[b % palette.Length];
            for (int i = 0; i < 16; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = burstOrigins[b];
                var col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);

                Color c = Color.Lerp(burstCol, palette[(b + i) % palette.Length], 0.45f);
                Material mat = new Material(shader) { color = c };
                var mr = go.GetComponent<Renderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                float phi = Random.Range(0f, Mathf.PI * 2f);
                float cosTheta = Random.Range(-0.25f, 0.95f);
                float sinTheta = Mathf.Sqrt(Mathf.Max(0f, 1f - cosTheta * cosTheta));
                Vector3 dir = new Vector3(Mathf.Cos(phi) * sinTheta, cosTheta, Mathf.Sin(phi) * sinTheta);
                float spd = Random.Range(1.3f, 2.3f);

                go.SetActive(false);
                sparks.Add(new Spark
                {
                    tr = go.transform,
                    mat = mat,
                    vel = dir * spd,
                    baseColor = c,
                    delay = burstDelays[b],
                    age = 0f,
                    life = Random.Range(0.95f, 1.35f),
                    size = Random.Range(0.08f, 0.13f)
                });
            }
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        totalAge += dt;
        bool anyAlive = false;

        for (int i = 0; i < sparks.Count; i++)
        {
            Spark s = sparks[i];
            if (totalAge < s.delay)
            {
                anyAlive = true;
                continue;
            }

            if (!s.tr.gameObject.activeSelf && s.age == 0f)
                s.tr.gameObject.SetActive(true);

            if (s.age >= s.life)
            {
                if (s.tr.gameObject.activeSelf) s.tr.gameObject.SetActive(false);
                continue;
            }

            anyAlive = true;
            s.age += dt;
            float p = Mathf.Clamp01(s.age / s.life);
            s.vel.y -= 2.6f * dt;
            s.vel *= (1f - dt * 0.9f);
            s.tr.localPosition += s.vel * dt;
            s.tr.localScale = Vector3.one * s.size * (1f - p * 0.7f);
            if (s.mat != null)
            {
                s.mat.color = new Color(s.baseColor.r, s.baseColor.g, s.baseColor.b, 1f - p * p);
            }
        }

        if (!anyAlive && totalAge > 0.5f)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < sparks.Count; i++)
        {
            if (sparks[i].mat != null) Destroy(sparks[i].mat);
        }
        sparks.Clear();
    }
}
