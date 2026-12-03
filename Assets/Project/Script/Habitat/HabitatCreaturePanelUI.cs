using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LumiWorld.Acs;
using LumiWorld.WildIncident;

/// <summary>
/// P-05 Biome / Habitat Panel & P-06 Creature Detail Panel — LumiWorld UI Production Pack:
/// - Scaled consistently with Inventory/Crafting via ResourceInventoryUILayout.FitScale (1280x720 design stage).
/// - P-05 (Top-right docked, 340×524 du -> ~510×786 px at 1080p, grows downward to 640 du for 4-6 residents):
///   + Colored Biome Emblem (B-01..B-07) + Biome Name (no "Habitat" word) + Footprint glyph (3/6/10 hex).
///   + Residents (current/capacity): Centered per row (1 centered, 2 centered evenly, 3 fill row 1; 4-6 expand panel and wrap onto row 2),
///     using the 16 cropped portrait cutouts, status dot ("Working" / "Needs care"), "!" warning badge when hungry,
///     and dark graphite selection border (#403F3C). Clicking a resident opens P-06 immediately to the left.
///   + Production: "Production" header + "[Refresh] Change resource" button, production slot cards, and "[G-24] Collect all (N)".
/// - P-06 (Docked immediately to the left of P-05, 262×476 du, clear of P-03 Card Tray):
///   + "[← Back to <Biome>]" pill + "[×]" close button.
///   + Creature Portrait Stage using the official non-background cutout PNGs.
///   + Creature Name + [Pencil] Rename button + clickable Rank I/II/III pill (opens Rank Popover with Care & Rank Up).
///   + Fullness progress bar + status pill + Food card (icon + name only).
///   + Bottom action row: "[G-22] Feed" and "[G-23] Treat" side-by-side.
/// </summary>
public class HabitatCreaturePanelUI : MonoBehaviour
{
    private static HabitatCreaturePanelUI instance;
    public static HabitatCreaturePanelUI Instance => instance;

    private GameObject rootModal;
    private CanvasGroup rootCanvasGroup;
    private RectTransform panelsStageRect;
    private int lastStageScreenW;
    private int lastStageScreenH;
    private float lastStageParentScale;

    // Panel 1 (P-05): Biome / Residents / Production (4 slots: T1#1, T1#2, T2#1, T2#2)
    private const float P05PanelWidth = 416f;
    private const float P05PanelBaseHeight = 582f;
    private const float P05WildAlertHeight = 52f;
    private const float P05ResidentsBaseHeight = 134f;
    private const float P05ResidentsExtraRowHeight = 114f;
    private const float P05ResidentsWidth = 384f;
    private const float P05SlotCardHeight = 52f;
    private const float P05SlotCardPitch = 57f;

    private RectTransform panelListRect;
    private Image biomeEmblemImg;
    private TextMeshProUGUI habitatNameText;
    private Image footprintGlyphImg;
    private TextMeshProUGUI footprintCountText;
    private RectTransform wildPackAlertRect;
    private TextMeshProUGUI wildPackAlertSubtitle;
    private RectTransform residentsHeaderRect;
    private TextMeshProUGUI residentsHeaderText;
    private RectTransform creatureGridRoot;
    private RectTransform productionHeaderRect;
    private RectTransform changeResourceBtnRect;
    private RectTransform resourceSlotsRoot;
    private Button changeResourceBtn;
    private Button harvestAllButton;
    private TextMeshProUGUI harvestAllButtonText;
    private Image harvestAllIconImg;

    // Panel 2 (P-06): Centered Creature Care Popup
    private const float P06PanelWidth = 376f;
    private const float P06PanelHeight = 516f;

    private GameObject detailPopupOverlay;
    private RectTransform panelDetailRect;
    private Image creatureArtImg;
    private TextMeshProUGUI creatureNameText;
    private TextMeshProUGUI creatureMetaText;
    private Button renameButton;
    private Button returnToDeckButton;

    // Status Pill, Rank Pill & Rank Popover
    private RoundedCapsuleGraphic statusBadgeGraphic;
    private TextMeshProUGUI statusBadgeText;
    private Button rankPillButton;
    private RoundedCapsuleGraphic rankPillGraphic;
    private TextMeshProUGUI rankPillText;
    private Image rankPillChevronImg;
    private GameObject rankPopoverObj;
    private TextMeshProUGUI rankPopoverTitleText;
    private TextMeshProUGUI rankPopoverCareText;
    private Image rankPopoverCareFill;
    private Button rankUpButton;
    private TextMeshProUGUI rankUpButtonText;

    // Traits & Active Effects Card + Interactive Hover Tooltip + Fullness + Diet Card Selector
    private RectTransform traitsCardRect;
    private RectTransform traitsFlowRoot;
    private TextMeshProUGUI traitsEmptyText;
    private readonly List<GameObject> spawnedBadgePills = new List<GameObject>();
    private string lastBadgeFlowSignature;
    private RectTransform badgeTooltipRect;
    private TextMeshProUGUI badgeTooltipTitle;
    private TextMeshProUGUI badgeTooltipBody;
    private RectTransform fullnessCardRect;
    private RectTransform foodHeaderRect;
    private RectTransform foodPrefSummaryRect;
    private RectTransform foodSelectorRect;
    private Button foodSelectorBtn;
    private Image foodSelectorIconImg;
    private TextMeshProUGUI foodSelectorNameText;
    private TextMeshProUGUI foodSelectorSubText;
    private RoundedCapsuleGraphic foodSelectorPrefBg;
    private TextMeshProUGUI foodSelectorPrefText;
    private TextMeshProUGUI hungerProgressLabel;
    private Image hungerFillImg;
    private TextMeshProUGUI foodPrefSummaryText;
    private string selectedFeedFoodId;

    // P-06 Food Picker Modal (Choose Food Popup, matching P-07 Assign Food UX)
    private GameObject foodPickerOverlay;
    private RectTransform foodPickerPanelRect;
    private TextMeshProUGUI foodPickerSubText;
    private RectTransform foodPickerListContent;
    private readonly Dictionary<string, RoundedCapsuleGraphic> foodPickerSelectionBorders = new Dictionary<string, RoundedCapsuleGraphic>(StringComparer.Ordinal);
    private string lastRenderedFoodListSignature;

    // Side-by-side Feed & Treat buttons
    private Button feedButton;
    private TextMeshProUGUI feedButtonText;
    private Button medicineButton;
    private TextMeshProUGUI medicineButtonText;
    private RoundedCapsuleGraphic feedbackNotifyBg;
    private TextMeshProUGUI feedbackNotifyText;

    // Rename Modal
    private GameObject renameModal;
    private TMP_InputField renameInputField;

    // Runtime selection state
    private HabitatState currentHabitat;
    private HabitatResident currentSelectedResident;
    private AnimalIndividual currentSelectedAnimal;
    private readonly List<GameObject> spawnedSlotButtons = new List<GameObject>();
    private readonly List<GameObject> spawnedResourceCards = new List<GameObject>();
    private Coroutine feedbackFadeRoutine;

    private static Sprite s_SelectionOutlineSprite;

