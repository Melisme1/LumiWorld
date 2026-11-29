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
        // §5 HUD Left-to-Right: [Events Bell -428..-476] [Gem -284..-418] [CoinHUD -136..-274] [WorldMap -78..-126] [Settings -20..-68]
        GameObject trObj = new GameObject("TopRightUtilityBar", typeof(RectTransform));
        trObj.transform.SetParent(transform, false);
        topRightContainer = trObj.GetComponent<RectTransform>();
        topRightContainer.anchorMin = new Vector2(1f, 1f);
        topRightContainer.anchorMax = new Vector2(1f, 1f);
        topRightContainer.pivot = new Vector2(1f, 1f);
        topRightContainer.anchoredPosition = new Vector2(-20f, -14f);
        topRightContainer.sizeDelta = new Vector2(480f, 50f);

        // 1. Settings Gear (rightmost: -20 .. -68)
        BuildTopRightIconButton("Btn_Settings", "G-09", "Settings", new Vector2(0f, 0f), () =>
        {
            FindAnyObjectByType<GameSettingsUI>()?.ToggleWindow();
        });

        // 2. World Map Globe (immediately left of Settings: -78 .. -126)
        BuildTopRightIconButton("Btn_WorldMap", "G-10", "World Map", new Vector2(-58f, 0f), () =>
        {
            if (Application.CanStreamedLevelBeLoaded(WorldMapController.SceneName))
                WorldMapController.Open();
            else
                GameDialogUI.ShowNotice("World Map scene is not in Build Settings.");
        });

        // 3. Notifications Bell (left of Gems: -428 .. -476)
        BuildEventsNotificationButton(new Vector2(-408f, 0f));
        RefreshEventsBadgeCount(forceRebuildIfOpen: false);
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
            for (int i = 0; i < disasterMgr.ActiveDisasters.Count; i++)
            {
                var d = disasterMgr.ActiveDisasters[i];
                if (d == null || d.IsExpired) continue;
                int secs = Mathf.CeilToInt(Mathf.Max(0f, (float)d.remainingSeconds));
                string dName = DisasterCatalog.DisplayName(d.kind);
                list.Add(new ActiveHudEvent
                {
                    Title = secs > 0 ? $"{dName} · {secs}s remaining" : dName,
                    Description = $"Affecting {d.originAffinity}. Tap Locate to inspect tile.",
                    Accent = DisasterCatalog.AlertColor(d.kind),
                    HeaderBg = new Color(0.93f, 0.95f, 0.98f, 1f),
                    FocusWorldPos = HexMetrics.HexToWorldPosition(d.origin, HexMetrics.DefaultTileY + HexMetrics.TileHeight)
                });
            }
        }

        return list;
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
