using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
    [SerializeField] private float innerButtonSize = 44f;
    [SerializeField] private float innerIconSize = 26f;
    [SerializeField] private float itemSpacing = 8f;
    [SerializeField] private float panelPadding = 12f;
    [SerializeField] private float toolbarHeight = 54f;

    private RectTransform toolbarContainer;
    private RectTransform toggleBtnRect;
    private RectTransform toolbarPanelRect;
    private Image toolbarPanelImage;

    private RectTransform topRightContainer;

    /// <summary>
    /// Space taken on the top row by the expanded left toolbar and by the right utility bar, measured from each
    /// screen edge in HUD units (1280x720 fit). The island pill centres itself in the gap between them.
    /// Uses the expanded width on purpose, so the pill does not jump when the toolbar is collapsed.
    /// </summary>
    public bool TryGetTopRowInsets(out float left, out float right)
    {
        left = right = 0f;
        if (toolbarPanelRect == null || topRightContainer == null) return false;

        left = toolbarPosition.x + buttonSize + 8f + targetPanelWidth;
        foreach (RectTransform child in topRightContainer)
        {
            if (!child.name.StartsWith("Btn_", StringComparison.Ordinal)) continue;
            float childLeft = child.anchoredPosition.x - child.sizeDelta.x * child.pivot.x;
            right = Mathf.Max(right, -topRightContainer.anchoredPosition.x - childLeft);
        }
        return right > 0f;
    }
    private RectTransform hoverTooltipRect;
    private TextMeshProUGUI hoverTooltipText;

    private GameObject eventsBadgeObj;
    private TextMeshProUGUI eventsBadgeText;
    private GameObject eventsPopoverOverlay;
    private RectTransform eventsPopoverPanel;
    private RectTransform eventsListContent;
    private TextMeshProUGUI eventsEmptyText;
    private TextMeshProUGUI eventsHeaderCountText;
    private float nextEventsPollTime;
    private int lastShownEventsCount = -1;

    private readonly List<RectTransform> buttonRects = new List<RectTransform>();
    private sealed class FeatureButtonBinding
    {
        public GameFeatureId featureId;
        public RectTransform btnRect;
        public Image bgImg;
        public Image iconImg;
        public Button button;
        public GameObject lockBadge;
        public string unlockedLabel;
    }
    private readonly Dictionary<GameFeatureId, FeatureButtonBinding> featureButtons = new Dictionary<GameFeatureId, FeatureButtonBinding>();
    private readonly Queue<CeremonyItem> ceremonyQueue = new Queue<CeremonyItem>();
    private Coroutine unlockEffectRoutine;
    private GameObject unlockInputBlockerCanvas;

    private struct CeremonyItem
    {
        public bool IsFeatureUnlock;
        public GameFeatureId Feature;
        public string LockToken;
        public string TagText;
        public string Title;
        public string Subtitle;
        public string GlyphId;
    }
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
        SubscribeFeatureUnlocks();
        RefreshFeatureLocks();
        StartCoroutine(HideOldStandaloneButtonsDelayed());
    }

    private void SubscribeFeatureUnlocks()
    {
        var fur = FeatureUnlockRuntime.Instance;
        if (fur == null) return;
        fur.OnFeatureLocksChanged -= RefreshFeatureLocks;
        fur.OnFeatureLocksChanged += RefreshFeatureLocks;
        fur.OnFeatureUnlocked -= EnqueueFeatureUnlockEffect;
        fur.OnFeatureUnlocked += EnqueueFeatureUnlockEffect;
        fur.OnBuildingUpgraded -= EnqueueBuildingUpgradeEffect;
        fur.OnBuildingUpgraded += EnqueueBuildingUpgradeEffect;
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
        toolbarContainer.sizeDelta = new Vector2(620f, toolbarHeight);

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

        // Leaderboard chỉ có trên đảo của mình (nút thứ 9).
        int buttonCount = VisitSession.Active ? 8 : 9;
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
        }, GameFeatureId.AutoFeeding);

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
        }, GameFeatureId.CreationLab);

        CreateToolbarButton("Btn_CreatureCollection", "G-12", "Creature Collection", 7, () =>
        {
            FindAnyObjectByType<CreatureCollectionUI>()?.Toggle();
        });

        // Leaderboard ở cuối thanh công cụ trái (trước đây nằm ở thanh phải, đè lên nút chọn đảo ở giữa).
        if (!VisitSession.Active)
        {
            CreateToolbarButton("Btn_Leaderboard", "Rank1", "Leaderboard", 8, () =>
            {
                (LeaderboardUI.Instance ?? FindAnyObjectByType<LeaderboardUI>(FindObjectsInactive.Include))?.Toggle();
            });
        }
    }

    private void CreateToolbarButton(string objName, string glyphId, string tooltipLabel, int index, Action onClick, GameFeatureId? gatedFeature = null)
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
            // Chưa có FeatureUnlockRuntime thì tạo ra để kiểm tra, không coi là đã mở.
            if (gatedFeature.HasValue && FeatureUnlockRuntime.Instance != null && !FeatureUnlockRuntime.Instance.IsUnlocked(gatedFeature.Value))
            {
                HexPlacementPreviewHUD.ShowFeedbackToast(FeatureUnlockRuntime.GetLockedMessage(gatedFeature.Value));
                return;
            }
            onClick?.Invoke();
        });

        if (gatedFeature.HasValue)
        {
            GameFeatureId fId = gatedFeature.Value;
            AttachTooltipTrigger(btnRect, () =>
            {
                bool isOpenFeature = FeatureUnlockRuntime.Instance == null || FeatureUnlockRuntime.Instance.IsUnlocked(fId);
                return isOpenFeature ? tooltipLabel : FeatureUnlockRuntime.GetLockTooltip(fId);
            });

            RectTransform lockRect = EconomyHUD.CreateRect("LockBadge", btnRect);
            lockRect.anchorMin = lockRect.anchorMax = new Vector2(1f, 0f);
            lockRect.pivot = new Vector2(0.5f, 0.5f);
            lockRect.anchoredPosition = new Vector2(-4f, 4f);
            lockRect.sizeDelta = new Vector2(18f, 18f);
            Image lockBg = lockRect.gameObject.AddComponent<Image>();
            lockBg.sprite = EconomyHUD.CircleSprite;
            lockBg.color = new Color(0.20f, 0.18f, 0.16f, 0.96f);
            lockBg.raycastTarget = false;

            RectTransform lockGlyphRt = EconomyHUD.CreateRect("Glyph", lockRect);
            lockGlyphRt.anchorMin = lockGlyphRt.anchorMax = lockGlyphRt.pivot = new Vector2(0.5f, 0.5f);
            lockGlyphRt.sizeDelta = new Vector2(10f, 10f);
            Image lockGlyph = lockGlyphRt.gameObject.AddComponent<Image>();
            lockGlyph.sprite = LumiWorldUITheme.Glyph("Lock");
            lockGlyph.preserveAspect = true;
            lockGlyph.color = Color.white;
            lockGlyph.raycastTarget = false;

            featureButtons[fId] = new FeatureButtonBinding
            {
                featureId = fId,
                btnRect = btnRect,
                bgImg = btnImg,
                iconImg = iconImg,
                button = btn,
                lockBadge = lockRect.gameObject,
                unlockedLabel = tooltipLabel
            };
        }
        else
        {
            AttachTooltipTrigger(btnRect, tooltipLabel);
        }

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
        // §5 HUD Left-to-Right: [Events Bell -428..-476] [Gem -284..-418] [CoinHUD -136..-274] [WorldMap -78..-126] [Settings -20..-68]
        GameObject trObj = new GameObject("TopRightUtilityBar", typeof(RectTransform));
        trObj.transform.SetParent(transform, false);
        topRightContainer = trObj.GetComponent<RectTransform>();
        topRightContainer.anchorMin = new Vector2(1f, 1f);
        topRightContainer.anchorMax = new Vector2(1f, 1f);
        topRightContainer.pivot = new Vector2(1f, 1f);
        topRightContainer.anchoredPosition = new Vector2(-20f, -14f);
        topRightContainer.sizeDelta = new Vector2(640f, 50f);
        DayNightClockPill.Create(topRightContainer, visiting: false);

        // 1. Settings Gear (rightmost: -20 .. -68)
        BuildTopRightIconButton("Btn_Settings", "G-09", "Settings", new Vector2(0f, 0f), () =>
        {
            FindAnyObjectByType<GameSettingsUI>()?.ToggleWindow();
        });

        // 2. World Map Globe (immediately left of Settings: -78 .. -126) -> mở Bi-Fold World Map Overlay (nhánh Acs).
        // Tạo sẵn overlay để nó tự mở lại đúng vùng khi quay về từ chuyến thăm (WorldMapOverlayUI.ReopenOnGameplayLoad).
        WorldMapOverlayUI.EnsureInstance();
        BuildTopRightIconButton("Btn_WorldMap", "G-10", "World Map", new Vector2(-58f, 0f), () =>
        {
            WorldMapOverlayUI.OpenOrToggle();
        });

        // 3. Notifications Bell (left of Gems: -428 .. -476)
        BuildEventsNotificationButton(new Vector2(-408f, 0f));
        RefreshEventsBadgeCount(forceRebuildIfOpen: false);

        // 4. Trade offers (left of the bell), own island only: badge = offers waiting for your answer.
        if (!VisitSession.Active)
        {
            BuildTopRightIconButton("Btn_Trades", "G-27", "Trade offers", new Vector2(-466f, 0f), null);
            Transform tradesTf = topRightContainer.Find("Btn_Trades");
            Canvas canvas = GetComponentInParent<Canvas>();
            if (tradesTf != null)
                TradeOffersButton.Attach(tradesTf.gameObject, canvas != null ? canvas.rootCanvas.transform : transform);

            // Leaderboard đã chuyển sang thanh công cụ bên trái (BuildGameplayButtons).
        }
    }

    private void BuildEventsNotificationButton(Vector2 topRightOffset)
    {
        BuildTopRightIconButton("Btn_Events", null, "Events", topRightOffset, ToggleEventsPopover);
        Transform btnTf = topRightContainer != null ? topRightContainer.Find("Btn_Events") : null;
        if (btnTf == null) return;

        Transform iconTf = btnTf.Find("Icon");
        if (iconTf != null && iconTf.TryGetComponent<Image>(out var icImg))
        {
            icImg.sprite = LumiWorldUITheme.GetBellSprite();
            icImg.color = LumiWorldUITheme.Text;
        }

        // Unread active event count badge at top-right corner
        GameObject badgeObj = new GameObject("EventsCountBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(btnTf, false);
        RectTransform bRect = badgeObj.GetComponent<RectTransform>();
        bRect.anchorMin = bRect.anchorMax = new Vector2(1f, 1f);
        bRect.pivot = new Vector2(1f, 1f);
        bRect.anchoredPosition = new Vector2(3f, 3f);
        bRect.sizeDelta = new Vector2(20f, 20f);
        Image bImg = badgeObj.GetComponent<Image>();
        bImg.sprite = EconomyHUD.CircleSprite;
        bImg.color = new Color(0.84f, 0.24f, 0.19f, 1f);
        bImg.raycastTarget = false;

        eventsBadgeObj = badgeObj;
        eventsBadgeText = EconomyHUD.CreateText("Count", bRect, 11.5f, Color.white, TextAlignmentOptions.Center);
        eventsBadgeText.fontStyle = FontStyles.Bold;
        EconomyHUD.Stretch(eventsBadgeText.rectTransform);
        badgeObj.SetActive(false);
    }

    private void Update()
    {
        if (Time.unscaledTime < nextEventsPollTime) return;
        nextEventsPollTime = Time.unscaledTime + 0.45f;
        bool open = eventsPopoverOverlay != null && eventsPopoverOverlay.activeSelf;
        RefreshEventsBadgeCount(forceRebuildIfOpen: open);
    }

    private void OnDestroy()
    {
        DestroyUnlockInputBlocker();
        if (FeatureUnlockRuntime.HasInstance)
        {
            FeatureUnlockRuntime.Instance.ClearPendingCeremonies();
            FeatureUnlockRuntime.Instance.OnFeatureLocksChanged -= RefreshFeatureLocks;
            FeatureUnlockRuntime.Instance.OnFeatureUnlocked -= EnqueueFeatureUnlockEffect;
            FeatureUnlockRuntime.Instance.OnBuildingUpgraded -= EnqueueBuildingUpgradeEffect;
        }
        if (eventsPopoverOverlay != null)
        {
            EconomyHUD.UnregisterWindow(eventsPopoverOverlay);
        }
        if (instance == this) instance = null;
    }

    public void ToggleEventsPopover()
    {
        if (eventsPopoverOverlay == null)
        {
            BuildEventsPopover();
        }

        bool next = !eventsPopoverOverlay.activeSelf;
        if (next)
        {
            eventsPopoverOverlay.SetActive(true);
            eventsPopoverOverlay.transform.SetAsLastSibling();
            EconomyHUD.BringWindowToFront(eventsPopoverOverlay);
            RebuildEventsList();
        }
        else
        {
            CloseEventsPopover();
        }
    }

    public void CloseEventsPopover()
    {
        if (eventsPopoverOverlay != null && eventsPopoverOverlay.activeSelf)
        {
            eventsPopoverOverlay.SetActive(false);
            EconomyHUD.MarkWindowClosed();
        }
    }

    private void BuildEventsPopover()
    {
        Transform stageParent = transform.parent != null ? transform : transform;
        eventsPopoverOverlay = new GameObject("EventsPopoverOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
        eventsPopoverOverlay.transform.SetParent(stageParent, false);
        EconomyHUD.Stretch(eventsPopoverOverlay.GetComponent<RectTransform>());
        var ovImg = eventsPopoverOverlay.GetComponent<Image>();
        ovImg.color = new Color(0.10f, 0.09f, 0.08f, 0.18f);
        eventsPopoverOverlay.AddComponent<ResourceUIInputBlocker>();
        var ovBtn = eventsPopoverOverlay.GetComponent<Button>();
        ovBtn.transition = Selectable.Transition.None;
        ovBtn.onClick.AddListener(CloseEventsPopover);
        EconomyHUD.RegisterWindow(eventsPopoverOverlay, CloseEventsPopover);

        const float cardW = 468f;
        const float cardH = 380f;
        var pBg = LumiWorldUITheme.CreateVectorSurface(
            eventsPopoverOverlay.transform,
            "EventsPopoverPanel",
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            radius: 22f,
            borderThickness: 1.5f,
            shadowDepth: 5f,
            shadowAlpha: 0.24f,
            fullCapsule: false,
            raycastTarget: true);
        eventsPopoverPanel = pBg.rectTransform;
        eventsPopoverPanel.anchorMin = eventsPopoverPanel.anchorMax = eventsPopoverPanel.pivot = new Vector2(1f, 1f);
        eventsPopoverPanel.anchoredPosition = new Vector2(-20f, -72f);
        eventsPopoverPanel.sizeDelta = new Vector2(cardW, cardH);
        pBg.gameObject.AddComponent<ResourceUIInputBlocker>();

        TextMeshProUGUI titleTxt = LumiWorldUITheme.CreateLabel(
            eventsPopoverPanel,
            "Title",
            "Active Events",
            19f,
            LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(titleTxt.rectTransform, 20f, 14f, 220f, 28f);

        eventsHeaderCountText = LumiWorldUITheme.CreateLabel(
            eventsPopoverPanel,
            "CountSub",
            "0 active",
            12.5f,
            LumiWorldUITheme.Muted,
            headingFont: true,
            align: TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopLeft(eventsHeaderCountText.rectTransform, 250f, 17f, 160f, 22f);

        Button cBtn = LumiWorldUITheme.CreateCloseButton(eventsPopoverPanel, 16f, 13f, CloseEventsPopover, 30f);
        LumiWorldUITheme.AddSoftElevation(cBtn.gameObject, 2f, 0.12f);

        GameObject div = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
        div.transform.SetParent(eventsPopoverPanel, false);
        LumiWorldUITheme.PlaceTopLeft(div.GetComponent<RectTransform>(), 20f, 52f, cardW - 40f, 2f);
        div.GetComponent<Image>().color = LumiWorldUITheme.Inset;
        div.GetComponent<Image>().raycastTarget = false;

        var wellBg = LumiWorldUITheme.CreateVectorSurface(
            eventsPopoverPanel,
            "EventsWell",
            LumiWorldUITheme.Well,
            LumiWorldUITheme.Edge,
            radius: 16f,
            borderThickness: 1.2f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: false,
            raycastTarget: true);
        LumiWorldUITheme.PlaceTopLeft(wellBg.rectTransform, 18f, 64f, cardW - 36f, cardH - 82f);

        GameObject scrollObj = new GameObject("Scroll", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
        scrollObj.transform.SetParent(wellBg.transform, false);
        LumiWorldUITheme.Stretch(scrollObj.GetComponent<RectTransform>(), 8f);

        GameObject contentObj = new GameObject("Content", typeof(RectTransform));
        contentObj.transform.SetParent(scrollObj.transform, false);
        eventsListContent = contentObj.GetComponent<RectTransform>();
        eventsListContent.anchorMin = new Vector2(0f, 1f);
        eventsListContent.anchorMax = new Vector2(1f, 1f);
        eventsListContent.pivot = new Vector2(0.5f, 1f);
        eventsListContent.anchoredPosition = Vector2.zero;
        eventsListContent.sizeDelta = new Vector2(0f, 280f);

        ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
        sr.viewport = scrollObj.GetComponent<RectTransform>();
        sr.content = eventsListContent;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;

        eventsEmptyText = LumiWorldUITheme.CreateLabel(
            wellBg.transform,
            "EmptyEvents",
            "All biomes are calm.\nNo active incidents or disasters.",
            14f,
            LumiWorldUITheme.Muted,
            headingFont: true,
            align: TextAlignmentOptions.Center,
            wrap: true);
        LumiWorldUITheme.Stretch(eventsEmptyText.rectTransform, 16f);
        eventsEmptyText.gameObject.SetActive(false);

        eventsPopoverOverlay.SetActive(false);
    }

    private struct ActiveHudEvent
    {
        public string Title;
        public string Description;
        public Color Accent;
        public Color HeaderBg;
        public Vector3 FocusWorldPos;
        public HabitatState TargetHabitat;
    }

    private List<ActiveHudEvent> CollectActiveHudEvents()
    {
        var list = new List<ActiveHudEvent>();

        var wildMgr = WildPackIncidentManager.Instance;
        if (wildMgr != null && wildMgr.ActiveIncidents != null)
        {
            for (int i = 0; i < wildMgr.ActiveIncidents.Count; i++)
            {
                var inc = wildMgr.ActiveIncidents[i];
                if (inc == null || !inc.IsActive) continue;
                string host = inc.HostCluster != null && !string.IsNullOrEmpty(inc.HostCluster.BiomeName)
                    ? inc.HostCluster.BiomeName
                    : "Biome";
                int extra = inc.SatelliteClusters != null ? inc.SatelliteClusters.Count : 0;
                Vector3 pos = inc.AlphaObject != null
                    ? inc.AlphaObject.transform.position
                    : (inc.HostCluster != null ? inc.HostCluster.CenterPosition : Vector3.zero);
                list.Add(new ActiveHudEvent
                {
                    Title = extra > 0 ? $"Wild Pack · {host} (+{extra})" : $"Wild Pack · {host}",
                    Description = "Production halted (0%) · Tap Locate",
                    Accent = new Color(0.76f, 0.22f, 0.16f, 1f),
                    HeaderBg = new Color(0.99f, 0.91f, 0.89f, 1f),
                    FocusWorldPos = pos
                });
            }
        }

        if (DisasterRuntimeManager.TryGetActive(out var disasterMgr) && disasterMgr.ActiveDisasters != null)
        {
            var islandMgr = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
            for (int i = 0; i < disasterMgr.ActiveDisasters.Count; i++)
            {
                var d = disasterMgr.ActiveDisasters[i];
                if (d == null || d.IsExpired) continue;
                if (DisasterWarningUI.IsPermanentIslandObstacle(d)) continue;
                bool hasFiniteTimer = d.totalSeconds > 0 && d.totalSeconds < 1e6;
                int secs = hasFiniteTimer ? Mathf.CeilToInt(Mathf.Max(0f, (float)d.remainingSeconds)) : 0;
                string dName = DisasterCatalog.DisplayName(d.kind);
                string islandId = islandMgr != null ? islandMgr.IslandAt(d.origin) : null;
                string location = ResolveDisasterLocationLabel(d, islandMgr, islandId);
                string desc = FormatDisasterHudDescription(d.kind, location, islandId);
                list.Add(new ActiveHudEvent
                {
                    Title = secs > 0 ? $"{dName} · {secs}s remaining" : dName,
                    Description = desc,
                    Accent = DisasterCatalog.AlertColor(d.kind),
                    HeaderBg = new Color(0.93f, 0.95f, 0.98f, 1f),
                    FocusWorldPos = HexMetrics.HexToWorldPosition(d.origin, HexMetrics.DefaultTileY + HexMetrics.TileHeight)
                });
            }
        }

        var prodRuntime = ResourceProductionRuntime.Instance;
        if (prodRuntime != null && HabitatRuntimeManager.TryGetActive(out var hm) && hm.Habitats != null)
        {
            for (int hIdx = 0; hIdx < hm.Habitats.Count; hIdx++)
            {
                var hab = hm.Habitats[hIdx];
                if (hab == null || !hab.IsFormedBiome || hab.residents == null || hab.residents.Count == 0) continue;

                int stoppedCount = 0;
                for (int r = 0; r < hab.residents.Count; r++)
                {
                    var res = hab.residents[r];
                    if (res == null) continue;
                    var care = prodRuntime.GetCareState(res.individualId);
                    if (care != null && care.Status == CreatureHungerStatus.Hungry)
                        stoppedCount++;
                }

                if (stoppedCount > 0)
                {
                    string biomeName = HabitatCreaturePanelStyle.GetAffinityDisplayName(hab.affinity);
                    Vector3 center = Vector3.zero;
                    int memberCount = 0;
                    if (hab.members != null)
                    {
                        for (int m = 0; m < hab.members.Count; m++)
                        {
                            if (hab.members[m] == null) continue;
                            center += HexMetrics.HexToWorldPosition(hab.members[m].hex, HexMetrics.DefaultTileY + HexMetrics.TileHeight);
                            memberCount++;
                        }
                    }
                    if (memberCount > 0) center /= memberCount;

                    list.Add(new ActiveHudEvent
                    {
                        Title = stoppedCount == 1 ? $"Hungry · {biomeName}" : $"Hungry · {biomeName} ({stoppedCount})",
                        Description = "Production paused (0% fullness) · Tap Locate to feed",
                        Accent = LumiWorldUITheme.Warning,
                        HeaderBg = new Color(0.99f, 0.94f, 0.87f, 1f),
                        FocusWorldPos = center,
                        TargetHabitat = hab
                    });
                }
            }
        }

        return list;
    }

    private static string ResolveDisasterLocationLabel(
        DisasterInstance disaster,
        LumiWorld.Acs.Islands.IslandRuntimeManager islandMgr,
        string islandId)
    {
        if (disaster != null && disaster.originAffinity != BiomeAffinity.None)
            return HabitatCreaturePanelStyle.GetAffinityDisplayName(disaster.originAffinity);

        if (islandMgr != null && !string.IsNullOrEmpty(islandId))
        {
            var def = islandMgr.Catalog != null ? islandMgr.Catalog.Find(islandId) : null;
            if (def != null && !string.IsNullOrEmpty(def.displayName))
                return def.displayName;
        }
        return "island land";
    }

    private static string FormatDisasterHudDescription(DisasterKind kind, string location, string islandId)
    {
        switch (kind)
        {
            case DisasterKind.Obstacle:
                return islandId == "desert"
                    ? $"Blocking {location}. Clear with Wind Sweep."
                    : $"Blocking {location}. Tap Locate to inspect.";
            case DisasterKind.RainSquall:
                return $"Heavy rain over {location} (-35% speed). Dispel with Rainbow Sunbreak.";
            case DisasterKind.Drought:
                return $"Drying {location} (halted). Cool with Rain.";
            case DisasterKind.ForestFire:
                return $"Burning {location}! Extinguish with Rain or Divine Revival.";
            case DisasterKind.DampMist:
                return $"Marsh mist over {location} (-30% speed). Clear with Rainbow Sunbreak.";
            case DisasterKind.Cyclone:
                return $"Cyclone wrapping {location} (halted). Dispel with Rainbow Sunbreak.";
            case DisasterKind.MonsoonTempest:
                return $"Tempest striking {location}! Stop with Rainbow Sunbreak.";
            case DisasterKind.Sandstorm:
                return $"Sweeping across {location} (-50% speed).";
            case DisasterKind.Heatwave:
                return $"Scorching {location}. Cool with Rain.";
            case DisasterKind.VolcanicEruption:
                return $"Lava fallout on {location}. Cool with Rain.";
            case DisasterKind.FrostGale:
                return $"Chilling {location} (-35% speed). Warm with Thermal Warmth.";
            case DisasterKind.Blizzard:
                return $"Blizzard wrapping {location}. Break with Thermal Warmth.";
            case DisasterKind.Hailstorm:
                return $"Hailstorm battering {location}! Stop with Thermal Warmth.";
            default:
                return $"Affecting {location}. Tap Locate to inspect.";
        }
    }

    private void RefreshEventsBadgeCount(bool forceRebuildIfOpen)
    {
        var events = CollectActiveHudEvents();
        int count = events.Count;
        if (eventsBadgeObj != null)
        {
            eventsBadgeObj.SetActive(count > 0);
        }
        if (eventsBadgeText != null)
        {
            eventsBadgeText.text = count > 9 ? "9+" : count.ToString();
        }
        if (forceRebuildIfOpen || (count != lastShownEventsCount && eventsPopoverOverlay != null && eventsPopoverOverlay.activeSelf))
        {
            RebuildEventsList(events);
        }
        lastShownEventsCount = count;
    }

    private void RebuildEventsList(List<ActiveHudEvent> cachedEvents = null)
    {
        if (eventsListContent == null) return;
        var events = cachedEvents ?? CollectActiveHudEvents();
        ResourceUIGraphics.Clear(eventsListContent);

        if (eventsHeaderCountText != null)
        {
            eventsHeaderCountText.text = events.Count == 1 ? "1 active" : $"{events.Count} active";
        }
        if (eventsEmptyText != null)
        {
            eventsEmptyText.gameObject.SetActive(events.Count == 0);
        }

        const float cardW = 412f;
        const float cardH = 66f;
        const float gapY = 10f;
        float curY = 2f;

        for (int i = 0; i < events.Count; i++)
        {
            var ev = events[i];
            Vector3 targetPos = ev.FocusWorldPos;
            HabitatState targetHabitat = ev.TargetHabitat;

            var cardBg = LumiWorldUITheme.CreateVectorSurface(
                eventsListContent,
                "EventCard_" + i,
                LumiWorldUITheme.Window,
                ev.Accent,
                radius: 20f,
                borderThickness: 1.7f,
                shadowDepth: 2.5f,
                shadowAlpha: 0.14f,
                fullCapsule: false,
                raycastTarget: true);
            LumiWorldUITheme.PlaceTopLeft(cardBg.rectTransform, 2f, curY, cardW, cardH);

            // Warning exclamation glyph on the left (matches unified alert card design)
            var warnObj = new GameObject("WarnIcon", typeof(RectTransform), typeof(Image));
            warnObj.transform.SetParent(cardBg.transform, false);
            var wRt = warnObj.GetComponent<RectTransform>();
            wRt.anchorMin = wRt.anchorMax = wRt.pivot = new Vector2(0f, 0.5f);
            wRt.anchoredPosition = new Vector2(12f, 0f);
            wRt.sizeDelta = new Vector2(28f, 28f);
            Image wImg = warnObj.GetComponent<Image>();
            wImg.sprite = LumiWorldUITheme.StatusLowSprite;
            wImg.preserveAspect = true;
            wImg.color = Color.white;
            wImg.raycastTarget = false;

            // Clean boxed text container (high-contrast Title + Description)
            var innerBox = LumiWorldUITheme.CreateVectorSurface(
                cardBg.transform,
                "TextBox",
                LumiWorldUITheme.Surface,
                LumiWorldUITheme.Edge,
                radius: 12f,
                borderThickness: 1.1f,
                shadowDepth: 0f,
                shadowAlpha: 0f,
                fullCapsule: false,
                raycastTarget: false);
            var ibRt = innerBox.rectTransform;
            ibRt.anchorMin = ibRt.anchorMax = ibRt.pivot = new Vector2(0f, 0.5f);
            ibRt.anchoredPosition = new Vector2(48f, 0f);
            ibRt.sizeDelta = new Vector2(266f, 48f);

            TextMeshProUGUI evTitle = LumiWorldUITheme.CreateLabel(
                ibRt,
                "Title",
                ev.Title,
                13.5f,
                ev.Accent,
                headingFont: true,
                align: TextAlignmentOptions.MidlineLeft);
            evTitle.overflowMode = TextOverflowModes.Ellipsis;
            LumiWorldUITheme.PlaceTopLeft(evTitle.rectTransform, 10f, 4f, 246f, 20f);

            TextMeshProUGUI evBody = LumiWorldUITheme.CreateLabel(
                ibRt,
                "Subtitle",
                ev.Description,
                12f,
                LumiWorldUITheme.Text,
                headingFont: true,
                align: TextAlignmentOptions.MidlineLeft);
            evBody.overflowMode = TextOverflowModes.Ellipsis;
            LumiWorldUITheme.PlaceTopLeft(evBody.rectTransform, 10f, 24f, 246f, 19f);

            Button locBtn = LumiWorldUITheme.CreateVectorPillButton(
                cardBg.transform,
                "LocateBtn",
                "Locate",
                null,
                primary: true,
                fontSize: 12.5f,
                onClick: () =>
                {
                    CloseEventsPopover();
                    HexCameraController.Instance?.FocusOnTarget(targetPos, targetDistance: 5.5f, duration: 0.9f);
                    if (targetHabitat != null) HabitatCreaturePanelUI.Instance?.OpenForHabitat(targetHabitat);
                },
                out _,
                out _,
                out _,
                radius: 15f,
                fullCapsule: true);
            LumiWorldUITheme.SetVectorPillButtonColors(locBtn, ev.Accent, Color.clear, Color.white, 0f);
            locBtn.gameObject.AddComponent<DialogButtonJuice>();
            RectTransform lbRt = locBtn.GetComponent<RectTransform>();
            lbRt.anchorMin = lbRt.anchorMax = lbRt.pivot = new Vector2(1f, 0.5f);
            lbRt.anchoredPosition = new Vector2(-10f, 0f);
            lbRt.sizeDelta = new Vector2(78f, 32f);

            curY += cardH + gapY;
        }

        eventsListContent.sizeDelta = new Vector2(0f, Mathf.Max(280f, curY));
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
        AttachTooltipTrigger(target, () => label);
    }

    private void AttachTooltipTrigger(RectTransform target, Func<string> labelProvider)
    {
        var trigger = target.gameObject.AddComponent<EventTrigger>();

        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => ShowTooltip(target, labelProvider != null ? labelProvider() : string.Empty));
        trigger.triggers.Add(enter);

        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => HideTooltip());
        trigger.triggers.Add(exit);
    }

    public void RefreshFeatureLocks()
    {
        var fur = FeatureUnlockRuntime.Instance;
        foreach (var kv in featureButtons)
        {
            var binding = kv.Value;
            if (binding == null) continue;
            bool unlocked = fur == null || fur.IsUnlocked(binding.featureId);

            if (binding.lockBadge != null)
            {
                binding.lockBadge.SetActive(!unlocked);
            }
            if (binding.bgImg != null)
            {
                binding.bgImg.color = unlocked ? ButtonNormalColor : LumiWorldUITheme.Inset;
            }
            if (binding.button != null)
            {
                var cols = binding.button.colors;
                cols.normalColor = unlocked ? ButtonNormalColor : LumiWorldUITheme.Inset;
                cols.highlightedColor = unlocked ? ButtonHoverColor : LumiWorldUITheme.Inset;
                cols.pressedColor = unlocked ? ButtonPressedColor : LumiWorldUITheme.Inset;
                binding.button.colors = cols;
            }
            if (binding.iconImg != null)
            {
                Color c = LumiWorldUITheme.Text;
                c.a = unlocked ? 1f : 0.42f;
                binding.iconImg.color = c;
            }
        }
    }

    private void EnsureUnlockInputBlocker()
    {
        if (unlockInputBlockerCanvas != null)
        {
            unlockInputBlockerCanvas.SetActive(true);
            return;
        }

        unlockInputBlockerCanvas = new GameObject(
            "FeatureUnlockInputBlocker",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(GraphicRaycaster));
        Canvas c = unlockInputBlockerCanvas.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 1999;

        GameObject shield = new GameObject("Shield", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ResourceUIInputBlocker));
        shield.transform.SetParent(unlockInputBlockerCanvas.transform, false);
        EconomyHUD.Stretch(shield.GetComponent<RectTransform>());
        Image img = shield.GetComponent<Image>();
        img.color = Color.clear;
        img.raycastTarget = true;
        Button btn = shield.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    private void DestroyUnlockInputBlocker()
    {
        if (unlockInputBlockerCanvas != null)
        {
            Destroy(unlockInputBlockerCanvas);
            unlockInputBlockerCanvas = null;
        }
    }

    private void EnqueueFeatureUnlockEffect(FeatureUnlockAnnouncement announcement)
    {
        FeatureUnlockRuntime.Instance?.BeginUnlockCeremony(announcement.Feature);
        EnqueueCeremony(new CeremonyItem
        {
            IsFeatureUnlock = true,
            Feature = announcement.Feature,
            TagText = "NEW FEATURE UNLOCKED",
            Title = announcement.Title,
            Subtitle = announcement.Subtitle,
            GlyphId = announcement.GlyphId
        });
    }

    private void EnqueueBuildingUpgradeEffect(BuildingUpgradeAnnouncement announcement)
    {
        FeatureUnlockRuntime.Instance?.BeginCeremonyToken(announcement.LockToken);
        EnqueueCeremony(new CeremonyItem
        {
            IsFeatureUnlock = false,
            LockToken = announcement.LockToken,
            TagText = "BUILDING UPGRADED!",
            Title = announcement.Title,
            Subtitle = announcement.Subtitle,
            GlyphId = announcement.GlyphId
        });
    }

    private void EnqueueCeremony(CeremonyItem item)
    {
        EnsureUnlockInputBlocker();
        CloseEventsPopover();
        MapStructureInfoUI.Instance?.Close();
        ceremonyQueue.Enqueue(item);
        if (unlockEffectRoutine == null)
        {
            unlockEffectRoutine = StartCoroutine(DrainFeatureUnlockEffects());
        }
    }

    private IEnumerator DrainFeatureUnlockEffects()
    {
        while (ceremonyQueue.Count > 0)
        {
            CeremonyItem item = ceremonyQueue.Dequeue();
            yield return PlayCeremonyRoutine(item);
            if (item.IsFeatureUnlock)
                FeatureUnlockRuntime.Instance?.EndUnlockCeremony(item.Feature);
            else
                FeatureUnlockRuntime.Instance?.EndCeremonyToken(item.LockToken);
        }
        DestroyUnlockInputBlocker();
        unlockEffectRoutine = null;
    }

    private IEnumerator PlayCeremonyRoutine(CeremonyItem announcement)
    {
        // Step 1: Wait briefly so the player admires the completed building + 3D firework burst first
        yield return new WaitForSecondsRealtime(1.55f);

        if (!isExpanded) SetExpanded(true);
        FeatureButtonBinding binding = null;
        if (announcement.IsFeatureUnlock)
            featureButtons.TryGetValue(announcement.Feature, out binding);

        Transform rootParent = transform;

        // Step 2: Dedicated top-most ScreenSpaceOverlay Canvas (sortingOrder 2000) so ALL HUD chrome
        // (Starter switcher, CardTray, Cyclone warning, top bars) dims cleanly behind the ceremony!
        GameObject overlayCanvasObj = new GameObject(
            "FeatureUnlockCeremonyCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        Canvas ovCanvas = overlayCanvasObj.GetComponent<Canvas>();
        ovCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        ovCanvas.sortingOrder = 2000;
        CanvasScaler ovScaler = overlayCanvasObj.GetComponent<CanvasScaler>();
        ovScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        ovScaler.referenceResolution = new Vector2(1920f, 1080f);
        ovScaler.matchWidthOrHeight = 0.5f;

        GameObject overlayObj = new GameObject("FeatureUnlockCeremony", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup));
        overlayObj.transform.SetParent(overlayCanvasObj.transform, false);
        RectTransform ovRt = overlayObj.GetComponent<RectTransform>();
        EconomyHUD.Stretch(ovRt);

        Image scrimImg = overlayObj.GetComponent<Image>();
        scrimImg.color = new Color(0.03f, 0.04f, 0.07f, 0.90f);
        scrimImg.raycastTarget = true;

        CanvasGroup ovCg = overlayObj.GetComponent<CanvasGroup>();
        ovCg.alpha = 0f;

        bool userDismissed = false;
        bool readyToTap = false;
        Button dismissBtn = overlayObj.GetComponent<Button>();
        dismissBtn.transition = Selectable.Transition.None;
        dismissBtn.onClick.AddListener(() =>
        {
            if (readyToTap) userDismissed = true;
        });

        // Soft warm sunlit spotlight behind center showcase card
        GameObject outerGlowObj = new GameObject("SunburstGlow", typeof(RectTransform), typeof(Image));
        outerGlowObj.transform.SetParent(ovRt, false);
        RectTransform glowRt = outerGlowObj.GetComponent<RectTransform>();
        glowRt.anchorMin = glowRt.anchorMax = glowRt.pivot = new Vector2(0.5f, 0.5f);
        glowRt.anchoredPosition = new Vector2(0f, 88f);
        glowRt.sizeDelta = new Vector2(400f, 400f);
        Image glowImg = outerGlowObj.GetComponent<Image>();
        glowImg.sprite = EconomyHUD.CircleSprite;
        glowImg.color = new Color(1f, 0.85f, 0.42f, 0.22f);
        glowImg.raycastTarget = false;

        GameObject innerHaloObj = new GameObject("InnerHalo", typeof(RectTransform), typeof(Image));
        innerHaloObj.transform.SetParent(ovRt, false);
        RectTransform innerHaloRt = innerHaloObj.GetComponent<RectTransform>();
        innerHaloRt.anchorMin = innerHaloRt.anchorMax = innerHaloRt.pivot = new Vector2(0.5f, 0.5f);
        innerHaloRt.anchoredPosition = new Vector2(0f, 88f);
        innerHaloRt.sizeDelta = new Vector2(246f, 246f);
        Image innerHaloImg = innerHaloObj.GetComponent<Image>();
        innerHaloImg.sprite = EconomyHUD.CircleSprite;
        innerHaloImg.color = new Color(1f, 0.88f, 0.48f, 0.34f);
        innerHaloImg.raycastTarget = false;

        // Warm Stone cozy showcase card matching LumiWorld's native UI language (#F5F2EB + crisp stone border)
        var cardSurface = LumiWorldUITheme.CreateVectorSurface(
            ovRt, "ShowcaseCard",
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            radius: 28f, borderThickness: 1.6f, shadowDepth: 18f, shadowAlpha: 0.36f, fullCapsule: false, raycastTarget: false);
        RectTransform cardRt = cardSurface.rectTransform;
        cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.anchoredPosition = new Vector2(0f, -26f);
        cardRt.sizeDelta = new Vector2(510f, 224f);

        GameObject shockRingObj = new GameObject("UnlockShockwave", typeof(RectTransform), typeof(Image));
        shockRingObj.transform.SetParent(ovRt, false);
        RectTransform shockRt = shockRingObj.GetComponent<RectTransform>();
        shockRt.anchorMin = shockRt.anchorMax = shockRt.pivot = new Vector2(0.5f, 0.5f);
        shockRt.anchoredPosition = new Vector2(0f, 88f);
        shockRt.sizeDelta = new Vector2(152f, 152f);
        Image shockImg = shockRingObj.GetComponent<Image>();
        shockImg.sprite = EconomyHUD.CircleSprite;
        shockImg.color = new Color(1f, 0.88f, 0.40f, 0f);
        shockImg.raycastTarget = false;

        // Center large circular feature medallion crowned cleanly along the top edge of the Warm Stone card
        var medallionSurface = LumiWorldUITheme.CreateVectorSurface(
            ovRt, "CenterMedallion", LumiWorldUITheme.Slot, new Color(0.90f, 0.69f, 0.22f, 1f),
            radius: 76f, borderThickness: 4f, shadowDepth: 10f, shadowAlpha: 0.28f, fullCapsule: true, raycastTarget: false);
        RectTransform medRt = medallionSurface.rectTransform;
        medRt.anchorMin = medRt.anchorMax = medRt.pivot = new Vector2(0.5f, 0.5f);
        medRt.anchoredPosition = new Vector2(0f, 88f);
        medRt.sizeDelta = new Vector2(152f, 152f);

        GameObject featureIcObj = new GameObject("FeatureGlyph", typeof(RectTransform), typeof(Image));
        featureIcObj.transform.SetParent(medRt, false);
        RectTransform fIcRt = featureIcObj.GetComponent<RectTransform>();
        fIcRt.anchorMin = fIcRt.anchorMax = fIcRt.pivot = new Vector2(0.5f, 0.5f);
        fIcRt.sizeDelta = new Vector2(80f, 80f);
        Image fIcImg = featureIcObj.GetComponent<Image>();
        fIcImg.sprite = LumiWorldUITheme.Glyph(announcement.GlyphId);
        fIcImg.preserveAspect = true;
        fIcImg.color = announcement.IsFeatureUnlock
            ? new Color(LumiWorldUITheme.Text.r, LumiWorldUITheme.Text.g, LumiWorldUITheme.Text.b, 0.35f)
            : LumiWorldUITheme.Text;
        fIcImg.raycastTarget = false;

        // Lock badge sitting centered over icon initially before popping open (only for feature unlocks)
        GameObject centerLockObj = new GameObject("CenterLock", typeof(RectTransform), typeof(Image));
        centerLockObj.transform.SetParent(medRt, false);
        RectTransform lockRt = centerLockObj.GetComponent<RectTransform>();
        lockRt.anchorMin = lockRt.anchorMax = lockRt.pivot = new Vector2(0.5f, 0.5f);
        lockRt.sizeDelta = new Vector2(64f, 64f);
        Image lockCircle = centerLockObj.GetComponent<Image>();
        lockCircle.sprite = EconomyHUD.CircleSprite;
        lockCircle.color = new Color(0.18f, 0.16f, 0.14f, 0.94f);
        lockCircle.raycastTarget = false;

        GameObject lockGlyphObj = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
        lockGlyphObj.transform.SetParent(lockRt, false);
        RectTransform lgRt = lockGlyphObj.GetComponent<RectTransform>();
        lgRt.anchorMin = lgRt.anchorMax = lgRt.pivot = new Vector2(0.5f, 0.5f);
        lgRt.sizeDelta = new Vector2(30f, 30f);
        Image lgImg = lockGlyphObj.GetComponent<Image>();
        lgImg.sprite = LumiWorldUITheme.Glyph("Lock");
        lgImg.preserveAspect = true;
        lgImg.color = Color.white;
        lgImg.raycastTarget = false;
        centerLockObj.SetActive(announcement.IsFeatureUnlock);

        // Sparkle burst dots around center medallion
        RectTransform[] burstDots = new RectTransform[12];
        Image[] burstDotImgs = new Image[12];
        for (int i = 0; i < burstDots.Length; i++)
        {
            GameObject dotObj = new GameObject("BurstDot_" + i, typeof(RectTransform), typeof(Image));
            dotObj.transform.SetParent(ovRt, false);
            burstDots[i] = dotObj.GetComponent<RectTransform>();
            burstDots[i].anchorMin = burstDots[i].anchorMax = burstDots[i].pivot = new Vector2(0.5f, 0.5f);
            burstDots[i].anchoredPosition = new Vector2(0f, 88f);
            burstDots[i].sizeDelta = new Vector2(13f, 13f);
            burstDotImgs[i] = dotObj.GetComponent<Image>();
            burstDotImgs[i].sprite = EconomyHUD.CircleSprite;
            burstDotImgs[i].color = new Color(1f, 0.88f, 0.35f, 0f);
            burstDotImgs[i].raycastTarget = false;
        }

        // Tag pill, crisp dark-ink title & muted subtitle neatly inside the Warm Stone card
        var tagSurface = LumiWorldUITheme.CreateVectorSurface(
            cardRt, "TagPill", new Color(0.95f, 0.81f, 0.35f, 1f), new Color(0.86f, 0.67f, 0.18f, 1f),
            radius: 14f, borderThickness: 1.2f, shadowDepth: 0f, shadowAlpha: 0f, fullCapsule: true, raycastTarget: false);
        RectTransform tagRt = tagSurface.rectTransform;
        tagRt.anchorMin = tagRt.anchorMax = tagRt.pivot = new Vector2(0.5f, 0.5f);
        tagRt.anchoredPosition = new Vector2(0f, 18f);
        tagRt.sizeDelta = new Vector2(204f, 28f);

        TextMeshProUGUI tagTxt = LumiWorldUITheme.CreateLabel(
            tagRt, "Label", announcement.TagText, 11.5f, new Color(0.22f, 0.15f, 0.04f, 1f),
            headingFont: true, align: TextAlignmentOptions.Center);
        EconomyHUD.Stretch(tagTxt.rectTransform);
        tagTxt.raycastTarget = false;

        TextMeshProUGUI titleTxt = LumiWorldUITheme.CreateLabel(
            cardRt, "Title", announcement.Title, 30f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.Center);
        titleTxt.rectTransform.anchorMin = titleTxt.rectTransform.anchorMax = titleTxt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        titleTxt.rectTransform.anchoredPosition = new Vector2(0f, -26f);
        titleTxt.rectTransform.sizeDelta = new Vector2(460f, 40f);
        titleTxt.raycastTarget = false;

        TextMeshProUGUI subTxt = LumiWorldUITheme.CreateLabel(
            cardRt, "Subtitle", announcement.Subtitle, 15.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.Center);
        subTxt.rectTransform.anchorMin = subTxt.rectTransform.anchorMax = subTxt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        subTxt.rectTransform.anchoredPosition = new Vector2(0f, -68f);
        subTxt.rectTransform.sizeDelta = new Vector2(440f, 36f);
        subTxt.raycastTarget = false;

        // Prominent bright capsule prompt tucked cleanly below the card (well above bottom Card Tray!)
        var tapPillSurface = LumiWorldUITheme.CreateVectorSurface(
            ovRt, "TapPromptPill", LumiWorldUITheme.Slot, new Color(0.92f, 0.72f, 0.24f, 0.9f),
            radius: 20f, borderThickness: 1.5f, shadowDepth: 6f, shadowAlpha: 0.25f, fullCapsule: true, raycastTarget: false);
        RectTransform tapPillRt = tapPillSurface.rectTransform;
        tapPillRt.anchorMin = tapPillRt.anchorMax = tapPillRt.pivot = new Vector2(0.5f, 0.5f);
        tapPillRt.anchoredPosition = new Vector2(0f, -184f);
        tapPillRt.sizeDelta = new Vector2(268f, 40f);
        tapPillRt.gameObject.SetActive(false);

        TextMeshProUGUI tapTxt = LumiWorldUITheme.CreateLabel(
            tapPillRt, "TapToContinue", "Tap anywhere to continue", 14.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.Center);
        EconomyHUD.Stretch(tapTxt.rectTransform);
        tapTxt.raycastTarget = false;

        // Phase A: Fade in dimmed screen + medallion with lock shaking
        float t = 0f;
        while (t < 0.30f)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / 0.30f);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            ovCg.alpha = ease;
            medRt.localScale = Vector3.one * Mathf.Lerp(0.70f, 1f, ease);
            cardRt.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, ease);
            yield return null;
        }
        ovCg.alpha = 1f;
        medRt.localScale = Vector3.one;
        cardRt.localScale = Vector3.one;

        if (announcement.IsFeatureUnlock)
        {
            t = 0f;
            while (t < 0.32f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / 0.32f);
                float wobble = Mathf.Sin(p * Mathf.PI * 5f) * 14f * (1f - p * 0.2f);
                lockRt.localRotation = Quaternion.Euler(0f, 0f, wobble);
                yield return null;
            }
            lockRt.localRotation = Quaternion.identity;
        }

        // Phase B: Celebration burst! Icon illuminates, shockwave + particles radiate!
        GameAudioManager.Instance?.PlayClick();
        fIcImg.color = LumiWorldUITheme.Text;
        readyToTap = true;
        tapPillRt.gameObject.SetActive(true);

        t = 0f;
        const float unlockPopDur = 0.55f;
        while (t < unlockPopDur && !userDismissed)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / unlockPopDur);
            float ease = 1f - Mathf.Pow(1f - p, 3f);

            if (announcement.IsFeatureUnlock)
            {
                lockRt.anchoredPosition = new Vector2(0f, ease * 52f);
                lockRt.localScale = Vector3.one * Mathf.Lerp(1f, 1.48f, ease);
                Color lc = lockCircle.color;
                lc.a = (1f - ease) * 0.94f;
                lockCircle.color = lc;
                Color lgc = lgImg.color;
                lgc.a = 1f - ease;
                lgImg.color = lgc;
            }

            // Bounce center medallion
            float bounce = 1f + Mathf.Sin(p * Mathf.PI) * 0.22f;
            medRt.localScale = Vector3.one * bounce;

            // Shockwave ring
            float sScale = Mathf.Lerp(1f, 2.55f, ease);
            shockRt.localScale = Vector3.one * sScale;
            shockImg.color = new Color(1f, 0.88f, 0.40f, (1f - ease) * 0.72f);

            // Radial burst dots
            for (int i = 0; i < burstDots.Length; i++)
            {
                float ang = (i * (360f / burstDots.Length)) * Mathf.Deg2Rad;
                float dist = Mathf.Lerp(56f, 165f, ease);
                burstDots[i].anchoredPosition = new Vector2(Mathf.Cos(ang) * dist, 88f + Mathf.Sin(ang) * dist);
                burstDots[i].localScale = Vector3.one * (1f - ease * 0.55f);
                burstDotImgs[i].color = new Color(1f, 0.88f, 0.35f, 1f - ease);
            }

            if (Keyboard.current != null &&
                (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                if (t > 0.35f) userDismissed = true;
            }
            yield return null;
        }
        centerLockObj.SetActive(false);
        shockRingObj.SetActive(false);
        medRt.localScale = Vector3.one;

        // Phase C: Pulse "Tap anywhere to continue" while gently breathing center glow until user taps
        while (!userDismissed)
        {
            float time = Time.unscaledTime;
            float glowPulse = 1f + Mathf.Sin(time * 2.5f) * 0.08f;
            glowRt.localScale = Vector3.one * glowPulse;
            innerHaloRt.localScale = Vector3.one * (1f + Mathf.Sin(time * 2.5f + 0.5f) * 0.06f);
            glowImg.color = new Color(1f, 0.85f, 0.42f, 0.18f + 0.07f * Mathf.Sin(time * 2.5f));
            innerHaloImg.color = new Color(1f, 0.88f, 0.48f, 0.28f + 0.09f * Mathf.Sin(time * 2.5f));

            float promptScale = 1f + 0.03f * Mathf.Sin(time * 3.2f);
            tapPillRt.localScale = Vector3.one * promptScale;
            tapTxt.color = LumiWorldUITheme.Text;

            if (Keyboard.current != null &&
                (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                userDismissed = true;
            }
            yield return null;
        }

        // Phase D: Convert center medallion screen position to HUD space, fade out ceremony, then fly orb!
        Vector2 medScreenPos = RectTransformUtility.WorldToScreenPoint(null, medRt.position);
        Vector3 flyStartPos = rootParent.position;
        Canvas hudCanvas = rootParent.GetComponentInParent<Canvas>();
        Camera hudCam = (hudCanvas != null && hudCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? hudCanvas.worldCamera : null;
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(rootParent as RectTransform, medScreenPos, hudCam, out Vector3 mappedPos))
        {
            flyStartPos = mappedPos;
        }
        GameAudioManager.Instance?.PlayClick();

        t = 0f;
        while (t < 0.20f)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / 0.20f);
            ovCg.alpha = 1f - p;
            medRt.localScale = Vector3.one * Mathf.Lerp(1f, 0.45f, p);
            yield return null;
        }
        Destroy(overlayCanvasObj);

        if (announcement.IsFeatureUnlock && binding != null && binding.btnRect != null)
        {
            GameObject orbObj = new GameObject("UnlockFlyOrb", typeof(RectTransform), typeof(Image));
            orbObj.transform.SetParent(rootParent, false);
            RectTransform orbRt = orbObj.GetComponent<RectTransform>();
            orbRt.sizeDelta = new Vector2(28f, 28f);
            Image orbImg = orbObj.GetComponent<Image>();
            orbImg.sprite = EconomyHUD.CircleSprite;
            orbImg.color = new Color(1f, 0.84f, 0.30f, 0.96f);
            orbImg.raycastTarget = false;

            t = 0f;
            const float flyDur = 0.45f;
            while (t < flyDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / flyDur);
                float smooth = p * p * (3f - 2f * p);
                Vector3 endPos = binding.btnRect.position;
                Vector3 pos = Vector3.Lerp(flyStartPos, endPos, smooth);
                pos.y += Mathf.Sin(smooth * Mathf.PI) * 42f;
                orbRt.position = pos;
                orbRt.localScale = Vector3.one * Mathf.Lerp(1.25f, 0.65f, smooth);
                yield return null;
            }
            Destroy(orbObj);

            FeatureUnlockRuntime.Instance?.EndUnlockCeremony(announcement.Feature);
            RefreshFeatureLocks();

            GameObject ringObj = new GameObject("UnlockHaloRing", typeof(RectTransform), typeof(Image));
            ringObj.transform.SetParent(rootParent, false);
            RectTransform ringRt = ringObj.GetComponent<RectTransform>();
            ringRt.position = binding.btnRect.position;
            ringRt.sizeDelta = new Vector2(innerButtonSize, innerButtonSize);
            Image ringImg = ringObj.GetComponent<Image>();
            ringImg.sprite = EconomyHUD.CircleSprite;
            ringImg.color = new Color(0.98f, 0.78f, 0.22f, 0.80f);
            ringImg.raycastTarget = false;

            t = 0f;
            const float burstDur = 0.48f;
            while (t < burstDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / burstDur);
                float ease = 1f - Mathf.Pow(1f - p, 2f);

                float ringScale = Mathf.Lerp(0.85f, 2.25f, ease);
                ringRt.localScale = new Vector3(ringScale, ringScale, 1f);
                ringImg.color = new Color(0.98f, 0.78f, 0.22f, (1f - ease) * 0.75f);

                float punch = 1f + Mathf.Sin(p * Mathf.PI * 2f) * 0.24f * (1f - p);
                binding.btnRect.localScale = new Vector3(punch, punch, 1f);

                if (binding.bgImg != null)
                {
                    binding.bgImg.color = Color.Lerp(new Color(1f, 0.91f, 0.62f, 1f), ButtonNormalColor, ease);
                }
                yield return null;
            }

            binding.btnRect.localScale = Vector3.one;
            if (binding.bgImg != null) binding.bgImg.color = ButtonNormalColor;
            Destroy(ringObj);
        }
        else
        {
            RefreshFeatureLocks();
        }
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