    public bool IsOpen => rootModal != null && rootModal.activeSelf;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        HabitatCreaturePanelStyle.ClearCache();
        BuildUI();
    }

    private void Start()
    {
        if (rootModal != null)
        {
            EconomyHUD.RegisterWindow(rootModal, () =>
            {
                if (foodPickerOverlay != null && foodPickerOverlay.activeSelf) CloseFoodPickerModal();
                else if (renameModal != null && renameModal.activeSelf) CloseRenameModal();
                else if (rankPopoverObj != null && rankPopoverObj.activeSelf) CloseRankPopover();
                else if (detailPopupOverlay != null && detailPopupOverlay.activeSelf) CloseDetailPanelOnly();
                else ClosePanels();
            });
        }

        if (CreatureCareManager.Instance != null)
        {
            CreatureCareManager.Instance.OnCareProgressChanged += HandleCareProgressChanged;
            CreatureCareManager.Instance.OnRankUpgraded += HandleRankUpgraded;
        }
    }

    private void OnDestroy()
    {
        EconomyHUD.UnregisterWindow(rootModal);
        if (instance == this) instance = null;
        if (CreatureCareManager.HasInstance)
        {
            CreatureCareManager.Instance.OnCareProgressChanged -= HandleCareProgressChanged;
            CreatureCareManager.Instance.OnRankUpgraded -= HandleRankUpgraded;
        }
    }

    public void OpenForHabitat(HabitatState habitat)
    {
        if (habitat == null || !habitat.IsFormedBiome) return;
        BiomeBuffVisualManager.ExistingInstance?.ClearSelectionBuff();
        currentHabitat = habitat;

        if (rootModal != null)
        {
            rootModal.SetActive(true);
            EconomyHUD.BringWindowToFront(rootModal);
            rootCanvasGroup.alpha = 1f;
            SyncPanelsStageScale(force: true);
        }

        currentSelectedResident = null;
        currentSelectedAnimal = null;
        CloseFoodPickerModal();
        CloseRankPopover();
        HideBadgeTooltip();
        if (detailPopupOverlay != null)
        {
            detailPopupOverlay.SetActive(false);
        }

        RefreshPanel1();
    }

    private void OnBackdropClicked()
    {
        string prevHabId = currentHabitat != null ? currentHabitat.habitatId : null;
        ClosePanels();
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null) return;
        Vector2 pos = mouse.position.ReadValue();
        if (MapStructureInfoUI.Instance != null && MapStructureInfoUI.Instance.RegisterExternalFirstClick(pos))
            return;
        var ctrl = ResourceInventoryUIController.Instance;
        if (ctrl != null && ctrl.RegisterExternalFirstClick(pos))
        {
            // Keep first click armed if clicking onto a different formed Biome
            if (!string.IsNullOrEmpty(prevHabId) &&
                HabitatRuntimeManager.TryGetActive(out var hm) &&
                hm.FindHabitat(prevHabId) != null)
            {
                // Ready for 2nd click
            }
        }
    }

    public void ClosePanels()
    {
        CloseFoodPickerModal();
        CloseRenameModal();
        CloseRankPopover();
        HideBadgeTooltip();
        if (detailPopupOverlay != null) detailPopupOverlay.SetActive(false);
        if (rootModal != null)
        {
            if (rootModal.activeSelf) EconomyHUD.MarkWindowClosed();
            rootModal.SetActive(false);
        }
        currentSelectedResident = null;
        currentSelectedAnimal = null;
    }

    private void CloseDetailPanelOnly()
    {
        CloseFoodPickerModal();
        CloseRenameModal();
        CloseRankPopover();
        HideBadgeTooltip();
        currentSelectedResident = null;
        currentSelectedAnimal = null;
        if (detailPopupOverlay != null)
        {
            detailPopupOverlay.SetActive(false);
        }
        RefreshPanel1();
    }

    private void HandleCareProgressChanged(string id, int newCare)
    {
        if (!IsOpen) return;
        RefreshPanel1();
        if (detailPopupOverlay != null && detailPopupOverlay.activeSelf) RefreshPanel2(false);
    }

    private void HandleRankUpgraded(string id, CreatureQualityRank newRank)
    {
        if (!IsOpen) return;
        RefreshPanel1();
        if (detailPopupOverlay != null && detailPopupOverlay.activeSelf) RefreshPanel2(false);
    }

    #region UI Construction

    private void BuildUI()
    {
        rootModal = new GameObject("HabitatCreaturePanelModal", typeof(RectTransform), typeof(CanvasGroup));
        rootModal.transform.SetParent(transform, false);
        RectTransform modalRect = rootModal.GetComponent<RectTransform>();
        EconomyHUD.Stretch(modalRect);

        rootCanvasGroup = rootModal.GetComponent<CanvasGroup>();

        // Transparent click-outside backdrop so the 3D island remains clearly visible while P-05/P-06 are docked on the right
        GameObject backdropObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        backdropObj.transform.SetParent(rootModal.transform, false);
        EconomyHUD.Stretch(backdropObj.GetComponent<RectTransform>());

        Image bdImg = backdropObj.GetComponent<Image>();
        bdImg.color = new Color(0.10f, 0.09f, 0.08f, 0.14f);

        Button bdBtn = backdropObj.GetComponent<Button>();
        bdBtn.transition = Selectable.Transition.None;
        bdBtn.onClick.AddListener(OnBackdropClicked);

        GameObject stageObj = new GameObject("PanelsStage", typeof(RectTransform));
        stageObj.transform.SetParent(rootModal.transform, false);
        panelsStageRect = stageObj.GetComponent<RectTransform>();
        SyncPanelsStageScale(force: true);

        BuildPanel1(panelsStageRect);
        BuildPanel2(panelsStageRect);

        rootModal.SetActive(false);
    }

    private void SyncPanelsStageScale(bool force = false)
    {
        if (panelsStageRect == null) return;
        Canvas rootCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
        float parentScale = transform.lossyScale.x;
        if (parentScale <= 0.0001f)
        {
            parentScale = rootCanvas != null && rootCanvas.scaleFactor > 0.01f ? rootCanvas.scaleFactor : 1f;
        }

        if (!force && lastStageScreenW == Screen.width && lastStageScreenH == Screen.height &&
            Mathf.Approximately(lastStageParentScale, parentScale))
        {
            return;
        }

        lastStageScreenW = Screen.width;
        lastStageScreenH = Screen.height;
        lastStageParentScale = parentScale;

        Vector2 pixels = rootCanvas != null && rootCanvas.scaleFactor > 0.01f
            ? ((RectTransform)rootCanvas.transform).rect.size * rootCanvas.scaleFactor
            : new Vector2(Screen.width, Screen.height);
        float fit = ResourceInventoryUILayout.FitScale(pixels.x, pixels.y);
        if (fit <= 0.01f) return;

        panelsStageRect.anchorMin = Vector2.zero;
        panelsStageRect.anchorMax = Vector2.zero;
        panelsStageRect.pivot = Vector2.zero;
        panelsStageRect.anchoredPosition = Vector2.zero;
        panelsStageRect.sizeDelta = pixels / fit;
        panelsStageRect.localScale = Vector3.one * (fit / parentScale);

        if (panelDetailRect != null)
        {
            float stageW = panelsStageRect.sizeDelta.x;
            float maxRightEdgeForP06 = (stageW * 0.5f) - 14f - P05PanelWidth - 18f;
            float desiredHalfW = P06PanelWidth * 0.5f;
            float shiftX = desiredHalfW > maxRightEdgeForP06 ? (maxRightEdgeForP06 - desiredHalfW) : 0f;
            float minLeftX = -(stageW * 0.5f) + desiredHalfW + 14f;
            panelDetailRect.anchoredPosition = new Vector2(Mathf.Max(minLeftX, shiftX), 0f);
        }
    }

    private void BuildPanel1(Transform parent)
    {
        // P-05: Far-right vertically centered panel (416 x 582 du, grows cleanly around center)
        GameObject p1Obj = new GameObject("P05_HabitatPanel", typeof(RectTransform), typeof(Image));
        p1Obj.transform.SetParent(parent, false);
        panelListRect = p1Obj.GetComponent<RectTransform>();
        panelListRect.anchorMin = new Vector2(1f, 0.5f);
        panelListRect.anchorMax = new Vector2(1f, 0.5f);
        panelListRect.pivot = new Vector2(1f, 0.5f);
        panelListRect.anchoredPosition = new Vector2(-14f, 0f);
        panelListRect.sizeDelta = new Vector2(P05PanelWidth, P05PanelBaseHeight);

        Image p1Bg = p1Obj.GetComponent<Image>();
        p1Bg.sprite = LumiWorldUITheme.WindowSprite;
        p1Bg.type = Image.Type.Sliced;
        p1Bg.color = LumiWorldUITheme.Window;
        p1Bg.raycastTarget = true;
        p1Obj.AddComponent<ResourceUIInputBlocker>();
        LumiWorldUITheme.AddSoftElevation(p1Obj, 6f, 0.24f);

        // --- 1. HEADER: Biome Emblem (B-01..B-07) + Biome Name + Footprint + [x] ---
        GameObject emblemObj = new GameObject("BiomeEmblem", typeof(RectTransform), typeof(Image));
        emblemObj.transform.SetParent(panelListRect, false);
        RectTransform emRect = emblemObj.GetComponent<RectTransform>();
        SetTopLeft(emRect, new Vector2(16f, -12f), new Vector2(60f, 60f));
        biomeEmblemImg = emblemObj.GetComponent<Image>();
        biomeEmblemImg.preserveAspect = true;
        biomeEmblemImg.raycastTarget = false;

        habitatNameText = CreateLabel(panelListRect, "BiomeName", "Leafwood", 23f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        habitatNameText.font = LumiWorldUITheme.Heading ?? habitatNameText.font;
        habitatNameText.enableAutoSizing = true;
        habitatNameText.fontSizeMin = 16f;
        habitatNameText.fontSizeMax = 23.5f;
        habitatNameText.overflowMode = TextOverflowModes.Overflow;
        SetTopLeft(habitatNameText.rectTransform, new Vector2(86f, -12f), new Vector2(274f, 36f));

        // Footprint row under Biome Name
        GameObject fpRow = new GameObject("FootprintRow", typeof(RectTransform));
        fpRow.transform.SetParent(panelListRect, false);
        RectTransform fpRect = fpRow.GetComponent<RectTransform>();
        SetTopLeft(fpRect, new Vector2(86f, -48f), new Vector2(240f, 22f));

        GameObject fpIcObj = new GameObject("FootprintGlyph", typeof(RectTransform), typeof(Image));
        fpIcObj.transform.SetParent(fpRect, false);
        RectTransform fpIcRect = fpIcObj.GetComponent<RectTransform>();
        SetTopLeft(fpIcRect, new Vector2(0f, -2f), new Vector2(19f, 19f));
        footprintGlyphImg = fpIcObj.GetComponent<Image>();
        footprintGlyphImg.preserveAspect = true;
        footprintGlyphImg.color = LumiWorldUITheme.Muted;
        footprintGlyphImg.raycastTarget = false;

        footprintCountText = CreateLabel(fpRect, "FootprintText", "3 hex", 13.5f, LumiWorldUITheme.Muted, true, TextAlignmentOptions.MidlineLeft);
        footprintCountText.overflowMode = TextOverflowModes.Overflow;
        SetTopLeft(footprintCountText.rectTransform, new Vector2(24f, 0f), new Vector2(210f, 22f));

        // Close [x] button
        CreateCloseButton(panelListRect, new Vector2(-14f, -14f), () => PlayCloseWithAnimation(panelListRect, ClosePanels), 30f);

        // --- WILD PACK DISRUPTION BANNER (Hidden unless active Wild Pack occupies this biome) ---
        GameObject wpObj = new GameObject("WildPackAlertBanner", typeof(RectTransform), typeof(Image));
        wpObj.transform.SetParent(panelListRect, false);
        wildPackAlertRect = wpObj.GetComponent<RectTransform>();
        SetTopLeft(wildPackAlertRect, new Vector2(16f, -76f), new Vector2(P05ResidentsWidth, 44f));

        Image wpBg = wpObj.GetComponent<Image>();
        wpBg.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite(
            "P05_WildAlert_R14",
            new Color(0.99f, 0.92f, 0.90f, 1f),
            new Color(0.79f, 0.30f, 0.24f, 1f),
            14,
            1.4f);
        wpBg.type = Image.Type.Sliced;
        wpBg.color = Color.white;
        LumiWorldUITheme.AddSoftElevation(wpObj, 2f, 0.12f);

        GameObject wpIcObj = new GameObject("WarnIcon", typeof(RectTransform), typeof(Image));
        wpIcObj.transform.SetParent(wildPackAlertRect, false);
        RectTransform wpIcRect = wpIcObj.GetComponent<RectTransform>();
        wpIcRect.anchorMin = wpIcRect.anchorMax = wpIcRect.pivot = new Vector2(0f, 0.5f);
        wpIcRect.anchoredPosition = new Vector2(10f, 0f);
        wpIcRect.sizeDelta = new Vector2(22f, 22f);
        Image wpIcImg = wpIcObj.GetComponent<Image>();
        wpIcImg.sprite = LumiWorldUITheme.StatusLowSprite;
        wpIcImg.preserveAspect = true;
        wpIcImg.color = Color.white;
        wpIcImg.raycastTarget = false;

        TextMeshProUGUI wpTitle = CreateLabel(
            wildPackAlertRect,
            "Title",
            "Wild Pack disruption (-100%)",
            12.5f,
            new Color(0.56f, 0.14f, 0.10f, 1f),
            true,
            TextAlignmentOptions.MidlineLeft);
        SetTopLeft(wpTitle.rectTransform, new Vector2(38f, -4f), new Vector2(252f, 19f));

        wildPackAlertSubtitle = CreateLabel(
            wildPackAlertRect,
            "Subtitle",
            "Calm the Alpha creature to resume",
            11f,
            new Color(0.46f, 0.24f, 0.20f, 1f),
            false,
            TextAlignmentOptions.MidlineLeft);
        SetTopLeft(wildPackAlertSubtitle.rectTransform, new Vector2(38f, -22f), new Vector2(252f, 17f));

        Button wpLocateBtn = LumiWorldUITheme.CreatePillButton(
            wildPackAlertRect,
            "LocateAlphaBtn",
            "Locate",
            null,
            primary: false,
            fontSize: 11.5f,
            onClick: OnLocateWildAlphaClicked,
            out _,
            out _,
            out _,
            radius: 13);
        LumiWorldUITheme.SetPillButtonColors(
            wpLocateBtn,
            new Color(0.80f, 0.25f, 0.20f, 1f),
            Color.clear,
            Color.white,
            13);
        RectTransform wpBtnRect = wpLocateBtn.GetComponent<RectTransform>();
        wpBtnRect.anchorMin = wpBtnRect.anchorMax = wpBtnRect.pivot = new Vector2(1f, 0.5f);
        wpBtnRect.anchoredPosition = new Vector2(-8f, 0f);
        wpBtnRect.sizeDelta = new Vector2(74f, 26f);
        wpLocateBtn.gameObject.AddComponent<DialogButtonJuice>();
        wpObj.SetActive(false);

        // --- 2. RESIDENTS SECTION ---
        residentsHeaderText = CreateLabel(panelListRect, "ResidentsHeader", "Residents (0/2)", 15f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        residentsHeaderText.overflowMode = TextOverflowModes.Overflow;
        residentsHeaderRect = residentsHeaderText.rectTransform;
        SetTopLeft(residentsHeaderRect, new Vector2(16f, -80f), new Vector2(280f, 24f));

        GameObject resBoxObj = new GameObject("ResidentsContainer", typeof(RectTransform), typeof(Image));
        resBoxObj.transform.SetParent(panelListRect, false);
        creatureGridRoot = resBoxObj.GetComponent<RectTransform>();
        SetTopLeft(creatureGridRoot, new Vector2(16f, -106f), new Vector2(P05ResidentsWidth, P05ResidentsBaseHeight));

        Image resBoxBg = resBoxObj.GetComponent<Image>();
        resBoxBg.sprite = LumiWorldUITheme.SurfaceSprite;
        resBoxBg.type = Image.Type.Sliced;
        resBoxBg.color = LumiWorldUITheme.Surface;
        resBoxBg.raycastTarget = false;
        LumiWorldUITheme.AddSoftElevation(resBoxObj, 2.5f, 0.14f);

        // --- 3. PRODUCTION SECTION ---
        TextMeshProUGUI prodHdr = CreateLabel(panelListRect, "ProductionHeader", "Production", 15f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        prodHdr.overflowMode = TextOverflowModes.Overflow;
        productionHeaderRect = prodHdr.rectTransform;
        SetTopLeft(productionHeaderRect, new Vector2(16f, -252f), new Vector2(180f, 26f));

        // "[Refresh] Change resource" centered pill button aligned with Production header
        changeResourceBtn = LumiWorldUITheme.CreatePillButton(
            panelListRect,
            "ChangeResourceBtn",
            "Change resource",
            "Refresh",
            primary: false,
            fontSize: 12f,
            onClick: OnChangePrimaryResourceClicked,
            out _,
            out _,
            out _,
            radius: 14);
        changeResourceBtnRect = changeResourceBtn.GetComponent<RectTransform>();
        changeResourceBtnRect.anchorMin = changeResourceBtnRect.anchorMax = changeResourceBtnRect.pivot = new Vector2(1f, 1f);
        changeResourceBtnRect.anchoredPosition = new Vector2(-16f, -251f);
        changeResourceBtnRect.sizeDelta = new Vector2(156f, 28f);
        changeResourceBtn.gameObject.AddComponent<DialogButtonJuice>();

        // Production Slots Container (4 slots: 2 T1 + 2 T2)
        GameObject resSlotsObj = new GameObject("ResourceSlotsContainer", typeof(RectTransform));
        resSlotsObj.transform.SetParent(panelListRect, false);
        resourceSlotsRoot = resSlotsObj.GetComponent<RectTransform>();
        SetTopLeft(resourceSlotsRoot, new Vector2(16f, -286f), new Vector2(P05ResidentsWidth, 224f));

        // --- 4. BOTTOM PRIMARY CTA: "[G-24] Collect all (N)" ---
        GameObject hBarObj = new GameObject("CollectAllBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        hBarObj.transform.SetParent(panelListRect, false);
        RectTransform hbRect = hBarObj.GetComponent<RectTransform>();
        hbRect.anchorMin = hbRect.anchorMax = hbRect.pivot = new Vector2(0.5f, 0f);
        hbRect.anchoredPosition = new Vector2(0f, 16f);
        hbRect.sizeDelta = new Vector2(P05ResidentsWidth, 44f);

        Image hbImg = hBarObj.GetComponent<Image>();
        hbImg.sprite = LumiWorldUITheme.GetCapsuleSprite(42);
        hbImg.type = Image.Type.Sliced;
        hbImg.color = LumiWorldUITheme.Primary;
        LumiWorldUITheme.AddSoftElevation(hBarObj, 3f, 0.20f);

        harvestAllButton = hBarObj.GetComponent<Button>();
        harvestAllButton.targetGraphic = hbImg;
        harvestAllButton.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock hbColors = harvestAllButton.colors;
        hbColors.disabledColor = Color.white;
        harvestAllButton.colors = hbColors;
        harvestAllButton.onClick.AddListener(OnHarvestAllClicked);

        GameObject hbIcObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        hbIcObj.transform.SetParent(hbRect, false);
        RectTransform hbIcRect = hbIcObj.GetComponent<RectTransform>();
        hbIcRect.anchorMin = hbIcRect.anchorMax = hbIcRect.pivot = new Vector2(0.5f, 0.5f);
        hbIcRect.anchoredPosition = new Vector2(-72f, 0f);
        hbIcRect.sizeDelta = new Vector2(16f, 16f);
        harvestAllIconImg = hbIcObj.GetComponent<Image>();
        harvestAllIconImg.sprite = LumiWorldUITheme.Glyph("G-24");
        harvestAllIconImg.preserveAspect = true;
        harvestAllIconImg.color = Color.white;
        harvestAllIconImg.raycastTarget = false;

        harvestAllButtonText = CreateLabel(hbRect, "Label", "Collect all (0)", 14.5f, Color.white, true, TextAlignmentOptions.Center);
        harvestAllButtonText.overflowMode = TextOverflowModes.Overflow;
        EconomyHUD.Stretch(harvestAllButtonText.rectTransform);
        harvestAllButtonText.rectTransform.offsetMin = new Vector2(18f, 0f);
    }

    private void UpdatePanel1DynamicLayout(int residentCount, bool isDisrupted = false)
    {
        float alertY = isDisrupted ? P05WildAlertHeight : 0f;
        float extraY = residentCount >= 4 ? P05ResidentsExtraRowHeight : 0f;
        if (wildPackAlertRect != null)
        {
            wildPackAlertRect.gameObject.SetActive(isDisrupted);
        }
        if (panelListRect != null)
        {
            panelListRect.sizeDelta = new Vector2(P05PanelWidth, P05PanelBaseHeight + alertY + extraY);
        }
        if (residentsHeaderRect != null)
        {
            residentsHeaderRect.anchoredPosition = new Vector2(16f, -(80f + alertY));
        }
        if (creatureGridRoot != null)
        {
            creatureGridRoot.anchoredPosition = new Vector2(16f, -(106f + alertY));
            creatureGridRoot.sizeDelta = new Vector2(P05ResidentsWidth, P05ResidentsBaseHeight + extraY);
        }
        if (productionHeaderRect != null)
        {
            productionHeaderRect.anchoredPosition = new Vector2(16f, -(252f + alertY + extraY));
        }
        if (changeResourceBtnRect != null)
        {
            changeResourceBtnRect.anchoredPosition = new Vector2(-16f, -(250f + alertY + extraY));
        }
        if (resourceSlotsRoot != null)
        {
            resourceSlotsRoot.anchoredPosition = new Vector2(16f, -(286f + alertY + extraY));
        }
    }

    private void OnLocateWildAlphaClicked()
    {
        if (currentHabitat == null || WildPackIncidentManager.Instance == null) return;
        var inc = FindActiveIncidentForHabitat(currentHabitat.habitatId);
        if (inc == null) return;
        Vector3 focusPos = inc.AlphaObject != null
            ? inc.AlphaObject.transform.position
            : (inc.HostCluster != null ? inc.HostCluster.CenterPosition : Vector3.zero);
        WildPackIncidentManager.Instance.FocusCameraOnAlpha(focusPos);
        GameAudioManager.Instance?.PlayClick();
    }

    private static WildPackIncident FindActiveIncidentForHabitat(string habitatId)
    {
        if (string.IsNullOrEmpty(habitatId) || WildPackIncidentManager.Instance == null || WildPackIncidentManager.Instance.ActiveIncidents == null)
            return null;
        foreach (var inc in WildPackIncidentManager.Instance.ActiveIncidents)
        {
            if (inc == null || !inc.IsActive) continue;
            if (inc.HostCluster != null && string.Equals(inc.HostCluster.ClusterId, habitatId, StringComparison.OrdinalIgnoreCase))
                return inc;
            if (inc.SatelliteClusters != null)
            {
                foreach (var sat in inc.SatelliteClusters)
                {
                    if (sat != null && string.Equals(sat.ClusterId, habitatId, StringComparison.OrdinalIgnoreCase))
                        return inc;
                }
            }
        }
        return null;
    }

    private void BuildPanel2(Transform parent)
    {
        // P-06: Centered modal popup with dimmed backdrop (cleanly replaces left drawer + redundant Back button)
        detailPopupOverlay = new GameObject("P06_CreaturePopupOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
        detailPopupOverlay.transform.SetParent(parent, false);
        EconomyHUD.Stretch(detailPopupOverlay.GetComponent<RectTransform>());
        Image dimImg = detailPopupOverlay.GetComponent<Image>();
        dimImg.color = LumiWorldUITheme.Backdrop;
        dimImg.raycastTarget = true;
        detailPopupOverlay.AddComponent<ResourceUIInputBlocker>();
        Button dimBtn = detailPopupOverlay.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        dimBtn.onClick.AddListener(CloseDetailPanelOnly);

        var p2Bg = LumiWorldUITheme.CreateVectorSurface(
            detailPopupOverlay.transform,
            "P06_CreatureDetailPanel",
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            radius: 22f,
            borderThickness: 1.5f,
            shadowDepth: 6f,
            shadowAlpha: 0.24f,
            fullCapsule: false,
            raycastTarget: true);
        panelDetailRect = p2Bg.rectTransform;
        panelDetailRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelDetailRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelDetailRect.pivot = new Vector2(0.5f, 0.5f);
        panelDetailRect.anchoredPosition = Vector2.zero;
        panelDetailRect.sizeDelta = new Vector2(P06PanelWidth, P06PanelHeight);
        p2Bg.gameObject.AddComponent<ResourceUIInputBlocker>();

        float contentW = P06PanelWidth - 40f; // 336 du (20px margins left & right)

        // --- 1. HEADER: Creature Name (Ellipsis protected) + Subtitle + [Pencil] + [Close] ---
        creatureNameText = LumiWorldUITheme.CreateLabel(panelDetailRect, "CreatureName", "Petaluff", 21f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        creatureNameText.enableAutoSizing = true;
        creatureNameText.fontSizeMin = 15f;
        creatureNameText.fontSizeMax = 21.5f;
        creatureNameText.overflowMode = TextOverflowModes.Ellipsis;
        // Rộng 182 để chừa chỗ cho nút Return ở góc phải
        SetTopLeft(creatureNameText.rectTransform, new Vector2(20f, -12f), new Vector2(182f, 24f));

        Button nameClickBtn = creatureNameText.gameObject.AddComponent<Button>();
        nameClickBtn.transition = Selectable.Transition.None;
        nameClickBtn.onClick.AddListener(OnRenameClicked);

        creatureMetaText = LumiWorldUITheme.CreateLabel(panelDetailRect, "CreatureMeta", "Bloomfield · Primary", 11.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        creatureMetaText.fontStyle = FontStyles.Normal;
        SetTopLeft(creatureMetaText.rectTransform, new Vector2(20f, -35f), new Vector2(182f, 16f));

        var ebBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "EditBtn",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 15f,
            borderThickness: 1.3f,
            shadowDepth: 1.5f,
            shadowAlpha: 0.12f,
            fullCapsule: true,
            raycastTarget: true);
        RectTransform ebRect = ebBg.rectTransform;
        ebRect.anchorMin = ebRect.anchorMax = ebRect.pivot = new Vector2(1f, 1f);
        ebRect.anchoredPosition = new Vector2(-56f, -16f);
        ebRect.sizeDelta = new Vector2(30f, 30f);

        GameObject ebIcObj = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
        ebIcObj.transform.SetParent(ebRect, false);
        RectTransform ebIcRect = ebIcObj.GetComponent<RectTransform>();
        ebIcRect.anchorMin = ebIcRect.anchorMax = ebIcRect.pivot = new Vector2(0.5f, 0.5f);
        ebIcRect.sizeDelta = new Vector2(14f, 14f);
        Image ebIcImg = ebIcObj.GetComponent<Image>();
        ebIcImg.sprite = LumiWorldUITheme.Glyph("Pencil");
        ebIcImg.preserveAspect = true;
        ebIcImg.color = LumiWorldUITheme.Text;
        ebIcImg.raycastTarget = false;

        renameButton = ebBg.gameObject.AddComponent<Button>();
        renameButton.targetGraphic = ebBg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(renameButton);
        renameButton.onClick.AddListener(OnRenameClicked);
        ebBg.gameObject.AddComponent<DialogButtonJuice>();

        // Nút đưa con thú về bộ bài (giữ nguyên chỉ số và thức ăn), đứng trái nút đổi tên
        var rtBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "ReturnToDeckBtn",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 15f,
            borderThickness: 1.3f,
            shadowDepth: 1.5f,
            shadowAlpha: 0.12f,
            fullCapsule: true,
            raycastTarget: true);
        RectTransform rtRect = rtBg.rectTransform;
        rtRect.anchorMin = rtRect.anchorMax = rtRect.pivot = new Vector2(1f, 1f);
        rtRect.anchoredPosition = new Vector2(-94f, -16f);
        rtRect.sizeDelta = new Vector2(74f, 30f);

        TextMeshProUGUI rtLabel = LumiWorldUITheme.CreateLabel(rtRect, "Label", "Return", 12f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.StretchHorizontal(rtLabel.rectTransform, 4f);
        rtLabel.raycastTarget = false;

        returnToDeckButton = rtBg.gameObject.AddComponent<Button>();
        returnToDeckButton.targetGraphic = rtBg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(returnToDeckButton);
        returnToDeckButton.onClick.AddListener(OnReturnToDeckClicked);
        rtBg.gameObject.AddComponent<DialogButtonJuice>();

        CreateCloseButton(panelDetailRect, new Vector2(-18f, -16f), CloseDetailPanelOnly, 30f);

        // --- 2. CREATURE PORTRAIT STAGE (336 x 124) ---
        var stageBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "CreatureDisplayStage",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 16f,
            borderThickness: 1.2f,
            shadowDepth: 2.5f,
            shadowAlpha: 0.12f,
            fullCapsule: false,
            raycastTarget: false);
        RectTransform mRect = stageBg.rectTransform;
        SetTopLeft(mRect, new Vector2(20f, -58f), new Vector2(contentW, 124f));

        GameObject artObj = new GameObject("CreatureArtwork", typeof(RectTransform), typeof(Image));
        artObj.transform.SetParent(stageBg.transform, false);
        RectTransform artRect = artObj.GetComponent<RectTransform>();
        artRect.anchorMin = Vector2.zero;
        artRect.anchorMax = Vector2.one;
        artRect.offsetMin = new Vector2(14f, 10f);
        artRect.offsetMax = new Vector2(-14f, -10f);
        creatureArtImg = artObj.GetComponent<Image>();
        creatureArtImg.preserveAspect = true;
        creatureArtImg.raycastTarget = false;

        // --- 3A. PRIMARY IDENTITY BAND: Status Pill (left) + Clickable Rank Pill (right) ---
        statusBadgeGraphic = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "StatusBadge",
            new Color(0.90f, 0.94f, 0.88f, 1f),
            new Color(0.50f, 0.64f, 0.43f, 1f),
            radius: 14f,
            borderThickness: 1.3f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: true);
        SetTopLeft(statusBadgeGraphic.rectTransform, new Vector2(20f, -192f), new Vector2(100f, 28f));

        statusBadgeText = LumiWorldUITheme.CreateLabel(statusBadgeGraphic.transform, "Label", "Healthy", 12f, new Color(0.16f, 0.33f, 0.11f, 1f), headingFont: true, align: TextAlignmentOptions.Center);
        EconomyHUD.Stretch(statusBadgeText.rectTransform);
        statusBadgeText.rectTransform.offsetMin = new Vector2(10f, 0f);
        statusBadgeText.rectTransform.offsetMax = new Vector2(-10f, 0f);

        rankPillGraphic = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "RankPillBtn",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 14f,
            borderThickness: 1.4f,
            shadowDepth: 2f,
            shadowAlpha: 0.12f,
            fullCapsule: true,
            raycastTarget: true);
        RectTransform rpRect = rankPillGraphic.rectTransform;
        rpRect.anchorMin = rpRect.anchorMax = rpRect.pivot = new Vector2(1f, 1f);
        rpRect.anchoredPosition = new Vector2(-20f, -192f);
        rpRect.sizeDelta = new Vector2(100f, 28f);

        GameObject rpInner = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rpInner.transform.SetParent(rpRect, false);
        EconomyHUD.Stretch(rpInner.GetComponent<RectTransform>());
        var rpHlg = rpInner.GetComponent<HorizontalLayoutGroup>();
        rpHlg.padding = new RectOffset(11, 9, 0, 0);
        rpHlg.childAlignment = TextAnchor.MiddleCenter;
        rpHlg.spacing = 5f;
        rpHlg.childControlWidth = true;
        rpHlg.childControlHeight = false;
        rpHlg.childForceExpandWidth = false;
        rpHlg.childForceExpandHeight = false;

        rankPillText = LumiWorldUITheme.CreateLabel(rpInner.transform, "RankLabel", "Rank I", 12f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.Midline);
        rankPillText.rectTransform.sizeDelta = new Vector2(0f, 20f);

        GameObject chvSlot = new GameObject("ChevronSlot", typeof(RectTransform), typeof(LayoutElement));
        chvSlot.transform.SetParent(rpInner.transform, false);
        var chvSlotRt = chvSlot.GetComponent<RectTransform>();
        chvSlotRt.sizeDelta = new Vector2(9f, 20f);
        var chvLe = chvSlot.GetComponent<LayoutElement>();
        chvLe.preferredWidth = 9f;
        chvLe.preferredHeight = 20f;

        GameObject chvObj = new GameObject("Chevron", typeof(RectTransform), typeof(Image));
        chvObj.transform.SetParent(chvSlot.transform, false);
        var chvRt = chvObj.GetComponent<RectTransform>();
        chvRt.anchorMin = chvRt.anchorMax = chvRt.pivot = new Vector2(0.5f, 0.5f);
        chvRt.anchoredPosition = new Vector2(0f, -0.5f);
        chvRt.sizeDelta = new Vector2(9f, 9f);
        chvRt.localRotation = Quaternion.Euler(0f, 0f, 90f);
        rankPillChevronImg = chvObj.GetComponent<Image>();
        rankPillChevronImg.sprite = LumiWorldUITheme.Glyph("ChevronDown");
        rankPillChevronImg.preserveAspect = true;
        rankPillChevronImg.color = LumiWorldUITheme.Muted;
        rankPillChevronImg.raycastTarget = false;

        rankPillButton = rankPillGraphic.gameObject.AddComponent<Button>();
        rankPillButton.targetGraphic = rankPillGraphic;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(rankPillButton);
        rankPillButton.onClick.AddListener(ToggleRankPopover);
        rankPillGraphic.gameObject.AddComponent<DialogButtonJuice>();

        // --- 3B. GROUPED TRAITS & ACTIVE EFFECTS CARD (Dynamic wrapped chips + hover tooltip) ---
        var traitsCardBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "TraitsEffectsCard",
            LumiWorldUITheme.Well,
            LumiWorldUITheme.Edge,
            radius: 14f,
            borderThickness: 1.2f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: false,
            raycastTarget: false);
        traitsCardRect = traitsCardBg.rectTransform;
        SetTopLeft(traitsCardRect, new Vector2(20f, -228f), new Vector2(contentW, 64f));

        TextMeshProUGUI teHdr = LumiWorldUITheme.CreateLabel(traitsCardRect, "Header", "Traits & Effects", 11.5f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(teHdr.rectTransform, new Vector2(12f, -6f), new Vector2(160f, 16f));

        TextMeshProUGUI teHint = LumiWorldUITheme.CreateLabel(traitsCardRect, "Hint", "Hover for info", 10.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineRight);
        SetTopLeft(teHint.rectTransform, new Vector2(contentW - 152f, -6f), new Vector2(140f, 16f));

        GameObject badgesRootObj = new GameObject("TraitsFlowRoot", typeof(RectTransform));
        badgesRootObj.transform.SetParent(traitsCardRect, false);
        traitsFlowRoot = badgesRootObj.GetComponent<RectTransform>();
        SetTopLeft(traitsFlowRoot, new Vector2(12f, -27f), new Vector2(contentW - 24f, 26f));

        traitsEmptyText = LumiWorldUITheme.CreateLabel(traitsFlowRoot, "EmptyText", "No active traits or effects", 11.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        EconomyHUD.Stretch(traitsEmptyText.rectTransform);
        traitsEmptyText.gameObject.SetActive(false);

        // --- 4. FULLNESS CARD (336 x 56) ---
        var fcBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "FullnessCard",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 16f,
            borderThickness: 1.2f,
            shadowDepth: 2f,
            shadowAlpha: 0.10f,
            fullCapsule: false,
            raycastTarget: false);
        fullnessCardRect = fcBg.rectTransform;
        SetTopLeft(fullnessCardRect, new Vector2(20f, -300f), new Vector2(contentW, 56f));

        TextMeshProUGUI fullTitle = LumiWorldUITheme.CreateLabel(fullnessCardRect, "FullnessLabel", "Fullness", 14f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(fullTitle.rectTransform, new Vector2(14f, -8f), new Vector2(140f, 20f));

        hungerProgressLabel = LumiWorldUITheme.CreateLabel(fullnessCardRect, "FullnessValue", "50 / 100", 14f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineRight);
        SetTopLeft(hungerProgressLabel.rectTransform, new Vector2(168f, -8f), new Vector2(contentW - 182f, 20f));

        GameObject barTrack = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image), typeof(Mask));
        barTrack.transform.SetParent(fullnessCardRect, false);
        RectTransform btRect = barTrack.GetComponent<RectTransform>();
        SetTopLeft(btRect, new Vector2(14f, -35f), new Vector2(contentW - 28f, 10f));
        Image btImg = barTrack.GetComponent<Image>();
        btImg.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        btImg.type = Image.Type.Sliced;
        btImg.color = LumiWorldUITheme.Inset;
        Mask btMask = barTrack.GetComponent<Mask>();
        btMask.showMaskGraphic = true;

        GameObject barFill = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        barFill.transform.SetParent(btRect, false);
        EconomyHUD.Stretch(barFill.GetComponent<RectTransform>());
        hungerFillImg = barFill.GetComponent<Image>();
        hungerFillImg.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        hungerFillImg.type = Image.Type.Filled;
        hungerFillImg.fillMethod = Image.FillMethod.Horizontal;
        hungerFillImg.fillOrigin = 0;
        hungerFillImg.fillAmount = 0.5f;
        hungerFillImg.color = LumiWorldUITheme.Success;

        // --- 5. COMPACT FOOD SELECTOR CARD (Tap to open full Food Picker popup, matching P-07 Assign Food) ---
        TextMeshProUGUI foodHdr = LumiWorldUITheme.CreateLabel(panelDetailRect, "FoodHeader", "Feeding", 14.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        foodHeaderRect = foodHdr.rectTransform;
        SetTopLeft(foodHeaderRect, new Vector2(20f, -366f), new Vector2(96f, 20f));

        foodPrefSummaryText = LumiWorldUITheme.CreateLabel(panelDetailRect, "FoodPrefSummary", "", 12f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineRight);
        foodPrefSummaryRect = foodPrefSummaryText.rectTransform;
        SetTopLeft(foodPrefSummaryRect, new Vector2(120f, -366f), new Vector2(contentW - 100f, 20f));

        var foodCardBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "SelectedFoodCardBtn",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 16f,
            borderThickness: 1.3f,
            shadowDepth: 2f,
            shadowAlpha: 0.12f,
            fullCapsule: false,
            raycastTarget: true);
        foodSelectorRect = foodCardBg.rectTransform;
        SetTopLeft(foodSelectorRect, new Vector2(20f, -390f), new Vector2(contentW, 62f));

        foodSelectorBtn = foodCardBg.gameObject.AddComponent<Button>();
        foodSelectorBtn.targetGraphic = foodCardBg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(foodSelectorBtn);
        foodSelectorBtn.onClick.AddListener(OpenFoodPickerModal);
        foodCardBg.gameObject.AddComponent<DialogButtonJuice>();

        var fIconBox = LumiWorldUITheme.CreateVectorSurface(
            foodSelectorRect,
            "IconBox",
            LumiWorldUITheme.Slot,
            LumiWorldUITheme.Edge,
            radius: 12f,
            borderThickness: 1f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: false,
            raycastTarget: false);
        SetTopLeft(fIconBox.rectTransform, new Vector2(10f, -10f), new Vector2(42f, 42f));

        GameObject fIcObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        fIcObj.transform.SetParent(fIconBox.transform, false);
        LumiWorldUITheme.Stretch(fIcObj.GetComponent<RectTransform>(), 4f);
        foodSelectorIconImg = fIcObj.GetComponent<Image>();
        foodSelectorIconImg.preserveAspect = true;
        foodSelectorIconImg.raycastTarget = false;

        // Width strictly bounded (134px: x=60..194) so long names Ellipsis cleanly clear of badge (x=206..300)
        foodSelectorNameText = LumiWorldUITheme.CreateLabel(foodSelectorRect, "FoodName", "Raspberries", 14f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(foodSelectorNameText.rectTransform, new Vector2(60f, -11f), new Vector2(138f, 20f));

        foodSelectorSubText = LumiWorldUITheme.CreateLabel(foodSelectorRect, "FoodSub", "Tap to choose food", 11.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        foodSelectorSubText.fontStyle = FontStyles.Normal;
        SetTopLeft(foodSelectorSubText.rectTransform, new Vector2(60f, -33f), new Vector2(138f, 18f));

        foodSelectorPrefBg = LumiWorldUITheme.CreateVectorSurface(
            foodSelectorRect,
            "PrefBadge",
            new Color(0.90f, 0.94f, 0.88f, 1f),
            new Color(0.50f, 0.64f, 0.43f, 1f),
            radius: 12f,
            borderThickness: 1.2f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);
        RectTransform spbRt = foodSelectorPrefBg.rectTransform;
        spbRt.anchorMin = spbRt.anchorMax = spbRt.pivot = new Vector2(1f, 0.5f);
        spbRt.anchoredPosition = new Vector2(-28f, 0f);
        spbRt.sizeDelta = new Vector2(96f, 24f);

        foodSelectorPrefText = LumiWorldUITheme.CreateLabel(spbRt, "Label", "Favorite · 2×", 10.8f, new Color(0.16f, 0.33f, 0.11f, 1f), headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.StretchHorizontal(foodSelectorPrefText.rectTransform, 4f);

        GameObject fChvObj = new GameObject("OpenChevron", typeof(RectTransform), typeof(Image));
        fChvObj.transform.SetParent(foodSelectorRect, false);
        RectTransform fChvRt = fChvObj.GetComponent<RectTransform>();
        fChvRt.anchorMin = fChvRt.anchorMax = fChvRt.pivot = new Vector2(1f, 0.5f);
        fChvRt.anchoredPosition = new Vector2(-11f, 0f);
        fChvRt.sizeDelta = new Vector2(11f, 11f);
        fChvRt.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Image fChvImg = fChvObj.GetComponent<Image>();
        fChvImg.sprite = LumiWorldUITheme.Glyph("ChevronDown");
        fChvImg.preserveAspect = true;
        fChvImg.color = LumiWorldUITheme.Muted;
        fChvImg.raycastTarget = false;

        // --- 6. FLOATING TOAST NOTIFICATION ---
        feedbackNotifyBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "FeedbackToast",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 14f,
            borderThickness: 1.4f,
            shadowDepth: 3f,
            shadowAlpha: 0.16f,
            fullCapsule: true,
            raycastTarget: false);
        RectTransform fbRect = feedbackNotifyBg.rectTransform;
        fbRect.anchorMin = fbRect.anchorMax = fbRect.pivot = new Vector2(0.5f, 0f);
        fbRect.anchoredPosition = new Vector2(0f, 66f);
        fbRect.sizeDelta = new Vector2(contentW, 28f);

        feedbackNotifyText = LumiWorldUITheme.CreateLabel(fbRect, "FeedbackText", "", 12f, LumiWorldUITheme.Success, headingFont: true, align: TextAlignmentOptions.Center);
        feedbackNotifyText.rectTransform.anchorMin = Vector2.zero;
        feedbackNotifyText.rectTransform.anchorMax = Vector2.one;
        feedbackNotifyText.rectTransform.offsetMin = new Vector2(10f, 0f);
        feedbackNotifyText.rectTransform.offsetMax = new Vector2(-10f, 0f);
        feedbackNotifyBg.gameObject.SetActive(false);

        // --- 7. SIDE-BY-SIDE FEED (G-22) & TREAT (G-23) VECTOR CAPSULE BUTTONS ---
        feedButton = CreateActionPillButton(
            panelDetailRect,
            "FeedBtn",
            new Vector2(-87f, 16f),
            new Vector2(162f, 44f),
            isPrimary: true,
            glyphCode: "G-22",
            label: "Feed",
            out feedButtonText);
        feedButton.onClick.AddListener(OnFeedClicked);

        medicineButton = CreateActionPillButton(
            panelDetailRect,
            "TreatBtn",
            new Vector2(87f, 16f),
            new Vector2(162f, 44f),
            isPrimary: false,
            glyphCode: "G-23",
            label: "Treat",
            out medicineButtonText);
        medicineButton.onClick.AddListener(OnMedicineClicked);

        // --- 8. RANK POPOVER & RENAME MODAL & FOOD PICKER MODAL & HOVER TOOLTIP ---
        BuildRankPopover(panelDetailRect);

        BuildRenameModal(panelDetailRect);

        BuildFoodPickerModal(detailPopupOverlay.transform);

        BuildBadgeTooltip(detailPopupOverlay.transform);

        detailPopupOverlay.SetActive(false);
    }

    private void BuildRankPopover(RectTransform parent)
    {
        rankPopoverObj = new GameObject("RankPopover", typeof(RectTransform), typeof(Image), typeof(Button));
        rankPopoverObj.transform.SetParent(parent, false);
        RectTransform overlayRect = rankPopoverObj.GetComponent<RectTransform>();
        EconomyHUD.Stretch(overlayRect);

        Image overlayImg = rankPopoverObj.GetComponent<Image>();
        overlayImg.color = new Color(0.14f, 0.12f, 0.10f, 0.24f);
        overlayImg.raycastTarget = true;

        Button dismissBtn = rankPopoverObj.GetComponent<Button>();
        dismissBtn.transition = Selectable.Transition.None;
        dismissBtn.onClick.AddListener(CloseRankPopover);

        GameObject cardObj = new GameObject("PopoverCard", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(rankPopoverObj.transform, false);
        RectTransform cardRect = cardObj.GetComponent<RectTransform>();
        cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = Vector2.zero;
        cardRect.sizeDelta = new Vector2(260f, 148f);

        Image cardBg = cardObj.GetComponent<Image>();
        cardBg.sprite = LumiWorldUITheme.SurfaceSprite;
        cardBg.type = Image.Type.Sliced;
        cardBg.color = LumiWorldUITheme.Surface;
        cardBg.raycastTarget = true;
        cardObj.AddComponent<ResourceUIInputBlocker>();
        LumiWorldUITheme.AddSoftElevation(cardObj, 5f, 0.24f);

        rankPopoverTitleText = LumiWorldUITheme.CreateLabel(cardRect, "Title", "Rank I", 15f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        rankPopoverTitleText.overflowMode = TextOverflowModes.Overflow;
        SetTopLeft(rankPopoverTitleText.rectTransform, new Vector2(16f, -12f), new Vector2(160f, 24f));

        CreateCloseButton(cardRect, new Vector2(-12f, -12f), CloseRankPopover, 26f);

        rankPopoverCareText = LumiWorldUITheme.CreateLabel(cardRect, "CareLabel", "Care progress: 100 / 100", 12.5f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(rankPopoverCareText.rectTransform, new Vector2(16f, -44f), new Vector2(228f, 18f));

        GameObject careTrack = new GameObject("CareTrack", typeof(RectTransform), typeof(Image));
        careTrack.transform.SetParent(cardRect, false);
        RectTransform ctRect = careTrack.GetComponent<RectTransform>();
        SetTopLeft(ctRect, new Vector2(16f, -68f), new Vector2(228f, 10f));
        Image ctImg = careTrack.GetComponent<Image>();
        ctImg.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        ctImg.type = Image.Type.Sliced;
        ctImg.color = LumiWorldUITheme.Inset;

        GameObject careFill = new GameObject("CareFill", typeof(RectTransform), typeof(Image));
        careFill.transform.SetParent(ctRect, false);
        RectTransform cfRect = careFill.GetComponent<RectTransform>();
        EconomyHUD.Stretch(cfRect);
        rankPopoverCareFill = careFill.GetComponent<Image>();
        rankPopoverCareFill.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        rankPopoverCareFill.type = Image.Type.Filled;
        rankPopoverCareFill.fillMethod = Image.FillMethod.Horizontal;
        rankPopoverCareFill.fillOrigin = 0;
        rankPopoverCareFill.fillAmount = 1f;
        rankPopoverCareFill.color = LumiWorldUITheme.Success;

        rankUpButton = LumiWorldUITheme.CreatePillButton(
            cardRect,
            "RankUpBtn",
            "Rank Up",
            null,
            primary: true,
            fontSize: 13.5f,
            onClick: OnRankUpClicked,
            out _,
            out _,
            out rankUpButtonText,
            radius: 19);
        RectTransform rbRect = rankUpButton.GetComponent<RectTransform>();
        rbRect.anchorMin = rbRect.anchorMax = rbRect.pivot = new Vector2(0.5f, 0f);
        rbRect.anchoredPosition = new Vector2(0f, 14f);
        rbRect.sizeDelta = new Vector2(228f, 38f);
        rankUpButton.gameObject.AddComponent<DialogButtonJuice>();

        rankPopoverObj.SetActive(false);
    }

    private void ToggleRankPopover()
    {
        if (rankPopoverObj == null) return;
        bool next = !rankPopoverObj.activeSelf;
        rankPopoverObj.SetActive(next);
        if (next)
        {
            rankPopoverObj.transform.SetAsLastSibling();
            RefreshPanel2(false);
        }
        GameAudioManager.Instance?.PlayClick();
    }

    private void CloseRankPopover()
    {
        if (rankPopoverObj != null && rankPopoverObj.activeSelf)
        {
            rankPopoverObj.SetActive(false);
        }
    }

    private Button CreateActionPillButton(
        Transform parent,
        string name,
        Vector2 bottomPos,
        Vector2 size,
        bool isPrimary,
        string glyphCode,
        string label,
        out TextMeshProUGUI labelTmp)
    {
        Button btn = LumiWorldUITheme.CreateVectorPillButton(
            parent,
            name,
            label,
            glyphCode,
            primary: isPrimary,
            fontSize: 14f,
            onClick: null,
            out _,
            out _,
            out labelTmp,
            radius: Mathf.Round(size.y * 0.5f),
            fullCapsule: true);

        RectTransform rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = bottomPos;
        rt.sizeDelta = size;
        if (!isPrimary)
        {
            LumiWorldUITheme.SetVectorPillButtonColors(btn, LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, LumiWorldUITheme.Text, 1.4f);
        }
        btn.gameObject.AddComponent<DialogButtonJuice>();
        return btn;
    }

    private static Button CreateCloseButton(Transform parent, Vector2 topRightPos, Action onClick, float size = 34f)
    {
        GameObject closeBtnObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        closeBtnObj.transform.SetParent(parent, false);
        RectTransform closeRect = closeBtnObj.GetComponent<RectTransform>();
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
        closeRect.anchoredPosition = topRightPos;
        closeRect.sizeDelta = new Vector2(size, size);

        Image closeBg = closeBtnObj.GetComponent<Image>();
        closeBg.sprite = LumiWorldUITheme.GetCapsuleSprite(Mathf.RoundToInt(size));
        closeBg.type = Image.Type.Sliced;
        closeBg.color = LumiWorldUITheme.Inset;

        GameObject icObj = new GameObject("X", typeof(RectTransform), typeof(Image));
        icObj.transform.SetParent(closeRect, false);
        RectTransform icRect = icObj.GetComponent<RectTransform>();
        icRect.anchorMin = icRect.anchorMax = icRect.pivot = new Vector2(0.5f, 0.5f);
        icRect.sizeDelta = new Vector2(size * 0.45f, size * 0.45f);
        Image icImg = icObj.GetComponent<Image>();
        icImg.sprite = LumiWorldUITheme.Glyph("Close");
        icImg.preserveAspect = true;
        icImg.color = LumiWorldUITheme.Text;
        icImg.raycastTarget = false;

        Button btn = closeBtnObj.GetComponent<Button>();
        btn.targetGraphic = closeBg;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => onClick?.Invoke());
        return btn;
    }

    private static TextMeshProUGUI CreateLabel(Transform parent, string name, string text, float size, Color color, bool bold, TextAlignmentOptions align)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
        tmp.font = LumiWorldUITheme.Body;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.color = color;
        tmp.alignment = align;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void SetTopLeft(RectTransform rect, Vector2 pos, Vector2 size)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
    }

    private void PlayCloseWithAnimation(RectTransform btnRect, Action closeAction)
    {
        StartCoroutine(AnimateButtonPunch(btnRect, closeAction));
    }

    private IEnumerator AnimateButtonPunch(RectTransform targetRect, Action onComplete = null)
    {
        if (targetRect == null)
        {
            onComplete?.Invoke();
            yield break;
        }

        Vector3 originalScale = targetRect.localScale;
        float halfDuration = 0.07f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / halfDuration;
            targetRect.localScale = Vector3.Lerp(originalScale, originalScale * 0.94f, t);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / halfDuration;
            targetRect.localScale = Vector3.Lerp(originalScale * 0.94f, originalScale, t);
            yield return null;
        }

        targetRect.localScale = originalScale;
        onComplete?.Invoke();
    }

    private void BuildRenameModal(Transform parent)
    {
        renameModal = new GameObject("RenameModal", typeof(RectTransform), typeof(Image), typeof(Button));
        renameModal.transform.SetParent(parent, false);
        RectTransform modalRect = renameModal.GetComponent<RectTransform>();
        EconomyHUD.Stretch(modalRect);

        Image modalBg = renameModal.GetComponent<Image>();
        modalBg.color = LumiWorldUITheme.Backdrop;
        modalBg.raycastTarget = true;

        Button modalDimmerBtn = renameModal.GetComponent<Button>();
        modalDimmerBtn.transition = Selectable.Transition.None;
        modalDimmerBtn.onClick.AddListener(CloseRenameModal);

        GameObject boxObj = new GameObject("DialogBox", typeof(RectTransform), typeof(Image));
        boxObj.transform.SetParent(renameModal.transform, false);
        RectTransform boxRect = boxObj.GetComponent<RectTransform>();
        boxRect.anchorMin = boxRect.anchorMax = boxRect.pivot = new Vector2(0.5f, 0.5f);
        boxRect.anchoredPosition = new Vector2(0f, 12f);
        boxRect.sizeDelta = new Vector2(296f, 182f);

        Image boxBg = boxObj.GetComponent<Image>();
        boxBg.sprite = LumiWorldUITheme.WindowSprite;
        boxBg.type = Image.Type.Sliced;
        boxBg.color = LumiWorldUITheme.Window;
        boxObj.AddComponent<ResourceUIInputBlocker>();
        LumiWorldUITheme.AddSoftElevation(boxObj, 5f, 0.24f);

        TextMeshProUGUI titleTmp = LumiWorldUITheme.CreateLabel(boxRect, "Title", "Rename creature", 16f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.Center);
        SetTopLeft(titleTmp.rectTransform, new Vector2(16f, -16f), new Vector2(264f, 24f));

        TextMeshProUGUI descTmp = LumiWorldUITheme.CreateLabel(boxRect, "Desc", "Enter creature nickname:", 12.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.Center);
        descTmp.fontStyle = FontStyles.Normal;
        SetTopLeft(descTmp.rectTransform, new Vector2(16f, -42f), new Vector2(264f, 18f));

        Image inBg = LumiWorldUITheme.CreateRoundedSurface(boxRect, "InputField", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, 12, 1.4f, 0f, 0f, raycastTarget: true);
        RectTransform inRect = inBg.rectTransform;
        SetTopLeft(inRect, new Vector2(18f, -68f), new Vector2(260f, 40f));

        GameObject textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        textArea.transform.SetParent(inRect, false);
        RectTransform taRect = textArea.GetComponent<RectTransform>();
        LumiWorldUITheme.Stretch(taRect, 4f);

        TextMeshProUGUI phComp = LumiWorldUITheme.CreateLabel(taRect, "Placeholder", "Enter new name...", 13.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        phComp.fontStyle = FontStyles.Normal;
        EconomyHUD.Stretch(phComp.rectTransform);

        TextMeshProUGUI valComp = LumiWorldUITheme.CreateLabel(taRect, "Text", "", 14.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        EconomyHUD.Stretch(valComp.rectTransform);

        renameInputField = inBg.gameObject.AddComponent<TMP_InputField>();
        renameInputField.textViewport = taRect;
        renameInputField.textComponent = valComp;
        renameInputField.placeholder = phComp;
        renameInputField.characterLimit = 20;
        LumiWorldUITheme.StyleInputField(renameInputField, inBg, radius: 12, normalFill: LumiWorldUITheme.Surface, focusBorder: LumiWorldUITheme.Primary, textSize: 14.5f);

        // Unified Cancel & Save capsule buttons matching AutoFeedUI
        Button cancelBtn = LumiWorldUITheme.CreatePillButton(
            boxRect, "CancelBtn", "Cancel", null, primary: false, fontSize: 13.5f, onClick: CloseRenameModal, out _, out _, out _, radius: 19);
        cancelBtn.gameObject.AddComponent<DialogButtonJuice>();
        RectTransform cbRect = cancelBtn.GetComponent<RectTransform>();
        cbRect.anchorMin = cbRect.anchorMax = cbRect.pivot = new Vector2(0f, 0f);
        cbRect.anchoredPosition = new Vector2(18f, 16f);
        cbRect.sizeDelta = new Vector2(124f, 38f);

        Button confirmBtn = LumiWorldUITheme.CreatePillButton(
            boxRect, "ConfirmBtn", "Save", null, primary: true, fontSize: 13.5f, onClick: OnConfirmRename, out _, out _, out _, radius: 19);
        confirmBtn.gameObject.AddComponent<DialogButtonJuice>();
        RectTransform cfbRect = confirmBtn.GetComponent<RectTransform>();
        cfbRect.anchorMin = cfbRect.anchorMax = cfbRect.pivot = new Vector2(1f, 0f);
        cfbRect.anchoredPosition = new Vector2(-18f, 16f);
        cfbRect.sizeDelta = new Vector2(124f, 38f);

        renameModal.SetActive(false);
    }

    #endregion

    #region Data Refresh

    private float nextResourceRefresh;
    private string lastPanelStructureKey;

    private void Update()
    {
        if (!IsOpen) return;
        SyncPanelsStageScale();
        if (currentHabitat == null) return;
        if (Time.unscaledTime >= nextResourceRefresh)
        {
            nextResourceRefresh = Time.unscaledTime + 1f;
            RefreshResourceProductionSlots();
            if (detailPopupOverlay != null && detailPopupOverlay.activeSelf)
                RefreshPanel2(false);
        }
    }

    private void RefreshResourceProductionSlots()
    {
        if (currentHabitat == null || resourceSlotsRoot == null) return;
        var runtime = ResourceProductionRuntime.Instance;
        ResourceUIHabitat habModel = null;
        if (runtime != null && runtime.HabitatManager != null && runtime.HabitatManager.Catalog != null)
        {
            var liveHabitat = runtime.HabitatManager.FindHabitat(currentHabitat.habitatId);
            if (liveHabitat == null || !liveHabitat.IsFormedBiome)
            {
                ClosePanels();
                return;
            }
            if (liveHabitat != currentHabitat)
            {
                RefreshCurrentHabitat();
                return;
            }
            var prodState = runtime.FindState(currentHabitat.habitatId);
            habModel = ResourceInventoryUIPresentation.Habitat(currentHabitat, prodState, runtime.HabitatManager.Catalog, runtime.Settings);
        }

        if (habModel != null && habModel.structureKey != lastPanelStructureKey)
        {
            RefreshPanel1();
            return;
        }

        long totalPending = 0;
        if (habModel != null && habModel.buffers != null)
        {
            foreach (var b in habModel.buffers)
            {
                if (b != null) totalPending += b.amount;
            }
        }

        UpdateCollectAllButtonState(totalPending);
    }

    private void UpdateCollectAllButtonState(long totalPending)
    {
        if (harvestAllButton == null || harvestAllButtonText == null) return;
        bool active = totalPending > 0;
        harvestAllButton.interactable = active;
        harvestAllButton.image.color = active
            ? LumiWorldUITheme.Primary
            : new Color(0.62f, 0.59f, 0.55f, 1f);
        harvestAllButtonText.color = Color.white;
        if (harvestAllIconImg != null) harvestAllIconImg.color = Color.white;
        harvestAllButtonText.text = $"Collect all ({totalPending})";
    }

    public void RefreshCurrentHabitat()
    {
        if (currentHabitat == null) return;
        var runtime = ResourceProductionRuntime.Instance;
        if (runtime != null && runtime.HabitatManager != null)
        {
            foreach (var h in runtime.HabitatManager.Habitats)
            {
                if (h != null && h.habitatId == currentHabitat.habitatId)
                {
                    currentHabitat = h;
                    if (currentSelectedResident != null && h.residents != null)
                    {
                        string residentId = currentSelectedResident.individualId;
                        var liveResident = h.residents.Find(r => r != null && r.individualId == residentId);
                        if (liveResident != null) currentSelectedResident = liveResident;
                    }
                    break;
                }
            }
        }
        RefreshPanel1();
        if (currentSelectedResident != null)
        {
            RefreshPanel2(false);
        }
    }

    private void OnHarvestAllClicked()
    {
        if (currentHabitat == null) return;
        var runtime = ResourceProductionRuntime.Instance;
        if (runtime != null)
        {
            runtime.CollectHabitat(currentHabitat.habitatId);
            RefreshCurrentHabitat();
        }
    }

    private void OnChangePrimaryResourceClicked()
    {
        if (currentHabitat == null || ResourceInventoryUIController.Instance == null) return;
        ResourceInventoryUIController.Instance.OpenSelectorFor(currentHabitat.habitatId, ResourceTier.Tier1, 0);
    }

    private void RefreshPanel1()
    {
        if (currentHabitat == null) return;
        if (changeResourceBtn != null)
            changeResourceBtn.interactable = HabitatEligibilityService.IsSlotUnlocked(currentHabitat, ResourceTier.Tier1, 0);

        string affName = HabitatCreaturePanelStyle.GetAffinityDisplayName(currentHabitat.affinity);
        if (habitatNameText != null) habitatNameText.text = affName;

        if (biomeEmblemImg != null)
        {
            biomeEmblemImg.sprite = LumiWorldUITheme.BiomeEmblem(affName);
            biomeEmblemImg.color = biomeEmblemImg.sprite != null ? Color.white : Color.clear;
        }

        int hexCount = currentHabitat.HexCount;
        if (footprintGlyphImg != null)
        {
            footprintGlyphImg.sprite = LumiWorldUITheme.FootprintGlyph(hexCount);
        }
        if (footprintCountText != null)
        {
            footprintCountText.text = $"{hexCount} hex";
        }

        int currentResidents = currentHabitat.residents != null ? currentHabitat.residents.Count : 0;
        int maxCapacity = currentHabitat.CreatureCapacity;
        if (residentsHeaderText != null)
        {
            residentsHeaderText.text = $"Residents ({currentResidents}/{maxCapacity})";
        }

        // If selected resident was removed from habitat, close P-06 cleanly
        if (currentSelectedResident != null &&
            (currentHabitat.residents == null ||
             !currentHabitat.residents.Exists(r => r != null && r.individualId == currentSelectedResident.individualId)))
        {
            currentSelectedResident = null;
            currentSelectedAnimal = null;
            if (detailPopupOverlay != null) detailPopupOverlay.SetActive(false);
        }

        // --- 1. RENDER RESIDENTS WITH SYMMETRIC ROW CENTERING & EXPAND FOR 4-6 RESIDENTS ---
        bool isDisrupted = WildPackIncidentManager.Instance != null &&
                           WildPackIncidentManager.Instance.IsHabitatDisrupted(currentHabitat.habitatId);
        UpdatePanel1DynamicLayout(currentResidents, isDisrupted);

        foreach (var old in spawnedSlotButtons)
        {
            if (old != null) Destroy(old);
        }
        spawnedSlotButtons.Clear();

        if (currentResidents == 0)
        {
            TextMeshProUGUI emptyLbl = CreateLabel(
                creatureGridRoot,
                "EmptyResidents",
                "No residents placed in this biome yet",
                12f,
                LumiWorldUITheme.Muted,
                true,
                TextAlignmentOptions.Center);
            EconomyHUD.Stretch(emptyLbl.rectTransform);
            spawnedSlotButtons.Add(emptyLbl.gameObject);
        }
        else
        {
            const float cardW = 114f;
            float cardH = currentResidents >= 4 ? 106f : 116f;
            const float gapX = 10f;
            const float gapY = 8f;
            const float topPad = 9f;

            List<HabitatResident> validResidents = new List<HabitatResident>();
            for (int i = 0; i < currentHabitat.residents.Count && validResidents.Count < 6; i++)
            {
                if (currentHabitat.residents[i] != null) validResidents.Add(currentHabitat.residents[i]);
            }

            int totalToShow = validResidents.Count;
            for (int i = 0; i < totalToShow; i++)
            {
                int row = i / 3;
                int col = i % 3;
                int itemsInRow = Mathf.Min(3, totalToShow - row * 3);
                float rowWidth = itemsInRow * cardW + Mathf.Max(0, itemsInRow - 1) * gapX;
                float startX = (P05ResidentsWidth - rowWidth) * 0.5f;
                float cardX = startX + col * (cardW + gapX);
                float cardY = -(topPad + row * (cardH + gapY));

                GameObject cardObj = CreateResidentPortraitCard(i, validResidents[i], cardX, cardY, cardW, cardH);
                spawnedSlotButtons.Add(cardObj);
            }
        }

        // --- 2. PRODUCTION SLOTS ---
        foreach (var old in spawnedResourceCards)
        {
            if (old != null) Destroy(old);
        }
        spawnedResourceCards.Clear();

        var runtime = ResourceProductionRuntime.Instance;
        ResourceUIHabitat habModel = null;
        if (runtime != null && runtime.HabitatManager != null && runtime.HabitatManager.Catalog != null)
        {
            var prodState = runtime.FindState(currentHabitat.habitatId);
            habModel = ResourceInventoryUIPresentation.Habitat(currentHabitat, prodState, runtime.HabitatManager.Catalog, runtime.Settings);
        }
        lastPanelStructureKey = habModel?.structureKey;

        var slotConfigs = new (ResourceTier tier, int subIndex)[]
        {
            (ResourceTier.Tier1, 0),
            (ResourceTier.Tier1, 1),
            (ResourceTier.Tier2, 0),
            (ResourceTier.Tier2, 1)
        };

        for (int i = 0; i < slotConfigs.Length; i++)
        {
            var (tier, subIndex) = slotConfigs[i];
            ResourceUISlot slotData = null;
            if (habModel != null && habModel.slots != null)
            {
                slotData = habModel.slots.Find(s => s != null && s.tier == tier && s.index == subIndex);
            }

            long pendingForSlot = 0;
            if (slotData != null && !string.IsNullOrEmpty(slotData.resourceId) && habModel?.buffers != null)
            {
                var buf = habModel.buffers.Find(b => b != null && string.Equals(b.resourceId, slotData.resourceId, StringComparison.OrdinalIgnoreCase));
                if (buf != null) pendingForSlot = buf.amount;
            }

            GameObject cardObj = CreateResourceSlotCard(i, tier, subIndex, slotData, pendingForSlot, resourceSlotsRoot);
            spawnedResourceCards.Add(cardObj);
        }

        long totalPending = 0;
        if (habModel != null && habModel.buffers != null)
        {
            foreach (var b in habModel.buffers)
            {
                if (b != null) totalPending += b.amount;
            }
        }
        UpdateCollectAllButtonState(totalPending);
    }

    private GameObject CreateResidentPortraitCard(int index, HabitatResident resident, float x, float y, float cardW, float cardH)
    {
        GameObject cardObj = new GameObject($"Resident_{index}", typeof(RectTransform), typeof(Image), typeof(Button));
        cardObj.transform.SetParent(creatureGridRoot, false);
        RectTransform rt = cardObj.GetComponent<RectTransform>();
        SetTopLeft(rt, new Vector2(x, y), new Vector2(cardW, cardH));

        Image cardBg = cardObj.GetComponent<Image>();
        cardBg.sprite = LumiWorldUITheme.SurfaceSprite;
        cardBg.type = Image.Type.Sliced;
        cardBg.color = LumiWorldUITheme.Slot;
        LumiWorldUITheme.AddSoftElevation(cardObj, 3f, 0.16f);

        // Official zoomed portrait from Creatures/Portraits/
        Sprite portrait = HabitatCreaturePanelStyle.GetCreatureAvatar(resident.speciesId, resident.qualityRank);
        if (portrait != null)
        {
            GameObject avtObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            avtObj.transform.SetParent(rt, false);
            RectTransform avtRect = avtObj.GetComponent<RectTransform>();
            SetTopLeft(avtRect, new Vector2((cardW - 62f) * 0.5f, -6f), new Vector2(62f, 62f));
            Image avtImg = avtObj.GetComponent<Image>();
            avtImg.sprite = portrait;
            avtImg.preserveAspect = true;
            avtImg.raycastTarget = false;
        }

        var resData = HabitatCreaturePanelStyle.ResolveCreatureData(resident.speciesId);
        string defaultName = !string.IsNullOrEmpty(resData.displayName) ? resData.displayName : resData.canonicalAvt;
        string cName = GetCreatureName(resident, defaultName);

        TextMeshProUGUI nameLbl = CreateLabel(rt, "Name", cName, 13f, LumiWorldUITheme.Text, true, TextAlignmentOptions.Center);
        nameLbl.enableAutoSizing = true;
        nameLbl.fontSizeMin = 10.5f;
        nameLbl.fontSizeMax = 13f;
        SetTopLeft(nameLbl.rectTransform, new Vector2(5f, -70f), new Vector2(cardW - 10f, 19f));

        // Status ("Working" vs "Needs care") using true circular disc Image + crisp label
        var hunger = ResourceProductionRuntime.Instance != null
            ? ResourceProductionRuntime.Instance.GetCareState(resident.individualId)
            : null;
        bool needsCare = hunger != null && hunger.Status != CreatureHungerStatus.Healthy;
        Color statusCol = needsCare ? LumiWorldUITheme.Warning : LumiWorldUITheme.Success;

        GameObject statusRow = new GameObject("StatusRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        statusRow.transform.SetParent(rt, false);
        RectTransform srRt = statusRow.GetComponent<RectTransform>();
        SetTopLeft(srRt, new Vector2(4f, -89f), new Vector2(cardW - 8f, 18f));
        var hlg = statusRow.GetComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 4f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        GameObject dotObj = new GameObject("Dot", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        dotObj.transform.SetParent(srRt, false);
        dotObj.GetComponent<RectTransform>().sizeDelta = new Vector2(7f, 7f);
        var dotLe = dotObj.GetComponent<LayoutElement>();
        dotLe.preferredWidth = 7f;
        dotLe.preferredHeight = 7f;
        Image dotImg = dotObj.GetComponent<Image>();
        dotImg.sprite = LumiWorldUITheme.GetCircleSprite();
        dotImg.preserveAspect = true;
        dotImg.color = statusCol;
        dotImg.raycastTarget = false;

        TextMeshProUGUI statusLbl = CreateLabel(
            srRt,
            "Status",
            needsCare ? "Needs care" : "Working",
            11f,
            statusCol,
            true,
            TextAlignmentOptions.Center);
        statusLbl.rectTransform.sizeDelta = new Vector2(0f, 16f);

        if (needsCare)
        {
            GameObject warnObj = new GameObject("WarningBadge", typeof(RectTransform), typeof(Image));
            warnObj.transform.SetParent(rt, false);
            RectTransform warnRect = warnObj.GetComponent<RectTransform>();
            warnRect.anchorMin = warnRect.anchorMax = warnRect.pivot = new Vector2(1f, 1f);
            warnRect.anchoredPosition = new Vector2(-5f, -5f);
            warnRect.sizeDelta = new Vector2(16f, 16f);
            Image warnImg = warnObj.GetComponent<Image>();
            warnImg.sprite = LumiWorldUITheme.StatusLowSprite;
            warnImg.preserveAspect = true;
            warnImg.raycastTarget = false;
        }

        // Selected border (3px dark graphite #403F3C, no checkmark per P-05 spec)
        bool isSelected = currentSelectedResident != null &&
                          string.Equals(currentSelectedResident.individualId, resident.individualId, StringComparison.Ordinal);
        if (isSelected)
        {
            GameObject selObj = new GameObject("SelectedBorder", typeof(RectTransform), typeof(Image));
            selObj.transform.SetParent(rt, false);
            EconomyHUD.Stretch(selObj.GetComponent<RectTransform>());
            Image selImg = selObj.GetComponent<Image>();
            selImg.sprite = GetSelectionOutlineSprite();
            selImg.type = Image.Type.Sliced;
            selImg.color = Color.white;
            selImg.raycastTarget = false;
        }

        Button btn = cardObj.GetComponent<Button>();
        btn.targetGraphic = cardBg;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        HabitatResident capturedResident = resident;
        btn.onClick.AddListener(() => SelectResident(capturedResident));

        return cardObj;
    }

    private GameObject CreateResourceSlotCard(int slotIndex, ResourceTier tier, int subIndex, ResourceUISlot slotData, long pendingAmount, Transform parent)
    {
        bool isUnlocked = slotData != null ? slotData.unlocked : HabitatEligibilityService.IsSlotUnlocked(currentHabitat, tier, subIndex);
        bool hasAssignedResource = isUnlocked && slotData != null && !string.IsNullOrEmpty(slotData.resourceId);
        string resName = hasAssignedResource ? slotData.name : (isUnlocked ? "Unassigned slot" : "Locked slot");
        Sprite icon = slotData != null ? slotData.icon : null;
        double rate = slotData != null ? slotData.rate : 0.0;
        string reason = slotData != null ? slotData.reason : (!isUnlocked ? "Unlocks at " + ResourceInventoryUILayout.UnlockHexCount(tier, subIndex) + " Hexes" : "");
        bool isProducing = isUnlocked && rate > 0.001;

        GameObject cardObj = new GameObject($"ResSlot_{slotIndex}", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(parent, false);
        RectTransform rt = cardObj.GetComponent<RectTransform>();
        SetTopLeft(rt, new Vector2(0f, -slotIndex * P05SlotCardPitch), new Vector2(P05ResidentsWidth, P05SlotCardHeight));

        Image bg = cardObj.GetComponent<Image>();
        bg.sprite = LumiWorldUITheme.SurfaceSprite;
        bg.type = Image.Type.Sliced;
        bg.color = isUnlocked ? LumiWorldUITheme.Surface : LumiWorldUITheme.Inset;
        if (isUnlocked) LumiWorldUITheme.AddSoftElevation(cardObj, 2.5f, 0.14f);

        // 1. Icon Box (38x38)
        GameObject iconBox = new GameObject("IconBox", typeof(RectTransform), typeof(Image));
        iconBox.transform.SetParent(rt, false);
        RectTransform ibRect = iconBox.GetComponent<RectTransform>();
        SetTopLeft(ibRect, new Vector2(8f, -7f), new Vector2(38f, 38f));
        Image ibImg = iconBox.GetComponent<Image>();
        ibImg.sprite = LumiWorldUITheme.SurfaceSprite;
        ibImg.type = Image.Type.Sliced;
        ibImg.color = LumiWorldUITheme.Slot;

        if (icon != null && isUnlocked)
        {
            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(ibRect, false);
            RectTransform icRect = icObj.GetComponent<RectTransform>();
            icRect.anchorMin = Vector2.zero;
            icRect.anchorMax = Vector2.one;
            icRect.offsetMin = new Vector2(4f, 4f);
            icRect.offsetMax = new Vector2(-4f, -4f);
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = icon;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;
        }
        else
        {
            GameObject lockObj = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
            lockObj.transform.SetParent(ibRect, false);
            RectTransform lockRect = lockObj.GetComponent<RectTransform>();
            lockRect.anchorMin = lockRect.anchorMax = lockRect.pivot = new Vector2(0.5f, 0.5f);
            lockRect.sizeDelta = new Vector2(18f, 18f);
            Image lockImg = lockObj.GetComponent<Image>();
            lockImg.sprite = LumiWorldUITheme.Glyph(isUnlocked ? "Plus" : "Lock");
            lockImg.preserveAspect = true;
            lockImg.color = LumiWorldUITheme.Muted;
            lockImg.raycastTarget = false;
        }

        // 2. Title & Status lines
        TextMeshProUGUI l1Text = CreateLabel(rt, "Title", resName, 13.5f, isUnlocked ? LumiWorldUITheme.Text : LumiWorldUITheme.Muted, true, TextAlignmentOptions.MidlineLeft);
        SetTopLeft(l1Text.rectTransform, new Vector2(54f, -5f), new Vector2(236f, 21f));

        string subStr;
        Color subCol = LumiWorldUITheme.Muted;
        if (!isUnlocked)
        {
            subStr = reason;
        }
        else if (hasAssignedResource && !isProducing && !string.IsNullOrEmpty(reason))
        {
            // Keep existing halt/wild-pack reason visible even if finished units are waiting to collect
            subStr = pendingAmount > 0 ? $"{reason} (×{pendingAmount} ready)" : reason;
            subCol = LumiWorldUITheme.Warning;
        }
        else if (pendingAmount > 0)
        {
            subStr = $"Ready · ×{pendingAmount}";
            subCol = LumiWorldUITheme.Success;
        }
        else if (isProducing)
        {
            subStr = $"Producing · {rate:0.##}/min";
            subCol = LumiWorldUITheme.Success;
        }
        else if (!hasAssignedResource)
        {
            subStr = "Tap to assign resource";
        }
        else
        {
            subStr = reason;
            subCol = LumiWorldUITheme.Warning;
        }

        TextMeshProUGUI l2Text = CreateLabel(rt, "Subtitle", subStr, 11.2f, subCol, true, TextAlignmentOptions.MidlineLeft);
        l2Text.enableAutoSizing = true;
        l2Text.fontSizeMin = 9.2f;
        l2Text.fontSizeMax = 11.2f;
        l2Text.overflowMode = TextOverflowModes.Ellipsis;
        SetTopLeft(l2Text.rectTransform, new Vector2(54f, -26f), new Vector2(236f, 19f));

        // 3. Action button on the right ("Assign" / "Change")
        if (isUnlocked)
        {
            GameObject btnObj = new GameObject("SlotActionBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(rt, false);
            RectTransform bRect = btnObj.GetComponent<RectTransform>();
            bRect.anchorMin = bRect.anchorMax = bRect.pivot = new Vector2(1f, 0.5f);
            bRect.anchoredPosition = new Vector2(-9f, 0f);
            bRect.sizeDelta = new Vector2(76f, 30f);

            Image btnImg = btnObj.GetComponent<Image>();
            btnImg.sprite = hasAssignedResource
                ? LumiWorldUITheme.GetBorderedSurfaceSprite("SlotChangeBtn_R15", Color.white, LumiWorldUITheme.Edge, 15, 1.3f)
                : LumiWorldUITheme.GetCapsuleSprite(30);
            btnImg.type = Image.Type.Sliced;
            btnImg.color = hasAssignedResource ? LumiWorldUITheme.Surface : LumiWorldUITheme.Primary;

            TextMeshProUGUI lblText = CreateLabel(
                bRect,
                "Label",
                hasAssignedResource ? "Change" : "Assign",
                12f,
                hasAssignedResource ? LumiWorldUITheme.Text : Color.white,
                true,
                TextAlignmentOptions.Center);
            EconomyHUD.Stretch(lblText.rectTransform);

            Button btn = btnObj.GetComponent<Button>();
            btn.targetGraphic = btnImg;
            LumiWorldUITheme.ApplyButtonDisabledNeutral(btn);
            btnObj.AddComponent<DialogButtonJuice>();
            ResourceTier capturedTier = tier;
            int capturedIndex = subIndex;
            btn.onClick.AddListener(() =>
            {
                if (ResourceInventoryUIController.Instance != null)
                {
                    ResourceInventoryUIController.Instance.OpenSelectorFor(currentHabitat.habitatId, capturedTier, capturedIndex);
                }
            });
        }

        return cardObj;
    }

    private void SelectResident(HabitatResident resident)
    {
        if (resident == null) return;
        currentSelectedResident = resident;
        currentSelectedAnimal = FindAnimalIndividual(resident.individualId, resident.speciesId);
        selectedFeedFoodId = null;
        lastRenderedFoodListSignature = null;
        lastBadgeFlowSignature = null;
        if (feedbackNotifyBg != null) feedbackNotifyBg.gameObject.SetActive(false);
        CloseFoodPickerModal();
        CloseRankPopover();
        HideBadgeTooltip();

        if (detailPopupOverlay != null)
        {
            detailPopupOverlay.SetActive(true);
            detailPopupOverlay.transform.SetAsLastSibling();
            RefreshPanel2(true);
        }

        RefreshPanel1();
    }

    private void RefreshPanel2(bool reloadModel = true)
    {
        if (currentSelectedResident == null || currentHabitat == null) return;

        var resData = HabitatCreaturePanelStyle.ResolveCreatureData(currentSelectedResident.speciesId);
        string defaultName = !string.IsNullOrEmpty(resData.displayName) ? resData.displayName : resData.canonicalAvt;
        if (creatureNameText != null)
        {
            creatureNameText.text = GetCreatureName(currentSelectedResident, defaultName);
        }
        if (creatureMetaText != null)
        {
            string biomeLabel = habitatNameText != null && !string.IsNullOrEmpty(habitatNameText.text)
                ? habitatNameText.text
                : currentHabitat.affinity.ToString();
            string roleLabel = currentSelectedResident.role == AffinityRole.Primary ? "Primary" : "Partner";
            creatureMetaText.text = $"{biomeLabel} · {roleLabel}";
        }

        if (reloadModel && creatureArtImg != null)
        {
            Sprite detailSprite = HabitatCreaturePanelStyle.GetCreatureDetailSprite(currentSelectedResident.speciesId);
            if (detailSprite == null)
            {
                detailSprite = HabitatCreaturePanelStyle.GetCreatureAvatar(currentSelectedResident.speciesId, currentSelectedResident.qualityRank);
            }
            creatureArtImg.sprite = detailSprite;
            creatureArtImg.enabled = detailSprite != null;
            creatureArtImg.color = Color.white;
        }

        // Cohesive Rank Badge (I / II / III)
        int rankNum = currentSelectedResident.qualityRank == CreatureQualityRank.RankI ? 1
            : (currentSelectedResident.qualityRank == CreatureQualityRank.RankII ? 2 : 3);
        string rankLabel = rankNum == 1 ? "Rank I" : (rankNum == 2 ? "Rank II" : "Rank III");

        if (rankPillText != null)
        {
            rankPillText.text = rankLabel;
        }
        if (rankPillGraphic != null)
        {
            Color rFill, rBorder, rFg;
            if (rankNum == 1)
            {
                rFill = LumiWorldUITheme.Surface;
                rBorder = new Color(0.79f, 0.75f, 0.69f, 1f);
                rFg = LumiWorldUITheme.Text;
            }
            else if (rankNum == 2)
            {
                rFill = new Color(0.93f, 0.95f, 0.96f, 1f);
                rBorder = new Color(0.55f, 0.62f, 0.67f, 1f);
                rFg = new Color(0.20f, 0.25f, 0.30f, 1f);
            }
            else
            {
                rFill = new Color(0.97f, 0.94f, 0.87f, 1f);
                rBorder = new Color(0.73f, 0.61f, 0.38f, 1f);
                rFg = new Color(0.36f, 0.27f, 0.11f, 1f);
            }
            rankPillGraphic.SetStyleColors(rFill, rBorder, 1.4f);
            rankPillGraphic.color = Color.white;
            if (rankPillText != null) rankPillText.color = rFg;
            if (rankPillChevronImg != null) rankPillChevronImg.color = LumiWorldUITheme.Muted;
            if (rankPillGraphic.transform.Find("Content") is RectTransform rpContent)
                LayoutRebuilder.ForceRebuildLayoutImmediate(rpContent);
        }

        string indId = currentSelectedResident.individualId;
        int care = CreatureCareManager.Instance != null ? CreatureCareManager.Instance.GetCareProgress(indId) : 100;
        var hunger = ResourceProductionRuntime.Instance != null ? ResourceProductionRuntime.Instance.GetCareState(indId) : null;
        int satiety = hunger != null ? Mathf.Clamp(Mathf.RoundToInt((float)hunger.Satiety), 0, 100) : 100;
        CreatureHungerStatus hungerStatus = hunger != null ? hunger.Status : CreatureHungerStatus.Healthy;

        if (hungerProgressLabel != null)
        {
            hungerProgressLabel.text = $"{satiety} / 100";
        }
        if (hungerFillImg != null)
        {
            hungerFillImg.fillAmount = Mathf.Clamp01(satiety / 100f);
            hungerFillImg.color = hungerStatus == CreatureHungerStatus.Hungry
                ? LumiWorldUITheme.Warning
                : LumiWorldUITheme.Success;
        }

        RefreshStatusAndTraitCards(hungerStatus);

        RefreshCreatureFoodSelector(satiety);

        // Rank Popover refresh
        if (rankPopoverTitleText != null) rankPopoverTitleText.text = rankLabel;
        if (rankPopoverCareText != null) rankPopoverCareText.text = $"Care progress: {care} / 100";
        if (rankPopoverCareFill != null) rankPopoverCareFill.fillAmount = Mathf.Clamp01(care / 100f);

        if (rankUpButton != null && rankUpButtonText != null)
        {
            bool canRankUp = care >= 100 && currentSelectedResident.qualityRank < CreatureQualityRank.RankIII;
            rankUpButton.interactable = canRankUp;
            LumiWorldUITheme.SetPillButtonColors(
                rankUpButton,
                canRankUp ? LumiWorldUITheme.Primary : LumiWorldUITheme.Disabled,
                Color.clear,
                Color.white,
                19);
            rankUpButtonText.text = currentSelectedResident.qualityRank >= CreatureQualityRank.RankIII
                ? "Max Rank"
                : "Rank Up";
        }
    }

    private struct CreatureBadgeSpec
    {
        public string Key;
        public string Text;
        public string TooltipTitle;
        public string TooltipDesc;
        public Color Fill;
        public Color Border;
        public Color TextColor;
    }

    private static string GetTraitDescription(AnimalTrait t) => t switch
    {
        AnimalTrait.Energetic => "Walk speed +25% · Production cycle 15% faster.",
        AnimalTrait.Lazy => "Walk speed -20% · +1 extra resource per harvest.",
        AnimalTrait.ResourceHoarder => "+1 bonus resource on every harvest.",
        AnimalTrait.NatureLover => "Production cycle 20% faster.",
        AnimalTrait.Friendly => "Production cycle 10% faster.",
        AnimalTrait.LuckyStar => "15% chance to double harvest yield.",
        _ => "Natural creature temperament."
    };

    private void RefreshStatusAndTraitCards(CreatureHungerStatus hungerStatus)
    {
        // 1. Top-left Status Badge (Band 1, aligned opposite RankPill)
        if (statusBadgeGraphic != null && statusBadgeText != null)
        {
            string sText, sTipDesc;
            Color sFill, sBorder, sFg;
            if (hungerStatus == CreatureHungerStatus.Hungry)
            {
                sText = "Needs food";
                sTipDesc = "Fullness at or below 50%. Feed to resume production.";
                sFill = new Color(0.98f, 0.92f, 0.86f, 1f);
                sBorder = new Color(0.83f, 0.54f, 0.27f, 1f);
                sFg = new Color(0.56f, 0.29f, 0.06f, 1f);
            }
            else if (hungerStatus == CreatureHungerStatus.Eating)
            {
                sText = "Eating";
                sTipDesc = "Refilling fullness toward 100% from supply.";
                sFill = new Color(0.91f, 0.94f, 0.95f, 1f);
                sBorder = new Color(0.49f, 0.59f, 0.64f, 1f);
                sFg = new Color(0.17f, 0.28f, 0.35f, 1f);
            }
            else
            {
                sText = "Healthy";
                sTipDesc = "Fullness above 50%. Producing resources normally.";
                sFill = new Color(0.90f, 0.94f, 0.88f, 1f);
                sBorder = new Color(0.50f, 0.64f, 0.43f, 1f);
                sFg = new Color(0.16f, 0.33f, 0.11f, 1f);
            }

            statusBadgeText.text = sText;
            statusBadgeText.color = sFg;
            float sW = Mathf.Clamp(Mathf.Ceil(statusBadgeText.GetPreferredValues(sText).x) + 26f, 82f, 200f);
            statusBadgeGraphic.rectTransform.sizeDelta = new Vector2(sW, 28f);
            statusBadgeGraphic.SetStyleColors(sFill, sBorder, 1.3f);

            var statusTrig = statusBadgeGraphic.GetComponent<P06BadgeTooltipTrigger>();
            if (statusTrig == null) statusTrig = statusBadgeGraphic.gameObject.AddComponent<P06BadgeTooltipTrigger>();
            statusTrig.Configure(statusBadgeGraphic.rectTransform, $"Status · {sText}", sTipDesc, ShowBadgeTooltip, HideBadgeTooltip);
        }

        if (traitsFlowRoot == null) return;

        var specs = new List<CreatureBadgeSpec>();

        // 2. Creature Trait Pill (when spawned/linked to AnimalIndividual)
        if (currentSelectedAnimal != null)
        {
            string traitName = AnimalIndividual.GetTraitName(currentSelectedAnimal.Trait);
            if (!string.IsNullOrEmpty(traitName))
            {
                specs.Add(new CreatureBadgeSpec
                {
                    Key = "Trait",
                    Text = $"Trait: {traitName}",
                    TooltipTitle = $"Trait · {traitName}",
                    TooltipDesc = GetTraitDescription(currentSelectedAnimal.Trait),
                    Fill = LumiWorldUITheme.Surface,
                    Border = new Color(0.76f, 0.68f, 0.56f, 1f),
                    TextColor = LumiWorldUITheme.Text
                });
            }
        }

        // 3. Active Biome Buffs (River / Granary Auto-Feed Aura) & Wild Pack Debuffs
        if (currentHabitat != null && currentHabitat.members != null && currentHabitat.members.Count > 0)
        {
            var habHexes = new List<HexCoordinates>(currentHabitat.members.Count);
            for (int i = 0; i < currentHabitat.members.Count; i++)
            {
                if (currentHabitat.members[i] != null) habHexes.Add(currentHabitat.members[i].hex);
            }

            if (habHexes.Count > 0)
            {
                var riverMgr = RiverNetworkManager.Instance;
                RiverBuffTier riverTier = riverMgr != null
                    ? BiomeBuffCalculator.EvaluateRiverBuffForCluster(habHexes, h => riverMgr.HasRiver(h), null)
                    : RiverBuffTier.None;
                if (riverTier != RiverBuffTier.None)
                {
                    int riverPct = Mathf.RoundToInt(ResourceProductionRuntime.ActiveRiverProductivityBonus * 100f);
                    specs.Add(new CreatureBadgeSpec
                    {
                        Key = "BuffRiver",
                        Text = "Near Stream",
                        TooltipTitle = "Near Stream",
                        TooltipDesc = $"Biome borders a stream: +{riverPct}% creature productivity & immune to Forest Fire.",
                        Fill = new Color(0.90f, 0.95f, 0.98f, 1f),
                        Border = new Color(0.38f, 0.66f, 0.80f, 1f),
                        TextColor = new Color(0.12f, 0.32f, 0.44f, 1f)
                    });
                }

                bool hasGranaryBuff = false;
                if (SettlementClusterManager.Instance != null)
                {
                    var granaries = SettlementClusterManager.Instance.GetGranaryPostClusters();
                    for (int g = 0; g < granaries.Count && !hasGranaryBuff; g++)
                    {
                        var gc = granaries[g];
                        if (gc == null || gc.Hexes.Count == 0) continue;
                        var aura = BiomeBuffCalculator.CollectAuraHexesAroundCluster(gc.Hexes, gc.AuraRadius);
                        for (int h = 0; h < habHexes.Count; h++)
                        {
                            if (aura.Contains(habHexes[h])) { hasGranaryBuff = true; break; }
                        }
                    }
                }
                if (hasGranaryBuff)
                {
                    specs.Add(new CreatureBadgeSpec
                    {
                        Key = "BuffGranary",
                        Text = "Auto-Feed Aura",
                        TooltipTitle = "Granary Auto-Feed Aura",
                        TooltipDesc = "Within Granary Post range. Auto-feeds creatures when fullness <= 50%.",
                        Fill = new Color(0.96f, 0.94f, 0.86f, 1f),
                        Border = new Color(0.75f, 0.61f, 0.28f, 1f),
                        TextColor = new Color(0.39f, 0.28f, 0.07f, 1f)
                    });
                }
            }

            if (WildPackIncidentManager.Instance != null && WildPackIncidentManager.Instance.IsHabitatDisrupted(currentHabitat.habitatId))
            {
                specs.Add(new CreatureBadgeSpec
                {
                    Key = "DebuffWildPack",
                    Text = "Wild Pack · 0% Prod",
                    TooltipTitle = "Debuff · Wild Pack",
                    TooltipDesc = "Wild Pack occupies this biome. Production is halted (-100%) until tamed.",
                    Fill = new Color(0.99f, 0.90f, 0.88f, 1f),
                    Border = new Color(0.79f, 0.30f, 0.24f, 1f),
                    TextColor = new Color(0.56f, 0.14f, 0.10f, 1f)
                });
            }
        }

        // Preserve live badge GameObjects when unchanging so periodic 0.25s refreshes never tear down
        // an actively hovered pill and dismiss its tooltip.
        var sigSb = new System.Text.StringBuilder();
        for (int i = 0; i < specs.Count; i++)
        {
            sigSb.Append('|').Append(specs[i].Key).Append(':').Append(specs[i].Text);
        }
        string badgeSig = sigSb.ToString();
        if (string.Equals(badgeSig, lastBadgeFlowSignature, StringComparison.Ordinal))
        {
            return;
        }
        lastBadgeFlowSignature = badgeSig;

        for (int i = 0; i < spawnedBadgePills.Count; i++)
        {
            if (spawnedBadgePills[i] != null) Destroy(spawnedBadgePills[i]);
        }
        spawnedBadgePills.Clear();

        // 4. Layout wrapping chips cleanly horizontally inside Traits & Effects card
        const float pillH = 26f;
        const float gapX = 5f;
        const float gapY = 6f;
        float contentW = P06PanelWidth - 40f; // 336
        float flowMaxW = contentW - 24f;      // 312

        if (traitsEmptyText != null) traitsEmptyText.gameObject.SetActive(specs.Count == 0);

        float curX = 0f;
        float curY = 0f;
        int row = 0;

        for (int i = 0; i < specs.Count; i++)
        {
            var spec = specs[i];
            var pillBg = LumiWorldUITheme.CreateVectorSurface(
                traitsFlowRoot,
                $"Badge_{spec.Key}_{i}",
                spec.Fill,
                spec.Border,
                radius: 13f,
                borderThickness: 1.3f,
                shadowDepth: 0f,
                shadowAlpha: 0f,
                fullCapsule: true,
                raycastTarget: true);

            TextMeshProUGUI lbl = LumiWorldUITheme.CreateLabel(pillBg.transform, "Label", spec.Text, 11.5f, spec.TextColor, headingFont: true, align: TextAlignmentOptions.Center);
            LumiWorldUITheme.StretchHorizontal(lbl.rectTransform, 6f);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.raycastTarget = false;

            float textPrefW = Mathf.Ceil(lbl.GetPreferredValues(spec.Text, 1000f, pillH).x);
            float pillW = Mathf.Clamp(textPrefW + 16f, 58f, flowMaxW);

            if (curX > 0.1f && curX + pillW > flowMaxW + 0.5f)
            {
                row++;
                curX = 0f;
                curY -= pillH + gapY;
            }

            RectTransform rt = pillBg.rectTransform;
            SetTopLeft(rt, new Vector2(curX, curY), new Vector2(pillW, pillH));
            curX += pillW + gapX;

            var trig = pillBg.gameObject.AddComponent<P06BadgeTooltipTrigger>();
            trig.Configure(rt, spec.TooltipTitle, spec.TooltipDesc, ShowBadgeTooltip, HideBadgeTooltip);

            spawnedBadgePills.Add(pillBg.gameObject);
        }

        float rowsH = specs.Count == 0 ? 20f : ((row + 1) * pillH + row * gapY);
        traitsFlowRoot.sizeDelta = new Vector2(flowMaxW, rowsH);

        float traitsCardH = 27f + rowsH + 9f;
        if (traitsCardRect != null) traitsCardRect.sizeDelta = new Vector2(contentW, traitsCardH);

        float fullnessY = -(228f + traitsCardH + 8f);
        float baselineFullnessY = -(228f + 62f + 8f);
        float extraPanelH = Mathf.Max(0f, baselineFullnessY - fullnessY);

        if (fullnessCardRect != null) fullnessCardRect.anchoredPosition = new Vector2(20f, fullnessY);
        if (foodHeaderRect != null) foodHeaderRect.anchoredPosition = new Vector2(20f, fullnessY - 66f);
        if (foodPrefSummaryRect != null) foodPrefSummaryRect.anchoredPosition = new Vector2(120f, fullnessY - 66f);
        if (foodSelectorRect != null) foodSelectorRect.anchoredPosition = new Vector2(20f, fullnessY - 90f);
        if (panelDetailRect != null) panelDetailRect.sizeDelta = new Vector2(P06PanelWidth, P06PanelHeight + extraPanelH);
    }

    private sealed class CreatureFoodOptionEntry
    {
        public string FoodId;
        public string Name;
        public Sprite Icon;
        public int Stock;
        public CreatureFoodPreference Preference;
        public double SatietyGain;
    }

    private List<CreatureFoodOptionEntry> CollectSortedFoodOptions(out CreatureFoodOptionEntry selectedEntry)
    {
        var production = ResourceProductionRuntime.Instance;
        var inventory = production != null ? production.Inventory : null;
        string speciesId = currentSelectedResident != null ? currentSelectedResident.speciesId : string.Empty;
        var entries = new List<CreatureFoodOptionEntry>();

        if (production != null && production.FoodTypes != null)
        {
            foreach (var rule in production.FoodTypes)
            {
                if (rule == null || string.IsNullOrEmpty(rule.ResourceId)) continue;
                var choice = production.EvaluateFoodForSpecies(speciesId, rule.ResourceId);
                if (choice == null) continue;
                ResourceData res = ResourceCatalog.Find(rule.ResourceId);
                string locName = ResourceInventoryUIPresentation.LocalizeResourceName(rule.ResourceId, res != null ? res.resourceName : rule.ResourceId);
                int stock = inventory != null ? inventory.GetAmount(rule.ResourceId) : 0;
                entries.Add(new CreatureFoodOptionEntry
                {
                    FoodId = rule.ResourceId,
                    Name = locName,
                    Icon = res != null ? res.icon : null,
                    Stock = stock,
                    Preference = choice.Preference,
                    SatietyGain = choice.SatietyPerUnit
                });
            }
        }

        static int PrefOrder(CreatureFoodPreference pref)
            => pref == CreatureFoodPreference.Favorite ? 0 : (pref == CreatureFoodPreference.Normal ? 1 : 2);

        entries.Sort((a, b) =>
        {
            int hasA = a.Stock > 0 ? 0 : 1;
            int hasB = b.Stock > 0 ? 0 : 1;
            if (hasA != hasB) return hasA.CompareTo(hasB);
            int prefCmp = PrefOrder(a.Preference).CompareTo(PrefOrder(b.Preference));
            if (prefCmp != 0) return prefCmp;
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });

        if (string.IsNullOrEmpty(selectedFeedFoodId) || !entries.Exists(e => e.FoodId == selectedFeedFoodId))
        {
            selectedFeedFoodId = entries.Count > 0 ? entries[0].FoodId : string.Empty;
        }

        selectedEntry = entries.Find(e => e.FoodId == selectedFeedFoodId);
        return entries;
    }

    private static void ResolveFoodPreferenceStyle(
        CreatureFoodPreference pref,
        out string key,
        out string label,
        out Color fill,
        out Color border,
        out Color fg)
    {
        if (pref == CreatureFoodPreference.Favorite)
        {
            key = "Fav"; label = "Favorite · 2×";
            fill = new Color(0.90f, 0.94f, 0.88f, 1f);
            border = new Color(0.50f, 0.64f, 0.43f, 1f);
            fg = new Color(0.16f, 0.33f, 0.11f, 1f);
        }
        else if (pref == CreatureFoodPreference.Disliked)
        {
            key = "Dis"; label = "Disliked · 0.5×";
            fill = new Color(0.98f, 0.92f, 0.86f, 1f);
            border = new Color(0.83f, 0.54f, 0.27f, 1f);
            fg = new Color(0.56f, 0.29f, 0.06f, 1f);
        }
        else
        {
            key = "Norm"; label = "Normal · 1×";
            fill = new Color(0.95f, 0.94f, 0.91f, 1f);
            border = LumiWorldUITheme.Edge;
            fg = LumiWorldUITheme.Muted;
        }
    }

    private void RefreshCreatureFoodSelector(int currentSatiety)
    {
        if (currentSelectedResident == null) return;

        var entries = CollectSortedFoodOptions(out var selectedEntry);

        if (foodPrefSummaryText != null)
        {
            if (selectedEntry == null)
            {
                foodPrefSummaryText.text = "No foods available";
                foodPrefSummaryText.color = LumiWorldUITheme.Muted;
            }
            else if (selectedEntry.Preference == CreatureFoodPreference.Favorite)
            {
                foodPrefSummaryText.text = $"+{Mathf.RoundToInt((float)selectedEntry.SatietyGain)}% per unit (2×)";
                foodPrefSummaryText.color = LumiWorldUITheme.Success;
            }
            else if (selectedEntry.Preference == CreatureFoodPreference.Disliked)
            {
                foodPrefSummaryText.text = $"+{Mathf.RoundToInt((float)selectedEntry.SatietyGain)}% per unit (0.5×)";
                foodPrefSummaryText.color = LumiWorldUITheme.Warning;
            }
            else
            {
                foodPrefSummaryText.text = $"+{Mathf.RoundToInt((float)selectedEntry.SatietyGain)}% per unit";
                foodPrefSummaryText.color = LumiWorldUITheme.Muted;
            }
        }

        if (foodSelectorNameText != null && foodSelectorSubText != null)
        {
            if (selectedEntry == null)
            {
                foodSelectorNameText.text = "No foods available";
                foodSelectorNameText.color = LumiWorldUITheme.Muted;
                foodSelectorSubText.text = "Add creature foods to storage";
                if (foodSelectorIconImg != null) foodSelectorIconImg.enabled = false;
                if (foodSelectorPrefBg != null) foodSelectorPrefBg.gameObject.SetActive(false);
            }
            else
            {
                bool hasStock = selectedEntry.Stock > 0;
                foodSelectorNameText.text = selectedEntry.Name;
                foodSelectorNameText.color = hasStock ? LumiWorldUITheme.Text : LumiWorldUITheme.Muted;

                int gainRounded = Mathf.Max(1, Mathf.RoundToInt((float)selectedEntry.SatietyGain));
                foodSelectorSubText.text = hasStock
                    ? $"Bag: {selectedEntry.Stock}  ·  +{gainRounded}%"
                    : $"Empty  ·  +{gainRounded}%";

                if (foodSelectorIconImg != null)
                {
                    foodSelectorIconImg.sprite = selectedEntry.Icon;
                    foodSelectorIconImg.enabled = selectedEntry.Icon != null;
                    foodSelectorIconImg.color = hasStock ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                }

                if (foodSelectorPrefBg != null && foodSelectorPrefText != null)
                {
                    foodSelectorPrefBg.gameObject.SetActive(true);
                    ResolveFoodPreferenceStyle(selectedEntry.Preference, out _, out string pLabel, out Color pFill, out Color pBorder, out Color pFg);
                    foodSelectorPrefBg.SetStyleColors(pFill, pBorder, 1.2f);
                    foodSelectorPrefText.text = pLabel;
                    foodSelectorPrefText.color = pFg;
                }
            }
        }

        if (foodPickerOverlay != null && foodPickerOverlay.activeSelf)
        {
            RefreshFoodPickerList(entries);
        }

        if (feedButton != null && feedButtonText != null)
        {
            bool canFeedSelected = selectedEntry != null && selectedEntry.Stock > 0 && currentSatiety < 100;
            feedButton.interactable = canFeedSelected;

            if (!canFeedSelected)
            {
                feedButtonText.text = currentSatiety >= 100 ? "Full" : "Feed";
                LumiWorldUITheme.SetVectorPillButtonColors(feedButton, LumiWorldUITheme.Disabled, Color.clear, Color.white, 0f);
            }
            else if (selectedEntry.Preference == CreatureFoodPreference.Disliked)
            {
                feedButtonText.text = "Feed (0.5×)";
                LumiWorldUITheme.SetVectorPillButtonColors(feedButton, new Color(0.54f, 0.30f, 0.16f, 1f), Color.clear, Color.white, 0f);
            }
            else if (selectedEntry.Preference == CreatureFoodPreference.Favorite)
            {
                feedButtonText.text = "Feed (2×)";
                LumiWorldUITheme.SetVectorPillButtonColors(feedButton, LumiWorldUITheme.Primary, Color.clear, Color.white, 0f);
            }
            else
            {
                feedButtonText.text = "Feed";
                LumiWorldUITheme.SetVectorPillButtonColors(feedButton, LumiWorldUITheme.Primary, Color.clear, Color.white, 0f);
            }
        }
        if (medicineButton != null)
        {
            LumiWorldUITheme.SetVectorPillButtonColors(medicineButton, LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, LumiWorldUITheme.Text, 1.4f);
        }
    }

    private void BuildFoodPickerModal(Transform overlayParent)
    {
        foodPickerOverlay = new GameObject("P06_ChooseFoodModal", typeof(RectTransform), typeof(Image), typeof(Button));
        foodPickerOverlay.transform.SetParent(overlayParent, false);
        EconomyHUD.Stretch(foodPickerOverlay.GetComponent<RectTransform>());
        Image dimImg = foodPickerOverlay.GetComponent<Image>();
        dimImg.color = LumiWorldUITheme.Backdrop;
        dimImg.raycastTarget = true;
        foodPickerOverlay.AddComponent<ResourceUIInputBlocker>();
        Button dimBtn = foodPickerOverlay.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        dimBtn.onClick.AddListener(CloseFoodPickerModal);

        const float modalW = 500f;
        const float modalH = 476f;
        var modalBg = LumiWorldUITheme.CreateVectorSurface(
            foodPickerOverlay.transform,
            "ChooseFoodDialog",
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            radius: 22f,
            borderThickness: 1.5f,
            shadowDepth: 6f,
            shadowAlpha: 0.24f,
            fullCapsule: false,
            raycastTarget: true);
        foodPickerPanelRect = modalBg.rectTransform;
        foodPickerPanelRect.anchorMin = foodPickerPanelRect.anchorMax = foodPickerPanelRect.pivot = new Vector2(0.5f, 0.5f);
        foodPickerPanelRect.anchoredPosition = Vector2.zero;
        foodPickerPanelRect.sizeDelta = new Vector2(modalW, modalH);
        modalBg.gameObject.AddComponent<ResourceUIInputBlocker>();

        TextMeshProUGUI titleTxt = LumiWorldUITheme.CreateLabel(foodPickerPanelRect, "Title", "Choose food", 22f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(titleTxt.rectTransform, new Vector2(26f, -12f), new Vector2(360f, 36f));

        foodPickerSubText = LumiWorldUITheme.CreateLabel(foodPickerPanelRect, "Subtitle", "Tap a food item to select for feeding", 12.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        foodPickerSubText.fontStyle = FontStyles.Normal;
        SetTopLeft(foodPickerSubText.rectTransform, new Vector2(26f, -46f), new Vector2(390f, 18f));

        CreateCloseButton(foodPickerPanelRect, new Vector2(-20f, -16f), CloseFoodPickerModal, 34f);

        GameObject div = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
        div.transform.SetParent(foodPickerPanelRect, false);
        SetTopLeft(div.GetComponent<RectTransform>(), new Vector2(24f, -70f), new Vector2(modalW - 48f, 2f));
        div.GetComponent<Image>().color = LumiWorldUITheme.Inset;
        div.GetComponent<Image>().raycastTarget = false;

        var wellBg = LumiWorldUITheme.CreateVectorSurface(
            foodPickerPanelRect,
            "FoodListWell",
            LumiWorldUITheme.Well,
            LumiWorldUITheme.Edge,
            radius: 16f,
            borderThickness: 1.2f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: false,
            raycastTarget: true);
        SetTopLeft(wellBg.rectTransform, new Vector2(24f, -84f), new Vector2(modalW - 48f, 368f));

        GameObject scrollObj = new GameObject("Scroll", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
        scrollObj.transform.SetParent(wellBg.transform, false);
        LumiWorldUITheme.Stretch(scrollObj.GetComponent<RectTransform>(), 8f);

        GameObject contentObj = new GameObject("Content", typeof(RectTransform));
        contentObj.transform.SetParent(scrollObj.transform, false);
        foodPickerListContent = contentObj.GetComponent<RectTransform>();
        foodPickerListContent.anchorMin = new Vector2(0f, 1f);
        foodPickerListContent.anchorMax = new Vector2(1f, 1f);
        foodPickerListContent.pivot = new Vector2(0.5f, 1f);
        foodPickerListContent.anchoredPosition = Vector2.zero;
        foodPickerListContent.sizeDelta = new Vector2(0f, 340f);

        ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
        sr.viewport = scrollObj.GetComponent<RectTransform>();
        sr.content = foodPickerListContent;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 28f;

        foodPickerOverlay.SetActive(false);
    }

    private void OpenFoodPickerModal()
    {
        if (foodPickerOverlay == null || currentSelectedResident == null) return;
        HideBadgeTooltip();
        CloseRankPopover();
        GameAudioManager.Instance?.PlayClick();

        if (foodPickerSubText != null && creatureNameText != null)
        {
            foodPickerSubText.text = $"{creatureNameText.text} · Select food for manual feeding";
        }

        var entries = CollectSortedFoodOptions(out _);
        lastRenderedFoodListSignature = null;
        RefreshFoodPickerList(entries);

        foodPickerOverlay.SetActive(true);
        foodPickerOverlay.transform.SetAsLastSibling();
    }

    private void CloseFoodPickerModal()
    {
        if (foodPickerOverlay != null && foodPickerOverlay.activeSelf)
        {
            foodPickerOverlay.SetActive(false);
        }
    }

    private void RefreshFoodPickerList(List<CreatureFoodOptionEntry> entries)
    {
        if (foodPickerListContent == null || currentSelectedResident == null) return;

        string speciesId = currentSelectedResident.speciesId;
        var sigSb = new System.Text.StringBuilder();
        sigSb.Append(speciesId);
        foreach (var e in entries)
        {
            sigSb.Append('|').Append(e.FoodId).Append(':').Append(e.Stock).Append(':').Append((int)e.Preference);
        }
        string signature = sigSb.ToString();

        if (signature != lastRenderedFoodListSignature)
        {
            lastRenderedFoodListSignature = signature;
            ResourceUIGraphics.Clear(foodPickerListContent);
            foodPickerSelectionBorders.Clear();

            const float cardW = 428f;
            const float cardH = 64f;
            const float gap = 8f;
            float y = 2f;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                bool hasStock = entry.Stock > 0;
                Color rowFill = hasStock ? LumiWorldUITheme.Surface : new Color(0.95f, 0.93f, 0.90f, 0.85f);

                var rowBg = LumiWorldUITheme.CreateVectorSurface(
                    foodPickerListContent,
                    "FoodOpt_" + entry.FoodId,
                    rowFill,
                    LumiWorldUITheme.Edge,
                    radius: 16f,
                    borderThickness: 1.2f,
                    shadowDepth: 1.5f,
                    shadowAlpha: 0.08f,
                    fullCapsule: false,
                    raycastTarget: true);
                RectTransform rowRt = rowBg.rectTransform;
                SetTopLeft(rowRt, new Vector2(4f, -y), new Vector2(cardW, cardH));

                var icBoxBg = LumiWorldUITheme.CreateVectorSurface(
                    rowRt,
                    "IconBox",
                    LumiWorldUITheme.Slot,
                    LumiWorldUITheme.Edge,
                    radius: 12f,
                    borderThickness: 1f,
                    shadowDepth: 0f,
                    shadowAlpha: 0f,
                    fullCapsule: false,
                    raycastTarget: false);
                SetTopLeft(icBoxBg.rectTransform, new Vector2(10f, -10f), new Vector2(44f, 44f));

                if (entry.Icon != null)
                {
                    GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                    icObj.transform.SetParent(icBoxBg.transform, false);
                    LumiWorldUITheme.Stretch(icObj.GetComponent<RectTransform>(), 4f);
                    Image icImg = icObj.GetComponent<Image>();
                    icImg.sprite = entry.Icon;
                    icImg.preserveAspect = true;
                    icImg.color = hasStock ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                    icImg.raycastTarget = false;
                }

                // Name width strictly clamped (64..294 = 230px), clear of badge (310..416)
                Color titleCol = hasStock ? LumiWorldUITheme.Text : LumiWorldUITheme.Muted;
                TextMeshProUGUI nameTmp = LumiWorldUITheme.CreateLabel(rowRt, "Name", entry.Name, 14.5f, titleCol, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
                SetTopLeft(nameTmp.rectTransform, new Vector2(64f, -10f), new Vector2(230f, 22f));

                int gainRounded = Mathf.Max(1, Mathf.RoundToInt((float)entry.SatietyGain));
                string subStr = hasStock ? $"Bag: {entry.Stock}  ·  +{gainRounded}% fullness" : $"Empty  ·  +{gainRounded}% fullness";
                TextMeshProUGUI subTmp = LumiWorldUITheme.CreateLabel(rowRt, "Sub", subStr, 12f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
                subTmp.fontStyle = FontStyles.Normal;
                SetTopLeft(subTmp.rectTransform, new Vector2(64f, -34f), new Vector2(230f, 18f));

                ResolveFoodPreferenceStyle(entry.Preference, out _, out string pLabel, out Color pFill, out Color pBorder, out Color pFg);
                var badgeBg = LumiWorldUITheme.CreateVectorSurface(
                    rowRt,
                    "PrefBadge",
                    pFill,
                    pBorder,
                    radius: 13f,
                    borderThickness: 1.2f,
                    shadowDepth: 0f,
                    shadowAlpha: 0f,
                    fullCapsule: true,
                    raycastTarget: false);
                RectTransform bRt = badgeBg.rectTransform;
                bRt.anchorMin = bRt.anchorMax = bRt.pivot = new Vector2(1f, 0.5f);
                bRt.anchoredPosition = new Vector2(-12f, 0f);
                bRt.sizeDelta = new Vector2(106f, 26f);

                TextMeshProUGUI bTxt = LumiWorldUITheme.CreateLabel(bRt, "Label", pLabel, 11.2f, pFg, headingFont: true, align: TextAlignmentOptions.Center);
                LumiWorldUITheme.StretchHorizontal(bTxt.rectTransform, 4f);

                var selOutline = LumiWorldUITheme.CreateVectorOutline(rowRt, radius: 16f, thickness: 2.5f);
                foodPickerSelectionBorders[entry.FoodId] = selOutline;

                Button btn = rowBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = rowBg;
                LumiWorldUITheme.ApplyButtonDisabledNeutral(btn);
                rowBg.gameObject.AddComponent<DialogButtonJuice>();
                string capturedId = entry.FoodId;
                btn.onClick.AddListener(() =>
                {
                    selectedFeedFoodId = capturedId;
                    GameAudioManager.Instance?.PlayClick();
                    CloseFoodPickerModal();
                    RefreshPanel2(false);
                });

                y += cardH + gap;
            }

            foodPickerListContent.sizeDelta = new Vector2(0f, Mathf.Max(340f, y + 4f));
        }

        foreach (var kv in foodPickerSelectionBorders)
        {
            if (kv.Value != null)
            {
                kv.Value.enabled = string.Equals(kv.Key, selectedFeedFoodId, StringComparison.Ordinal);
            }
        }
    }

    private void BuildBadgeTooltip(Transform overlayParent)
    {
        var tipBg = LumiWorldUITheme.CreateVectorSurface(
            overlayParent,
            "P06_BadgeTooltip",
            new Color(0.16f, 0.14f, 0.12f, 0.96f),
            new Color(0.42f, 0.37f, 0.32f, 1f),
            radius: 12f,
            borderThickness: 1.2f,
            shadowDepth: 4f,
            shadowAlpha: 0.24f,
            fullCapsule: false,
            raycastTarget: false);
        badgeTooltipRect = tipBg.rectTransform;
        badgeTooltipRect.anchorMin = badgeTooltipRect.anchorMax = new Vector2(0.5f, 0.5f);
        badgeTooltipRect.pivot = new Vector2(0.5f, 0f);
        badgeTooltipRect.sizeDelta = new Vector2(262f, 64f);

        badgeTooltipTitle = LumiWorldUITheme.CreateLabel(badgeTooltipRect, "Title", "", 12f, new Color(0.98f, 0.89f, 0.67f, 1f), headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(badgeTooltipTitle.rectTransform, new Vector2(12f, -8f), new Vector2(238f, 17f));

        badgeTooltipBody = LumiWorldUITheme.CreateLabel(badgeTooltipRect, "Body", "", 11.5f, new Color(0.96f, 0.94f, 0.90f, 1f), headingFont: false, align: TextAlignmentOptions.TopLeft, wrap: true);
        badgeTooltipBody.fontStyle = FontStyles.Normal;
        SetTopLeft(badgeTooltipBody.rectTransform, new Vector2(12f, -26f), new Vector2(238f, 34f));

        badgeTooltipRect.gameObject.SetActive(false);
    }

    private void ShowBadgeTooltip(RectTransform anchorPill, string title, string desc)
    {
        if (badgeTooltipRect == null || anchorPill == null || badgeTooltipTitle == null || badgeTooltipBody == null) return;
        badgeTooltipTitle.text = title ?? string.Empty;
        badgeTooltipBody.text = desc ?? string.Empty;

        badgeTooltipRect.gameObject.SetActive(true);
        badgeTooltipRect.SetAsLastSibling();
        badgeTooltipBody.ForceMeshUpdate();
        float bodyH = Mathf.Clamp(Mathf.Ceil(badgeTooltipBody.GetPreferredValues(desc ?? string.Empty, 238f, 0f).y), 18f, 64f);
        float tipH = 36f + bodyH;
        badgeTooltipRect.sizeDelta = new Vector2(262f, tipH);

        RectTransform parentRt = badgeTooltipRect.parent as RectTransform;
        if (parentRt != null)
        {
            Vector3[] corners = new Vector3[4];
            anchorPill.GetWorldCorners(corners);
            Vector3 topMidWorld = (corners[1] + corners[2]) * 0.5f;
            Vector2 localPt = parentRt.InverseTransformPoint(topMidWorld);

            float halfParentW = Mathf.Max(80f, parentRt.rect.width * 0.5f - 140f);
            float maxTopY = Mathf.Max(40f, parentRt.rect.height * 0.5f - tipH - 12f);
            float clampedX = Mathf.Clamp(localPt.x, -halfParentW, halfParentW);
            float posY = localPt.y + 8f;
            if (posY > maxTopY)
            {
                Vector3 botMidWorld = (corners[0] + corners[3]) * 0.5f;
                Vector2 botLocal = parentRt.InverseTransformPoint(botMidWorld);
                posY = botLocal.y - tipH - 8f;
            }
            badgeTooltipRect.anchoredPosition = new Vector2(clampedX, posY);
        }

        var tipGraphic = badgeTooltipRect.GetComponent<RoundedCapsuleGraphic>();
        if (tipGraphic != null) tipGraphic.SetAllDirty();
    }

    private void HideBadgeTooltip()
    {
        if (badgeTooltipRect != null && badgeTooltipRect.gameObject.activeSelf)
        {
            badgeTooltipRect.gameObject.SetActive(false);
        }
    }

    private sealed class P06BadgeTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private RectTransform targetRect;
        private string titleText;
        private string descText;
        private Action<RectTransform, string, string> onEnter;
        private Action onExit;

        public void Configure(
            RectTransform target,
            string title,
            string desc,
            Action<RectTransform, string, string> enterCb,
            Action exitCb)
        {
            targetRect = target;
            titleText = title;
            descText = desc;
            onEnter = enterCb;
            onExit = exitCb;
        }

        public void OnPointerEnter(PointerEventData eventData) => onEnter?.Invoke(targetRect, titleText, descText);
        public void OnPointerExit(PointerEventData eventData) => onExit?.Invoke();
        private void OnDisable() => onExit?.Invoke();
    }

    private static Sprite GetSelectionOutlineSprite()
    {
        return LumiWorldUITheme.GetBorderedSurfaceSprite("SelOutline_R20_S2.5", Color.clear, LumiWorldUITheme.Primary, 20, 2.5f);
    }

    #endregion

    #region Action Buttons

    private void OnFeedClicked()
    {
        if (currentSelectedResident == null || currentHabitat == null) return;
        var production = ResourceProductionRuntime.Instance;
        if (production == null || production.CareSettings == null) return;

        string foodId = !string.IsNullOrEmpty(selectedFeedFoodId)
            ? selectedFeedFoodId
            : production.CareSettings.FoodResourceId;
        ResourceData foodData = ResourceCatalog.Find(foodId);
        string foodName = ResourceInventoryUIPresentation.LocalizeResourceName(foodId, foodData != null ? foodData.resourceName : "food");

        bool fed = production.TryManualFeed(currentHabitat.habitatId, currentSelectedResident.individualId,
            foodId, out int unitsFed, out var choice, out string reason);

        string feedback;
        Color toastCol;
        if (fed)
        {
            if (choice != null && choice.Preference == CreatureFoodPreference.Favorite)
            {
                feedback = $"Loves {foodName}! Fed {unitsFed} (2× fullness)";
                toastCol = LumiWorldUITheme.Success;
            }
            else if (choice != null && choice.Preference == CreatureFoodPreference.Disliked)
            {
                feedback = $"Dislikes {foodName}! Fed {unitsFed} (0.5× fullness)";
                toastCol = LumiWorldUITheme.Warning;
            }
            else
            {
                feedback = $"Fed {unitsFed} {foodName}.";
                toastCol = LumiWorldUITheme.Success;
            }
        }
        else
        {
            feedback = reason;
            toastCol = LumiWorldUITheme.Error;
        }

        ShowFeedback(feedback, toastCol);
        RefreshPanel1();
        RefreshPanel2(false);
    }

    private void OnReturnToDeckClicked()
    {
        if (currentSelectedResident == null || currentHabitat == null) return;
        string habitatId = currentHabitat.habitatId;
        string individualId = currentSelectedResident.individualId;

        if (!CreatureRecall.CanRecall(habitatId, individualId, out string reason))
        {
            ShowFeedback(reason, LumiWorldUITheme.Error);
            return;
        }

        string creatureName = creatureNameText != null && !string.IsNullOrEmpty(creatureNameText.text)
            ? creatureNameText.text
            : "this creature";
        GameDialogUI.ShowConfirm(
            $"Return {creatureName} to your card deck?\n" +
            "Its rank, name, care progress, fullness and stored food stay with it and come back when you place the card again. " +
            "The placement fee is not refunded.",
            () =>
            {
                if (CreatureRecall.TryRecall(habitatId, individualId, out _, out string failReason))
                {
                    CloseDetailPanelOnly();
                    RefreshPanel1();
                }
                else
                {
                    ShowFeedback(failReason, LumiWorldUITheme.Error);
                }
            },
            title: "Return to Deck",
            confirmText: "Return");
    }

    private void OnMedicineClicked()
    {
        if (currentSelectedResident == null) return;
        ShowFeedback("Treatment is still in development.", LumiWorldUITheme.Warning);
    }

    private void OnRankUpClicked()
    {
        if (currentSelectedResident == null || CreatureCareManager.Instance == null) return;

        HabitatPlacementIdentity identity = null;
        if (currentSelectedAnimal != null)
        {
            identity = currentSelectedAnimal.GetComponentInParent<HabitatPlacementIdentity>();
        }

        if (CreatureCareManager.Instance.TryRankUp(currentSelectedAnimal, identity, out string resultInfo))
        {
            if (currentSelectedResident.qualityRank == CreatureQualityRank.RankI)
                currentSelectedResident.qualityRank = CreatureQualityRank.RankII;
            else if (currentSelectedResident.qualityRank == CreatureQualityRank.RankII)
                currentSelectedResident.qualityRank = CreatureQualityRank.RankIII;

            ShowFeedback(resultInfo, LumiWorldUITheme.Success);
            CloseRankPopover();
            RefreshPanel1();
            RefreshPanel2(false);
        }
        else
        {
            ShowFeedback(resultInfo, LumiWorldUITheme.Error);
        }
    }

    private void ShowFeedback(string msg, Color col)
    {
        if (feedbackNotifyText == null) return;
        feedbackNotifyText.text = msg;

        if (feedbackNotifyBg != null)
        {
            bool show = !string.IsNullOrEmpty(msg);
            feedbackNotifyBg.gameObject.SetActive(show);
            if (show)
            {
                Color fill, border, fg;
                if (col == LumiWorldUITheme.Warning)
                {
                    fill = new Color(0.99f, 0.92f, 0.84f, 1f);
                    border = new Color(0.83f, 0.50f, 0.16f, 1f);
                    fg = new Color(0.56f, 0.28f, 0.03f, 1f);
                }
                else if (col == LumiWorldUITheme.Error)
                {
                    fill = new Color(0.99f, 0.89f, 0.88f, 1f);
                    border = new Color(0.75f, 0.30f, 0.26f, 1f);
                    fg = new Color(0.55f, 0.15f, 0.12f, 1f);
                }
                else
                {
                    fill = new Color(0.89f, 0.94f, 0.87f, 1f);
                    border = new Color(0.42f, 0.60f, 0.34f, 1f);
                    fg = new Color(0.15f, 0.36f, 0.11f, 1f);
                }
                feedbackNotifyBg.SetStyleColors(fill, border, 1.3f);
                feedbackNotifyBg.color = Color.white;
                feedbackNotifyText.color = fg;
            }
        }
        else
        {
            feedbackNotifyText.color = col;
        }

        if (feedbackFadeRoutine != null) StopCoroutine(feedbackFadeRoutine);
        feedbackFadeRoutine = StartCoroutine(FadeFeedbackRoutine());
    }

    private IEnumerator FadeFeedbackRoutine()
    {
        yield return new WaitForSeconds(3.0f);
        if (feedbackNotifyText != null)
        {
            feedbackNotifyText.text = "";
        }
        if (feedbackNotifyBg != null)
        {
            feedbackNotifyBg.gameObject.SetActive(false);
        }
    }

    private AnimalIndividual FindAnimalIndividual(string individualId, string speciesId)
    {
        var allAnimals = FindObjectsByType<AnimalIndividual>(FindObjectsInactive.Exclude);
        foreach (var a in allAnimals)
        {
            if (a == null) continue;
            if (string.Equals(CreatureCareManager.KeyOf(a, null), individualId, StringComparison.Ordinal) ||
                string.Equals(a.UniqueID, individualId, StringComparison.OrdinalIgnoreCase)) return a;
            if (a.SpeciesData != null && string.Equals(a.SpeciesData.speciesID, speciesId, StringComparison.OrdinalIgnoreCase)) return a;
        }
        return null;
    }

    private void OnRenameClicked()
    {
        if (currentSelectedResident == null) return;
        var resData = HabitatCreaturePanelStyle.ResolveCreatureData(currentSelectedResident.speciesId);
        string defaultName = !string.IsNullOrEmpty(resData.displayName) ? resData.displayName : resData.canonicalAvt;
        string curName = GetCreatureName(currentSelectedResident, defaultName);

        if (renameInputField != null)
        {
            renameInputField.text = curName;
            renameInputField.ActivateInputField();
        }

        if (renameModal != null)
        {
            renameModal.SetActive(true);
            renameModal.transform.SetAsLastSibling();
        }
    }

    private void CloseRenameModal()
    {
        if (renameModal != null)
        {
            renameModal.SetActive(false);
        }
    }

    private void OnConfirmRename()
    {
        if (currentSelectedResident == null)
        {
            CloseRenameModal();
            return;
        }

        string newName = renameInputField != null ? renameInputField.text.Trim() : "";
        if (!string.IsNullOrEmpty(newName))
        {
            SaveCreatureName(currentSelectedResident, newName);
            if (creatureNameText != null)
            {
                creatureNameText.text = newName;
            }
            RefreshPanel1();
            ShowFeedback($"Renamed to: {newName}", LumiWorldUITheme.Success);
        }

        CloseRenameModal();
    }

    private static string CapitalizeName(string str)
    {
        if (string.IsNullOrEmpty(str)) return str;
        if (str.Length == 1) return char.ToUpperInvariant(str[0]).ToString();
        return char.ToUpperInvariant(str[0]) + str.Substring(1);
    }

    private string GetCreatureName(HabitatResident resident, string fallback)
    {
        if (resident == null) return CapitalizeName(fallback ?? "Creature");
        if (!string.IsNullOrEmpty(resident.customName))
        {
            return CapitalizeName(resident.customName);
        }

        string saved = CreatureCareManager.Instance != null ? CreatureCareManager.Instance.GetCustomName(resident.individualId) : null;
        if (string.IsNullOrEmpty(saved))
        {
            string legacyKey = $"CreatureCustomName_{resident.individualId}";
            saved = PlayerPrefs.GetString(legacyKey, "");
            if (!string.IsNullOrEmpty(saved) && CreatureCareManager.Instance != null && !WorldLaunch.IsVisit)
            {
                CreatureCareManager.Instance.SetCustomName(resident.individualId, saved);
                PlayerPrefs.DeleteKey(legacyKey);
                PlayerPrefs.Save();
            }
        }
        if (!string.IsNullOrEmpty(saved))
        {
            resident.customName = saved;
            return CapitalizeName(saved);
        }

        string finalName = !string.IsNullOrEmpty(fallback) ? fallback : resident.speciesId;
        return CapitalizeName(finalName);
    }

    private void SaveCreatureName(HabitatResident resident, string newName)
    {
        if (resident == null || WorldLaunch.IsVisit) return;
        resident.customName = newName;
        if (CreatureCareManager.Instance != null) CreatureCareManager.Instance.SetCustomName(resident.individualId, newName);
    }

    #endregion
}
