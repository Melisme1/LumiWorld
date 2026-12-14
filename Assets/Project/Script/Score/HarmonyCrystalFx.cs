using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared mathematical helper generating a crisp, resolution-independent pointy-top
/// soft-rounded regular hexagon contour starting at 12 o'clock (0, +R) clockwise.
/// Matches the exact pointy-top geometry of HarmonyCore_Emblem and HexCluster_Token.
/// </summary>
internal static class PointyHexGeometry
{
    private const float Sqrt3Over2 = 0.86602540378f;

    // Regular pointy-top hexagon vertices starting at 12 o'clock (top) going clockwise
    private static readonly Vector2[] UnitVertices =
    {
        new Vector2( 0f,          1f),
        new Vector2( Sqrt3Over2,  0.5f),
        new Vector2( Sqrt3Over2, -0.5f),
        new Vector2( 0f,         -1f),
        new Vector2(-Sqrt3Over2, -0.5f),
        new Vector2(-Sqrt3Over2,  0.5f)
    };

    /// <summary>
    /// Computes the maximum regular pointy-top circumradius that fits inside a rect size.
    /// </summary>
    public static float ComputeFitRadius(Vector2 rectSize)
    {
        float byHeight = rectSize.y * 0.5f;
        float byWidth = (rectSize.x * 0.5f) / Sqrt3Over2;
        return Mathf.Max(2f, Mathf.Min(byHeight, byWidth));
    }

    /// <summary>
    /// Builds a closed clockwise contour of a pointy-top rounded hexagon starting at 12 o'clock,
    /// with outward unit normals per point for analytical anti-aliasing and shadow/border rings.
    /// </summary>
    public static void BuildContour(
        float radius,
        float cornerRadius,
        int cornerSegments,
        List<Vector2> outPoints,
        List<Vector2> outNormals)
    {
        outPoints.Clear();
        outNormals.Clear();

        float sideLen = radius; // For a regular hexagon, side length == circumradius
        float cr = Mathf.Clamp(cornerRadius, 0.5f, sideLen * 0.42f);
        // For a 120-degree interior corner (60-degree turn), tangent trim along each edge is cr * tan(30 deg)
        float trim = cr * 0.57735027f;
        // Distance from vertex to fillet arc center along inward bisector is cr / sin(60 deg)
        float centerInset = cr / Sqrt3Over2;

        int segs = Mathf.Clamp(cornerSegments, 2, 16);

        // Start cleanly at 12 o'clock (midpoint of the top vertex fillet arc) so clockwise progress begins at exact top!
        for (int corner = 0; corner < 6; corner++)
        {
            Vector2 vCur = UnitVertices[corner] * radius;
            Vector2 vPrev = UnitVertices[(corner + 5) % 6] * radius;
            Vector2 vNext = UnitVertices[(corner + 1) % 6] * radius;

            Vector2 dirToPrev = (vPrev - vCur).normalized;
            Vector2 dirToNext = (vNext - vCur).normalized;
            Vector2 bisectorIn = (dirToPrev + dirToNext).normalized;

            Vector2 arcCenter = vCur + bisectorIn * centerInset;
            Vector2 pEnter = vCur + dirToPrev * trim;
            Vector2 pExit = vCur + dirToNext * trim;

            Vector2 nEnter = (pEnter - arcCenter).normalized;
            Vector2 nExit = (pExit - arcCenter).normalized;

            float aStart = Mathf.Atan2(nEnter.y, nEnter.x);
            float aEnd = Mathf.Atan2(nExit.y, nExit.x);
            // Clockwise turn of 60 degrees (negative angle delta)
            float delta = aEnd - aStart;
            while (delta > 0f) delta -= Mathf.PI * 2f;
            while (delta < -Mathf.PI * 2f) delta += Mathf.PI * 2f;

            for (int s = 0; s <= segs; s++)
            {
                float t = s / (float)segs;
                float ang = aStart + delta * t;
                Vector2 n = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 pt = arcCenter + n * cr;
                outPoints.Add(pt);
                outNormals.Add(n);
            }
        }

        // Rotate list so index 0 is the exact 12 o'clock apex (midpoint of corner 0's arc)
        int apexIndex = segs / 2;
        if (apexIndex > 0 && apexIndex < outPoints.Count)
        {
            RotateList(outPoints, apexIndex);
            RotateList(outNormals, apexIndex);
        }
    }

