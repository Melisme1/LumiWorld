using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LumiWorld.Acs;
using LumiWorld.Acs.TimeSystem;
using LumiWorld.Economy.Crafting;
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
    private const float P05HealthRowHeight = 34f;
    private const float P05PanelBaseHeight = 582f + P05HealthRowHeight;
    private const float P05AlertHeight = 52f;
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
    private RectTransform biomeHealthRowRect;
    private TextMeshProUGUI biomeHealthValueText;
    private RectTransform biomeHealthFillRect;
    private Image biomeHealthFillImg;
    private RectTransform disasterAlertRect;
    private TextMeshProUGUI disasterAlertTitleText;
    private TextMeshProUGUI disasterAlertSubtitleText;
    private bool lastDisasterBannerVisible;
    private RectTransform wildPackAlertRect;
    private RectTransform harmonyDiscordRect;
    private RectTransform dormantPhaseAlertRect;
    private TextMeshProUGUI dormantPhaseTitleText;
    private TextMeshProUGUI dormantPhaseSubtitleText;
    private RectTransform residentsHeaderRect;
    private TextMeshProUGUI residentsHeaderText;
    private RectTransform creatureGridRoot;
    private RectTransform hybridAuraSectionRoot;
    private TextMeshProUGUI hybridAuraHeaderText;
    private RectTransform productionHeaderRect;
    private RectTransform changeResourceBtnRect;
    private RectTransform resourceSlotsRoot;
    private Button changeResourceBtn;
    private Button harvestAllButton;
    private TextMeshProUGUI harvestAllButtonText;
    private Image harvestAllIconImg;

    // Panel 2 (P-06): Centered Creature Care Popup
    private const float P06PanelWidth = 376f;
    private const float P06PanelHeight = 614f;

    private GameObject detailPopupOverlay;
    private RectTransform panelDetailRect;
    private RoundedCapsuleGraphic portraitStageBg;
    private Image stageGradientBg;
    private Image portraitAuraRaysImg;
    private Image portraitGlowImg;
    private Image portraitPedestalGlowImg;
    private Image portraitPedestalRingImg;
    private readonly List<Image> portraitSparkles = new List<Image>();
    private Image rarityAccentBar;
    private TextMeshProUGUI rarityChipText;
    private Image creatureArtImg;
    private TextMeshProUGUI creatureNameText;
    private TextMeshProUGUI creatureMetaText;
    private Button renameButton;
    private RectTransform renameButtonRect;
    private Button returnToDeckButton;

    // Status Pill, Header Star Crest & Direct Enhance Button
    private RoundedCapsuleGraphic statusBadgeGraphic;
    private TextMeshProUGUI statusBadgeText;
    private Button rankPillButton;
    private readonly List<Image> rankStarIcons = new List<Image>();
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
    private RoundedCapsuleGraphic fullnessCardBg;
    private RectTransform hungerThresholdMarkerRect;
    private TextMeshProUGUI hungerHintLabel;
    private TextMeshProUGUI hungerTimerLabel;
    private RectTransform careCardRect;
    private RoundedCapsuleGraphic careCardBg;
    private TextMeshProUGUI careProgressLabel;
    private RectTransform careFillRect;
    private Image careFillImg;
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
    private RectTransform hungerFillRect;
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
    private MissingFoodRecipePrompt.HoverTooltipController recipeTooltipController;
    private GameObject missingFoodRecipeModal;

    // P-06 Herbal Treat / Cure Illness Modal
    private GameObject treatOverlay;
    private RectTransform treatPanelRect;
    private TextMeshProUGUI treatTitleText;
    private TextMeshProUGUI treatSubText;
    private TextMeshProUGUI treatCareLabel;
    private Image treatCareFill;
    private TextMeshProUGUI treatRarityHintLabel;
    private TextMeshProUGUI treatFooterTipText;
    private string lastTreatModalSignature;
    private RectTransform treatListContainer;

    // P-06 FC-Online Style Rank Enhancement Modal (5 Fodder Slots)
    private GameObject enhanceOverlay;
    private RectTransform enhancePanelRect;
    private TextMeshProUGUI enhanceTitleText;
    private TextMeshProUGUI enhanceSubtitleText;
    private RoundedCapsuleGraphic enhanceOldRankPill;
    private readonly List<Image> enhanceOldStarIcons = new List<Image>();
    private Image enhanceArrowImg;
    private RoundedCapsuleGraphic enhanceNewRankPill;
    private readonly List<Image> enhanceNewStarIcons = new List<Image>();
    private TextMeshProUGUI enhanceChanceLabel;
    private RectTransform enhanceChanceFillRect;
    private Image enhanceChanceFill;
    private RoundedCapsuleGraphic enhanceCareBonusBg;
    private TextMeshProUGUI enhanceChanceBreakdownText;
    private TextMeshProUGUI enhanceSlotsCountText;
    private RectTransform enhanceSlotsRow;
    private RectTransform enhanceWellRect;
    private RectTransform enhanceFodderListContent;
    private RectTransform enhanceMatHeaderRect;
    private RectTransform enhanceCoinChipRoot;
    private RectTransform enhanceCostRow;
    private Button enhanceClearBtn;
    private Button enhanceConfirmBtn;
    private TextMeshProUGUI enhanceConfirmBtnText;
    private RankEnhancementEffectOverlay enhanceCeremonyOverlay;
    private Coroutine rankPillPulseRoutine;
    private readonly List<CardData> selectedEnhanceFodders = new List<CardData>();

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
    private readonly List<GameObject> spawnedAuraEntries = new List<GameObject>();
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
        if (HybridAuraResolver.TryGetActive(out var auraResolver))
        {
            auraResolver.OnActiveHybridEffectsChanged += HandleHybridEffectsChanged;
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
        if (HybridAuraResolver.TryGetActive(out var auraResolver))
        {
            auraResolver.OnActiveHybridEffectsChanged -= HandleHybridEffectsChanged;
        }
    }

    private void HandleHybridEffectsChanged()
    {
        if (IsOpen && currentHabitat != null)
        {
            RefreshPanel1();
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
        if (enhanceCeremonyOverlay != null) enhanceCeremonyOverlay.DismissImmediate();
        if (panelDetailRect != null) panelDetailRect.gameObject.SetActive(true);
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
        if (enhanceCeremonyOverlay != null) enhanceCeremonyOverlay.DismissImmediate();
        if (panelDetailRect != null) panelDetailRect.gameObject.SetActive(true);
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

        BuildBiomeHealthStrip();

        disasterAlertRect = CreateProductionAlert("DisasterAlertBanner", "Active Disaster (-100%)",
            "Cool with Rain before HP hits 0%", P05ResidentsWidth - 48f);
        if (disasterAlertRect != null)
        {
            var tTr = disasterAlertRect.Find("Title");
            var sTr = disasterAlertRect.Find("Subtitle");
            if (tTr != null) disasterAlertTitleText = tTr.GetComponent<TextMeshProUGUI>();
            if (sTr != null) disasterAlertSubtitleText = sTr.GetComponent<TextMeshProUGUI>();
        }

        wildPackAlertRect = CreateProductionAlert("WildPackAlertBanner", "Wild Pack disruption (-100%)",
            "Calm the Alpha creature to resume", 252f);
        harmonyDiscordRect = CreateProductionAlert("HarmonyDiscordBanner", "Ecological Discord (-100%)",
            "Separate Passive and Aggressive creatures to resume", P05ResidentsWidth - 48f);

        dormantPhaseAlertRect = CreateProductionAlert("DormantPhaseBanner", "Dormant Phase (0%)",
            "Resting off-phase — wait or cast Solumbra Shift to awaken", P05ResidentsWidth - 48f);
        if (dormantPhaseAlertRect != null)
        {
            var bgImg = dormantPhaseAlertRect.GetComponent<Image>();
            if (bgImg != null)
            {
                bgImg.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite(
                    "P05_DormantAlert_R14",
                    new Color(0.93f, 0.94f, 0.99f, 1f),
                    new Color(0.55f, 0.58f, 0.84f, 1f),
                    14, 1.4f);
            }
            var tTr = dormantPhaseAlertRect.Find("Title");
            var sTr = dormantPhaseAlertRect.Find("Subtitle");
            if (tTr != null)
            {
                dormantPhaseTitleText = tTr.GetComponent<TextMeshProUGUI>();
                if (dormantPhaseTitleText != null) dormantPhaseTitleText.color = new Color(0.24f, 0.27f, 0.58f, 1f);
            }
            if (sTr != null)
            {
                dormantPhaseSubtitleText = sTr.GetComponent<TextMeshProUGUI>();
                if (dormantPhaseSubtitleText != null) dormantPhaseSubtitleText.color = new Color(0.32f, 0.35f, 0.56f, 1f);
            }
        }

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

        // --- 2.5 HYBRID AURA & BUFF SECTION (Epic / Legend resident & 1-Biome neighbor protection) ---
        GameObject auraSecObj = new GameObject("HybridAuraSection", typeof(RectTransform));
        auraSecObj.transform.SetParent(panelListRect, false);
        hybridAuraSectionRoot = auraSecObj.GetComponent<RectTransform>();
        SetTopLeft(hybridAuraSectionRoot, new Vector2(16f, -234f), new Vector2(P05ResidentsWidth, 0f));

        hybridAuraHeaderText = CreateLabel(hybridAuraSectionRoot, "HybridAuraHeader", "Aura & Buffs", 13f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        hybridAuraHeaderText.overflowMode = TextOverflowModes.Overflow;
        SetTopLeft(hybridAuraHeaderText.rectTransform, new Vector2(0f, 0f), new Vector2(P05ResidentsWidth, 20f));
        auraSecObj.SetActive(false);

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

    private void BuildBiomeHealthStrip()
    {
        var rowObj = new GameObject("BiomeHealthRow", typeof(RectTransform));
        rowObj.transform.SetParent(panelListRect, false);
        biomeHealthRowRect = rowObj.GetComponent<RectTransform>();
        SetTopLeft(biomeHealthRowRect, new Vector2(16f, -74f), new Vector2(P05ResidentsWidth, 28f));

        var lbl = CreateLabel(biomeHealthRowRect, "HealthLabel", "Biome Health", 11.5f, LumiWorldUITheme.Muted, true, TextAlignmentOptions.MidlineLeft);
        SetTopLeft(lbl.rectTransform, new Vector2(2f, 0f), new Vector2(130f, 16f));

        biomeHealthValueText = CreateLabel(biomeHealthRowRect, "HealthValue", "100% · Healthy", 11.5f, new Color(0.24f, 0.56f, 0.28f, 1f), true, TextAlignmentOptions.MidlineRight);
        SetTopLeft(biomeHealthValueText.rectTransform, new Vector2(132f, 0f), new Vector2(P05ResidentsWidth - 134f, 16f));

        var trackObj = new GameObject("HealthTrack", typeof(RectTransform), typeof(Image), typeof(Mask));
        trackObj.transform.SetParent(biomeHealthRowRect, false);
        var trackRect = trackObj.GetComponent<RectTransform>();
        SetTopLeft(trackRect, new Vector2(2f, -18f), new Vector2(P05ResidentsWidth - 4f, 8f));
        var trackImg = trackObj.GetComponent<Image>();
        trackImg.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite("BiomeHealthPill4", Color.white, Color.clear, radius: 4, borderThickness: 0f);
        trackImg.type = Image.Type.Sliced;
        trackImg.color = new Color(0.86f, 0.84f, 0.80f, 1f);
        trackImg.raycastTarget = false;
        trackObj.GetComponent<Mask>().showMaskGraphic = true;

        var fillObj = new GameObject("HealthFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackRect, false);
        biomeHealthFillRect = fillObj.GetComponent<RectTransform>();
        biomeHealthFillRect.anchorMin = new Vector2(0f, 0f);
        biomeHealthFillRect.anchorMax = new Vector2(1f, 1f);
        biomeHealthFillRect.offsetMin = Vector2.zero;
        biomeHealthFillRect.offsetMax = Vector2.zero;
        biomeHealthFillImg = fillObj.GetComponent<Image>();
        biomeHealthFillImg.sprite = null;
        biomeHealthFillImg.type = Image.Type.Simple;
        biomeHealthFillImg.color = new Color(0.30f, 0.67f, 0.34f, 1f);
        biomeHealthFillImg.raycastTarget = false;
    }

    private bool RefreshBiomeHealthStrip()
    {
        if (currentHabitat == null) return false;
        DisasterRuntimeManager.BiomeHealthSummary summary = DisasterRuntimeManager.TryGetActive(out var dMgr)
            ? dMgr.GetHabitatHealthSummary(currentHabitat)
            : new DisasterRuntimeManager.BiomeHealthSummary { AverageHealth = 100f, MinHealth = 100f, ProductionMultiplier = 1f };

        float hp = Mathf.Clamp(summary.AverageHealth, 0f, 100f);
        float hpFrac = hp / 100f;

        Color barCol = hp > 65f
            ? new Color(0.30f, 0.67f, 0.34f, 1f)
            : (hp > 30f ? new Color(0.90f, 0.58f, 0.16f, 1f) : new Color(0.84f, 0.24f, 0.20f, 1f));

        if (biomeHealthFillRect != null)
            biomeHealthFillRect.anchorMax = new Vector2(Mathf.Clamp01(hpFrac), 1f);
        if (biomeHealthFillImg != null)
            biomeHealthFillImg.color = barCol;

        if (biomeHealthValueText != null)
        {
            string stateTag = summary.HasActiveDisaster
                ? DisasterCatalog.DisplayName(summary.DominantDisaster)
                : (hp >= 99f ? "Healthy" : "Recovering");
            biomeHealthValueText.text = $"{Mathf.RoundToInt(hp)}% · {stateTag}";
            biomeHealthValueText.color = barCol;
        }

        if (summary.HasActiveDisaster && disasterAlertTitleText != null && disasterAlertSubtitleText != null)
        {
            int penaltyPct = Mathf.RoundToInt((1f - Mathf.Clamp01(summary.ProductionMultiplier)) * 100f);
            string name = DisasterCatalog.DisplayName(summary.DominantDisaster);
            string hexTag = summary.TotalTileCount > 0 ? $"{summary.AffectedTileCount}/{summary.TotalTileCount} hex" : "";
            disasterAlertTitleText.text = penaltyPct > 0
                ? $"{name} (-{penaltyPct}% · {hexTag})"
                : $"{name} ({hexTag})";

            int secs = Mathf.CeilToInt(summary.RemainingSeconds);
            disasterAlertSubtitleText.text = secs > 0
                ? $"{secs}s left · {summary.ActionHint}"
                : summary.ActionHint;
        }

        return summary.HasActiveDisaster;
    }

    private RectTransform CreateProductionAlert(string name, string title, string subtitle, float labelWidth)
    {
        GameObject banner = new GameObject(name, typeof(RectTransform), typeof(Image));
        banner.transform.SetParent(panelListRect, false);
        var rect = banner.GetComponent<RectTransform>();
        SetTopLeft(rect, new Vector2(16f, -(76f + P05HealthRowHeight)), new Vector2(P05ResidentsWidth, 44f));

        Image background = banner.GetComponent<Image>();
        background.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite(
            "P05_WildAlert_R14",
            new Color(0.99f, 0.92f, 0.90f, 1f),
            new Color(0.79f, 0.30f, 0.24f, 1f),
            14,
            1.4f);
        background.type = Image.Type.Sliced;
        background.color = Color.white;
        LumiWorldUITheme.AddSoftElevation(banner, 2f, 0.12f);

        GameObject iconObj = new GameObject("WarnIcon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(rect, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(10f, 0f);
        iconRect.sizeDelta = new Vector2(22f, 22f);
        Image iconImg = iconObj.GetComponent<Image>();
        iconImg.sprite = LumiWorldUITheme.StatusLowSprite;
        iconImg.preserveAspect = true;
        iconImg.color = Color.white;
        iconImg.raycastTarget = false;

        TextMeshProUGUI titleLabel = CreateLabel(
            rect,
            "Title",
            title,
            12.5f,
            new Color(0.56f, 0.14f, 0.10f, 1f),
            true,
            TextAlignmentOptions.MidlineLeft);
        SetTopLeft(titleLabel.rectTransform, new Vector2(38f, -4f), new Vector2(labelWidth, 19f));

        var subtitleLabel = CreateLabel(
            rect,
            "Subtitle",
            subtitle,
            11f,
            new Color(0.46f, 0.24f, 0.20f, 1f),
            false,
            TextAlignmentOptions.MidlineLeft);
        SetTopLeft(subtitleLabel.rectTransform, new Vector2(38f, -22f), new Vector2(labelWidth, 17f));
        banner.SetActive(false);
        return rect;
    }

    private bool IsCurrentSolumbraHabitatDormant()
    {
        if (currentHabitat == null || currentHabitat.island != HabitatIsland.Solumbra) return false;
        var dayNight = GlobalDayNightRuntime.Instance;
        if (dayNight == null) return false;
        return !HabitatDataRules.IsBiomeActiveForPhase(currentHabitat.affinity, dayNight.IsNight);
    }

    private void UpdatePanel1DynamicLayout(int residentCount, bool isDisrupted, bool discord, bool hasDisaster, float auraSectionHeight, bool isDormant = false)
    {
        if (disasterAlertRect != null)
            disasterAlertRect.gameObject.SetActive(hasDisaster);
        if (wildPackAlertRect != null)
            wildPackAlertRect.gameObject.SetActive(isDisrupted && !hasDisaster);
        if (harmonyDiscordRect != null)
            harmonyDiscordRect.gameObject.SetActive(discord && !isDisrupted && !hasDisaster);

        bool showDormant = isDormant && !hasDisaster && !isDisrupted && !discord;
        if (dormantPhaseAlertRect != null)
        {
            dormantPhaseAlertRect.gameObject.SetActive(showDormant);
            if (showDormant)
            {
                bool isNight = GlobalDayNightRuntime.Instance != null && GlobalDayNightRuntime.Instance.IsNight;
                if (dormantPhaseTitleText != null)
                    dormantPhaseTitleText.text = isNight ? "Dormant at Night (0%)" : "Dormant at Day (0%)";
                if (dormantPhaseSubtitleText != null)
                    dormantPhaseSubtitleText.text = isNight
                        ? "Day biome sleeping — wait for Dawn or cast Solumbra Shift"
                        : "Night biome sleeping — wait for Dusk or cast Solumbra Shift";
            }
        }
        lastDisasterBannerVisible = hasDisaster;

        float alertY = (hasDisaster || isDisrupted || discord || showDormant) ? P05AlertHeight : 0f;
        float baseOffset = P05HealthRowHeight + alertY;
        float extraY = residentCount >= 4 ? P05ResidentsExtraRowHeight : 0f;
        float auraDelta = auraSectionHeight > 0.5f ? auraSectionHeight + 10f : 0f;

        if (panelListRect != null)
        {
            panelListRect.sizeDelta = new Vector2(P05PanelWidth, P05PanelBaseHeight + alertY + extraY + auraDelta);
        }
        if (residentsHeaderRect != null)
        {
            residentsHeaderRect.anchoredPosition = new Vector2(16f, -(80f + baseOffset));
        }
        if (creatureGridRoot != null)
        {
            creatureGridRoot.anchoredPosition = new Vector2(16f, -(106f + baseOffset));
            creatureGridRoot.sizeDelta = new Vector2(P05ResidentsWidth, P05ResidentsBaseHeight + extraY);
        }
        if (hybridAuraSectionRoot != null)
        {
            hybridAuraSectionRoot.anchoredPosition = new Vector2(16f, -(234f + baseOffset + extraY));
            hybridAuraSectionRoot.sizeDelta = new Vector2(P05ResidentsWidth, auraSectionHeight);
        }
        if (productionHeaderRect != null)
        {
            productionHeaderRect.anchoredPosition = new Vector2(16f, -(252f + baseOffset + extraY + auraDelta));
        }
        if (changeResourceBtnRect != null)
        {
            changeResourceBtnRect.anchoredPosition = new Vector2(-16f, -(250f + baseOffset + extraY + auraDelta));
        }
        if (resourceSlotsRoot != null)
        {
            resourceSlotsRoot.anchoredPosition = new Vector2(16f, -(286f + baseOffset + extraY + auraDelta));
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

    private TextMeshProUGUI auraTooltipText;

    private float RefreshHybridAuraSection()
    {
        if (auraTooltipText != null) auraTooltipText.transform.parent.gameObject.SetActive(false);
        foreach (var entry in spawnedAuraEntries)
        {
            if (entry == null) continue;
            entry.SetActive(false);
            Destroy(entry);
        }
        spawnedAuraEntries.Clear();

        if (hybridAuraSectionRoot == null || currentHabitat == null) return 0f;

        BiomeHybridAuraSummary summary = HybridAuraResolver.TryGetActive(out var resolver)
            ? resolver.GetBiomeSummary(currentHabitat.habitatId)
            : null;
        bool hasEffects = summary != null && summary.HasAnyDisplayableEntry;
        hybridAuraSectionRoot.gameObject.SetActive(hasEffects);
        if (!hasEffects) return 0f;

        const float rowPitch = 38f;
        float cursorY = -22f;
        if (summary.ResidentEffect != null)
        {
            CreateHybridAuraRow(summary.ResidentEffect, cursorY, false);
            cursorY -= rowPitch;
        }

        if (summary.NeighborLegendEffects != null)
        {
            foreach (var effect in summary.NeighborLegendEffects)
            {
                if (effect == null) continue;
                CreateHybridAuraRow(effect, cursorY, true);
                cursorY -= rowPitch;
            }
        }

        return -cursorY;
    }

    private void CreateHybridAuraRow(ActiveHybridEffectViewModel effect, float y, bool isNeighbor)
    {
        var row = new GameObject("HybridEffect", typeof(RectTransform), typeof(Image), typeof(EventTrigger));
        row.transform.SetParent(hybridAuraSectionRoot, false);
        var rect = row.GetComponent<RectTransform>();
        SetTopLeft(rect, new Vector2(0f, y), new Vector2(P05ResidentsWidth, 34f));

        var background = row.GetComponent<Image>();
        background.sprite = LumiWorldUITheme.SurfaceSprite;
        background.type = Image.Type.Sliced;
        Color accent = effect.Theme != null ? effect.Theme.primaryColor : LumiWorldUITheme.Surface;
        background.color = Color.Lerp(LumiWorldUITheme.Surface, accent, 0.20f);

        var icon = new GameObject("EffectIcon", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(rect, false);
        SetTopLeft(icon.GetComponent<RectTransform>(), new Vector2(8f, -3f), new Vector2(28f, 28f));
        var image = icon.GetComponent<Image>();
        image.sprite = LumiWorldUITheme.HybridAuraIcon(effect.SpeciesId, effect.PrimaryAffinity);
        image.preserveAspect = true;
        image.raycastTarget = false;

        string status = effect.IsEffectActive ? "Active" : "Inactive";
        var label = CreateLabel(rect, "EffectName", effect.EffectTitle, 11f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        SetTopLeft(label.rectTransform, new Vector2(44f, 0f), new Vector2(P05ResidentsWidth - 110f, 34f));
        string rowStatus = isNeighbor ? "Nearby" : status;
        var statusLabel = CreateLabel(rect, "EffectStatus", rowStatus, 9f,
            effect.IsEffectActive ? new Color(0.19f, 0.40f, 0.19f) : LumiWorldUITheme.Muted,
            false, TextAlignmentOptions.Center);
        SetTopLeft(statusLabel.rectTransform, new Vector2(P05ResidentsWidth - 63f, 0f), new Vector2(56f, 34f));

        string details = effect.EffectShortDesc;
        if (isNeighbor) details += $"\nSource biome: {effect.HostAffinity}.";
        if (effect.IsSuppressedByDuplicateApex) details += "\nOnly one Apex effect can be active in this biome.";
        else if (!effect.IsEffectActive) details += $"\nPlace in {effect.PrimaryAffinity} to activate.";
        string tooltip = $"<b>{effect.DisplayName} · {effect.Tier}</b>\n{details}";
        var trigger = row.GetComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => ShowAuraTooltip(rect, tooltip));
        trigger.triggers.Add(enter);
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ =>
        {
            if (auraTooltipText != null) auraTooltipText.transform.parent.gameObject.SetActive(false);
        });
        trigger.triggers.Add(exit);

        spawnedAuraEntries.Add(row);
    }

    private void ShowAuraTooltip(RectTransform row, string text)
    {
        if (auraTooltipText == null)
        {
            var tooltip = new GameObject("HybridEffectTooltip", typeof(RectTransform), typeof(Image));
            tooltip.transform.SetParent(panelListRect, false);
            var background = tooltip.GetComponent<Image>();
            background.sprite = LumiWorldUITheme.SurfaceSprite;
            background.type = Image.Type.Sliced;
            background.color = new Color(0.17f, 0.15f, 0.12f, 0.98f);
            background.raycastTarget = false;
            auraTooltipText = CreateLabel(tooltip.GetComponent<RectTransform>(), "Details", "", 11f,
                Color.white, false, TextAlignmentOptions.MidlineLeft);
            auraTooltipText.raycastTarget = false;
            auraTooltipText.textWrappingMode = TextWrappingModes.Normal;
        }

        const float width = P05ResidentsWidth;
        auraTooltipText.text = text;
        float height = Mathf.Ceil(auraTooltipText.GetPreferredValues(text, width - 20f, 0f).y) + 16f;
        var tooltipRect = (RectTransform)auraTooltipText.transform.parent;
        tooltipRect.SetAsLastSibling();
        Vector2 topLeft = hybridAuraSectionRoot.anchoredPosition + row.anchoredPosition;
        SetTopLeft(tooltipRect, topLeft + new Vector2(0f, height + 4f), new Vector2(width, height));
        SetTopLeft(auraTooltipText.rectTransform, new Vector2(10f, -8f), new Vector2(width - 20f, height - 16f));
        tooltipRect.gameObject.SetActive(true);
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

        // --- 1. HEADER: Boxless 5-Star Row Above Ink Creature Name + Inline [Pencil] + Subtitle + [Return] [Close] ---
        GameObject rankHitObj = new GameObject("RankPill", typeof(RectTransform), typeof(Image), typeof(Button), typeof(DialogButtonJuice));
        rankHitObj.transform.SetParent(panelDetailRect, false);
        SetTopLeft(rankHitObj.GetComponent<RectTransform>(), new Vector2(20f, -12f), new Vector2(110f, 19f));
        Image rankHitImg = rankHitObj.GetComponent<Image>();
        rankHitImg.color = new Color(1f, 1f, 1f, 0f);
        rankHitImg.raycastTarget = true;

        CreateStarRow(rankHitObj.transform, "Stars", 5, 17.5f, 3.5f, rankStarIcons, addOutline: false, padLeft: 0);

        rankPillButton = rankHitObj.GetComponent<Button>();
        rankPillButton.targetGraphic = rankHitImg;
        rankPillButton.transition = Selectable.Transition.None;
        rankPillButton.onClick.AddListener(OnRankUpClicked);

        creatureNameText = LumiWorldUITheme.CreateLabel(panelDetailRect, "CreatureName", "Petaluff", 21f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        creatureNameText.enableAutoSizing = true;
        creatureNameText.fontSizeMin = 15f;
        creatureNameText.fontSizeMax = 21f;
        creatureNameText.overflowMode = TextOverflowModes.Ellipsis;
        SetTopLeft(creatureNameText.rectTransform, new Vector2(20f, -32f), new Vector2(186f, 26f));

        Button nameClickBtn = creatureNameText.gameObject.AddComponent<Button>();
        nameClickBtn.transition = Selectable.Transition.None;
        nameClickBtn.onClick.AddListener(OnRenameClicked);

        creatureMetaText = LumiWorldUITheme.CreateLabel(panelDetailRect, "CreatureMeta", "Bloomfield · Primary", 11.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        creatureMetaText.fontStyle = FontStyles.Normal;
        SetTopLeft(creatureMetaText.rectTransform, new Vector2(20f, -59f), new Vector2(220f, 16f));

        var ebBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "EditBtn",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 11f,
            borderThickness: 1.2f,
            shadowDepth: 1f,
            shadowAlpha: 0.10f,
            fullCapsule: true,
            raycastTarget: true);
        renameButtonRect = ebBg.rectTransform;
        SetTopLeft(renameButtonRect, new Vector2(120f, -34f), new Vector2(22f, 22f));

        GameObject ebIcObj = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
        ebIcObj.transform.SetParent(renameButtonRect, false);
        RectTransform ebIcRect = ebIcObj.GetComponent<RectTransform>();
        ebIcRect.anchorMin = ebIcRect.anchorMax = ebIcRect.pivot = new Vector2(0.5f, 0.5f);
        ebIcRect.sizeDelta = new Vector2(11f, 11f);
        Image ebIcImg = ebIcObj.GetComponent<Image>();
        ebIcImg.sprite = LumiWorldUITheme.Glyph("Pencil");
        ebIcImg.preserveAspect = true;
        ebIcImg.color = LumiWorldUITheme.Muted;
        ebIcImg.raycastTarget = false;

        renameButton = ebBg.gameObject.AddComponent<Button>();
        renameButton.targetGraphic = ebBg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(renameButton);
        renameButton.onClick.AddListener(OnRenameClicked);
        ebBg.gameObject.AddComponent<DialogButtonJuice>();

        // Nút đưa con thú về bộ bài (giữ nguyên chỉ số và thức ăn), đứng trái nút đóng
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
        rtRect.anchoredPosition = new Vector2(-56f, -20f);
        rtRect.sizeDelta = new Vector2(72f, 30f);

        TextMeshProUGUI rtLabel = LumiWorldUITheme.CreateLabel(rtRect, "Label", "Return", 12f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.StretchHorizontal(rtLabel.rectTransform, 4f);
        rtLabel.raycastTarget = false;

        returnToDeckButton = rtBg.gameObject.AddComponent<Button>();
        returnToDeckButton.targetGraphic = rtBg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(returnToDeckButton);
        returnToDeckButton.onClick.AddListener(OnReturnToDeckClicked);
        rtBg.gameObject.AddComponent<DialogButtonJuice>();

        CreateCloseButton(panelDetailRect, new Vector2(-18f, -20f), CloseDetailPanelOnly, 30f);

        // --- 2. CREATURE PORTRAIT STAGE (336 x 120) with Rounded Clipping Mask, Rarity Gradient, Rays, Pedestal, Sparkles & Editorial Rarity ---
        portraitStageBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "CreatureDisplayStage",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 16f,
            borderThickness: 1.6f,
            shadowDepth: 2.5f,
            shadowAlpha: 0.12f,
            fullCapsule: false,
            raycastTarget: false);
        RectTransform mRect = portraitStageBg.rectTransform;
        SetTopLeft(mRect, new Vector2(20f, -79f), new Vector2(contentW, 120f));

        GameObject fxClipObj = new GameObject("StageFXClip", typeof(RectTransform), typeof(Image), typeof(Mask));
        fxClipObj.transform.SetParent(portraitStageBg.transform, false);
        RectTransform fxClipRt = fxClipObj.GetComponent<RectTransform>();
        fxClipRt.anchorMin = Vector2.zero;
        fxClipRt.anchorMax = Vector2.one;
        fxClipRt.offsetMin = new Vector2(1.5f, 1.5f);
        fxClipRt.offsetMax = new Vector2(-1.5f, -1.5f);
        Image fxMaskImg = fxClipObj.GetComponent<Image>();
        fxMaskImg.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite("StageClip_R15", Color.white, Color.clear, 15, 0f);
        fxMaskImg.type = Image.Type.Sliced;
        fxMaskImg.color = Color.white;
        fxMaskImg.raycastTarget = false;
        Mask fxMask = fxClipObj.GetComponent<Mask>();
        fxMask.showMaskGraphic = false;
        Transform fxParent = fxClipObj.transform;

        GameObject gradObj = new GameObject("StageGradientBg", typeof(RectTransform), typeof(Image));
        gradObj.transform.SetParent(fxParent, false);
        EconomyHUD.Stretch(gradObj.GetComponent<RectTransform>());
        stageGradientBg = gradObj.GetComponent<Image>();
        stageGradientBg.sprite = GetOrCreateStageGradientSprite();
        stageGradientBg.color = Color.clear;
        stageGradientBg.raycastTarget = false;

        GameObject raysObj = new GameObject("AuraRays", typeof(RectTransform), typeof(Image));
        raysObj.transform.SetParent(fxParent, false);
        RectTransform raysRt = raysObj.GetComponent<RectTransform>();
        raysRt.anchorMin = raysRt.anchorMax = raysRt.pivot = new Vector2(0.5f, 0.44f);
        raysRt.sizeDelta = new Vector2(236f, 236f);
        portraitAuraRaysImg = raysObj.GetComponent<Image>();
        portraitAuraRaysImg.sprite = GetOrCreateSunburstRaysSprite();
        portraitAuraRaysImg.color = Color.clear;
        portraitAuraRaysImg.raycastTarget = false;

        GameObject glowObj = new GameObject("PortraitGlow", typeof(RectTransform), typeof(Image));
        glowObj.transform.SetParent(fxParent, false);
        RectTransform glowRt = glowObj.GetComponent<RectTransform>();
        glowRt.anchorMin = glowRt.anchorMax = glowRt.pivot = new Vector2(0.5f, 0.45f);
        glowRt.sizeDelta = new Vector2(220f, 114f);
        portraitGlowImg = glowObj.GetComponent<Image>();
        portraitGlowImg.sprite = GetOrCreateGlowSprite();
        portraitGlowImg.color = Color.clear;
        portraitGlowImg.raycastTarget = false;

        GameObject pedGlowObj = new GameObject("PedestalGlow", typeof(RectTransform), typeof(Image));
        pedGlowObj.transform.SetParent(fxParent, false);
        RectTransform pgRt = pedGlowObj.GetComponent<RectTransform>();
        pgRt.anchorMin = pgRt.anchorMax = pgRt.pivot = new Vector2(0.5f, 0.16f);
        pgRt.sizeDelta = new Vector2(168f, 36f);
        portraitPedestalGlowImg = pedGlowObj.GetComponent<Image>();
        portraitPedestalGlowImg.sprite = GetOrCreateGlowSprite();
        portraitPedestalGlowImg.color = Color.clear;
        portraitPedestalGlowImg.raycastTarget = false;

        GameObject pedRingObj = new GameObject("PedestalRing", typeof(RectTransform), typeof(Image));
        pedRingObj.transform.SetParent(fxParent, false);
        RectTransform prRt = pedRingObj.GetComponent<RectTransform>();
        prRt.anchorMin = prRt.anchorMax = prRt.pivot = new Vector2(0.5f, 0.15f);
        prRt.sizeDelta = new Vector2(142f, 26f);
        portraitPedestalRingImg = pedRingObj.GetComponent<Image>();
        portraitPedestalRingImg.sprite = GetOrCreatePedestalRingSprite();
        portraitPedestalRingImg.color = Color.clear;
        portraitPedestalRingImg.raycastTarget = false;

        GameObject artObj = new GameObject("CreatureArtwork", typeof(RectTransform), typeof(Image));
        artObj.transform.SetParent(portraitStageBg.transform, false);
        RectTransform artRect = artObj.GetComponent<RectTransform>();
        artRect.anchorMin = Vector2.zero;
        artRect.anchorMax = Vector2.one;
        artRect.offsetMin = new Vector2(14f, 13f);
        artRect.offsetMax = new Vector2(-14f, -9f);
        creatureArtImg = artObj.GetComponent<Image>();
        creatureArtImg.preserveAspect = true;
        creatureArtImg.raycastTarget = false;

        portraitSparkles.Clear();
        portraitSparkles.Add(CreateCornerSparkle(fxParent, "Sparkle_0", new Vector2(0.68f, 0.78f), Vector2.zero, 18f));
        portraitSparkles.Add(CreateCornerSparkle(fxParent, "Sparkle_1", new Vector2(0.30f, 0.70f), Vector2.zero, 14f));
        portraitSparkles.Add(CreateCornerSparkle(fxParent, "Sparkle_2", new Vector2(0.75f, 0.34f), Vector2.zero, 15f));
        portraitSparkles.Add(CreateCornerSparkle(fxParent, "Sparkle_3", new Vector2(0.24f, 0.32f), Vector2.zero, 12f));
        portraitSparkles.Add(CreateCornerSparkle(fxParent, "Sparkle_4", new Vector2(0.60f, 0.86f), Vector2.zero, 11f));

        // Style A Boxless Editorial Rarity: Clean Vertical Accent Bar + Letter-spaced Uppercase Typography (no box, no icon)
        GameObject rarRoot = new GameObject("RarityChip", typeof(RectTransform));
        rarRoot.transform.SetParent(portraitStageBg.transform, false);
        SetTopLeft(rarRoot.GetComponent<RectTransform>(), new Vector2(12f, -10f), new Vector2(130f, 18f));

        GameObject barObj = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
        barObj.transform.SetParent(rarRoot.transform, false);
        RectTransform barRt = barObj.GetComponent<RectTransform>();
        barRt.anchorMin = barRt.anchorMax = barRt.pivot = new Vector2(0f, 0.5f);
        barRt.anchoredPosition = Vector2.zero;
        barRt.sizeDelta = new Vector2(3f, 11f);
        rarityAccentBar = barObj.GetComponent<Image>();
        rarityAccentBar.color = new Color(0.56f, 0.49f, 0.40f, 1f);
        rarityAccentBar.raycastTarget = false;

        rarityChipText = LumiWorldUITheme.CreateLabel(rarRoot.transform, "Label", "COMMON", 10.5f, new Color(0.42f, 0.36f, 0.29f, 1f), headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        rarityChipText.characterSpacing = 12f;
        SetTopLeft(rarityChipText.rectTransform, new Vector2(8f, 0f), new Vector2(120f, 18f));
        rarityChipText.raycastTarget = false;

        // --- 3A. PRIMARY IDENTITY BAND: Status Pill (left) + Clean "Enhance" Button (right) ---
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
        SetTopLeft(statusBadgeGraphic.rectTransform, new Vector2(20f, -208f), new Vector2(96f, 28f));

        statusBadgeText = LumiWorldUITheme.CreateLabel(statusBadgeGraphic.transform, "Label", "Healthy", 12f, new Color(0.16f, 0.33f, 0.11f, 1f), headingFont: true, align: TextAlignmentOptions.Center);
        EconomyHUD.Stretch(statusBadgeText.rectTransform);
        statusBadgeText.rectTransform.offsetMin = new Vector2(10f, 0f);
        statusBadgeText.rectTransform.offsetMax = new Vector2(-10f, 0f);

        // Direct 1-click "Enhance" button right on P-06 Creature UI (clean text, no star icon)
        rankUpButton = LumiWorldUITheme.CreatePillButton(
            panelDetailRect,
            "RankUpBtn",
            "Enhance",
            null,
            primary: true,
            fontSize: 12.5f,
            onClick: OnRankUpClicked,
            out _,
            out _,
            out rankUpButtonText,
            radius: 14);
        RectTransform enhBtnRt = rankUpButton.GetComponent<RectTransform>();
        enhBtnRt.anchorMin = enhBtnRt.anchorMax = enhBtnRt.pivot = new Vector2(1f, 1f);
        enhBtnRt.anchoredPosition = new Vector2(-20f, -208f);
        enhBtnRt.sizeDelta = new Vector2(106f, 28f);
        rankUpButton.gameObject.AddComponent<DialogButtonJuice>();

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
        SetTopLeft(traitsCardRect, new Vector2(20f, -244f), new Vector2(contentW, 64f));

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

        // --- 4. FULLNESS CARD (336 x 78) ---
        fullnessCardBg = LumiWorldUITheme.CreateVectorSurface(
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
        fullnessCardRect = fullnessCardBg.rectTransform;
        SetTopLeft(fullnessCardRect, new Vector2(20f, -314f), new Vector2(contentW, 78f));

        TextMeshProUGUI fullTitle = LumiWorldUITheme.CreateLabel(fullnessCardRect, "FullnessLabel", "Fullness", 14f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(fullTitle.rectTransform, new Vector2(14f, -8f), new Vector2(88f, 20f));

        hungerProgressLabel = LumiWorldUITheme.CreateLabel(fullnessCardRect, "FullnessValue", "100 / 100", 13.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineRight);
        SetTopLeft(hungerProgressLabel.rectTransform, new Vector2(104f, -8f), new Vector2(contentW - 118f, 20f));

        float trackW = contentW - 28f;
        GameObject barTrack = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
        barTrack.transform.SetParent(fullnessCardRect, false);
        RectTransform btRect = barTrack.GetComponent<RectTransform>();
        SetTopLeft(btRect, new Vector2(14f, -33f), new Vector2(trackW, 12f));
        Image btImg = barTrack.GetComponent<Image>();
        btImg.sprite = LumiWorldUITheme.GetCapsuleSprite(12);
        btImg.type = Image.Type.Sliced;
        btImg.color = LumiWorldUITheme.Inset;
        btImg.raycastTarget = false;

        GameObject barFill = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        barFill.transform.SetParent(btRect, false);
        hungerFillRect = barFill.GetComponent<RectTransform>();
        EconomyHUD.Stretch(hungerFillRect);
        hungerFillImg = barFill.GetComponent<Image>();
        hungerFillImg.sprite = LumiWorldUITheme.GetCapsuleSprite(12);
        hungerFillImg.type = Image.Type.Sliced;
        hungerFillImg.color = LumiWorldUITheme.Success;
        hungerFillImg.raycastTarget = false;

        // Threshold notch indicating where the Low / Feed Zone begins (default 20%)
        GameObject markerObj = new GameObject("FeedThresholdMarker", typeof(RectTransform), typeof(Image));
        markerObj.transform.SetParent(fullnessCardRect, false);
        hungerThresholdMarkerRect = markerObj.GetComponent<RectTransform>();
        SetTopLeft(hungerThresholdMarkerRect, new Vector2(14f + trackW * 0.2f - 1f, -31.5f), new Vector2(2f, 15f));
        Image markerImg = markerObj.GetComponent<Image>();
        markerImg.color = new Color(0.24f, 0.20f, 0.16f, 0.55f);
        markerImg.raycastTarget = false;

        hungerHintLabel = LumiWorldUITheme.CreateLabel(fullnessCardRect, "FullnessHint", "Working normally", 11.2f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        hungerHintLabel.fontStyle = FontStyles.Normal;
        hungerHintLabel.overflowMode = TextOverflowModes.Ellipsis;
        SetTopLeft(hungerHintLabel.rectTransform, new Vector2(14f, -52f), new Vector2(trackW - 108f, 18f));

        hungerTimerLabel = LumiWorldUITheme.CreateLabel(fullnessCardRect, "FullnessTimer", "", 11.2f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineRight);
        SetTopLeft(hungerTimerLabel.rectTransform, new Vector2(14f + trackW - 104f, -52f), new Vector2(104f, 18f));

        // --- 4B. CARE PROGRESS CARD (336 x 44: clean Care gauge without noisy hint text) ---
        careCardBg = LumiWorldUITheme.CreateVectorSurface(
            panelDetailRect,
            "CareCard",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 14f,
            borderThickness: 1.2f,
            shadowDepth: 1.5f,
            shadowAlpha: 0.08f,
            fullCapsule: false,
            raycastTarget: false);
        careCardRect = careCardBg.rectTransform;
        SetTopLeft(careCardRect, new Vector2(20f, -398f), new Vector2(contentW, 44f));

        TextMeshProUGUI careTitle = LumiWorldUITheme.CreateLabel(careCardRect, "CareLabel", "Care", 13.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(careTitle.rectTransform, new Vector2(14f, -4f), new Vector2(88f, 18f));

        careProgressLabel = LumiWorldUITheme.CreateLabel(careCardRect, "CareValue", "0 / 100", 13f, new Color(0.76f, 0.42f, 0.10f, 1f), headingFont: true, align: TextAlignmentOptions.MidlineRight);
        SetTopLeft(careProgressLabel.rectTransform, new Vector2(contentW - 104f, -4f), new Vector2(90f, 18f));

        GameObject cBarTrack = new GameObject("CareTrack", typeof(RectTransform), typeof(Image));
        cBarTrack.transform.SetParent(careCardRect, false);
        RectTransform cbtRect = cBarTrack.GetComponent<RectTransform>();
        SetTopLeft(cbtRect, new Vector2(14f, -26f), new Vector2(trackW, 10f));
        Image cbtImg = cBarTrack.GetComponent<Image>();
        cbtImg.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        cbtImg.type = Image.Type.Sliced;
        cbtImg.color = LumiWorldUITheme.Inset;
        cbtImg.raycastTarget = false;

        GameObject cBarFill = new GameObject("CareFill", typeof(RectTransform), typeof(Image));
        cBarFill.transform.SetParent(cbtRect, false);
        careFillRect = cBarFill.GetComponent<RectTransform>();
        careFillRect.anchorMin = Vector2.zero;
        careFillRect.anchorMax = new Vector2(0f, 1f);
        careFillRect.offsetMin = Vector2.zero;
        careFillRect.offsetMax = Vector2.zero;
        careFillImg = cBarFill.GetComponent<Image>();
        careFillImg.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        careFillImg.type = Image.Type.Sliced;
        careFillImg.enabled = false;
        careFillImg.color = new Color(0.88f, 0.54f, 0.16f, 1f);
        careFillImg.raycastTarget = false;

        // --- 5. COMPACT FOOD SELECTOR CARD (Tap to open full Food Picker popup, matching P-07 Assign Food) ---
        TextMeshProUGUI foodHdr = LumiWorldUITheme.CreateLabel(panelDetailRect, "FoodHeader", "Feeding", 14.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        foodHeaderRect = foodHdr.rectTransform;
        SetTopLeft(foodHeaderRect, new Vector2(20f, -452f), new Vector2(96f, 20f));

        foodPrefSummaryText = LumiWorldUITheme.CreateLabel(panelDetailRect, "FoodPrefSummary", "", 12f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineRight);
        foodPrefSummaryRect = foodPrefSummaryText.rectTransform;
        SetTopLeft(foodPrefSummaryRect, new Vector2(120f, -452f), new Vector2(contentW - 100f, 20f));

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
        SetTopLeft(foodSelectorRect, new Vector2(20f, -476f), new Vector2(contentW, 62f));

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

        // --- 8. RENAME MODAL & FOOD PICKER MODAL & HOVER TOOLTIP (RankPopover removed — Enhance opens directly!) ---
        BuildRenameModal(panelDetailRect);

        BuildFoodPickerModal(detailPopupOverlay.transform);

        BuildTreatHerbalModal(detailPopupOverlay.transform);

        BuildEnhanceRankModal(detailPopupOverlay.transform);

        BuildBadgeTooltip(detailPopupOverlay.transform);
        recipeTooltipController = new MissingFoodRecipePrompt.HoverTooltipController(detailPopupOverlay.transform);

        detailPopupOverlay.SetActive(false);
    }

    private void BuildRankPopover(RectTransform parent)
    {
        // Legacy popover removed; Enhance button & Rank crest on P-06 open Enhance modal directly.
    }

    private void ToggleRankPopover()
    {
        OpenEnhanceRankModal();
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
    private string lastPanel1CareSignature;

    private static Sprite s_GlowSprite;
    private static Sprite s_StarSprite;
    private static Sprite s_SunburstRaysSprite;
    private static Sprite s_PedestalRingSprite;
    private static Sprite s_StageGradientSprite;

    private static Sprite GetOrCreateGlowSprite()
    {
        if (s_GlowSprite != null) return s_GlowSprite;
        const int sz = 64;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        float half = sz * 0.5f;
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                float a = d >= 1f ? 0f : Mathf.Pow(1f - d, 2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply(false, true);
        s_GlowSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
        return s_GlowSprite;
    }

    private static Sprite GetOrCreateStarSprite()
    {
        if (s_StarSprite != null) return s_StarSprite;
        const int sz = 40;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        float half = sz * 0.5f;
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dx = Mathf.Abs((x + 0.5f - half) / half);
                float dy = Mathf.Abs((y + 0.5f - half) / half);
                float spike = Mathf.Max(0f, 1f - (Mathf.Sqrt(dx) + Mathf.Sqrt(dy)));
                float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(spike * 1.6f + core * 0.6f)));
            }
        tex.Apply(false, true);
        s_StarSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
        return s_StarSprite;
    }

    private static Sprite GetOrCreateLitFivePointStarSprite() => LumiWorldUITheme.GetOrCreateLitFivePointStarSprite();

    private static Sprite GetOrCreateUnlitFivePointStarSprite() => LumiWorldUITheme.GetOrCreateUnlitFivePointStarSprite();

    private static Sprite GetOrCreateSunburstRaysSprite()
    {
        if (s_SunburstRaysSprite != null) return s_SunburstRaysSprite;
        const int sz = 128;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        float half = sz * 0.5f;
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float u = (x + 0.5f - half) / half;
                float v = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 1f) { tex.SetPixel(x, y, Color.clear); continue; }
                float ang = Mathf.Atan2(v, u);
                float beam = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(ang * 12f), 2.4f);
                float radFade = Mathf.Pow(1f - r, 1.45f) * Mathf.Clamp01(r * 3.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, beam * radFade));
            }
        tex.Apply(false, true);
        s_SunburstRaysSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
        return s_SunburstRaysSprite;
    }

    private static Sprite GetOrCreatePedestalRingSprite()
    {
        if (s_PedestalRingSprite != null) return s_PedestalRingSprite;
        const int w = 128, h = 48;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f - w * 0.5f) / (w * 0.5f);
                float v = (y + 0.5f - h * 0.5f) / (h * 0.5f);
                float r = Mathf.Sqrt(u * u + v * v);
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.14f, 2f));
                float fill = r < 0.76f ? (1f - r / 0.76f) * 0.35f : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(ring * 0.9f + fill)));
            }
        tex.Apply(false, true);
        s_PedestalRingSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return s_PedestalRingSprite;
    }

    private static Sprite GetOrCreateStageGradientSprite()
    {
        if (s_StageGradientSprite != null) return s_StageGradientSprite;
        const int w = 4, h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < h; y++)
        {
            float t = 1f - (float)y / (h - 1); // 1 at bottom, 0 at top
            float a = Mathf.Lerp(0.14f, 0.92f, Mathf.Pow(t, 1.25f));
            for (int x = 0; x < w; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply(false, true);
        s_StageGradientSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return s_StageGradientSprite;
    }

    private static void CreateStarRow(Transform parent, string name, int count, float starSize, float spacing, List<Image> outStars, bool addOutline = false, int padLeft = 8, TextAnchor? alignment = null)
    {
        outStars.Clear();
        GameObject rowObj = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowObj.transform.SetParent(parent, false);
        EconomyHUD.Stretch(rowObj.GetComponent<RectTransform>());
        var hlg = rowObj.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(padLeft, padLeft == 0 && alignment == TextAnchor.MiddleCenter ? 0 : 4, 0, 0);
        hlg.childAlignment = alignment ?? (padLeft < 6 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
        hlg.spacing = spacing;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        Sprite starSprite = GetOrCreateLitFivePointStarSprite();
        for (int i = 0; i < count; i++)
        {
            GameObject sObj = new GameObject($"Star_{i}", typeof(RectTransform), typeof(Image));
            sObj.transform.SetParent(rowObj.transform, false);
            sObj.GetComponent<RectTransform>().sizeDelta = new Vector2(starSize, starSize);
            Image img = sObj.GetComponent<Image>();
            img.sprite = starSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            outStars.Add(img);
        }
    }

    private static void ApplyStarFillState(List<Image> stars, int activeCount, Color litColor, Color unlitColor, bool hideUnlit = false)
    {
        Sprite litSp = GetOrCreateLitFivePointStarSprite();
        Sprite unlitSp = GetOrCreateUnlitFivePointStarSprite();
        for (int i = 0; i < stars.Count; i++)
        {
            Image star = stars[i];
            if (star == null) continue;
            bool lit = i < activeCount;
            if (hideUnlit)
            {
                star.gameObject.SetActive(lit);
                if (!lit) continue;
            }
            else
            {
                star.gameObject.SetActive(true);
            }
            star.sprite = lit ? litSp : unlitSp;
            star.color = lit ? Color.white : new Color(1f, 1f, 1f, 0.92f);
            float sc = lit ? 1.0f : 0.80f;
            star.rectTransform.localScale = new Vector3(sc, sc, 1f);
        }
    }

    private static void GetRarityTheme(HybridTier tier, out Color accentCol, out Color stageBorder, out Color stageBaseFill, out Color stageGradWash, out Color stageFxGlow)
    {
        switch (tier)
        {
            case HybridTier.Good:
                accentCol = new Color(0.13f, 0.54f, 0.30f, 1f);
                stageBorder = new Color(0.24f, 0.66f, 0.40f, 1f);
                stageBaseFill = new Color(0.95f, 0.99f, 0.96f, 1f);
                stageGradWash = new Color(0.70f, 0.92f, 0.76f, 1f);
                stageFxGlow = new Color(0.22f, 0.78f, 0.46f, 1f);
                break;
            case HybridTier.Epic:
                accentCol = new Color(0.45f, 0.21f, 0.75f, 1f);
                stageBorder = new Color(0.56f, 0.34f, 0.84f, 1f);
                stageBaseFill = new Color(0.97f, 0.95f, 1f, 1f);
                stageGradWash = new Color(0.84f, 0.72f, 0.98f, 1f);
                stageFxGlow = new Color(0.62f, 0.36f, 0.94f, 1f);
                break;
            case HybridTier.Legendary:
                accentCol = new Color(0.72f, 0.38f, 0.02f, 1f);
                stageBorder = new Color(0.88f, 0.56f, 0.12f, 1f);
                stageBaseFill = new Color(1f, 0.98f, 0.92f, 1f);
                stageGradWash = new Color(0.99f, 0.84f, 0.48f, 1f);
                stageFxGlow = new Color(0.96f, 0.68f, 0.14f, 1f);
                break;
            default:
                // Common: calm cool slate-stone palette so it clearly differs from warm Legendary gold
                accentCol = new Color(0.40f, 0.46f, 0.52f, 1f);
                stageBorder = new Color(0.66f, 0.72f, 0.78f, 1f);
                stageBaseFill = new Color(0.97f, 0.98f, 0.99f, 1f);
                stageGradWash = new Color(0.86f, 0.90f, 0.94f, 1f);
                stageFxGlow = new Color(0.58f, 0.70f, 0.80f, 1f);
                break;
        }
    }

    private static Image CreateCornerSparkle(Transform parent, string name, Vector2 anchor, Vector2 pos, float size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(size, size);
        Image img = go.GetComponent<Image>();
        img.sprite = GetOrCreateStarSprite();
        img.color = Color.clear;
        img.raycastTarget = false;
        return img;
    }

    private static void GetRankBadgeTheme(int rankNum, out Color fill, out Color border, out Color fg, out Color glowAccent)
    {
        if (rankNum <= 1)
        {
            fill = LumiWorldUITheme.Surface;
            border = new Color(0.76f, 0.72f, 0.66f, 1f);
            fg = LumiWorldUITheme.Text;
            glowAccent = new Color(0.86f, 0.80f, 0.70f, 1f);
        }
        else if (rankNum == 2)
        {
            fill = new Color(0.90f, 0.95f, 0.99f, 1f);
            border = new Color(0.32f, 0.58f, 0.82f, 1f);
            fg = new Color(0.14f, 0.28f, 0.44f, 1f);
            glowAccent = new Color(0.45f, 0.78f, 0.98f, 1f);
        }
        else if (rankNum == 3)
        {
            fill = new Color(0.99f, 0.94f, 0.80f, 1f);
            border = new Color(0.84f, 0.60f, 0.16f, 1f);
            fg = new Color(0.42f, 0.24f, 0.04f, 1f);
            glowAccent = new Color(1f, 0.82f, 0.30f, 1f);
        }
        else if (rankNum == 4)
        {
            fill = new Color(0.95f, 0.90f, 0.99f, 1f);
            border = new Color(0.58f, 0.34f, 0.82f, 1f);
            fg = new Color(0.30f, 0.12f, 0.48f, 1f);
            glowAccent = new Color(0.76f, 0.52f, 0.98f, 1f);
        }
        else
        {
            fill = new Color(1f, 0.93f, 0.76f, 1f);
            border = new Color(0.88f, 0.44f, 0.12f, 1f);
            fg = new Color(0.48f, 0.16f, 0.02f, 1f);
            glowAccent = new Color(1f, 0.66f, 0.22f, 1f);
        }
    }

    private void Update()
    {
        if (!IsOpen) return;
        SyncPanelsStageScale();

        if (detailPopupOverlay != null && detailPopupOverlay.activeSelf && currentSelectedResident != null)
        {
            float t = Time.unscaledTime;
            if (portraitAuraRaysImg != null && portraitAuraRaysImg.gameObject.activeSelf)
            {
                portraitAuraRaysImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, -t * 14f);
            }
            for (int i = 0; i < portraitSparkles.Count; i++)
            {
                Image sp = portraitSparkles[i];
                if (sp == null || !sp.gameObject.activeSelf) continue;
                float phase = i * 1.35f;
                float s = 0.72f + 0.36f * Mathf.Sin(t * 2.9f + phase);
                sp.rectTransform.localScale = new Vector3(s, s, 1f);
                sp.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(t * 1.4f + phase) * 20f);
            }
        }

        if (currentHabitat == null) return;
        if (Time.unscaledTime >= nextResourceRefresh)
        {
            nextResourceRefresh = Time.unscaledTime + 0.5f;
            RefreshResourceProductionSlots();
            string careSig = BuildPanel1CareSignature();
            if (!string.Equals(careSig, lastPanel1CareSignature, StringComparison.Ordinal))
            {
                RefreshPanel1();
            }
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

        bool nowHasDisaster = RefreshBiomeHealthStrip();
        if (nowHasDisaster != lastDisasterBannerVisible)
            RefreshPanel1();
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
        float auraSectionHeight = RefreshHybridAuraSection();
        bool discord = HabitatRuntimeManager.TryGetActive(out var manager) &&
            EcologicalHarmonyRules.EvaluateHabitat(currentHabitat,
                id => EcologicalHarmonyRules.ResolveTemperament(id, manager.Catalog)).isDiscord;
        bool hasDisaster = RefreshBiomeHealthStrip();
        bool isDormant = IsCurrentSolumbraHabitatDormant();
        UpdatePanel1DynamicLayout(currentResidents, isDisrupted, discord, hasDisaster, auraSectionHeight, isDormant);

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
        lastPanel1CareSignature = BuildPanel1CareSignature();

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

        bool nowHasDisaster = RefreshBiomeHealthStrip();
        if (nowHasDisaster != lastDisasterBannerVisible)
            RefreshPanel1();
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

        bool compact = cardH < 112f;
        float portraitSize = compact ? 50f : 54f;
        float portraitY = compact ? -3f : -4f;

        // Official zoomed portrait from Creatures/Portraits/
        Sprite portrait = HabitatCreaturePanelStyle.GetCreatureAvatar(resident.speciesId, resident.qualityRank);
        if (portrait != null)
        {
            GameObject avtObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            avtObj.transform.SetParent(rt, false);
            RectTransform avtRect = avtObj.GetComponent<RectTransform>();
            SetTopLeft(avtRect, new Vector2((cardW - portraitSize) * 0.5f, portraitY), new Vector2(portraitSize, portraitSize));
            Image avtImg = avtObj.GetComponent<Image>();
            avtImg.sprite = portrait;
            avtImg.preserveAspect = true;
            avtImg.raycastTarget = false;
        }

        // Bold earned gold stars directly above creature name (hide unlit dots on mini card so rank pops cleanly)
        int cardRankNum = Mathf.Clamp((int)resident.qualityRank, 1, 5);
        float starsY = compact ? -54f : -59f;
        float starSize = compact ? 13.5f : (cardRankNum >= 5 ? 13.5f : 15f);
        GameObject starsContainer = new GameObject("RankStarsRow", typeof(RectTransform));
        starsContainer.transform.SetParent(rt, false);
        SetTopLeft(starsContainer.GetComponent<RectTransform>(), new Vector2(4f, starsY), new Vector2(cardW - 8f, 16f));
        var cardStars = new List<Image>(5);
        CreateStarRow(starsContainer.transform, "Stars", 5, starSize, 2.5f, cardStars, addOutline: false, padLeft: 0, alignment: TextAnchor.MiddleCenter);
        ApplyStarFillState(
            cardStars,
            cardRankNum,
            Color.white,
            Color.white,
            hideUnlit: true);

        var resData = HabitatCreaturePanelStyle.ResolveCreatureData(resident.speciesId);
        string defaultName = !string.IsNullOrEmpty(resData.displayName) ? resData.displayName : resData.canonicalAvt;
        string cName = GetCreatureName(resident, defaultName);
        // Only use glyphs present in the UI font (U+25C6 diamond rendered as a missing-glyph square).
        HybridTier nameTier = CreatureEnhancementRules.ResolveRarityTier(resident.speciesId);
        if (nameTier >= HybridTier.Good)
        {
            GetRarityTheme(nameTier, out Color markCol, out _, out _, out _, out _);
            cName = $"<color=#{ColorUtility.ToHtmlStringRGB(markCol)}>★</color> " + cName;
        }

        float nameY = compact ? -70f : -76f;
        TextMeshProUGUI nameLbl = CreateLabel(rt, "Name", cName, compact ? 12.5f : 13f, LumiWorldUITheme.Text, true, TextAlignmentOptions.Center);
        nameLbl.enableAutoSizing = true;
        nameLbl.fontSizeMin = 10f;
        nameLbl.fontSizeMax = compact ? 12.5f : 13f;
        SetTopLeft(nameLbl.rectTransform, new Vector2(5f, nameY), new Vector2(cardW - 10f, 17f));

        // Status ("Working · X%" / "Low · X%" / "Hungry · 0%" / Illness / Recovering)
        var runtime = ResourceProductionRuntime.Instance;
        var hunger = runtime != null ? runtime.GetCareState(resident.individualId) : null;
        var illness = runtime != null ? runtime.GetIllnessState(resident.individualId) : null;
        float feedThreshold = runtime != null ? runtime.FeedWarningThreshold : 20f;
        int satietyPct = hunger != null ? Mathf.Clamp(Mathf.RoundToInt((float)hunger.Satiety), 0, 100) : 100;
        bool isHungry = hunger != null && hunger.Status == CreatureHungerStatus.Hungry;
        bool isLow = hunger != null && !isHungry && hunger.Satiety <= feedThreshold + 1e-4;
        bool isIll = illness != null && illness.IsIll;
        bool isRecovering = illness != null && illness.IsRecovering;
        bool isSleeping = IsCurrentSolumbraHabitatDormant();

        Color statusCol;
        string statusText;
        bool showAlertBadge;
        if (isIll)
        {
            statusCol = GetIllnessAccentColor(illness.Kind, illness.Severity);
            string shortIll = CreatureIllnessSettings.GetIllnessShortBadge(illness.Kind, illness.Severity);
            statusText = compact ? shortIll : $"{shortIll} · {satietyPct}%";
            showAlertBadge = true;
        }
        else if (isRecovering)
        {
            statusCol = new Color(0.12f, 0.54f, 0.46f, 1f);
            int recSec = Mathf.Max(1, Mathf.CeilToInt((float)illness.RecoverySecondsRemaining));
            statusText = $"Healing · {recSec}s";
            showAlertBadge = false;
        }
        else if (isSleeping)
        {
            statusCol = new Color(0.36f, 0.40f, 0.74f, 1f);
            statusText = "Sleeping · 0%";
            showAlertBadge = false;
        }
        else if (isHungry)
        {
            statusCol = LumiWorldUITheme.Error;
            statusText = "Hungry · 0%";
            showAlertBadge = true;
        }
        else if (isLow)
        {
            statusCol = LumiWorldUITheme.Warning;
            statusText = $"Low · {satietyPct}%";
            showAlertBadge = false;
        }
        else
        {
            statusCol = LumiWorldUITheme.Success;
            statusText = $"Working · {satietyPct}%";
            showAlertBadge = false;
        }

        float statusY = compact ? -87f : -94f;
        GameObject statusRow = new GameObject("StatusRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        statusRow.transform.SetParent(rt, false);
        RectTransform srRt = statusRow.GetComponent<RectTransform>();
        SetTopLeft(srRt, new Vector2(4f, statusY), new Vector2(cardW - 8f, 16f));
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
            statusText,
            10.5f,
            statusCol,
            true,
            TextAlignmentOptions.Center);
        statusLbl.rectTransform.sizeDelta = new Vector2(0f, 16f);

        if (showAlertBadge)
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
        else if (pendingAmount > 0 || isProducing)
        {
            // Hiện cả hai: số đã khai thác chờ thu và sản lượng mỗi phút (trước đây có hàng chờ thu thì ẩn mất sản lượng).
            string readyPart = pendingAmount > 0 ? $"×{pendingAmount} ready" : "0 ready";
            subStr = isProducing ? $"{readyPart} · {rate:0.##}/min" : readyPart;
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
        lastTreatModalSignature = null;
        if (feedbackNotifyBg != null) feedbackNotifyBg.gameObject.SetActive(false);
        CloseFoodPickerModal();
        CloseTreatHerbalModal();
        CloseEnhanceRankModal();
        CloseRankPopover();
        HideBadgeTooltip();

        if (detailPopupOverlay != null)
        {
            detailPopupOverlay.SetActive(true);
            detailPopupOverlay.transform.SetAsLastSibling();
            RefreshPanel2(true);
        }

        GameAudioManager.Instance?.PlayCreatureVoice(resident.speciesId, currentSelectedAnimal != null ? currentSelectedAnimal.name : null, 0.95f);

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
            LayoutCreatureNameAndEditButton();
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

        // Rarity determines Stage Color Palette (Border, Gradient Wash, Rays, Pedestal, Editorial Label);
        // Boxless 5-Star Rank (1..5) sits cleanly above CreatureName and scales Aura/Sparkle intensity.
        int rankNum = Mathf.Clamp((int)currentSelectedResident.qualityRank, 1, 5);
        HybridTier speciesTier = CreatureEnhancementRules.ResolveRarityTier(currentSelectedResident.speciesId);
        float tierFx = speciesTier >= HybridTier.Legendary ? 1.35f : (speciesTier >= HybridTier.Epic ? 1.1f : (speciesTier >= HybridTier.Good ? 0.9f : 0.55f));

        GetRarityTheme(speciesTier, out Color accentCol, out Color stBorder, out Color stBaseFill, out Color stGradWash, out Color stFxGlow);

        if (portraitStageBg != null)
        {
            float stBorderThick = speciesTier >= HybridTier.Legendary ? 3.2f : (speciesTier >= HybridTier.Epic ? 2.5f : (speciesTier >= HybridTier.Good ? 1.9f : 1.4f));
            portraitStageBg.SetStyleColors(stBaseFill, stBorder, stBorderThick);
        }
        if (stageGradientBg != null)
        {
            float gradAlpha = 0.62f + (rankNum - 1) * 0.08f;
            stageGradientBg.color = new Color(stGradWash.r, stGradWash.g, stGradWash.b, Mathf.Clamp01(gradAlpha));
        }
        if (portraitAuraRaysImg != null)
        {
            bool showRays = rankNum >= 2 || speciesTier >= HybridTier.Good;
            portraitAuraRaysImg.gameObject.SetActive(showRays);
            float rayAlpha = speciesTier >= HybridTier.Good
                ? 0.28f + (rankNum - 1) * 0.07f
                : 0.22f + Mathf.Max(0, rankNum - 2) * 0.08f;
            portraitAuraRaysImg.color = new Color(stFxGlow.r, stFxGlow.g, stFxGlow.b, Mathf.Clamp01(rayAlpha * tierFx));
        }
        if (portraitGlowImg != null)
        {
            float glowA = 0.34f + (rankNum - 1) * 0.10f;
            portraitGlowImg.color = new Color(stFxGlow.r, stFxGlow.g, stFxGlow.b, Mathf.Clamp01(glowA * tierFx));
        }
        if (portraitPedestalGlowImg != null)
        {
            portraitPedestalGlowImg.color = new Color(stFxGlow.r, stFxGlow.g, stFxGlow.b, Mathf.Clamp01((0.44f + (rankNum - 1) * 0.09f) * tierFx));
        }
        if (portraitPedestalRingImg != null)
        {
            portraitPedestalRingImg.color = new Color(stFxGlow.r, stFxGlow.g, stFxGlow.b, Mathf.Clamp01((0.56f + (rankNum - 1) * 0.10f) * tierFx));
        }

        int visibleSparkles = speciesTier >= HybridTier.Legendary ? portraitSparkles.Count : speciesTier >= HybridTier.Epic ? 5 : (rankNum >= 2 ? Mathf.Min(5, 2 + rankNum) : (speciesTier >= HybridTier.Good ? 3 : 2));
        for (int i = 0; i < portraitSparkles.Count; i++)
        {
            Image sp = portraitSparkles[i];
            if (sp == null) continue;
            bool active = i < visibleSparkles;
            sp.gameObject.SetActive(active);
            if (active)
            {
                float spAlpha = (i < 2 ? 0.94f : 0.80f);
                sp.color = new Color(stFxGlow.r, stFxGlow.g, stFxGlow.b, spAlpha);
            }
        }

        if (rarityChipText != null)
        {
            string rarityLabel = CreatureEnhancementRules.GetRarityLabel(speciesTier).ToUpperInvariant();
            rarityChipText.text = rarityLabel;
            rarityChipText.color = accentCol;
            if (rarityAccentBar != null)
                rarityAccentBar.color = accentCol;
        }

        Color litStarColor = new Color(1f, 0.80f, 0.20f, 1f);
        Color unlitStarColor = new Color(0.78f, 0.75f, 0.70f, 0.78f);
        ApplyStarFillState(rankStarIcons, rankNum, litStarColor, unlitStarColor, hideUnlit: false);

        string indId = currentSelectedResident.individualId;
        int care = CreatureCareManager.Instance != null ? CreatureCareManager.Instance.GetCareProgress(indId) : 100;
        var runtime = ResourceProductionRuntime.Instance;
        var hunger = runtime != null ? runtime.GetCareState(indId) : null;
        var illness = runtime != null ? runtime.GetIllnessState(indId) : null;
        float feedThreshold = runtime != null ? runtime.FeedWarningThreshold : 20f;
        int thresholdPct = Mathf.Clamp(Mathf.RoundToInt(feedThreshold), 0, 99);
        double exactSatiety = hunger != null ? Math.Max(0d, Math.Min(100d, hunger.Satiety)) : 100d;
        int satiety = Mathf.Clamp(Mathf.RoundToInt((float)exactSatiety), 0, 100);
        CreatureHungerStatus hungerStatus = hunger != null ? hunger.Status : CreatureHungerStatus.Healthy;
        bool isHungry = hungerStatus == CreatureHungerStatus.Hungry;
        bool isLowFullness = !isHungry && exactSatiety <= feedThreshold + 1e-4;

        if (hungerThresholdMarkerRect != null)
        {
            float trackW = (P06PanelWidth - 40f) - 28f;
            float clampedRatio = Mathf.Clamp01(feedThreshold / 100f);
            hungerThresholdMarkerRect.anchoredPosition = new Vector2(14f + trackW * clampedRatio - 1f, -31.5f);
            hungerThresholdMarkerRect.gameObject.SetActive(thresholdPct > 0);
        }

        string remStr = !isHungry && hunger != null ? FormatRemainingWorkDuration(hunger.WorkSecondsRemaining) : string.Empty;

        if (hungerProgressLabel != null)
        {
            hungerProgressLabel.text = $"{satiety} / 100";
            if (isHungry)
                hungerProgressLabel.color = LumiWorldUITheme.Error;
            else
                hungerProgressLabel.color = isLowFullness ? LumiWorldUITheme.Warning : LumiWorldUITheme.Text;
        }
        if (hungerFillImg != null)
        {
            float trackW = (P06PanelWidth - 40f) - 28f;
            SetCapsuleFillRatio(hungerFillRect, hungerFillImg, (float)(exactSatiety / 100d), 12f / Mathf.Max(1f, trackW));
            if (isHungry)
                hungerFillImg.color = LumiWorldUITheme.Error;
            else if (isLowFullness)
                hungerFillImg.color = LumiWorldUITheme.Warning;
            else
                hungerFillImg.color = LumiWorldUITheme.Success;
        }
        if (fullnessCardBg != null)
        {
            Color cardBorder = isHungry
                ? new Color(0.75f, 0.30f, 0.26f, 1f)
                : (isLowFullness ? new Color(0.83f, 0.54f, 0.27f, 1f) : LumiWorldUITheme.Edge);
            fullnessCardBg.SetStyleColors(LumiWorldUITheme.Surface, cardBorder, isHungry ? 1.5f : 1.2f);
        }
        if (hungerHintLabel != null)
        {
            float trackW = (P06PanelWidth - 40f) - 28f;
            bool hasTimer = !string.IsNullOrEmpty(remStr);
            hungerHintLabel.rectTransform.sizeDelta = new Vector2(hasTimer ? trackW - 108f : trackW, 18f);

            if (isHungry)
            {
                hungerHintLabel.text = "Stopped working! Feed to resume";
                hungerHintLabel.color = LumiWorldUITheme.Error;
            }
            else if (illness != null && illness.IsIll)
            {
                hungerHintLabel.text = "Paused (Ill) — cure to resume";
                hungerHintLabel.color = GetIllnessAccentColor(illness.Kind, illness.Severity);
            }
            else if (illness != null && illness.IsRecovering)
            {
                int recSec = Mathf.Max(1, Mathf.CeilToInt((float)illness.RecoverySecondsRemaining));
                hungerHintLabel.text = $"Recovering ({recSec}s) — resumes soon";
                hungerHintLabel.color = new Color(0.12f, 0.54f, 0.46f, 1f);
            }
            else if (isLowFullness)
            {
                hungerHintLabel.text = "Getting hungry — working";
                hungerHintLabel.color = LumiWorldUITheme.Warning;
            }
            else
            {
                hungerHintLabel.text = "Working normally";
                hungerHintLabel.color = LumiWorldUITheme.Muted;
            }
        }
        if (hungerTimerLabel != null)
        {
            hungerTimerLabel.text = remStr;
            hungerTimerLabel.color = isLowFullness ? LumiWorldUITheme.Warning : LumiWorldUITheme.Muted;
        }

        RefreshStatusAndTraitCards(hunger, illness, feedThreshold);

        RefreshCreatureFoodSelector(hunger, feedThreshold);

        // Care Card & direct Enhance button refresh
        bool careMaxed = care >= CreatureEnhancementRules.CareRequiredForEnhancement;
        if (careProgressLabel != null)
        {
            careProgressLabel.text = $"{care} / 100";
            careProgressLabel.color = careMaxed ? LumiWorldUITheme.Success : (care > 0 ? new Color(0.76f, 0.42f, 0.10f, 1f) : LumiWorldUITheme.Muted);
        }
        if (careFillImg != null)
        {
            float trackW = (P06PanelWidth - 40f) - 28f;
            SetCapsuleFillRatio(careFillRect, careFillImg, care / 100f, 10f / Mathf.Max(1f, trackW));
            careFillImg.color = careMaxed ? LumiWorldUITheme.Success : new Color(0.88f, 0.54f, 0.16f, 1f);
        }
        if (careCardBg != null)
        {
            Color cBorder = careMaxed ? new Color(0.50f, 0.68f, 0.44f, 1f) : LumiWorldUITheme.Edge;
            careCardBg.SetStyleColors(LumiWorldUITheme.Surface, cBorder, careMaxed ? 1.4f : 1.2f);
        }

        if (rankUpButton != null && rankUpButtonText != null)
        {
            bool isMaxRank = currentSelectedResident.qualityRank >= CreatureQualityRank.RankV;
            rankUpButton.interactable = !isMaxRank;
            Color btnFill = isMaxRank ? LumiWorldUITheme.Disabled : LumiWorldUITheme.Primary;
            Color btnTxtCol = isMaxRank ? LumiWorldUITheme.Text : Color.white;
            LumiWorldUITheme.SetPillButtonColors(
                rankUpButton,
                btnFill,
                Color.clear,
                btnTxtCol,
                14);
            rankUpButtonText.text = isMaxRank ? "Max V" : "Enhance";
        }

        if (treatOverlay != null && treatOverlay.activeSelf)
        {
            RefreshTreatHerbalModal();
        }
        if (enhanceOverlay != null && enhanceOverlay.activeSelf)
        {
            RefreshEnhanceRankModal();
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

    private static Color GetIllnessAccentColor(CreatureIllnessKind kind, CreatureIllnessSeverity severity)
    {
        switch (kind)
        {
            case CreatureIllnessKind.FrostCold:
                return severity == CreatureIllnessSeverity.Severe
                    ? new Color(0.76f, 0.16f, 0.34f, 1f)
                    : new Color(0.16f, 0.45f, 0.72f, 1f);
            case CreatureIllnessKind.HeatFever:
                return new Color(0.82f, 0.27f, 0.12f, 1f);
            case CreatureIllnessKind.EclipseSickness:
                return new Color(0.50f, 0.24f, 0.72f, 1f);
            default:
                return LumiWorldUITheme.Error;
        }
    }

    private static string FormatShortIllnessDuration(double seconds)
    {
        int sec = Mathf.Max(1, Mathf.CeilToInt((float)seconds));
        if (sec >= 60)
        {
            int mins = sec / 60;
            int rem = sec % 60;
            return rem > 0 ? $"{mins}m{rem:00}s" : $"{mins}m";
        }
        return $"{sec}s";
    }

    private void RefreshStatusAndTraitCards(CreatureCareView hunger, CreatureIllnessView illness, float feedThreshold)
    {
        CreatureHungerStatus hungerStatus = hunger != null ? hunger.Status : CreatureHungerStatus.Healthy;
        double exactSatiety = hunger != null ? hunger.Satiety : 100d;
        int satietyPct = Mathf.Clamp(Mathf.RoundToInt((float)exactSatiety), 0, 100);
        int thresholdPct = Mathf.Clamp(Mathf.RoundToInt(feedThreshold), 0, 99);
        bool isHungry = hungerStatus == CreatureHungerStatus.Hungry;
        bool isLowFullness = !isHungry && exactSatiety <= feedThreshold + 1e-4;
        bool isIll = illness != null && illness.IsIll;
        bool isRecovering = illness != null && illness.IsRecovering;

        // 1. Top-left Status Badge (Band 1, directly below Creature Portrait Stage)
        if (statusBadgeGraphic != null && statusBadgeText != null)
        {
            string sText, sTipDesc;
            Color sFill, sBorder, sFg;
            if (isIll)
            {
                string illName = CreatureIllnessSettings.GetIllnessDisplayName(illness.Kind, illness.Severity);
                string medHint = CreatureIllnessSettings.GetRequiredMedicineHint(illness.Kind);
                string spreadHint = illness.ContagionSecondsRemaining > 0.5
                    ? $" Spreads in {FormatShortIllnessDuration(illness.ContagionSecondsRemaining)} if uncured."
                    : string.Empty;
                sText = $"{CreatureIllnessSettings.GetIllnessShortBadge(illness.Kind, illness.Severity)} · Stopped";
                sTipDesc = $"{illName} — production paused (independent of fullness).{spreadHint} {medHint}";
                if (illness.Kind == CreatureIllnessKind.FrostCold && illness.Severity != CreatureIllnessSeverity.Severe)
                {
                    sFill = new Color(0.88f, 0.94f, 0.99f, 1f);
                    sBorder = new Color(0.24f, 0.54f, 0.80f, 1f);
                    sFg = new Color(0.10f, 0.30f, 0.52f, 1f);
                }
                else if (illness.Kind == CreatureIllnessKind.HeatFever)
                {
                    sFill = new Color(0.99f, 0.91f, 0.86f, 1f);
                    sBorder = new Color(0.84f, 0.36f, 0.16f, 1f);
                    sFg = new Color(0.58f, 0.18f, 0.06f, 1f);
                }
                else
                {
                    sFill = new Color(0.99f, 0.88f, 0.91f, 1f);
                    sBorder = new Color(0.76f, 0.22f, 0.36f, 1f);
                    sFg = new Color(0.54f, 0.10f, 0.22f, 1f);
                }
            }
            else if (isRecovering)
            {
                int recSec = Mathf.Max(1, Mathf.CeilToInt((float)illness.RecoverySecondsRemaining));
                sText = $"Healing · {recSec}s";
                sTipDesc = $"Medicine administered — recovers in {recSec}s and resumes working automatically.";
                sFill = new Color(0.87f, 0.96f, 0.94f, 1f);
                sBorder = new Color(0.20f, 0.62f, 0.54f, 1f);
                sFg = new Color(0.08f, 0.36f, 0.30f, 1f);
            }
            else if (isHungry)
            {
                sText = "Hungry · Stopped";
                sTipDesc = "0% fullness — production paused! Feed to resume working.";
                sFill = new Color(0.99f, 0.89f, 0.88f, 1f);
                sBorder = new Color(0.75f, 0.30f, 0.26f, 1f);
                sFg = new Color(0.55f, 0.15f, 0.12f, 1f);
            }
            else if (isLowFullness)
            {
                sText = "Low · Working";
                sTipDesc = $"Getting hungry ({satietyPct}%), still producing! Stops working at 0%.";
                sFill = new Color(0.98f, 0.92f, 0.86f, 1f);
                sBorder = new Color(0.83f, 0.54f, 0.27f, 1f);
                sFg = new Color(0.56f, 0.29f, 0.06f, 1f);
            }
            else
            {
                sText = "Working";
                sTipDesc = $"Producing normally ({satietyPct}%). Stops at 0%; max fullness is 100%.";
                sFill = new Color(0.90f, 0.94f, 0.88f, 1f);
                sBorder = new Color(0.50f, 0.64f, 0.43f, 1f);
                sFg = new Color(0.16f, 0.33f, 0.11f, 1f);
            }

            statusBadgeText.text = sText;
            statusBadgeText.color = sFg;
            float sW = Mathf.Clamp(Mathf.Ceil(statusBadgeText.GetPreferredValues(sText).x) + 26f, 82f, 214f);
            statusBadgeGraphic.rectTransform.sizeDelta = new Vector2(sW, 28f);
            statusBadgeGraphic.SetStyleColors(sFill, sBorder, 1.3f);

            var statusTrig = statusBadgeGraphic.GetComponent<P06BadgeTooltipTrigger>();
            if (statusTrig == null) statusTrig = statusBadgeGraphic.gameObject.AddComponent<P06BadgeTooltipTrigger>();
            statusTrig.Configure(statusBadgeGraphic.rectTransform, $"Status · {sText}", sTipDesc, ShowBadgeTooltip, HideBadgeTooltip);
        }

        if (traitsFlowRoot == null) return;

        var specs = new List<CreatureBadgeSpec>();

        // 1B. Illness / Immunity / Legend Protection Chips
        if (isIll)
        {
            string spreadText = illness.ContagionSecondsRemaining > 0.5
                ? $"Spreads · {FormatShortIllnessDuration(illness.ContagionSecondsRemaining)}"
                : "Contagious";
            specs.Add(new CreatureBadgeSpec
            {
                Key = "IllnessContagion",
                Text = spreadText,
                TooltipTitle = CreatureIllnessSettings.GetIllnessDisplayName(illness.Kind, illness.Severity),
                TooltipDesc = $"Uncured illness spreads gradually to other creatures in this biome. {CreatureIllnessSettings.GetRequiredMedicineHint(illness.Kind)}",
                Fill = new Color(0.99f, 0.90f, 0.90f, 1f),
                Border = GetIllnessAccentColor(illness.Kind, illness.Severity),
                TextColor = GetIllnessAccentColor(illness.Kind, illness.Severity)
            });
        }
        else if (illness != null && illness.IsPermanentlyImmune)
        {
            specs.Add(new CreatureBadgeSpec
            {
                Key = "LegendImmune",
                Text = "Legend · Immune",
                TooltipTitle = "Legend Immunity",
                TooltipDesc = "Legend creatures are permanently immune to all illnesses and biome contagion.",
                Fill = new Color(0.98f, 0.95f, 0.85f, 1f),
                Border = new Color(0.80f, 0.62f, 0.20f, 1f),
                TextColor = new Color(0.48f, 0.33f, 0.04f, 1f)
            });
        }
        else if (illness != null && illness.ImmunitySecondsRemaining > 1.0)
        {
            specs.Add(new CreatureBadgeSpec
            {
                Key = "PostCureImmune",
                Text = $"Immune · {FormatShortIllnessDuration(illness.ImmunitySecondsRemaining)}",
                TooltipTitle = "Post-Cure Immunity",
                TooltipDesc = "Recently recovered — protected from falling ill or catching contagion during grace period.",
                Fill = new Color(0.88f, 0.96f, 0.94f, 1f),
                Border = new Color(0.24f, 0.62f, 0.54f, 1f),
                TextColor = new Color(0.10f, 0.36f, 0.30f, 1f)
            });
        }

        if (currentHabitat != null &&
            ResourceProductionRuntime.Instance != null &&
            ResourceProductionRuntime.Instance.IsHabitatDiseaseBlocked(currentHabitat.habitatId))
        {
            specs.Add(new CreatureBadgeSpec
            {
                Key = "SylvaegisWard",
                Text = "Disease Ward",
                TooltipTitle = "Emerald Sanctuary Aura",
                TooltipDesc = "Sylvaegis protects this biome from illness onset and contagion.",
                Fill = new Color(0.88f, 0.96f, 0.92f, 1f),
                Border = new Color(0.18f, 0.58f, 0.48f, 1f),
                TextColor = new Color(0.08f, 0.36f, 0.28f, 1f)
            });
        }

        if (currentHabitat != null &&
            HybridAuraResolver.TryGetActive(out var wardResolver))
        {
            BiomeHybridAuraSummary wardSummary = wardResolver.GetBiomeSummary(currentHabitat.habitatId);
            if (wardSummary != null && wardSummary.BlockedDisasters != null && wardSummary.BlockedDisasters.Count > 0)
            {
                var byBlocker = new Dictionary<string, (ActiveHybridEffectViewModel effect, List<DisasterKind> kinds)>(StringComparer.Ordinal);
                foreach (var pair in wardSummary.BlockedDisasters)
                {
                    if (pair.Value == null) continue;
                    string key = !string.IsNullOrEmpty(pair.Value.SpeciesId)
                        ? pair.Value.SpeciesId
                        : (pair.Value.DisplayName ?? "ward");
                    if (!byBlocker.TryGetValue(key, out var entry))
                    {
                        entry = (pair.Value, new List<DisasterKind>());
                        byBlocker[key] = entry;
                    }
                    entry.kinds.Add(pair.Key);
                }

                foreach (var kvp in byBlocker)
                {
                    var effect = kvp.Value.effect;
                    var kinds = kvp.Value.kinds;
                    var names = new List<string>(kinds.Count);
                    for (int k = 0; k < kinds.Count; k++)
                        names.Add(DisasterCatalog.DisplayName(kinds[k]));
                    string joined = names.Count > 1
                        ? string.Join(", ", names.GetRange(0, names.Count - 1)) + " & " + names[names.Count - 1]
                        : names[0];
                    string badgeText = string.Equals(effect.SpeciesId, "prismagale", StringComparison.OrdinalIgnoreCase)
                        ? "Storm Ward"
                        : (string.Equals(effect.SpeciesId, "tropiflora", StringComparison.OrdinalIgnoreCase)
                            ? "Fire Ward"
                            : (string.Equals(effect.SpeciesId, "seraphin", StringComparison.OrdinalIgnoreCase)
                                ? "Drought Ward"
                                : "Disaster Ward"));
                    Color accent = effect.Theme != null ? effect.Theme.primaryColor : new Color(0.24f, 0.62f, 0.56f, 1f);
                    specs.Add(new CreatureBadgeSpec
                    {
                        Key = $"LegendWard_{kvp.Key}",
                        Text = badgeText,
                        TooltipTitle = !string.IsNullOrEmpty(effect.EffectTitle) ? effect.EffectTitle : $"{effect.DisplayName} Ward",
                        TooltipDesc = $"{effect.DisplayName} protects this biome from {joined}.",
                        Fill = Color.Lerp(Color.white, accent, 0.16f),
                        Border = Color.Lerp(accent, new Color(0.15f, 0.28f, 0.30f, 1f), 0.25f),
                        TextColor = Color.Lerp(accent, new Color(0.06f, 0.16f, 0.18f, 1f), 0.68f)
                    });
                }
            }
        }

        // 2. Creature Trait Pill (when spawned/linked to AnimalIndividual)
        if (currentSelectedAnimal != null)
        {
            string traitName = AnimalIndividual.GetTraitName(currentSelectedAnimal.Trait);
            if (!string.IsNullOrEmpty(traitName))
            {
                specs.Add(new CreatureBadgeSpec
                {
                    Key = "Trait",
                    Text = traitName,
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
                        TooltipDesc = $"Within Granary Post range. Auto-feeds creatures when fullness <= {thresholdPct}%.",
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
                    Text = "Wild Pack",
                    TooltipTitle = "Wild Pack",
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

        float fullnessY = -(244f + traitsCardH + 8f);
        float baselineFullnessY = -(244f + 62f + 8f);
        float extraPanelH = Mathf.Max(0f, baselineFullnessY - fullnessY);

        if (fullnessCardRect != null) fullnessCardRect.anchoredPosition = new Vector2(20f, fullnessY);
        if (careCardRect != null) careCardRect.anchoredPosition = new Vector2(20f, fullnessY - 84f);
        if (foodHeaderRect != null) foodHeaderRect.anchoredPosition = new Vector2(20f, fullnessY - 138f);
        if (foodPrefSummaryRect != null) foodPrefSummaryRect.anchoredPosition = new Vector2(120f, fullnessY - 138f);
        if (foodSelectorRect != null) foodSelectorRect.anchoredPosition = new Vector2(20f, fullnessY - 162f);
        if (panelDetailRect != null) panelDetailRect.sizeDelta = new Vector2(P06PanelWidth, P06PanelHeight + extraPanelH);
    }

    private string BuildPanel1CareSignature()
    {
        if (currentHabitat == null || currentHabitat.residents == null || currentHabitat.residents.Count == 0)
            return string.Empty;
        var runtime = ResourceProductionRuntime.Instance;
        if (runtime == null) return string.Empty;
        var sb = new System.Text.StringBuilder(currentHabitat.residents.Count * 16);
        float threshold = runtime.FeedWarningThreshold;
        for (int i = 0; i < currentHabitat.residents.Count; i++)
        {
            var r = currentHabitat.residents[i];
            if (r == null) continue;
            var care = runtime.GetCareState(r.individualId);
            int pct = care != null ? Mathf.Clamp(Mathf.RoundToInt((float)care.Satiety), 0, 100) : 100;
            int st = care != null ? (int)care.Status : 0;
            bool wait = care != null && care.WaitingForFood;
            bool low = care != null && care.Status == CreatureHungerStatus.Healthy && care.Satiety <= threshold + 1e-4;
            var illness = runtime.GetIllnessState(r.individualId);
            int illSt = illness != null ? (int)illness.Status : 0;
            int illKind = illness != null ? (int)illness.Kind : 0;
            int illSev = illness != null ? (int)illness.Severity : 0;
            int illRecSec = illness != null && illness.IsRecovering ? Mathf.Max(0, Mathf.CeilToInt((float)illness.RecoverySecondsRemaining)) : 0;
            sb.Append(r.individualId).Append(':').Append((int)r.qualityRank).Append(':').Append(st).Append(':').Append(pct)
              .Append(':').Append(wait ? '1' : '0').Append(low ? 'L' : 'N')
              .Append(':').Append(illSt).Append(':').Append(illKind).Append(':').Append(illSev).Append(':').Append(illRecSec).Append('|');
        }
        return sb.ToString();
    }

    private static string FormatRemainingWorkDuration(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0.5) return string.Empty;
        int total = Mathf.CeilToInt((float)seconds);
        if (total < 60) return $"{total}s left";
        int mins = total / 60;
        int secs = total % 60;
        return secs > 0 ? $"{mins}m {secs}s left" : $"{mins}m left";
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
                ResourceData res = CraftingCatalog.GetResource(rule.ResourceId) ?? ResourceCatalog.Find(rule.ResourceId);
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

    private void RefreshCreatureFoodSelector(CreatureCareView hunger, float feedThreshold)
    {
        if (currentSelectedResident == null) return;

        var entries = CollectSortedFoodOptions(out var selectedEntry);
        double exactSatiety = hunger != null ? Math.Max(0d, Math.Min(100d, hunger.Satiety)) : 100d;
        int currentSatiety = Mathf.Clamp(Mathf.RoundToInt((float)exactSatiety), 0, 100);
        bool canFeedByState = exactSatiety < 99.99;

        double deficit = Math.Max(0d, 100d - exactSatiety);
        int reqUnits = selectedEntry != null && selectedEntry.SatietyGain > 0
            ? (int)Math.Max(1, Math.Ceiling(deficit / selectedEntry.SatietyGain - 1e-9))
            : 0;
        int feedUnitsNow = selectedEntry != null ? Mathf.Min(reqUnits, selectedEntry.Stock) : 0;
        double totalGainNow = selectedEntry != null ? feedUnitsNow * selectedEntry.SatietyGain : 0d;
        int wastedPct = canFeedByState && feedUnitsNow > 0
            ? Mathf.Max(0, Mathf.RoundToInt((float)(totalGainNow - deficit)))
            : 0;

        if (foodPrefSummaryText != null)
        {
            if (selectedEntry == null)
            {
                foodPrefSummaryText.text = "No foods available";
                foodPrefSummaryText.color = LumiWorldUITheme.Muted;
            }
            else if (canFeedByState && wastedPct >= 10)
            {
                foodPrefSummaryText.text = $"+{Mathf.RoundToInt((float)selectedEntry.SatietyGain)}%/u · Wastes {wastedPct}%";
                foodPrefSummaryText.color = LumiWorldUITheme.Warning;
            }
            else if (canFeedByState && reqUnits > 0)
            {
                foodPrefSummaryText.text = $"+{Mathf.RoundToInt((float)selectedEntry.SatietyGain)}%/u · {reqUnits}× to full";
                foodPrefSummaryText.color = selectedEntry.Preference == CreatureFoodPreference.Favorite
                    ? LumiWorldUITheme.Success
                    : (selectedEntry.Preference == CreatureFoodPreference.Disliked ? LumiWorldUITheme.Warning : LumiWorldUITheme.Muted);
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
                    : $"Empty  ·  +{gainRounded}%  ·  Tap to Craft";

                if (foodSelectorBtn != null)
                {
                    if (!hasStock)
                        MissingFoodRecipePrompt.AttachHoverTooltip(foodSelectorBtn.gameObject, foodSelectorRect, selectedEntry.FoodId, recipeTooltipController);
                    else
                        MissingFoodRecipePrompt.DetachHoverTooltip(foodSelectorBtn.gameObject);
                }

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
            bool hasFoodInBag = selectedEntry != null && selectedEntry.Stock > 0;
            bool canFeedSelected = canFeedByState && hasFoodInBag;
            feedButton.interactable = canFeedSelected;

            if (!canFeedByState)
            {
                feedButtonText.text = "Full";
                LumiWorldUITheme.SetVectorPillButtonColors(feedButton, LumiWorldUITheme.Disabled, Color.clear, Color.white, 0f);
            }
            else if (!hasFoodInBag)
            {
                feedButtonText.text = "No Food";
                LumiWorldUITheme.SetVectorPillButtonColors(feedButton, LumiWorldUITheme.Disabled, Color.clear, Color.white, 0f);
            }
            else if (selectedEntry.Preference == CreatureFoodPreference.Disliked)
            {
                feedButtonText.text = $"Feed ×{feedUnitsNow} (0.5×)";
                LumiWorldUITheme.SetVectorPillButtonColors(feedButton, new Color(0.54f, 0.30f, 0.16f, 1f), Color.clear, Color.white, 0f);
            }
            else if (selectedEntry.Preference == CreatureFoodPreference.Favorite)
            {
                feedButtonText.text = $"Feed ×{feedUnitsNow} (2×)";
                LumiWorldUITheme.SetVectorPillButtonColors(feedButton, LumiWorldUITheme.Primary, Color.clear, Color.white, 0f);
            }
            else
            {
                feedButtonText.text = $"Feed ×{feedUnitsNow}";
                LumiWorldUITheme.SetVectorPillButtonColors(feedButton, LumiWorldUITheme.Primary, Color.clear, Color.white, 0f);
            }
        }
        if (medicineButton != null)
        {
            var ill = currentSelectedResident != null && ResourceProductionRuntime.Instance != null
                ? ResourceProductionRuntime.Instance.GetIllnessState(currentSelectedResident.individualId)
                : null;
            if (ill != null && ill.IsIll)
            {
                Color accent = GetIllnessAccentColor(ill.Kind, ill.Severity);
                if (medicineButtonText != null) medicineButtonText.text = "Cure";
                LumiWorldUITheme.SetVectorPillButtonColors(medicineButton, accent, accent, Color.white, 1.4f);
            }
            else if (ill != null && ill.IsRecovering)
            {
                int recSec = Mathf.Max(1, Mathf.CeilToInt((float)ill.RecoverySecondsRemaining));
                if (medicineButtonText != null) medicineButtonText.text = $"Healing {recSec}s";
                LumiWorldUITheme.SetVectorPillButtonColors(medicineButton, new Color(0.88f, 0.96f, 0.94f, 1f), new Color(0.20f, 0.62f, 0.54f, 1f), new Color(0.08f, 0.36f, 0.30f, 1f), 1.4f);
            }
            else
            {
                if (medicineButtonText != null) medicineButtonText.text = "Treat";
                LumiWorldUITheme.SetVectorPillButtonColors(medicineButton, LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, LumiWorldUITheme.Text, 1.4f);
            }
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
            foodPickerSubText.text = $"{creatureNameText.text} · Select food, or tap Empty dish to Craft";
        }

        var entries = CollectSortedFoodOptions(out _);
        lastRenderedFoodListSignature = null;
        RefreshFoodPickerList(entries);

        foodPickerOverlay.SetActive(true);
        foodPickerOverlay.transform.SetAsLastSibling();
    }

    private void CloseFoodPickerModal()
    {
        recipeTooltipController?.Hide();
        if (missingFoodRecipeModal != null)
        {
            if (Application.isPlaying) Destroy(missingFoodRecipeModal);
            else DestroyImmediate(missingFoodRecipeModal);
            missingFoodRecipeModal = null;
        }
        if (foodPickerOverlay != null && foodPickerOverlay.activeSelf)
        {
            foodPickerOverlay.SetActive(false);
        }
    }

    private void BuildTreatHerbalModal(Transform overlayParent)
    {
        treatOverlay = new GameObject("P06_TreatHerbalModal", typeof(RectTransform), typeof(Image), typeof(Button));
        treatOverlay.transform.SetParent(overlayParent, false);
        EconomyHUD.Stretch(treatOverlay.GetComponent<RectTransform>());
        Image dimImg = treatOverlay.GetComponent<Image>();
        dimImg.color = LumiWorldUITheme.Backdrop;
        dimImg.raycastTarget = true;
        treatOverlay.AddComponent<ResourceUIInputBlocker>();
        Button dimBtn = treatOverlay.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        dimBtn.onClick.AddListener(CloseTreatHerbalModal);

        const float modalW = 456f;
        const float modalH = 356f;
        var modalBg = LumiWorldUITheme.CreateVectorSurface(
            treatOverlay.transform,
            "TreatHerbalDialog",
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            radius: 22f,
            borderThickness: 1.5f,
            shadowDepth: 6f,
            shadowAlpha: 0.24f,
            fullCapsule: false,
            raycastTarget: true);
        treatPanelRect = modalBg.rectTransform;
        treatPanelRect.anchorMin = treatPanelRect.anchorMax = treatPanelRect.pivot = new Vector2(0.5f, 0.5f);
        treatPanelRect.anchoredPosition = Vector2.zero;
        treatPanelRect.sizeDelta = new Vector2(modalW, modalH);
        modalBg.gameObject.AddComponent<ResourceUIInputBlocker>();

        treatTitleText = LumiWorldUITheme.CreateLabel(treatPanelRect, "Title", "Herbal Treat", 21f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(treatTitleText.rectTransform, new Vector2(24f, -12f), new Vector2(320f, 34f));

        treatSubText = LumiWorldUITheme.CreateLabel(treatPanelRect, "Subtitle", "Use herbal medicine to raise Care anytime", 12.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(treatSubText.rectTransform, new Vector2(24f, -44f), new Vector2(370f, 18f));

        CreateCloseButton(treatPanelRect, new Vector2(-18f, -14f), CloseTreatHerbalModal, 32f);

        // Care progress strip
        var careStripBg = LumiWorldUITheme.CreateVectorSurface(
            treatPanelRect,
            "TreatCareCard",
            LumiWorldUITheme.Inset,
            LumiWorldUITheme.Edge,
            radius: 14f,
            borderThickness: 1.1f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: false,
            raycastTarget: false);
        SetTopLeft(careStripBg.rectTransform, new Vector2(24f, -72f), new Vector2(modalW - 48f, 62f));

        treatCareLabel = LumiWorldUITheme.CreateLabel(careStripBg.rectTransform, "CareLabel", "Care Progress: 0 / 100", 13f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(treatCareLabel.rectTransform, new Vector2(14f, -8f), new Vector2(210f, 20f));

        treatRarityHintLabel = LumiWorldUITheme.CreateLabel(careStripBg.rectTransform, "RarityHint", "Common · 1.0x Care gain", 11.5f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineRight);
        treatRarityHintLabel.rectTransform.anchorMin = treatRarityHintLabel.rectTransform.anchorMax = treatRarityHintLabel.rectTransform.pivot = new Vector2(1f, 1f);
        treatRarityHintLabel.rectTransform.anchoredPosition = new Vector2(-14f, -9f);
        treatRarityHintLabel.rectTransform.sizeDelta = new Vector2(175f, 18f);

        GameObject careTrack = new GameObject("CareTrack", typeof(RectTransform), typeof(Image));
        careTrack.transform.SetParent(careStripBg.rectTransform, false);
        SetTopLeft(careTrack.GetComponent<RectTransform>(), new Vector2(14f, -35f), new Vector2(modalW - 76f, 12f));
        Image trackImg = careTrack.GetComponent<Image>();
        trackImg.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        trackImg.type = Image.Type.Sliced;
        trackImg.color = LumiWorldUITheme.Surface;

        GameObject careFill = new GameObject("CareFill", typeof(RectTransform), typeof(Image));
        careFill.transform.SetParent(careTrack.transform, false);
        EconomyHUD.Stretch(careFill.GetComponent<RectTransform>());
        treatCareFill = careFill.GetComponent<Image>();
        treatCareFill.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        treatCareFill.type = Image.Type.Filled;
        treatCareFill.fillMethod = Image.FillMethod.Horizontal;
        treatCareFill.fillOrigin = 0;
        treatCareFill.color = LumiWorldUITheme.Success;

        GameObject listObj = new GameObject("HerbalList", typeof(RectTransform));
        listObj.transform.SetParent(treatPanelRect, false);
        treatListContainer = listObj.GetComponent<RectTransform>();
        SetTopLeft(treatListContainer, new Vector2(24f, -146f), new Vector2(modalW - 48f, 162f));

        treatFooterTipText = LumiWorldUITheme.CreateLabel(treatPanelRect, "FooterTip", "Tip: Feeding Favorite or Crafted Food also builds Care (+8 to +38).", 11.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.Center);
        treatFooterTipText.rectTransform.anchorMin = treatFooterTipText.rectTransform.anchorMax = treatFooterTipText.rectTransform.pivot = new Vector2(0.5f, 0f);
        treatFooterTipText.rectTransform.anchoredPosition = new Vector2(0f, 16f);
        treatFooterTipText.rectTransform.sizeDelta = new Vector2(modalW - 44f, 22f);

        treatOverlay.SetActive(false);
    }

    private void OpenTreatHerbalModal()
    {
        if (treatOverlay == null || currentSelectedResident == null) return;
        HideBadgeTooltip();
        CloseFoodPickerModal();
        CloseRankPopover();
        CloseEnhanceRankModal();
        GameAudioManager.Instance?.PlayClick();

        lastTreatModalSignature = null;
        RefreshTreatHerbalModal();
        treatOverlay.SetActive(true);
        treatOverlay.transform.SetAsLastSibling();
    }

    private void CloseTreatHerbalModal()
    {
        if (treatOverlay != null && treatOverlay.activeSelf)
        {
            treatOverlay.SetActive(false);
        }
    }

    private void RefreshTreatHerbalModal()
    {
        if (treatOverlay == null || currentSelectedResident == null || treatListContainer == null) return;

        string speciesId = currentSelectedResident.speciesId;
        string indId = currentSelectedResident.individualId;
        var runtime = ResourceProductionRuntime.Instance;
        var illness = runtime != null ? runtime.GetIllnessState(indId) : null;
        bool isIll = illness != null && illness.IsIll;
        const float modalW = 456f;
        const float rowW = 408f;

        if (isIll)
        {
            string illName = CreatureIllnessSettings.GetIllnessDisplayName(illness.Kind, illness.Severity);
            Color illCol = GetIllnessAccentColor(illness.Kind, illness.Severity);
            var medicines = runtime.GetCureMedicinesForCreature(indId);
            var inv = ResourceInventory.Instance;
            var profile = runtime.IllnessSettings != null
                ? runtime.IllnessSettings.GetProfile(illness.Kind, illness.Severity)
                : new CreatureIllnessProfile(illness.Kind, illness.Severity, 5d, 90d, 240d);

            if (treatTitleText != null) treatTitleText.text = "Cure Illness";
            if (treatSubText != null && creatureNameText != null)
                treatSubText.text = $"{creatureNameText.text} · Select matching medicine from Warehouse";

            if (treatCareLabel != null)
            {
                treatCareLabel.text = $"Diagnosis: {illName}";
                treatCareLabel.color = illCol;
            }
            if (treatRarityHintLabel != null)
            {
                treatRarityHintLabel.text = illness.ContagionSecondsRemaining > 0.5
                    ? $"Spreads in {FormatShortIllnessDuration(illness.ContagionSecondsRemaining)}"
                    : "Production Stopped";
            }
            if (treatCareFill != null)
            {
                float ratio = profile.ContagionIntervalSeconds > 0.1
                    ? Mathf.Clamp01((float)(illness.ContagionSecondsRemaining / profile.ContagionIntervalSeconds))
                    : 1f;
                treatCareFill.fillAmount = ratio;
                treatCareFill.color = illCol;
            }
            if (treatFooterTipText != null)
                treatFooterTipText.text = CreatureIllnessSettings.GetRequiredMedicineHint(illness.Kind);

            var sigSb = new System.Text.StringBuilder("CURE:");
            sigSb.Append(indId).Append(':').Append((int)illness.Kind).Append(':').Append((int)illness.Severity).Append(':').Append(WorldLaunch.IsVisit);
            for (int i = 0; i < medicines.Count; i++)
                sigSb.Append('|').Append(medicines[i].ResourceId).Append('=').Append(inv != null ? inv.GetAmount(medicines[i].ResourceId) : 0);
            string cureSig = sigSb.ToString();
            if (string.Equals(cureSig, lastTreatModalSignature, StringComparison.Ordinal))
                return;
            lastTreatModalSignature = cureSig;

            ResourceUIGraphics.Clear(treatListContainer);

            float rowH = medicines.Count >= 4 ? 58f : 68f;
            float rowGap = medicines.Count >= 4 ? 7f : 9f;
            float listH = Mathf.Max(140f, medicines.Count * rowH + Mathf.Max(0, medicines.Count - 1) * rowGap);
            SetTopLeft(treatListContainer, new Vector2(24f, -146f), new Vector2(rowW, listH));
            if (treatPanelRect != null)
                treatPanelRect.sizeDelta = new Vector2(modalW, Mathf.Clamp(194f + listH, 336f, 560f));

            for (int i = 0; i < medicines.Count; i++)
            {
                var med = medicines[i];
                int stock = inv != null ? inv.GetAmount(med.ResourceId) : 0;
                bool canCure = stock > 0 && !WorldLaunch.IsVisit;

                var rowBg = LumiWorldUITheme.CreateVectorSurface(
                    treatListContainer,
                    "CureMed_" + med.ResourceId,
                    stock > 0 ? LumiWorldUITheme.Surface : LumiWorldUITheme.Inset,
                    med.IsInstantCure ? new Color(0.24f, 0.68f, 0.62f, 1f) : LumiWorldUITheme.Edge,
                    radius: 15f,
                    borderThickness: med.IsInstantCure ? 1.5f : 1.2f,
                    shadowDepth: 2f,
                    shadowAlpha: 0.10f,
                    fullCapsule: false,
                    raycastTarget: true);
                SetTopLeft(rowBg.rectTransform, new Vector2(0f, -i * (rowH + rowGap)), new Vector2(rowW, rowH));

                ResourceData resData = ResourceCatalog.Find(med.ResourceId) ?? LumiWorld.Economy.Crafting.CraftingCatalog.GetResource(med.ResourceId);
                string displayName = ResourceInventoryUIPresentation.LocalizeResourceName(
                    med.ResourceId,
                    resData != null && !string.IsNullOrEmpty(resData.resourceName) ? resData.resourceName : med.DisplayName);

                float iconBoxSize = rowH - 16f;
                GameObject iconSlot = new GameObject("IconBg", typeof(RectTransform), typeof(Image));
                iconSlot.transform.SetParent(rowBg.rectTransform, false);
                SetTopLeft(iconSlot.GetComponent<RectTransform>(), new Vector2(10f, -8f), new Vector2(iconBoxSize, iconBoxSize));
                Image slotImg = iconSlot.GetComponent<Image>();
                slotImg.sprite = LumiWorldUITheme.GetCapsuleSprite(12);
                slotImg.type = Image.Type.Sliced;
                slotImg.color = LumiWorldUITheme.Inset;
                slotImg.raycastTarget = false;

                if (resData != null && resData.icon != null)
                {
                    GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                    iconObj.transform.SetParent(iconSlot.transform, false);
                    LumiWorldUITheme.Stretch(iconObj.GetComponent<RectTransform>(), 5f);
                    Image iconImg = iconObj.GetComponent<Image>();
                    iconImg.sprite = resData.icon;
                    iconImg.preserveAspect = true;
                    iconImg.raycastTarget = false;
                }

                float textX = 18f + iconBoxSize;
                TextMeshProUGUI nameTmp = LumiWorldUITheme.CreateLabel(rowBg.rectTransform, "Name", displayName, 13.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
                nameTmp.overflowMode = TextOverflowModes.Ellipsis;
                SetTopLeft(nameTmp.rectTransform, new Vector2(textX, -8f), new Vector2(rowW - textX - 108f, 20f));

                string speedStr = med.IsInstantCure
                    ? (med.CareBonus > 0 ? $"<color=#1A7F6E>Instant · +{med.CareBonus} Care</color>" : "<color=#1A7F6E>Instant</color>")
                    : $"<color=#2C7A4B>Recovers in {profile.RecoverySeconds:0.#}s</color>";
                string stockCol = stock > 0 ? "#4D5F3D" : "#B8473D";
                string subStr = $"{speedStr}  ·  <color={stockCol}>Stock: {stock}</color>";
                TextMeshProUGUI subTmp = LumiWorldUITheme.CreateLabel(rowBg.rectTransform, "Sub", subStr, 11.5f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
                SetTopLeft(subTmp.rectTransform, new Vector2(textX, -(rowH - 26f)), new Vector2(rowW - textX - 108f, 18f));

                string capturedMedId = med.ResourceId;
                Button cureBtn = LumiWorldUITheme.CreatePillButton(
                    rowBg.rectTransform,
                    "UseCureBtn",
                    stock > 0 ? "Cure" : "Craft",
                    null,
                    primary: canCure,
                    fontSize: 12.5f,
                    onClick: () => OnApplyCureMedicineClicked(capturedMedId),
                    out _,
                    out _,
                    out _,
                    radius: 16);
                RectTransform btnRect = cureBtn.GetComponent<RectTransform>();
                btnRect.anchorMin = btnRect.anchorMax = btnRect.pivot = new Vector2(1f, 0.5f);
                btnRect.anchoredPosition = new Vector2(-10f, 0f);
                btnRect.sizeDelta = new Vector2(88f, 32f);
                cureBtn.interactable = canCure;
                LumiWorldUITheme.SetPillButtonColors(
                    cureBtn,
                    canCure ? (med.IsInstantCure ? new Color(0.14f, 0.58f, 0.50f, 1f) : illCol) : LumiWorldUITheme.Disabled,
                    Color.clear,
                    Color.white,
                    16);
            }
            return;
        }

        // Standard Healthy Care-Boost Herbal Treat mode
        if (treatTitleText != null) treatTitleText.text = "Herbal Treat";
        if (treatFooterTipText != null)
            treatFooterTipText.text = "Tip: Feeding Favorite or Crafted Food also builds Care (+8 to +38).";
        if (treatPanelRect != null)
            treatPanelRect.sizeDelta = new Vector2(modalW, 356f);
        SetTopLeft(treatListContainer, new Vector2(24f, -146f), new Vector2(rowW, 162f));

        int care = CreatureCareManager.Instance != null ? CreatureCareManager.Instance.GetCareProgress(indId) : 0;
        HybridTier tier = CreatureEnhancementRules.ResolveRarityTier(speciesId);
        float mult = CreatureEnhancementRules.GetCareGainMultiplier(speciesId);

        if (treatSubText != null && creatureNameText != null)
            treatSubText.text = $"{creatureNameText.text} · Herbal treats build Care anytime";

        if (treatCareLabel != null)
        {
            treatCareLabel.text = care >= 100 ? "Care Progress: 100 / 100 (Ready!)" : $"Care Progress: {care} / 100";
            treatCareLabel.color = care >= 100 ? LumiWorldUITheme.Success : LumiWorldUITheme.Text;
        }
        if (treatCareFill != null)
        {
            treatCareFill.fillAmount = Mathf.Clamp01(care / 100f);
            treatCareFill.color = care >= 100 ? LumiWorldUITheme.Success : LumiWorldUITheme.Primary;
        }
        if (treatRarityHintLabel != null)
        {
            treatRarityHintLabel.text = $"{CreatureEnhancementRules.GetRarityLabel(tier)} · ×{mult:0.00} gain";
        }

        var options = CreatureEnhancementRules.GetHerbalTreatOptions(speciesId);
        var invCare = ResourceInventory.Instance;
        var careSigSb = new System.Text.StringBuilder("CARE:");
        careSigSb.Append(indId).Append(':').Append(care).Append(':').Append(WorldLaunch.IsVisit);
        for (int i = 0; i < options.Count; i++)
            careSigSb.Append('|').Append(options[i].ResourceId).Append('=').Append(invCare != null ? invCare.GetAmount(options[i].ResourceId) : 0);
        string careSig = careSigSb.ToString();
        if (string.Equals(careSig, lastTreatModalSignature, StringComparison.Ordinal))
            return;
        lastTreatModalSignature = careSig;

        ResourceUIGraphics.Clear(treatListContainer);
        const float careRowH = 72f;
        const float careRowGap = 10f;

        for (int i = 0; i < options.Count; i++)
        {
            var opt = options[i];
            int stock = invCare != null ? invCare.GetAmount(opt.ResourceId) : 0;
            bool canUse = stock > 0 && care < CreatureEnhancementRules.CareRequiredForEnhancement && !WorldLaunch.IsVisit;

            var rowBg = LumiWorldUITheme.CreateVectorSurface(
                treatListContainer,
                "HerbalOpt_" + opt.ResourceId,
                stock > 0 ? LumiWorldUITheme.Surface : LumiWorldUITheme.Inset,
                LumiWorldUITheme.Edge,
                radius: 16f,
                borderThickness: 1.2f,
                shadowDepth: 2f,
                shadowAlpha: 0.10f,
                fullCapsule: false,
                raycastTarget: true);
            SetTopLeft(rowBg.rectTransform, new Vector2(0f, -i * (careRowH + careRowGap)), new Vector2(rowW, careRowH));

            ResourceData resData = ResourceCatalog.Find(opt.ResourceId);
            string displayName = ResourceInventoryUIPresentation.LocalizeResourceName(opt.ResourceId, resData != null ? resData.resourceName : opt.DisplayName);

            GameObject iconSlot = new GameObject("IconBg", typeof(RectTransform), typeof(Image));
            iconSlot.transform.SetParent(rowBg.rectTransform, false);
            SetTopLeft(iconSlot.GetComponent<RectTransform>(), new Vector2(12f, -12f), new Vector2(48f, 48f));
            Image slotImg = iconSlot.GetComponent<Image>();
            slotImg.sprite = LumiWorldUITheme.GetCapsuleSprite(14);
            slotImg.type = Image.Type.Sliced;
            slotImg.color = LumiWorldUITheme.Inset;
            slotImg.raycastTarget = false;

            if (resData != null && resData.icon != null)
            {
                GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(iconSlot.transform, false);
                LumiWorldUITheme.Stretch(iconObj.GetComponent<RectTransform>(), 6f);
                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.sprite = resData.icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
            }

            TextMeshProUGUI nameTmp = LumiWorldUITheme.CreateLabel(rowBg.rectTransform, "Name", displayName, 14f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
            SetTopLeft(nameTmp.rectTransform, new Vector2(70f, -12f), new Vector2(215f, 22f));

            string stockCol = stock > 0 ? "#4D5F3D" : "#B8473D";
            string subStr = $"<color=#2C7A4B>+{opt.EffectiveCareGain} Care</color>  ·  <color={stockCol}>Stock: {stock}</color>";
            TextMeshProUGUI subTmp = LumiWorldUITheme.CreateLabel(rowBg.rectTransform, "Sub", subStr, 12f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
            SetTopLeft(subTmp.rectTransform, new Vector2(70f, -38f), new Vector2(215f, 20f));

            string capturedResId = opt.ResourceId;
            Button useBtn = LumiWorldUITheme.CreatePillButton(
                rowBg.rectTransform,
                "UseHerbalBtn",
                care >= 100 ? "Full" : (stock > 0 ? "Treat" : "Craft"),
                null,
                primary: canUse,
                fontSize: 13f,
                onClick: () => OnApplyHerbalTreatClicked(capturedResId),
                out _,
                out _,
                out _,
                radius: 17);
            RectTransform btnRect = useBtn.GetComponent<RectTransform>();
            btnRect.anchorMin = btnRect.anchorMax = btnRect.pivot = new Vector2(1f, 0.5f);
            btnRect.anchoredPosition = new Vector2(-12f, 0f);
            btnRect.sizeDelta = new Vector2(92f, 34f);
            useBtn.interactable = canUse;
            LumiWorldUITheme.SetPillButtonColors(
                useBtn,
                canUse ? LumiWorldUITheme.Primary : LumiWorldUITheme.Disabled,
                Color.clear,
                Color.white,
                17);
        }
    }

    private void OnApplyCureMedicineClicked(string medicineResourceId)
    {
        if (currentSelectedResident == null || currentHabitat == null) return;
        var runtime = ResourceProductionRuntime.Instance;
        if (runtime == null) return;

        if (runtime.TryCureCreature(currentHabitat.habitatId, currentSelectedResident.individualId, medicineResourceId, out string feedback))
        {
            if (GameAudioManager.Instance == null || !GameAudioManager.Instance.PlayCreatureVoice(currentSelectedResident.speciesId, null, 1.0f))
                GameAudioManager.Instance?.PlayClick();
            ShowFeedback(feedback, LumiWorldUITheme.Success);
            CloseTreatHerbalModal();
            RefreshPanel1();
            RefreshPanel2(false);
        }
        else
        {
            ShowFeedback(feedback, LumiWorldUITheme.Error);
            RefreshTreatHerbalModal();
        }
    }

    private void OnApplyHerbalTreatClicked(string herbalResourceId)
    {
        if (currentSelectedResident == null || CreatureCareManager.Instance == null) return;

        if (CreatureCareManager.Instance.TreatWithHerbal(
                currentSelectedResident.individualId,
                currentSelectedResident.speciesId,
                herbalResourceId,
                out _,
                out string feedback))
        {
            if (GameAudioManager.Instance == null || !GameAudioManager.Instance.PlayCreatureVoice(currentSelectedResident.speciesId, null, 1.0f))
                GameAudioManager.Instance?.PlayClick();
            ShowFeedback(feedback, LumiWorldUITheme.Success);
            RefreshTreatHerbalModal();
            RefreshPanel1();
            RefreshPanel2(false);
        }
        else
        {
            ShowFeedback(feedback, LumiWorldUITheme.Error);
            RefreshTreatHerbalModal();
        }
    }

    private void BuildEnhanceRankModal(Transform overlayParent)
    {
        enhanceOverlay = new GameObject("P06_EnhanceRankModal", typeof(RectTransform), typeof(Image), typeof(Button));
        enhanceOverlay.transform.SetParent(overlayParent, false);
        EconomyHUD.Stretch(enhanceOverlay.GetComponent<RectTransform>());
        Image dimImg = enhanceOverlay.GetComponent<Image>();
        dimImg.color = LumiWorldUITheme.Backdrop;
        dimImg.raycastTarget = true;
        enhanceOverlay.AddComponent<ResourceUIInputBlocker>();
        Button dimBtn = enhanceOverlay.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        dimBtn.onClick.AddListener(CloseEnhanceRankModal);

        const float modalW = 568f;
        const float modalH = 626f;
        Image modalBg = LumiWorldUITheme.CreateRoundedSurface(
            enhanceOverlay.transform,
            "EnhanceRankDialog",
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            radius: 22,
            borderThickness: 1.5f,
            shadowDepth: 6f,
            shadowAlpha: 0.24f,
            raycastTarget: true);
        enhancePanelRect = modalBg.rectTransform;
        enhancePanelRect.anchorMin = enhancePanelRect.anchorMax = enhancePanelRect.pivot = new Vector2(0.5f, 0.5f);
        enhancePanelRect.anchoredPosition = Vector2.zero;
        enhancePanelRect.sizeDelta = new Vector2(modalW, modalH);
        modalBg.gameObject.AddComponent<ResourceUIInputBlocker>();

        enhanceTitleText = LumiWorldUITheme.CreateLabel(enhancePanelRect, "Title", "Enhance", 20f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(enhanceTitleText.rectTransform, new Vector2(24f, -12f), new Vector2(440f, 28f));

        // Highlighted 5-Star Upgrade Transition (stars only, no Roman numerals)
        enhanceOldRankPill = LumiWorldUITheme.CreateVectorSurface(
            enhancePanelRect, "OldRankPill", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 13f, borderThickness: 1.4f, shadowDepth: 0f, shadowAlpha: 0f, fullCapsule: true, raycastTarget: false);
        SetTopLeft(enhanceOldRankPill.rectTransform, new Vector2(24f, -44f), new Vector2(106f, 26f));
        CreateStarRow(enhanceOldRankPill.transform, "Stars", 5, 13f, 3.5f, enhanceOldStarIcons);

        GameObject arrowObj = new GameObject("RankArrow", typeof(RectTransform), typeof(Image));
        arrowObj.transform.SetParent(enhancePanelRect, false);
        SetTopLeft(arrowObj.GetComponent<RectTransform>(), new Vector2(138f, -48f), new Vector2(18f, 18f));
        enhanceArrowImg = arrowObj.GetComponent<Image>();
        enhanceArrowImg.sprite = LumiWorldUITheme.GetRightArrowSprite();
        enhanceArrowImg.preserveAspect = true;
        enhanceArrowImg.color = LumiWorldUITheme.Warning;
        enhanceArrowImg.raycastTarget = false;

        enhanceNewRankPill = LumiWorldUITheme.CreateVectorSurface(
            enhancePanelRect, "NewRankPill", new Color(1f, 0.98f, 0.92f, 1f), new Color(0.86f, 0.62f, 0.20f, 1f),
            radius: 13f, borderThickness: 1.8f, shadowDepth: 2f, shadowAlpha: 0.14f, fullCapsule: true, raycastTarget: false);
        SetTopLeft(enhanceNewRankPill.rectTransform, new Vector2(164f, -44f), new Vector2(114f, 26f));
        CreateStarRow(enhanceNewRankPill.transform, "Stars", 5, 14f, 3.5f, enhanceNewStarIcons);

        enhanceSubtitleText = LumiWorldUITheme.CreateLabel(enhancePanelRect, "Subtitle", "", 13f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(enhanceSubtitleText.rectTransform, new Vector2(24f, -46f), new Vector2(400f, 20f));
        enhanceSubtitleText.gameObject.SetActive(false);

        CreateCloseButton(enhancePanelRect, new Vector2(-18f, -14f), CloseEnhanceRankModal, 32f);

        // Success Rate Card (2x supersampled surface + clean rounded Mask track)
        Image chanceCard = LumiWorldUITheme.CreateRoundedSurface(
            enhancePanelRect,
            "ChanceCard",
            LumiWorldUITheme.Inset,
            LumiWorldUITheme.Edge,
            radius: 15,
            borderThickness: 1.4f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            raycastTarget: false);
        SetTopLeft(chanceCard.rectTransform, new Vector2(24f, -78f), new Vector2(modalW - 48f, 78f));

        TextMeshProUGUI chanceCaption = LumiWorldUITheme.CreateLabel(chanceCard.rectTransform, "ChanceCaption", "Success Rate", 13.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(chanceCaption.rectTransform, new Vector2(14f, -7f), new Vector2(220f, 22f));

        enhanceChanceLabel = LumiWorldUITheme.CreateLabel(chanceCard.rectTransform, "ChancePct", "0%", 21f, LumiWorldUITheme.Success, headingFont: true, align: TextAlignmentOptions.MidlineRight);
        enhanceChanceLabel.rectTransform.anchorMin = enhanceChanceLabel.rectTransform.anchorMax = enhanceChanceLabel.rectTransform.pivot = new Vector2(1f, 1f);
        enhanceChanceLabel.rectTransform.anchoredPosition = new Vector2(-14f, -5f);
        enhanceChanceLabel.rectTransform.sizeDelta = new Vector2(140f, 26f);

        GameObject cTrack = new GameObject("ChanceTrack", typeof(RectTransform), typeof(Image), typeof(Mask));
        cTrack.transform.SetParent(chanceCard.rectTransform, false);
        SetTopLeft(cTrack.GetComponent<RectTransform>(), new Vector2(14f, -34f), new Vector2(modalW - 76f, 12f));
        Image cTrackImg = cTrack.GetComponent<Image>();
        cTrackImg.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        cTrackImg.type = Image.Type.Sliced;
        cTrackImg.color = LumiWorldUITheme.Surface;
        Mask cTrackMask = cTrack.GetComponent<Mask>();
        cTrackMask.showMaskGraphic = true;

        GameObject cFill = new GameObject("ChanceFill", typeof(RectTransform), typeof(Image));
        cFill.transform.SetParent(cTrack.transform, false);
        enhanceChanceFillRect = cFill.GetComponent<RectTransform>();
        enhanceChanceFillRect.anchorMin = Vector2.zero;
        enhanceChanceFillRect.anchorMax = new Vector2(0f, 1f);
        enhanceChanceFillRect.offsetMin = Vector2.zero;
        enhanceChanceFillRect.offsetMax = Vector2.zero;
        enhanceChanceFill = cFill.GetComponent<Image>();
        enhanceChanceFill.sprite = LumiWorldUITheme.GetCapsuleSprite(10);
        enhanceChanceFill.type = Image.Type.Sliced;
        enhanceChanceFill.color = LumiWorldUITheme.Success;

        enhanceCareBonusBg = LumiWorldUITheme.CreateVectorSurface(
            chanceCard.rectTransform,
            "CareBonusPill",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 10f,
            borderThickness: 1.3f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);
        SetTopLeft(enhanceCareBonusBg.rectTransform, new Vector2(14f, -52f), new Vector2(160f, 20f));

        enhanceChanceBreakdownText = LumiWorldUITheme.CreateLabel(
            enhanceCareBonusBg.rectTransform,
            "ChanceBreakdown",
            "Care Bonus: +0%",
            11f,
            LumiWorldUITheme.Muted,
            headingFont: true,
            align: TextAlignmentOptions.Center);
        EconomyHUD.Stretch(enhanceChanceBreakdownText.rectTransform);

        // 5 Fodder Slots Row
        TextMeshProUGUI slotsHeader = LumiWorldUITheme.CreateLabel(enhancePanelRect, "SlotsHeader", "Fodder", 13f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(slotsHeader.rectTransform, new Vector2(24f, -166f), new Vector2(220f, 20f));

        enhanceSlotsCountText = LumiWorldUITheme.CreateLabel(enhancePanelRect, "SlotsCount", "0/5", 12.5f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineRight);
        enhanceSlotsCountText.rectTransform.anchorMin = enhanceSlotsCountText.rectTransform.anchorMax = enhanceSlotsCountText.rectTransform.pivot = new Vector2(1f, 1f);
        enhanceSlotsCountText.rectTransform.anchoredPosition = new Vector2(-24f, -166f);
        enhanceSlotsCountText.rectTransform.sizeDelta = new Vector2(100f, 20f);

        GameObject slotsRowObj = new GameObject("FodderSlotsRow", typeof(RectTransform));
        slotsRowObj.transform.SetParent(enhancePanelRect, false);
        enhanceSlotsRow = slotsRowObj.GetComponent<RectTransform>();
        SetTopLeft(enhanceSlotsRow, new Vector2(24f, -189f), new Vector2(modalW - 48f, 86f));

        // Hand Cards Scroll Well
        TextMeshProUGUI handHeader = LumiWorldUITheme.CreateLabel(enhancePanelRect, "HandHeader", "Hand Cards", 13f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(handHeader.rectTransform, new Vector2(24f, -284f), new Vector2(modalW - 48f, 20f));

        Image wellBg = LumiWorldUITheme.CreateRoundedSurface(
            enhancePanelRect,
            "FodderWell",
            LumiWorldUITheme.Well,
            LumiWorldUITheme.Edge,
            radius: 15,
            borderThickness: 1.4f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            raycastTarget: true);
        SetTopLeft(wellBg.rectTransform, new Vector2(24f, -308f), new Vector2(modalW - 48f, 148f));
        enhanceWellRect = wellBg.rectTransform;

        GameObject scrollObj = new GameObject("Scroll", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
        scrollObj.transform.SetParent(wellBg.transform, false);
        LumiWorldUITheme.Stretch(scrollObj.GetComponent<RectTransform>(), 8f);

        GameObject contentObj = new GameObject("Content", typeof(RectTransform));
        contentObj.transform.SetParent(scrollObj.transform, false);
        enhanceFodderListContent = contentObj.GetComponent<RectTransform>();
        enhanceFodderListContent.anchorMin = new Vector2(0f, 1f);
        enhanceFodderListContent.anchorMax = new Vector2(1f, 1f);
        enhanceFodderListContent.pivot = new Vector2(0.5f, 1f);
        enhanceFodderListContent.anchoredPosition = Vector2.zero;
        enhanceFodderListContent.sizeDelta = new Vector2(0f, 138f);

        ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
        sr.viewport = scrollObj.GetComponent<RectTransform>();
        sr.content = enhanceFodderListContent;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 28f;

        // Materials Header + Coins Pill + Structured Material Grid
        GameObject matHeaderObj = new GameObject("EnhanceMatHeader", typeof(RectTransform));
        matHeaderObj.transform.SetParent(enhancePanelRect, false);
        enhanceMatHeaderRect = matHeaderObj.GetComponent<RectTransform>();
        SetTopLeft(enhanceMatHeaderRect, new Vector2(24f, -444f), new Vector2(modalW - 48f, 24f));

        TextMeshProUGUI matHeaderLbl = LumiWorldUITheme.CreateLabel(
            enhanceMatHeaderRect,
            "MaterialsHeader",
            "Required Materials",
            13f,
            LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(matHeaderLbl.rectTransform, Vector2.zero, new Vector2(240f, 24f));

        GameObject coinRootObj = new GameObject("CoinChipRoot", typeof(RectTransform));
        coinRootObj.transform.SetParent(enhanceMatHeaderRect, false);
        enhanceCoinChipRoot = coinRootObj.GetComponent<RectTransform>();
        enhanceCoinChipRoot.anchorMin = enhanceCoinChipRoot.anchorMax = enhanceCoinChipRoot.pivot = new Vector2(1f, 0.5f);
        enhanceCoinChipRoot.anchoredPosition = Vector2.zero;
        enhanceCoinChipRoot.sizeDelta = new Vector2(200f, 26f);

        GameObject costRowObj = new GameObject("EnhanceCostRow", typeof(RectTransform));
        costRowObj.transform.SetParent(enhancePanelRect, false);
        enhanceCostRow = costRowObj.GetComponent<RectTransform>();
        SetTopLeft(enhanceCostRow, new Vector2(24f, -472f), new Vector2(modalW - 48f, 50f));

        enhanceClearBtn = LumiWorldUITheme.CreatePillButton(
            enhancePanelRect,
            "ClearFodderBtn",
            "Clear",
            null,
            primary: false,
            fontSize: 13f,
            onClick: () =>
            {
                selectedEnhanceFodders.Clear();
                RefreshEnhanceRankModal();
            },
            out _,
            out _,
            out _,
            radius: 20);
        RectTransform clrRect = enhanceClearBtn.GetComponent<RectTransform>();
        clrRect.anchorMin = clrRect.anchorMax = clrRect.pivot = new Vector2(0f, 0f);
        clrRect.anchoredPosition = new Vector2(24f, 14f);
        clrRect.sizeDelta = new Vector2(100f, 42f);
        LumiWorldUITheme.SetPillButtonColors(enhanceClearBtn, LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, LumiWorldUITheme.Text, 20);

        enhanceConfirmBtn = LumiWorldUITheme.CreatePillButton(
            enhancePanelRect,
            "ConfirmEnhanceBtn",
            "Enhance",
            null,
            primary: true,
            fontSize: 14f,
            onClick: ExecuteEnhancementFromModal,
            out _,
            out _,
            out enhanceConfirmBtnText,
            radius: 20);
        RectTransform cnfRect = enhanceConfirmBtn.GetComponent<RectTransform>();
        cnfRect.anchorMin = cnfRect.anchorMax = cnfRect.pivot = new Vector2(1f, 0f);
        cnfRect.anchoredPosition = new Vector2(-24f, 14f);
        cnfRect.sizeDelta = new Vector2(modalW - 158f, 42f);
        enhanceConfirmBtn.gameObject.AddComponent<DialogButtonJuice>();

        enhanceOverlay.SetActive(false);

        if (overlayParent is RectTransform overlayRect)
        {
            enhanceCeremonyOverlay = RankEnhancementEffectOverlay.Create(overlayRect);
        }
    }

    private void OpenEnhanceRankModal()
    {
        if (enhanceOverlay == null || currentSelectedResident == null) return;
        HideBadgeTooltip();
        CloseFoodPickerModal();
        CloseTreatHerbalModal();
        CloseRankPopover();
        selectedEnhanceFodders.Clear();
        GameAudioManager.Instance?.PlayClick();

        RefreshEnhanceRankModal();
        enhanceOverlay.SetActive(true);
        enhanceOverlay.transform.SetAsLastSibling();
    }

    private void CloseEnhanceRankModal()
    {
        if (enhanceOverlay != null && enhanceOverlay.activeSelf)
        {
            enhanceOverlay.SetActive(false);
        }
    }

    private void RefreshEnhanceRankModal()
    {
        if (enhanceOverlay == null || currentSelectedResident == null) return;

        string speciesId = currentSelectedResident.speciesId;
        string indId = currentSelectedResident.individualId;
        CreatureQualityRank currentRank = currentSelectedResident.qualityRank;
        int currentCare = CreatureCareManager.Instance != null ? CreatureCareManager.Instance.GetCareProgress(indId) : 0;

        var fodderInputs = new List<FodderCardInput>(selectedEnhanceFodders.Count);
        var usedByKey = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < selectedEnhanceFodders.Count; i++)
        {
            CardData card = selectedEnhanceFodders[i];
            if (card == null) continue;
            string key = CardDeskController.GetCardKey(card);
            usedByKey[key] = (usedByKey.TryGetValue(key, out int c) ? c : 0) + 1;
            fodderInputs.Add(new FodderCardInput(key, CreatureCareManager.ResolveCardSpeciesId(card), card.rarity));
        }

        // Prune selected slots if inventory/hand count changed under us
        for (int i = selectedEnhanceFodders.Count - 1; i >= 0; i--)
        {
            CardData card = selectedEnhanceFodders[i];
            string key = card != null ? CardDeskController.GetCardKey(card) : string.Empty;
            int avail = CreatureCareManager.GetAvailableFodderCount(key);
            if (usedByKey.TryGetValue(key, out int used) && used > avail)
            {
                usedByKey[key] = used - 1;
                selectedEnhanceFodders.RemoveAt(i);
            }
        }

        fodderInputs.Clear();
        usedByKey.Clear();
        for (int i = 0; i < selectedEnhanceFodders.Count; i++)
        {
            CardData card = selectedEnhanceFodders[i];
            string key = CardDeskController.GetCardKey(card);
            usedByKey[key] = (usedByKey.TryGetValue(key, out int c) ? c : 0) + 1;
            fodderInputs.Add(new FodderCardInput(key, CreatureCareManager.ResolveCardSpeciesId(card), card.rarity));
        }

        EnhancementEvaluation eval = CreatureEnhancementRules.EvaluateEnhancement(speciesId, currentRank, currentCare, fodderInputs);
        string cName = creatureNameText != null ? creatureNameText.text : speciesId;

        if (enhanceTitleText != null)
            enhanceTitleText.text = $"Enhance · {cName}";

        bool isMaxModal = currentRank >= CreatureQualityRank.RankV;
        if (enhanceOldRankPill != null) enhanceOldRankPill.gameObject.SetActive(!isMaxModal);
        if (enhanceArrowImg != null) enhanceArrowImg.gameObject.SetActive(!isMaxModal);
        if (enhanceNewRankPill != null) enhanceNewRankPill.gameObject.SetActive(!isMaxModal);
        if (enhanceSubtitleText != null)
        {
            enhanceSubtitleText.gameObject.SetActive(isMaxModal);
            if (isMaxModal) enhanceSubtitleText.text = "Maximum Level (5 Stars)";
        }
        if (!isMaxModal)
        {
            int curIdx = Mathf.Clamp((int)eval.CurrentRank, 1, 5);
            int tgtIdx = Mathf.Clamp((int)eval.TargetRank, 1, 5);
            Color starGold = new Color(0.94f, 0.68f, 0.14f, 1f);
            Color targetGold = tgtIdx >= 4 ? new Color(0.88f, 0.52f, 0.06f, 1f) : new Color(0.96f, 0.66f, 0.10f, 1f);
            Color starDim = new Color(0.76f, 0.72f, 0.66f, 0.45f);
            if (enhanceOldRankPill != null)
            {
                enhanceOldRankPill.SetStyleColors(LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, 1.4f);
                ApplyStarFillState(enhanceOldStarIcons, curIdx, starGold, starDim);
            }
            if (enhanceNewRankPill != null)
            {
                enhanceNewRankPill.SetStyleColors(new Color(1f, 0.98f, 0.92f, 1f), new Color(0.86f, 0.62f, 0.20f, 1f), 1.9f);
                ApplyStarFillState(enhanceNewStarIcons, tgtIdx, targetGold, starDim);
            }
        }

        if (enhanceChanceLabel != null)
        {
            enhanceChanceLabel.text = $"{eval.SuccessChancePct:0.#}%";
            enhanceChanceLabel.color = eval.SuccessChancePct >= 75f
                ? LumiWorldUITheme.Success
                : (eval.SuccessChancePct >= 40f ? LumiWorldUITheme.Primary : (eval.SuccessChancePct > 0f ? LumiWorldUITheme.Warning : LumiWorldUITheme.Muted));
        }
        if (enhanceChanceFill != null && enhanceChanceFillRect != null)
        {
            float pct01 = Mathf.Clamp01(eval.SuccessChancePct / 100f);
            enhanceChanceFill.enabled = pct01 > 0.001f;
            enhanceChanceFillRect.anchorMin = Vector2.zero;
            enhanceChanceFillRect.anchorMax = new Vector2(pct01 > 0.001f ? Mathf.Max(0.035f, pct01) : 0f, 1f);
            enhanceChanceFillRect.offsetMin = Vector2.zero;
            enhanceChanceFillRect.offsetMax = Vector2.zero;
            enhanceChanceFill.color = enhanceChanceLabel != null ? enhanceChanceLabel.color : LumiWorldUITheme.Success;
        }
        if (enhanceChanceBreakdownText != null && enhanceCareBonusBg != null)
        {
            bool hasCareBonus = eval.CareBonusPct > 0f;
            string careStr = $"Care Bonus: +{eval.CareBonusPct:0.#}%";
            enhanceChanceBreakdownText.text = careStr;
            enhanceChanceBreakdownText.color = hasCareBonus ? new Color(0.68f, 0.34f, 0.05f, 1f) : LumiWorldUITheme.Muted;
            enhanceCareBonusBg.SetStyleColors(
                hasCareBonus ? new Color(1f, 0.94f, 0.84f, 1f) : LumiWorldUITheme.Surface,
                hasCareBonus ? new Color(0.88f, 0.56f, 0.18f, 1f) : LumiWorldUITheme.Edge,
                1.1f);
            float cbW = Mathf.Clamp(Mathf.Ceil(enhanceChanceBreakdownText.GetPreferredValues(careStr).x) + 22f, 118f, 200f);
            SetTopLeft(enhanceCareBonusBg.rectTransform, new Vector2(14f, -52f), new Vector2(cbW, 20f));
        }
        if (enhanceSlotsCountText != null)
        {
            enhanceSlotsCountText.text = $"{selectedEnhanceFodders.Count}/{CreatureEnhancementRules.MaxFodderSlots}";
        }

        // Render 5 Portrait Card-Proportioned Fodder Slots (centered, tight card frame + clean corner remove badge)
        if (enhanceSlotsRow != null)
        {
            ResourceUIGraphics.Clear(enhanceSlotsRow);
            const float slotW = 64f;
            const float slotH = 86f;
            const float slotGap = 24f;
            float totalRowW = CreatureEnhancementRules.MaxFodderSlots * slotW
                            + (CreatureEnhancementRules.MaxFodderSlots - 1) * slotGap;
            float startX = ((enhanceSlotsRow.sizeDelta.x > 0f ? enhanceSlotsRow.sizeDelta.x : 520f) - totalRowW) * 0.5f;

            for (int i = 0; i < CreatureEnhancementRules.MaxFodderSlots; i++)
            {
                bool filled = i < selectedEnhanceFodders.Count;
                CardData slotCard = filled ? selectedEnhanceFodders[i] : null;

                Color emptySlotBorder = Color.Lerp(LumiWorldUITheme.Edge, LumiWorldUITheme.Muted, 0.28f);
                Image slotBg = LumiWorldUITheme.CreateRoundedSurface(
                    enhanceSlotsRow,
                    $"Slot_{i}",
                    filled ? LumiWorldUITheme.Surface : LumiWorldUITheme.Well,
                    filled ? Color.clear : emptySlotBorder,
                    radius: 12,
                    borderThickness: filled ? 0f : 1.4f,
                    shadowDepth: filled ? 2f : 0f,
                    shadowAlpha: 0.14f,
                    raycastTarget: true);
                SetTopLeft(slotBg.rectTransform, new Vector2(startX + i * (slotW + slotGap), 0f), new Vector2(slotW, slotH));

                if (filled && slotCard != null)
                {
                    if (slotCard.cardImage != null)
                    {
                        GameObject maskObj = new GameObject("CardMask", typeof(RectTransform), typeof(Image), typeof(Mask));
                        maskObj.transform.SetParent(slotBg.rectTransform, false);
                        RectTransform maskRt = maskObj.GetComponent<RectTransform>();
                        maskRt.anchorMin = Vector2.zero;
                        maskRt.anchorMax = Vector2.one;
                        maskRt.offsetMin = new Vector2(1.6f, 1.6f);
                        maskRt.offsetMax = new Vector2(-1.6f, -1.6f);
                        Image maskImg = maskObj.GetComponent<Image>();
                        maskImg.sprite = CardRarityFrameUtility.GetRoundedMaskSprite(10);
                        maskImg.type = Image.Type.Sliced;
                        maskImg.color = Color.white;
                        maskImg.raycastTarget = false;
                        maskObj.GetComponent<Mask>().showMaskGraphic = false;

                        GameObject artObj = new GameObject("Art", typeof(RectTransform), typeof(Image));
                        artObj.transform.SetParent(maskRt, false);
                        EconomyHUD.Stretch(artObj.GetComponent<RectTransform>());
                        Image artImg = artObj.GetComponent<Image>();
                        artImg.sprite = slotCard.cardImage;
                        artImg.preserveAspect = false;
                        artImg.raycastTarget = false;
                    }

                    Image slotRimOverlay = LumiWorldUITheme.CreateRoundedSurface(
                        slotBg.rectTransform,
                        "CardFrameOverlay",
                        Color.clear,
                        LumiWorldUITheme.Primary,
                        radius: 12,
                        borderThickness: 1.8f,
                        shadowDepth: 0f,
                        shadowAlpha: 0f,
                        raycastTarget: false);
                    EconomyHUD.Stretch(slotRimOverlay.rectTransform);

                    var rmBadge = LumiWorldUITheme.CreateVectorSurface(
                        slotBg.rectTransform,
                        "RemoveBadge",
                        LumiWorldUITheme.Primary,
                        LumiWorldUITheme.Surface,
                        radius: 9f,
                        borderThickness: 1.3f,
                        shadowDepth: 1f,
                        shadowAlpha: 0.18f,
                        fullCapsule: true,
                        raycastTarget: false);
                    RectTransform rmRt = rmBadge.rectTransform;
                    rmRt.anchorMin = rmRt.anchorMax = rmRt.pivot = new Vector2(1f, 1f);
                    rmRt.anchoredPosition = new Vector2(4f, 4f);
                    rmRt.sizeDelta = new Vector2(18f, 18f);

                    GameObject rmIcObj = new GameObject("CloseGlyph", typeof(RectTransform), typeof(Image));
                    rmIcObj.transform.SetParent(rmRt, false);
                    RectTransform rmIcRt = rmIcObj.GetComponent<RectTransform>();
                    rmIcRt.anchorMin = rmIcRt.anchorMax = rmIcRt.pivot = new Vector2(0.5f, 0.5f);
                    rmIcRt.sizeDelta = new Vector2(8f, 8f);
                    Image rmIcImg = rmIcObj.GetComponent<Image>();
                    rmIcImg.sprite = LumiWorldUITheme.Glyph("Close");
                    rmIcImg.preserveAspect = true;
                    rmIcImg.color = Color.white;
                    rmIcImg.raycastTarget = false;

                    int capturedIndex = i;
                    Button removeBtn = slotBg.gameObject.AddComponent<Button>();
                    removeBtn.transition = Selectable.Transition.None;
                    removeBtn.onClick.AddListener(() =>
                    {
                        if (capturedIndex >= 0 && capturedIndex < selectedEnhanceFodders.Count)
                        {
                            selectedEnhanceFodders.RemoveAt(capturedIndex);
                            GameAudioManager.Instance?.PlayClick();
                            RefreshEnhanceRankModal();
                        }
                    });
                }
                else
                {
                    TextMeshProUGUI plusTxt = LumiWorldUITheme.CreateLabel(slotBg.rectTransform, "EmptyPlus", "+", 21f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.Center);
                    EconomyHUD.Stretch(plusTxt.rectTransform);
                    plusTxt.raycastTarget = false;
                }
            }
        }

        // Render Hand Cards
        if (enhanceFodderListContent != null)
        {
            ResourceUIGraphics.Clear(enhanceFodderListContent);
            var available = CreatureCareManager.GetAvailableFodderCards();

            available.Sort((a, b) =>
            {
                string spA = CreatureCareManager.ResolveCardSpeciesId(a.card);
                string spB = CreatureCareManager.ResolveCardSpeciesId(b.card);
                float pctA = CreatureEnhancementRules.GetFodderContributionPct(speciesId, eval.TargetRank, spA, a.card.rarity);
                float pctB = CreatureEnhancementRules.GetFodderContributionPct(speciesId, eval.TargetRank, spB, b.card.rarity);
                int cmp = pctB.CompareTo(pctA);
                return cmp != 0 ? cmp : string.Compare(a.card.cardName, b.card.cardName, StringComparison.OrdinalIgnoreCase);
            });

            if (available.Count == 0)
            {
                TextMeshProUGUI emptyTxt = LumiWorldUITheme.CreateLabel(
                    enhanceFodderListContent,
                    "NoFodderMsg",
                    "No creature cards available in Hand.",
                    13f,
                    LumiWorldUITheme.Muted,
                    headingFont: false,
                    align: TextAlignmentOptions.Center);
                emptyTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
                emptyTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
                emptyTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
                emptyTxt.rectTransform.anchoredPosition = new Vector2(0f, -44f);
                emptyTxt.rectTransform.sizeDelta = new Vector2(0f, 40f);
                enhanceFodderListContent.sizeDelta = new Vector2(0f, 148f);
            }
            else
            {
                const float rowH = 50f;
                const float rowGap = 6f;
                float rowW = 500f;

                for (int i = 0; i < available.Count; i++)
                {
                    CardData card = available[i].card;
                    int totalFresh = available[i].availableCount;
                    string key = CardDeskController.GetCardKey(card);
                    usedByKey.TryGetValue(key, out int usedCount);
                    int remaining = Mathf.Max(0, totalFresh - usedCount);

                    string fSpecies = CreatureCareManager.ResolveCardSpeciesId(card);
                    float addPct = CreatureEnhancementRules.GetFodderContributionPct(speciesId, eval.TargetRank, fSpecies, card.rarity);
                    string relTag = CreatureEnhancementRules.DescribeFodderRelation(speciesId, fSpecies, card.rarity);
                    bool showRel = relTag == "Same Species" || relTag == "Parent / Lineage";
                    bool canAdd = remaining > 0 && selectedEnhanceFodders.Count < CreatureEnhancementRules.MaxFodderSlots && currentRank < CreatureQualityRank.RankV;

                    Color rowFill = remaining > 0
                        ? LumiWorldUITheme.Surface
                        : Color.Lerp(LumiWorldUITheme.Surface, LumiWorldUITheme.Well, 0.42f);
                    Image rowBg = LumiWorldUITheme.CreateRoundedSurface(
                        enhanceFodderListContent,
                        "FodderOpt_" + key,
                        rowFill,
                        LumiWorldUITheme.Edge,
                        radius: 12,
                        borderThickness: 1.3f,
                        shadowDepth: remaining > 0 ? 1.5f : 0f,
                        shadowAlpha: 0.08f,
                        raycastTarget: true);
                    SetTopLeft(rowBg.rectTransform, new Vector2(0f, -i * (rowH + rowGap)), new Vector2(rowW, rowH));

                    if (card.cardImage != null)
                    {
                        GameObject artObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                        artObj.transform.SetParent(rowBg.rectTransform, false);
                        SetTopLeft(artObj.GetComponent<RectTransform>(), new Vector2(10f, -6f), new Vector2(38f, 38f));
                        Image artImg = artObj.GetComponent<Image>();
                        artImg.sprite = card.cardImage;
                        artImg.preserveAspect = true;
                        artImg.raycastTarget = false;
                    }

                    TextMeshProUGUI nameTmp = LumiWorldUITheme.CreateLabel(rowBg.rectTransform, "Name", $"{card.cardName}  <color=#6F685F>×{remaining}</color>", 13f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
                    SetTopLeft(nameTmp.rectTransform, new Vector2(56f, -5f), new Vector2(270f, 20f));

                    string infoLine = showRel ? $"<color=#2C7A4B>+{addPct:0.#}%</color> · {relTag}" : $"<color=#2C7A4B>+{addPct:0.#}%</color>";
                    TextMeshProUGUI infoTmp = LumiWorldUITheme.CreateLabel(rowBg.rectTransform, "Info", infoLine, 11.5f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
                    SetTopLeft(infoTmp.rectTransform, new Vector2(56f, -25f), new Vector2(270f, 18f));

                    CardData capturedCard = card;
                    Button addBtn = LumiWorldUITheme.CreatePillButton(
                        rowBg.rectTransform,
                        "AddFodderBtn",
                        remaining > 0 ? "+ Add" : "Used",
                        null,
                        primary: canAdd,
                        fontSize: 12f,
                        onClick: () =>
                        {
                            if (selectedEnhanceFodders.Count < CreatureEnhancementRules.MaxFodderSlots)
                            {
                                selectedEnhanceFodders.Add(capturedCard);
                                GameAudioManager.Instance?.PlayClick();
                                RefreshEnhanceRankModal();
                            }
                        },
                        out _,
                        out _,
                        out _,
                        radius: 15);
                    RectTransform aRect = addBtn.GetComponent<RectTransform>();
                    aRect.anchorMin = aRect.anchorMax = aRect.pivot = new Vector2(1f, 0.5f);
                    aRect.anchoredPosition = new Vector2(-10f, 0f);
                    aRect.sizeDelta = new Vector2(72f, 30f);
                    addBtn.interactable = canAdd;
                    LumiWorldUITheme.SetPillButtonColors(
                        addBtn,
                        canAdd ? LumiWorldUITheme.Primary : LumiWorldUITheme.Disabled,
                        Color.clear,
                        canAdd ? Color.white : LumiWorldUITheme.Text,
                        15);
                }

                enhanceFodderListContent.sizeDelta = new Vector2(0f, Mathf.Max(154f, available.Count * (rowH + rowGap)));
            }
        }

        // Check Coins & Materials affordability + render clear Materials Grid (1-2 cols, zero overflow)
        CurrencyWallet wallet = CurrencyWallet.Instance;
        ResourceInventory inv = ResourceInventory.Instance;
        int currentCoins = wallet != null ? wallet.Balance : 0;
        bool enoughCoins = wallet == null || wallet.CanAfford(eval.CoinsCost);
        bool enoughMaterials = true;

        int matCount = eval.Materials != null ? eval.Materials.Count : 0;
        int matRows = matCount > 2 ? 2 : 1;
        float wellH = matRows > 1 ? 94f : 152f;
        float matHeaderY = -308f - wellH - 12f;
        float matGridY = matHeaderY - 28f;
        float matGridH = matRows > 1 ? 124f : 58f;

        if (enhanceWellRect != null)
            SetTopLeft(enhanceWellRect, new Vector2(24f, -308f), new Vector2(520f, wellH));
        if (enhanceMatHeaderRect != null)
            SetTopLeft(enhanceMatHeaderRect, new Vector2(24f, matHeaderY), new Vector2(520f, 24f));
        if (enhanceCostRow != null)
            SetTopLeft(enhanceCostRow, new Vector2(24f, matGridY), new Vector2(520f, matGridH));

        if (enhanceCoinChipRoot != null)
        {
            ResourceUIGraphics.Clear(enhanceCoinChipRoot);
            BuildEnhanceCoinPill(enhanceCoinChipRoot, EconomyHUD.CoinSprite, $"{currentCoins}/{eval.CoinsCost}", enoughCoins);
        }

        if (enhanceCostRow != null)
        {
            ResourceUIGraphics.Clear(enhanceCostRow);

            if (matCount == 0)
            {
                TextMeshProUGUI noMat = LumiWorldUITheme.CreateLabel(
                    enhanceCostRow,
                    "NoMatText",
                    currentRank >= CreatureQualityRank.RankV ? "Maximum Rank reached." : "No extra materials required.",
                    12f,
                    LumiWorldUITheme.Muted,
                    headingFont: false,
                    align: TextAlignmentOptions.MidlineLeft);
                EconomyHUD.Stretch(noMat.rectTransform);
            }
            else
            {
                const float colGap = 12f;
                const float rowGap = 8f;
                const float cardH = 58f;
                float gridW = 520f;
                int cols = matCount == 1 ? 1 : 2;
                float cardW = cols == 1 ? gridW : (gridW - colGap) * 0.5f;

                for (int i = 0; i < matCount; i++)
                {
                    ResourceStack st = eval.Materials[i];
                    int have = inv != null ? inv.GetAmount(st.resourceId) : 0;
                    bool ok = have >= st.amount;
                    if (!ok) enoughMaterials = false;
                    ResourceData rd = ResourceCatalog.Find(st.resourceId);
                    string rName = ResourceInventoryUIPresentation.LocalizeResourceName(st.resourceId, rd != null ? rd.resourceName : st.resourceId);

                    int col = i % cols;
                    int row = i / cols;
                    float x = col * (cardW + colGap);
                    float y = -row * (cardH + rowGap);

                    BuildEnhanceMaterialCard(
                        enhanceCostRow,
                        new Vector2(x, y),
                        new Vector2(cardW, cardH),
                        rd != null ? rd.icon : null,
                        rName,
                        have,
                        st.amount,
                        ok);
                }
            }
        }

        bool canConfirm = eval.CanAttempt && enoughCoins && enoughMaterials && !WorldLaunch.IsVisit;
        if (enhanceClearBtn != null)
            enhanceClearBtn.interactable = selectedEnhanceFodders.Count > 0;

        if (enhanceConfirmBtn != null && enhanceConfirmBtnText != null)
        {
            enhanceConfirmBtn.interactable = canConfirm;
            LumiWorldUITheme.SetPillButtonColors(
                enhanceConfirmBtn,
                canConfirm ? LumiWorldUITheme.Primary : LumiWorldUITheme.Disabled,
                Color.clear,
                canConfirm ? Color.white : LumiWorldUITheme.Text,
                20);

            if (currentRank >= CreatureQualityRank.RankV)
                enhanceConfirmBtnText.text = "Max Rank (V)";
            else if (selectedEnhanceFodders.Count == 0)
                enhanceConfirmBtnText.text = "Select Fodder (1–5)";
            else if (!enoughCoins)
                enhanceConfirmBtnText.text = "Not Enough Coins";
            else if (!enoughMaterials)
                enhanceConfirmBtnText.text = "Need Materials";
            else
                enhanceConfirmBtnText.text = $"Enhance · {eval.SuccessChancePct:0.#}%";
        }
    }

    private void BuildEnhanceCoinPill(RectTransform parent, Sprite coinIcon, string text, bool affordable)
    {
        Color bg = affordable ? new Color(0.92f, 0.96f, 0.90f, 1f) : new Color(0.98f, 0.91f, 0.90f, 1f);
        Color border = affordable ? new Color(0.55f, 0.74f, 0.50f, 1f) : new Color(0.84f, 0.48f, 0.44f, 1f);
        Color textCol = affordable ? new Color(0.15f, 0.44f, 0.24f, 1f) : new Color(0.72f, 0.22f, 0.19f, 1f);

        var pill = LumiWorldUITheme.CreateVectorSurface(
            parent,
            "CoinCostPill",
            bg,
            border,
            radius: 13f,
            borderThickness: 1.3f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);

        float textLeft = coinIcon != null ? 26f : 10f;
        TextMeshProUGUI lbl = LumiWorldUITheme.CreateLabel(pill.rectTransform, "Text", text, 12f, textCol, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        float textW = lbl.GetPreferredValues(text).x;
        float pillW = Mathf.Ceil(textLeft + textW + 11f);

        RectTransform pRt = pill.rectTransform;
        pRt.anchorMin = pRt.anchorMax = pRt.pivot = new Vector2(1f, 0.5f);
        pRt.anchoredPosition = Vector2.zero;
        pRt.sizeDelta = new Vector2(pillW, 25f);

        if (coinIcon != null)
        {
            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(pRt, false);
            RectTransform icRt = icObj.GetComponent<RectTransform>();
            icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0f, 0.5f);
            icRt.anchoredPosition = new Vector2(7f, 0f);
            icRt.sizeDelta = new Vector2(16f, 16f);
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = coinIcon;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;
        }

        SetTopLeft(lbl.rectTransform, new Vector2(textLeft, 0f), new Vector2(textW + 6f, 25f));
    }

    private void BuildEnhanceMaterialCard(
        RectTransform parent,
        Vector2 topLeftPos,
        Vector2 size,
        Sprite icon,
        string resourceName,
        int have,
        int need,
        bool affordable)
    {
        Color cardFill = affordable ? LumiWorldUITheme.Surface : new Color(0.99f, 0.95f, 0.94f, 1f);
        Color cardBorder = affordable ? new Color(0.55f, 0.74f, 0.50f, 1f) : new Color(0.84f, 0.50f, 0.46f, 1f);
        Color qtyColor = affordable ? new Color(0.16f, 0.46f, 0.25f, 1f) : new Color(0.73f, 0.23f, 0.20f, 1f);

        Image card = LumiWorldUITheme.CreateRoundedSurface(
            parent,
            "MatCard",
            cardFill,
            cardBorder,
            radius: 12,
            borderThickness: 1.4f,
            shadowDepth: 1.5f,
            shadowAlpha: 0.07f,
            raycastTarget: false);
        SetTopLeft(card.rectTransform, topLeftPos, size);

        Image iconTile = LumiWorldUITheme.CreateRoundedSurface(
            card.rectTransform,
            "IconWell",
            LumiWorldUITheme.Well,
            LumiWorldUITheme.Edge,
            radius: 7,
            borderThickness: 1.25f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            raycastTarget: false);
        SetTopLeft(iconTile.rectTransform, new Vector2(9f, -9f), new Vector2(40f, 40f));

        if (icon != null)
        {
            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(iconTile.rectTransform, false);
            RectTransform icRt = icObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.12f, 0.12f);
            icRt.anchorMax = new Vector2(0.88f, 0.88f);
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = Vector2.zero;
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = icon;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;
        }

        float textX = 58f;
        float textW = Mathf.Max(60f, size.x - textX - 10f);
        TextMeshProUGUI nameLbl = LumiWorldUITheme.CreateLabel(
            card.rectTransform,
            "Name",
            resourceName,
            12.2f,
            LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.MidlineLeft);
        nameLbl.overflowMode = TextOverflowModes.Ellipsis;
        nameLbl.textWrappingMode = TextWrappingModes.NoWrap;
        SetTopLeft(nameLbl.rectTransform, new Vector2(textX, -8f), new Vector2(textW, 20f));

        string statusStr = affordable ? $"{have} / {need} · Ready" : $"{have} / {need} · Missing";
        TextMeshProUGUI qtyLbl = LumiWorldUITheme.CreateLabel(
            card.rectTransform,
            "Qty",
            statusStr,
            11.5f,
            qtyColor,
            headingFont: true,
            align: TextAlignmentOptions.MidlineLeft);
        qtyLbl.overflowMode = TextOverflowModes.Ellipsis;
        qtyLbl.textWrappingMode = TextWrappingModes.NoWrap;
        SetTopLeft(qtyLbl.rectTransform, new Vector2(textX, -31f), new Vector2(textW, 18f));
    }

    private HabitatPlacementIdentity FindIdentityForSelectedResident()
    {
        if (currentSelectedResident != null && !string.IsNullOrEmpty(currentSelectedResident.individualId))
        {
            var all = FindObjectsByType<HabitatPlacementIdentity>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && string.Equals(all[i].PlacementId, currentSelectedResident.individualId, StringComparison.Ordinal))
                    return all[i];
            }
        }
        if (currentSelectedAnimal != null)
        {
            var idComp = currentSelectedAnimal.GetComponentInParent<HabitatPlacementIdentity>();
            if (idComp != null) return idComp;
        }
        return null;
    }

    private void ExecuteEnhancementFromModal()
    {
        if (currentSelectedResident == null || CreatureCareManager.Instance == null) return;

        CreatureQualityRank oldRank = currentSelectedResident.qualityRank;
        string speciesId = currentSelectedResident.speciesId;
        var resolved = HabitatCreaturePanelStyle.ResolveCreatureData(speciesId);
        string defaultName = !string.IsNullOrEmpty(resolved.displayName) ? resolved.displayName : resolved.canonicalAvt;
        string creatureName = GetCreatureName(currentSelectedResident, defaultName);
        var fodderSprites = new List<Sprite>(selectedEnhanceFodders.Count);
        for (int i = 0; i < selectedEnhanceFodders.Count; i++)
        {
            CardData fCard = selectedEnhanceFodders[i];
            fodderSprites.Add(fCard != null ? fCard.cardImage : null);
        }

        HabitatPlacementIdentity identity = FindIdentityForSelectedResident();
        if (CreatureCareManager.Instance.TryEnhanceRank(
                currentSelectedAnimal,
                identity,
                speciesId,
                selectedEnhanceFodders,
                out bool succeeded,
                out EnhancementEvaluation eval,
                out string resultInfo))
        {
            if (succeeded)
                currentSelectedResident.qualityRank = eval.TargetRank;

            selectedEnhanceFodders.Clear();
            CloseEnhanceRankModal();
            CloseRankPopover();
            RefreshPanel1();
            RefreshPanel2(false);

            CreatureQualityRank finalRank = succeeded ? eval.TargetRank : oldRank;
            Sprite cutoutSprite = HabitatCreaturePanelStyle.GetCreatureDetailSprite(speciesId)
                ?? HabitatCreaturePanelStyle.GetCreatureAvatar(speciesId, finalRank);

            if (enhanceCeremonyOverlay != null)
            {
                string capturedInfo = resultInfo;
                bool capturedSucceeded = succeeded;
                if (panelDetailRect != null) panelDetailRect.gameObject.SetActive(false);
                enhanceCeremonyOverlay.Play(new RankEnhancementEffectOverlay.Request
                {
                    CreatureName = creatureName,
                    SpeciesId = speciesId,
                    OldRank = oldRank,
                    NewRank = finalRank,
                    SuccessChancePct = eval.SuccessChancePct,
                    Succeeded = capturedSucceeded,
                    CardSprite = resolved.cardSprite,
                    CutoutSprite = cutoutSprite,
                    FodderSprites = fodderSprites,
                    OnDismissed = () =>
                    {
                        if (panelDetailRect != null) panelDetailRect.gameObject.SetActive(true);
                        ShowFeedback(capturedInfo, capturedSucceeded ? LumiWorldUITheme.Success : LumiWorldUITheme.Warning);
                        if (capturedSucceeded)
                            TriggerRankPillHighlight();
                    }
                });
            }
            else
            {
                ShowFeedback(resultInfo, succeeded ? LumiWorldUITheme.Success : LumiWorldUITheme.Warning);
            }
        }
        else
        {
            ShowFeedback(resultInfo, LumiWorldUITheme.Error);
            RefreshEnhanceRankModal();
        }
    }

    private void TriggerRankPillHighlight()
    {
        if (rankPillButton == null || !gameObject.activeInHierarchy) return;
        if (rankPillPulseRoutine != null) StopCoroutine(rankPillPulseRoutine);
        rankPillPulseRoutine = StartCoroutine(PulseRankPillRoutine());
    }

    private IEnumerator PulseRankPillRoutine()
    {
        Transform t = rankPillButton.transform;
        float elapsed = 0f;
        const float duration = 0.42f;
        while (elapsed < duration && t != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float s = 1f + Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI) * 0.16f;
            t.localScale = Vector3.one * s;
            yield return null;
        }
        if (t != null) t.localScale = Vector3.one;
        rankPillPulseRoutine = null;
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
                string subStr = hasStock ? $"Bag: {entry.Stock}  ·  +{gainRounded}% fullness" : $"Empty  ·  +{gainRounded}% · Tap to Craft";
                TextMeshProUGUI subTmp = LumiWorldUITheme.CreateLabel(rowRt, "Sub", subStr, 12f, hasStock ? LumiWorldUITheme.Muted : LumiWorldUITheme.Warning, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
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
                double capturedSatiety = entry.SatietyGain;
                CreatureFoodPreference capturedPref = entry.Preference;

                if (!hasStock)
                {
                    MissingFoodRecipePrompt.AttachHoverTooltip(rowBg.gameObject, rowRt, capturedId, recipeTooltipController);
                    btn.onClick.AddListener(() =>
                    {
                        recipeTooltipController?.Hide();
                        GameAudioManager.Instance?.PlayClick();
                        int careGain = CreatureEnhancementRules.GetCareGainFromFood(speciesId, capturedId, capturedPref, 1);
                        if (missingFoodRecipeModal != null)
                        {
                            if (Application.isPlaying) Destroy(missingFoodRecipeModal);
                            else DestroyImmediate(missingFoodRecipeModal);
                        }
                        Transform modalHost = detailPopupOverlay != null ? detailPopupOverlay.transform : transform;
                        missingFoodRecipeModal = MissingFoodRecipePrompt.OpenRecipeModal(
                            modalHost,
                            capturedId,
                            capturedSatiety,
                            careGain,
                            () =>
                            {
                                CloseFoodPickerModal();
                                ClosePanels();
                            });
                    });
                }
                else
                {
                    MissingFoodRecipePrompt.DetachHoverTooltip(rowBg.gameObject);
                    btn.onClick.AddListener(() =>
                    {
                        selectedFeedFoodId = capturedId;
                        GameAudioManager.Instance?.PlayClick();
                        CloseFoodPickerModal();
                        RefreshPanel2(false);
                    });
                }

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
            GameAudioManager.Instance?.PlayCreatureVoice(currentSelectedResident.speciesId, currentSelectedAnimal != null ? currentSelectedAnimal.name : null, 1.0f);
            string careSuffix = production.LastFeedCareGained > 0 ? $" (+{production.LastFeedCareGained} Care)" : string.Empty;
            if (choice != null && choice.Preference == CreatureFoodPreference.Favorite)
            {
                feedback = $"Loves {foodName}! Fed {unitsFed} (2×){careSuffix}";
                toastCol = LumiWorldUITheme.Success;
            }
            else if (choice != null && choice.Preference == CreatureFoodPreference.Disliked)
            {
                feedback = $"Dislikes {foodName}! Fed {unitsFed} (0.5×)";
                toastCol = LumiWorldUITheme.Warning;
            }
            else
            {
                feedback = $"Fed {unitsFed} {foodName}{careSuffix}.";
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
        OpenTreatHerbalModal();
    }

    private void OnRankUpClicked()
    {
        OpenEnhanceRankModal();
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
        if (!string.IsNullOrEmpty(individualId))
        {
            foreach (var a in allAnimals)
            {
                if (a == null) continue;
                if (string.Equals(CreatureCareManager.KeyOf(a, null), individualId, StringComparison.Ordinal) ||
                    string.Equals(a.UniqueID, individualId, StringComparison.OrdinalIgnoreCase))
                {
                    return a;
                }
            }
            return null;
        }

        foreach (var a in allAnimals)
        {
            if (a != null && a.SpeciesData != null && string.Equals(a.SpeciesData.speciesID, speciesId, StringComparison.OrdinalIgnoreCase))
                return a;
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
                LayoutCreatureNameAndEditButton();
            }
            RefreshPanel1();
            ShowFeedback($"Renamed to: {newName}", LumiWorldUITheme.Success);
        }

        CloseRenameModal();
    }

    private void LayoutCreatureNameAndEditButton()
    {
        if (creatureNameText == null) return;
        const float leftX = 20f;
        const float maxNameW = 186f;
        bool prevAutoSize = creatureNameText.enableAutoSizing;
        float prevFontSize = creatureNameText.fontSize;
        creatureNameText.enableAutoSizing = false;
        creatureNameText.fontSize = creatureNameText.fontSizeMax;
        float prefW = creatureNameText.GetPreferredValues(creatureNameText.text).x;
        creatureNameText.fontSize = prevFontSize;
        creatureNameText.enableAutoSizing = prevAutoSize;

        float clampedW = Mathf.Clamp(Mathf.Ceil(prefW) + 2f, 28f, maxNameW);
        creatureNameText.rectTransform.sizeDelta = new Vector2(clampedW, 26f);
        if (renameButtonRect != null)
        {
            renameButtonRect.anchoredPosition = new Vector2(leftX + clampedW + 6f, -34f);
        }
    }

    private static void SetCapsuleFillRatio(RectTransform fillRect, Image fillImg, float ratio01, float minCapRatio)
    {
        if (fillImg == null) return;
        float clamped = Mathf.Clamp01(ratio01);
        bool visible = clamped > 0.001f;
        fillImg.enabled = visible;
        if (fillRect != null)
        {
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(visible ? Mathf.Clamp01(Mathf.Max(minCapRatio, clamped)) : 0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
        }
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
