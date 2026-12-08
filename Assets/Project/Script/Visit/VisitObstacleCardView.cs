using System;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One obstacle card in the visit hand: draws the card (illustrated art or a drawn frame),
/// eases toward the pose chosen by the hand, and reports pointer events to the hand.
/// It holds no sending or game logic.
/// </summary>
public sealed class VisitObstacleCardView : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public static readonly Vector2 CardSize = new Vector2(150f, 211f);

    private static readonly Color FrameFill = new Color32(251, 243, 225, 255);
    private static readonly Color FrameEdge = new Color32(184, 146, 90, 255);
    private static readonly Color PlateFill = new Color32(46, 34, 25, 235);
    private static readonly Color PlateEdge = new Color32(201, 168, 106, 255);
    private static readonly Color NameColor = new Color32(255, 244, 220, 255);
    private static readonly Color FeeColor = new Color32(255, 211, 90, 255);

    public string Kind { get; private set; }
    public string DisplayName { get; private set; }
    public Color Accent { get; private set; }
    public RectTransform Root { get; private set; }

    public Action<VisitObstacleCardView, bool> Hovered;
    public Action<VisitObstacleCardView, PointerEventData> DragStarted;
    public Action<VisitObstacleCardView, PointerEventData> Dragged;
    public Action<VisitObstacleCardView, PointerEventData> DragEnded;

    private CanvasGroup group;
    private Image glow;
    private TextMeshProUGUI feeText;
    private Vector2 targetPosition;
    private float targetAngle;
    private float targetScale = 1f;
    private bool snapNextFrame = true;
    private bool following;

    public static VisitObstacleCardView Create(RectTransform parent, string kind, string displayName, Color accent, int fee)
    {
        var rect = EconomyHUD.CreateRect("VisitObstacleCard_" + kind, parent);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = CardSize;

        var view = rect.gameObject.AddComponent<VisitObstacleCardView>();
        view.Root = rect;
        view.Kind = kind;
        view.DisplayName = displayName;
        view.Accent = accent;
        view.group = rect.gameObject.AddComponent<CanvasGroup>();
        view.BuildVisuals(fee);
        return view;
    }

    // ---------- pose (set by the hand, eased every frame) ----------

    public void SetPose(Vector2 position, float angle, float scale, bool followPointer = false)
    {
        targetPosition = position;
        targetAngle = angle;
        targetScale = scale;
        following = followPointer;
    }

    public void SetHighlighted(bool on)
    {
        if (glow != null) glow.enabled = on;
    }

    public void SetInteractable(bool on)
    {
        group.alpha = on ? 1f : 0.55f;
        group.blocksRaycasts = on;
    }

    /// <summary>While dragging, the card must not block the raycast that finds the hex below it.</summary>
    public void SetRaycastBlocking(bool on) => group.blocksRaycasts = on;

    public void SetFee(int fee)
    {
        if (feeText != null) feeText.text = fee.ToString();
    }

    private void Update()
    {
        if (snapNextFrame)
        {
            snapNextFrame = false;
            ApplyPose(1f);
            return;
        }
        float speed = following ? 28f : 14f;
        ApplyPose(1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
    }

    private void ApplyPose(float t)
    {
        Root.anchoredPosition = Vector2.Lerp(Root.anchoredPosition, targetPosition, t);
        float angle = Mathf.LerpAngle(Root.localEulerAngles.z, targetAngle, t);
        Root.localRotation = Quaternion.Euler(0f, 0f, angle);
        float scale = Mathf.Lerp(Root.localScale.x, targetScale, t);
        Root.localScale = new Vector3(scale, scale, 1f);
    }

    // ---------- pointer events ----------

    public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke(this, true);
    public void OnPointerExit(PointerEventData eventData) => Hovered?.Invoke(this, false);
    public void OnBeginDrag(PointerEventData eventData) => DragStarted?.Invoke(this, eventData);
    public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(this, eventData);
    public void OnEndDrag(PointerEventData eventData) => DragEnded?.Invoke(this, eventData);

    // ---------- visuals ----------

    private void BuildVisuals(int fee)
    {
        glow = LumiWorldUITheme.CreateRoundedSurface(Root, "Glow", new Color(1f, 1f, 1f, 0f), Accent,
            radius: 26, borderThickness: 4f, shadowDepth: 0f);
        LumiWorldUITheme.Stretch(glow.rectTransform, -7f);
        glow.enabled = false;

        Sprite art = VisitObstacleCardArt.Find(Kind);
        if (art != null) BuildIllustratedFace(art);
        else BuildDrawnFace();

        BuildNamePlate(fee);
    }

    private void BuildIllustratedFace(Sprite art)
    {
        var face = EconomyHUD.CreateRect("Art", Root).gameObject.AddComponent<Image>();
        LumiWorldUITheme.Stretch(face.rectTransform);
        face.sprite = art;
        face.preserveAspect = true;
        face.raycastTarget = true;
        var shadow = face.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.12f, 0.08f, 0.05f, 0.45f);
        shadow.effectDistance = new Vector2(0f, -6f);
    }

    /// <summary>Card for a kind without illustration: same ivory frame as the art, tinted inner panel.</summary>
    private void BuildDrawnFace()
    {
        Image frame = LumiWorldUITheme.CreateRoundedSurface(Root, "Frame", FrameFill, FrameEdge,
            radius: 20, borderThickness: 3f, shadowDepth: 5f, shadowAlpha: 0.3f, raycastTarget: true);
        LumiWorldUITheme.Stretch(frame.rectTransform);

        Color inner = Color.Lerp(Accent, Color.black, 0.18f);
        Image panel = LumiWorldUITheme.CreateRoundedSurface(frame.rectTransform, "Panel", inner,
            new Color32(231, 211, 166, 255), radius: 14, borderThickness: 2f, shadowDepth: 0f);
        LumiWorldUITheme.Stretch(panel.rectTransform, 11f);

        string shortLabel = TryParseKind(Kind, out DisasterKind kind) ? DisasterCatalog.ShortLabel(kind) : "!";
        TextMeshProUGUI label = LumiWorldUITheme.CreateLabel(panel.rectTransform, "Label", shortLabel, 24f,
            Color.white, headingFont: true, align: TextAlignmentOptions.Center, wrap: true);
        LumiWorldUITheme.Stretch(label.rectTransform, 8f);
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = 26f;
    }

    private void BuildNamePlate(int fee)
    {
        const float width = 160f, height = 34f;
        Image plate = LumiWorldUITheme.CreateRoundedSurface(Root, "NamePlate", PlateFill, PlateEdge,
            radius: 14, borderThickness: 1.5f, shadowDepth: 3f, shadowAlpha: 0.3f);
        RectTransform rt = plate.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, height);
        rt.anchoredPosition = new Vector2(0f, 4f);

        TextMeshProUGUI name = LumiWorldUITheme.CreateLabel(rt, "Name", DisplayName, 15f, NameColor, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(name.rectTransform, 12f, 0f, width - 70f, height);

        var coin = EconomyHUD.CreateRect("Coin", rt).gameObject.AddComponent<Image>();
        LumiWorldUITheme.PlaceTopLeft(coin.rectTransform, width - 54f, 9f, 16f, 16f);
        coin.sprite = EconomyHUD.CoinSprite;
        coin.preserveAspect = true;
        coin.raycastTarget = false;

        feeText = LumiWorldUITheme.CreateLabel(rt, "Fee", fee.ToString(), 15f, FeeColor, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(feeText.rectTransform, width - 35f, 0f, 30f, height);
    }

    public static bool TryParseKind(string value, out DisasterKind kind)
    {
        return Enum.TryParse(value, true, out kind) && Enum.IsDefined(typeof(DisasterKind), kind);
    }
}