    public static bool ContainsPoint(Vector2 localPoint, float radius)
    {
        // Fast exact pointy-top regular hexagon containment test
        float ax = Mathf.Abs(localPoint.x);
        float ay = Mathf.Abs(localPoint.y);
        float inradius = radius * Sqrt3Over2;
        if (ax > inradius || ay > radius) return false;
        return (ay * 0.5f + ax * Sqrt3Over2) <= inradius;
    }

    public static void AddFillFan(VertexHelper vh, List<Vector2> pts, List<Vector2> norms, Vector2 offset, float normalOffset, Color32 color)
    {
        int n = pts.Count;
        if (n < 3) return;
        int centerIdx = vh.currentVertCount;
        vh.AddVert(offset, color, Vector2.zero);
        for (int i = 0; i < n; i++)
            vh.AddVert(pts[i] + offset + norms[i] * normalOffset, color, Vector2.zero);
        for (int i = 0; i < n; i++)
            vh.AddTriangle(centerIdx, centerIdx + 1 + i, centerIdx + 1 + ((i + 1) % n));
    }

    public static void AddClosedStrip(
        VertexHelper vh,
        List<Vector2> pts,
        List<Vector2> norms,
        Vector2 offset,
        float innerNormalOffset,
        float outerNormalOffset,
        Color32 innerCol,
        Color32 outerCol)
    {
        int n = pts.Count;
        if (n < 3) return;
        int start = vh.currentVertCount;
        for (int i = 0; i < n; i++)
        {
            vh.AddVert(pts[i] + offset + norms[i] * innerNormalOffset, innerCol, Vector2.zero);
            vh.AddVert(pts[i] + offset + norms[i] * outerNormalOffset, outerCol, Vector2.zero);
        }
        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            int i0 = start + i * 2;
            int i1 = start + next * 2;
            vh.AddTriangle(i0, i0 + 1, i1 + 1);
            vh.AddTriangle(i0, i1 + 1, i1);
        }
    }

    private static void RotateList(List<Vector2> list, int shift)
    {
        int n = list.Count;
        var copy = new Vector2[n];
        for (int i = 0; i < n; i++)
            copy[i] = list[(i + shift) % n];
        list.Clear();
        list.AddRange(copy);
    }
}

