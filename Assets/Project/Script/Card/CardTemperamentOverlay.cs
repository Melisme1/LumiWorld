using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

/// <summary>Non-interactive deck decorations outside the existing artwork stencil.</summary>
internal sealed class CardTemperamentOverlay
{
    private const int Diameter = 26;
    private const int PillHeight = 28;
    private const int TipHeight = 8;
    private readonly Image badge;
    private Image bubble;
    private TMP_Text label;
    private Style style;

    private sealed class Style
    {
        public readonly string hint;
        public readonly Color32 fill, border, text;
        public readonly int width;
        public Sprite badgeSprite, bubbleSprite;

        public Style(string hint, int width, Color32 fill, Color32 border, Color32 text)
        {
            this.hint = hint;
            this.width = width;
            this.fill = fill;
            this.border = border;
            this.text = text;
        }
    }

    private static readonly Style Passive = new Style("Safe with Passive only", 178,
        new Color32(235, 244, 232, 255), new Color32(79, 138, 91, 255), new Color32(42, 86, 41, 255));
    private static readonly Style Aggressive = new Style("Safe with Aggressive only", 202,
        new Color32(251, 236, 233, 255), new Color32(201, 74, 56, 255), new Color32(139, 39, 26, 255));
    private static readonly Style Neutral = new Style("Safe with any creature", 182,
        new Color32(245, 242, 236, 255), new Color32(155, 145, 132, 255), new Color32(74, 66, 57, 255));

    public CardTemperamentOverlay(RectTransform card)
    {
        badge = CreateImage("TemperamentBadge", card);
        var rect = badge.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.sizeDelta = new Vector2(Diameter, Diameter);
        rect.anchoredPosition = new Vector2(11f, 11f);
    }

    public void Display(EcologicalTemperament temperament, bool hovering)
    {
        style = temperament == EcologicalTemperament.Passive ? Passive :
            temperament == EcologicalTemperament.Aggressive ? Aggressive : Neutral;
        if (style.badgeSprite == null)
            style.badgeSprite = Rasterize(temperament.ToString(), Diameter, Diameter,
                (x, y) => BadgePixel(temperament, style, x, y));
        badge.sprite = style.badgeSprite;
        badge.gameObject.SetActive(true);
        ShowHint(hovering);
    }

    public void Hide()
    {
        badge.gameObject.SetActive(false);
        ShowHint(false);
    }

    public void BringToFront()
    {
        badge.transform.SetAsLastSibling();
        if (bubble != null) bubble.transform.SetAsLastSibling();
    }

    public void ShowHint(bool visible)
    {
        if (!visible || !badge.gameObject.activeSelf)
        {
            if (bubble != null) bubble.gameObject.SetActive(false);
            return;
        }

        if (bubble == null)
        {
            bubble = CreateImage("TemperamentBubble", badge.transform.parent);
            var rect = bubble.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 5f);
            label = EconomyHUD.CreateText("Hint", rect, 14f, style.text, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(9f, TipHeight);
            label.rectTransform.offsetMax = new Vector2(-9f, 0f);
            label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = 14f;
            label.raycastTarget = false;
        }

        if (style.bubbleSprite == null)
            style.bubbleSprite = Rasterize(style.hint, style.width, PillHeight + TipHeight,
                (x, y) => BubblePixel(style, x, y));
        bubble.sprite = style.bubbleSprite;
        bubble.rectTransform.sizeDelta = new Vector2(style.width, PillHeight + TipHeight);
        label.color = style.text;
        label.text = style.hint;
        bubble.gameObject.SetActive(true);
        bubble.transform.SetAsLastSibling();
    }

    private static Image CreateImage(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        LumiWorldUITheme.AddSoftElevation(go, 1.5f, 0.16f);
        return image;
    }

    // One immutable sprite per shape and temperament, shared by all cards and rebindings.
    // Sample at 2x with four subpixels per texel. Coordinates are in canvas units.
    private static Sprite Rasterize(string name, int width, int height, System.Func<float, float, Color> sample)
    {
        int w = width * 2, h = height * 2;
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (x - width) * 0.5f + 0.125f;
            float v = y * 0.5f + 0.125f;
            Color sum = sample(u, v) + sample(u + 0.25f, v) +
                        sample(u, v + 0.25f) + sample(u + 0.25f, v + 0.25f);
            if (sum.a == 0f) continue;
            pixels[y * w + x] = new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a * 0.25f);
        }

        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 200f, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        return sprite;
    }

    private static Color BubblePixel(Style style, float x, float y)
    {
        // Union the pill and centered pointer before drawing the thin continuous rim.
        const float radius = PillHeight / 2f;
        float dx = Mathf.Max(0f, Mathf.Abs(x) - style.width / 2f + radius);
        float dy = y - TipHeight - radius;
        float distance = Mathf.Sqrt(dx * dx + dy * dy) - radius;
        if (y < TipHeight + 2f) distance = Mathf.Min(distance, (Mathf.Abs(x) - y) * 0.7071f);
        if (distance > 0f) return Color.clear;
        return distance > -1f ? style.border : style.fill;
    }

    private static Color BadgePixel(EcologicalTemperament temperament, Style style, float x, float y)
    {
        y -= Diameter / 2f;
        float r2 = x * x + y * y;
        if (r2 > 169f) return Color.clear;
        if (r2 > 121f) return new Color32(252, 251, 248, 255);

        if (temperament == EcologicalTemperament.Neutral)
        {
            float left = Mathf.Abs(Mathf.Sqrt((x + 3f) * (x + 3f) + y * y) - 4.4f);
            float right = Mathf.Abs(Mathf.Sqrt((x - 3f) * (x - 3f) + y * y) - 4.4f);
            bool ring = y > 0 ? left < 0.85f || (right < 0.85f && left > 1.6f)
                              : right < 0.85f || (left < 0.85f && right > 1.6f);
            return ring ? Color.white : new Color32(142, 132, 119, 255);
        }

        if (temperament == EcologicalTemperament.Passive)
        {
            // Rotate the tapered blade, cut a narrow vein and continue it into a stem.
            float along = (x + y) * 0.7071f;
            float across = (y - x) * 0.7071f;
            float t = (along - 1.4f) / 7.6f;
            float halfWidth = 4.25f * (1f - t * t) * (1f - 0.38f * t);
            bool leaf = Mathf.Abs(across) < halfWidth && (along > 4f || Mathf.Abs(across) > (5f - along) * 0.09f);
            bool stem = along > -9f && along < -4f && Mathf.Abs(across + 0.7f) < 0.65f;
            if (leaf || stem) return Color.white;
        }
        else
        {
            for (int i = -1; i <= 1; i++)
            {
                float t = (y + i * 0.65f) / (i == 0 ? 7.4f : 5.6f);
                if (Mathf.Abs(t) >= 1f) continue;
                float center = i * 4.45f + 0.64f * y + 0.8f * t * t;
                if (Mathf.Abs(x - center) < 1.25f * (1f - t * t)) return Color.white;
            }
        }
        return style.border;
    }
}
