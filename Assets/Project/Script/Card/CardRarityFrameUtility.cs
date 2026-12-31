using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using LumiWorld.Acs;

/// <summary>
/// Shared helper for loading and attaching cozy outer Satin Foil Silver (Epic) / Gold (Legend)
/// card frames with UI shimmer shader, rounded artwork masks, and directional Raise/Lower arrows
/// across CardUI and CardShopUI.
/// </summary>
public static class CardRarityFrameUtility
{
    public const float FrameBleedFracX = 44f / 1024f;
    public const float FrameBleedFracY = 44f / 1536f;

    private const string FrameSilverResource = "CardFrames/Frame_Epic_Silver";
    private const string FrameGoldResource   = "CardFrames/Frame_Legend_Gold";
    private const string ArrowRaiseResource  = "CardFrames/Arrow_Raise";
    private const string ArrowLowerResource  = "CardFrames/Arrow_Lower";
    private const string MatEpicResource     = "CardFrames/Mat_RarityShimmer_Epic";
    private const string MatLegendResource   = "CardFrames/Mat_RarityShimmer_Legend";
    private const string ShimmerShaderName   = "LumiWorld/UI/CardRarityShimmer";
    private const string PrismaticShaderName = "LumiWorld/UI/CardPrismaticGemShimmer";