/// <summary>
/// Resolution-independent vector pointy-top Warm Stone hexagonal medallion shell (Option 1A).
/// Renders multi-pass warm drop shadow, crisp Warm Ivory outer rim (#FAF8F4), hairline border (#D6CFC5),
/// and a subtly recessed warm cream interior (#F2EDE4) framing HarmonyCore_Emblem with zero 9-slice stretching.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class HarmonyMedallionShellGraphic : MaskableGraphic, ICanvasRaycastFilter
{
    public Color outerFill = new Color(0.980f, 0.973f, 0.957f, 1f);      // #FAF8F4 Warm Ivory
    public Color outerBorder = new Color(0.839f, 0.812f, 0.773f, 1f);    // #D6CFC5 Warm Edge
    public Color innerWellFill = new Color(0.949f, 0.929f, 0.894f, 1f);  // #F2EDE4 Recessed Cream
    public float cornerRadius = 11f;
    public float borderWidth = 1.6f;
    public float innerInset = 10.5f;
    public float shadowAlpha = 0.22f;
    public float shadowDepth = 4.5f;
    public float shadowSpread = 7.5f;

    private readonly List<Vector2> outerPts = new List<Vector2>(64);
    private readonly List<Vector2> outerNorms = new List<Vector2>(64);
    private readonly List<Vector2> innerPts = new List<Vector2>(64);
    private readonly List<Vector2> innerNorms = new List<Vector2>(64);

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 local))
            return false;
        float r = PointyHexGeometry.ComputeFitRadius(rectTransform.rect.size);
        return PointyHexGeometry.ContainsPoint(local, r + 4f);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Vector2 size = rectTransform.rect.size;
        if (size.x < 8f || size.y < 8f) return;

        float radius = PointyHexGeometry.ComputeFitRadius(size);
        PointyHexGeometry.BuildContour(radius, cornerRadius, 8, outerPts, outerNorms);

        const float aa = 1.25f;
        float halfAA = aa * 0.5f;

        // 1. Soft multi-band warm drop shadow matching Card Deck elevation
        if (shadowAlpha > 0.005f)
        {
            Vector2 sOff = new Vector2(0f, -shadowDepth);
            Color32 sCore = new Color(0.11f, 0.16f, 0.18f, shadowAlpha);
            Color32 sClear = new Color(0.11f, 0.16f, 0.18f, 0f);
            PointyHexGeometry.AddFillFan(vh, outerPts, outerNorms, sOff, -1.5f, sCore);
            PointyHexGeometry.AddClosedStrip(vh, outerPts, outerNorms, sOff, -1.5f, shadowSpread, sCore, sClear);
        }

        // 2. Warm Ivory outer shell + crisp anti-aliased border
        Color32 fill32 = outerFill * color;
        Color32 border32 = outerBorder * color;
        Color32 borderClear = border32;
        borderClear.a = 0;

        float bw = Mathf.Max(aa, borderWidth);
        PointyHexGeometry.AddFillFan(vh, outerPts, outerNorms, Vector2.zero, -bw - halfAA, fill32);
        PointyHexGeometry.AddClosedStrip(vh, outerPts, outerNorms, Vector2.zero, -bw - halfAA, -bw + halfAA, fill32, border32);
        PointyHexGeometry.AddClosedStrip(vh, outerPts, outerNorms, Vector2.zero, -bw + halfAA, -halfAA, border32, border32);
        PointyHexGeometry.AddClosedStrip(vh, outerPts, outerNorms, Vector2.zero, -halfAA, halfAA, border32, borderClear);

        // 3. Soft recessed warm cream interior well behind HarmonyCore_Emblem
        float innerR = Mathf.Max(6f, radius - innerInset);
        PointyHexGeometry.BuildContour(innerR, Mathf.Max(2f, cornerRadius * 0.72f), 6, innerPts, innerNorms);
        Color32 well32 = innerWellFill * color;
        Color32 wellClear = well32;
        wellClear.a = 0;
        PointyHexGeometry.AddFillFan(vh, innerPts, innerNorms, Vector2.zero, -halfAA, well32);
        PointyHexGeometry.AddClosedStrip(vh, innerPts, innerNorms, Vector2.zero, -halfAA, halfAA, well32, wellClear);
    }
}

/// <summary>
/// Resolution-independent pointy-top soft-rounded hexagonal progress rim starting at 12 o'clock clockwise.
/// Renders a recessed Warm Stone track (#E2DBD0), anti-aliased Botanical Sage -> Honey Gold fill,
/// gentle sunlit tip glow, and expanding warm ripple on Harmony gain / milestone reached.
/// </summary>
public sealed class HarmonyCrystalFx : MaskableGraphic
{
    private static readonly Color TrackWarmStone = new Color(0.882f, 0.855f, 0.812f, 0.96f);     // #E1DACF
    private static readonly Color ProgressStartSage = new Color(0.369f, 0.620f, 0.267f, 1f);     // #5E9E44
    private static readonly Color ProgressEndGold = new Color(0.898f, 0.659f, 0.294f, 1f);       // #E5A84B
    private static readonly Color RippleGold = new Color(0.953f, 0.820f, 0.525f, 1f);            // #F3D186

    public float progress;
    public bool hovered;
    public float trackInset = 7.2f;
    public float strokeHalfWidth = 2.45f;
    public float cornerRadius = 9.5f;

    private readonly List<Vector2> pts = new List<Vector2>(64);
    private readonly List<Vector2> norms = new List<Vector2>(64);
    private readonly List<float> cumLen = new List<float>(66);

    private float flashTime = -10f;
    private float flashDuration = 0.60f;
    private float hoverBlend;
    private float prevProgress = -1f;
    private float prevHover = -1f;
    private float prevFlash = -1f;

