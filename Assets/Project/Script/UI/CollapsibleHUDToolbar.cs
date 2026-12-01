using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LumiWorld.Acs;

/// <summary>
/// Top-left collapsible gameplay toolbar & top-right utility bar (P-03 / §5 HUD spec):
/// - Top-left: Toggle button + expandable bar with [Inventory, Crafting, Card Shop, Orders, Market, Auto Feeding, Creation Lab].
/// - Hovering any button displays a crisp short-name tooltip pill below it.
/// - Top-right: [World Map (G-10)] + [CoinHUD pill] + [Settings (G-09)] aligned on a single clean row.
/// - Achievements are accessed by clicking the bottom-left Harmony progress badge (ScoreUI).
/// </summary>
public class CollapsibleHUDToolbar : MonoBehaviour
{
    private static CollapsibleHUDToolbar instance;
    public static CollapsibleHUDToolbar Instance => instance;

    [Header("Configuration")]
    [SerializeField] private Vector2 toolbarPosition = new Vector2(20f, -14f);
    [SerializeField] private float buttonSize = 50f;
    [SerializeField] private float innerButtonSize = 46f;
    [SerializeField] private float innerIconSize = 28f;
    [SerializeField] private float itemSpacing = 10f;
    [SerializeField] private float panelPadding = 16f;
    [SerializeField] private float toolbarHeight = 56f;

    private RectTransform toolbarContainer;
    private RectTransform toggleBtnRect;
    private RectTransform toolbarPanelRect;
    private Image toolbarPanelImage;

    private RectTransform topRightContainer;
    private RectTransform hoverTooltipRect;
    private TextMeshProUGUI hoverTooltipText;

    private readonly List<RectTransform> buttonRects = new List<RectTransform>();
    private GameObject craftingBadgeObj;
    private TextMeshProUGUI craftingBadgeText;
    private int pendingCraftingReadyCount;
    private bool isExpanded = true;
    private Coroutine slideRoutine;
    private float targetPanelWidth;

    private static readonly Color ButtonNormalColor = LumiWorldUITheme.Slot;
    private static readonly Color ButtonHoverColor = LumiWorldUITheme.Hover;
    private static readonly Color ButtonPressedColor = LumiWorldUITheme.Inset;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void Start()
    {
        BuildToolbar();
        BuildTopRightBar();
        BuildHoverTooltip();
        StartCoroutine(HideOldStandaloneButtonsDelayed());
    }

    private IEnumerator HideOldStandaloneButtonsDelayed()
    {
        yield return null;
        yield return null;

        HideOldButton("OrdersButton");
        HideOldButton("ShopButton");
        HideOldButton("MarketButton");
        HideOldButton("AchievementHUDButton");
        HideOldButton("AchievementCaption");
    }

    private void HideOldButton(string objName)
    {
        GameObject obj = GameObject.Find(objName);
        if (obj != null)
        {
            var cg = obj.GetComponent<CanvasGroup>();
            if (cg == null) cg = obj.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            cg.interactable = false;
        }
    }

    private void BuildToolbar()
    {
        GameObject containerObj = new GameObject("ToolbarContainer", typeof(RectTransform));
        containerObj.transform.SetParent(transform, false);
        toolbarContainer = containerObj.GetComponent<RectTransform>();
        toolbarContainer.anchorMin = new Vector2(0f, 1f);
        toolbarContainer.anchorMax = new Vector2(0f, 1f);
        toolbarContainer.pivot = new Vector2(0f, 1f);
        toolbarContainer.anchoredPosition = toolbarPosition;
        toolbarContainer.sizeDelta = new Vector2(560f, toolbarHeight);

        BuildToggleButton();
        BuildHorizontalPanel();
        BuildGameplayButtons();
        SetExpandedInstant(true);
    }

