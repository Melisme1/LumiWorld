using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the splash picture as a honeycomb. While it is whole it looks like a normal image; on reveal every cell shrinks,
/// starting from the centre, and uncovers the menu behind it.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SplashHoneycomb : MaskableGraphic
{
    public const float RevealSeconds = 0.72f;
    private const float CellRadius = 96f;
    private const float Sqrt3 = 1.7320508f;

    private Texture picture;
    private float reveal = -1f;

    public override Texture mainTexture => picture != null ? picture : s_WhiteTexture;

    public void SetPicture(Texture texture)
    {
        picture = texture;
        SetMaterialDirty();
    }

    public void SetReveal(float seconds)
    {
        if (Mathf.Approximately(reveal, seconds)) return;
        reveal = seconds;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        if (rect.width <= 0f || rect.height <= 0f) return;
        float halfW = rect.width * 0.5f, halfH = rect.height * 0.5f, far = Mathf.Sqrt(halfW * halfW + halfH * halfH);
        int rows = Mathf.CeilToInt(halfH / (1.5f * CellRadius)) + 1;
        int columns = Mathf.CeilToInt(halfW / (Sqrt3 * CellRadius)) + 1;
        for (int r = -rows; r <= rows; r++)
            for (int q = -columns; q <= columns; q++)
            {
                var cell = new Vector2(Sqrt3 * CellRadius * (q + (r & 1) * 0.5f), 1.5f * CellRadius * r);
                float k = Mathf.Clamp01((reveal - 0.36f * cell.magnitude / far) / 0.34f);
                float size = CellRadius * 1.01f * (1f - k * k * (3f - 2f * k));
                if (size <= 0.5f) continue;
                int first = vh.currentVertCount;
                for (int i = 0; i < 6; i++)
                {
                    float a = (30f + 60f * i) * Mathf.Deg2Rad;
                    Vector2 p = cell + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size;
                    vh.AddVert(rect.center + p, color, new Vector2(0.5f + p.x / rect.width, 0.5f + p.y / rect.height));
                }
                for (int i = 1; i < 5; i++) vh.AddTriangle(first, first + i, first + i + 1);
            }
    }
}