    public void Flash(bool milestone = false)
    {
        flashDuration = milestone ? 0.80f : 0.52f;
        flashTime = Time.unscaledTime;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        hoverBlend = Mathf.MoveTowards(hoverBlend, hovered ? 1f : 0f, dt * 6f);
        float flash = Mathf.Clamp01(1f - (Time.unscaledTime - flashTime) / Mathf.Max(0.01f, flashDuration));

        bool tipAnimating = progress > 0.005f && progress < 0.999f;
        if (!Mathf.Approximately(progress, prevProgress) ||
            !Mathf.Approximately(hoverBlend, prevHover) ||
            !Mathf.Approximately(flash, prevFlash) ||
            flash > 0f || tipAnimating)
        {
            SetVerticesDirty();
            prevProgress = progress;
            prevHover = hoverBlend;
            prevFlash = flash;
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Vector2 size = rectTransform.rect.size;
        if (size.x < 8f || size.y < 8f) return;

        float outerR = PointyHexGeometry.ComputeFitRadius(size);
        float trackR = Mathf.Max(6f, outerR - trackInset);
        PointyHexGeometry.BuildContour(trackR, cornerRadius, 8, pts, norms);
        if (pts.Count < 3) return;

        float clamped = Mathf.Clamp01(progress);
        float flash = Mathf.Clamp01(1f - (Time.unscaledTime - flashTime) / Mathf.Max(0.01f, flashDuration));
        const float aa = 1.05f;

        // 1. Recessed Warm Stone groove around full pointy-top hex perimeter
        AddAntiAliasedClosedBand(vh, pts, norms, -strokeHalfWidth, strokeHalfWidth, aa, TrackWarmStone);

        // 2. Smooth clockwise Sage -> Honey Gold progress arc starting at 12 o'clock
        if (clamped > 0.002f)
        {
            Color startCol = Color.Lerp(ProgressStartSage, Color.white, hoverBlend * 0.10f + flash * 0.25f);
            Color endCol = Color.Lerp(ProgressEndGold, Color.white, hoverBlend * 0.12f + flash * 0.28f);

            Vector2 tipPos = AddRoundedProgressArc(vh, pts, norms, clamped, strokeHalfWidth, aa, startCol, endCol);

            // Round cap at 12 o'clock start + gentle warm sunlight bead at leading edge
            AddSoftCap(vh, pts[0], strokeHalfWidth + aa * 0.35f, startCol, 10);
            AddSoftCap(vh, tipPos, strokeHalfWidth + aa * 0.35f, endCol, 10);

            if (clamped < 0.998f)
            {
                float breath = 0.90f + 0.10f * Mathf.Sin(Time.unscaledTime * 3.8f);
                AddRadialGlow(vh, tipPos, 8.2f * breath, new Color(endCol.r, endCol.g, endCol.b, 0.30f), 12);
                AddRadialGlow(vh, tipPos, 3.6f * breath, new Color(1f, 0.98f, 0.90f, 0.90f), 10);
            }
        }

        // 3. Expanding warm honey-gold ripple on Harmony gain / Milestone
        if (flash > 0.001f)
        {
            float expand = (1f - flash) * 14f;
            Color ripple = RippleGold;
            ripple.a = flash * flash * 0.68f;
            float rOff = trackInset + expand;
            AddAntiAliasedClosedBand(vh, pts, norms, rOff - 1.2f, rOff + 1.2f, 1.1f, ripple);
        }
    }

    private void AddAntiAliasedClosedBand(
        VertexHelper vh,
        List<Vector2> contour,
        List<Vector2> contourNorms,
        float innerOff,
        float outerOff,
        float aa,
        Color col)
    {
        Color32 solid = col;
        Color32 clear = solid;
        clear.a = 0;

        PointyHexGeometry.AddClosedStrip(vh, contour, contourNorms, Vector2.zero, innerOff - aa, innerOff, clear, solid);
        PointyHexGeometry.AddClosedStrip(vh, contour, contourNorms, Vector2.zero, innerOff, outerOff, solid, solid);
        PointyHexGeometry.AddClosedStrip(vh, contour, contourNorms, Vector2.zero, outerOff, outerOff + aa, solid, clear);
    }

    private Vector2 AddRoundedProgressArc(
        VertexHelper vh,
        List<Vector2> contour,
        List<Vector2> contourNorms,
        float fraction,
        float halfW,
        float aa,
        Color startColor,
        Color endColor)
    {
        int n = contour.Count;
        cumLen.Clear();
        cumLen.Add(0f);
        float total = 0f;
        for (int i = 0; i < n; i++)
        {
            total += Vector2.Distance(contour[i], contour[(i + 1) % n]);
            cumLen.Add(total);
        }

        float targetLen = Mathf.Clamp01(fraction) * total;
        if (targetLen <= 0.01f) return contour[0];

        Vector2 tipPos = contour[0];
        for (int i = 0; i < n; i++)
        {
            float segStart = cumLen[i];
            if (segStart >= targetLen - 0.001f) break;

            int next = (i + 1) % n;
            float segEnd = cumLen[i + 1];
            float segLen = segEnd - segStart;
            if (segLen < 0.0001f) continue;

            float take = Mathf.Min(segLen, targetLen - segStart);
            float t = take / segLen;

            Vector2 pA = contour[i];
            Vector2 nA = contourNorms[i];
            Vector2 pB = Vector2.Lerp(contour[i], contour[next], t);
            Vector2 nB = Vector2.Lerp(contourNorms[i], contourNorms[next], t).normalized;

            float uA = segStart / total;
            float uB = (segStart + take) / total;
            Color cA = Color.Lerp(startColor, endColor, uA);
            Color cB = Color.Lerp(startColor, endColor, uB);

            AddAntiAliasedQuadSegment(vh, pA, nA, pB, nB, -halfW, halfW, aa, cA, cB);
            tipPos = pB;
        }

        return tipPos;
    }

    private static void AddAntiAliasedQuadSegment(
        VertexHelper vh,
        Vector2 pA, Vector2 nA,
        Vector2 pB, Vector2 nB,
        float innerOff, float outerOff, float aa,
        Color cA, Color cB)
    {
        Color32 aSolid = cA;
        Color32 bSolid = cB;
        Color32 aClear = aSolid; aClear.a = 0;
        Color32 bClear = bSolid; bClear.a = 0;

        AddQuad(vh, pA + nA * (innerOff - aa), pA + nA * innerOff, pB + nB * innerOff, pB + nB * (innerOff - aa), aClear, aSolid, bSolid, bClear);
        AddQuad(vh, pA + nA * innerOff, pA + nA * outerOff, pB + nB * outerOff, pB + nB * innerOff, aSolid, aSolid, bSolid, bSolid);
        AddQuad(vh, pA + nA * outerOff, pA + nA * (outerOff + aa), pB + nB * (outerOff + aa), pB + nB * outerOff, aSolid, aClear, bClear, bSolid);
    }

    private static void AddQuad(
        VertexHelper vh,
        Vector2 v0, Vector2 v1, Vector2 v2, Vector2 v3,
        Color32 c0, Color32 c1, Color32 c2, Color32 c3)
    {
        int s = vh.currentVertCount;
        vh.AddVert(v0, c0, Vector2.zero);
        vh.AddVert(v1, c1, Vector2.zero);
        vh.AddVert(v2, c2, Vector2.zero);
        vh.AddVert(v3, c3, Vector2.zero);
        vh.AddTriangle(s, s + 1, s + 2);
        vh.AddTriangle(s, s + 2, s + 3);
    }

    private static void AddSoftCap(VertexHelper vh, Vector2 center, float radius, Color col, int segs)
    {
        Color32 solid = col;
        Color32 clear = solid;
        clear.a = 0;
        float coreR = Mathf.Max(0.4f, radius - 0.9f);

        int cIdx = vh.currentVertCount;
        vh.AddVert(center, solid, Vector2.zero);
        int ringStart = vh.currentVertCount;
        for (int i = 0; i < segs; i++)
        {
            float a = i * (Mathf.PI * 2f / segs);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            vh.AddVert(center + dir * coreR, solid, Vector2.zero);
            vh.AddVert(center + dir * radius, clear, Vector2.zero);
        }
        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            int i0 = ringStart + i * 2;
            int i1 = ringStart + next * 2;
            vh.AddTriangle(cIdx, i0, i1);
            vh.AddTriangle(i0, i0 + 1, i1 + 1);
            vh.AddTriangle(i0, i1 + 1, i1);
        }
    }