    private static Sprite s_GoodFrame;
    private static Sprite s_SilverFrame;
    private static Sprite s_GoldFrame;
    private static Sprite s_PrismaticGemFrame;
    private static Sprite s_ArrowRaise;
    private static Sprite s_ArrowLower;
    private static Material s_GoodShimmerMat;
    private static Material s_EpicShimmerMat;
    private static Material s_LegendShimmerMat;
    private static Material s_PrismaticGemShimmerMat;
    private static readonly Dictionary<int, Sprite> s_RoundedMasks = new Dictionary<int, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        s_GoodFrame = null;
        s_SilverFrame = null;
        s_GoldFrame = null;
        s_PrismaticGemFrame = null;
        s_ArrowRaise = null;
        s_ArrowLower = null;
        s_GoodShimmerMat = null;
        s_EpicShimmerMat = null;
        s_LegendShimmerMat = null;
        s_PrismaticGemShimmerMat = null;
        s_RoundedMasks.Clear();
    }

    /// <summary>
    /// Viền thẻ pha lê 7 màu (Prismatic Gem) dùng cho Linh thú Trợ thủ (như Dê Thần Goat).
    /// Kết hợp cùng <see cref="GetPrismaticGemShimmerMaterial"/> để phản chiếu ánh sáng 7 màu lấp lánh thời gian thực.
    /// </summary>
    public static Sprite GetPrismaticGemFrameSprite()
    {
        if (s_PrismaticGemFrame == null)
        {
            s_PrismaticGemFrame = CreateProceduralRarityRimSprite(
                "CardFrame_PrismaticGem",
                new Color(0.92f, 0.96f, 1.0f, 1f),
                new Color(1.0f, 1.0f, 1.0f, 1f));
        }
        return s_PrismaticGemFrame;
    }

    public static Material GetPrismaticGemShimmerMaterial()
    {
        if (s_PrismaticGemShimmerMat != null) return s_PrismaticGemShimmerMat;

        Shader shader = Shader.Find(PrismaticShaderName);
        if (shader == null || !shader.isSupported)
            return GetRarityShimmerMaterial(CardRarity.Legend);

        s_PrismaticGemShimmerMat = new Material(shader)
        {
            name = "Mat_CardPrismaticGemShimmer_Runtime",
            hideFlags = HideFlags.HideAndDontSave
        };
        s_PrismaticGemShimmerMat.SetFloat("_RainbowSpeed", 0.44f);
        s_PrismaticGemShimmerMat.SetFloat("_RainbowScale", 1.75f);
        s_PrismaticGemShimmerMat.SetFloat("_FacetStrength", 0.62f);
        s_PrismaticGemShimmerMat.SetFloat("_ShimmerSpeed", 0.38f);
        s_PrismaticGemShimmerMat.SetFloat("_ShimmerWidth", 0.14f);
        s_PrismaticGemShimmerMat.SetFloat("_ShimmerIntensity", 1.05f);
        s_PrismaticGemShimmerMat.SetFloat("_GlintSpeed", 2.8f);
        s_PrismaticGemShimmerMat.SetFloat("_GlintIntensity", 1.25f);
        return s_PrismaticGemShimmerMat;
    }

    public static Sprite GetRarityFrameSprite(CardRarity rarity, HybridTier hybridTier = HybridTier.None)
    {
        switch (rarity)
        {
            case CardRarity.Epic:
                if (s_SilverFrame == null) s_SilverFrame = Resources.Load<Sprite>(FrameSilverResource);
                if (s_SilverFrame == null)
                    s_SilverFrame = CreateProceduralRarityRimSprite("CardFrame_Epic", new Color(0.56f, 0.42f, 0.78f, 1f), new Color(0.88f, 0.84f, 0.96f, 1f));
                return s_SilverFrame;
            case CardRarity.Legend:
                if (s_GoldFrame == null) s_GoldFrame = Resources.Load<Sprite>(FrameGoldResource);
                if (s_GoldFrame == null)
                    s_GoldFrame = CreateProceduralRarityRimSprite("CardFrame_Legend", new Color(0.84f, 0.56f, 0.14f, 1f), new Color(1f, 0.90f, 0.46f, 1f));
                return s_GoldFrame;
            default:
                if (hybridTier == HybridTier.Good)
                {
                    if (s_GoodFrame == null)
                        s_GoodFrame = CreateProceduralRarityRimSprite("CardFrame_Good", new Color(0.24f, 0.58f, 0.36f, 1f), new Color(0.56f, 0.88f, 0.64f, 1f));
                    return s_GoodFrame;
                }
                if (hybridTier == HybridTier.Epic)
                    return GetRarityFrameSprite(CardRarity.Epic);
                if (hybridTier == HybridTier.Legendary)
                    return GetRarityFrameSprite(CardRarity.Legend);
                return null;
        }
    }

    public static Material GetRarityShimmerMaterial(CardRarity rarity, HybridTier hybridTier = HybridTier.None)
    {
        switch (rarity)
        {
            case CardRarity.Epic:
                if (s_EpicShimmerMat == null) s_EpicShimmerMat = Resources.Load<Material>(MatEpicResource);
                if (s_EpicShimmerMat == null) s_EpicShimmerMat = CreateRuntimeShimmerMaterial(rarity, HybridTier.Epic);
                return s_EpicShimmerMat;
            case CardRarity.Legend:
                if (s_LegendShimmerMat == null) s_LegendShimmerMat = Resources.Load<Material>(MatLegendResource);
                if (s_LegendShimmerMat == null) s_LegendShimmerMat = CreateRuntimeShimmerMaterial(rarity, HybridTier.Legendary);
                return s_LegendShimmerMat;
            default:
                if (hybridTier == HybridTier.Good)
                {
                    if (s_GoodShimmerMat == null) s_GoodShimmerMat = CreateRuntimeShimmerMaterial(rarity, HybridTier.Good);
                    return s_GoodShimmerMat;
                }
                if (hybridTier == HybridTier.Epic) return GetRarityShimmerMaterial(CardRarity.Epic);
                if (hybridTier == HybridTier.Legendary) return GetRarityShimmerMaterial(CardRarity.Legend);
                return null;
        }
    }

    private static Material CreateRuntimeShimmerMaterial(CardRarity rarity, HybridTier hybridTier = HybridTier.None)
    {
        Shader shader = Shader.Find(ShimmerShaderName);
        if (shader == null || !shader.isSupported) return null;

        Material mat = new Material(shader)
        {
            name = $"Mat_RarityShimmer_{rarity}_{hybridTier}_Runtime",
            hideFlags = HideFlags.HideAndDontSave
        };

        if (rarity == CardRarity.Legend || hybridTier == HybridTier.Legendary)
        {
            mat.SetColor("_ShimmerColor", new Color(1f, 0.96f, 0.78f, 1f));
            mat.SetFloat("_ShimmerSpeed", 0.25f);
            mat.SetFloat("_ShimmerWidth", 0.14f);
            mat.SetFloat("_ShimmerIntensity", 0.52f);
            mat.SetColor("_GlintColor", new Color(1f, 0.94f, 0.66f, 1f));
            mat.SetFloat("_GlintSpeed", 1.95f);
            mat.SetFloat("_GlintIntensity", 0.62f);
        }
        else if (rarity == CardRarity.Epic || hybridTier == HybridTier.Epic)
        {
            mat.SetColor("_ShimmerColor", new Color(0.90f, 0.96f, 1f, 1f));
            mat.SetFloat("_ShimmerSpeed", 0.22f);
            mat.SetFloat("_ShimmerWidth", 0.14f);
            mat.SetFloat("_ShimmerIntensity", 0.38f);
            mat.SetColor("_GlintColor", new Color(0.86f, 0.95f, 1f, 1f));
            mat.SetFloat("_GlintSpeed", 1.65f);
            mat.SetFloat("_GlintIntensity", 0.45f);
        }
        else
        {
            mat.SetColor("_ShimmerColor", new Color(0.76f, 0.96f, 0.82f, 1f));
            mat.SetFloat("_ShimmerSpeed", 0.18f);
            mat.SetFloat("_ShimmerWidth", 0.12f);
            mat.SetFloat("_ShimmerIntensity", 0.20f);
            mat.SetColor("_GlintColor", new Color(0.82f, 0.98f, 0.86f, 1f));
            mat.SetFloat("_GlintSpeed", 1.25f);
            mat.SetFloat("_GlintIntensity", 0.22f);
        }

        return mat;
    }

    private static Sprite CreateProceduralRarityRimSprite(string spriteName, Color outerRim, Color innerHighlight)
    {
        const int w = 128;
        const int h = 192;
        const float outerR = 14f;
        const float innerInset = 7.5f;
        const float innerR = 9f;

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = spriteName,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color[] px = new Color[w * h];
        float hw = w * 0.5f;
        float hh = h * 0.5f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float pxX = x + 0.5f - hw;
                float pxY = y + 0.5f - hh;

                float dOut = RoundedRectSdf(pxX, pxY, hw - 1.5f, hh - 1.5f, outerR);
                float dIn = RoundedRectSdf(pxX, pxY, hw - innerInset, hh - innerInset, innerR);

                if (dOut > 0.6f || dIn < -0.6f)
                {
                    px[y * w + x] = Color.clear;
                    continue;
                }

                float aOut = Mathf.Clamp01(0.6f - dOut);
                float aIn = Mathf.Clamp01(dIn + 0.6f);
                float ringAlpha = Mathf.Min(aOut, aIn);

                float bevelT = Mathf.Clamp01(-dOut / Mathf.Max(1f, innerInset - 1.5f));
                float cornerHighlight = 0.5f + 0.5f * Mathf.Sin((x / (float)w + y / (float)h) * Mathf.PI * 2f);
                Color col = Color.Lerp(outerRim, innerHighlight, bevelT * 0.72f + cornerHighlight * 0.18f);
                col.a = ringAlpha * 0.96f;
                px[y * w + x] = col;
            }
        }

        tex.SetPixels(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    private static float RoundedRectSdf(float px, float py, float halfW, float halfH, float r)
    {
        float bx = Mathf.Max(0f, halfW - r);
        float by = Mathf.Max(0f, halfH - r);
        float dx = Mathf.Abs(px) - bx;
        float dy = Mathf.Abs(py) - by;
        float outside = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
        float inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
        return outside + inside - r;
    }

    public static Sprite GetRoundedMaskSprite(int radiusPx)
    {
        int key = Mathf.Clamp(radiusPx, 2, 64);
        if (s_RoundedMasks.TryGetValue(key, out Sprite cached) && cached != null)
        {
            return cached;
        }

        int size = Mathf.Max(32, key * 3 + 8);
        int border = key + 2;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = $"RoundedMask_{key}px",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color[] px = new Color[size * size];
        float half = size * 0.5f;
        float b = Mathf.Max(0f, half - key);

        for (int y = 0; y < size; y++)
        {
            float dy = Mathf.Abs((y + 0.5f) - half) - b;
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) - half) - b;
                float outside = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
                float inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
                float sdf = outside + inside - key;
                px[y * size + x] = sdf <= 0.35f ? Color.white : Color.clear;
            }
        }

        tex.SetPixels(px);
        tex.Apply();

        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(border, border, border, border));

        s_RoundedMasks[key] = sprite;
        return sprite;
    }

    public static Sprite GetArrowSprite(bool isRaise)
    {
        if (isRaise)
        {
            if (s_ArrowRaise == null) s_ArrowRaise = Resources.Load<Sprite>(ArrowRaiseResource);
            return s_ArrowRaise;
        }
        if (s_ArrowLower == null) s_ArrowLower = Resources.Load<Sprite>(ArrowLowerResource);
        return s_ArrowLower;
    }

    public static void EnsureOverlayChildren(
        RectTransform parent,
        ref Image rarityOverlay,
        ref Image raiseArrow,
        ref Image lowerArrow)
    {
        EnsureOverlayChildren(parent, parent, ref rarityOverlay, ref raiseArrow, ref lowerArrow);
    }

    public static void EnsureOverlayChildren(
        RectTransform frameParent,
        RectTransform arrowParent,
        ref Image rarityOverlay,
        ref Image raiseArrow,
        ref Image lowerArrow)
    {
        if (frameParent == null) frameParent = arrowParent;
        if (arrowParent == null) arrowParent = frameParent;

        if (frameParent != null)
        {
            if (rarityOverlay == null)
            {
                Transform existing = frameParent.Find("RarityFrameOverlay");
                if (existing == null && arrowParent != null && arrowParent != frameParent)
                {
                    existing = arrowParent.Find("RarityFrameOverlay");
                }

                GameObject go = existing != null
                    ? existing.gameObject
                    : new GameObject("RarityFrameOverlay", typeof(RectTransform), typeof(Image));

                if (go.transform.parent != frameParent)
                {
                    go.transform.SetParent(frameParent, false);
                }

                rarityOverlay = go.GetComponent<Image>();
                rarityOverlay.enabled = false;
            }
            else if (rarityOverlay.transform.parent != frameParent)
            {
                rarityOverlay.transform.SetParent(frameParent, false);
            }

            RectTransform rt = rarityOverlay.rectTransform;
            rt.anchorMin = new Vector2(-FrameBleedFracX, -FrameBleedFracY);
            rt.anchorMax = new Vector2(1f + FrameBleedFracX, 1f + FrameBleedFracY);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rarityOverlay.preserveAspect = false;
            rarityOverlay.raycastTarget = false;
        }

        if (arrowParent != null)
        {
            if (raiseArrow == null)
            {
                raiseArrow = EnsureArrowChild(arrowParent, "TerraformRaiseArrow", true);
            }
            if (lowerArrow == null)
            {
                lowerArrow = EnsureArrowChild(arrowParent, "TerraformLowerArrow", false);
            }
        }
    }

    private static Image EnsureArrowChild(RectTransform parent, string name, bool isRaise)
    {
        Transform existing = parent.Find(name);
        GameObject go = existing != null
            ? existing.gameObject
            : new GameObject(name, typeof(RectTransform), typeof(Image));
        if (existing == null) go.transform.SetParent(parent, false);

        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = isRaise ? new Vector2(0.045f, 0.42f) : new Vector2(0.755f, 0.42f);
        rt.anchorMax = isRaise ? new Vector2(0.245f, 0.58f) : new Vector2(0.955f, 0.58f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = go.GetComponent<Image>();
        img.sprite = GetArrowSprite(isRaise);
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.enabled = false;
        return img;
    }

    public static void ApplyCardOverlays(
        RectTransform parent,
        CardData card,
        ref Image rarityOverlay,
        ref Image raiseArrow,
        ref Image lowerArrow)
    {
        ApplyCardOverlays(parent, parent, card, ref rarityOverlay, ref raiseArrow, ref lowerArrow);
    }

    public static void ApplyCardOverlays(
        RectTransform frameParent,
        RectTransform arrowParent,
        CardData card,
        ref Image rarityOverlay,
        ref Image raiseArrow,
        ref Image lowerArrow)
    {
        EnsureOverlayChildren(frameParent, arrowParent, ref rarityOverlay, ref raiseArrow, ref lowerArrow);

        if (rarityOverlay != null)
        {
            bool isGuardian = card != null && !string.IsNullOrEmpty(card.cardID) &&
                              card.cardID.StartsWith("guardian.", System.StringComparison.OrdinalIgnoreCase);
            if (isGuardian)
            {
                Sprite prismFrame = GetPrismaticGemFrameSprite();
                rarityOverlay.sprite = prismFrame;
                rarityOverlay.material = GetPrismaticGemShimmerMaterial();
                rarityOverlay.enabled = prismFrame != null;
                rarityOverlay.color = Color.white;
            }
            else
            {
                LumiWorld.Acs.HybridTier hybridTier = card != null
                    ? LumiWorld.Acs.CreatureEnhancementRules.ResolveRarityTier(CreatureCareManager.ResolveCardSpeciesId(card), card.rarity)
                    : LumiWorld.Acs.HybridTier.None;
                Sprite frame = card != null ? GetRarityFrameSprite(card.rarity, hybridTier) : null;
                rarityOverlay.sprite = frame;
                rarityOverlay.material = frame != null ? GetRarityShimmerMaterial(card.rarity, hybridTier) : null;
                rarityOverlay.enabled = frame != null;
                rarityOverlay.color = Color.white;
            }
        }

        bool showArrows = card != null && card.IsTerraformTool();
        if (raiseArrow != null)
        {
            if (raiseArrow.sprite == null) raiseArrow.sprite = GetArrowSprite(true);
            raiseArrow.enabled = showArrows && raiseArrow.sprite != null;
            raiseArrow.color = new Color(1f, 1f, 1f, 0.96f);
            raiseArrow.rectTransform.localScale = Vector3.one;
        }
        if (lowerArrow != null)
        {
            if (lowerArrow.sprite == null) lowerArrow.sprite = GetArrowSprite(false);
            lowerArrow.enabled = showArrows && lowerArrow.sprite != null;
            lowerArrow.color = new Color(1f, 1f, 1f, 0.96f);
            lowerArrow.rectTransform.localScale = Vector3.one;
        }
    }
}