    private void BuildToggleButton()
    {
        GameObject toggleObj = new GameObject("ToggleMenuButton", typeof(RectTransform), typeof(Image), typeof(Button));
        toggleObj.transform.SetParent(toolbarContainer, false);
        toggleBtnRect = toggleObj.GetComponent<RectTransform>();
        toggleBtnRect.anchorMin = new Vector2(0f, 0.5f);
        toggleBtnRect.anchorMax = new Vector2(0f, 0.5f);
        toggleBtnRect.pivot = new Vector2(0.5f, 0.5f);
        toggleBtnRect.anchoredPosition = new Vector2(buttonSize * 0.5f, 0f);
        toggleBtnRect.sizeDelta = new Vector2(buttonSize, buttonSize);

        Image btnImg = toggleObj.GetComponent<Image>();
        btnImg.sprite = EconomyHUD.CircleSprite;
        btnImg.type = Image.Type.Simple;
        btnImg.preserveAspect = true;
        btnImg.color = ButtonNormalColor;
        btnImg.raycastTarget = true;
        LumiWorldUITheme.AddSoftElevation(toggleObj, 3f, 0.16f);

        GameObject iconObj = new GameObject("MenuIcon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(toggleObj.transform, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(26f, 26f);

        Image iconImg = iconObj.GetComponent<Image>();
        iconImg.sprite = LumiWorldUITheme.Glyph("Menu") ?? Resources.Load<Sprite>("UI_Buttons/icon_menu");
        iconImg.color = LumiWorldUITheme.Glyph("Menu") != null ? LumiWorldUITheme.Text : Color.white;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        Button btn = toggleObj.GetComponent<Button>();
        btn.targetGraphic = btnImg;
        var colors = btn.colors;
        colors.normalColor = ButtonNormalColor;
        colors.highlightedColor = ButtonHoverColor;
        colors.pressedColor = ButtonPressedColor;
        btn.colors = colors;
        btn.onClick.AddListener(ToggleExpanded);

        AttachTooltipTrigger(toggleBtnRect, "Menu");
    }

    private void BuildHorizontalPanel()
    {
        GameObject panelObj = new GameObject("ToolbarPanel", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        panelObj.transform.SetParent(toolbarContainer, false);
        toolbarPanelRect = panelObj.GetComponent<RectTransform>();
        toolbarPanelRect.anchorMin = new Vector2(0f, 0.5f);
        toolbarPanelRect.anchorMax = new Vector2(0f, 0.5f);
        toolbarPanelRect.pivot = new Vector2(0f, 0.5f);
        toolbarPanelRect.anchoredPosition = new Vector2(buttonSize + 8f, 0f);

        toolbarPanelImage = panelObj.GetComponent<Image>();
        toolbarPanelImage.sprite = LumiWorldUITheme.SurfaceSprite ?? EconomyHUD.RoundedSprite;
        toolbarPanelImage.type = Image.Type.Sliced;
        toolbarPanelImage.color = LumiWorldUITheme.Window;
        LumiWorldUITheme.AddSoftElevation(panelObj, 3.5f, 0.16f);

        const int buttonCount = 8;
        targetPanelWidth = buttonCount * innerButtonSize + (buttonCount - 1) * itemSpacing + 2 * panelPadding;
        toolbarPanelRect.sizeDelta = new Vector2(targetPanelWidth, toolbarHeight);
    }

    private void BuildGameplayButtons()
    {
        // §5 HUD order: Inventory, Crafting, Card Shop, Orders, Market, Auto Feeding, Creation Lab
        CreateToolbarButton("Btn_Warehouse", "G-01", "Inventory", 0, () =>
        {
            var ctrl = FindAnyObjectByType<ResourceInventoryUIController>();
            if (ctrl != null) ctrl.OpenWarehouse();
        });

        CreateToolbarButton("Btn_Crafting", "G-02", "Crafting", 1, () =>
        {
            FindAnyObjectByType<LumiWorld.Economy.Crafting.CraftingUI>()?.Toggle();
        });

        CreateToolbarButton("Btn_Shop", "G-03", "Card Shop", 2, () =>
        {
            FindAnyObjectByType<CardShopUI>()?.Toggle();
        });

        CreateToolbarButton("Btn_Orders", "G-04", "Orders", 3, () =>
        {
            FindAnyObjectByType<OrderBoardUI>()?.Toggle();
        });

        CreateToolbarButton("Btn_Market", "G-05", "Market", 4, () =>
        {
            FindAnyObjectByType<MarketUI>()?.Toggle();
        });

        CreateToolbarButton("Btn_AutoFeed", "G-06", "Auto Feeding", 5, () =>
        {
            AutoFeedUI.Instance?.Toggle();
        });

        CreateToolbarButton("Btn_CreationLab", "G-07", "Creation Lab", 6, () =>
        {
            if (CreationLabUI.Instance != null)
            {
                CreationLabUI.Instance.Toggle();
            }
            else
            {
                var canvas = FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    var uiGo = new GameObject("CreationLabUI", typeof(CreationLabUI));
                    uiGo.transform.SetParent(canvas.transform, false);
                    CreationLabUI.Instance?.Open();
                }
            }
        });

        CreateToolbarButton("Btn_CreatureCollection", "G-12", "Creature Collection", 7, () =>
        {
            FindAnyObjectByType<CreatureCollectionUI>()?.Toggle();
        });
    }

    private void CreateToolbarButton(string objName, string glyphId, string tooltipLabel, int index, Action onClick)
    {
        GameObject btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(toolbarPanelRect, false);
        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0f, 0.5f);
        btnRect.anchorMax = new Vector2(0f, 0.5f);
        btnRect.pivot = new Vector2(0.5f, 0.5f);

        float posX = panelPadding + index * (innerButtonSize + itemSpacing) + innerButtonSize * 0.5f;
        btnRect.anchoredPosition = new Vector2(posX, 0f);
        btnRect.sizeDelta = new Vector2(innerButtonSize, innerButtonSize);
        buttonRects.Add(btnRect);

        Image btnImg = btnObj.GetComponent<Image>();
        btnImg.sprite = EconomyHUD.CircleSprite;
        btnImg.type = Image.Type.Simple;
        btnImg.preserveAspect = true;
        btnImg.color = ButtonNormalColor;
        btnImg.raycastTarget = true;
        LumiWorldUITheme.AddSoftElevation(btnObj, 2.5f, 0.13f);

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(btnObj.transform, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(innerIconSize, innerIconSize);

        Image iconImg = iconObj.GetComponent<Image>();
        iconImg.sprite = LumiWorldUITheme.Glyph(glyphId);
        iconImg.color = LumiWorldUITheme.Text;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        Button btn = btnObj.GetComponent<Button>();
        btn.targetGraphic = btnImg;
        var colors = btn.colors;
        colors.normalColor = ButtonNormalColor;
        colors.highlightedColor = ButtonHoverColor;
        colors.pressedColor = ButtonPressedColor;
        btn.colors = colors;

        btn.onClick.AddListener(() =>
        {
            GameAudioManager.Instance?.PlayClick();
            onClick?.Invoke();
        });

        AttachTooltipTrigger(btnRect, tooltipLabel);

        if (objName == "Btn_Crafting")
        {
            RectTransform badgeRect = EconomyHUD.CreateRect("Badge", btnRect);
            badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(1f, 1f);
            badgeRect.pivot = new Vector2(0.5f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(-3f, -3f);
            badgeRect.sizeDelta = new Vector2(20f, 20f);
            Image badgeImg = badgeRect.gameObject.AddComponent<Image>();
            badgeImg.sprite = EconomyHUD.CircleSprite;
            badgeImg.color = LumiWorldUITheme.Success;
            badgeImg.raycastTarget = false;
            craftingBadgeObj = badgeRect.gameObject;
            craftingBadgeText = EconomyHUD.CreateText("Count", badgeRect, 12f, Color.white, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(craftingBadgeText.rectTransform);
            SetCraftingReadyCount(pendingCraftingReadyCount);
        }
    }

    private void BuildTopRightBar()
    {
        // §5 HUD: Top-right row = World Map (globe G-10) + CoinHUD pill + Settings (gear G-09)
        // CoinHUD is anchored at (-20, -14) with width 134, or we shift CoinHUD between WorldMap and Settings.
        GameObject trObj = new GameObject("TopRightUtilityBar", typeof(RectTransform));
        trObj.transform.SetParent(transform, false);
        topRightContainer = trObj.GetComponent<RectTransform>();
        topRightContainer.anchorMin = new Vector2(1f, 1f);
        topRightContainer.anchorMax = new Vector2(1f, 1f);
        topRightContainer.pivot = new Vector2(1f, 1f);
        topRightContainer.anchoredPosition = new Vector2(-70f, -14f);
        topRightContainer.sizeDelta = new Vector2(320f, 50f);

        // 1. Settings Gear (rightmost, x = 0 from right edge)
        BuildTopRightIconButton("Btn_Settings", "G-09", "Settings", new Vector2(0f, 0f), () =>
        {
            FindAnyObjectByType<GameSettingsUI>()?.ToggleWindow();
        });

        // 2. Enlarged Colorful RPG Circular World Map Medallion (left of CoinHUD) -> opens Bi-Fold Map Overlay
        WorldMapOverlayUI.EnsureInstance();
        BuildWorldMapMedallionButton(new Vector2(-212f, 2f), 64f, "World Map", () =>
        {
            WorldMapOverlayUI.OpenOrToggle();
        });
    }

    private void BuildWorldMapMedallionButton(Vector2 topRightOffset, float size, string tooltipLabel, Action onClick)
    {
        Sprite mapSprite = WorldMapOverlayUI.LoadSprite(WorldMapRegionCatalog.MapHudIconResourcePath);
        if (mapSprite == null)
        {
            // Defensive fallback to monochrome icon button if sprite is missing
            BuildTopRightIconButton("Btn_WorldMap", "G-10", tooltipLabel, new Vector2(-204f, 0f), onClick);
            return;
        }

        GameObject btnObj = new GameObject("Btn_WorldMap", typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(topRightContainer, false);
        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = btnRect.anchorMax = new Vector2(1f, 1f);
        btnRect.pivot = new Vector2(0.5f, 0.5f);
        btnRect.anchoredPosition = topRightOffset + new Vector2(-size * 0.5f, -26f);
        btnRect.sizeDelta = new Vector2(size, size);

        Image btnImg = btnObj.GetComponent<Image>();
        btnImg.sprite = mapSprite;
        btnImg.type = Image.Type.Simple;
        btnImg.preserveAspect = true;
        btnImg.color = Color.white;
        btnImg.raycastTarget = true;
        LumiWorldUITheme.AddSoftElevation(btnObj, 4f, 0.24f);

        Button btn = btnObj.GetComponent<Button>();
        btn.targetGraphic = btnImg;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.04f, 1.03f, 1.01f, 1f);
        cb.pressedColor = new Color(0.90f, 0.88f, 0.84f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btn.onClick.AddListener(() =>
        {
            GameAudioManager.Instance?.PlayClick();
            onClick?.Invoke();
        });

        // Smooth RPG medallion hover pop
        EventTrigger trigger = btnObj.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => btnRect.localScale = new Vector3(1.07f, 1.07f, 1f));
        trigger.triggers.Add(enter);

        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => btnRect.localScale = Vector3.one);
        trigger.triggers.Add(exit);

        AttachTooltipTrigger(btnRect, tooltipLabel);
    }

    private void BuildTopRightIconButton(string objName, string glyphId, string tooltipLabel, Vector2 topRightOffset, Action onClick)
    {
        GameObject btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(topRightContainer, false);
        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = btnRect.anchorMax = new Vector2(1f, 1f);
        btnRect.pivot = new Vector2(0.5f, 0.5f);
        btnRect.anchoredPosition = topRightOffset + new Vector2(-24f, -24f);
        btnRect.sizeDelta = new Vector2(48f, 48f);

        Image btnImg = btnObj.GetComponent<Image>();
        btnImg.sprite = EconomyHUD.CircleSprite;
        btnImg.type = Image.Type.Simple;
        btnImg.preserveAspect = true;
        btnImg.color = LumiWorldUITheme.Surface;
        btnImg.raycastTarget = true;
        LumiWorldUITheme.AddSoftElevation(btnObj, 3f, 0.16f);

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(btnObj.transform, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(26f, 26f);

        Image iconImg = iconObj.GetComponent<Image>();
        iconImg.sprite = LumiWorldUITheme.Glyph(glyphId);
        iconImg.color = LumiWorldUITheme.Text;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        Button btn = btnObj.GetComponent<Button>();
        btn.targetGraphic = btnImg;
        var colors = btn.colors;
        colors.normalColor = LumiWorldUITheme.Surface;
        colors.highlightedColor = ButtonHoverColor;
        colors.pressedColor = ButtonPressedColor;
        btn.colors = colors;
        btn.onClick.AddListener(() =>
        {
            GameAudioManager.Instance?.PlayClick();
            onClick?.Invoke();
        });

        AttachTooltipTrigger(btnRect, tooltipLabel);
    }

    private void BuildHoverTooltip()
    {
        GameObject tipObj = new GameObject("HoverTooltip", typeof(RectTransform), typeof(Image));
        tipObj.transform.SetParent(transform, false);
        hoverTooltipRect = tipObj.GetComponent<RectTransform>();
        hoverTooltipRect.pivot = new Vector2(0.5f, 1f);
        hoverTooltipRect.sizeDelta = new Vector2(76f, 28f);

        Image bg = tipObj.GetComponent<Image>();
        bg.sprite = LumiWorldUITheme.GetCapsuleSprite(28);
        bg.type = Image.Type.Sliced;
        bg.color = LumiWorldUITheme.Slot;
        bg.raycastTarget = false;
        LumiWorldUITheme.AddSoftElevation(tipObj, 2.5f, 0.16f);

        hoverTooltipText = EconomyHUD.CreateText("Label", hoverTooltipRect, 12f, LumiWorldUITheme.Text, TextAlignmentOptions.Midline);
        if (LumiWorldUITheme.Heading != null) hoverTooltipText.font = LumiWorldUITheme.Heading;
        hoverTooltipText.enableWordWrapping = false;
        hoverTooltipText.margin = new Vector4(10f, 0f, 10f, 0f);
        EconomyHUD.Stretch(hoverTooltipText.rectTransform);
        hoverTooltipText.raycastTarget = false;

        tipObj.SetActive(false);
    }

    private void AttachTooltipTrigger(RectTransform target, string label)
    {
        var trigger = target.gameObject.AddComponent<EventTrigger>();

        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => ShowTooltip(target, label));
        trigger.triggers.Add(enter);

        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => HideTooltip());
        trigger.triggers.Add(exit);
    }

    private void ShowTooltip(RectTransform target, string label)
    {
        if (hoverTooltipRect == null || hoverTooltipText == null || target == null) return;
        hoverTooltipText.text = label;
        float w = Mathf.Max(64f, label.Length * 8.5f + 24f);
        hoverTooltipRect.sizeDelta = new Vector2(w, 28f);

        // Position directly below target's bottom center in world coordinates
        hoverTooltipRect.position = target.position;
        hoverTooltipRect.anchoredPosition += new Vector2(0f, -32f);

        // Clamp tooltip within canvas so it never touches or exceeds screen boundaries
        if (transform.root is RectTransform canvasRt)
        {
            Vector3[] corners = new Vector3[4];
            hoverTooltipRect.GetWorldCorners(corners);
            Vector3[] canvasCorners = new Vector3[4];
            canvasRt.GetWorldCorners(canvasCorners);

            float minX = canvasCorners[0].x + 10f;
            float maxX = canvasCorners[2].x - 10f;

            if (corners[0].x < minX)
            {
                hoverTooltipRect.position += new Vector3(minX - corners[0].x, 0f, 0f);
            }
            else if (corners[2].x > maxX)
            {
                hoverTooltipRect.position += new Vector3(maxX - corners[2].x, 0f, 0f);
            }
        }

        hoverTooltipRect.SetAsLastSibling();
        hoverTooltipRect.gameObject.SetActive(true);
    }

    private void HideTooltip()
    {
        if (hoverTooltipRect != null)
            hoverTooltipRect.gameObject.SetActive(false);
    }

    public void SetCraftingReadyCount(int count)
    {
        pendingCraftingReadyCount = count;
        if (craftingBadgeObj != null)
            craftingBadgeObj.SetActive(count > 0);
        if (craftingBadgeText != null)
            craftingBadgeText.text = count > 9 ? "9+" : count.ToString();
    }

    public void ToggleExpanded()
    {
        SetExpanded(!isExpanded);
        GameAudioManager.Instance?.PlayClick();
    }

    public void SetExpanded(bool expand)
    {
        isExpanded = expand;
        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(AnimateSlide(expand));
    }

    private void SetExpandedInstant(bool expand)
    {
        isExpanded = expand;
        float w = expand ? targetPanelWidth : 0f;
        if (toolbarPanelRect != null)
        {
            toolbarPanelRect.sizeDelta = new Vector2(w, toolbarHeight);
            toolbarPanelRect.gameObject.SetActive(expand);
        }
    }

    private IEnumerator AnimateSlide(bool expand)
    {
        const float duration = 0.2f;
        float time = 0f;
        float startWidth = toolbarPanelRect.sizeDelta.x;
        float endWidth = expand ? targetPanelWidth : 0f;

        if (expand) toolbarPanelRect.gameObject.SetActive(true);

        while (time < duration)
        {
            time += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(time / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            float curWidth = Mathf.Lerp(startWidth, endWidth, smoothT);
            toolbarPanelRect.sizeDelta = new Vector2(curWidth, toolbarHeight);
            yield return null;
        }

        toolbarPanelRect.sizeDelta = new Vector2(endWidth, toolbarHeight);
        if (!expand) toolbarPanelRect.gameObject.SetActive(false);
        slideRoutine = null;
    }
}