    private static void AddRadialGlow(VertexHelper vh, Vector2 center, float radius, Color centerColor, int segments)
    {
        int cIdx = vh.currentVertCount;
        vh.AddVert(center, centerColor, Vector2.zero);
        Color edgeColor = new Color(centerColor.r, centerColor.g, centerColor.b, 0f);
        for (int i = 0; i < segments; i++)
        {
            float a = i * (Mathf.PI * 2f / segments);
            vh.AddVert(center + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius), edgeColor, Vector2.zero);
        }
        for (int i = 0; i < segments; i++)
            vh.AddTriangle(cIdx, cIdx + 1 + i, cIdx + 1 + ((i + 1) % segments));
    }
}

/// <summary>
/// Gentle, cozy botanical sunlit pollen motes & soft ambient warmth for the Harmony medallion.
/// Calm at rest (zero noisy neon diamond stars); rises cleanly with warm sage/gold motes on gain or milestone.
/// </summary>
public sealed class HarmonySparkleOverlay : MaskableGraphic
{
    private struct BurstMote
    {
        public Vector2 Origin;
        public Vector2 Velocity;
        public float Age;
        public float Life;
        public float Size;
        public Color Tint;
    }

    public bool drawAmbientHalo = true;
    public bool hovered;

    private readonly BurstMote[] motes = new BurstMote[14];
    private int moteCursor;
    private float hoverBlend;
    private bool hasActiveMotes;

    public void TriggerBurst(int count = 7)
    {
        Vector2 half = rectTransform.rect.size * 0.5f;
        int n = Mathf.Clamp(count, 1, motes.Length);
        for (int i = 0; i < n; i++)
        {
            float angle = (i / (float)n) * Mathf.PI * 2f + Random.Range(-0.24f, 0.24f);
            float startR = Random.Range(0.32f, 0.65f);
            Vector2 origin = new Vector2(Mathf.Cos(angle) * half.x * startR, Mathf.Sin(angle) * half.y * startR);
            Vector2 vel = new Vector2(
                Mathf.Cos(angle) * Random.Range(14f, 32f),
                Mathf.Sin(angle) * Random.Range(10f, 24f) + Random.Range(18f, 36f));

            motes[moteCursor] = new BurstMote
            {
                Origin = origin,
                Velocity = vel,
                Age = 0f,
                Life = Random.Range(0.55f, 0.90f),
                Size = Random.Range(4.5f, 8.2f),
                Tint = (i % 2 == 0)
                    ? new Color(0.953f, 0.820f, 0.490f, 1f)  // Warm Honey Gold
                    : new Color(0.650f, 0.855f, 0.470f, 1f)  // Sunlit Sprout Sage
            };
            moteCursor = (moteCursor + 1) % motes.Length;
        }
        hasActiveMotes = true;
        SetVerticesDirty();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float prevHover = hoverBlend;
        hoverBlend = Mathf.MoveTowards(hoverBlend, hovered ? 1f : 0f, dt * 6f);

        bool anyAlive = false;
        for (int i = 0; i < motes.Length; i++)
        {
            if (motes[i].Life > 0f)
            {
                motes[i].Age += dt;
                if (motes[i].Age >= motes[i].Life)
                    motes[i].Life = 0f;
                else
                    anyAlive = true;
            }
        }
        hasActiveMotes = anyAlive;

        if (drawAmbientHalo || hasActiveMotes || !Mathf.Approximately(prevHover, hoverBlend))
            SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Vector2 half = rectTransform.rect.size * 0.5f;
        if (half.x < 4f || half.y < 4f) return;

        float t = Time.unscaledTime;

        // 1. Quiet, warm sunlit aura behind the medallion (deepens softly on hover)
        if (drawAmbientHalo)
        {
            float breath = 0.88f + 0.12f * Mathf.Sin(t * 1.4f);
            float haloA = (0.07f + hoverBlend * 0.10f) * breath;
            AddSoftDisc(vh, Vector2.zero, Mathf.Min(half.x, half.y) * 1.04f, new Color(0.98f, 0.92f, 0.72f, haloA), 20);
        }

        // 2. Warm rising pollen motes on Harmony gain / Milestone
        for (int i = 0; i < motes.Length; i++)
        {
            if (motes[i].Life <= 0f) continue;
            float u = Mathf.Clamp01(motes[i].Age / motes[i].Life);
            float fade = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.35f);
            Vector2 pos = motes[i].Origin + motes[i].Velocity * u;
            Color c = motes[i].Tint;
            c.a = fade * 0.85f;
            float r = motes[i].Size * (1.05f - 0.30f * u);
            AddSoftDisc(vh, pos, r * 1.45f, new Color(c.r, c.g, c.b, c.a * 0.35f), 10);
            AddSoftDisc(vh, pos, r * 0.65f, new Color(1f, 0.99f, 0.94f, c.a), 10);
        }
    }

    private static void AddSoftDisc(VertexHelper vh, Vector2 center, float radius, Color centerColor, int segments)
    {
        int cIdx = vh.currentVertCount;
        vh.AddVert(center, centerColor, Vector2.zero);
        Color zero = new Color(centerColor.r, centerColor.g, centerColor.b, 0f);
        for (int i = 0; i < segments; i++)
        {
            float a = i * (Mathf.PI * 2f / segments);
            vh.AddVert(center + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius), zero, Vector2.zero);
        }
        for (int i = 0; i < segments; i++)
            vh.AddTriangle(cIdx, cIdx + 1 + i, cIdx + 1 + ((i + 1) % segments));
    }
}

/// <summary>
/// Tactile vector shadow + pointy-top rounded honey-gold selection aura behind each fanned HexCluster_Token.
/// </summary>
public sealed class HarmonyChargeGlowFx : MaskableGraphic
{
    public bool activeCharge;
    public bool placementMode;
    public bool hovered;
    public float phaseOffset;

    private readonly List<Vector2> pts = new List<Vector2>(48);
    private readonly List<Vector2> norms = new List<Vector2>(48);
    private float hoverBlend;

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float prev = hoverBlend;
        hoverBlend = Mathf.MoveTowards(hoverBlend, hovered ? 1f : 0f, dt * 8f);

        if (activeCharge && (placementMode || hoverBlend > 0.01f || !Mathf.Approximately(prev, hoverBlend)))
            SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!activeCharge) return;

        Vector2 size = rectTransform.rect.size;
        if (size.x < 6f || size.y < 6f) return;

        float radius = PointyHexGeometry.ComputeFitRadius(size) * 0.88f;
        PointyHexGeometry.BuildContour(radius, 5.5f, 5, pts, norms);

        // 1. Soft grounding shadow under the ceramic hex token (shifts down cleanly on hover lift)
        float dropY = -3.2f - hoverBlend * 3.5f;
        float shadowA = 0.22f + hoverBlend * 0.10f;
        Color32 sCore = new Color(0.11f, 0.16f, 0.18f, shadowA);
        Color32 sClear = new Color(0.11f, 0.16f, 0.18f, 0f);
        PointyHexGeometry.AddFillFan(vh, pts, norms, new Vector2(0f, dropY), -1f, sCore);
        PointyHexGeometry.AddClosedStrip(vh, pts, norms, new Vector2(0f, dropY), -1f, 5.5f + hoverBlend * 2.5f, sCore, sClear);

        // 2. Crisp warm honey-gold / sage hex aura when hovered or actively placing land
        if (placementMode || hoverBlend > 0.02f)
        {
            float pulse = placementMode
                ? (0.72f + 0.28f * Mathf.Sin((Time.unscaledTime + phaseOffset) * 5.2f))
                : 1f;
            Color aura = placementMode
                ? new Color(0.92f, 0.69f, 0.27f, (0.58f + hoverBlend * 0.24f) * pulse)
                : new Color(0.98f, 0.96f, 0.88f, hoverBlend * 0.52f);
            Color32 solid = aura;
            Color32 clear = solid;
            clear.a = 0;

            PointyHexGeometry.AddClosedStrip(vh, pts, norms, Vector2.zero, -1.5f, 2.2f, solid, solid);
            PointyHexGeometry.AddClosedStrip(vh, pts, norms, Vector2.zero, 2.2f, 7.5f, solid, clear);
        }
    }
}
